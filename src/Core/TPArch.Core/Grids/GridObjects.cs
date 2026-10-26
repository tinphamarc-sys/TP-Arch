using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Lưới trục là block có tên + thuộc tính (ADR-0011, spec interop I7c): mỗi bóng trục là MỘT thuộc tính hiện trên block lưới
    /// (<c>TRUC_D1</c> = trục dọc thứ 1, <c>TRUC_N2_2</c> = bóng đầu kia của trục ngang thứ 2). Sửa tên ở bóng → đổi tên trục trong lưới chung.
    /// Thuần — test <c>GridObjectsTests</c>.
    /// </summary>
    public static class GridObjects
    {
        public const string BlockPrefix = "TPA_LUOI_";

        private const string VerticalTag = "TRUC_D";
        private const string HorizontalTag = "TRUC_N";
        private const string EndSuffix = "_2";

        /// <summary>Tên thuộc tính của bóng: <c>TRUC_D&lt;số thứ tự từ 1&gt;</c> / <c>TRUC_N…</c>, bóng đầu kia thêm <c>_2</c>.</summary>
        public static string BubbleTag(bool vertical, int index, bool end) =>
            (vertical ? VerticalTag : HorizontalTag) + (index + 1).ToString(CultureInfo.InvariantCulture) + (end ? EndSuffix : string.Empty);

        /// <summary>Lời nhắc tiếng Việt của thuộc tính bóng trục.</summary>
        public static string BubblePrompt(string tag) =>
            TryParseTag(tag, out bool vertical, out int index, out bool end)
                ? $"Tên trục {(vertical ? "dọc" : "ngang")} thứ {index + 1}{(end ? " (đầu kia)" : string.Empty)}"
                : "Tên trục";

        /// <summary>Đọc tên thuộc tính bóng trục → phương, chỉ số trục (từ 0), bóng đầu kia.</summary>
        public static bool TryParseTag(string? tag, out bool vertical, out int index, out bool end)
        {
            vertical = false;
            index = -1;
            end = false;
            string t = (tag ?? string.Empty).Trim().ToUpperInvariant();
            if (t.StartsWith(VerticalTag, StringComparison.Ordinal))
            {
                vertical = true;
            }
            else if (!t.StartsWith(HorizontalTag, StringComparison.Ordinal))
            {
                return false;
            }

            t = t.Substring(VerticalTag.Length);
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
        /// Bản sao của chỗ đặt lưới sau phép biến đổi <paramref name="map"/> (dời / xoay của đối tác): gốc theo ảnh của gốc, góc theo ảnh trục X.
        /// Lật không giữ được (lưới luôn theo chiều thuận) — chỉ lấy dời + xoay.
        /// </summary>
        public static AxisGrid Transform(AxisGrid grid, Func<Vector2, Vector2> map)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            AxisGrid moved = grid.Clone();
            Vector2 origin = map(grid.Origin);
            Vector2 x = map(grid.Origin + new Vector2(Math.Cos(grid.Angle) * 1000, Math.Sin(grid.Angle) * 1000)) - origin;
            moved.OriginX = origin.X;
            moved.OriginY = origin.Y;
            moved.Angle = Math.Atan2(x.Y, x.X);
            return moved;
        }

        /// <summary>
        /// Sửa tên ở bóng trục → đổi tên trục của <paramref name="grid"/> (lưới chung). Kiểm tra hết trước khi đổi: để trống, hai bóng của
        /// một trục ghi khác nhau, trùng tên trục khác → lỗi, không đổi gì.
        /// </summary>
        public static GridSyncResult ApplyBubbleNames(AxisGrid grid, IReadOnlyList<FieldChange> fields)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            var result = new GridSyncResult();
            var typed = new Dictionary<(bool Vertical, int Index), string>();
            foreach (FieldChange field in fields ?? Array.Empty<FieldChange>())
            {
                if (field?.Field is null || !field.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string tag = field.Field.Substring(ChangeFields.AttributePrefix.Length);
                if (!TryParseTag(tag, out bool vertical, out int index, out _))
                {
                    continue;
                }

                List<GridAxis> axes = vertical ? grid.Vertical : grid.Horizontal;
                string name = (field.After ?? string.Empty).Trim();

                // Tìm trục theo tên cũ (chữ tool đã ghi): lưới chung có thể đã thêm / bớt trục sau khi gửi file → số thứ tự lệch.
                string before = (field.Before ?? string.Empty).Trim();
                if (before.Length > 0 && (index >= axes.Count || !string.Equals(axes[index].Name?.Trim(), before, StringComparison.OrdinalIgnoreCase)))
                {
                    int found = axes.FindIndex(a => string.Equals(a.Name?.Trim(), before, StringComparison.OrdinalIgnoreCase));
                    if (found < 0)
                    {
                        result.Errors.Add($"Trục \"{before}\" (bóng {tag}) không còn trong lưới chung — đổi tên bằng tool (bảng lưới).");
                        continue;
                    }

                    index = found;
                }

                if (index >= axes.Count)
                {
                    result.Notes.Add($"Bóng {tag} không còn trục tương ứng — bỏ qua.");
                    continue;
                }

                if (name.Length == 0)
                {
                    result.Errors.Add($"Tên trục ở bóng {tag} không được để trống.");
                    continue;
                }

                if (typed.TryGetValue((vertical, index), out string? other) && !string.Equals(other, name, StringComparison.Ordinal))
                {
                    result.Errors.Add($"Hai bóng của trục {axes[index].Name} ghi khác nhau (\"{other}\" / \"{name}\") — sửa cho giống nhau.");
                    continue;
                }

                typed[(vertical, index)] = name;
            }

            if (!result.Ok)
            {
                return result;
            }

            // Tên sau khi đổi phải không trùng nhau (cả hai phương).
            var names = new List<(bool Vertical, int Index, string Name)>();
            for (int i = 0; i < grid.Vertical.Count; i++)
            {
                names.Add((true, i, typed.TryGetValue((true, i), out string? v) ? v : grid.Vertical[i].Name?.Trim() ?? string.Empty));
            }

            for (int j = 0; j < grid.Horizontal.Count; j++)
            {
                names.Add((false, j, typed.TryGetValue((false, j), out string? h) ? h : grid.Horizontal[j].Name?.Trim() ?? string.Empty));
            }

            foreach (IGrouping<string, (bool Vertical, int Index, string Name)> duplicate in names
                .Where(n => n.Name.Length > 0).GroupBy(n => n.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                if (duplicate.Any(d => typed.ContainsKey((d.Vertical, d.Index))))
                {
                    result.Errors.Add($"Tên trục \"{duplicate.Key}\" bị trùng — mỗi trục một tên.");
                }
            }

            if (!result.Ok)
            {
                return result;
            }

            foreach (KeyValuePair<(bool Vertical, int Index), string> item in typed)
            {
                GridAxis axis = (item.Key.Vertical ? grid.Vertical : grid.Horizontal)[item.Key.Index];
                if (!string.Equals(axis.Name?.Trim(), item.Value, StringComparison.Ordinal))
                {
                    result.Renamed.Add((axis.Name ?? string.Empty, item.Value));
                    axis.Name = item.Value;
                }
            }

            result.Changed = result.Renamed.Count > 0;
            return result;
        }
    }

    /// <summary>Đổi tên trục theo danh sách cũ → mới (vd. bản nháp tab sau khi đổi tên ở bóng); đổi chéo được. Thuần.</summary>
    public static class GridRenames
    {
        public static int Apply(AxisGrid grid, IEnumerable<(string Old, string New)> renames)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach ((string old, string name) in renames ?? Enumerable.Empty<(string, string)>())
            {
                map[(old ?? string.Empty).Trim()] = name;
            }

            int count = 0;
            foreach (GridAxis axis in grid.Vertical.Concat(grid.Horizontal))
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
