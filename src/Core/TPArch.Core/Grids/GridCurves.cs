using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Nét CAD → đường cho Nét CAD → trục (<c>TPA_GRID_FROM_CURVES</c>, G2): polyline tách thành từng đoạn thẳng / cung.</summary>
    public static class GridCurves
    {
        /// <summary>
        /// Nét → lưới đặt tại chỗ (toạ độ thật giữ nguyên): nhóm theo <see cref="GridSuggest"/>, nét không gộp được = trục lẻ cố định. Gốc lưới =
        /// điểm gắn nhóm đầu (song song: điểm trên trục đầu; quạt / cung: tâm), góc 0. Không có nét → null.
        /// </summary>
        public static PlacedGrid? Import(IReadOnlyList<Curve2> curves, GridTolerances? tolerances, out List<GridSuggestion> suggestions)
        {
            suggestions = new List<GridSuggestion>();
            if (curves is null || curves.Count == 0)
            {
                return null;
            }

            suggestions = GridSuggest.Suggest(curves, tolerances);
            GridSystem world = GridSuggest.ToSystem(curves, suggestions);
            Vector2 origin = suggestions.Count > 0 ? suggestions[0].Anchor : curves[0].Start;
            PlacedGrid placed = PlacedGrid.FromWorld(world, origin, 0);
            placed.System.Overhang = world.Overhang;
            return placed;
        }

        /// <summary>
        /// Thêm hệ trục từ nét CAD vào lưới chung ĐANG CÓ (G8): nét trùng một trục đã có (cùng phương, cách ≤ <see cref="GridTolerances.LintNearCoincident"/>;
        /// cung cùng tâm + bán kính) bỏ qua; nét còn lại gợi ý nhóm như <see cref="Import"/>, đổi về toạ độ của chỗ đặt <paramref name="placement"/> (lưới
        /// mới nằm đúng chỗ nét trên chỗ đặt đó), thêm vào cuối danh sách. Nhóm mới chỉ kéo dài tới nhau (không cắt nhóm cũ). Tên nối tiếp tên đã có (số
        /// tiếp số lớn nhất, chữ tiếp chữ lớn nhất, trục lẻ "X…" chưa dùng). Lưới chung truyền vào không đổi.
        /// </summary>
        public static GridCurveMerge Merge(GridSystem shared, PlacedGrid placement, IReadOnlyList<Curve2> curves, GridTolerances? tolerances)
        {
            if (shared is null)
            {
                throw new ArgumentNullException(nameof(shared));
            }

            if (placement is null)
            {
                throw new ArgumentNullException(nameof(placement));
            }

            GridTolerances tol = tolerances ?? new GridTolerances();
            var result = new GridCurveMerge(shared.Clone());
            List<Curve2> existing = placement.With(shared).Layout(0, tol).Axes.Select(a => a.Curve).ToList();
            var fresh = new List<Curve2>();
            foreach (Curve2 curve in curves ?? Array.Empty<Curve2>())
            {
                if (existing.Any(e => Covers(e, curve, tol)) || fresh.Any(f => Covers(f, curve, tol)))
                {
                    result.Skipped++;
                }
                else
                {
                    fresh.Add(curve);
                }
            }

            if (fresh.Count == 0)
            {
                return result;
            }

            result.Suggestions.AddRange(GridSuggest.Suggest(fresh, tol));
            GridSystem local = PlacedGrid.FromWorld(GridSuggest.ToSystem(fresh, result.Suggestions), placement.Origin, placement.Angle).System;
            GridSystem merged = result.System;
            foreach (GridGroup group in local.Groups)
            {
                merged.Groups.Add(group);
                result.NewIds.Add(group.Id);
            }

            foreach (GridAxisDef axis in local.Axes)
            {
                axis.Name = NextName(merged, axis.Name);
                merged.Axes.Add(axis);
                result.Added++;
                if (string.IsNullOrEmpty(axis.Group))
                {
                    result.NewIds.Add(axis.Id);
                }
            }

            return result;
        }

        /// <summary>Tên cho trục mới thêm vào <paramref name="system"/>: số → số tiếp theo, chữ → chữ tiếp theo, còn lại → "X&lt;n&gt;" chưa dùng.</summary>
        private static string NextName(GridSystem system, string suggested)
        {
            string name = (suggested ?? string.Empty).Trim();
            if (long.TryParse(name, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _))
            {
                return GridNameSequence.NextNumber(system);
            }

            if (GridNameSequence.LetterIndex(name) != null)
            {
                return GridNameSequence.NextLetter(system);
            }

            var used = new HashSet<string>(system.Axes.Select(a => a.Name.Trim()), StringComparer.OrdinalIgnoreCase);
            for (int k = 1; ; k++)
            {
                string free = "X" + k.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (!used.Contains(free))
                {
                    return free;
                }
            }
        }

        /// <summary>Nét <paramref name="curve"/> nằm trên trục <paramref name="axis"/> (đường thẳng: cùng phương + hai đầu sát đường; cung: cùng tâm + bán kính).</summary>
        public static bool Covers(Curve2 axis, Curve2 curve, GridTolerances? tolerances = null)
        {
            if (axis is null || curve is null || axis.IsArc != curve.IsArc)
            {
                return false;
            }

            GridTolerances tol = tolerances ?? new GridTolerances();
            double near = Math.Max(tol.LintNearCoincident, Tolerance.Length);
            if (axis.IsArc)
            {
                return axis.Center.DistanceTo(curve.Center) <= near && Math.Abs(axis.Radius - curve.Radius) <= near;
            }

            Vector2 u = axis.End - axis.Start;
            double length = u.Length;
            if (length < Tolerance.Length)
            {
                return false;
            }

            u = u / length;
            double Off(Vector2 p) => Math.Abs(u.Cross(p - axis.Start));
            return Off(curve.Start) <= near && Off(curve.End) <= near;
        }

        /// <summary>Mô tả ngắn kết quả nhập ("2 nhóm song song, 1 quạt, 3 trục lẻ").</summary>
        public static string Describe(GridSystem system)
        {
            var parts = new List<string>();
            int parallel = system.Groups.Count(g => g.Kind == GridGroupKind.Parallel);
            int radial = system.Groups.Count(g => g.Kind == GridGroupKind.Radial);
            int arcs = system.Groups.Count(g => g.Kind == GridGroupKind.Concentric);
            int free = system.Axes.Count(a => string.IsNullOrEmpty(a.Group));
            if (parallel > 0)
            {
                parts.Add($"{parallel} nhóm song song");
            }

            if (radial > 0)
            {
                parts.Add($"{radial} nhóm quạt");
            }

            if (arcs > 0)
            {
                parts.Add($"{arcs} nhóm cung");
            }

            if (free > 0)
            {
                parts.Add($"{free} trục lẻ");
            }

            return parts.Count == 0 ? "không có trục" : string.Join(", ", parts);
        }

        /// <summary>
        /// Các đoạn của polyline: đỉnh <paramref name="points"/>, độ phồng <paramref name="bulges"/> (bulge = tan(góc ở tâm / 4), dương = ngược chiều kim
        /// đồng hồ) tại đỉnh đầu của mỗi đoạn; đoạn quá ngắn bỏ qua.
        /// </summary>
        public static List<Curve2> FromPolyline(IReadOnlyList<Vector2> points, IReadOnlyList<double>? bulges, bool closed)
        {
            if (points is null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            var result = new List<Curve2>();
            int segments = closed ? points.Count : points.Count - 1;
            for (int i = 0; i < segments; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                if (a.DistanceTo(b) < Tolerance.Length)
                {
                    continue;
                }

                double bulge = bulges != null && i < bulges.Count ? bulges[i] : 0;
                result.Add(Math.Abs(bulge) < 1e-9 ? Curve2.Line(a, b) : FromBulge(a, b, bulge));
            }

            return result;
        }

        /// <summary>Cung từ <paramref name="a"/> tới <paramref name="b"/> theo bulge (Curve2 luôn quét ngược chiều kim đồng hồ).</summary>
        public static Curve2 FromBulge(Vector2 a, Vector2 b, double bulge)
        {
            double theta = 4 * Math.Atan(Math.Abs(bulge));
            double chord = a.DistanceTo(b);
            double radius = chord / (2 * Math.Sin(theta / 2));
            Vector2 from = bulge > 0 ? a : b;
            Vector2 to = bulge > 0 ? b : a;

            // Tâm nằm bên trái dây from → to (quét ngược chiều kim đồng hồ), cách trung điểm r·cos(θ/2) (θ > π → sang phải).
            Vector2 mid = (from + to) * 0.5;
            Vector2 u = (to - from) / chord;
            double h = radius * Math.Cos(theta / 2);
            Vector2 center = mid + (u.PerpendicularLeft() * h);
            double start = Math.Atan2(from.Y - center.Y, from.X - center.X);
            return Curve2.Arc(center, radius, start, theta);
        }
    }

    /// <summary>Kết quả <see cref="GridCurves.Merge"/>: lưới chung sau khi thêm + số trục thêm / nét bỏ qua + mã dòng mới (nhóm, trục lẻ).</summary>
    public sealed class GridCurveMerge
    {
        public GridCurveMerge(GridSystem system)
        {
            System = system ?? throw new ArgumentNullException(nameof(system));
        }

        public GridSystem System { get; }

        public List<GridSuggestion> Suggestions { get; } = new List<GridSuggestion>();

        /// <summary>Số trục thêm vào lưới chung.</summary>
        public int Added { get; internal set; }

        /// <summary>Số nét bỏ qua vì trùng trục đã có / trùng nét khác.</summary>
        public int Skipped { get; internal set; }

        /// <summary>Mã các dòng mới của bảng lưới (nhóm mới + trục lẻ mới), theo thứ tự thêm.</summary>
        public List<string> NewIds { get; } = new List<string>();
    }
}
