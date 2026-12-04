using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Dạng phòng nhận ra từ biên.</summary>
    public enum RoomShape
    {
        /// <summary>4 cạnh thẳng, 4 góc vuông.</summary>
        Rectangle,

        /// <summary>Mọi cạnh thẳng song song / vuông góc với nhau (chữ L, chữ U…).</summary>
        Orthogonal,

        /// <summary>Đa giác có cạnh xiên.</summary>
        Polygon,

        /// <summary>Có cạnh cung.</summary>
        Curved,
    }

    /// <summary>Một cạnh biên phòng (đi ngược chiều kim đồng hồ, trong phòng nằm bên TRÁI). Cạnh cung có <see cref="Bulge"/> ≠ 0.</summary>
    public sealed class RoomEdge
    {
        public RoomEdge(int index, Vector2 start, Vector2 end, double bulge)
        {
            Index = index;
            Start = start;
            End = end;
            Bulge = bulge;
            Length = ArcFit.SegmentLength(start, end, bulge);
            Vector2 chord = end - start;
            Direction = chord.Length > Tolerance.Length ? chord.Normalized() : Vector2.UnitX;
            Outward = new Vector2(Direction.Y, -Direction.X);
        }

        public int Index { get; }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public double Bulge { get; }

        /// <summary>Dài thật (cung tính theo cung).</summary>
        public double Length { get; }

        /// <summary>Hướng dây cung Start → End.</summary>
        public Vector2 Direction { get; }

        /// <summary>Pháp tuyến đơn vị hướng RA NGOÀI phòng (phía tường).</summary>
        public Vector2 Outward { get; }

        public bool IsArc => Math.Abs(Bulge) > 1e-9;

        public Vector2 Mid => ArcFit.MidPoint(Start, End, Bulge);
    }

    /// <summary>Một mặt đứng nội thất: nhìn từ tâm phòng về phía cạnh <see cref="EdgeIndex"/>.</summary>
    public sealed class RoomElevationPick
    {
        public RoomElevationPick(string name, int side, int edgeIndex, Vector2 look)
        {
            Name = name;
            Side = side;
            EdgeIndex = edgeIndex;
            Look = look;
        }

        /// <summary>"A" / "B" / "C" / "D".</summary>
        public string Name { get; }

        /// <summary>0 = trên, 1 = phải, 2 = dưới, 3 = trái (theo trục chính của phòng).</summary>
        public int Side { get; }

        public int EdgeIndex { get; }

        /// <summary>Hướng nhìn (đơn vị) từ tâm phòng về tường.</summary>
        public Vector2 Look { get; }
    }

    /// <summary>Kết quả phân tích biên phòng: điểm (ngược chiều kim đồng hồ), diện tích / chu vi, tâm, cạnh, dạng, trục chính, 4 mặt đứng gợi ý.</summary>
    public sealed class RoomAnalysis
    {
        public RoomAnalysis(IReadOnlyList<Vector2> points, double area, double perimeter, Vector2 centroid, IReadOnlyList<RoomEdge> edges, RoomShape shape,
            double axisAngle, IReadOnlyList<RoomElevationPick> elevations)
        {
            Points = points;
            Area = area;
            Perimeter = perimeter;
            Centroid = centroid;
            Edges = edges;
            Shape = shape;
            AxisAngle = axisAngle;
            Elevations = elevations;
        }

        public IReadOnlyList<Vector2> Points { get; }

        /// <summary>mm².</summary>
        public double Area { get; }

        /// <summary>mm.</summary>
        public double Perimeter { get; }

        public Vector2 Centroid { get; }

        public IReadOnlyList<RoomEdge> Edges { get; }

        public RoomShape Shape { get; }

        /// <summary>Góc trục chính (radian, trong [−45°, 45°)) = phương cạnh dài nhất.</summary>
        public double AxisAngle { get; }

        /// <summary>Mặt đứng gợi ý A (trên) → B (phải) → C (dưới) → D (trái); phía không có tường nào → không có mặt đứng.</summary>
        public IReadOnlyList<RoomElevationPick> Elevations { get; }
    }

    /// <summary>
    /// Hình học phòng cho Triển khai phòng (chặng TK1, spec docs/specs/project/room-deploy.md): kiểm tra polyline biên thông thủy, phân tích cạnh / tâm / dạng, gợi ý
    /// 4 mặt đứng nội thất cho MỌI dạng phòng (không coi phòng nào cũng chữ nhật). Thuần — test <c>RoomGeometryTests</c>.
    /// </summary>
    public static class RoomGeometry
    {
        /// <summary>Cạnh ngắn hơn số này (mm) = đỉnh thừa / vẽ lỗi.</summary>
        public const double MinEdge = 50;

        /// <summary>Diện tích nhỏ nhất (mm²) = 0,1 m².</summary>
        public const double MinArea = 100000;

        private static readonly string[] SideNames = { "A", "B", "C", "D" };

        /// <summary>
        /// Lỗi của polyline biên (rỗng = dùng được): chưa khép kín, ít đỉnh, diện tích quá nhỏ, cạnh quá ngắn, tự cắt. Polyline mở nhưng điểm cuối trùng điểm đầu
        /// coi như kín. <paramref name="bulges"/> (tùy chọn) = độ cong từng cạnh như polyline AutoCAD.
        /// </summary>
        /// <param name="minEdge">Cạnh ngắn nhất cho phép (mm) — mặc định <see cref="MinEdge"/>; biên dò trên nét đối tác dùng số nhỏ (gờ cột 50 mm là hình thật — 27/11).</param>
        public static List<string> Validate(IReadOnlyList<Vector2> points, bool closed, IReadOnlyList<double>? bulges = null, double minEdge = MinEdge)
        {
            var errors = new List<string>();
            List<Vector2> pts = (points ?? Array.Empty<Vector2>()).ToList();
            if (!closed && pts.Count > 3 && pts[0].IsEqualTo(pts[pts.Count - 1], 1))
            {
                pts.RemoveAt(pts.Count - 1);
                closed = true;
            }

            if (!closed)
            {
                errors.Add("Polyline chưa khép kín — bật Closed (PEDIT › Close) rồi chọn lại.");
                return errors;
            }

            if (pts.Count < 3)
            {
                errors.Add("Biên phòng cần ít nhất 3 đỉnh.");
                return errors;
            }

            for (int i = 0; i < pts.Count; i++)
            {
                double bulge = bulges != null && i < bulges.Count ? bulges[i] : 0;
                double length = ArcFit.SegmentLength(pts[i], pts[(i + 1) % pts.Count], bulge);
                if (length < minEdge)
                {
                    errors.Add($"Cạnh {i + 1} chỉ dài {Mm(length)} mm (< {Mm(minEdge)}) — xóa đỉnh thừa.");
                }
            }

            List<Vector2> chords = Densify(pts, bulges);
            if (FindSelfIntersection(chords, out Vector2 at))
            {
                errors.Add($"Polyline tự cắt nhau gần ({Mm(at.X)}, {Mm(at.Y)}) — vẽ lại biên không chéo nhau.");
            }
            else if (Math.Abs(Polyline2.SignedArea(chords)) < MinArea)
            {
                errors.Add("Diện tích phòng quá nhỏ (< 0,1 m²).");
            }

            return errors;
        }

        /// <summary>Đỉnh + độ cong (polyline AutoCAD) → điểm (cạnh cung chia dây cung võng ≤ 0,5 mm), như biên phòng / tường cong của tool.</summary>
        public static List<Vector2> Densify(IReadOnlyList<Vector2> points, IReadOnlyList<double>? bulges)
        {
            var result = new List<Vector2>();
            if (points is null)
            {
                return result;
            }

            for (int i = 0; i < points.Count; i++)
            {
                double bulge = bulges != null && i < bulges.Count ? bulges[i] : 0;
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                result.Add(a);
                if (Math.Abs(bulge) > 1e-9)
                {
                    List<Vector2> arc = ArcFit.Densify(a, b, bulge);
                    result.AddRange(arc.Skip(1).Take(Math.Max(0, arc.Count - 2)));
                }
            }

            return result;
        }

        /// <summary>Phân tích biên phòng (điểm bất kỳ chiều, có thể là dây cung của cạnh cung).</summary>
        public static RoomAnalysis Analyze(IReadOnlyList<Vector2> boundary)
        {
            List<Vector2> points = RegionFinder.Simplify(boundary ?? throw new ArgumentNullException(nameof(boundary)));
            if (points.Count < 3)
            {
                throw new ArgumentException("Biên phòng cần ít nhất 3 đỉnh.", nameof(boundary));
            }

            if (Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            List<BulgePoint> compressed = ArcFit.Compress(points, true);
            var edges = new List<RoomEdge>();
            for (int i = 0; i < compressed.Count; i++)
            {
                BulgePoint a = compressed[i];
                edges.Add(new RoomEdge(i, a.Point, compressed[(i + 1) % compressed.Count].Point, a.Bulge));
            }

            double axis = AxisAngle(edges);
            RoomShape shape = ShapeOf(edges, axis);
            return new RoomAnalysis(points, ArcFit.Area(points), ArcFit.Perimeter(points), Polyline2.Centroid(points), edges, shape, axis,
                PickElevations(edges, axis));
        }

        /// <summary>Hướng nhìn của phía <paramref name="side"/> (0 trên, 1 phải, 2 dưới, 3 trái) theo trục chính <paramref name="axisAngle"/>.</summary>
        public static Vector2 SideDirection(double axisAngle, int side)
        {
            double angle = axisAngle + (Math.PI / 2) - (side * Math.PI / 2);
            return new Vector2(Math.Cos(angle), Math.Sin(angle));
        }

        /// <summary>
        /// Mỗi phía (A trên, B phải, C dưới, D trái — theo trục chính) chọn cạnh DÀI NHẤT có pháp tuyến ra ngoài lệch phía đó ≤ 45°. Phòng chữ L / đa giác: mỗi phía
        /// một tường chính; phía không có cạnh nào → bỏ (người dùng chọn cạnh khác ở bảng).
        /// </summary>
        public static List<RoomElevationPick> PickElevations(IReadOnlyList<RoomEdge> edges, double axisAngle)
        {
            var picks = new List<RoomElevationPick>();
            double limit = Math.Cos(Math.PI / 4) - 1e-9;
            for (int side = 0; side < 4; side++)
            {
                Vector2 look = SideDirection(axisAngle, side);
                RoomEdge? best = edges
                    .Where(e => e.Outward.Dot(look) >= limit)
                    .OrderByDescending(e => e.Length)
                    .ThenBy(e => e.Index)
                    .FirstOrDefault();
                if (best != null)
                {
                    picks.Add(new RoomElevationPick(SideNames[side], side, best.Index, look));
                }
            }

            return picks;
        }

        /// <summary>Mặt đứng cho một cạnh người dùng chọn: hướng nhìn = pháp tuyến ra ngoài của cạnh, tên giữ nguyên.</summary>
        public static RoomElevationPick PickEdge(RoomAnalysis analysis, string name, int edgeIndex)
        {
            if (analysis is null)
            {
                throw new ArgumentNullException(nameof(analysis));
            }

            if (edgeIndex < 0 || edgeIndex >= analysis.Edges.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(edgeIndex), "Cạnh không có trong biên phòng.");
            }

            RoomEdge edge = analysis.Edges[edgeIndex];
            int side = NearestSide(analysis.AxisAngle, edge.Outward);
            return new RoomElevationPick(name ?? SideNames[side], side, edgeIndex, edge.Outward);
        }

        /// <summary>
        /// Điểm đặt tag phòng NẰM TRONG biên: tâm nếu ở trong; không (chữ L, đa giác lõm) → điểm giữa đoạn trong dài nhất của các đường ngang / dọc qua tâm.
        /// </summary>
        public static Vector2 LabelPoint(IReadOnlyList<Vector2> polygon)
        {
            if (polygon is null || polygon.Count < 3)
            {
                return Vector2.Zero;
            }

            Vector2 centroid = Polyline2.Centroid(polygon);
            if (RegionFinder.Contains(polygon, centroid))
            {
                return centroid;
            }

            Vector2 best = centroid;
            double bestLength = -1;
            foreach (Vector2 dir in new[] { Vector2.UnitX, Vector2.UnitY })
            {
                var probe = new Segment2(centroid - (dir * 1e7), centroid + (dir * 1e7));
                var hits = new List<double>();
                for (int i = 0; i < polygon.Count; i++)
                {
                    var edge = new Segment2(polygon[i], polygon[(i + 1) % polygon.Count]);
                    if (probe.TryIntersectLines(edge, out _, out double t, out double u) && u >= 0 && u < 1)
                    {
                        hits.Add(t);
                    }
                }

                hits.Sort();
                for (int k = 0; k + 1 < hits.Count; k++)
                {
                    Vector2 mid = probe.PointAt((hits[k] + hits[k + 1]) / 2);
                    double length = (hits[k + 1] - hits[k]) * probe.Length;
                    if (length > bestLength && RegionFinder.Contains(polygon, mid))
                    {
                        bestLength = length;
                        best = mid;
                    }
                }
            }

            return best;
        }

        /// <summary>Có hai cạnh không kề nhau cắt nhau không (đa giác kín).</summary>
        public static bool FindSelfIntersection(IReadOnlyList<Vector2> polygon, out Vector2 point)
        {
            point = Vector2.Zero;
            int n = polygon?.Count ?? 0;
            if (n < 4)
            {
                return false;
            }

            for (int i = 0; i < n; i++)
            {
                var a = new Segment2(polygon![i], polygon[(i + 1) % n]);
                for (int j = i + 1; j < n; j++)
                {
                    if (j == i || (j + 1) % n == i || (i + 1) % n == j)
                    {
                        continue; // cạnh kề nhau chung một đỉnh
                    }

                    var b = new Segment2(polygon[j], polygon[(j + 1) % n]);
                    if (a.TryIntersectLines(b, out Vector2 hit, out double ta, out double tb)
                        && ta > -1e-9 && ta < 1 + 1e-9 && tb > -1e-9 && tb < 1 + 1e-9)
                    {
                        point = hit;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Hai cạnh lệch phương (quy về 90°) không quá số này (radian) tính chung một phương khi tìm trục chính (~0,2°: tường đo lệch vài phần nghìn mm).</summary>
        private const double AxisBucket = 0.0035;

        /// <summary>
        /// Trục chính = phương (quy về 90°) có TỔNG chiều dài cạnh thẳng lớn nhất; góc lấy theo cạnh dài nhất của phương đó. Trước 04/12 lấy cạnh dài nhất → phòng chữ L có một
        /// tường ngoài xiên 1,1° dài nhất làm cả bộ dim / mặt cắt xiên theo (ảnh thử ABC_HOUSE "DIM LỖI").
        /// </summary>
        private static double AxisAngle(IReadOnlyList<RoomEdge> edges)
        {
            double quarter = Math.PI / 2;
            double Fold(RoomEdge e)
            {
                double angle = Math.Atan2(e.Direction.Y, e.Direction.X);
                return angle - (Math.Floor((angle + (Math.PI / 4)) / quarter) * quarter); // [-45°, 45°)
            }

            List<RoomEdge> straight = edges.Where(e => !e.IsArc && e.Length > Tolerance.Length).ToList();
            if (straight.Count == 0)
            {
                straight = edges.Where(e => e.Length > Tolerance.Length).ToList();
            }

            var buckets = new List<(double Angle, double Total, double Longest)>();
            foreach (RoomEdge edge in straight)
            {
                double angle = Fold(edge);
                int hit = buckets.FindIndex(b => Math.Abs(b.Angle - angle) <= AxisBucket || Math.Abs(Math.Abs(b.Angle - angle) - quarter) <= AxisBucket);
                if (hit < 0)
                {
                    buckets.Add((angle, edge.Length, edge.Length));
                }
                else
                {
                    (double a, double total, double longest) = buckets[hit];
                    buckets[hit] = (edge.Length > longest ? angle : a, total + edge.Length, Math.Max(longest, edge.Length));
                }
            }

            if (buckets.Count == 0)
            {
                return 0;
            }

            double best = buckets.OrderByDescending(b => b.Total).First().Angle;
            return Math.Abs(best) < 1e-9 ? 0 : best;
        }

        private static RoomShape ShapeOf(IReadOnlyList<RoomEdge> edges, double axis)
        {
            if (edges.Any(e => e.IsArc))
            {
                return RoomShape.Curved;
            }

            var ux = new Vector2(Math.Cos(axis), Math.Sin(axis));
            bool orthogonal = edges.All(e => Math.Abs(e.Direction.Dot(ux)) > 1 - 1e-6 || Math.Abs(e.Direction.Dot(ux)) < 1e-6);
            if (!orthogonal)
            {
                return RoomShape.Polygon;
            }

            return edges.Count == 4 ? RoomShape.Rectangle : RoomShape.Orthogonal;
        }

        public static int NearestSide(double axis, Vector2 direction)
        {
            int best = 0;
            double bestDot = double.MinValue;
            for (int side = 0; side < 4; side++)
            {
                double dot = SideDirection(axis, side).Dot(direction);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    best = side;
                }
            }

            return best;
        }

        private static string Mm(double value) => value.ToString("0", CultureInfo.InvariantCulture);
    }
}
