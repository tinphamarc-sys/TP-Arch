using System.Collections.Generic;
using System.Globalization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// So chữ "tự nhiên", không phân biệt hoa thường: số trong chữ so theo giá trị (D1 &lt; D2 &lt; D10 &lt; S1; A_Layer2 &lt; A_Layer10). Dùng cho bảng cửa và xếp ô layer A–Z.
    /// </summary>
    public sealed class NaturalOrder : IComparer<string>
    {
        public static readonly NaturalOrder Instance = new NaturalOrder();

        private NaturalOrder()
        {
        }

        public int Compare(string? x, string? y)
        {
            string a = x ?? string.Empty;
            string b = y ?? string.Empty;
            int i = 0;
            int j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i;
                    int sj = j;
                    while (i < a.Length && char.IsDigit(a[i]))
                    {
                        i++;
                    }

                    while (j < b.Length && char.IsDigit(b[j]))
                    {
                        j++;
                    }

                    int byNumber = CompareDigits(a.Substring(si, i - si), b.Substring(sj, j - sj));
                    if (byNumber != 0)
                    {
                        return byNumber;
                    }

                    continue;
                }

                int byChar = char.ToUpperInvariant(a[i]).CompareTo(char.ToUpperInvariant(b[j]));
                if (byChar != 0)
                {
                    return byChar;
                }

                i++;
                j++;
            }

            return (a.Length - i).CompareTo(b.Length - j);
        }

        /// <summary>So hai dãy chữ số theo giá trị (dãy dài bao nhiêu cũng được — không tràn số).</summary>
        private static int CompareDigits(string a, string b)
        {
            string x = a.TrimStart('0');
            string y = b.TrimStart('0');
            return x.Length != y.Length ? x.Length.CompareTo(y.Length) : string.CompareOrdinal(x, y);
        }
    }
}
