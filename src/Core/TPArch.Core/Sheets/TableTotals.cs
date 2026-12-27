using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace TPArch.Core.Sheets
{
    /// <summary>
    /// Dòng tổng cộng đúng những số đang thấy trên bảng: số người dùng gõ đè lên ô của tool, số trên dòng người dùng thêm (spec interop "Bảng: sửa tay"). Thuần,
    /// test <c>TableTotalsTests</c>.
    /// </summary>
    public static class TableTotals
    {
        /// <summary>Số lẻ nhiều nhất ở dòng tổng.</summary>
        private const int MostDecimals = 3;

        /// <summary>Một số, có thể kèm đơn vị viết liền sau (12 m², 9 cái). Còn chữ số nào khác ("3x4", "D12") thì không phải một số.</summary>
        private static readonly Regex Shape = new Regex(
            @"^(?<sign>[+-]?)(?<head>\d{1,3}(?: \d{3})+|\d+)(?:(?<mark>[.,])(?<part>\d+))*\s*(?:[\p{L}(%][^\d]*)?$", RegexOptions.CultureInvariant);

        private static readonly Regex Nothing = new Regex(@"^[\s\-–—]*$", RegexOptions.CultureInvariant);

        private static readonly Regex Spaced = new Regex(@"\d \d{3}(?!\d)", RegexOptions.CultureInvariant);

        /// <summary>Số dài hơn thế là số hiệu, số điện thoại, không phải số lượng hay tiền.</summary>
        private const int MostDigits = 15;

        /// <summary>"Tổng", "Cộng", "Trong đó" ở đầu ô, cả khi bộ gõ tách rời dấu.</summary>
        private static readonly Regex Sum = new Regex(
            @"^\s*(t(ổ|ô\u0309|o\u0302\u0309)ng|c(ộ|ô\u0323|o\u0323\u0302)ng|trong đ(ó|o\u0301))(?![\p{L}\p{M}])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>Tổng của một cột theo số đang thấy.</summary>
        /// <param name="tool">Tổng theo mô hình; không phải một số (cột không cộng) thì để nguyên.</param>
        /// <param name="cells">Ô của cột đó ở các dòng được cộng: chữ đang thấy + chữ của tool (null = dòng người dùng thêm).</param>
        /// <param name="summed">Cột có tổng dù ô tổng của tool đang trống.</param>
        public static string Of(string? tool, IEnumerable<(string Shown, string? Tool)> cells, bool summed = false)
        {
            string plain = tool ?? string.Empty;
            if ((!summed && Nothing.IsMatch(plain)) || !TryRead(plain, false, out decimal sum, out int decimals))
            {
                return plain;
            }

            bool whole = decimals == 0;
            bool spaced = Spaced.IsMatch(plain);
            bool changed = false;
            foreach ((string shown, string? own) in cells.Where(c => c.Shown != c.Tool))
            {
                decimal before = 0;
                if (!TryRead(shown, whole, out decimal value, out int places) || (own != null && !TryRead(own, whole, out before, out _)) || value == before)
                {
                    continue; // chữ không phải số ("theo thực tế"): tính theo số của tool
                }

                sum += value - before;
                decimals = Math.Max(decimals, Math.Min(MostDecimals, places));
                spaced |= Spaced.IsMatch(shown) || (own != null && Spaced.IsMatch(own));
                changed = true;
            }

            return !changed ? plain
                : spaced ? sum.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture).Replace(',', ' ')
                : sum.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        /// <summary>Dòng người dùng thêm đã là một phép cộng, hay kể lại một phần ("Cộng tầng 1", "TỔNG CỘNG", "Trong đó gạch đặc"): cộng nữa thành hai lần.</summary>
        public static bool IsSum(IEnumerable<string> row) => row.Any(t => Sum.IsMatch(t));

        /// <summary>
        /// Đọc số người dùng gõ: 12.5 hay 12,5; 1 234 567, 1.234.567 hay 1,234,567. Ô trống, gạch ngang = 0.
        /// </summary>
        /// <param name="whole">Cột đếm chẵn (cái, đồng): một dấu mà sau nó đúng ba chữ số là dấu nghìn (1.500 = một nghìn rưỡi).</param>
        public static bool TryRead(string? text, bool whole, out decimal value, out int decimals)
        {
            (value, decimals) = (0, 0);
            string plain = (text ?? string.Empty).Replace('\u00A0', ' ').Trim();
            if (Nothing.IsMatch(plain))
            {
                return true;
            }

            Match match = Shape.Match(plain);
            if (!match.Success)
            {
                return false;
            }

            string head = match.Groups["head"].Value;
            List<string> parts = match.Groups["part"].Captures.Cast<Capture>().Select(c => c.Value).ToList();
            List<string> marks = match.Groups["mark"].Captures.Cast<Capture>().Select(c => c.Value).ToList();
            string tail = string.Empty;
            if (parts.Count > 0 && marks.Count(m => m == marks[marks.Count - 1]) == 1 && !(whole && parts.Count == 1 && parts[0].Length == 3 && head.Length <= 3 && head != "0"))
            {
                tail = parts[parts.Count - 1];
                parts.RemoveAt(parts.Count - 1);
                marks.RemoveAt(marks.Count - 1);
            }

            if ((parts.Count > 0 && (head.Length > 3 || marks.Distinct().Count() > 1 || parts.Any(p => p.Length != 3))) || plain.Count(char.IsDigit) > MostDigits)
            {
                return false; // ngày tháng, số hiệu: 12.10.2026
            }

            decimals = tail.Length;
            return decimal.TryParse(
                match.Groups["sign"].Value + head.Replace(" ", string.Empty) + string.Concat(parts) + "." + (tail.Length > 0 ? tail : "0"),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
        }
    }
}
