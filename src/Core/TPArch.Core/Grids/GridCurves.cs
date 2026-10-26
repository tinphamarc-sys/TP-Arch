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
}
