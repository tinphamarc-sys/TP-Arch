using System;
using TPArch.Core.Feedback;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Màu nhóm nút trên palette (giao diện kiểu C — người dùng duyệt 15/12, spec docs/specs/ui/design-system.md mục "Nút lệnh trên tab"). Từ 15/12 (lượt 2) MỌI nhóm
    /// dùng màu nhấn cam (người dùng: "đồng bộ sang tone cam") — mã nhóm giữ để đổi lại được ở một chỗ. Màu là TOKEN theo theme (<see cref="Color"/>), view không viết hex. Mỗi màu có hai nền dịu pha với Surface: <see cref="Soft"/> (ô icon,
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
        public const string Floor = "floor";
        public const string Normalize = "normalize";
        public const string Edit = "edit";
        public const string Notes = "notes";
        public const string Model3d = "model3d";

        /// <summary>Mọi mã màu nhóm.</summary>
        public static readonly string[] All = { Accent, Wall, Door, Structure, Interior, Floor, Ceiling, Normalize, Edit, Notes, Model3d };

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

            // Người dùng 15/12 (lượt 2): "chuyển hết toàn bộ các nút của tool đồng bộ sang tone cam" — mọi nhóm dùng màu nhấn. Mã nhóm giữ (dữ liệu bảng lệnh), chỉ còn MỘT màu.
            return theme.Accent;
        }

        /// <summary>Nền dịu: ô icon trên nút, nền nút đang sáng (màu nhóm ~10 % trên Surface — 15/12 lượt 6 giảm từ 14 %: người dùng "giảm độ ám cam nâu").</summary>
        public static ThemeColor Soft(ThemeColors theme, string? tone) => ThemeColor.Mix(theme.Surface, Color(theme, tone), 0.10);

        /// <summary>Viền nút nổi bật đầu nhóm (màu nhóm ~40 % trên Surface).</summary>
        public static ThemeColor Line(ThemeColors theme, string? tone) => ThemeColor.Mix(theme.Surface, Color(theme, tone), 0.4);
    }
}
