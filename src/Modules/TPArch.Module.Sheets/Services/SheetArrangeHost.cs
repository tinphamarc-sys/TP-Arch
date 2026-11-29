using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.ViewModels;
using TPArch.Module.Sheets.Views;
using TPArch.UI.QuickPanel;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Sheets.Services
{
    /// <summary>
    /// Mini panel Sắp xếp khung (người dùng chốt 27/11): quét chọn từ HAI khung trở lên → ô Khoảng cách khung + nút Sắp xếp (lệnh <c>TPA_SHEET_ARRANGE</c>, một bước UNDO).
    /// Bỏ chọn / chọn một khung / chọn thứ khác → ẩn.
    /// </summary>
    internal sealed class SheetArrangeHost : IDisposable
    {
        private const string ArrangeIcon = "M2,14 L7,14 L7,6 L2,6 Z M9,14 L18,14 L18,4 L9,4 Z M1,16.5 L19,16.5";

        private readonly ICommandSender _commands;
        private readonly SheetService _service;
        private readonly SheetArrangeViewModel _viewModel = new SheetArrangeViewModel();
        private QuickPanelWindow? _window;
        private List<long> _handles = new List<long>();
        private List<long>? _pending;
        private Document? _owner;

        public SheetArrangeHost(ITpaHost host, SheetService service)
        {
            _commands = (host ?? throw new ArgumentNullException(nameof(host))).Commands;
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _viewModel.ArrangeRequested += OnArrange;
            _viewModel.GapChanged += OnGapChanged;
            _service.SheetsSelected += OnSheetsSelected;
            _service.SheetSelected += OnOther;
            _service.SelectionLeft += OnOther;
            QuickPanelWindow.AnyShown += OnAnyShown;
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
        }

        /// <summary>Khung lệnh <c>TPA_SHEET_ARRANGE</c> cần xếp (lấy ra và xóa); null = lệnh tự đọc vùng chọn.</summary>
        public List<long>? TakePending()
        {
            List<long>? handles = _pending;
            _pending = null;
            return handles;
        }

        /// <summary>Gửi lệnh xếp một hàng khung (vd. đổi khoảng cách ở mini panel khung tên của bộ triển khai).</summary>
        public void Request(IEnumerable<long> handles)
        {
            if (AcApp.DocumentManager.MdiActiveDocument is null)
            {
                return;
            }

            List<long> list = handles.Distinct().ToList();
            if (list.Count < 2)
            {
                return;
            }

            bool queued = _pending != null;
            _pending = list;
            if (!queued)
            {
                _commands.Send(SheetsCommandNames.Arrange);
            }
        }

        public void Hide()
        {
            _handles = new List<long>();
            _owner = null;
            _window?.Hide();
        }

        public void Dispose()
        {
            _service.SheetsSelected -= OnSheetsSelected;
            _service.SheetSelected -= OnOther;
            _service.SelectionLeft -= OnOther;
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

        private void OnSheetsSelected(object? sender, IReadOnlyList<long> handles)
        {
            _owner = AcApp.DocumentManager.MdiActiveDocument;
            _handles = handles.ToList();
            double fallback = SheetRules.DefaultGap(_service.Items.Where(i => _handles.Contains(i.Handle)).Select(i => i.Frame.Scale));
            _viewModel.Load(ToolState.GetNumber(Commands.SheetsCommands.GapKey, 0), fallback);
            QuickPanelWindow window = Window();
            window.SetHeader("Sắp xếp khung", $"{_handles.Count} khung đã chọn", ArrangeIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            if (window.IsVisible)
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

            window.ShowNear(owner, x, y);
        }

        private void OnArrange(object? sender, EventArgs e)
        {
            if (_handles.Count < 2 || _owner is null || !ReferenceEquals(_owner, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            Request(_handles);
            QuickPanelWindow.FocusDrawing();
        }

        private static void OnGapChanged(object? sender, double gap) => ToolState.SetNumber(Commands.SheetsCommands.GapKey, gap); // nhớ trên máy (mục 22)

        private void OnOther(object? sender, EventArgs e)
        {
            if (_window?.IsVisible == true)
            {
                Hide();
            }
        }

        private void OnOther(object? sender, long handle) => OnOther(sender, EventArgs.Empty);

        private void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            _pending = null;
            Hide();
        }

        private void OnAnyShown(object? sender, EventArgs e)
        {
            if (_window != null && !ReferenceEquals(sender, _window) && _window.IsVisible)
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

            var window = new QuickPanelWindow { PanelWidth = 248, PositionKey = "sheet.arrange" };
            window.SetBody(new SheetArrangePanel(_viewModel));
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
