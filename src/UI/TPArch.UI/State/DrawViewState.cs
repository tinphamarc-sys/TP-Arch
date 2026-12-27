using System;
using TPArch.Core.Palette;

namespace TPArch.UI.State
{
    /// <summary>
    /// Hình đang vẽ — mặt bằng / mặt cắt / mặt đứng (Core <see cref="DrawViews"/>, spec docs/specs/ui/draw-any-view.md): MỘT lựa chọn chung cho nút gạt trên tab và mọi lệnh vẽ, nhớ trên máy.
    /// </summary>
    public static class DrawViewState
    {
        /// <summary>Hình vừa đổi (nút gạt trên tab, hoặc từ khóa Hình trong lệnh) — gọi trên luồng giao diện.</summary>
        public static event EventHandler? Changed;

        public static string Current
        {
            get => DrawViews.Normalize(ToolState.GetString(DrawViews.StateKey, DrawViews.Plan));
            set
            {
                string view = DrawViews.Normalize(value);
                if (view != Current)
                {
                    ToolState.SetString(DrawViews.StateKey, view);
                    Changed?.Invoke(null, EventArgs.Empty);
                }
            }
        }
    }
}
