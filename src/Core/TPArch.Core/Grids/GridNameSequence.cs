using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Dãy tên trục cho bảng lưới v2 (spec grid-v2 mục Giao diện 7): "6" → 6, 7, 8; "E" → E, F, G (bỏ I, O); "X1" → X1, X2; "2a" → 2a, 2b.
    /// Nhóm mới đánh TIẾP tên cùng loại (<see cref="NextNumber"/>, <see cref="NextLetter"/>); trục phụ "2a" (<see cref="SubName"/>).
    /// </summary>
    public static class GridNameSequence
    {
        private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ";

        /// <summary><paramref name="count"/> tên bắt đầu từ <paramref name="start"/> (trống → 1, 2, 3…).</summary>
        public static List<string> From(string? start, int count)
        {
            var names = new List<string>(Math.Max(count, 0));
            string current = string.IsNullOrWhiteSpace(start) ? "1" : start!.Trim();
            for (int i = 0; i < count; i++)
            {
                names.Add(current);
                current = Next(current);
            }

            return names;
        }

        /// <summary>Tên kế tiếp: số / đuôi số tăng 1; chữ A–Z (bỏ I, O) theo bảng chữ; đuôi chữ thường (2a) tăng chữ; dấu phẩy (B') giữ lại; còn lại thêm "1".</summary>
        public static string Next(string name)
        {
            string text = (name ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return "1";
            }

            string primes = string.Empty; // "B'" → "C'" (cánh phụ đánh dấu phẩy)
            while (text.Length > 1 && text[text.Length - 1] == '\'')
            {
                primes += "'";
                text = text.Substring(0, text.Length - 1);
            }

            if (primes.Length > 0)
            {
                return Next(text) + primes;
            }

            int digits = 0;
            while (digits < text.Length && char.IsDigit(text[text.Length - 1 - digits]))
            {
                digits++;
            }

            if (digits > 0 && long.TryParse(text.Substring(text.Length - digits), NumberStyles.Integer, CultureInfo.InvariantCulture, out long number))
            {
                return text.Substring(0, text.Length - digits) + (number + 1).ToString(CultureInfo.InvariantCulture);
            }

            if (LetterIndex(text) is int index)
            {
                return GridNames.Letter(index + 1);
            }

            char last = text[text.Length - 1];
            if (last >= 'a' && last < 'z')
            {
                return text.Substring(0, text.Length - 1) + (char)(last + 1);
            }

            return text + "1";
        }

        /// <summary>Chỉ số chữ trục (A = 0, Z = 23, AA = 24…; bỏ I, O); không phải tên chữ → null.</summary>
        public static int? LetterIndex(string? name)
        {
            string text = (name ?? string.Empty).Trim();
            if (text.Length == 0 || text.Length > 4)
            {
                return null;
            }

            int value = 0;
            foreach (char c in text)
            {
                int k = Alphabet.IndexOf(c);
                if (k < 0)
                {
                    return null;
                }

                value = (value * Alphabet.Length) + k + 1;
            }

            return value - 1;
        }

        /// <summary>Số kế tiếp chưa dùng (lớn nhất trong các tên là số + 1; chưa có → 1).</summary>
        public static string NextNumber(GridSystem system)
        {
            long max = 0;
            foreach (GridAxisDef axis in system?.Axes ?? new List<GridAxisDef>())
            {
                if (long.TryParse(axis.Name.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) && n > max)
                {
                    max = n;
                }
            }

            return (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Chữ kế tiếp chưa dùng (sau chữ lớn nhất; chưa có → A).</summary>
        public static string NextLetter(GridSystem system)
        {
            int max = -1;
            foreach (GridAxisDef axis in system?.Axes ?? new List<GridAxisDef>())
            {
                if (LetterIndex(axis.Name) is int k && k > max)
                {
                    max = k;
                }
            }

            return GridNames.Letter(max + 1);
        }

        /// <summary>Tên trục phụ của trục <paramref name="parent"/>: "2a", đã có thì "2b"…</summary>
        public static string SubName(GridSystem system, string parent)
        {
            var used = new HashSet<string>((system?.Axes ?? new List<GridAxisDef>()).Select(a => a.Name.Trim()), StringComparer.OrdinalIgnoreCase);
            string root = (parent ?? string.Empty).Trim();
            for (char c = 'a'; c <= 'z'; c++)
            {
                string name = root + c;
                if (!used.Contains(name))
                {
                    return name;
                }
            }

            return root + "'";
        }

        /// <summary>Tên đúng là dãy liên tiếp từ tên đầu.</summary>
        public static bool IsSequence(IReadOnlyList<string> names) =>
            names.Count > 0 && From(names[0], names.Count).SequenceEqual(names.Select(n => n.Trim()), StringComparer.Ordinal);
    }
}
