using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Đổi tên mặt cắt của bộ triển khai (A → 1, đổi chỗ A ↔ B): tên mặt cắt là KHÓA HÌNH của chỗ đặt, khung bản vẽ, tỷ lệ riêng, ghi chú, phần ẩn, sổ nét… nên đổi mỗi tên thì tool
    /// coi là hình mới (vẽ lại ở chỗ tự xếp, khung đứng trơ, mất nét sửa tay). Đổi luôn mọi khóa theo tên mới → hình ở yên, chỉ chữ đổi. Thuần, test <c>DeployRenamesTests</c>;
    /// thẻ nét + block mặt cắt trong bản vẽ: <c>ViewRenderer.AdoptRenames</c>.
    /// </summary>
    public static class DeployRenames
    {
        /// <summary>
        /// Tên cũ → tên mới giữa danh sách mặt cắt lần vẽ trước và bây giờ (ghép theo thứ tự — danh sách không đổi thứ tự). Khác số mặt cắt / tên trống / tên trùng khóa của tool
        /// (mặt bằng, ký hiệu) → không ghép. Hai mặt cắt cùng tên → hình đang có là của mặt cắt đang bật.
        /// </summary>
        public static Dictionary<string, string> Between(IReadOnlyList<RoomDeployElevation>? drawn, IReadOnlyList<RoomDeployElevation>? now)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (drawn is null || now is null || drawn.Count != now.Count)
            {
                return map;
            }

            for (int i = 0; i < drawn.Count; i++)
            {
                string from = drawn[i].Name ?? string.Empty;
                string to = now[i].Name ?? string.Empty;
                bool owner = drawn[i].Enabled || !drawn.Where((e, k) => k != i && e.Enabled).Any(e => string.Equals(e.Name, from, StringComparison.Ordinal));
                if (!string.Equals(from, to, StringComparison.Ordinal) && !Reserved(from) && !Reserved(to) && owner && !map.ContainsKey(from))
                {
                    map[from] = to;
                }
            }

            return map;
        }

        /// <summary>Khóa hình theo tên mới (hình khác: giữ nguyên).</summary>
        public static string View(IReadOnlyDictionary<string, string> map, string? view) =>
            map != null && map.TryGetValue(view ?? string.Empty, out string? to) ? to : view ?? string.Empty;

        /// <summary>Khóa món dạng <c>&lt;hình&gt;/…</c> theo tên mới (hình khác: giữ nguyên).</summary>
        public static string Key(IReadOnlyDictionary<string, string> map, string? key)
        {
            string text = key ?? string.Empty;
            string? from = map is null ? null : ViewOf(map.Keys, text);
            return from is null ? text : map![from] + text.Substring(from.Length);
        }

        /// <summary>
        /// Đổi mọi khóa hình trong dữ liệu bộ theo <paramref name="map"/> (đổi cùng lúc — A ↔ B được). Dữ liệu còn sót của một tên vừa bị mặt cắt khác lấy → bỏ. Chữ trên ký hiệu lần
        /// vẽ trước (<see cref="DeployMarkup.LastSlots"/>, <see cref="DeployMarkup.DrawingSlots"/>) KHÔNG đổi: đó là chữ đang có trên bản vẽ, đọc ngược cần đúng nó.
        /// </summary>
        public static void Apply(RoomDeploy deploy, IReadOnlyDictionary<string, string> map)
        {
            if (deploy is null)
            {
                throw new ArgumentNullException(nameof(deploy));
            }

            if (map is null || map.Count == 0)
            {
                return;
            }

            HashSet<string> taken = Taken(map);
            for (int i = deploy.SheetKeys.Count - 1; i >= 0; i--)
            {
                if (taken.Contains(deploy.SheetKeys[i]))
                {
                    deploy.SheetKeys.RemoveAt(i); // khung và khóa đi song song
                    if (i < deploy.SheetHandles.Count)
                    {
                        deploy.SheetHandles.RemoveAt(i);
                    }
                }
                else
                {
                    deploy.SheetKeys[i] = View(map, deploy.SheetKeys[i]);
                }
            }

            Rename(deploy.SheetLayout, p => p.Key, (p, k) => p.Key = k, map, taken);
            Rename(deploy.ViewSheets, v => v.Key, (v, k) => v.Key = k, map, taken);
            Rename(deploy.DetailScales, v => v.Key, (v, k) => v.Key = k, map, taken);
            Rename(deploy.ViewShifts, v => v.Key, (v, k) => v.Key = k, map, taken);
            deploy.Views = Views(deploy.Views, map, taken);
            deploy.Frame.Targets = Views(deploy.Frame.Targets, map, taken);

            deploy.Notes.RemoveAll(n => ViewOf(taken, n.Key) != null);
            foreach (DeployNoteSetting note in deploy.Notes)
            {
                note.Key = Key(map, note.Key);
            }

            deploy.LevelMarks.RemoveAll(m => ViewOf(taken, m.Key) != null);
            foreach (DeployLevelMarkSetting mark in deploy.LevelMarks)
            {
                mark.Key = Key(map, mark.Key);
            }

            deploy.HiddenParts = Keys(deploy.HiddenParts, map, taken);
            deploy.RemovedKeys = Keys(deploy.RemovedKeys, map, taken);
            deploy.ItemKeys = deploy.ItemKeys.Select(line => (Line: line, At: line.IndexOf('=')))
                .Where(x => x.At > 0 && ViewOf(taken, x.Line.Substring(x.At + 1)) is null)
                .Select(x => x.Line.Substring(0, x.At + 1) + Key(map, x.Line.Substring(x.At + 1)))
                .ToList();
        }

        /// <summary>Tên vừa bị mặt cắt khác lấy mà bản thân nó không đổi sang tên nào: thứ còn ghi theo tên đó (dữ liệu, block mặt cắt) là đồ sót lại → bỏ.</summary>
        public static HashSet<string> Taken(IReadOnlyDictionary<string, string> map) =>
            new HashSet<string>(map.Values.Where(v => !map.ContainsKey(v)), StringComparer.Ordinal);

        /// <summary>Hình (trong <paramref name="views"/>) mà khóa <c>&lt;hình&gt;/…</c> thuộc về — tên dài khớp trước (tên có dấu "/"); không có → null.</summary>
        private static string? ViewOf(IEnumerable<string> views, string key) =>
            views.Where(v => key.Length > v.Length && key[v.Length] == '/' && key.StartsWith(v, StringComparison.Ordinal)).OrderByDescending(v => v.Length).FirstOrDefault();

        private static List<string> Views(List<string> views, IReadOnlyDictionary<string, string> map, ISet<string> taken) =>
            views.Where(v => !taken.Contains(v)).Select(v => View(map, v)).ToList();

        private static List<string> Keys(List<string> keys, IReadOnlyDictionary<string, string> map, ISet<string> taken) =>
            keys.Where(k => ViewOf(taken, k) is null).Select(k => Key(map, k)).ToList();

        private static void Rename<T>(List<T> items, Func<T, string> get, Action<T, string> set, IReadOnlyDictionary<string, string> map, ISet<string> taken)
        {
            items.RemoveAll(i => taken.Contains(get(i)));
            foreach (T item in items)
            {
                set(item, View(map, get(item)));
            }
        }

        /// <summary>Khóa tool dùng riêng: mặt bằng, ký hiệu mặt bằng gốc, mục chung — không phải tên mặt cắt.</summary>
        private static bool Reserved(string name) =>
            name.Length == 0 || name == RoomDeployRules.PlanViewKey || name == DeployMarkupRules.ViewKey || name == RoomDeploy.OthersKey;
    }
}
