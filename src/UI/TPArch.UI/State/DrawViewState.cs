using System;
using TPArch.Core.Palette;

namespace TPArch.UI.State
{
    /// <summary>
    /// Hình đang vẽ — mặt bằng / mặt cắt / mặt đứng (Core <see cref="DrawViews"/>, spec docs/specs/ui/draw-any-view.md): MỘT lựa chọn chung cho mọi lệnh vẽ, đổi bằng từ khóa
    /// M / C / D trên dòng lệnh; lệnh sau vẽ tiếp ở hình đó. Chỉ nhớ trong phiên AutoCAD: tab không còn nút báo hình đang chọn (người dùng 28/12), mở AutoCAD lần sau luôn từ mặt bằng.
    /// </summary>
    public static class DrawViewState
    {
        private static string _current = DrawViews.Plan;

        /// <summary>Hình vừa đổi (từ khóa trong lệnh vẽ, bảng nhỏ) — gọi trên luồng giao diện.</summary>
        public static event EventHandler? Changed;

        public static string Current
        {
            get => _current;
            set
            {
                string view = DrawViews.Normalize(value);
                if (view != _current)
                {
                    _current = view;
                    Changed?.Invoke(null, EventArgs.Empty);
                }
            }
        }
    }
}
