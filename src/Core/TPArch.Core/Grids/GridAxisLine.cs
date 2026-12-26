using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Nét trục trên màn hình so với hình tool đã ghi (toạ độ bản vẽ): cặp đỉnh trước → sau để dò cả lưới cùng dời / xoay / lật / phóng (<see cref="PlanarMap.Fit"/>), hình
    /// hiện tại để lưới tính theo đúng nét người dùng sửa (AGENTS mục 29, 37). Thuần — test <c>GridAxisLineTests</c>.
    /// </summary>
    public sealed class GridAxisLine
    {
        /// <summary>Sai số "không đổi" (mm).</summary>
        public const double Tolerance = 0.5;

        internal GridAxisLine(IReadOnlyList<(Vector2 From, Vector2 To)>? pairs, Curve2? now, Vector2 start, Vector2 end, bool changed)
        {
            Pairs = pairs;
            Now = now;
            Start = start;
            End = end;
            Changed = changed;
            Map = changed && pairs != null ? PlanarMap.Fit(pairs, Tolerance) : null;
        }

        /// <summary>Đỉnh (và điểm giữa cung) trước → sau; null = số đỉnh đã đổi (thêm / bớt đỉnh).</summary>
        public IReadOnlyList<(Vector2 From, Vector2 To)>? Pairs { get; }

        /// <summary>Hình hiện tại khi vẫn là MỘT đoạn thẳng / một cung; null = gãy khúc.</summary>
        public Curve2? Now { get; }

        /// <summary>Hai đầu hiện tại (nét gãy khúc: đỉnh đầu, đỉnh cuối).</summary>
        public Vector2 Start { get; }

        public Vector2 End { get; }

        public bool Changed { get; }

        /// <summary>Phép dời / xoay / lật / phóng đưa hình cũ thành hình hiện tại; null = không đổi hoặc hình bị sửa.</summary>
        public PlanarMap? Map { get; }

        /// <summary>Cả nét dời / xoay, không đổi dạng.</summary>
        public bool Rigid => Map != null && Map.IsRigid();

        /// <summary>So hình hiện tại <paramref name="now"/> với hình đã ghi <paramref name="drawn"/>; thiếu dữ liệu → null.</summary>
        public static GridAxisLine? Read(IReadOnlyList<BulgePoint> drawn, bool drawnClosed, IReadOnlyList<BulgePoint> now, bool nowClosed)
        {
            if (drawn is null || now is null || drawn.Count < 2 || now.Count < 2)
            {
                return null;
            }

            List<(Vector2, Vector2)>? pairs = null;
            bool sameBulges = true;
            if (drawn.Count == now.Count && drawnClosed == nowClosed)
            {
                pairs = drawn.Zip(now, (a, b) => (a.Point, b.Point)).ToList();
                int segments = drawnClosed ? drawn.Count : drawn.Count - 1; // đỉnh cuối của nét hở: bulge không có nghĩa
                for (int i = 0; i < segments; i++)
                {
                    sameBulges &= Math.Abs(Math.Abs(drawn[i].Bulge) - Math.Abs(now[i].Bulge)) <= GridAxisPolyline.AngleTolerance;
                    if (Math.Abs(drawn[i].Bulge) > GridAxisPolyline.AngleTolerance || Math.Abs(now[i].Bulge) > GridAxisPolyline.AngleTolerance)
                    {
                        pairs.Add((Middle(drawn, i), Middle(now, i))); // điểm giữa cung: phân biệt lật với xoay, thấy cung bị uốn
                    }
                }
            }

            bool changed = pairs is null || !sameBulges || pairs.Any(p => p.Item1.DistanceTo(p.Item2) > Tolerance);
            return new GridAxisLine(pairs, Single(now, nowClosed), now[0].Point, now[now.Count - 1].Point, changed);
        }

        /// <summary>Cả nét <paramref name="drawn"/> đi qua một phép biến đổi.</summary>
        public static GridAxisLine Of(Curve2 drawn, Func<Vector2, Vector2> map)
        {
            if (drawn is null)
            {
                throw new ArgumentNullException(nameof(drawn));
            }

            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            var pairs = new List<(Vector2 From, Vector2 To)> { (drawn.Start, map(drawn.Start)), (drawn.End, map(drawn.End)) };
            if (drawn.IsArc)
            {
                pairs.Add((drawn.PointAt(0.5), map(drawn.PointAt(0.5))));
            }

            return new GridAxisLine(pairs, Through(drawn, map), pairs[0].To, pairs[1].To, pairs.Any(p => p.From.DistanceTo(p.To) > Tolerance));
        }

        /// <summary>Chỉ biết hai đầu mới (nét gãy khúc).</summary>
        public static GridAxisLine Between(Vector2 start, Vector2 end) => new GridAxisLine(null, null, start, end, true);

        /// <summary>Đường trục sau phép biến đổi (cung giữ chiều quét ngược kim đồng hồ); suy biến → null.</summary>
        public static Curve2? Through(Curve2 curve, Func<Vector2, Vector2> map)
        {
            Vector2 a = map(curve.Start), b = map(curve.End);
            if (!curve.IsArc)
            {
                return a.DistanceTo(b) > Geometry.Tolerance.Length ? Curve2.Line(a, b) : null;
            }

            if (CurveBulges.IsFullCircle(curve))
            {
                Vector2 center = map(curve.Center);
                return Curve2.Arc(center, center.DistanceTo(a), (a - center).Angle, curve.Sweep);
            }

            return GridAxisEdits.ArcThrough(a, map(curve.PointAt(0.5)), b);
        }

        /// <summary>Hai đường trùng nhau (không kể chiều đi).</summary>
        public static bool Same(Curve2 a, Curve2 b, double tolerance = Tolerance)
        {
            if (a.IsArc != b.IsArc || a.PointAt(0.5).DistanceTo(b.PointAt(0.5)) > tolerance)
            {
                return false;
            }

            return (a.Start.DistanceTo(b.Start) <= tolerance && a.End.DistanceTo(b.End) <= tolerance)
                || (a.Start.DistanceTo(b.End) <= tolerance && a.End.DistanceTo(b.Start) <= tolerance);
        }

        /// <summary>Đa tuyến đi trên một đường thẳng / một cung / một vòng tròn, kể cả có thêm đỉnh ở giữa → đường đó; gãy khúc, đi ngược lại → null.</summary>
        internal static Curve2? Single(IReadOnlyList<BulgePoint> points, bool closed)
        {
            if (closed)
            {
                bool circle = points.Count == 2 && Math.Abs(points[0].Bulge - 1) < 1e-6 && Math.Abs(points[1].Bulge - 1) < 1e-6
                    && points[0].Point.DistanceTo(points[1].Point) > Tolerance;
                Vector2 center = (points[0].Point + points[points.Count - 1].Point) / 2;
                return circle ? Curve2.Arc(center, points[0].Point.DistanceTo(center), (points[0].Point - center).Angle, 2 * Math.PI) : null;
            }

            List<int> steps = Enumerable.Range(0, points.Count - 1).Where(i => points[i].Point.DistanceTo(points[i + 1].Point) > Geometry.Tolerance.Length).ToList();
            Vector2 first = points[0].Point, last = points[points.Count - 1].Point;
            if (steps.All(i => Math.Abs(points[i].Bulge) <= GridAxisPolyline.AngleTolerance))
            {
                if (first.DistanceTo(last) <= Tolerance)
                {
                    return null;
                }

                Vector2 along = (last - first).Normalized();
                return steps.All(i => (points[i + 1].Point - points[i].Point).Dot(along) > 0 && Math.Abs((points[i].Point - first).Cross(along)) <= Tolerance) ? Curve2.Line(first, last) : null;
            }

            if (steps.Any(i => Math.Abs(points[i].Bulge) <= GridAxisPolyline.AngleTolerance || Math.Sign(points[i].Bulge) != Math.Sign(points[steps[0]].Bulge)))
            {
                return null;
            }

            List<Curve2> arcs = steps.Select(i => GridCurves.FromBulge(points[i].Point, points[i + 1].Point, points[i].Bulge)).ToList();
            if (arcs.Count == 1)
            {
                return arcs[0];
            }

            Curve2 longest = arcs.OrderByDescending(a => a.Length).First();
            double sweep = arcs.Sum(a => a.Sweep);
            bool round = sweep < 2 * Math.PI && arcs.All(a => new[] { a.Start, a.PointAt(0.5), a.End }.All(p => Math.Abs(p.DistanceTo(longest.Center) - longest.Radius) <= Tolerance));
            return round ? Curve2.Arc(longest.Center, longest.Radius, ((points[steps[0]].Bulge > 0 ? first : last) - longest.Center).Angle, sweep) : null;
        }

        private static Vector2 Middle(IReadOnlyList<BulgePoint> points, int index)
        {
            Vector2 a = points[index].Point, b = points[(index + 1) % points.Count].Point;
            Vector2 d = b - a;
            return ((a + b) / 2) - (d.PerpendicularLeft() * (points[index].Bulge / 2)); // độ võng = bulge × nửa dây cung, bulge dương phình sang phải
        }
    }
}
