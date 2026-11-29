using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Một vùng trần giật cấp (spec deploy-components "Trần nâng cao" câu 1–2): đa giác kín trên mặt bằng (toạ độ như biên phòng), mặt dưới trần trong vùng cao hơn cao trần phòng
    /// <see cref="Raise"/> mm (âm = hạ xuống — "đảo"). Vùng lồng trong vùng khác = cấp tiếp theo (mỗi vùng một độ cao riêng, tính từ cao trần phòng).
    /// </summary>
    [DataContract]
    public sealed class CeilingZone
    {
        public CeilingZone()
        {
            Boundary = new List<RoomVertex>();
        }

        public CeilingZone(IEnumerable<Vector2> points, double raise, bool cove = true)
        {
            Boundary = (points ?? Enumerable.Empty<Vector2>()).Select(p => new RoomVertex(p.X, p.Y)).ToList();
            Raise = raise;
            NoCove = !cove;
        }

        [DataMember(Name = "points", Order = 1)]
        public List<RoomVertex> Boundary { get; set; }

        /// <summary>Cao hơn cao trần phòng (mm); âm = thấp hơn.</summary>
        [DataMember(Name = "raise", Order = 2)]
        public double Raise { get; set; }

        /// <summary>Tắt gờ hắt LED ở mép vùng (mặc định có — câu 3).</summary>
        [DataMember(Name = "noCove", Order = 3, EmitDefaultValue = false)]
        public bool NoCove { get; set; }

        public bool Cove => !NoCove;

        public IReadOnlyList<Vector2> Points => (Boundary ?? new List<RoomVertex>()).Select(v => new Vector2(v.X, v.Y)).ToList();

        public CeilingZone Map(Func<Vector2, Vector2> map) => new CeilingZone(Points.Select(map), Raise, Cove);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Boundary = new List<RoomVertex>();
    }

    /// <summary>Một khe LED âm trần (câu 3 loại 2): polyline tự do trên mặt bằng (đường tim khe), toạ độ như biên phòng.</summary>
    [DataContract]
    public sealed class CeilingLine
    {
        public CeilingLine()
        {
            Vertices = new List<RoomVertex>();
        }

        public CeilingLine(IEnumerable<Vector2> points)
        {
            Vertices = (points ?? Enumerable.Empty<Vector2>()).Select(p => new RoomVertex(p.X, p.Y)).ToList();
        }

        [DataMember(Name = "points", Order = 1)]
        public List<RoomVertex> Vertices { get; set; }

        public IReadOnlyList<Vector2> Points => (Vertices ?? new List<RoomVertex>()).Select(v => new Vector2(v.X, v.Y)).ToList();

        public CeilingLine Map(Func<Vector2, Vector2> map) => new CeilingLine(Points.Select(map));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Vertices = new List<RoomVertex>();
    }

    /// <summary>
    /// Luật trần nâng cao (spec deploy-components "Trần nâng cao" — người dùng chốt 5 câu 29/11): giật cấp (vùng đa giác, giữa cao rìa thấp, nhiều cấp lồng nhau, gờ hắt LED ở mép),
    /// khe rèm (đoạn dọc mặt tường có cửa sổ, rộng 200 sâu 150), khe LED âm (polyline tự do, rộng 50 sâu 50). Dữ liệu lưu ở PHÒNG; mặt bằng vẽ polyline sửa được bằng lệnh CAD,
    /// mặt cắt cắt qua → profile mặt dưới trần (<see cref="Profile"/>). Thuần — test <c>CeilingRulesTests</c>.
    /// </summary>
    public static class CeilingRules
    {
        public const double ZoneOffset = 600;

        public const double DefaultRaise = 100;

        /// <summary>Cấp lồng mới cao hơn cấp chứa nó bao nhiêu (mm).</summary>
        public const double NestedStep = 100;

        public const double DefaultCoveWidth = 150;

        public const double DefaultCoveLip = 60;

        public const double DefaultCurtainWidth = 200;

        public const double DefaultCurtainDepth = 150;

        public const double DefaultLedWidth = 50;

        public const double DefaultLedDepth = 50;

        /// <summary>Cửa sổ cách cạnh phòng tối đa (mm — trong bề dày tường) để khe rèm theo cạnh đó.</summary>
        public const double WindowReach = 600;

        public static double CoveWidth(Room room) => room?.CoveWidth > 0 ? room.CoveWidth : DefaultCoveWidth;

        public static double CoveLip(Room room) => room?.CoveLip > 0 ? room.CoveLip : DefaultCoveLip;

        public static double CurtainWidth(Room room) => room?.CurtainWidth > 0 ? room.CurtainWidth : DefaultCurtainWidth;

        public static double CurtainDepth(Room room) => room?.CurtainDepth > 0 ? room.CurtainDepth : DefaultCurtainDepth;

        public static double LedWidth(Room room) => room?.LedWidth > 0 ? room.LedWidth : DefaultLedWidth;

        public static double LedDepth(Room room) => room?.LedDepth > 0 ? room.LedDepth : DefaultLedDepth;

        /// <summary>Phòng có phần trần nâng cao nào không.</summary>
        public static bool HasFeatures(Room room) =>
            room != null && ((room.CeilingZones?.Count ?? 0) > 0 || (room.CurtainRuns?.Count ?? 0) > 0 || (room.CurtainSlots?.Count ?? 0) > 0 || (room.LedLines?.Count ?? 0) > 0);

        /// <summary>
        /// Đa giác lùi vào trong: cạnh i (đa giác CCW) dời sang trái <paramref name="distance"/>(i), đỉnh = giao hai cạnh dời kề. null = co lại hết / lật cạnh (vùng quá hẹp).
        /// </summary>
        public static List<Vector2>? Inset(IReadOnlyList<Vector2> polygon, Func<int, double> distance)
        {
            List<Vector2> points = Polyline2.RemoveDuplicates(FinishRuns.CounterClockwise(polygon), true);
            if (points.Count < 3 || distance is null)
            {
                return null;
            }

            List<Segment2> edges = Polyline2.Segments(points, true);
            var shifted = edges.Select((e, i) =>
            {
                Vector2 normal = e.Direction.PerpendicularLeft();
                double d = distance(i);
                return new Segment2(e.Start + (normal * d), e.End + (normal * d));
            }).ToList();
            int n = edges.Count;
            var result = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Segment2 before = shifted[(i - 1 + n) % n];
                Segment2 after = shifted[i];
                result.Add(before.TryIntersectLines(after, out Vector2 at, out _, out _) ? at : after.Start);
            }

            for (int i = 0; i < n; i++)
            {
                Vector2 a = result[i];
                Vector2 b = result[(i + 1) % n];
                if ((b - a).Dot(edges[i].Direction) <= 1)
                {
                    return null; // cạnh lật / mất — vùng quá hẹp cho khoảng lùi này
                }
            }

            return Polyline2.SignedArea(result) > 1 ? result : null;
        }

        /// <summary>Đa giác lùi đều <paramref name="distance"/>.</summary>
        public static List<Vector2>? Inset(IReadOnlyList<Vector2> polygon, double distance) => Inset(polygon, _ => distance);

        /// <summary>
        /// Vùng giật cấp mới (nút "Giật cấp" — câu 1): chưa có vùng → biên phòng lùi vào mặt hoàn thiện (<paramref name="insets"/>) + 600, cao +100; đã có → lồng trong vùng
        /// trong cùng lớn nhất, lùi 600, cao hơn vùng đó 100. Phòng / vùng hẹp → lùi ít hơn (400 / 300 / 200). null = không còn chỗ.
        /// </summary>
        public static CeilingZone? NewZone(Room room, Func<int, double>? insets = null)
        {
            if (room is null || room.Boundary.Count < 3)
            {
                return null;
            }

            List<CeilingZone> zones = room.CeilingZones ?? new List<CeilingZone>();
            CeilingZone? host = zones.Where(z => z.Points.Count >= 3 && !zones.Any(o => !ReferenceEquals(o, z) && Inside(o, z))) // vùng lá (không chứa vùng nào)
                .OrderByDescending(z => Math.Abs(Polyline2.SignedArea(z.Points))).FirstOrDefault();
            IReadOnlyList<Vector2> outline = host?.Points ?? FinishRuns.CounterClockwise(room.Points);
            foreach (double offset in new[] { ZoneOffset, 400, 300, 200 })
            {
                List<Vector2>? inset = host is null
                    ? Inset(outline, i => (insets?.Invoke(i) ?? 0) + offset)
                    : Inset(outline, offset);
                if (inset != null)
                {
                    return new CeilingZone(inset, host is null ? DefaultRaise : host.Raise + NestedStep);
                }
            }

            return null;
        }

        /// <summary>Vùng <paramref name="inner"/> nằm trong vùng <paramref name="outer"/> (mọi đỉnh trong, diện tích nhỏ hơn).</summary>
        public static bool Inside(CeilingZone inner, CeilingZone outer)
        {
            IReadOnlyList<Vector2> a = inner.Points;
            IReadOnlyList<Vector2> b = outer.Points;
            return a.Count >= 3 && b.Count >= 3 && Math.Abs(Polyline2.SignedArea(a)) < Math.Abs(Polyline2.SignedArea(b))
                && PolygonClip.Contains(b, Polyline2.Centroid(a)) && a.All(p => PolygonClip.Contains(b, p) || DistanceToOutline(b, p) < 1);
        }

        /// <summary>Cao (so với cao trần phòng) của phần trần BAO vùng <paramref name="zone"/>: vùng nhỏ nhất chứa nó, không có → 0.</summary>
        public static double ParentRaise(Room room, CeilingZone zone)
        {
            List<CeilingZone> zones = room?.CeilingZones ?? new List<CeilingZone>();
            CeilingZone? parent = zones.Where(o => !ReferenceEquals(o, zone) && Inside(zone, o)).OrderBy(o => Math.Abs(Polyline2.SignedArea(o.Points))).FirstOrDefault();
            return parent?.Raise ?? 0;
        }

        /// <summary>
        /// Khe rèm mặc định (câu 4): mọi cạnh phòng có cửa sổ / cửa kính (<see cref="RoomOpening.IsWindow"/>) song song, cách cạnh ≤ <see cref="WindowReach"/> → khe chạy hết cạnh đó.
        /// </summary>
        public static List<RoomRun> WindowRuns(IReadOnlyList<Vector2> room, IEnumerable<RoomOpening>? openings)
        {
            List<Segment2> edges = Polyline2.Segments(FinishRuns.CounterClockwise(room), true);
            List<RoomOpening> windows = (openings ?? Enumerable.Empty<RoomOpening>()).Where(o => o.IsWindow).ToList();
            return edges.Where(e => e.Length > 1 && windows.Any(w => Math.Abs((w.B - w.A).Normalized().Dot(e.Direction)) >= 0.9 && e.DistanceTo(w.Center) <= WindowReach))
                .Select(e => new RoomRun(e.Start, e.End)).ToList();
        }

        /// <summary>Khe rèm hết cạnh phòng gần điểm bấm nhất (phòng không có cửa sổ — bấm mặt tường).</summary>
        public static RoomRun? EdgeRun(IReadOnlyList<Vector2> room, Vector2 point)
        {
            List<Segment2> edges = Polyline2.Segments(FinishRuns.CounterClockwise(room), true).Where(e => e.Length > 1).ToList();
            Segment2? best = edges.Count == 0 ? (Segment2?)null : edges.OrderBy(e => e.DistanceTo(point)).First();
            return best is Segment2 edge ? new RoomRun(edge.Start, edge.End) : null;
        }

        /// <summary>
        /// Hốc trần (khe rèm + khe LED): đa giác + độ sâu lên trên mặt trần chỗ đó. Khe rèm = dải từ cạnh phòng vào trong mặt hoàn thiện + rộng khe; khe LED = dải rộng khe hai bên
        /// đường tim.
        /// </summary>
        public static List<(List<Vector2> Polygon, double Depth)> Pockets(Room room, Func<int, double>? insets = null)
        {
            var result = new List<(List<Vector2>, double)>();
            if (room is null)
            {
                return result;
            }

            List<Vector2> ccw = FinishRuns.CounterClockwise(room.Points);
            List<Segment2> edges = Polyline2.Segments(ccw, true);
            if (room.CurtainRuns != null && room.CurtainRuns.Count > 0 && ccw.Count >= 3)
            {
                double width = CurtainWidth(room);
                double depth = CurtainDepth(room);
                foreach ((int edge, double t0, double t1) in FinishRuns.Covered(ccw, room.CurtainRuns, null))
                {
                    Segment2 e = edges[edge];
                    Vector2 normal = e.Direction.PerpendicularLeft() * ((insets?.Invoke(edge) ?? 0) + width);
                    Vector2 a = e.PointAt(t0);
                    Vector2 b = e.PointAt(t1);
                    result.Add((new List<Vector2> { a, b, b + normal, a + normal }, depth));
                }
            }

            foreach (CeilingLine slot in room.CurtainSlots ?? new List<CeilingLine>())
            {
                if (slot.Points.Count >= 3)
                {
                    result.Add((slot.Points.ToList(), CurtainDepth(room)));
                }
            }

            double half = LedWidth(room) / 2;
            foreach (CeilingLine line in room.LedLines ?? new List<CeilingLine>())
            {
                IReadOnlyList<Vector2> points = line.Points;
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    var segment = new Segment2(points[i], points[i + 1]);
                    if (segment.Length < 1)
                    {
                        continue;
                    }

                    Vector2 side = segment.Direction.PerpendicularLeft() * half;
                    Vector2 along = segment.Direction * half; // nối liền ở điểm gãy
                    Vector2 a = segment.Start - (i > 0 ? along : Vector2.Zero);
                    Vector2 b = segment.End + (i + 2 < points.Count ? along : Vector2.Zero);
                    result.Add((new List<Vector2> { a - side, b - side, b + side, a + side }, LedDepth(room)));
                }
            }

            return result;
        }

        /// <summary>Cao (so với cao trần phòng) của phần giật cấp tại điểm: vùng nhỏ nhất chứa điểm; không vùng nào → 0.</summary>
        public static double ZoneRaiseAt(Room room, Vector2 point)
        {
            CeilingZone? zone = InnermostAt(room, point);
            return zone?.Raise ?? 0;
        }

        /// <summary>
        /// Mặt dưới trần dọc một đường cắt (trạm s theo <paramref name="u"/> từ <paramref name="linePoint"/>, trong khoảng <paramref name="s0"/>…<paramref name="s1"/>): từng khoảng
        /// liên tục cùng độ cao (so với cao trần phòng) = giật cấp tại đó + hốc khe rèm / LED sâu nhất. Phòng không có phần trần nâng cao → một khoảng 0.
        /// </summary>
        public static List<(double S0, double S1, double Raise)> Profile(Room room, Func<int, double>? insets, Vector2 linePoint, Vector2 u, double s0, double s1)
        {
            var result = new List<(double S0, double S1, double Raise)>();
            if (!(s1 > s0))
            {
                return result;
            }

            List<(List<Vector2> Polygon, double Depth)> pockets = Pockets(room, insets);
            var polygons = (room.CeilingZones ?? new List<CeilingZone>()).Select(z => z.Points.ToList()).Concat(pockets.Select(p => p.Polygon)).ToList();
            List<double> stations = Breaks(polygons, linePoint, u, s0, s1);
            for (int i = 0; i + 1 < stations.Count; i++)
            {
                double a = stations[i];
                double b = stations[i + 1];
                if (b - a < 0.5)
                {
                    continue;
                }

                Vector2 mid = linePoint + (u * ((a + b) / 2));
                double raise = ZoneRaiseAt(room, mid) + pockets.Where(p => PolygonClip.Contains(p.Polygon, mid)).Select(p => p.Depth).DefaultIfEmpty(0).Max();
                if (result.Count > 0 && Math.Abs(result[result.Count - 1].Raise - raise) < 0.5 && Math.Abs(result[result.Count - 1].S1 - a) < 1e-6)
                {
                    result[result.Count - 1] = (result[result.Count - 1].S0, b, result[result.Count - 1].Raise);
                }
                else
                {
                    result.Add((a, b, raise));
                }
            }

            return result;
        }

        /// <summary>
        /// Gờ hắt LED trên đường cắt (câu 3 loại 1): vùng giật cấp CAO hơn phần bao nó + bật hắt → dải trong mép vùng rộng <see cref="CoveWidth"/> có tấm trần thấp (cao phần bao)
        /// chạy vào dưới cấp cao, gờ đứng ở đầu trong. <c>LipS</c> = trạm đầu có gờ (NaN = đường cắt chỉ lướt dọc dải, không gờ).
        /// </summary>
        public static List<(double S0, double S1, double Raise, double LipS)> Shelves(Room room, Vector2 linePoint, Vector2 u, double s0, double s1)
        {
            var result = new List<(double, double, double, double)>();
            double width = CoveWidth(room);
            foreach (CeilingZone zone in room?.CeilingZones ?? new List<CeilingZone>())
            {
                double parent = ParentRaise(room!, zone);
                if (!zone.Cove || !(zone.Raise > parent + 0.5) || zone.Points.Count < 3)
                {
                    continue;
                }

                List<Vector2> outer = zone.Points.ToList();
                List<Vector2>? inner = Inset(outer, width);
                List<(double, double)> outside = Spans(outer, linePoint, u, s0, s1);
                List<(double, double)> core = inner is null ? new List<(double, double)>() : Spans(inner, linePoint, u, s0, s1);
                foreach ((double a, double b) in Minus(outside, core))
                {
                    if (b - a < 0.5)
                    {
                        continue;
                    }

                    double lip = core.Any(c => Math.Abs(c.Item1 - b) < 0.5) ? b : core.Any(c => Math.Abs(c.Item2 - a) < 0.5) ? a : double.NaN;
                    result.Add((a, b, parent, lip));
                }
            }

            return result;
        }

        /// <summary>
        /// Mép giật cấp / hốc NHÌN THẤY sau đường cắt (phía <paramref name="n"/>): mỗi cạnh song song-xiên đường cắt → nét ở cao phần thấp (góc mép), thêm nét ở cao phần cao khi mặt
        /// đứng hướng về người nhìn. Trạm trong <paramref name="s0"/>…<paramref name="s1"/>.
        /// </summary>
        public static List<(double S0, double S1, double Raise)> SeenEdges(Room room, Func<int, double>? insets, Vector2 linePoint, Vector2 u, Vector2 n, double s0, double s1)
        {
            var result = new List<(double, double, double)>();
            List<(List<Vector2> Polygon, double Depth)> pockets = Pockets(room, insets);
            double RaiseAt(Vector2 p) => ZoneRaiseAt(room, p) + pockets.Where(k => PolygonClip.Contains(k.Polygon, p)).Select(k => k.Depth).DefaultIfEmpty(0).Max();
            var polygons = (room?.CeilingZones ?? new List<CeilingZone>()).Select(z => z.Points.ToList()).Concat(pockets.Select(p => p.Polygon));
            foreach (List<Vector2> polygon in polygons)
            {
                foreach (Segment2 edge in Polyline2.Segments(polygon, true))
                {
                    if (edge.Length < 1 || Math.Abs(edge.Direction.Dot(u)) < 0.1 || (edge.Start - linePoint).Dot(n) <= 1 || (edge.End - linePoint).Dot(n) <= 1)
                    {
                        continue; // cạnh vuông góc đường cắt (chỉ là một điểm) / bị cắt / phía sau người nhìn
                    }

                    double a = Math.Max(s0, Math.Min((edge.Start - linePoint).Dot(u), (edge.End - linePoint).Dot(u)));
                    double b = Math.Min(s1, Math.Max((edge.Start - linePoint).Dot(u), (edge.End - linePoint).Dot(u)));
                    if (b - a < 1)
                    {
                        continue;
                    }

                    Vector2 mid = edge.PointAt(0.5);
                    Vector2 side = edge.Direction.PerpendicularLeft() * 3;
                    double one = RaiseAt(mid + side);
                    double two = RaiseAt(mid - side);
                    if (Math.Abs(one - two) < 0.5)
                    {
                        continue;
                    }

                    result.Add((a, b, Math.Min(one, two)));
                    if (RaiseAt(mid - (n * 3)) > RaiseAt(mid + (n * 3)) + 0.5)
                    {
                        result.Add((a, b, Math.Max(one, two))); // mặt đứng quay về người nhìn: thấy cả mép trên
                    }
                }
            }

            // Vùng vẽ bằng cung / đường tròn = nhiều dây cung ngắn → gộp các đoạn cùng cao nối nhau (không vẽ hàng loạt nét vụn chồng nhau).
            var merged = new List<(double, double, double)>();
            foreach (var level in result.GroupBy(r => Math.Round(r.Item3, 1)))
            {
                (double from, double to) = (double.NaN, double.NaN);
                foreach ((double a, double b, double raise) in level.OrderBy(r => r.Item1))
                {
                    if (!double.IsNaN(from) && a <= to + 1)
                    {
                        to = Math.Max(to, b);
                        continue;
                    }

                    if (!double.IsNaN(from))
                    {
                        merged.Add((from, to, level.Key));
                    }

                    (from, to) = (a, b);
                }

                if (!double.IsNaN(from))
                {
                    merged.Add((from, to, level.Key));
                }
            }

            return merged;
        }

        /// <summary>
        /// Khe LED trên mặt bằng đúng bề rộng (người dùng 29/11 "hiện trên mặt bằng có độ rộng đúng"): hai mép cách tim <paramref name="width"/> / 2. Đường hở → MỘT vòng kín bao
        /// khe (hai mép + hai đầu); đường kín (điểm đầu lặp ở cuối) → hai vòng (mép ngoài, mép trong). Góc gãy nối bằng giao hai mép.
        /// </summary>
        public static List<List<Vector2>> LedOutline(IReadOnlyList<Vector2> path, double width)
        {
            var result = new List<List<Vector2>>();
            var points = new List<Vector2>();
            foreach (Vector2 p in path ?? Array.Empty<Vector2>())
            {
                if (points.Count == 0 || points[points.Count - 1].DistanceTo(p) > 1e-6)
                {
                    points.Add(p);
                }
            }

            if (points.Count < 2 || !(width > 0))
            {
                return result;
            }

            bool closed = points.Count > 3 && points[0].DistanceTo(points[points.Count - 1]) < 1e-3;
            List<Segment2> segments = CeilingEditRules.Explode(closed ? points.Take(points.Count - 1).ToList() : points, closed);
            List<Vector2> Side(double offset) => CeilingEditRules.ChainPoints(
                segments.Select(s => new Segment2(s.Start + (s.Direction.PerpendicularLeft() * offset), s.End + (s.Direction.PerpendicularLeft() * offset))).ToList(), closed);
            List<Vector2> left = Side(width / 2);
            List<Vector2> right = Side(-width / 2);
            if (closed)
            {
                result.Add(left);
                result.Add(right);
            }
            else
            {
                result.Add(left.Concat(Enumerable.Reverse(right)).ToList());
            }

            return result.Where(r => r.Count >= 3).ToList();
        }

        /// <summary>
        /// Chỗ đặt dây LED trên mặt cắt (người dùng 29/11 "khe led nhưng k có led"): mỗi chỗ đường cắt đi NGANG một đoạn khe LED → trạm theo <paramref name="u"/> + cao của lòng khe
        /// (so với cao trần phòng) tại đó. Đường cắt chạy dọc khe không đặt.
        /// </summary>
        public static List<(double S, double Raise)> LedStations(Room room, Func<int, double>? insets, Vector2 linePoint, Vector2 u, double s0, double s1)
        {
            var result = new List<(double, double)>();
            List<(List<Vector2> Polygon, double Depth)> pockets = Pockets(room, insets);
            foreach (CeilingLine line in room?.LedLines ?? new List<CeilingLine>())
            {
                IReadOnlyList<Vector2> points = line.Points;
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    double d0 = (points[i] - linePoint).Cross(u);
                    double d1 = (points[i + 1] - linePoint).Cross(u);
                    if ((d0 > 0 && d1 > 0) || (d0 <= 0 && d1 <= 0))
                    {
                        continue;
                    }

                    Vector2 at = points[i] + ((points[i + 1] - points[i]) * (d0 / (d0 - d1)));
                    double s = (at - linePoint).Dot(u);
                    if (s <= s0 || s >= s1 || result.Any(r => Math.Abs(r.Item1 - s) < LedWidth(room!)))
                    {
                        continue;
                    }

                    double raise = ZoneRaiseAt(room!, at) + pockets.Where(p => PolygonClip.Contains(p.Polygon, at)).Select(p => p.Depth).DefaultIfEmpty(LedDepth(room!)).Max();
                    result.Add((s, raise));
                }
            }

            return result;
        }

        /// <summary>Cạnh ngắn của khung khe vẽ tay HÌNH CHỮ NHẬT (rộng khe); null = không phải chữ nhật.</summary>
        public static double? SlotWidth(CeilingLine slot)
        {
            List<Vector2> p = Polyline2.RemoveDuplicates(slot?.Points.ToList() ?? new List<Vector2>(), true);
            if (p.Count != 4)
            {
                return null;
            }

            for (int i = 0; i < 4; i++)
            {
                Vector2 a = p[(i + 1) % 4] - p[i];
                Vector2 b = p[(i + 2) % 4] - p[(i + 1) % 4];
                if (a.Length < 1 || b.Length < 1 || Math.Abs(a.Normalized().Dot(b.Normalized())) > 0.02)
                {
                    return null;
                }
            }

            return Math.Min(p[0].DistanceTo(p[1]), p[1].DistanceTo(p[2]));
        }

        /// <summary>
        /// Đổi rộng khung khe chữ nhật (ô Khe rèm của panel — người dùng 29/11 "không chỉnh được"): cạnh DÀI gần tường nhất đứng yên, cạnh dài đối diện dời cho đủ
        /// <paramref name="width"/>. Không phải chữ nhật / đã đúng → false.
        /// </summary>
        public static bool ResizeSlot(CeilingLine slot, IReadOnlyList<Vector2> room, double width)
        {
            if (!(SlotWidth(slot) is double current) || !(width > 0) || Math.Abs(current - width) < 0.5)
            {
                return false;
            }

            List<Vector2> p = Polyline2.RemoveDuplicates(slot.Points.ToList(), true);
            int longSide = p[0].DistanceTo(p[1]) >= p[1].DistanceTo(p[2]) ? 0 : 1; // cạnh dài: (longSide, longSide + 1) và cạnh đối (longSide + 2, longSide + 3)
            List<Segment2> walls = Polyline2.Segments(FinishRuns.CounterClockwise(room), true);
            double Gap(int i)
            {
                Vector2 mid = (p[i] + p[(i + 1) % 4]) / 2;
                return walls.Count == 0 ? 0 : walls.Min(w => mid.DistanceTo(w.PointAt(Math.Max(0, Math.Min(1, w.ProjectParameter(mid))))));
            }

            int keep = Gap(longSide) <= Gap(longSide + 2) ? longSide : longSide + 2;
            int a = keep % 4, b = (keep + 1) % 4, c = (keep + 2) % 4, d = (keep + 3) % 4;
            p[c] = p[b] + ((p[c] - p[b]).Normalized() * width);
            p[d] = p[a] + ((p[d] - p[a]).Normalized() * width);
            slot.Vertices = p.Select(v => new RoomVertex(v.X, v.Y)).ToList();
            return true;
        }

        /// <summary>Điểm đặt chữ cao trần của vùng (trong vùng, ngoài các vùng con).</summary>
        public static Vector2 LabelPoint(CeilingZone zone) => RoomGeometry.LabelPoint(zone.Points);

        /// <summary>Điểm đặt chữ cao trần phần rìa (trong phòng, ngoài mọi vùng): giữa cạnh dài nhất lùi vào 250 + mặt hoàn thiện; null = không có chỗ.</summary>
        public static Vector2? RimLabelPoint(Room room, Func<int, double>? insets, double inward = 250)
        {
            List<Vector2> ccw = FinishRuns.CounterClockwise(room.Points);
            List<Segment2> edges = Polyline2.Segments(ccw, true);
            foreach (int i in Enumerable.Range(0, edges.Count).OrderByDescending(i => edges[i].Length))
            {
                Vector2 at = edges[i].PointAt(0.5) + (edges[i].Direction.PerpendicularLeft() * ((insets?.Invoke(i) ?? 0) + inward));
                if (PolygonClip.Contains(ccw, at) && InnermostAt(room, at) is null)
                {
                    return at;
                }
            }

            return null;
        }

        /// <summary>
        /// Đọc lại vùng giật cấp từ polyline KÍN người dùng sửa (grip / vẽ mới): giữ cao + hắt của vùng cũ gần nhất (tâm vùng mới nằm trong vùng cũ, hoặc tâm gần nhất trong 1 m);
        /// vùng mới không khớp → lồng trong vùng chứa nó + 100 (không có → +100).
        /// </summary>
        public static List<CeilingZone> FromPolygons(IReadOnlyList<CeilingZone>? old, IEnumerable<IReadOnlyList<Vector2>> polygons, IReadOnlyList<double?>? raises = null)
        {
            List<CeilingZone> previous = (old ?? new List<CeilingZone>()).ToList();
            var used = new HashSet<CeilingZone>();
            // raises[i]: cao người dùng gõ lúc vẽ polygon i (spec "Vẽ nét trần bằng PLINE" câu 5) — vùng đó là vùng MỚI với đúng số, không ghép vùng cũ gần nhất.
            var fresh = polygons.Select((p, i) => (Points: p, Raise: raises != null && i < raises.Count ? raises[i] : null))
                .Where(p => p.Points != null && p.Points.Count >= 3 && Math.Abs(Polyline2.SignedArea(p.Points)) > 1)
                .Select(p => (Points: FinishRuns.CounterClockwise(p.Points), p.Raise)).ToList();
            var result = new List<CeilingZone>();
            var pending = new List<List<Vector2>>();
            foreach ((List<Vector2> polygon, double? asked) in fresh.OrderByDescending(p => Math.Abs(Polyline2.SignedArea(p.Points))))
            {
                if (asked is double value)
                {
                    result.Add(new CeilingZone(polygon, value));
                    continue;
                }

                Vector2 center = Polyline2.Centroid(polygon);
                CeilingZone? match = previous.Where(z => !used.Contains(z) && z.Points.Count >= 3)
                    .Select(z => (Zone: z, Inside: PolygonClip.Contains(z.Points, center), Gap: Polyline2.Centroid(z.Points).DistanceTo(center),
                        Ratio: Math.Abs(Polyline2.SignedArea(z.Points)) / Math.Abs(Polyline2.SignedArea(polygon))))
                    .Where(c => (c.Inside && c.Ratio < 2.5 && c.Ratio > 0.4) || c.Gap < 1000)
                    .OrderBy(c => c.Gap).Select(c => c.Zone).FirstOrDefault();
                if (match is null)
                {
                    pending.Add(polygon);
                    continue;
                }

                used.Add(match);
                result.Add(new CeilingZone(polygon, match.Raise, match.Cove));
            }

            foreach (List<Vector2> polygon in pending)
            {
                var zone = new CeilingZone(polygon, DefaultRaise);
                CeilingZone? host = result.Where(o => Inside(zone, o)).OrderBy(o => Math.Abs(Polyline2.SignedArea(o.Points))).FirstOrDefault();
                zone.Raise = host is null ? DefaultRaise : host.Raise + NestedStep;
                result.Add(zone);
            }

            return result;
        }

        /// <summary>Hai bộ vùng giống nhau (cùng số vùng, cùng cao / hắt, đỉnh lệch ≤ 1 mm theo thứ tự vòng) — đọc lại không đổi thì không ghi phòng.</summary>
        public static bool SameZones(IReadOnlyList<CeilingZone>? a, IReadOnlyList<CeilingZone>? b)
        {
            List<CeilingZone> x = (a ?? new List<CeilingZone>()).ToList();
            List<CeilingZone> y = (b ?? new List<CeilingZone>()).ToList();
            if (x.Count != y.Count)
            {
                return false;
            }

            var used = new HashSet<CeilingZone>();
            foreach (CeilingZone zone in x)
            {
                CeilingZone? twin = y.FirstOrDefault(o => !used.Contains(o) && Math.Abs(o.Raise - zone.Raise) < 0.5 && o.Cove == zone.Cove && SameLoop(o.Points, zone.Points));
                if (twin is null)
                {
                    return false;
                }

                used.Add(twin);
            }

            return true;
        }

        /// <summary>Hai bộ khe LED giống nhau (đỉnh lệch ≤ 1 mm, chiều đi bất kỳ).</summary>
        public static bool SameLines(IReadOnlyList<CeilingLine>? a, IReadOnlyList<CeilingLine>? b)
        {
            List<CeilingLine> x = (a ?? new List<CeilingLine>()).ToList();
            List<CeilingLine> y = (b ?? new List<CeilingLine>()).ToList();
            if (x.Count != y.Count)
            {
                return false;
            }

            var used = new HashSet<CeilingLine>();
            foreach (CeilingLine line in x)
            {
                IReadOnlyList<Vector2> p = line.Points;
                CeilingLine? twin = y.FirstOrDefault(o => !used.Contains(o) && o.Points.Count == p.Count
                    && (o.Points.Zip(p, (m, k) => m.DistanceTo(k) <= 1).All(z => z) || o.Points.Reverse().Zip(p, (m, k) => m.DistanceTo(k) <= 1).All(z => z)));
                if (twin is null)
                {
                    return false;
                }

                used.Add(twin);
            }

            return true;
        }

        private static CeilingZone? InnermostAt(Room room, Vector2 point) =>
            (room?.CeilingZones ?? new List<CeilingZone>()).Where(z => z.Points.Count >= 3 && PolygonClip.Contains(z.Points, point))
                .OrderBy(z => Math.Abs(Polyline2.SignedArea(z.Points))).FirstOrDefault();

        private static bool SameLoop(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b)
        {
            List<Vector2> x = Polyline2.RemoveDuplicates(FinishRuns.CounterClockwise(a), true);
            List<Vector2> y = Polyline2.RemoveDuplicates(FinishRuns.CounterClockwise(b), true);
            if (x.Count != y.Count || x.Count == 0)
            {
                return false;
            }

            int start = y.FindIndex(p => p.DistanceTo(x[0]) <= 1);
            return start >= 0 && Enumerable.Range(0, x.Count).All(i => x[i].DistanceTo(y[(start + i) % y.Count]) <= 1);
        }

        private static double DistanceToOutline(IReadOnlyList<Vector2> polygon, Vector2 p) =>
            Polyline2.Segments(polygon, true).Select(s => s.DistanceTo(p)).DefaultIfEmpty(double.MaxValue).Min();

        /// <summary>Trạm giao đường cắt với cạnh các đa giác (+ hai đầu), sắp xếp, trong <paramref name="s0"/>…<paramref name="s1"/>.</summary>
        private static List<double> Breaks(IEnumerable<List<Vector2>> polygons, Vector2 linePoint, Vector2 u, double s0, double s1)
        {
            var stations = new List<double> { s0, s1 };
            var line = new Segment2(linePoint, linePoint + u);
            foreach (List<Vector2> polygon in polygons)
            {
                foreach (Segment2 edge in Polyline2.Segments(polygon, true))
                {
                    if (edge.Length < 1e-6 || !line.TryIntersectLines(edge, out Vector2 at, out _, out double t) || t < -1e-9 || t > 1 + 1e-9)
                    {
                        continue;
                    }

                    double s = (at - linePoint).Dot(u);
                    if (s > s0 && s < s1)
                    {
                        stations.Add(s);
                    }
                }
            }

            return stations.Distinct().OrderBy(s => s).ToList();
        }

        /// <summary>Khoảng trạm của đường cắt nằm TRONG đa giác.</summary>
        private static List<(double, double)> Spans(List<Vector2> polygon, Vector2 linePoint, Vector2 u, double s0, double s1)
        {
            List<double> stations = Breaks(new[] { polygon }, linePoint, u, s0, s1);
            var result = new List<(double, double)>();
            for (int i = 0; i + 1 < stations.Count; i++)
            {
                double a = stations[i];
                double b = stations[i + 1];
                if (b - a > 1e-6 && PolygonClip.Contains(polygon, linePoint + (u * ((a + b) / 2))))
                {
                    if (result.Count > 0 && Math.Abs(result[result.Count - 1].Item2 - a) < 1e-6)
                    {
                        result[result.Count - 1] = (result[result.Count - 1].Item1, b);
                    }
                    else
                    {
                        result.Add((a, b));
                    }
                }
            }

            return result;
        }

        private static List<(double, double)> Minus(List<(double, double)> spans, List<(double, double)> holes)
        {
            List<(double, double)> current = spans;
            foreach ((double h0, double h1) in holes)
            {
                var next = new List<(double, double)>();
                foreach ((double a, double b) in current)
                {
                    if (h1 <= a || h0 >= b)
                    {
                        next.Add((a, b));
                        continue;
                    }

                    if (h0 > a)
                    {
                        next.Add((a, h0));
                    }

                    if (h1 < b)
                    {
                        next.Add((h1, b));
                    }
                }

                current = next;
            }

            return current;
        }
    }
}
