using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Trục từ nét đối tác khi chuẩn hóa xref (chặng X4, spec <c>docs/specs/project/xref-normalize.md</c> câu 8): nét trục thẳng trục X / Y về lưới 1 mm (cùng gốc lẻ với tường —
    /// người dùng 02/12: không còn phần thập phân, khoảng trục 3599,9 → 3600), tên trục lấy từ CHỮ TRONG BÓNG của đối tác gần đầu trục, lưới chung dự án khi bấm Xong. Thuần.
    /// </summary>
    public static class XrefGrid
    {
        /// <summary>Nét trục thẳng song song X / Y → dời (≤ 0,5 mm) về lưới 1 mm gốc <paramref name="origin"/>; nét xiên / cung giữ.</summary>
        public static List<Curve2> Snap(IEnumerable<Curve2> curves, (double X, double Y) origin)
        {
            var result = new List<Curve2>();
            foreach (Curve2 curve in curves ?? Enumerable.Empty<Curve2>())
            {
                if (curve.IsArc)
                {
                    result.Add(curve);
                    continue;
                }

                Vector2 a = curve.Start, b = curve.End;
                if (Math.Abs(a.X - b.X) <= 1e-6)
                {
                    double x = UnitGrid.Round(a.X, origin.X);
                    result.Add(Curve2.Line(new Vector2(x, a.Y), new Vector2(x, b.Y)));
                }
                else if (Math.Abs(a.Y - b.Y) <= 1e-6)
                {
                    double y = UnitGrid.Round(a.Y, origin.Y);
                    result.Add(Curve2.Line(new Vector2(a.X, y), new Vector2(b.X, y)));
                }
                else
                {
                    result.Add(curve);
                }
            }

            return result;
        }

        /// <summary>
        /// Nhóm trục kéo dài tới cả trục lẻ (trục xiên / trục đứng một mình — không thuộc nhóm nào): thêm mã các trục lẻ vào <see cref="GridGroup.Crosses"/> của mọi nhóm. File
        /// đối tác 02/12: trục A xiên + B một mình → trước nhóm trục 1–5 dài mặc định 6000, bóng nằm giữa nhà. Chỉ dùng cho lưới chuẩn hóa xref.
        /// </summary>
        public static void ReachLoneAxes(GridSystem system)
        {
            if (system is null)
            {
                return;
            }

            List<string> lone = system.Axes.Where(a => a.Group is null && a.Ref is null).Select(a => a.Id).ToList();
            foreach (GridGroup group in system.Groups)
            {
                foreach (string id in lone.Where(id => !group.Crosses.Contains(id)))
                {
                    group.Crosses.Add(id);
                }
            }
        }

        /// <summary>
        /// Đặt tên trục theo bóng trục của đối tác: bóng (điểm giữa + chữ) nằm trên đường kéo dài của trục (lệch ngang ≤ <paramref name="across"/>) và cách đầu trục gần nhất
        /// ≤ <paramref name="reach"/> → tên đó. Mỗi tên một trục (bóng hai đầu cùng tên được); tên trùng hai trục / trục không có bóng → giữ tên tool tự đặt. Trả số trục đã đặt tên.
        /// </summary>
        public static int ApplyNames(PlacedGrid placed, IEnumerable<(Vector2 Point, string Name)> bubbles, double reach = 3000, double across = 150)
        {
            if (placed?.System is null)
            {
                return 0;
            }

            List<(Vector2 Point, string Name)> list = (bubbles ?? Enumerable.Empty<(Vector2, string)>()).Where(b => !string.IsNullOrWhiteSpace(b.Name))
                .Select(b => (b.Point, b.Name.Trim())).ToList();
            GridLayoutResult layout = GridLayout.Compute(placed.System);
            var picks = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (LaidOutAxis axis in layout.Axes)
            {
                if (axis.Curve.IsArc)
                {
                    continue;
                }

                Vector2 start = placed.ToWorld(axis.Curve.Start), end = placed.ToWorld(axis.Curve.End);
                var line = new Segment2(start, end);
                if (line.IsDegenerate)
                {
                    continue;
                }

                string? best = null;
                double bestDistance = double.MaxValue;
                foreach ((Vector2 point, string name) in list)
                {
                    double side = Math.Abs((point - start).Cross(line.Direction));
                    double along = (point - start).Dot(line.Direction);
                    double beyond = along < 0 ? -along : along > line.Length ? along - line.Length : 0;
                    double near = Math.Min(point.DistanceTo(start), point.DistanceTo(end));
                    if (side <= across && beyond <= reach && near < bestDistance)
                    {
                        best = name;
                        bestDistance = near;
                    }
                }

                if (best != null)
                {
                    picks[axis.Id] = best;
                }
            }

            var unique = new HashSet<string>(picks.GroupBy(p => p.Value, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() == 1).Select(g => g.Key),
                StringComparer.OrdinalIgnoreCase);
            int named = 0;
            foreach (KeyValuePair<string, string> pick in picks.Where(p => unique.Contains(p.Value)))
            {
                GridAxisDef? axis = placed.System.FindAxis(pick.Key);
                if (axis != null && !placed.System.Axes.Any(a => a.Id != axis.Id && string.Equals(a.Name, pick.Value, StringComparison.OrdinalIgnoreCase)
                    && unique.Contains(a.Name) && picks.ContainsKey(a.Id)))
                {
                    axis.Name = pick.Value;
                    named++;
                }
            }

            // Trục tool tự đặt tên trùng tên vừa lấy từ bóng → đổi tên tự đặt đó sang tên chưa dùng (không hai trục trùng tên).
            foreach (GridAxisDef axis in placed.System.Axes.Where(a => !picks.ContainsKey(a.Id) || !unique.Contains(picks[a.Id])))
            {
                if (placed.System.Axes.Any(o => o.Id != axis.Id && string.Equals(o.Name, axis.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    axis.Name = "X" + Enumerable.Range(1, 999).First(i => !placed.System.Axes.Any(o => string.Equals(o.Name, "X" + i, StringComparison.OrdinalIgnoreCase)));
                }
            }

            return named;
        }

        /// <summary>
        /// Lưới chung dự án sau khi bấm Xong trong tab xref (câu 8): file tổng chưa có lưới → lưới của xref thành lưới chung; giống hệt → giữ; khác → giữ lưới chung, báo
        /// (gộp hai lưới — chặng X6). Trả lưới cần ghi vào file tổng, null = không ghi.
        /// </summary>
        public static GridSystem? SharedAfter(GridSystem? master, GridSystem? xref, out string note)
        {
            note = string.Empty;
            if (IsEmpty(xref))
            {
                return null;
            }

            if (IsEmpty(master))
            {
                note = "lưới trục của xref thành lưới chung dự án";
                return xref!.Clone();
            }

            if (string.Equals(JsonCodec.Serialize(master!), JsonCodec.Serialize(xref!), StringComparison.Ordinal))
            {
                return null;
            }

            note = "lưới trục trong xref khác lưới chung dự án — giữ lưới chung (gộp hai lưới: chặng sau)";
            return null;
        }

        /// <summary>Chưa có lưới thật: rỗng hoặc đúng lưới mặc định 3 × 3 của khung công trình mới (chưa ai dựng lưới).</summary>
        public static bool IsEmpty(GridSystem? grid) => grid is null || (grid.Axes?.Count ?? 0) == 0
            || string.Equals(JsonCodec.Serialize(grid), JsonCodec.Serialize(TPArch.Core.Project.ProjectModel.DefaultGrid()), StringComparison.Ordinal);
    }
}
