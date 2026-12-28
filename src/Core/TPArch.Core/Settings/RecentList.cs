using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Danh sách "dùng gần đây" (ô hình trên mini panel: mẫu chỉ trần / len, mã cửa…): mã mới lên đầu, không trùng (không phân biệt hoa thường).
    /// Lưu trên máy dạng chuỗi cách nhau bởi ';' (ToolState). Thuần — test <c>RecentListTests</c>.
    /// </summary>
    public static class RecentList
    {
        public const char Separator = ';';

        /// <summary>Đưa <paramref name="key"/> lên đầu, giữ tối đa <paramref name="max"/> mục.</summary>
        public static List<string> Touch(IEnumerable<string>? recent, string key, int max = 12)
        {
            var list = (recent ?? Enumerable.Empty<string>())
                .Where(c => !string.IsNullOrEmpty(c) && !string.Equals(c, key, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (!string.IsNullOrEmpty(key))
            {
                list.Insert(0, key);
            }

            return list.Take(Math.Max(max, 1)).ToList();
        }

        /// <summary>
        /// <paramref name="count"/> mục cho hàng ô: mục dùng gần nhất trước (bỏ mã không còn), thiếu thì thêm theo thứ tự <paramref name="all"/>.
        /// </summary>
        public static List<T> Pick<T>(IReadOnlyList<T> all, IEnumerable<string>? recent, Func<T, string> keyOf, int count)
            where T : class
        {
            if (all is null)
            {
                throw new ArgumentNullException(nameof(all));
            }

            if (keyOf is null)
            {
                throw new ArgumentNullException(nameof(keyOf));
            }

            var result = new List<T>();
            foreach (string key in recent ?? Enumerable.Empty<string>())
            {
                if (result.Count >= count)
                {
                    return result;
                }

                T? item = all.FirstOrDefault(a => string.Equals(keyOf(a), key, StringComparison.OrdinalIgnoreCase));
                if (item != null && !result.Contains(item))
                {
                    result.Add(item);
                }
            }

            foreach (T item in all)
            {
                if (result.Count >= count)
                {
                    break;
                }

                if (!result.Contains(item))
                {
                    result.Add(item);
                }
            }

            return result;
        }

        /// <summary>Như <see cref="Pick{T}"/> nhưng xếp theo thứ tự <paramref name="all"/> — hàng ô của bảng nhỏ đứng yên chỗ, dùng món nào cũng không đảo ô.</summary>
        public static List<T> PickInOrder<T>(IReadOnlyList<T> all, IEnumerable<string>? recent, Func<T, string> keyOf, int count)
            where T : class
        {
            List<T> picked = Pick(all, recent, keyOf, count);
            return all.Where(picked.Contains).ToList();
        }

        public static List<string> Parse(string? text) =>
            (text ?? string.Empty).Split(Separator).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

        public static string Format(IEnumerable<string>? keys) => string.Join(Separator.ToString(), keys ?? Enumerable.Empty<string>());
    }
}
