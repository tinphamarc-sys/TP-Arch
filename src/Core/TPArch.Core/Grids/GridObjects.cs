using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Lưới trục là block có tên + thuộc tính (ADR-0011, spec interop I7c): mỗi bóng trục là MỘT thuộc tính hiện trên block lưới. Tên thuộc tính
    /// theo "họ" trục (G1b — lưới v2): nhóm xếp sang phải (trục dọc của lưới v1) <c>TRUC_D1…</c>, nhóm song song kia (trục ngang) <c>TRUC_N1…</c>,
    /// nhóm khác <c>TRUC_G3_1…</c> (số nhóm), trục lẻ <c>TRUC_L1…</c>; bóng đầu kia thêm <c>_2</c>. Sửa tên ở bóng → đổi tên trục trong lưới chung.
    /// Thuần — test <c>GridObjectsTests</c>.
    /// </summary>
    public static class GridObjects
    {
        public const string BlockPrefix = "TPA_LUOI_";

        /// <summary>Họ trục dọc (nhóm song song xếp sang phải — trục dọc của lưới v1).</summary>
        public const string VerticalFamily = "D";

        /// <summary>Họ trục ngang (nhóm song song còn lại).</summary>
        public const string HorizontalFamily = "N";

        /// <summary>Họ trục lẻ (không thuộc nhóm).</summary>
        public const string LoneFamily = "L";

        private const string TagPrefix = "TRUC_";
        private const string EndSuffix = "_2";

        /// <summary>Tên thuộc tính bóng của lưới v1 (bảng lưới cũ / <see cref="GridGeometry"/>): <c>TRUC_D&lt;n&gt;</c> / <c>TRUC_N&lt;n&gt;</c> (+ <c>_2</c>).</summary>
        public static string BubbleTag(bool vertical, int index, bool end) =>
            Tag(vertical ? VerticalFamily : HorizontalFamily, index, end);

        /// <summary>Họ + số thứ tự (từ 0) của mọi trục: D / N cho hai nhóm song song đầu (dọc / ngang), G&lt;số nhóm&gt; cho nhóm khác, L cho trục lẻ.</summary>
        public static Dictionary<string, (string Family, int Index)> Slots(GridSystem system)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            var families = new Dictionary<string, string>(StringComparer.Ordinal);
            bool hasVertical = false;
            bool hasHorizontal = false;
            for (int g = 0; g < system.Groups.Count; g++)
            {
                GridGroup group = system.Groups[g];
                string family;
                if (group.Kind == GridGroupKind.Parallel && group.StacksRight && !hasVertical)
                {
                    family = VerticalFamily;
                    hasVertical = true;
                }
                else if (group.Kind == GridGroupKind.Parallel && !group.StacksRight && !hasHorizontal)
                {
                    family = HorizontalFamily;
                    hasHorizontal = true;
                }
                else
                {
                    family = "G" + (g + 1).ToString(CultureInfo.InvariantCulture) + "_";
                }

                families[group.Id] = family;
            }

            var slots = new Dictionary<string, (string Family, int Index)>(StringComparer.Ordinal);
            var counters = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (GridAxisDef axis in system.Axes)
            {
                string family = axis.Group != null && families.TryGetValue(axis.Group, out string? f) ? f : LoneFamily;
                counters.TryGetValue(family, out int index);
                slots[axis.Id] = (family, index);
                counters[family] = index + 1;
            }

            return slots;
        }

        /// <summary>Họ của trục (<see cref="VerticalFamily"/>, <see cref="HorizontalFamily"/>, "G…", <see cref="LoneFamily"/>); không có trục → rỗng.</summary>
        public static string FamilyOf(GridSystem system, string axisId) =>
            Slots(system).TryGetValue(axisId ?? string.Empty, out (string Family, int Index) slot) ? slot.Family : string.Empty;

        /// <summary>Tên thuộc tính bóng của trục <paramref name="axisId"/> (đầu / đầu kia).</summary>
        public static string BubbleTag(GridSystem system, string axisId, bool end) =>
            Slots(system).TryGetValue(axisId ?? string.Empty, out (string Family, int Index) slot) ? Tag(slot.Family, slot.Index, end) : string.Empty;

        /// <summary>
        /// Tên thuộc tính của từng bóng của trục đã có hình (cùng thứ tự <see cref="LaidOutAxis.Bubbles"/>): hai bóng → đầu + đầu kia; một bóng → đầu
        /// (bóng chỉ ở đầu cuối → tên "đầu kia").
        /// </summary>
        public static List<string> BubbleTags(GridSystem system, LaidOutAxis axis)
        {
            if (axis is null)
            {
                throw new ArgumentNullException(nameof(axis));
            }

            var tags = new List<string>();
            if (axis.Bubbles.Count == 2)
            {
                tags.Add(BubbleTag(system, axis.Id, end: false));
                tags.Add(BubbleTag(system, axis.Id, end: true));
            }
            else if (axis.Bubbles.Count == 1)
            {
                // Bóng ở đầu nào thì tên đầu đó (bóng chỉ ở đầu cuối: "end"; quạt mặc định chỉ bóng đầu ngoài — G4).
                Vector2 bubble = axis.Bubbles[0];
                tags.Add(BubbleTag(system, axis.Id, end: bubble.DistanceTo(axis.Curve.End) < bubble.DistanceTo(axis.Curve.Start)));
            }

            return tags;
        }

        /// <summary>Lời nhắc tiếng Việt của thuộc tính bóng trục.</summary>
        public static string BubblePrompt(string tag)
        {
            if (!TryParseTag(tag, out string family, out int index, out bool end))
            {
                return "Tên trục";
            }

            string kind = family == VerticalFamily ? "dọc" : family == HorizontalFamily ? "ngang" : family == LoneFamily ? "lẻ"
                : "nhóm " + family.Substring(1).TrimEnd('_');
            return $"Tên trục {kind} thứ {index + 1}{(end ? " (đầu kia)" : string.Empty)}";
        }

        /// <summary>Đọc tên thuộc tính bóng trục → họ, số thứ tự (từ 0), bóng đầu kia.</summary>
        public static bool TryParseTag(string? tag, out string family, out int index, out bool end)
        {
            family = string.Empty;
            index = -1;
            end = false;
            string t = (tag ?? string.Empty).Trim().ToUpperInvariant();
            if (!t.StartsWith(TagPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            t = t.Substring(TagPrefix.Length);
            if (t.StartsWith(VerticalFamily, StringComparison.Ordinal) || t.StartsWith(HorizontalFamily, StringComparison.Ordinal)
                || t.StartsWith(LoneFamily, StringComparison.Ordinal))
            {
                family = t.Substring(0, 1);
                t = t.Substring(1);
            }
            else if (t.StartsWith("G", StringComparison.Ordinal) && t.IndexOf('_') > 1)
            {
                int underscore = t.IndexOf('_');
                if (!int.TryParse(t.Substring(1, underscore - 1), NumberStyles.None, CultureInfo.InvariantCulture, out _))
                {
                    return false;
                }

                family = t.Substring(0, underscore + 1);
                t = t.Substring(underscore + 1);
            }
            else
            {
                return false;
            }

            if (t.EndsWith(EndSuffix, StringComparison.Ordinal))
            {
                end = true;
                t = t.Substring(0, t.Length - EndSuffix.Length);
            }

            if (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1)
            {
                return false;
            }

            index = n - 1;
            return true;
        }

        /// <summary>Tên block của một block lưới: <see cref="BlockPrefix"/> + 8 hex băm mã BIM.</summary>
        public static string BlockName(string bimId)
        {
            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in bimId ?? string.Empty)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return BlockPrefix + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>Mã BIM mới cho một block lưới (lưới chung không có mã; mỗi block lưới là một chỗ đặt, mã nằm trong vân tay).</summary>
        public static string NewBimId() => "grid:" + Guid.NewGuid().ToString("N");

        /// <summary>
        /// Sửa tên ở bóng trục → đổi tên trục của <paramref name="system"/> (lưới chung). Trục tìm theo TÊN CŨ ở bóng (lưới có thể đã thêm / bớt trục
        /// sau khi gửi file), không có tên cũ → theo tên thuộc tính. Kiểm tra hết trước khi đổi: để trống, hai bóng của một trục ghi khác nhau, trùng
        /// tên trục khác, tên cũ không còn → lỗi, không đổi gì.
        /// </summary>
        public static GridSyncResult ApplyBubbleNames(GridSystem system, IReadOnlyList<FieldChange> fields)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            var result = new GridSyncResult();
            Dictionary<string, (string Family, int Index)> slots = Slots(system);
            var typed = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (FieldChange field in fields ?? Array.Empty<FieldChange>())
            {
                if (field?.Field is null || !field.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string tag = field.Field.Substring(ChangeFields.AttributePrefix.Length);
                if (!TryParseTag(tag, out string family, out int index, out _))
                {
                    continue;
                }

                string name = (field.After ?? string.Empty).Trim();
                string before = (field.Before ?? string.Empty).Trim();
                GridAxisDef? axis = system.Axes.FirstOrDefault(a => slots.TryGetValue(a.Id, out (string Family, int Index) s) && s.Family == family && s.Index == index);
                if (before.Length > 0 && !string.Equals(axis?.Name?.Trim(), before, StringComparison.OrdinalIgnoreCase))
                {
                    axis = system.Axes.FirstOrDefault(a => string.Equals(a.Name?.Trim(), before, StringComparison.OrdinalIgnoreCase));
                    if (axis is null)
                    {
                        result.Errors.Add($"Trục \"{before}\" (bóng {tag}) không còn trong lưới chung — đổi tên bằng tool (bảng lưới).");
                        continue;
                    }
                }

                if (axis is null)
                {
                    result.Notes.Add($"Bóng {tag} không còn trục tương ứng — bỏ qua.");
                    continue;
                }

                if (name.Length == 0)
                {
                    result.Errors.Add($"Tên trục ở bóng {tag} không được để trống.");
                    continue;
                }

                if (typed.TryGetValue(axis.Id, out string? other) && !string.Equals(other, name, StringComparison.Ordinal))
                {
                    result.Errors.Add($"Hai bóng của trục {axis.Name} ghi khác nhau (\"{other}\" / \"{name}\") — sửa cho giống nhau.");
                    continue;
                }

                typed[axis.Id] = name;
            }

            if (!result.Ok)
            {
                return result;
            }

            // Tên sau khi đổi phải không trùng nhau.
            foreach (IGrouping<string, GridAxisDef> duplicate in system.Axes
                .Select(a => (Axis: a, Name: typed.TryGetValue(a.Id, out string? n) ? n : a.Name?.Trim() ?? string.Empty))
                .Where(x => x.Name.Length > 0)
                .GroupBy(x => x.Name, x => x.Axis, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1))
            {
                if (duplicate.Any(a => typed.ContainsKey(a.Id)))
                {
                    result.Errors.Add($"Tên trục \"{duplicate.Key}\" bị trùng — mỗi trục một tên.");
                }
            }

            if (!result.Ok)
            {
                return result;
            }

            foreach (GridAxisDef axis in system.Axes)
            {
                if (typed.TryGetValue(axis.Id, out string? name) && !string.Equals(axis.Name?.Trim(), name, StringComparison.Ordinal))
                {
                    result.Renamed.Add((axis.Name ?? string.Empty, name));
                    axis.Name = name;
                }
            }

            result.Changed = result.Renamed.Count > 0;
            return result;
        }

        private static string Tag(string family, int index, bool end) =>
            TagPrefix + family + (index + 1).ToString(CultureInfo.InvariantCulture) + (end ? EndSuffix : string.Empty);
    }

    /// <summary>Đổi tên trục theo danh sách cũ → mới (vd. bản nháp tab sau khi đổi tên ở bóng); đổi chéo được. Thuần.</summary>
    public static class GridRenames
    {
        public static int Apply(GridSystem system, IEnumerable<(string Old, string New)> renames)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach ((string old, string name) in renames ?? Enumerable.Empty<(string, string)>())
            {
                map[(old ?? string.Empty).Trim()] = name;
            }

            int count = 0;
            foreach (GridAxisDef axis in system.Axes)
            {
                if (map.TryGetValue((axis.Name ?? string.Empty).Trim(), out string? name))
                {
                    axis.Name = name;
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Kết quả áp sửa bóng trục.</summary>
    public sealed class GridSyncResult
    {
        public bool Changed { get; set; }

        /// <summary>Trục đổi tên: tên cũ → tên mới.</summary>
        public List<(string Old, string New)> Renamed { get; } = new List<(string Old, string New)>();

        public List<string> Errors { get; } = new List<string>();

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Errors.Count == 0;
    }
}
