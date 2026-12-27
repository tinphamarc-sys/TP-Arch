using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Shortcuts;
using TPArch.Module.Interior.ViewModels;
using TPArch.Module.Interior.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Mini panel đồ nội thất — Đặt (<see cref="ShowPlace"/>, trong TPA_FURNITURE_PLACE) và Sửa (<see cref="ShowEdit"/>, bấm chọn đồ: TPA_FURNITURE_QUICKEDIT). Mọi lúc chỉ một bảng nhỏ.
    /// Sửa chỉ đổi món đang chọn; sau đó lệnh báo còn món nào cùng mã (<see cref="OfferSpread"/>) → nút "Áp cho N món … khác", người dùng bấm mới lan.
    /// </summary>
    internal sealed class FurnitureQuickPanelHost : IDisposable
    {
        private const string Icon = "M3,8 H17 V15 H3 Z M3,8 V5 H17 V8 M5,15 V17 M15,15 V17";
        private const short SpreadColor = 2; // vàng — các món sắp đổi, chỉ lúc rê lên nút
        private const int RoomDelay = 350;   // con trỏ đứng trong phòng ngần này mới đổi mục (lướt qua không đổi)

        private readonly ICommandSender _commands;
        private readonly FurnitureQuickViewModel _viewModel = new FurnitureQuickViewModel();
        private readonly DispatcherTimer _roomTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(RoomDelay) };
        private readonly TransientPreview _spreadGlow = new TransientPreview();
        private QuickPanelWindow? _window;
        private FurnitureQuickPanel? _view;
        private Mode _mode;
        private Action<FurnitureQuickPatch>? _placeChanged;
        private string? _cursorRoom;
        private bool _queueing;
        private Spread? _spread;
        private FurnitureChoice? _editing;
        private bool? _hintsOnPlan;

        public FurnitureQuickPanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            _viewModel.Spread.Requested += OnSpread;
            _viewModel.Spread.Hover += OnSpreadHover;
            _roomTimer.Tick += OnRoomTimer;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        private enum Mode
        {
            None,
            Place,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        public IReadOnlyList<long> EditingHandles { get; private set; } = Array.Empty<long>();

        public Document? Owner { get; private set; }

        /// <param name="drawn">Món trên con trỏ: mặt đang vẽ (mặt bằng, hoặc mặt đứng / mặt bên khi đặt trên mặt cắt, mặt đứng) và cao của hình đó.</param>
        public IDisposable ShowPlace(List<FurnitureChoice> choices, FurnitureChoice current, Furniture drawn, Action<FurnitureQuickPatch> changed)
        {
            ClearSpread();
            _mode = Mode.Place;
            _placeChanged = changed;
            _cursorRoom = null;
            _queueing = false;
            QuickPanelWindow window = Window();
            window.PositionKey = "furniture.place";
            _hintsOnPlan = null;
            _viewModel.LoadQueue(null);
            RefreshPlace(choices, current, drawn);
            Show(window);
            return new Closer(this);
        }

        /// <summary>Đồ đang rê đổi (ô hình, thư viện, cỡ, gõ số, mặt đang vẽ) → panel theo.</summary>
        public void RefreshPlace(List<FurnitureChoice> choices, FurnitureChoice current, Furniture drawn)
        {
            if (_mode == Mode.Place)
            {
                _viewModel.Load(false, choices, current, InteriorRuntime.FurnitureMirrored, drawn.View, drawn.Height);
                _window?.SetHeader("Đặt đồ", current.Name, Icon);
                bool plan = drawn.View == FurnitureView.Plan;
                if (_hintsOnPlan != plan)
                {
                    _hintsOnPlan = plan;
                    _window?.SetHints(new[]
                    {
                        (Key(ToolActions.Rotate), plan ? "xoay" : "đổi mặt"), (Key(ToolActions.Flip), "lật"), (Key(ToolActions.Distance), "số trên dim"),
                        (Key(ToolActions.Code1) + "–" + Key(ToolActions.Code5), "đổi món"), (Key(ToolActions.Library), "thư viện"), (Key(ToolActions.Sample), "lấy mẫu"), ("Space", "xong"),
                    });
                }
            }
        }

        /// <summary>Đang đặt đồ: đổi món ngay (hàng "vẽ ngay" trên tab). False = không trong lệnh đặt.</summary>
        public bool UseChoice(string id)
        {
            if (_mode != Mode.Place)
            {
                return false;
            }

            _placeChanged?.Invoke(new FurnitureQuickPatch { ChoiceId = id });
            return true;
        }

        /// <summary>Lật bằng phím F: ba mặt ở Nâng cao lật theo.</summary>
        public void ShowMirrored(bool mirrored) => _viewModel.Mirrored = mirrored;

        public void ShowQueue(FurnitureQueue? queue)
        {
            _queueing = queue != null;
            _viewModel.LoadQueue(queue);
        }

        /// <summary>Phím 1–5: món ở ô thứ <paramref name="index"/>.</summary>
        public string? QuickId(int index) => _viewModel.QuickId(index);

        public void ToggleLibrary() => _view?.ToggleLibrary();

        /// <summary>Con trỏ đang ở phòng nào của thư viện (null = ngoài mọi phòng). Đứng yên đủ lâu mới đổi mục; đang đặt lần lượt / đang tìm thì không.</summary>
        public void CursorRoom(string? room)
        {
            if (_mode != Mode.Place || room == _cursorRoom)
            {
                return;
            }

            _cursorRoom = room;
            _roomTimer.Stop();
            if (room != null)
            {
                _roomTimer.Start();
            }
        }

        public void ShowEdit(Document doc, IReadOnlyList<(long Handle, Furniture Item)> items, List<FurnitureChoice> choices)
        {
            if (items is null || items.Count == 0)
            {
                Hide();
                return;
            }

            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible;
            _mode = Mode.Edit;
            Owner = doc;
            List<long> handles = items.Select(i => i.Handle).ToList();
            if (!handles.SequenceEqual(EditingHandles))
            {
                InteriorRuntime.PendingFurniturePatch = null; // thay đổi chưa kịp chạy của món trước không áp nhầm sang món này
            }

            EditingHandles = handles;
            if (_spread != null && (items.Count != 1 || items[0].Handle != _spread.Handle))
            {
                ClearSpread(); // chọn món khác → thôi mời áp cho cả loạt
            }

            Furniture first = items[0].Item;
            QuickPanelWindow window = Window();
            window.PositionKey = "furniture.edit";
            window.SetHeader(items.Count > 1 ? $"{items.Count} đồ" : first.Code.Length > 0 ? first.Code : first.Name, first.Code.Length > 0 ? first.Name : first.SizeText, Icon);
            window.SetHints(items.Count == 1 ? new[] { ("Tab", "Số đo tới tường"), ("Esc", "Bỏ chọn") } : new[] { ("Esc", "Bỏ chọn") });
            _viewModel.LoadQueue(null);
            FurnitureChoice current = Choice(first);
            (bool mirrored, FurnitureModel? model) = Look(doc, items[0].Handle);
            FurnitureModel? library = choices.FirstOrDefault(c => c.Id == current.Id)?.Model;
            current.Model = model ?? (current.Source == FurnitureSource.Drawing ? FurnitureLibrary.BlockPicture(current.Key) : library?.Loose == true ? library : null);
            _editing = current;
            _viewModel.Load(true, choices, current, mirrored && first.View != FurnitureView.Side, first.View);
            if (!wasEditing)
            {
                Show(window);
            }
        }

        /// <summary>Cách sàn đo thật trên mặt cắt / mặt đứng của món đang chọn.</summary>
        public void ShowElevation(long handle, double value)
        {
            if (_mode == Mode.Edit && _editing != null && EditingHandles.Count == 1 && EditingHandles[0] == handle)
            {
                _viewModel.ShowElevation(value); // trước: bảng giữ cùng món này, đổi số của món trước thì bảng tưởng không có gì mới
                _editing.Elevation = value;
            }
        }

        /// <summary>
        /// Lệnh sửa vừa đổi MỘT món: còn các món cùng mã cũ → hiện nút "Áp cho N món … khác". Đổi tiếp trên cùng món → gộp các thông số đã đổi.
        /// </summary>
        /// <param name="others">Các món khác trong bản vẽ cùng khóa <paramref name="key"/>.</param>
        public void OfferSpread(long handle, string key, string label, FurnitureQuickPatch patch, Func<string, IReadOnlyList<long>> others)
        {
            Spread spread = _spread != null && _spread.Handle == handle ? _spread : new Spread(handle, key, label);
            spread.Patch = spread.Patch.Then(patch);
            spread.Targets = others(spread.Key).Where(h => h != handle).ToList();
            _spread = spread;
            int n = spread.Targets.Count;
            _viewModel.LoadSpread(n == 0 ? string.Empty : spread.Patch.ChoiceId != null ? $"Đổi luôn {n} món {spread.Label} khác" : $"Áp cho {n} món {spread.Label} khác");
        }

        public void ClearSpread()
        {
            _spread = null;
            _spreadGlow.Clear();
            _viewModel.LoadSpread(string.Empty);
        }

        public void Hide()
        {
            _mode = Mode.None;
            _placeChanged = null;
            _editing = null;
            FurnitureDisk.ForgetUndo();
            _roomTimer.Stop();
            EditingHandles = Array.Empty<long>();
            Owner = null;
            ClearSpread();
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
            _roomTimer.Stop();
            _spreadGlow.Dispose();
            _mode = Mode.None;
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

        private static string Key(string action) => ToolShortcuts.KeyName(action);

        /// <summary>Số đo THẬT của món trên bản vẽ (không phải số của mẫu).</summary>
        private static FurnitureChoice Choice(Furniture item) => new FurnitureChoice(item.Source, item.Key, item.Name, item.Category, item.Width, item.Depth)
        {
            Code = item.Code,
            Height = item.Height,
            Elevation = item.Elevation,
            Clear = item.Clear,
            Middle = item.Middle,
        };

        /// <summary>Món đang lật gương? Mẫu ba mặt đi kèm block của nó (block thường → null).</summary>
        private static (bool Mirrored, FurnitureModel? Model) Look(Document doc, long handle)
        {
            try
            {
                return doc.ReadOnly(tr => doc.Database.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference r
                    ? (r.ScaleFactors.X * r.ScaleFactors.Y < 0, FurnitureLibrary.ModelOf(tr, r.BlockTableRecord))
                    : (false, null));
            }
            catch (System.Exception)
            {
                return (false, null);
            }
        }

        private static void Show(QuickPanelWindow window)
        {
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

        private void OnRoomTimer(object? sender, EventArgs e)
        {
            _roomTimer.Stop();
            if (_mode == Mode.Place && !_queueing && !_viewModel.Searching && _cursorRoom != null && _cursorRoom != _viewModel.Room)
            {
                _viewModel.GoToRoom(_cursorRoom);
            }
        }

        private void OnAnyShown(object? sender, EventArgs e)
        {
            if (_window != null && !ReferenceEquals(sender, _window) && _mode != Mode.None)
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

            var window = new QuickPanelWindow { PanelWidth = 304 };
            _view = new FurnitureQuickPanel(_viewModel);
            window.SetBody(_view);
            window.EscapePressed = _view.Escape;
            window.CloseRequested += (sender, args) =>
            {
                if (_mode == Mode.Edit)
                {
                    try
                    {
                        AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<ObjectId>());
                    }
                    catch (System.Exception)
                    {
                        // Không bỏ chọn được.
                    }
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnChanged(object? sender, FurnitureQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                _placeChanged?.Invoke(patch);
            }
            else if (_mode == Mode.Edit && patch.Refresh)
            {
                if (Owner is Document doc && _editing != null) // chỉ đổi thư viện, không chạy lệnh nào trên bản vẽ
                {
                    _viewModel.Load(true, FurnitureLibrary.Choices(doc.Database), _editing, _viewModel.Mirrored, _viewModel.Drawn);
                }
            }
            else if (_mode == Mode.Edit)
            {
                Send(patch);
            }

            if (_mode != Mode.None && !_viewModel.StaysInPanel)
            {
                QuickPanelWindow.FocusDrawing();
            }
        }

        private void Send(FurnitureQuickPatch patch)
        {
            // Hai ô số đổi liền nhau trước khi lệnh kịp chạy → gộp, không mất ô đầu.
            FurnitureQuickPatch? waiting = InteriorRuntime.PendingFurniturePatch;
            InteriorRuntime.PendingFurniturePatch = waiting != null && waiting.HasValues && patch.HasValues && waiting.Targets is null && patch.Targets is null ? waiting.Then(patch) : patch;
            _commands.Send(InteriorCommandNames.FurnitureQuickEdit);
        }

        private void OnSpread(object? sender, EventArgs e)
        {
            if (_mode != Mode.Edit || _spread is null || _spread.Targets.Count == 0)
            {
                return;
            }

            FurnitureQuickPatch patch = _spread.Patch.Then(new FurnitureQuickPatch());
            patch.Targets = _spread.Targets;
            ClearSpread();
            Send(patch);
            QuickPanelWindow.FocusDrawing();
        }

        /// <summary>Rê lên nút phạm vi: khung các món sắp đổi hiện vàng — hình tạm, rời nút là mất.</summary>
        private void OnSpreadHover(object? sender, bool over)
        {
            _spreadGlow.Clear();
            if (!over || _spread is null || !(Owner is Document doc) || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            try
            {
                IReadOnlyList<long> targets = _spread.Targets;
                List<PlacedFurniture> shapes = doc.ReadOnly(tr =>
                {
                    var found = new List<PlacedFurniture>();
                    foreach (long handle in targets.Take(200))
                    {
                        if (doc.Database.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                            && FurnitureStore.TryReadAny(tr, reference) is Furniture item && FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord) is FurnitureBox box)
                        {
                            found.Add(FurnitureSurroundings.Placed(reference, box));
                        }
                    }

                    return found;
                });
                foreach (PlacedFurniture shape in shapes)
                {
                    _spreadGlow.Add(EntityFactory.CreatePolyline(shape.Corners, true), SpreadColor);
                }
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Warn("Không tô được các món cùng mã: " + ex.Message);
            }
        }

        /// <summary>Lời mời áp cho các món cùng mã sau khi sửa một món.</summary>
        private sealed class Spread
        {
            public Spread(long handle, string key, string label)
            {
                Handle = handle;
                Key = key;
                Label = label;
            }

            public long Handle { get; }

            /// <summary>Khóa món LÚC ĐẦU (trước khi đổi sang mẫu khác).</summary>
            public string Key { get; }

            public string Label { get; }

            public FurnitureQuickPatch Patch { get; set; } = new FurnitureQuickPatch();

            public IReadOnlyList<long> Targets { get; set; } = Array.Empty<long>();
        }

        private sealed class Closer : IDisposable
        {
            private readonly FurnitureQuickPanelHost _host;

            public Closer(FurnitureQuickPanelHost host)
            {
                _host = host;
            }

            public void Dispose()
            {
                if (_host._mode == Mode.Place)
                {
                    _host.Hide();
                }
            }
        }
    }
}
