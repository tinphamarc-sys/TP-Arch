using System.Globalization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Màu riêng của ô vật liệu (<see cref="MaterialDefinition.Color"/> — người dùng chốt 17/12 lượt 5, spec settings/material-tiles.md): ByLayer (mặc định), ByBlock hoặc màu
    /// Index 1–255 như hộp màu AutoCAD. Đổi ra chữ trên menu và giá trị biến HPCOLOR của lệnh HATCH.
    /// </summary>
    public static class MaterialColors
    {
        /// <summary>Theo màu layer (số ACI 256 của AutoCAD) — mặc định.</summary>
        public const short ByLayer = 256;

        /// <summary>Theo màu block (số ACI 0).</summary>
        public const short ByBlock = 0;

        /// <summary>0 (ByBlock), 1–255 (Index) hoặc 256 (ByLayer).</summary>
        public static bool IsValid(short color) => color >= ByBlock && color <= ByLayer;

        /// <summary>Chữ mờ bên phải dòng Màu của menu: "ByLayer", "ByBlock", "Màu 1"… (số lạ → ByLayer).</summary>
        public static string Label(short color) =>
            !IsValid(color) || color == ByLayer ? "ByLayer"
            : color == ByBlock ? "ByBlock"
            : "Màu " + color.ToString(CultureInfo.InvariantCulture);

        /// <summary>Giá trị gán biến HPCOLOR khi chạy HATCH từ ô vật liệu: "BYLAYER", "BYBLOCK" hoặc số Index (số lạ → BYLAYER).</summary>
        public static string HatchVariable(short color) =>
            !IsValid(color) || color == ByLayer ? "BYLAYER"
            : color == ByBlock ? "BYBLOCK"
            : color.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Hatch mới đã ra đúng màu cần chưa (khỏi đổi HPCOLOR — AGENTS mục 20, đổi biến ít nhất có thể): HPCOLOR = "." (dùng màu hiện hành) hoặc rỗng → xét CECOLOR; so không phân biệt
        /// hoa thường, bỏ khoảng trắng.
        /// </summary>
        /// <param name="hatchColor">Giá trị HPCOLOR đang đặt.</param>
        /// <param name="currentColor">Giá trị CECOLOR (màu hiện hành).</param>
        public static bool SameHatchVariable(string? hatchColor, string? currentColor, short color)
        {
            string effective = (hatchColor ?? string.Empty).Trim();
            if (effective.Length == 0 || effective == UseCurrent)
            {
                effective = (currentColor ?? string.Empty).Trim();
            }

            return string.Equals(effective, HatchVariable(color), System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Giá trị HPCOLOR "dùng màu hiện hành" của AutoCAD.</summary>
        public const string UseCurrent = ".";
    }
}
