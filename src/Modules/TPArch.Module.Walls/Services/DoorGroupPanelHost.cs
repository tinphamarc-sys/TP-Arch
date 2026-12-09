using System;
using TPArch.Core.Project;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Mini panel "Nhóm cửa" trong lúc lệnh <c>TPA_XREF_DOORS</c> chờ người dùng duyệt nhóm (V7-3b, spec docs/specs/project/normalize.md mục 3). Sống trong MỘT lần chạy lệnh
    /// (lệnh tạo, <see cref="Dispose"/> khi xong / Esc). Đổi ô → <paramref name="changed"/> chạy ngay trên luồng giao diện (lệnh đang đứng ở lời nhắc) — hàm đó chỉ đổi dữ liệu
    /// nhóm + hình tạm, không ghi bản vẽ. Nút Nhận → <paramref name="accept"/> (gửi từ khóa cho lời nhắc).
    /// </summary>
    internal sealed class DoorGroupPanelHost : IDisposable
    {
        private const string DoorIcon = "M5,17 V3 H15 V17 M5,17 H15 M12.5,10 H12.6";

        private readonly DoorGroupQuickViewModel _viewModel = new DoorGroupQuickViewModel();
        private readonly Action<DoorGroupPatch> _changed;
        private QuickPanelWindow? _window;
        private bool _shown;

        public DoorGroupPanelHost(Action<DoorGroupPatch> changed, Action accept)
        {
            _changed = changed ?? throw new ArgumentNullException(nameof(changed));
            if (accept is null)
            {
                throw new ArgumentNullException(nameof(accept));
            }

            _viewModel.Changed += OnChanged;
            _viewModel.AcceptRequested += (sender, args) =>
            {
                QuickPanelWindow.FocusDrawing();
                accept();
            };
        }

        /// <summary>Hiện (lần đầu ở chỗ con trỏ / chỗ đã kéo tới lần trước) và nạp nhóm đang chọn.</summary>
        public void Show(XrefDoorGroup group, string? error = null)
        {
            WallsRuntime.Panel?.Hide();
            WallsRuntime.DoorPanel?.Hide();
            WallsRuntime.SeenPanel?.Hide();
            QuickPanelWindow window = Window();
            window.SetHeader(group.Skip ? "Nhóm bỏ qua" : "Nhóm cửa " + group.Code, "chuẩn hóa cửa", DoorIcon);
            _viewModel.Load(group, XrefDoorClusters.Label(group.Sample), error);
            if (_shown && window.IsVisible)
            {
                return;
            }

            _shown = true;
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

        public void Dispose()
        {
            _viewModel.Changed -= OnChanged;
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

        private QuickPanelWindow Window()
        {
            if (_window != null)
            {
                return _window;
            }

            var window = new QuickPanelWindow { PanelWidth = 268, PositionKey = "xref.doors" };
            window.SetBody(new DoorGroupQuickPanel(_viewModel));
            window.SetHints(new[] { ("Bấm cửa", "chọn nhóm"), ("Quét", "thêm / bớt"), ("Enter", "nhận") });
            window.CloseRequested += (sender, args) =>
            {
                window.Hide(); // đóng bảng không hủy lệnh — Enter vẫn nhận, bấm một cửa là bảng hiện lại
                _shown = false;
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }

        private void OnChanged(object? sender, DoorGroupPatch patch)
        {
            _changed(patch);
            QuickPanelWindow.FocusDrawing(); // gõ xong một ô → phím trở lại bản vẽ
        }
    }
}
