using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một đoạn CUNG của đường vẽ tường (đoạn gốc <see cref="Segment"/>: đỉnh i → i + 1, bulge của đỉnh i).</summary>
    public sealed class WallArc
    {
        internal WallArc(int segment, Vector2 center, double radius, double sweep)
        {
            Segment = segment;
            Center = center;
            Radius = radius;
            Sweep = sweep;
        }

        /// <summary>Chỉ số đoạn gốc trong <see cref="Wall.Path"/>.</summary>
        public int Segment { get; }

        public Vector2 Center { get; }

        public double Radius { get; }

        /// <summary>Góc quét có dấu (radian): dương = ngược chiều kim đồng hồ (bulge &gt; 0) — tâm ở bên TRÁI đường vẽ.</summary>
        public double Sweep { get; }

        /// <summary>+1 khi cung quay trái (tâm bên trái đường vẽ), −1 khi quay phải.</summary>
        public double Turn => Math.Sign(Sweep);

        /// <summary>Bán kính của đường song song dời <paramref name="offset"/> (dương = sang trái đường vẽ).</summary>
        public double RadiusAt(double offset) => Radius - (Turn * offset);

        /// <summary>Độ dài cung của đường song song dời <paramref name="offset"/>.</summary>
        public double LengthAt(double offset) => Math.Abs(Sweep) * RadiusAt(offset);
    }

    /// <summary>
    /// Đường vẽ tường có đoạn CUNG (G5, spec grid-v2 "tường cong"): dữ liệu giữ cung thật (<see cref="WallVertex.Bulge"/>); hình học (mép, nối, cắt cửa,
    /// mặt cắt, 3D, sàn / phòng) dùng đường đã chia dây cung võng ≤ <see cref="MaxSagitta"/> mm — chung một hàm <see cref="Points"/> để mọi phần khớp
    /// nhau; khối lượng dùng công thức cung thật (<see cref="Arcs"/>). Tường không có cung → đúng các đỉnh như cũ.
    /// </summary>
    public static class WallPath
    {
        /// <summary>Độ võng tối đa của dây cung (mm) — sai số chiều dài ~1/30000, không thấy được trên bản vẽ.</summary>
        public const double MaxSagitta = 0.5;

        /// <summary>|bulge| nhỏ hơn coi là đoạn thẳng.</summary>
        public const double StraightBulge = 1e-9;

        public static bool HasArcs(Wall wall) => wall != null && wall.Path.Any(v => Math.Abs(v.Bulge) > StraightBulge) && Arcs(wall).Count > 0;

        /// <summary>Các điểm của đường vẽ (cung đã chia dây cung). Không có cung → đúng <see cref="Wall.Path"/> như trước.</summary>
        public static List<Vector2> Points(Wall wall) => Densify(wall, out _);

        /// <summary>
        /// Đoạn gốc (chỉ số đỉnh đầu trong <see cref="Wall.Path"/>) của từng đoạn của <c>Polyline2.Segments(RemoveDuplicates(Points))</c>; dây cung của
        /// cùng một cung có cùng chỉ số.
        /// </summary>
        public static List<int> SegmentSources(Wall wall)
        {
            List<Vector2> points = Densify(wall, out List<int> sources);
            if (!HasArcs(wall))
            {
                // Đường cũ: nguồn theo đoạn của đường đã bỏ điểm trùng (mỗi đoạn một nguồn).
                int count = Polyline2.Segments(Polyline2.RemoveDuplicates(points, wall.Closed), wall.Closed).Count;
                return Enumerable.Range(0, count).ToList();
            }

            return sources;
        }

        /// <summary>
        /// Các nhóm đoạn liền nhau cùng một đoạn gốc (dây cung của cùng một cung; đoạn thẳng = nhóm 1 đoạn): chỉ số đoạn đầu / cuối trong
        /// <c>Polyline2.Segments(RemoveDuplicates(Points))</c> + đoạn gốc.
        /// </summary>
        public static List<(int First, int Last, int Source)> SegmentGroups(Wall wall)
        {
            List<int> sources = SegmentSources(wall);
            var groups = new List<(int First, int Last, int Source)>();
            for (int k = 0; k < sources.Count; k++)
            {
                if (groups.Count > 0 && groups[groups.Count - 1].Source == sources[k])
                {
                    (int first, _, int source) = groups[groups.Count - 1];
                    groups[groups.Count - 1] = (first, k, source);
                }
                else
                {
                    groups.Add((k, k, sources[k]));
                }
            }

            return groups;
        }

        /// <summary>Các đoạn cung của đường vẽ (theo thứ tự đoạn).</summary>
        public static List<WallArc> Arcs(Wall wall)
        {
            var result = new List<WallArc>();
            if (wall is null)
            {
                return result;
            }

            int n = wall.Path.Count;
            int segments = wall.Closed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                if (ArcOf(wall.Path[i], wall.Path[(i + 1) % n], i) is WallArc arc)
                {
                    result.Add(arc);
                }
            }

            return result;
        }

        /// <summary>Cung từ đỉnh <paramref name="a"/> tới <paramref name="b"/> theo bulge của <paramref name="a"/>; thẳng / hai đỉnh trùng → null.</summary>
        public static WallArc? ArcOf(WallVertex a, WallVertex b, int segment = 0)
        {
            var p = new Vector2(a.X, a.Y);
            var q = new Vector2(b.X, b.Y);
            double chord = p.DistanceTo(q);
            if (Math.Abs(a.Bulge) <= StraightBulge || chord <= Tolerance.Length)
            {
                return null;
            }

            double theta = 4 * Math.Atan(Math.Abs(a.Bulge));
            double radius = chord / (2 * Math.Sin(theta / 2));
            double turn = Math.Sign(a.Bulge);
            Vector2 u = (q - p) / chord;
            Vector2 center = ((p + q) * 0.5) + (u.PerpendicularLeft() * (turn * radius * Math.Cos(theta / 2)));
            return new WallArc(segment, center, radius, turn * theta);
        }

        /// <summary>
        /// Bỏ đỉnh trùng liền nhau (đoạn suy biến — giữ bulge của đỉnh sau), tường kín bỏ đỉnh cuối trùng đỉnh đầu; đỉnh cuối tường hở bulge = 0.
        /// Trả về bản sao.
        /// </summary>
        public static List<WallVertex> Clean(IEnumerable<WallVertex> vertices, bool closed)
        {
            var result = new List<WallVertex>();
            foreach (WallVertex v in vertices ?? Enumerable.Empty<WallVertex>())
            {
                var copy = new WallVertex(v.X, v.Y, Math.Abs(v.Bulge) > StraightBulge ? v.Bulge : 0);
                if (result.Count > 0 && Same(result[result.Count - 1], copy))
                {
                    result[result.Count - 1] = copy;
                    continue;
                }

                result.Add(copy);
            }

            if (closed)
            {
                while (result.Count > 1 && Same(result[result.Count - 1], result[0]))
                {
                    result.RemoveAt(result.Count - 1);
                }
            }
            else if (result.Count > 0)
            {
                result[result.Count - 1].Bulge = 0;
            }

            return result;
        }

        /// <summary>Đầu và cuối đường vẽ cách nhau tới mức này (mm) = người dùng bấm lại đúng điểm đầu.</summary>
        public const double LoopGap = 1;

        /// <summary>
        /// Đường vẽ quay về điểm đầu là tường KÍN — người dùng bấm lại điểm đầu rồi Space, không cần gõ "Đóng" (24/12: để hở thì góc cuối thiếu một ô vuông). Hai đầu
        /// còn hở tới <paramref name="reach"/> mm (= bề dày tường, như hai tường riêng tự trim góc L; 0 = chỉ nhận điểm trùng) và hai đoạn đầu / cuối đều thẳng → kéo hai đoạn
        /// gặp nhau ở góc. Không phải vòng kín → trả về đường cũ. Bản sao, không sửa đầu vào.
        /// </summary>
        public static List<WallVertex> CloseLoop(IEnumerable<WallVertex> vertices, double reach, out bool closed)
        {
            List<WallVertex> path = Clean(vertices, false);
            closed = false;
            int last = path.Count - 1;
            bool arcs = path.Any(v => Math.Abs(v.Bulge) > StraightBulge);
            if (last < (arcs ? 2 : 3))
            {
                return path;
            }

            Vector2 At(int i) => new Vector2(path[i].X, path[i].Y);
            List<Vector2> loop = Enumerable.Range(0, last + 1).Select(At).ToList();
            if (!arcs && Math.Abs(Polyline2.SignedArea(loop)) <= Polyline2.Length(loop, false) * LoopGap)
            {
                return path; // vẽ đi rồi vẽ ngược lại trên chính nó: không ôm vùng nào
            }

            double gap = At(0).DistanceTo(At(last));
            if (gap <= LoopGap)
            {
                path.RemoveAt(last);
                closed = true;
                return path;
            }

            if (gap > reach + Tolerance.Length || Math.Abs(path[0].Bulge) > StraightBulge || Math.Abs(path[last - 1].Bulge) > StraightBulge)
            {
                return path;
            }

            var first = new Segment2(At(0), At(1));
            var final = new Segment2(At(last - 1), At(last));
            double sine = Math.Abs(first.Direction.Cross(final.Direction));
            if (sine >= WallJoiner.ParallelSine)
            {
                // Góc L của chính nó: điểm gặp nhau phải nằm sát cả hai đầu, không nuốt hết đoạn nào.
                if (first.TryIntersectLines(final, out Vector2 corner, out double onFirst, out double onFinal) && onFirst < 1 && onFinal > 0
                    && corner.DistanceTo(At(0)) <= reach + Tolerance.Length && corner.DistanceTo(At(last)) <= reach + Tolerance.Length)
                {
                    path[0] = new WallVertex(corner.X, corner.Y);
                    path.RemoveAt(last);
                    closed = true;
                }
            }
            else if (Math.Abs((At(last) - At(0)).Dot(first.LeftNormal)) <= LoopGap && first.Direction.Dot(final.Direction) > 0)
            {
                path.RemoveAt(last); // bắt đầu giữa một mảng tường thẳng: đoạn cuối chạy tiếp vào đoạn đầu
                closed = true;
            }

            return path;
        }

        /// <summary>
        /// Đỉnh tường theo một nét tim <see cref="Curve2"/> (G5): đoạn thẳng / cung = 2 đỉnh (cung: bulge = tan(quét / 4), ngược chiều kim); đường tròn
        /// trọn vòng = tường KÍN 2 đỉnh, mỗi nửa vòng bulge 1.
        /// </summary>
        public static List<WallVertex> FromCurve(Curve2 curve, out bool closed)
        {
            if (curve is null)
            {
                throw new ArgumentNullException(nameof(curve));
            }

            closed = false;
            if (!curve.IsArc)
            {
                return new List<WallVertex> { new WallVertex(curve.Start.X, curve.Start.Y), new WallVertex(curve.End.X, curve.End.Y) };
            }

            if (curve.Sweep >= (2 * Math.PI) - 1e-6)
            {
                closed = true;
                Vector2 half = curve.PointAt(0.5);
                return new List<WallVertex> { new WallVertex(curve.Start.X, curve.Start.Y, 1), new WallVertex(half.X, half.Y, 1) };
            }

            return new List<WallVertex> { new WallVertex(curve.Start.X, curve.Start.Y, BulgeOf(curve.Sweep)), new WallVertex(curve.End.X, curve.End.Y) };
        }

        /// <summary>Từng đoạn gốc của đường vẽ dời <paramref name="offset"/> (dương = sang trái), dạng <see cref="Curve2"/> (cung: luôn ngược chiều kim).</summary>
        public static List<Curve2> Curves(Wall wall, double offset)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            var result = new List<Curve2>();
            int n = wall.Path.Count;
            int segments = wall.Closed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                WallVertex a = wall.Path[i], b = wall.Path[(i + 1) % n];
                var p = new Vector2(a.X, a.Y);
                var q = new Vector2(b.X, b.Y);
                if (ArcOf(a, b, i) is WallArc arc)
                {
                    double radius = arc.RadiusAt(offset);
                    if (radius > Tolerance.Length)
                    {
                        Vector2 from = arc.Sweep > 0 ? p : q;
                        result.Add(Curve2.Arc(arc.Center, radius, (from - arc.Center).Angle, Math.Abs(arc.Sweep)));
                    }
                }
                else if (p.DistanceTo(q) > Tolerance.Length)
                {
                    Vector2 shift = (q - p).Normalized().PerpendicularLeft() * offset;
                    result.Add(Curve2.Line(p + shift, q + shift));
                }
            }

            return result;
        }

        private static bool Same(WallVertex a, WallVertex b) => new Vector2(a.X, a.Y).IsEqualTo(new Vector2(b.X, b.Y));

        /// <summary>Bulge của cung quét <paramref name="sweep"/> (radian, có dấu: dương = ngược chiều kim).</summary>
        public static double BulgeOf(double sweep) => Math.Tan(sweep / 4);

        /// <summary>
        /// Chiều dài TIM (đường giữa bề dày) theo công thức cung thật: đoạn thẳng = dài đoạn (như trước — tim / đường vẽ dài bằng nhau), đoạn cung = góc ×
        /// bán kính tại tim.
        /// </summary>
        public static double CenterLength(Wall wall) => LengthAt(wall, wall.CenterOffset);

        /// <summary>Chiều dài đường song song dời <paramref name="offset"/>: đoạn thẳng = dài đoạn, cung = góc × bán kính tại đó.</summary>
        public static double LengthAt(Wall wall, double offset)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            int n = wall.Path.Count;
            int segments = wall.Closed ? n : n - 1;
            double total = 0;
            for (int i = 0; i < segments; i++)
            {
                WallVertex a = wall.Path[i], b = wall.Path[(i + 1) % n];
                total += ArcOf(a, b, i) is WallArc arc ? arc.LengthAt(offset) : new Vector2(a.X, a.Y).DistanceTo(new Vector2(b.X, b.Y));
            }

            return total;
        }

        /// <summary>Đường đã chia dây cung (bỏ điểm trùng liền nhau; kín: không lặp điểm đầu) + đoạn gốc của từng đoạn.</summary>
        private static List<Vector2> Densify(Wall wall, out List<int> sourcesOut)
        {
            var sources = new List<int>();
            sourcesOut = sources;
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (!wall.Path.Any(v => Math.Abs(v.Bulge) > StraightBulge))
            {
                return wall.Path.Select(v => new Vector2(v.X, v.Y)).ToList(); // y hệt trước G5
            }

            int n = wall.Path.Count;
            var points = new List<Vector2>();
            void Add(Vector2 p, int source)
            {
                if (points.Count > 0 && points[points.Count - 1].IsEqualTo(p))
                {
                    return;
                }

                if (points.Count > 0)
                {
                    sources.Add(source); // đoạn từ điểm trước tới p
                }

                points.Add(p);
            }

            int segments = wall.Closed ? n : n - 1;
            if (n > 0)
            {
                Add(new Vector2(wall.Path[0].X, wall.Path[0].Y), 0);
            }

            for (int i = 0; i < segments; i++)
            {
                WallVertex a = wall.Path[i], b = wall.Path[(i + 1) % n];
                if (ArcOf(a, b, i) is WallArc arc)
                {
                    double half = Math.Acos(Math.Max(-1, 1 - (MaxSagitta / arc.Radius)));
                    int count = Math.Max(1, (int)Math.Ceiling(Math.Abs(arc.Sweep) / (2 * Math.Max(half, 1e-6))));
                    double start = Math.Atan2(a.Y - arc.Center.Y, a.X - arc.Center.X);
                    for (int k = 1; k < count; k++)
                    {
                        Add(arc.Center + (Angles.Direction(start + (arc.Sweep * k / count)) * arc.Radius), i);
                    }
                }

                Add(new Vector2(b.X, b.Y), i);
            }

            if (wall.Closed)
            {
                // Đoạn khép về điểm đầu đã thêm điểm đầu lần nữa → bỏ (đoạn khép = từ điểm cuối về điểm đầu, nguồn đã ghi).
                while (points.Count > 1 && points[points.Count - 1].IsEqualTo(points[0]))
                {
                    points.RemoveAt(points.Count - 1);
                }

                while (sources.Count > points.Count)
                {
                    sources.RemoveAt(sources.Count - 1);
                }

                if (sources.Count < points.Count && points.Count >= 2)
                {
                    sources.Add(segments - 1); // đoạn khép
                }
            }

            return points;
        }
    }
}
