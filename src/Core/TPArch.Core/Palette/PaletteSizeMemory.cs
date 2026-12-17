using System;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Nhớ cỡ khung palette TP-Arch (người dùng chốt 17/12: "khi chỉnh kích thước tab của tool thì phải nhớ lại"): cỡ đã lưu → cỡ đặt lại lúc mở, không nhỏ hơn cỡ tối thiểu
    /// của palette, không lớn hơn màn hình (file ui.json chép từ máy màn hình to sang máy nhỏ). Số hỏng / chưa lưu → null (để AutoCAD tự đặt).
    /// </summary>
    public static class PaletteSizeMemory
    {
        /// <summary>Cỡ đặt lại: <paramref name="width"/> × <paramref name="height"/> (pixel) kẹp trong [tối thiểu, màn hình]; null khi chưa lưu / không dùng được.</summary>
        public static (int Width, int Height)? Restore(int? width, int? height, int minWidth, int minHeight, int screenWidth, int screenHeight)
        {
            if (width is null || height is null || width.Value <= 0 || height.Value <= 0)
            {
                return null;
            }

            int maxWidth = Math.Max(minWidth, screenWidth);
            int maxHeight = Math.Max(minHeight, screenHeight);
            return (Clamp(width.Value, minWidth, maxWidth), Clamp(height.Value, minHeight, maxHeight));
        }

        /// <summary>Có nên ghi cỡ mới không: khác cỡ đã lưu và hợp lệ (palette thu nhỏ / ẩn báo 0 → bỏ qua).</summary>
        public static bool ShouldSave(int? savedWidth, int? savedHeight, int width, int height) =>
            width > 0 && height > 0 && (savedWidth != width || savedHeight != height);

        private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
    }
}
