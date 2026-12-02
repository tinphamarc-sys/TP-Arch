using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.ViewModels;
using TPArch.Module.Sheets.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>Thay đổi chờ lệnh <c>TPA_SHEET_SETUP</c> lấy ra.</summary>
    internal sealed class SheetSetupPatch
    {
        public SheetSetupPatch(Document document, long handle, string paper, bool landscape, double scale, bool auto)
        {
            Document = document;
            Handle = handle;
            Paper = paper;
            Landscape = landscape;
            Scale = scale;
            Auto = auto;
        }

        /// <summary>Bản vẽ của khung (lệnh chạy ở bản vẽ khác → bỏ, handle trùng giá trị không phải cùng khung).</summary>
        public Document Document { get; }

        public long Handle { get; }

        public string Paper { get; }

        public bool Landscape { get; }

        public double Scale { get; }

        public bool Auto { get; }

        /// <summary>Nút mắt đã bấm chưa chạy (R3 — phần của hình → đang hiện); gộp nhiều lần bấm liền tay.</summary>
        public Dictionary<string, bool> Toggles { get; } = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>Hình của viền (panel VIỀN — nút mắt / tỷ lệ hình áp cho hình này); rỗng = panel khung.</summary>
        public string View { get; set; } = string.Empty;

        /// <summary>Tỷ lệ hình vừa chọn (R3b; 0 = theo khung); null = không đổi.</summary>
        public double? ViewScale { get; set; }

        /// <summary>Có đổi khổ / hướng / tỷ lệ (không chỉ bấm mắt).</summary>
        public bool SizeChanged { get; set; } = true;

        /// <summary>Bản mới giữ các nút mắt đang chờ của <paramref name="previous"/>.</summary>
        public SheetSetupPatch Carry(SheetSetupPatch? previous)
        {
            if (previous != null && ReferenceEquals(previous.Document, Document) && previous.Handle == Handle)
            {
                foreach (KeyValuePair<string, bool> toggle in previous.Toggles)
                {
                    if (!Toggles.ContainsKey(toggle.Key))
                    {
                        Toggles[toggle.Key] = toggle.Value;
                    }
                }

                SizeChanged |= previous.SizeChanged;
                View = View.Length > 0 ? View : previous.View;
                ViewScale ??= previous.ViewScale;
            }

            return this;
        }
    }

    /// <summary>
    /// Mini panel khung bản vẽ (B6b, người dùng chốt 16/11 — mọi khung): bấm chọn MỘT khung khi không có lệnh → panel Khổ / Hướng / Tỷ lệ (+ "Tự" nếu hình bên trong có cách
    /// tự chọn — hỏi <see cref="ISheetContent"/>). Đổi ô = lệnh <c>TPA_SHEET_SETUP</c> (một bước UNDO). Bỏ chọn / chọn thứ khác → ẩn.
    /// </summary>
    internal sealed class SheetPanelHost : IDisposable
    {
        private const string SheetIcon = "M2,4 L18,4 L18,16 L2,16 Z M11,12 L18,12 M11,12 L11,16";

        /// <summary>Viền nét đứt quanh hình (đoạn đứt cân giữa lưới 20 × 20).</summary>
        private const string BorderIcon = "M5,3 L8,3 M12,3 L15,3 M17,5 L17,8 M17,12 L17,15 M15,17 L12,17 M8,17 L5,17 M3,15 L3,12 M3,8 L3,5 M7,7 L13,7 L13,13 L7,13 Z";

        /// <summary>Panel đang mở do bấm viền hình (không phải bấm khung).</summary>
        private bool _border;

        /// <summary>Hình của viền đang mở panel (vd. "plan", "A").</summary>
        private string _view = string.Empty;

        private readonly ICommandSender _commands;
        private readonly ITpaHost _host;
        private readonly SheetService _service;
        private readonly SheetQuickViewModel _viewModel = new SheetQuickViewModel();
        private QuickPanelWindow? _window;
        private SheetSetupPatch? _pending;

        /// <summary>Các khung cùng hàng với khung đang mở (bộ triển khai — <see cref="ISheetContent.Row"/>).</summary>
        private List<long> _row = new List<long>();

        public SheetPanelHost(ITpaHost host, SheetService service)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _commands = host.Commands;
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _viewModel.Changed += OnChanged;
            _viewModel.ToggleChanged += OnToggleChanged;
            _viewModel.ViewScaleChanged += OnViewScaleChanged;
            _viewModel.Arrange.GapChanged += (sender, gap) =>
            {
                TPArch.UI.State.ToolState.SetNumber(Commands.SheetsCommands.GapKey, gap); // nhớ trên máy
                RequestRow(); // đổi khoảng → hàng xếp lại ngay
            };
            _viewModel.Arrange.ArrangeRequested += (sender, args) => RequestRow();
            _service.SheetSelected += OnHighlighted;
            _service.SelectionLeft += OnSelectionLeft;
            QuickPanelWindow.AnyShown += OnAnyShown;
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
        }

        /// <summary>Khung đang hiện panel (0 = không).</summary>
        public long Handle { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Lệnh lấy thay đổi đang chờ (null = không có).</summary>
        public SheetSetupPatch? TakePending()
        {
            SheetSetupPatch? patch = _pending;
            _pending = null;
            return patch;
        }

        /// <summary>Nạp lại panel theo khung sau khi lệnh đổi (khổ / tỷ lệ thật có thể khác ô vừa chọn — vd. "Tự").</summary>
        public void Reload()
        {
            if (Handle == 0 || Owner is null || _window?.IsVisible != true)
            {
                return;
            }

            SheetItem? item = Find(Handle);
            if (item is null)
            {
                Hide();
                return;
            }

            Load(item, reload: true);
        }

        /// <summary>Khung theo handle; viền ngoài mọi khung → khung rỗng (panel viền không dùng khổ / tỷ lệ khung).</summary>
        private SheetItem? Find(long handle) =>
            handle == SheetService.NoFrame ? new SheetItem(handle, new SheetFrame(), Vector2.Zero, Vector2.Zero) : _service.Items.FirstOrDefault(i => i.Handle == handle);

        /// <summary>Xếp lại hàng của khung đang mở — chỉ khi panel thuộc bản vẽ đang mở.</summary>
        private void RequestRow()
        {
            if (Owner != null && ReferenceEquals(Owner, AcApp.DocumentManager.MdiActiveDocument))
            {
                SheetsRuntime.Arrange?.Request(_row);
                QuickPanelWindow.FocusDrawing();
            }
        }

        public void Hide()
        {
            Handle = 0;
            Owner = null;
            _window?.Hide();
        }

        public void Dispose()
        {
            _service.SheetSelected -= OnHighlighted;
            _service.SelectionLeft -= OnSelectionLeft;
            QuickPanelWindow.AnyShown -= OnAnyShown;
            try
            {
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }

            try
            {
                _window?.Close();
            }
            catch (InvalidOperationException)
            {
                // Đang đóng.
            }

            _window = null;
        }

        private void OnHighlighted(object? sender, long handle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SheetItem? item = Find(handle);
            if (doc is null || item is null)
            {
                return;
            }

            bool border = _service.PickedBorder;
            if (handle == SheetService.NoFrame && !HasViewParts(_service.PickedView))
            {
                Hide(); // viền ngoài khung mà hình không có gì riêng: không có gì để hiện
                return;
            }

            bool shown = _window?.IsVisible == true && Handle == handle && ReferenceEquals(Owner, doc) && _border == border && (!border || _view == _service.PickedView);
            if (_window?.IsVisible == true && !shown)
            {
                _window.Hide(); // đổi giữa panel khung và panel viền → hiện lại ở chỗ nhớ của panel kia
            }

            Handle = handle;
            Owner = doc;
            _border = border;
            _view = border ? _service.PickedView : string.Empty;
            Load(item);
            if (shown)
            {
                return;
            }

            (int x, int y) = QuickPanelWindow.CursorPosition();
            IntPtr owner = IntPtr.Zero;
            try
            {
                owner = AcApp.MainWindow.Handle;
            }
            catch (System.Exception)
            {
                // Không lấy được cửa sổ chính.
            }

            Window().ShowNear(owner, x, y);
        }

        private bool HasViewParts(string view)
        {
            try
            {
                return view.Length > 0 && _host.GetService<ISheetContent>()?.DescribeView(SheetService.NoFrame, view) is SheetContentInfo info && (info.CanViewScale || info.Toggles.Count > 0);
            }
            catch (System.Exception ex)
            {
                SheetsRuntime.Logger?.Error("Đọc hình của viền.", ex);
                return false;
            }
        }

        /// <param name="reload">Nạp lại sau lệnh: panel viền mà hình không còn gì riêng → ẩn (không tự đổi sang panel khung tại chỗ — lẫn chỗ nhớ của hai panel).</param>
        private void Load(SheetItem item, bool reload = false)
        {
            SheetContentInfo? info = null;
            SheetContentInfo? viewInfo = null;
            try
            {
                ISheetContent? content = _host.GetService<ISheetContent>();
                bool framed = item.Handle != SheetService.NoFrame;
                info = framed ? content?.Describe(item.Handle) : null;
                _row = framed ? content?.Row(item.Handle).ToList() ?? new List<long>() : new List<long>();
                viewInfo = _border && _view.Length > 0 ? content?.DescribeView(item.Handle, _view) : null; // panel VIỀN của đúng hình được bấm (26/11)
                if (!_border && info != null && info.View.Length > 0 && Owner != null && _service.BorderIn(Owner, item.Handle, info.View).IsNull)
                {
                    // Khung KHÔNG còn viền để bấm (ẩn nét đứt bao phòng / xóa viền): panel khung hiện luôn phần riêng hình — không mất đường bật lại tag / cos đã ẩn.
                    viewInfo = content?.DescribeView(item.Handle, info.View);
                    _view = viewInfo != null ? info.View : string.Empty;
                }
            }
            catch (System.Exception ex)
            {
                SheetsRuntime.Logger?.Error("Đọc hình trong khung bản vẽ.", ex);
            }

            double scale = info != null && info.Scale > 0 ? info.Scale : item.Frame.Scale; // mặt bằng tầng: tỷ lệ tầng (đổi khổ không lặng lẽ đổi tỷ lệ tầng — B6c)
            _viewModel.Load(item.Frame.Paper, item.Frame.Landscape, scale, info?.Auto ?? false, info?.CanAuto ?? false, info?.Hint ?? string.Empty);
            _viewModel.LoadToggles(viewInfo?.Toggles.Select(t => (t.Id, t.Label, t.On)) ?? Enumerable.Empty<(string, string, bool)>());
            _viewModel.LoadViewScale(viewInfo?.CanViewScale ?? false, viewInfo?.ViewScale ?? 0);
            _viewModel.LoadRow(_row.Count >= 2, TPArch.UI.State.ToolState.GetNumber(Commands.SheetsCommands.GapKey, 0),
                TPArch.Core.Sheets.SheetRules.DefaultGap(_service.Items.Where(i => _row.Contains(i.Handle)).Select(i => i.Frame.Scale)));
            // Bấm viền hình → panel VIỀN (tỷ lệ hình, ẩn / hiện phần của hình); bấm khung → panel KHUNG (khổ, hướng, tỷ lệ). Viền không có gì riêng → panel khung như cũ.
            bool border = _border && viewInfo != null && (viewInfo.CanViewScale || viewInfo.Toggles.Count > 0);
            _viewModel.ViewPartsInFrame = !_border && viewInfo != null;
            if (reload && border != _viewModel.IsBorder)
            {
                Hide();
                return;
            }

            _viewModel.IsBorder = border;
            QuickPanelWindow window = Window();
            window.PositionKey = border ? "sheet.border" : "sheet.setup";
            string title = border && viewInfo != null && viewInfo.Title.Length > 0 ? viewInfo.Title : info != null && info.Title.Length > 0 ? info.Title : item.Frame.Name;
            if (border)
            {
                window.SetHeader("Viền hình", title, BorderIcon); // dòng dưới = tên hình (vd. MẶT BẰNG PHÒNG P1)
            }
            else
            {
                window.SetHeader("Khung bản vẽ " + item.Frame.Number, title, SheetIcon);
            }

            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
        }

        private void OnSelectionLeft(object? sender, EventArgs e)
        {
            if (_window?.IsVisible == true)
            {
                Hide();
            }
        }

        private void OnChanged(object? sender, EventArgs e)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (Handle == 0 || Owner is null || !ReferenceEquals(Owner, doc))
            {
                return;
            }

            // Đổi hai ô liền tay trước khi lệnh kịp chạy → một lệnh lấy thay đổi mới nhất (không xếp hai lệnh, lệnh sau không còn gì để làm).
            bool queued = _pending != null;
            _pending = new SheetSetupPatch(Owner, Handle, _viewModel.Paper, _viewModel.IsLandscape, _viewModel.Scale, _viewModel.Auto) { View = _view }.Carry(_pending);
            if (!queued)
            {
                _commands.Send(SheetsCommandNames.Setup);
            }

            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Nút mắt (R3): một lệnh TPA_SHEET_SETUP mang phần ẩn / hiện — module sở hữu hình vẽ lại.</summary>
        private void OnToggleChanged(object? sender, (string Id, bool On) toggle)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (Handle == 0 || Owner is null || !ReferenceEquals(Owner, doc))
            {
                return;
            }

            bool queued = _pending != null;
            var patch = new SheetSetupPatch(Owner, Handle, _viewModel.Paper, _viewModel.IsLandscape, _viewModel.Scale, _viewModel.Auto) { View = _view, SizeChanged = false };
            patch.Toggles[toggle.Id] = toggle.On;
            _pending = patch.Carry(_pending); // bấm liền tay nhiều nút / vừa đổi khổ → một lệnh làm hết
            if (!queued)
            {
                _commands.Send(SheetsCommandNames.Setup);
            }

            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Ô Tỷ lệ hình (R3b): một lệnh TPA_SHEET_SETUP — module sở hữu hình vẽ lại hình ở tỷ lệ đó, phóng theo khung.</summary>
        private void OnViewScaleChanged(object? sender, double scale)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (Handle == 0 || Owner is null || !ReferenceEquals(Owner, doc))
            {
                return;
            }

            bool queued = _pending != null;
            var patch = new SheetSetupPatch(Owner, Handle, _viewModel.Paper, _viewModel.IsLandscape, _viewModel.Scale, _viewModel.Auto) { View = _view, SizeChanged = false, ViewScale = scale };
            _pending = patch.Carry(_pending);
            if (!queued)
            {
                _commands.Send(SheetsCommandNames.Setup);
            }

            QuickPanelWindow.FocusDrawing();
        }

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            _pending = null;
            if (Handle != 0)
            {
                Hide();
            }
        }

        private void OnAnyShown(object? sender, EventArgs e)
        {
            if (_window != null && !ReferenceEquals(sender, _window) && Handle != 0)
            {
                Hide();
            }
        }

        private QuickPanelWindow Window()
        {
            if (_window != null)
            {
                return _window;
            }

            var window = new QuickPanelWindow { PanelWidth = 268 };
            window.SetBody(new SheetQuickPanel(_viewModel));
            window.CloseRequested += (sender, args) =>
            {
                try
                {
                    AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<Autodesk.AutoCAD.DatabaseServices.ObjectId>());
                }
                catch (System.Exception)
                {
                    // Không bỏ chọn được.
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }
    }
}
