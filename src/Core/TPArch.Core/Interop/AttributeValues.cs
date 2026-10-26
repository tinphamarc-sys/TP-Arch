using System;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Đọc số liệu từ chữ thuộc tính đối tác gõ tay (spec interop, bộ áp): "900x2200", "1.200", "±0.000", "+3.600"… Không đọc được → false
    /// (bộ áp cảnh báo, không áp). Thuần — test <c>AttributeValuesTests</c>.
    /// </summary>
    public static class AttributeValues
    {
        /// <summary>Số mm: "900", "900mm", "1.200" / "1,200" (dấu ngăn nghìn), "1200.5". Rỗng / chữ → false.</summary>
        public static bool TryParseNumber(string? text, out double value)
        {
            value = 0;
            string s = Clean(text).ToLowerInvariant();
            if (s.EndsWith("mm", StringComparison.Ordinal))
            {
                s = s.Substring(0, s.Length - 2).Trim();
            }

            if (s.Length == 0)
            {
                return false;
            }

            // "1.200" / "1,200" (đúng 3 số sau dấu, một dấu) = ngăn nghìn kiểu VN; "1200.5" / "1200,5" = thập phân.
            int dots = s.Count(c => c == '.' || c == ',');
            if (dots == 1)
            {
                int at = s.IndexOfAny(new[] { '.', ',' });
                string tail = s.Substring(at + 1);
                s = tail.Length == 3 && tail.All(char.IsDigit) && at > 0 ? s.Remove(at, 1) : s.Replace(',', '.');
            }
            else if (dots > 1)
            {
                s = s.Replace(".", string.Empty).Replace(",", string.Empty);
            }

            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        /// <summary>Kích thước "rộng x cao": "900x2200", "900 X 2200", "900×2200", "900*2200". Hai số dương.</summary>
        public static bool TryParseSize(string? text, out double width, out double height)
        {
            width = 0;
            height = 0;
            string s = Clean(text);
            string[] parts = s.Split(new[] { 'x', 'X', '×', '*' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 2 && TryParseNumber(parts[0], out width) && TryParseNumber(parts[1], out height) && width > 0 && height > 0;
        }

        /// <summary>
        /// Cao độ ghi theo mét → mm: "±0.000" / "%%p0.000" → 0, "+3.600" → 3600, "-0.450" → −450, "3,600" → 3600. Chữ không phải cao độ → false.
        /// </summary>
        public static bool TryParseLevel(string? text, out double millimetres)
        {
            millimetres = 0;
            string s = Clean(text).Replace("%%p", string.Empty).Replace("%%P", string.Empty).Replace("±", string.Empty).Replace(" ", string.Empty);
            if (s.EndsWith("m", StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(0, s.Length - 1);
            }

            s = s.Replace(',', '.');
            if (s.Length == 0 || !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double metres))
            {
                return false;
            }

            millimetres = Math.Round(metres * 1000, 3);
            return true;
        }

        private static string Clean(string? text) => (text ?? string.Empty).Trim();
    }
}
