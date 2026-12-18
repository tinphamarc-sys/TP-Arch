using System;
using System.Globalization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Đọc số gõ trong ô nhập ngay trên ô layer / vật liệu của tab ⚙ Tiêu chuẩn (người dùng 17/12: ô nhập trong menu chuột phải không gõ được trong AutoCAD → chuyển ô
    /// nhập lên chính ô layer / vật liệu, spec settings/material-tiles.md "lượt 6"). Nhận "2,5" như "2.5" (dấu thập phân kiểu Việt), bỏ khoảng trắng và đơn vị gõ kèm
    /// (mm, %, °, độ). Sai → false, ô giữ số cũ.
    /// </summary>
    public static class TileFieldInput
    {
        /// <summary>Số thực: "2", "2.5", "2,5", " 2 mm", "45°", "-30". Hai dấu phẩy / chữ / rỗng → false.</summary>
        public static bool TryNumber(string? text, out double value)
        {
            value = 0;
            string s = (text ?? string.Empty).Replace(" ", string.Empty).Trim().ToLowerInvariant();
            foreach (string unit in new[] { "mm", "%", "°", "độ" })
            {
                if (s.EndsWith(unit, StringComparison.Ordinal))
                {
                    s = s.Substring(0, s.Length - unit.Length);
                    break;
                }
            }

            if (s.IndexOf(',') >= 0)
            {
                if (s.IndexOf('.') >= 0 || s.IndexOf(',') != s.LastIndexOf(','))
                {
                    return false;
                }

                s = s.Replace(',', '.');
            }

            return s.Length > 0
                && double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
                && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Mật độ hatch (khoảng nét khi in, mm): số dương.</summary>
        public static bool TrySpacing(string? text, out double spacing) => TryNumber(text, out spacing) && spacing > 0;

        /// <summary>Góc hatch (độ), quy về −360…360 (giữ dấu như người dùng gõ).</summary>
        public static bool TryAngle(string? text, out double angle)
        {
            if (!TryNumber(text, out angle))
            {
                return false;
            }

            angle %= 360;
            return true;
        }

        /// <summary>Độ trong suốt layer 0–90 %: làm tròn, kẹp vào khoảng cho phép (<see cref="LayerStyles.ClampTransparency"/>).</summary>
        public static bool TryTransparency(string? text, out int percent)
        {
            percent = 0;
            if (!TryNumber(text, out double value))
            {
                return false;
            }

            percent = LayerStyles.ClampTransparency((int)Math.Round(value, MidpointRounding.AwayFromZero));
            return true;
        }

        /// <summary>Độ giãn nét layer (hệ số nhân: "0,5", "2", "x2", "×0.5"): số dương, kẹp <see cref="LayerStyles.MinLinetypeFactor"/>–<see cref="LayerStyles.MaxLinetypeFactor"/>.</summary>
        public static bool TryLinetypeFactor(string? text, out double factor)
        {
            string s = (text ?? string.Empty).Trim().Trim('x', 'X', '×').Trim();
            if (!TryNumber(s, out factor) || factor <= 0)
            {
                factor = 1;
                return false;
            }

            factor = LayerStyles.LinetypeFactor(factor);
            return true;
        }

        /// <summary>Số hiện trong ô / menu: tối đa 3 chữ số lẻ, dấu chấm ("2.5", "45").</summary>
        public static string Format(double value) => Math.Round(value, 3).ToString("0.###", CultureInfo.InvariantCulture);
    }
}
