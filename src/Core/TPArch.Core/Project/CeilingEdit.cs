using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Sửa nét trần trên mặt bằng bằng dim ảo (spec deploy-components "Sửa nét trần bằng dim ảo" — người dùng chốt 4 câu 29/11): bấm nét giật cấp / khe LED → tool TÁCH polyline
    /// thành từng cạnh rời; mỗi cạnh một dim ảo tới nét song song gần nhất (mặt hoàn thiện tường, nét trần khác); gõ số (Tab) → cạnh dời song song, hai cạnh kề kéo dài / cắt
    /// ngắn tới giao điểm (vẫn kín góc); bỏ chọn → GHÉP lại thành polyline (<see cref="Join"/>) và cập nhật mặt cắt. Toạ độ tuỳ nơi gọi (giấy hoặc thật); <c>unit</c> = số đơn vị
    /// toạ độ cho 1 mm thật.
    /// </summary>
    public static class CeilingEditRules
    {
        /// <summary>Đầu hai cạnh rời cách nhau tối đa (mm thật) để ghép vùng giật cấp (cạnh bị MOVE lệch ra vẫn nối được với cạnh kề).</summary>
        public const double ZoneJoinGap = 1000;

        /// <summary>Đầu hai đoạn khe LED cách nhau tối đa (mm thật) để ghép thành một khe.</summary>
        public const double LedJoinGap = 50;

        private const double Eps = 1e-6;

        /// <summary>Các cạnh của polyline (bỏ cạnh dài 0).</summary>
        public static List<Segment2> Explode(IReadOnlyList<Vector2> points, bool closed)
        {
            var result = new List<Segment2>();
            int n = points?.Count ?? 0;
            int count = closed ? n : n - 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = points![i];
                Vector2 b = points[(i + 1) % n];
                if (a.DistanceTo(b) > Eps)
                {
                    result.Add(new Segment2(a, b));
                }
            }

            return result;
        }

        /// <summary>
        /// Ghép các đoạn rời thành chuỗi: đầu đoạn gần đầu đoạn khác (≤ <paramref name="gap"/>) thì nối; chuỗi quay về đầu (≥ 3 đoạn) = kín. Đỉnh = giao hai đường của hai đoạn kề
        /// (cạnh bị dời lệch vẫn kín góc); hai đoạn thẳng hàng → bỏ đỉnh giữa. <c>Members</c> = chỉ số các đoạn đã dùng.
        /// </summary>
        public static List<(List<Vector2> Points, bool Closed, List<int> Members)> Join(IReadOnlyList<Segment2> segments, double gap)
        {
            var result = new List<(List<Vector2>, bool, List<int>)>();
            List<Segment2> all = segments?.ToList() ?? new List<Segment2>();
            bool[] used = new bool[all.Count];
            for (int seed = 0; seed < all.Count; seed++)
            {
                if (used[seed] || all[seed].Length <= Eps)
                {
                    used[seed] = true;
                    continue;
                }

                used[seed] = true;
                var chain = new LinkedList<(Segment2 Segment, int Index)>();
                chain.AddLast((all[seed], seed));
                Grow(all, used, chain, gap, forward: true);
                bool closed = chain.Count >= 3 && chain.Last!.Value.Segment.End.DistanceTo(chain.First!.Value.Segment.Start) <= gap;
                if (!closed)
                {
                    Grow(all, used, chain, gap, forward: false);
                    closed = chain.Count >= 3 && chain.Last!.Value.Segment.End.DistanceTo(chain.First!.Value.Segment.Start) <= gap;
                }

                List<Segment2> ordered = chain.Select(c => c.Segment).ToList();
                List<Vector2> points = ChainPoints(ordered, closed);
                if ((closed && points.Count >= 3) || (!closed && points.Count >= 2))
                {
                    result.Add((points, closed, chain.Select(c => c.Index).ToList()));
                }
            }

            return result;
        }

        /// <summary>Đỉnh của chuỗi đoạn đã xếp thứ tự (đoạn i nối đoạn i + 1): giao hai đường kề; thẳng hàng → bỏ đỉnh giữa; song song lệch → giữa hai đầu.</summary>
        public static List<Vector2> ChainPoints(IReadOnlyList<Segment2> ordered, bool closed)
        {
            var points = new List<Vector2>();
            int n = ordered?.Count ?? 0;
            if (n == 0)
            {
                return points;
            }

            for (int i = 0; i < n; i++)
            {
                bool hasPrev = closed || i > 0;
                if (!hasPrev)
                {
                    points.Add(ordered![0].Start);
                    continue;
                }

                Segment2 prev = ordered![(i - 1 + n) % n];
                Segment2 cur = ordered[i];
                if (Math.Abs(prev.Direction.Cross(cur.Direction)) < 1e-6)
                {
                    if (prev.End.DistanceTo(cur.Start) > Eps && Math.Abs((cur.Start - prev.Start).Cross(prev.Direction)) > 1e-3)
                    {
                        points.Add((prev.End + cur.Start) / 2); // song song lệch (cạnh dời một mình): nối giữa
                    }

                    continue; // thẳng hàng: một cạnh
                }

                points.Add(Corner(prev, cur));
            }

            if (!closed)
            {
                points.Add(ordered![n - 1].End);
            }

            return points;
        }

        /// <summary>
        /// Dời cạnh <paramref name="edge"/> (đỉnh edge → edge + 1) của polyline đi <paramref name="delta"/>: hai đỉnh của cạnh dời tới giao với hai cạnh kề (kéo dài / cắt ngắn —
        /// vẫn kín góc); đầu tự do của polyline mở dời thẳng theo.
        /// </summary>
        public static List<Vector2> ShiftEdge(IReadOnlyList<Vector2> points, bool closed, int edge, Vector2 delta)
        {
            List<Vector2> result = points?.ToList() ?? new List<Vector2>();
            int n = result.Count;
            int edges = closed ? n : n - 1;
            if (edge < 0 || edge >= edges || n < 2)
            {
                return result;
            }

            int ia = edge;
            int ib = (edge + 1) % n;
            var moved = new Segment2(result[ia] + delta, result[ib] + delta);
            Vector2 a = moved.Start;
            Vector2 b = moved.End;
            if ((closed || ia > 0) && n >= 3)
            {
                var prev = new Segment2(result[(ia - 1 + n) % n], result[ia]);
                a = Math.Abs(prev.Direction.Cross(moved.Direction)) < 1e-6 ? a : Corner(prev, moved);
            }

            if ((closed || ib < n - 1) && n >= 3)
            {
                var next = new Segment2(result[ib], result[(ib + 1) % n]);
                b = Math.Abs(next.Direction.Cross(moved.Direction)) < 1e-6 ? b : Corner(moved, next);
            }

            result[ia] = a;
            result[ib] = b;
            return result;
        }

        /// <summary>
        /// Dim ảo từng cạnh tới nét SONG SONG gần nhất trong <paramref name="targets"/> (mặt hoàn thiện tường, nét trần khác…; người dùng chốt "tới nét song song gần nhất").
        /// Polyline kín (vùng giật cấp) đo RA NGOÀI vùng; polyline mở (khe LED) đo về phía gần hơn. Dò ở giữa cạnh rồi lệch dần ra hai đầu (đích ngắn hơn cạnh). Số = mm thật
        /// (khoảng toạ độ / <paramref name="unit"/>); <see cref="TempDim.Segment"/> = cạnh.
        /// </summary>
        public static List<TempDim> EdgeDims(IReadOnlyList<Vector2> points, bool closed, IEnumerable<Segment2> targets, double unit)
        {
            var result = new List<TempDim>();
            List<Segment2> others = (targets ?? Enumerable.Empty<Segment2>()).Where(s => s.Length > Eps).ToList();
            List<Vector2> list = points?.ToList() ?? new List<Vector2>();
            int n = list.Count;
            int edges = closed ? n : n - 1;
            double k = unit > 0 ? unit : 1;
            bool ccw = closed && Polyline2.SignedArea(list) > 0;
            for (int i = 0; i < edges; i++)
            {
                var edge = new Segment2(list[i], list[(i + 1) % n]);
                if (edge.Length <= Eps)
                {
                    continue;
                }

                Vector2 left = edge.Direction.PerpendicularLeft();
                Vector2[] normals = closed ? new[] { ccw ? -left : left } : new[] { left, -left };
                (Vector2 From, Vector2 To, double D)? best = null;
                foreach (double t in new[] { 0.5, 0.35, 0.65, 0.2, 0.8, 0.05, 0.95 })
                {
                    Vector2 p = edge.PointAt(t);
                    foreach (Vector2 normal in normals)
                    {
                        if (Hit(p, normal, edge, others) is (Vector2 to, double d) && (best is null || d < best.Value.D - Eps))
                        {
                            best = (p, to, d);
                        }
                    }

                    if (best != null)
                    {
                        break;
                    }
                }

                if (best is (Vector2 from, Vector2 hit, double distance))
                {
                    result.Add(new TempDim(TempDimKind.WallSide, from, hit, Math.Round(distance / k, 1), string.Empty, i));
                }
            }

            return result;
        }

        /// <summary>Gõ <paramref name="value"/> (mm thật) vào dim cạnh → độ dời cạnh (toạ độ): dọc hướng đo, khoảng mới − khoảng cũ.</summary>
        public static Vector2 MoveFor(TempDim dim, double value, double unit)
        {
            Vector2 along = dim.To - dim.From;
            double length = along.Length;
            if (length <= Eps)
            {
                return Vector2.Zero;
            }

            double k = unit > 0 ? unit : 1;
            return along / length * (length - (value * k));
        }

        private static (Vector2 To, double D)? Hit(Vector2 p, Vector2 normal, Segment2 self, List<Segment2> targets)
        {
            (Vector2, double)? best = null;
            foreach (Segment2 target in targets)
            {
                if (Math.Abs(target.Direction.Dot(self.Direction)) < 0.98)
                {
                    continue;
                }

                double d = (target.Start - p).Dot(normal);
                if (d <= 1e-3)
                {
                    continue; // phía sau / chính nét
                }

                Vector2 at = p + (normal * d);
                double s = (at - target.Start).Dot(target.Direction);
                if (s < -1e-3 || s > target.Length + 1e-3 || Math.Abs((at - target.Start).Cross(target.Direction)) > Math.Max(1e-3, d * 0.02))
                {
                    continue;
                }

                if (best is null || d < best.Value.Item2)
                {
                    best = (at, d);
                }
            }

            return best;
        }

        private static void Grow(List<Segment2> all, bool[] used, LinkedList<(Segment2 Segment, int Index)> chain, double gap, bool forward)
        {
            while (true)
            {
                Vector2 end = forward ? chain.Last!.Value.Segment.End : chain.First!.Value.Segment.Start;
                double closing = chain.Count >= 3 ? chain.Last!.Value.Segment.End.DistanceTo(chain.First!.Value.Segment.Start) : double.MaxValue;
                int pick = -1;
                bool flip = false;
                double nearest = gap;
                for (int j = 0; j < all.Count; j++)
                {
                    if (used[j] || all[j].Length <= Eps)
                    {
                        continue;
                    }

                    double toStart = all[j].Start.DistanceTo(end);
                    double toEnd = all[j].End.DistanceTo(end);
                    double here = forward ? toStart : toEnd;
                    double other = forward ? toEnd : toStart;
                    if (here <= nearest)
                    {
                        nearest = here;
                        pick = j;
                        flip = false;
                    }

                    if (other < nearest)
                    {
                        nearest = other;
                        pick = j;
                        flip = true;
                    }
                }

                if (closing <= gap && (pick < 0 || closing <= nearest))
                {
                    return; // khép được, và không đoạn nào nối gần hơn chỗ khép
                }

                if (pick < 0)
                {
                    return;
                }

                used[pick] = true;
                Segment2 segment = flip ? new Segment2(all[pick].End, all[pick].Start) : all[pick];
                if (forward)
                {
                    chain.AddLast((segment, pick));
                }
                else
                {
                    chain.AddFirst((segment, pick));
                }
            }
        }

        private static Vector2 Corner(Segment2 a, Segment2 b) =>
            a.TryIntersectLines(b, out Vector2 at, out _, out _) ? at : (a.End + b.Start) / 2;
    }
}
