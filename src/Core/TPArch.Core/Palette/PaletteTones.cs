using System;
using TPArch.Core.Feedback;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Màu nhóm nút trên palette (giao diện kiểu C — người dùng duyệt 15/12, spec docs/specs/ui/design-system.md mục "Nút lệnh trên tab"). Tab Vẽ mỗi nhóm một màu
    /// (Tường xanh ngọc, Cửa xanh dương, Kết cấu đỏ, Nội thất xanh lá, Trần tím, Chuẩn hóa vàng, Sửa xám); tab khác dùng màu nhấn cam (Triển khai: Chú thích
    /// xanh ngọc, 3D tím). Màu là TOKEN theo theme (<see cref="Color"/>), view không viết hex. Mỗi màu có hai nền dịu pha với Surface: <see cref="Soft"/> (ô icon,
    /// nền nút nổi bật) và <see cref="Line"/> (viền nút nổi bật). Test <c>PaletteTonesTests</c>: chữ tên nhóm đọc được trên nền mọi theme.
    /// </summary>
    public static class PaletteTones
    {
        public const string Accent = "accent";
        public const string Wall = "wall";
        public const string Door = "door";
        public const string Structure = "structure";
        public const string Interior = "interior";
        public const string Ceiling = "ceiling";
        public const string Normalize = "normalize";
        public const string Edit = "edit";
        public const string Notes = "notes";
        public const string Model3d = "model3d";

        /// <summary>Mọi mã màu nhóm.</summary>
        public static readonly string[] All = { Accent, Wall, Door, Structure, Interior, Ceiling, Normalize, Edit, Notes, Model3d };

        /// <summary>Mã chuẩn (chữ thường); mã lạ / rỗng → <see cref="Accent"/>.</summary>
        public static string NormalizeId(string? tone)
        {
            string value = (tone ?? string.Empty).Trim().ToLowerInvariant();
            return Array.IndexOf(All, value) >= 0 ? value : Accent;
        }

        /// <summary>Màu chính của nhóm theo theme: chữ tên nhóm, icon, viền rê chuột.</summary>
        public static ThemeColor Color(ThemeColors theme, string? tone)
        {
            if (theme is null)
            {
                throw new ArgumentNullException(nameof(theme));
            }

            bool light = !theme.IsDark;
            switch (NormalizeId(tone))
            {
                case Wall:
                case Notes:
                    return ThemeColor.Parse(light ? "#0B7A83" : "#39C5CF");
                case Door:
                    return ThemeColor.Parse(light ? "#2563EB" : "#4493F8");
                case Structure:
                    return ThemeColor.Parse(light ? "#C42B2B" : "#F85149");
                case Interior:
                    return ThemeColor.Parse(light ? "#2E7D3A" : "#4CB872");
                case Ceiling:
                case Model3d:
                    return ThemeColor.Parse(light ? "#7C3AED" : "#A371F7");
                case Normalize:
                    return ThemeColor.Parse(light ? "#8A5700" : "#E3B341");
                case Edit:
                    return theme.TextMuted;
                default:
                    return theme.Accent;
            }
        }

        /// <summary>Nền dịu: ô icon trên nút, nền nút nổi bật đầu nhóm (màu nhóm ~14 % trên Surface).</summary>
        public static ThemeColor Soft(ThemeColors theme, string? tone) => ThemeColor.Mix(theme.Surface, Color(theme, tone), 0.14);

        /// <summary>Viền nút nổi bật đầu nhóm (màu nhóm ~40 % trên Surface).</summary>
        public static ThemeColor Line(ThemeColors theme, string? tone) => ThemeColor.Mix(theme.Surface, Color(theme, tone), 0.4);
    }
}
