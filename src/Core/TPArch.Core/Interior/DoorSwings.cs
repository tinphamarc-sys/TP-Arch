using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interior
{
    /// <summary>Biên phòng dò trên nét CAD sau khi khép các ô cửa đi (<see cref="DoorSwings.Close"/>).</summary>
    public sealed class DoorSwingResult
    {
        public DoorSwingResult(IReadOnlyList<BulgePoint> boundary, IReadOnlyList<Segment2> openings, int closed)
        {
            Boundary = boundary;
            Openings = openings;
            Closed = closed;
        }

        /// <summary>Đỉnh + độ cong (như polyline AutoCAD), cùng chiều với biên đưa vào.</summary>
        public IReadOnlyList<BulgePoint> Boundary { get; }

        /// <summary>Ô cửa đi vừa khép: đoạn má → má nằm trên mặt tường trong phòng (len dừng ở hai đầu đoạn này).</summary>
        public IReadOnlyList<Segment2> Openings { get; }

        /// <summary>Số cửa đã khép (cửa sát góc không rõ nằm trên tường nào thì khép nhưng không có trong <see cref="Openings"/>).</summary>
        public int Closed { get; }
    }

    /// <summary>Biên phòng lấy từ vùng kín của nét CAD: điểm (cung đã chia dây cung) + ô cửa đi trên biên.</summary>
    public sealed class TracedBoundary
    {
        public TracedBoundary(List<Vector2> points, IReadOnlyList<Segment2> openings)
        {
            Points = points;
            Openings = openings;
        }

        public List<Vector2> Points { get; }

        public IReadOnlyList<Segment2> Openings { get; }
    }

    /// <summary>
    /// Khép ô cửa đi trên biên phòng dò theo nét CAD (24/12). Lệnh kiểu BOUNDARY đi men theo cánh + cung mở cửa nên phòng hụt (mở vào) hoặc dư (mở ra) một phần tư hình tròn, len chân
    /// tường / chỉ trần chạy theo cánh cửa. Cửa nhận ra bằng HÌNH, không theo tên block: cung bán kính cỡ cánh cửa, một đầu cung đi men theo cánh về đúng tâm cung (bản lề). Khép =
    /// thay cả khúc cánh + cung + khuôn bằng đoạn thẳng theo mặt tường hai bên. Không chắc là cửa (cột tròn, góc bo, vách kính cong…) → giữ nguyên nét. Thuần — test
    /// <c>DoorSwingsTests</c> dùng đúng biên AutoCAD 2021 trả về.
    /// </summary>
    public static class DoorSwings
    {
        /// <summary>Cánh nhỏ nhất của cửa một cánh (mm).</summary>
        public const double MinRadius = 300;

        /// <summary>Cánh phụ nhỏ nhất của cửa hai cánh (mm).</summary>
        public const double MinSideLeaf = 200;

        /// <summary>Cánh lớn nhất (mm).</summary>
        public const double MaxRadius = 1600;

        /// <summary>Cạnh ngắn nhất giữ lại trên biên dò (mm) — nét CAD lệch vài phần mười mm không thành cạnh.</summary>
        public const double MinTraceEdge = 1;

        private const double MinSweep = 15 * Math.PI / 180;

        private const double MaxSweep = 135 * Math.PI / 180;

        /// <summary>Đường men theo cánh phải tới cách tâm cung không quá chừng này (mm) — cánh dày, khuôn lệch.</summary>
        private const double HingeNear = 120;

        /// <summary>Đường men theo cánh dài từ chừng này × bán kính…</summary>
        private const double LeafMin = 0.7;

        /// <summary>… tới bán kính + chừng này (mm): cánh vẽ hai nét có thêm bề dày đầu cánh.</summary>
        private const double LeafSlack = 250;

        private const int LeafEdges = 6;

        /// <summary>Từ bản lề / đầu cung ra tới mặt tường, đi men biên không quá chừng này (mm): cửa mở vào chỉ qua khuôn / nẹp, cửa mở ra đi qua cả bề dày tường.</summary>
        private const double InwardReach = 250;

        private const double OutwardReach = 600;

        /// <summary>Tâm cung cách mặt tường trong phòng không quá chừng này (mm): cửa mở vào nằm sát mặt, cửa mở ra nằm ở mặt bên kia tường.</summary>
        private const double InwardOffset = 150;

        private const double OutwardOffset = 450;

        /// <summary>Hai phương lệch nhau không quá sin này (10°) coi là song song.</summary>
        private const double Parallel = 0.1737;

        /// <summary>Mặt tường hai bên cửa lệch nhau không quá chừng này (mm) coi là một mặt.</summary>
        private const double LineTolerance = 15;

        /// <summary>Hai khúc tường hai bên cửa cộng lại ít nhất chừng này (mm) — ngắn hơn là gờ khuôn cửa.</summary>
        private const double PairTotal = 100;

        private const double PairMin = 5;

        /// <summary>Chỉ một bên có tường thẳng hàng (cửa sát góc): khúc tường đó dài ít nhất chừng này (mm).</summary>
        private const double SingleMin = 100;

        /// <summary>Hai cánh cửa đôi gặp nhau cách không quá chừng này (mm).</summary>
        private const double StrikeGap = 100;

        /// <summary>Bề dày đầu cánh (mm) khi cánh nằm áp vào tường vuông góc ở góc phòng.</summary>
        private const double TipMin = 15;

        private const double TipMax = 100;

        /// <summary>Cánh áp tường ở góc: từ cỡ này (mm) mới coi là cửa — nhỏ hơn có thể là kệ góc, cột góc.</summary>
        private const double FlushRadius = 550;

        private const double FlushExtend = 150;

        private const double Tiny = 1e-3;

        private const int WalkEdges = 8;

        private const int MaxDoors = 50;

        /// <summary>
        /// Biên dò trên nét CAD (đỉnh + độ cong của polyline AutoCAD) → biên phòng dùng được: khép ô cửa, bỏ cạnh dưới <see cref="MinTraceEdge"/>, kiểm tra như biên polyline
        /// người dùng vẽ (riêng cạnh ngắn vẫn nhận: gờ khuôn, gờ cột 20–40 mm là hình thật). Không dùng được → null.
        /// </summary>
        public static TracedBoundary? Read(IReadOnlyList<Vector2> points, IReadOnlyList<double>? bulges, Vector2? seed = null)
        {
            DoorSwingResult closed = Close(points, bulges, seed);
            List<BulgePoint> clean = DropShort(closed.Boundary, MinTraceEdge);
            List<Vector2> vertices = clean.Select(p => p.Point).ToList();
            List<double> bows = clean.Select(p => p.Bulge).ToList();
            return RoomGeometry.Validate(vertices, true, bows, MinTraceEdge).Count == 0
                ? new TracedBoundary(RoomGeometry.Densify(vertices, bows), closed.Openings)
                : null;
        }

        /// <summary>
        /// Khép mọi ô cửa đi trên biên kín. <paramref name="seed"/> = điểm bấm trong phòng: khép xong điểm này phải còn nằm trong, không thì bỏ. Không có cửa nào → trả nguyên biên.
        /// </summary>
        public static DoorSwingResult Close(IReadOnlyList<Vector2> points, IReadOnlyList<double>? bulges, Vector2? seed = null)
        {
            var source = new List<BulgePoint>();
            for (int i = 0; i < (points?.Count ?? 0); i++)
            {
                source.Add(new BulgePoint(points![i], bulges != null && i < bulges.Count ? bulges[i] : 0));
            }

            var openings = new List<Segment2>();
            if (source.Count < 4 || !source.Any(IsArc))
            {
                return new DoorSwingResult(source, openings, 0);
            }

            bool reversed = ArcFit.SignedArea(source) < 0; // làm việc trên biên ngược chiều kim: trong phòng bên TRÁI, cửa mở vào = cung lõm (độ cong âm)
            List<BulgePoint> current = Normalize(reversed ? Reverse(source) : source);
            List<Vector2> raw = source.Select(p => p.Point).ToList();
            bool simple = !RoomGeometry.FindSelfIntersection(Dense(current), out _);
            int closed = 0;
            while (closed < MaxDoors && CloseOne(current, raw, seed, simple, out List<BulgePoint> next, out Segment2? opening))
            {
                current = Normalize(next);
                closed++;
                if (opening is Segment2 found)
                {
                    openings.Add(found);
                }
            }

            return closed == 0
                ? new DoorSwingResult(source, openings, 0)
                : new DoorSwingResult(reversed ? Reverse(current) : current, openings, closed);
        }

        private static bool CloseOne(List<BulgePoint> poly, List<Vector2> raw, Vector2? seed, bool simple, out List<BulgePoint> next, out Segment2? opening)
        {
            for (int i = 0; i < poly.Count; i++)
            {
                foreach (Door door in DoorsAt(poly, i))
                {
                    if (TryClose(poly, door, raw, seed, simple, out next, out opening))
                    {
                        return true;
                    }
                }
            }

            next = poly;
            opening = null;
            return false;
        }

        /// <summary>Các cách hiểu cung bắt đầu ở đỉnh <paramref name="i"/> là cửa: hai cánh (cung kế tiếp là cánh kia), một cánh bản lề phía trước cung, một cánh bản lề phía sau cung.</summary>
        private static IEnumerable<Door> DoorsAt(List<BulgePoint> poly, int i)
        {
            if (!(SwingAt(poly, i) is Swing swing))
            {
                yield break;
            }

            int end = Next(poly, i);
            bool hasBefore = FindHinge(poly, i, -1, swing, out Anchor before, out bool clearBefore);
            bool hasAfter = FindHinge(poly, end, 1, swing, out Anchor after, out bool clearAfter);
            if (hasBefore && OtherLeaf(poly, end) is int other && SwingAt(poly, other) is Swing second && second.Inward == swing.Inward
                && Math.Max(swing.Radius, second.Radius) >= MinRadius
                && FindHinge(poly, Next(poly, other), 1, second, out Anchor far, out bool clearFar))
            {
                double span = swing.Center.DistanceTo(second.Center), leaves = swing.Radius + second.Radius;
                if (span >= leaves * 0.6 && span <= (leaves * 1.35) + StrikeGap)
                {
                    yield return new Door(before, far, i, Next(poly, other), swing.Center, second.Center, swing.Inward, clearBefore && clearFar, true, true);
                }
            }

            if (swing.Radius < MinRadius)
            {
                yield break;
            }

            foreach (bool clear in new[] { true, false }) // cách hiểu chắc chắn trước: có cánh thật rồi mới tới cánh nằm trùng mặt tường
            {
                if (hasBefore && clearBefore == clear)
                {
                    yield return new Door(before, new Anchor(end, poly[end].Point, false, LineTolerance), i, end, swing.Center, poly[end].Point, swing.Inward, clear, true, false);
                }

                if (hasAfter && clearAfter == clear)
                {
                    yield return new Door(new Anchor(i, poly[i].Point, false, LineTolerance), after, i, end, poly[i].Point, swing.Center, swing.Inward, clear, false, true);
                }
            }
        }

        /// <summary>Đỉnh bắt đầu cung cánh thứ hai của cửa đôi: đi tiếp từ cuối cung thứ nhất không quá <see cref="StrikeGap"/>.</summary>
        private static int? OtherLeaf(List<BulgePoint> poly, int vertex)
        {
            double walked = 0;
            for (int k = 0; k < 4; k++)
            {
                if (IsArc(poly[vertex]))
                {
                    return vertex;
                }

                int far = Next(poly, vertex);
                walked += poly[vertex].Point.DistanceTo(poly[far].Point);
                if (walked > StrikeGap)
                {
                    return null;
                }

                vertex = far;
            }

            return null;
        }

        /// <summary>
        /// Bản lề phía <paramref name="side"/> của cung (−1 = trước, 1 = sau): từ đầu cung đi men biên theo cánh về sát tâm cung. Không có, nhưng đầu cung áp sát tường vuông góc đi qua
        /// tâm → cánh nằm áp vào tường ở góc phòng (<paramref name="clear"/> = false khi cánh không có bề dày: không rõ cửa nằm trên tường nào).
        /// </summary>
        private static bool FindHinge(List<BulgePoint> poly, int vertex, int side, Swing swing, out Anchor hinge, out bool clear)
        {
            hinge = default;
            clear = true;
            double walked = 0, best = HingeNear + Tiny;
            bool found = false;
            int v = vertex;
            for (int k = 0; k < LeafEdges && walked <= swing.Radius + LeafSlack; k++)
            {
                int far = Step(poly, v, side, out bool arc);
                if (arc)
                {
                    break;
                }

                var edge = new Segment2(poly[v].Point, poly[far].Point);
                double t = Math.Max(0, Math.Min(1, edge.ProjectParameter(swing.Center)));
                Vector2 at = edge.PointAt(t);
                double path = walked + (t * edge.Length), distance = at.DistanceTo(swing.Center);
                if (path >= swing.Radius * LeafMin && path <= swing.Radius + LeafSlack && distance < best - Tiny)
                {
                    best = distance;
                    found = true;
                    hinge = at.DistanceTo(edge.End) <= MinTraceEdge ? new Anchor(far, edge.End, false, LineTolerance)
                        : at.DistanceTo(edge.Start) <= MinTraceEdge ? new Anchor(v, edge.Start, false, LineTolerance)
                        : new Anchor(v, at, true, 0);
                }

                walked += edge.Length;
                v = far;
            }

            return found || FindFlushLeaf(poly, vertex, side, swing, out hinge, out clear);
        }

        private static bool FindFlushLeaf(List<BulgePoint> poly, int vertex, int side, Swing swing, out Anchor hinge, out bool clear)
        {
            hinge = default;
            clear = false;
            if (!swing.Inward || swing.Radius < FlushRadius)
            {
                return false;
            }

            double walked = 0;
            int v = vertex;
            for (int k = 0; k < 4 && walked <= TipMax; k++)
            {
                int far = Step(poly, v, side, out bool arc);
                if (arc)
                {
                    return false;
                }

                var edge = new Segment2(poly[v].Point, poly[far].Point);
                if (edge.Length > TipMax)
                {
                    Vector2 leaf = (edge.Start - swing.Center).Normalized();
                    if (Math.Abs(edge.Direction.Cross(leaf)) > Parallel || edge.Direction.Dot(leaf) < 0 || Math.Abs(edge.Direction.Cross(swing.Center - edge.Start)) > TipMax)
                    {
                        return false;
                    }

                    hinge = new Anchor(v, edge.Start, false, swing.Radius + FlushExtend);
                    clear = walked >= TipMin;
                    return true;
                }

                walked += edge.Length;
                v = far;
            }

            return false;
        }

        private static bool TryClose(List<BulgePoint> poly, Door door, List<Vector2> raw, Vector2? seed, bool simple, out List<BulgePoint> next, out Segment2? opening)
        {
            next = poly;
            opening = null;
            Vector2 span = door.To - door.From;
            double width = span.Length;
            if (width < MinRadius)
            {
                return false;
            }

            Vector2 along = span / width;
            double reach = door.Inward ? InwardReach : OutwardReach;
            List<WallEdge> before = Walls(poly, door.Before, -1, along, reach), after = Walls(poly, door.After, 1, along, reach);
            foreach (Closing closing in Closings(poly, door, along, reach, before, after))
            {
                Vector2 gap = closing.To - closing.From;
                double length = gap.Length;
                if (length < width * 0.6 || length > (width * 1.35) + 400 || gap.Dot(along) <= 0)
                {
                    continue;
                }

                Vector2 u = gap / length;
                if (!Near(door, closing.From, u, length) || !Kept(poly, door, closing))
                {
                    continue;
                }

                List<BulgePoint> result = Splice(poly, closing);
                List<Vector2> dense = Dense(Normalize(result));
                if (Polyline2.SignedArea(dense) < RoomGeometry.MinArea || (seed is Vector2 s && !RegionFinder.Contains(dense, s))
                    || (simple && RoomGeometry.FindSelfIntersection(dense, out _)))
                {
                    continue;
                }

                next = result;
                opening = door.Clear ? Opening(poly, door, closing.From, u, length, raw) : (Segment2?)null;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Các cách khép, chắc chắn nhất trước: mặt tường hai bên thẳng hàng → mặt tường một bên kéo sang bên kia (cửa sát góc, tường hai bên dày khác nhau: lấy mặt sát cửa) → đường
        /// bản lề – đầu cung (hai bên cửa đều sát tường vuông góc).
        /// </summary>
        private static IEnumerable<Closing> Closings(List<BulgePoint> poly, Door door, Vector2 along, double reach, List<WallEdge> before, List<WallEdge> after)
        {
            var pairs = new List<(double Score, Closing Closing)>();
            foreach (WallEdge a in before)
            {
                foreach (WallEdge b in after)
                {
                    WallEdge main = a.Length >= b.Length ? a : b;
                    double off = Math.Abs(main.Direction.Cross((main.Vertex == a.Vertex ? b : a).Near - main.Near));
                    double score = Math.Min(a.Length, 500) + Math.Min(b.Length, 500);
                    if (off <= LineTolerance && score >= PairTotal)
                    {
                        pairs.Add((score, new Closing(a.Near, a.Vertex, b.Near, b.Vertex)));
                    }
                }
            }

            foreach ((double _, Closing closing) in pairs.OrderByDescending(p => p.Score))
            {
                yield return closing;
            }

            IEnumerable<(WallEdge Edge, int Side)> singles = before.Select(e => (e, -1)).Concat(after.Select(e => (e, 1)));
            foreach ((WallEdge edge, int side) in singles.Where(s => s.Edge.Length >= SingleMin)
                .OrderBy(s => Math.Abs(s.Edge.Direction.Cross(door.From - s.Edge.Near))).ThenByDescending(s => s.Edge.Length))
            {
                if (side < 0 && Crossing(poly, door.After, 1, edge.Near, edge.Direction, reach, 0.5, out Vector2 to, out int keepAfter))
                {
                    yield return new Closing(edge.Near, edge.Vertex, to, keepAfter);
                }
                else if (side > 0 && Crossing(poly, door.Before, -1, edge.Near, edge.Direction, reach, 0.5, out Vector2 from, out int keepBefore))
                {
                    yield return new Closing(from, keepBefore, edge.Near, edge.Vertex);
                }
            }

            double square = Math.Sqrt(1 - (Parallel * Parallel));
            if (door.Clear && Crossing(poly, door.Before, -1, door.From, along, reach, square, out Vector2 x1, out int k1)
                && Crossing(poly, door.After, 1, door.From, along, reach, square, out Vector2 x2, out int k2))
            {
                yield return new Closing(x1, k1, x2, k2);
            }
        }

        /// <summary>Các cạnh biên song song ô cửa gặp trên đường đi ra từ <paramref name="start"/>: mặt tường hai bên cửa (và gờ khuôn — loại sau theo chiều dài).</summary>
        private static List<WallEdge> Walls(List<BulgePoint> poly, Anchor start, int side, Vector2 along, double reach)
        {
            var result = new List<WallEdge>();
            double path = 0;
            int v = start.Vertex;
            Vector2 from = start.Point;
            bool partial = start.Partial;
            for (int k = 0; k < WalkEdges && path <= reach; k++)
            {
                int far = Step(poly, v, side, out bool arc);
                if (arc)
                {
                    break;
                }

                Vector2 to = poly[far].Point, vector = side < 0 ? from - to : to - from; // theo chiều đi của biên
                double length = vector.Length;
                if (!partial && length >= PairMin)
                {
                    Vector2 dir = vector / length;
                    if (Math.Abs(dir.Cross(along)) <= Parallel && dir.Dot(along) > 0)
                    {
                        result.Add(new WallEdge(v, from, dir, length));
                    }
                }

                path += length;
                v = far;
                from = to;
                partial = false;
            }

            return result;
        }

        /// <summary>
        /// Đi ra từ <paramref name="start"/> tới chỗ biên cắt đường mặt tường (gốc <paramref name="origin"/>, phương <paramref name="dir"/>). Cạnh đầu được kéo dài ngược một khoảng
        /// (<see cref="Anchor.Extend"/>): cánh áp tường ở góc phòng che mất chân tường. <paramref name="sine"/> = cạnh bị cắt phải đủ vuông góc.
        /// </summary>
        private static bool Crossing(List<BulgePoint> poly, Anchor start, int side, Vector2 origin, Vector2 dir, double reach, double sine, out Vector2 at, out int keep)
        {
            at = default;
            keep = 0;
            double path = 0, extend = start.Extend;
            int v = start.Vertex;
            Vector2 from = start.Point;
            for (int k = 0; k < WalkEdges && path <= reach; k++)
            {
                int far = Step(poly, v, side, out bool arc);
                if (arc)
                {
                    return false;
                }

                Vector2 to = poly[far].Point;
                double length = from.DistanceTo(to);
                if (length > Tiny)
                {
                    Vector2 edge = (to - from) / length;
                    double cross = Math.Abs(dir.Cross(edge)), s0 = dir.Cross(from - origin), s1 = dir.Cross(to - origin);
                    if (cross >= sine)
                    {
                        if (Math.Abs(s0) <= Tiny || s0 * s1 < 0)
                        {
                            at = from + (edge * (Math.Abs(s0) / cross));
                            keep = far;
                            return true;
                        }

                        if (Math.Abs(s0) / cross <= extend && s0 * (s1 - s0) > 0)
                        {
                            at = from - (edge * (Math.Abs(s0) / cross));
                            keep = far;
                            return true;
                        }
                    }
                }

                path += length;
                v = far;
                from = to;
                extend = LineTolerance;
            }

            return false;
        }

        /// <summary>Bản lề (hai bản lề với cửa đôi) nằm đúng chỗ so với đoạn khép: cách mặt tường vừa phải, ở phía ngoài phòng khi cửa mở ra, không lệch khỏi hai má cửa.</summary>
        private static bool Near(Door door, Vector2 from, Vector2 along, double length)
        {
            foreach (Vector2 hinge in door.Hinges)
            {
                Vector2 d = hinge - from;
                double off = along.Cross(d), t = d.Dot(along); // off > 0 = phía trong phòng
                if (t < -InwardOffset || t > length + InwardOffset || (door.Inward ? Math.Abs(off) > InwardOffset : off > LineTolerance || off < -OutwardOffset))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Hai đầu đoạn khép không vượt qua nhau (phòng nhỏ: đi ra hai phía gặp nhau), còn ít nhất hai đỉnh giữ lại.</summary>
        private static bool Kept(List<BulgePoint> poly, Door door, Closing closing)
        {
            int n = poly.Count;
            int all = ((door.Start - door.End + n) % n) + 1;
            int a = (closing.KeepAfter - door.End + n) % n, b = (door.Start - closing.KeepBefore + n) % n;
            return a + b + 2 <= all;
        }

        private static List<BulgePoint> Splice(List<BulgePoint> poly, Closing closing)
        {
            var result = new List<BulgePoint>();
            for (int i = closing.KeepAfter; ; i = Next(poly, i))
            {
                if (i == closing.KeepBefore)
                {
                    result.Add(new BulgePoint(poly[i].Point, 0));
                    break;
                }

                result.Add(poly[i]);
            }

            if (!closing.From.IsEqualTo(poly[closing.KeepBefore].Point, Tiny))
            {
                result.Add(new BulgePoint(closing.From, 0));
            }

            if (!closing.To.IsEqualTo(poly[closing.KeepAfter].Point, Tiny))
            {
                result.Add(new BulgePoint(closing.To, 0));
            }

            return result;
        }

        /// <summary>
        /// Ô cửa trên mặt tường = đoạn khép, chỉnh hai đầu: cánh dày vẽ lấn sang phần tường → má cửa ở đúng bản lề; khuôn vẽ bằng mặt tường → má cửa ở mép ngoài khuôn (hai đỉnh của
        /// biên gốc cách đều hai bên).
        /// </summary>
        private static Segment2 Opening(List<BulgePoint> poly, Door door, Vector2 from, Vector2 along, double length, List<Vector2> raw)
        {
            double t0 = 0, t1 = length;
            if (door.Inward)
            {
                if (door.HingeBefore && OnLine(door.From, out double a) && a > 0 && a <= TipMax)
                {
                    t0 = a;
                }

                if (door.HingeAfter && OnLine(door.To, out double b) && b < length && length - b <= TipMax)
                {
                    t1 = b;
                }
            }

            // Chỉ đỉnh nằm GIỮA mặt tường (gộp cạnh thẳng hàng đã bỏ): góc phòng thật không phải mép khuôn.
            List<double> marks = raw.Where(p => !poly.Any(q => q.Point.IsEqualTo(p, Tiny))).Select(p => (On: OnLine(p, out double t), T: t)).Where(p => p.On).Select(p => p.T).ToList();
            foreach (double left in marks.Where(t => t <= t0 - TipMin && t >= t0 - HingeNear).OrderBy(t => t))
            {
                if (marks.Any(t => t > t1 && Math.Abs((t - t1) - (t0 - left)) <= LineTolerance))
                {
                    t1 = marks.Where(t => t > t1 && Math.Abs((t - t1) - (t0 - left)) <= LineTolerance).Max();
                    t0 = left;
                    break;
                }
            }

            return new Segment2(from + (along * t0), from + (along * t1));

            bool OnLine(Vector2 p, out double t)
            {
                Vector2 d = p - from;
                t = d.Dot(along);
                return Math.Abs(along.Cross(d)) <= MinTraceEdge;
            }
        }

        private static Swing? SwingAt(List<BulgePoint> poly, int i)
        {
            if (!IsArc(poly[i]))
            {
                return null;
            }

            Vector2 a = poly[i].Point, b = poly[Next(poly, i)].Point;
            if (!ArcOf(a, b, poly[i].Bulge, out Vector2 center, out double radius, out double sweep)
                || radius < MinSideLeaf || radius > MaxRadius || sweep < MinSweep || sweep > MaxSweep)
            {
                return null;
            }

            return new Swing(center, radius, poly[i].Bulge < 0);
        }

        private static bool ArcOf(Vector2 a, Vector2 b, double bulge, out Vector2 center, out double radius, out double sweep)
        {
            double chord = a.DistanceTo(b);
            sweep = 4 * Math.Atan(Math.Abs(bulge));
            center = default;
            radius = 0;
            if (chord <= Tiny || sweep <= 1e-9)
            {
                return false;
            }

            radius = chord / (2 * Math.Sin(sweep / 2));
            center = ((a + b) * 0.5) + (((b - a) / chord).PerpendicularLeft() * (Math.Sign(bulge) * radius * Math.Cos(sweep / 2)));
            return true;
        }

        /// <summary>Bỏ cạnh bằng 0, gộp cạnh thẳng hàng và các cung liền nhau cùng tâm (nét khác chạm vào làm biên dò tách đỉnh).</summary>
        private static List<BulgePoint> Normalize(IReadOnlyList<BulgePoint> source)
        {
            List<BulgePoint> list = source.ToList();
            int i = 0, kept = 0;
            while (list.Count > 3 && kept < list.Count)
            {
                i %= list.Count;
                int p = (i - 1 + list.Count) % list.Count, q = (i + 1) % list.Count;
                if (Joins(list[p], list[i], list[q].Point, out double bulge))
                {
                    list[p] = new BulgePoint(list[p].Point, bulge);
                    list.RemoveAt(i);
                    kept = 0;
                    i = p < i ? p : list.Count - 1; // xét lại đỉnh trước với cạnh vừa gộp
                    continue;
                }

                kept++;
                i++;
            }

            return list;
        }

        /// <summary>Đỉnh <paramref name="b"/> thừa: cạnh a → b → c là một đường (thẳng hoặc cùng một cung).</summary>
        private static bool Joins(BulgePoint a, BulgePoint b, Vector2 c, out double bulge)
        {
            bulge = a.Bulge;
            if (b.Point.DistanceTo(c) <= Tiny && !IsArc(b))
            {
                return true;
            }

            if (a.Point.DistanceTo(b.Point) <= Tiny && !IsArc(a))
            {
                bulge = b.Bulge;
                return true;
            }

            if (!IsArc(a) && !IsArc(b))
            {
                Vector2 d1 = (b.Point - a.Point).Normalized(), d2 = (c - b.Point).Normalized();
                return Math.Abs(d1.Cross(d2)) < 1e-4 && d1.Dot(d2) > 0;
            }

            if (IsArc(a) && IsArc(b) && a.Bulge * b.Bulge > 0
                && ArcOf(a.Point, b.Point, a.Bulge, out Vector2 c1, out double r1, out double s1) && ArcOf(b.Point, c, b.Bulge, out Vector2 c2, out double r2, out double s2)
                && c1.DistanceTo(c2) <= 1 && Math.Abs(r1 - r2) <= 1 && s1 + s2 < ArcFit.MaxSweep)
            {
                bulge = Math.Sign(a.Bulge) * Math.Tan((s1 + s2) / 4);
                return true;
            }

            return false;
        }

        private static List<BulgePoint> DropShort(IReadOnlyList<BulgePoint> source, double shortest)
        {
            List<BulgePoint> list = source.ToList();
            for (int i = 0; i < list.Count && list.Count > 3;)
            {
                Vector2 next = list[(i + 1) % list.Count].Point;
                if (ArcFit.SegmentLength(list[i].Point, next, list[i].Bulge) < shortest)
                {
                    list.RemoveAt(i);
                    continue;
                }

                i++;
            }

            return list;
        }

        private static List<BulgePoint> Reverse(IReadOnlyList<BulgePoint> source)
        {
            int n = source.Count;
            var result = new List<BulgePoint>();
            for (int k = 0; k < n; k++)
            {
                result.Add(new BulgePoint(source[n - 1 - k].Point, -source[(n - 2 - k + n) % n].Bulge));
            }

            return result;
        }

        private static List<Vector2> Dense(IReadOnlyList<BulgePoint> poly) => RoomGeometry.Densify(poly.Select(p => p.Point).ToList(), poly.Select(p => p.Bulge).ToList());

        private static bool IsArc(BulgePoint p) => Math.Abs(p.Bulge) > 1e-9;

        private static int Next(List<BulgePoint> poly, int i) => (i + 1) % poly.Count;

        /// <summary>Đỉnh kế tiếp khi đi ra phía <paramref name="side"/>; cạnh đi qua là cung → <paramref name="arc"/>.</summary>
        private static int Step(List<BulgePoint> poly, int vertex, int side, out bool arc)
        {
            int far = side < 0 ? (vertex - 1 + poly.Count) % poly.Count : Next(poly, vertex);
            arc = IsArc(poly[side < 0 ? far : vertex]);
            return far;
        }

        /// <summary>Cung cỡ cánh cửa trên biên (biên ngược chiều kim: cung lõm = cửa mở vào phòng).</summary>
        private sealed class Swing
        {
            public Swing(Vector2 center, double radius, bool inward)
            {
                Center = center;
                Radius = radius;
                Inward = inward;
            }

            public Vector2 Center { get; }

            public double Radius { get; }

            public bool Inward { get; }
        }

        /// <summary>Điểm bắt đầu đi ra khỏi cửa: nằm trên cạnh rời đỉnh <see cref="Vertex"/> về phía ngoài (<see cref="Partial"/> = giữa cạnh).</summary>
        private readonly struct Anchor
        {
            public Anchor(int vertex, Vector2 point, bool partial, double extend)
            {
                Vertex = vertex;
                Point = point;
                Partial = partial;
                Extend = extend;
            }

            public int Vertex { get; }

            public Vector2 Point { get; }

            public bool Partial { get; }

            /// <summary>Cạnh đầu tiên được kéo dài ngược tối đa chừng này (mm) để gặp mặt tường.</summary>
            public double Extend { get; }
        }

        /// <summary>Một cách hiểu là cửa: đoạn <see cref="From"/> → <see cref="To"/> = bản lề ↔ đầu cung (cửa đôi: bản lề ↔ bản lề), theo chiều đi của biên.</summary>
        private sealed class Door
        {
            public Door(Anchor before, Anchor after, int start, int end, Vector2 from, Vector2 to, bool inward, bool clear, bool hingeBefore, bool hingeAfter)
            {
                Before = before;
                After = after;
                Start = start;
                End = end;
                From = from;
                To = to;
                Inward = inward;
                Clear = clear;
                HingeBefore = hingeBefore;
                HingeAfter = hingeAfter;
            }

            public Anchor Before { get; }

            public Anchor After { get; }

            /// <summary>Đỉnh bắt đầu cung (cung đầu) và đỉnh kết thúc cung (cung cuối).</summary>
            public int Start { get; }

            public int End { get; }

            public Vector2 From { get; }

            public Vector2 To { get; }

            public bool Inward { get; }

            /// <summary>Rõ cửa nằm trên tường nào.</summary>
            public bool Clear { get; }

            public bool HingeBefore { get; }

            public bool HingeAfter { get; }

            public IEnumerable<Vector2> Hinges
            {
                get
                {
                    if (HingeBefore)
                    {
                        yield return From;
                    }

                    if (HingeAfter)
                    {
                        yield return To;
                    }
                }
            }
        }

        /// <summary>Cạnh biên song song ô cửa: đầu gần cửa, hướng theo chiều đi của biên.</summary>
        private readonly struct WallEdge
        {
            public WallEdge(int vertex, Vector2 near, Vector2 direction, double length)
            {
                Vertex = vertex;
                Near = near;
                Direction = direction;
                Length = length;
            }

            public int Vertex { get; }

            public Vector2 Near { get; }

            public Vector2 Direction { get; }

            public double Length { get; }
        }

        /// <summary>Đoạn khép <see cref="From"/> → <see cref="To"/>; biên giữ từ đỉnh <see cref="KeepAfter"/> đi tới đỉnh <see cref="KeepBefore"/>.</summary>
        private readonly struct Closing
        {
            public Closing(Vector2 from, int keepBefore, Vector2 to, int keepAfter)
            {
                From = from;
                KeepBefore = keepBefore;
                To = to;
                KeepAfter = keepAfter;
            }

            public Vector2 From { get; }

            public int KeepBefore { get; }

            public Vector2 To { get; }

            public int KeepAfter { get; }
        }
    }
}
