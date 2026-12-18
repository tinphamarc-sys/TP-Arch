using System;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Abstractions;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Mini panel hốc tường (spec walls/niche.md) — hai chế độ, cùng bố cục (AGENTS mục 32):
    ///  - Đặt (<see cref="ShowPlace"/>, trong <c>TPA_NICHE_ADD</c> lần đầu hoặc phím K): đổi số → hốc đang rê đổi theo, số nhớ trên máy cho lần sau;
    ///  - Sửa (<see cref="ShowEdit"/>, bấm chọn MỘT hốc khi không có lệnh): đổi ô = lệnh <c>TPA_NICHE_EDIT</c> (một bước UNDO).
    /// Mọi lúc chỉ một bảng nhỏ.
    /// </summary>
    internal sealed class NichePanelHost : IDisposable
    {
        private const string NicheIcon = "M2,6 H7 V10.5 H13 V6 H18 M2,14 H18 M7,6 H13";

        private readonly ICommandSender _commands;
        private readonly NicheQuickViewModel _viewModel = new NicheQuickViewModel();
        private QuickPanelWindow? _window;
        private Mode _mode;
        private Action<NicheQuickPatch>? _placeChanged;

        public NichePanelHost(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            _viewModel.Changed += OnChanged;
            QuickPanelWindow.AnyShown += OnAnyShown;
        }

        private enum Mode
        {
            None,
            Place,
            Edit,
        }

        public bool IsEditing => _mode == Mode.Edit;

        public bool IsPlacing => _mode == Mode.Place;

        /// <summary>Hốc đang sửa (handle bản chèn).</summary>
        public long Handle { get; private set; }

        public Document? Owner { get; private set; }

        /// <summary>Thay đổi chờ lệnh <c>TPA_NICHE_EDIT</c> lấy ra.</summary>
        public NicheQuickPatch? Pending { get; set; }

        /// <summary>Bảng lúc đặt hốc; <paramref name="changed"/> chạy mỗi khi đổi một ô. Dispose = ẩn.</summary>
        public IDisposable ShowPlace(WallNiche niche, Action<NicheQuickPatch> changed)
        {
            _mode = Mode.Place;
            _placeChanged = changed;
            QuickPanelWindow window = Window();
            window.PositionKey = "wall.niche.place";
            window.SetHeader("Đặt hốc", "gõ số + Enter", NicheIcon);
            window.SetHints(new[] { ("F", "Lật mặt"), ("K", "Kích thước"), ("Enter", "Xong") });
            _viewModel.Load(false, niche);
            if (!window.IsVisible)
            {
                Show(window);
            }

            return new Closer(this, Mode.Place);
        }

        /// <summary>Cập nhật số trên bảng đặt (sau khi lật / đổi từ dòng lệnh).</summary>
        public void RefreshPlace(WallNiche niche)
        {
            if (_mode == Mode.Place && niche != null)
            {
                _viewModel.Load(false, niche);
            }
        }

        public void ShowEdit(Document doc, long handle, WallNiche niche)
        {
            bool wasEditing = _mode == Mode.Edit && _window != null && _window.IsVisible && Handle == handle;
            WallsRuntime.Panel?.Hide();
            WallsRuntime.DoorPanel?.Hide();
            WallsRuntime.SeenPanel?.Hide();
            _mode = Mode.Edit;
            Owner = doc;
            Handle = handle;
            QuickPanelWindow window = Window();
            window.PositionKey = "wall.niche.edit";
            string title = string.IsNullOrWhiteSpace(niche.Name) ? "Hốc tường" : "Hốc " + niche.Name;
            window.SetHeader(title, $"{niche.Width:0}×{niche.Height:0} · bậu {niche.Sill:0}", NicheIcon);
            window.SetHints(new[] { ("Esc", "Bỏ chọn") });
            _viewModel.Load(true, niche);
            if (!wasEditing)
            {
                Show(window);
            }
        }

        public void Hide()
        {
            _mode = Mode.None;
            _placeChanged = null;
            Handle = 0;
            Owner = null;
            _window?.Hide();
        }

        public void Dispose()
        {
            QuickPanelWindow.AnyShown -= OnAnyShown;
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
                // Không lấy được cửa sổ chính: bảng vẫn hiện.
            }

            window.ShowNear(owner, x, y);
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

            var window = new QuickPanelWindow { PanelWidth = 268 };
            window.SetBody(new NicheQuickPanel(_viewModel));
            window.CloseRequested += (sender, args) =>
            {
                if (_mode == Mode.Edit)
                {
                    try
                    {
                        AcApp.DocumentManager.MdiActiveDocument?.Editor.SetImpliedSelection(Array.Empty<Autodesk.AutoCAD.DatabaseServices.ObjectId>());
                    }
                    catch (System.Exception)
                    {
                        // Không bỏ chọn được: người dùng nhấn Esc trên bản vẽ.
                    }
                }

                Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnChanged(object? sender, NicheQuickPatch patch)
        {
            if (_mode == Mode.Place)
            {
                _placeChanged?.Invoke(patch);
                QuickPanelWindow.FocusDrawing();
                return;
            }

            if (_mode == Mode.Edit)
            {
                Pending = patch;
                _commands.Send(WallCommandNames.NicheEdit);
                QuickPanelWindow.FocusDrawing();
            }
        }

        private sealed class Closer : IDisposable
        {
            private readonly NichePanelHost _host;
            private readonly Mode _mode;

            public Closer(NichePanelHost host, Mode mode)
            {
                _host = host;
                _mode = mode;
            }

            public void Dispose()
            {
                if (_host._mode == _mode)
                {
                    _host.Hide();
                }
            }
        }
    }
}
