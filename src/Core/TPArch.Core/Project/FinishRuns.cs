using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.Core.Project
{
    /// <summary>Một đoạn len / phào nằm trên một cạnh phòng (toạ độ như biên phòng <see cref="Room.Boundary"/>).</summary>
    [DataContract]
    public sealed class RoomRun
    {
        public RoomRun()
        {
        }

        public RoomRun(Vector2 a, Vector2 b)
        {
            Ax = a.X;
            Ay = a.Y;
            Bx = b.X;
            By = b.Y;
        }

        [DataMember(Name = "ax", Order = 1)]
        public double Ax { get; set; }

        [DataMember(Name = "ay", Order = 2)]
        public double Ay { get; set; }

        [DataMember(Name = "bx", Order = 3)]
        public double Bx { get; set; }

        [DataMember(Name = "by", Order = 4)]
        public double By { get; set; }

        public Vector2 A => new Vector2(Ax, Ay);

        public Vector2 B => new Vector2(Bx, By);

        public RoomRun Map(Func<Vector2, Vector2> map) => new RoomRun(map(A), map(B));
    }

    /// <summary>
    /// Len chân tường / phào chạy theo mặt tường của phòng (spec deploy-components "Len / phào tùy chỉnh" — người dùng chốt 5 câu 28/11): mặc định chạy đủ quanh phòng, tự cắt ở
    /// cửa đi (cửa sổ không cắt); người dùng sửa polyline len / phào trên mặt bằng phòng (BREAK, TRIM, grip, vẽ thêm) → tool CHIẾU nét lên cạnh phòng gần (≤ <see cref="Reach"/>)
    /// thành đoạn <see cref="RoomRun"/> lưu vào phòng; mặt cắt vẽ len / phào chỉ ở phần mặt tường thấy có đoạn phủ. Thuần — test <c>FinishRunsTests</c>.
    /// </summary>
    public static class FinishRuns
    {
        /// <summary>Nét len trên mặt bằng lệch vào trong phòng (mm) so với mặt tường — để nhìn thấy / bắt điểm được.</summary>
        public const double SkirtingOffset = 10;

        public const double CorniceOffset = 20;

        /// <summary>Nét cách mặt tường tối đa (mm, ngoài lệch chuẩn) để được nhận là len / phào của cạnh đó.</summary>
        public const double Reach = 50;

        /// <summary>Cửa đi cách cạnh phòng tối đa (mm — trong bề dày tường) để cắt len.</summary>
        public const double DoorReach = 600;

        private const double MinPiece = 1;

        /// <summary>Đa giác phòng ngược chiều kim đồng hồ (phía trong = bên trái mỗi cạnh).</summary>
        public static List<Vector2> CounterClockwise(IReadOnlyList<Vector2> room)
        {
            List<Vector2> points = (room ?? Array.Empty<Vector2>()).ToList();
            if (points.Count >= 3 && Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            return points;
        }

        /// <summary>
        /// Đoạn có len / phào trên từng cạnh (chỉ số cạnh của đa giác CCW, tham số 0…1 dọc cạnh): <paramref name="runs"/> null = đủ cạnh; khác → hình chiếu từng đoạn lên cạnh
        /// gần; luôn trừ chỗ cửa đi (<see cref="RoomOpening.IsWindow"/> = false).
        /// </summary>
        public static List<(int Edge, double T0, double T1)> Covered(IReadOnlyList<Vector2> room, IReadOnlyList<RoomRun>? runs, IEnumerable<RoomOpening>? openings)
        {
            List<Vector2> points = CounterClockwise(room);
            var result = new List<(int, double, double)>();
            if (points.Count < 3)
            {
                return result;
            }

            List<Segment2> edges = Polyline2.Segments(points, true);
            List<RoomOpening> doors = (openings ?? Enumerable.Empty<RoomOpening>()).Where(o => !o.IsWindow).ToList();
            for (int i = 0; i < edges.Count; i++)
            {
                Segment2 edge = edges[i];
                if (edge.Length < MinPiece)
                {
                    continue;
                }

                List<(double, double)> on = runs is null
                    ? new List<(double, double)> { (0, 1) }
                    : runs.Where(r => NearestEdge(edges, r) == i).Select(r => Clamp(edge.ProjectParameter(r.A), edge.ProjectParameter(r.B))).Where(x => x.Item2 > x.Item1).ToList();
                var gaps = new List<(double, double)>();
                foreach (RoomOpening door in doors)
                {
                    Vector2 dir = edge.Direction;
                    if (Math.Abs((door.B - door.A).Normalized().Dot(dir)) < 0.9 || edge.DistanceTo(door.Center) > DoorReach)
                    {
                        continue;
                    }

                    gaps.Add(Clamp(edge.ProjectParameter(door.A), edge.ProjectParameter(door.B)));
                }

                foreach ((double t0, double t1) in Minus(Union(on), gaps))
                {
                    if ((t1 - t0) * edge.Length >= MinPiece)
                    {
                        result.Add((i, t0, t1));
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Polyline len / phào để vẽ trên mặt bằng: mỗi đoạn liền một polyline mở, lệch vào trong <paramref name="insetOf"/>(cạnh) + <paramref name="offset"/>; đoạn chạm hết cạnh nối
        /// tiếp đoạn đầu cạnh sau ở góc (giao hai đường lệch) — len chạy liền quanh góc.
        /// </summary>
        public static List<(List<Vector2> Points, bool Closed)> Polylines(IReadOnlyList<Vector2> room, IReadOnlyList<(int Edge, double T0, double T1)> covered,
            Func<int, double>? insetOf, double offset)
        {
            List<Vector2> points = CounterClockwise(room);
            var result = new List<(List<Vector2>, bool)>();
            if (points.Count < 3 || covered is null || covered.Count == 0)
            {
                return result;
            }

            List<Segment2> edges = Polyline2.Segments(points, true);
            int n = edges.Count;
            Segment2 Line(int i)
            {
                double d = (insetOf?.Invoke(i) ?? 0) + offset;
                Vector2 normal = edges[i].Direction.PerpendicularLeft();
                return new Segment2(edges[i].Start + (normal * d), edges[i].End + (normal * d));
            }

            Vector2 Corner(int i, int j) => Line(i).TryIntersectLines(Line(j), out Vector2 at, out _, out _) ? at : Line(i).End;

            const double Eps = 1e-6;
            List<(int Edge, double T0, double T1)> pieces = covered.OrderBy(c => c.Edge).ThenBy(c => c.T0).ToList();
            int Next(int k) => pieces[k].T1 < 1 - Eps ? -1 : pieces.FindIndex(p => p.Edge == (pieces[k].Edge + 1) % n && p.T0 <= Eps);
            int Prev(int k) => pieces[k].T0 > Eps ? -1 : pieces.FindIndex(p => p.Edge == (pieces[k].Edge - 1 + n) % n && p.T1 >= 1 - Eps);
            bool[] used = new bool[pieces.Count];

            // Chuỗi hở bắt đầu ở đoạn không có đoạn trước; còn lại là vòng kín (len đủ quanh phòng, không cửa đi).
            IEnumerable<int> starts = Enumerable.Range(0, pieces.Count).Where(k => Prev(k) < 0).Concat(Enumerable.Range(0, pieces.Count));
            foreach (int start in starts)
            {
                if (used[start])
                {
                    continue;
                }

                bool closed = Prev(start) >= 0;
                var path = new List<Vector2> { closed ? Corner(pieces[Prev(start)].Edge, pieces[start].Edge) : Line(pieces[start].Edge).PointAt(pieces[start].T0) };
                int k = start;
                while (k >= 0 && !used[k])
                {
                    used[k] = true;
                    int next = Next(k);
                    path.Add(next >= 0 ? Corner(pieces[k].Edge, pieces[next].Edge) : Line(pieces[k].Edge).PointAt(pieces[k].T1));
                    k = next;
                }

                if (closed && path.Count > 2)
                {
                    path.RemoveAt(path.Count - 1); // điểm cuối trùng điểm đầu
                }

                if (path.Count >= 2)
                {
                    result.Add((path, closed));
                }
            }

            return result;
        }

        /// <summary>
        /// Đọc lại nét len / phào người dùng đã sửa / vẽ (toạ độ như biên phòng): từng đoạn nét chiếu lên cạnh phòng gần nhất (song song, cách mặt cạnh ≤ inset + offset +
        /// <see cref="Reach"/>) → đoạn <see cref="RoomRun"/> trên cạnh đó (gộp chồng). Nét không gần cạnh nào bỏ qua.
        /// </summary>
        public static List<RoomRun> FromLines(IReadOnlyList<Vector2> room, IEnumerable<IReadOnlyList<Vector2>> lines, Func<int, double>? insetOf, double offset)
        {
            List<Vector2> points = CounterClockwise(room);
            var result = new List<RoomRun>();
            if (points.Count < 3)
            {
                return result;
            }

            List<Segment2> edges = Polyline2.Segments(points, true);
            var perEdge = new Dictionary<int, List<(double, double)>>();
            foreach (IReadOnlyList<Vector2> line in lines ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
            {
                for (int s = 0; s + 1 < (line?.Count ?? 0); s++)
                {
                    var seg = new Segment2(line![s], line[s + 1]);
                    if (seg.Length < MinPiece)
                    {
                        continue;
                    }

                    int best = -1;
                    double bestGap = double.MaxValue;
                    for (int i = 0; i < edges.Count; i++)
                    {
                        Segment2 edge = edges[i];
                        if (edge.Length < MinPiece || Math.Abs(seg.Direction.Dot(edge.Direction)) < 0.98)
                        {
                            continue;
                        }

                        Vector2 normal = edge.Direction.PerpendicularLeft();
                        double d0 = (seg.Start - edge.Start).Dot(normal);
                        double d1 = (seg.End - edge.Start).Dot(normal);
                        double limit = (insetOf?.Invoke(i) ?? 0) + offset + Reach;
                        (double t0, double t1) = Clamp(edge.ProjectParameter(seg.Start), edge.ProjectParameter(seg.End));
                        if (d0 < -Reach || d1 < -Reach || d0 > limit || d1 > limit || t1 <= t0)
                        {
                            continue;
                        }

                        double gap = Math.Abs((d0 + d1) / 2);
                        if (gap < bestGap)
                        {
                            bestGap = gap;
                            best = i;
                        }
                    }

                    if (best < 0)
                    {
                        continue;
                    }

                    if (!perEdge.TryGetValue(best, out List<(double, double)>? list))
                    {
                        perEdge[best] = list = new List<(double, double)>();
                    }

                    list.Add(Clamp(edges[best].ProjectParameter(seg.Start), edges[best].ProjectParameter(seg.End)));
                }
            }

            foreach (KeyValuePair<int, List<(double, double)>> pair in perEdge.OrderBy(p => p.Key))
            {
                Segment2 edge = edges[pair.Key];

                // Nét lệch vào trong nên ở góc phòng ngắn hơn cạnh (inset + offset) → đầu nét trong khoảng đó = tới góc (vẽ ra rồi đọc lại không đổi).
                double snap = ((insetOf?.Invoke(pair.Key) ?? 0) + offset + Reach) / edge.Length;
                foreach ((double a, double b) in Union(pair.Value))
                {
                    double t0 = a <= snap ? 0 : a;
                    double t1 = b >= 1 - snap ? 1 : b;
                    if ((t1 - t0) * edge.Length >= MinPiece)
                    {
                        result.Add(new RoomRun(edge.PointAt(t0), edge.PointAt(t1)));
                    }
                }
            }

            return result;
        }

        /// <summary>Hai bộ đoạn có cùng phần phủ (sai số 1 mm) — đọc lại không đổi gì thì không ghi phòng.</summary>
        public static bool SameCover(IReadOnlyList<Vector2> room, IReadOnlyList<RoomRun>? a, IReadOnlyList<RoomRun>? b, IEnumerable<RoomOpening>? openings)
        {
            List<RoomOpening> list = (openings ?? Enumerable.Empty<RoomOpening>()).ToList();
            List<(int Edge, double T0, double T1)> ca = Covered(room, a, list);
            List<(int Edge, double T0, double T1)> cb = Covered(room, b, list);
            List<Segment2> edges = Polyline2.Segments(CounterClockwise(room), true);
            return ca.Count == cb.Count && ca.Zip(cb, (x, y) => x.Edge == y.Edge
                && Math.Abs((x.T0 - y.T0) * edges[x.Edge].Length) <= 1 && Math.Abs((x.T1 - y.T1) * edges[x.Edge].Length) <= 1).All(z => z);
        }

        /// <summary>
        /// Khoảng TRẠM (theo <paramref name="u"/> từ <paramref name="linePoint"/>) có len / phào trên mặt tường THẤY của mặt cắt: cạnh song song đường cắt, ở phía trước
        /// (theo <paramref name="n"/>), mặt hướng về người nhìn (pháp tuyến trong phòng ngược <paramref name="n"/>).
        /// </summary>
        public static List<(double S0, double S1)> SeenStations(IReadOnlyList<Vector2> room, IReadOnlyList<(int Edge, double T0, double T1)> covered, Vector2 linePoint, Vector2 u, Vector2 n)
        {
            List<Segment2> edges = Polyline2.Segments(CounterClockwise(room), true);
            var result = new List<(double, double)>();
            foreach ((int edge, double t0, double t1) in covered ?? Array.Empty<(int, double, double)>())
            {
                Segment2 e = edges[edge];
                if (Math.Abs(e.Direction.Dot(u)) < 0.9 || e.Direction.PerpendicularLeft().Dot(n) > -0.5 || (e.PointAt(0.5) - linePoint).Dot(n) <= 0)
                {
                    continue;
                }

                double s0 = (e.PointAt(t0) - linePoint).Dot(u);
                double s1 = (e.PointAt(t1) - linePoint).Dot(u);
                result.Add((Math.Min(s0, s1), Math.Max(s0, s1)));
            }

            return Union(result);
        }

        private static int NearestEdge(List<Segment2> edges, RoomRun run)
        {
            Vector2 mid = (run.A + run.B) / 2;
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < edges.Count; i++)
            {
                double distance = edges[i].DistanceTo(mid);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        private static (double, double) Clamp(double a, double b) => (Math.Max(0, Math.Min(a, b)), Math.Min(1, Math.Max(a, b)));

        private static List<(double, double)> Union(IEnumerable<(double, double)> spans)
        {
            var result = new List<(double, double)>();
            foreach ((double a, double b) in spans.Where(s => s.Item2 > s.Item1).OrderBy(s => s.Item1))
            {
                if (result.Count > 0 && a <= result[result.Count - 1].Item2 + 1e-9)
                {
                    result[result.Count - 1] = (result[result.Count - 1].Item1, Math.Max(result[result.Count - 1].Item2, b));
                }
                else
                {
                    result.Add((a, b));
                }
            }

            return result;
        }

        private static List<(double, double)> Minus(List<(double, double)> spans, List<(double, double)> gaps)
        {
            List<(double, double)> current = spans;
            foreach ((double g0, double g1) in gaps.Where(g => g.Item2 > g.Item1))
            {
                var next = new List<(double, double)>();
                foreach ((double a, double b) in current)
                {
                    if (g1 <= a || g0 >= b)
                    {
                        next.Add((a, b));
                        continue;
                    }

                    if (g0 > a)
                    {
                        next.Add((a, g0));
                    }

                    if (g1 < b)
                    {
                        next.Add((g1, b));
                    }
                }

                current = next;
            }

            return current;
        }
    }
}
