using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Mã cố định của từng món trong hình triển khai (spec <c>deploy-precision.md</c> mục 1 — người dùng 16/12: "nét thấy trên mặt cắt sinh ra dư thừa", dim "1230525"). Khóa cũ theo
    /// THỨ TỰ (<c>D/L/0</c>, <c>D/D/2</c>) làm nét sửa tay cũ chặn nhầm món mới cùng số thứ tự; mã mới theo NỘI DUNG: <c>&lt;hình&gt;/&lt;loại&gt;/k&lt;băm&gt;</c> (vai trò + nguồn +
    /// hình học trong hình, số làm tròn 0,1 mm), hai món y hệt → hậu tố <c>-2</c>, <c>-3</c>. Cùng món (nguồn chưa đổi) → cùng mã; món đổi → mã khác. Thuần, test <c>DeployItemKeysTests</c>.
    /// </summary>
    public sealed class DeployItemKeys
    {
        /// <summary>Chữ đầu của phần mã theo nội dung (phân biệt với số thứ tự của bộ vẽ trước 16/12).</summary>
        public const char Mark = 'k';

        /// <summary>Loại món có mã theo nội dung (nét, ghi chú leader, hatch, polyline, cửa, vòng tròn, chữ, dim, ký hiệu, đồ).</summary>
        private static readonly HashSet<string> Kinds = new HashSet<string>(StringComparer.Ordinal) { "L", "LD", "H", "P", "DB", "C", "T", "D", "S", "B" };

        private readonly Dictionary<string, int> _seen = new Dictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Mã món kế tiếp của <paramref name="view"/> / <paramref name="kind"/> theo nội dung <paramref name="parts"/>; món trùng nội dung → thêm hậu tố đếm.</summary>
        public string Next(string view, string kind, params object?[] parts)
        {
            string key = (view ?? string.Empty) + "/" + (kind ?? string.Empty) + "/" + Ident(parts);
            _seen.TryGetValue(key, out int count);
            count++;
            _seen[key] = count;
            return count == 1 ? key : key + "-" + count.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Phần mã theo nội dung: <c>k</c> + 12 ký tự hex (không chứa '.' hay '/' — khóa nhóm nhiều đối tượng dùng <c>.i</c>).</summary>
        public static string Ident(params object?[] parts) => Mark + DeployItemSignature.Rounded(1, parts).Substring(0, 12).ToLowerInvariant();

        /// <summary>Khóa món của một đối tượng (bỏ hậu tố <c>.i</c> của món nhiều đối tượng).</summary>
        public static string ItemKey(string tagKey)
        {
            if (string.IsNullOrEmpty(tagKey))
            {
                return string.Empty;
            }

            int dot = tagKey.LastIndexOf('.');
            int slash = tagKey.LastIndexOf('/');
            return dot > slash && dot < tagKey.Length - 1 && tagKey.Substring(dot + 1).All(char.IsDigit) ? tagKey.Substring(0, dot) : tagKey;
        }

        /// <summary>Khóa có mã theo nội dung (<c>&lt;hình&gt;/&lt;loại&gt;/k…</c>).</summary>
        public static bool IsContentKey(string tagKey) => Split(ItemKey(tagKey)) is (string kind, string last) && Kinds.Contains(kind) && last.Length > 1 && last[0] == Mark;

        /// <summary>Khóa theo số thứ tự của bộ vẽ trước 16/12 (<c>&lt;hình&gt;/&lt;loại&gt;/&lt;số&gt;</c>).</summary>
        public static bool IsIndexKey(string tagKey) => Split(ItemKey(tagKey)) is (string kind, string last) && Kinds.Contains(kind) && last.Length > 0 && last.All(char.IsDigit);

        /// <summary>Khóa món sinh lại mỗi lần vẽ (mã nội dung hoặc số thứ tự cũ) — sửa tay mà lần vẽ này không còn món cùng khóa = lỗi thời.</summary>
        public static bool IsDrawnKey(string tagKey) => IsContentKey(tagKey) || IsIndexKey(tagKey);

        /// <summary>(loại, phần cuối) của khóa <c>&lt;hình&gt;/&lt;loại&gt;/&lt;mã&gt;</c>; khóa khác dạng (viền <c>plan/B</c>, ghi chú <c>/N/…/T</c>) → null.</summary>
        private static (string, string)? Split(string key)
        {
            string[] parts = key.Split('/');
            return parts.Length == 3 && parts[0].Length > 0 ? (parts[1], parts[2]) : ((string, string)?)null;
        }

        /// <summary>
        /// Sổ "handle → khóa" của bộ (<see cref="RoomDeploy.ItemKeys"/>, dạng <c>hex=khóa</c>) → bảng tra. Dòng hỏng bỏ qua.
        /// </summary>
        public static Dictionary<long, string> ReadBook(IEnumerable<string>? lines)
        {
            var book = new Dictionary<long, string>();
            foreach (string line in lines ?? Enumerable.Empty<string>())
            {
                int eq = line?.IndexOf('=') ?? -1;
                if (eq > 0 && long.TryParse(line!.Substring(0, eq), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long handle))
                {
                    book[handle] = line.Substring(eq + 1);
                }
            }

            return book;
        }

        /// <summary>Bảng tra → sổ lưu (chỉ khóa mã nội dung — món khác không nhớ xóa).</summary>
        public static List<string> WriteBook(IEnumerable<KeyValuePair<long, string>> items) => items
            .Where(i => IsContentKey(i.Value))
            .OrderBy(i => i.Key)
            .Select(i => i.Key.ToString("X", CultureInfo.InvariantCulture) + "=" + i.Value)
            .ToList();

        /// <summary>
        /// Khóa người dùng đã xóa còn nhớ sau lần vẽ này: khóa của hình đã vẽ lại mà món không còn sinh ra (nguồn đổi) → quên (nguồn quay lại thì vẽ lại); hình không vẽ lần này → giữ.
        /// </summary>
        public static List<string> KeepRemoved(IEnumerable<string>? removed, ISet<string> drawnViews, ISet<string> requested) => (removed ?? Enumerable.Empty<string>())
            .Where(k => !string.IsNullOrEmpty(k))
            .Distinct(StringComparer.Ordinal)
            .Where(k => requested.Contains(k) || !drawnViews.Contains(k.Split('/')[0]))
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();
    }
}
