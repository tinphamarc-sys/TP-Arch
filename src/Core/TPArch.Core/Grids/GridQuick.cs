using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Bốn ô của bảng vẽ lưới gọn: khoảng + tên đầu của trục dọc, trục ngang.</summary>
    public sealed class GridQuickInput
    {
        /// <summary>Khoảng trục dọc (đi từ trái sang phải), vd. "4x3600 4500"; rỗng = một trục dọc.</summary>
        public string XSpacing { get; set; } = string.Empty;

        /// <summary>Tên trục dọc đầu tiên (các trục sau đánh tiếp: 1 → 2, 3…).</summary>
        public string XFirst { get; set; } = "1";

        /// <summary>Khoảng trục ngang (đi từ dưới lên trên); rỗng = một trục ngang.</summary>
        public string YSpacing { get; set; } = string.Empty;

        public string YFirst { get; set; } = "A";
    }

    /// <summary>
    /// Bảng vẽ lưới GỌN (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-2): chỉ Trục dọc (khoảng + tên đầu), Trục ngang (khoảng + tên đầu) → lưới chữ nhật gốc 0
    /// (giao trục dọc đầu × trục ngang đầu), không Gắn tại / Góc (điểm gốc + phương = chỗ bấm trên bản vẽ). Lưới xiên / quạt / cung / trục phụ: bảng đầy đủ (GridDialog).
    /// Thuần — test <c>GridIndependenceTests</c>.
    /// </summary>
    public static class GridQuick
    {
        /// <summary>Lưới chữ nhật từ bốn ô; ô sai → null + câu lỗi tiếng Việt.</summary>
        public static GridSystem? Build(GridQuickInput input, out string error)
        {
            if (input is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (!GridSpacing.TryParse(input.XSpacing, out List<double> xs, out error))
            {
                error = "Trục dọc: " + error;
                return null;
            }

            if (!GridSpacing.TryParse(input.YSpacing, out List<double> ys, out error))
            {
                error = "Trục ngang: " + error;
                return null;
            }

            string xFirst = Clean(input.XFirst, "1");
            string yFirst = Clean(input.YFirst, "A");
            List<string> xNames = GridTable.ParseNames(xFirst, xs.Count + 1);
            List<string> yNames = GridTable.ParseNames(yFirst, ys.Count + 1);
            string? duplicate = xNames.Intersect(yNames, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
            if (duplicate != null)
            {
                error = $"Tên trục \"{duplicate}\" có ở cả trục dọc lẫn trục ngang — đổi tên đầu một bên.";
                return null;
            }

            var system = new GridSystem();
            Add(system, 90, GridGroup.RightSide, xs, xNames);
            Add(system, 0, GridGroup.LeftSide, ys, yNames);
            error = string.Empty;
            return system;
        }

        /// <summary>
        /// Lưới (vd. mẫu ★ đã lưu) → bốn ô, nếu đúng dạng bảng gọn: một nhóm song song đứng + một nhóm song song ngang, gắn tại gốc, không trục lẻ. Không đúng dạng → null
        /// (bảng gọn vẽ nguyên mẫu, sửa sau bằng bảng đầy đủ).
        /// </summary>
        public static GridQuickInput? Describe(GridSystem? system)
        {
            if (system is null || system.Groups.Count != 2 || system.Axes.Any(a => string.IsNullOrEmpty(a.Group) || system.FindGroup(a.Group) is null))
            {
                return null;
            }

            GridGroup? x = system.Groups.FirstOrDefault(g => IsAt(g, 90));
            GridGroup? y = system.Groups.FirstOrDefault(g => IsAt(g, 0));
            if (x is null || y is null || ReferenceEquals(x, y))
            {
                return null;
            }

            List<GridAxisDef> xAxes = system.AxesOf(x.Id).ToList();
            List<GridAxisDef> yAxes = system.AxesOf(y.Id).ToList();
            if (xAxes.Count != x.Spacings.Count + 1 || yAxes.Count != y.Spacings.Count + 1)
            {
                return null;
            }

            return new GridQuickInput
            {
                XSpacing = GridSpacing.Format(x.Spacings),
                XFirst = xAxes[0].Name ?? "1",
                YSpacing = GridSpacing.Format(y.Spacings),
                YFirst = yAxes[0].Name ?? "A",
            };
        }

        private static bool IsAt(GridGroup group, double degrees) =>
            group.Kind == GridGroupKind.Parallel
            && group.Anchor?.Point is List<double> p && p.Count == 2 && Math.Abs(p[0]) < 1e-6 && Math.Abs(p[1]) < 1e-6
            && Math.Abs(Math.Sin(group.Angle - Angles.ToRadians(degrees))) < 1e-9 && Math.Cos(group.Angle - Angles.ToRadians(degrees)) > 0;

        private static void Add(GridSystem system, double degrees, string side, List<double> spacings, List<string> names)
        {
            var group = new GridGroup
            {
                KindText = GridGroup.ParallelKind,
                Anchor = GridAnchor.AtPoint(0, 0),
                Angle = degrees * Math.PI / 180,
                Side = side,
                Spacings = spacings,
            };
            system.Groups.Add(group);
            foreach (string name in names)
            {
                system.Axes.Add(new GridAxisDef { Name = name, Group = group.Id });
            }
        }

        private static string Clean(string? text, string fallback)
        {
            string t = (text ?? string.Empty).Trim();
            return t.Length == 0 ? fallback : t;
        }
    }
}
