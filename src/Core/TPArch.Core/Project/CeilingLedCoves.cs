using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.Core.Project
{
    /// <summary>Một khe LED: <see cref="Opening"/> = phần hở nhìn thấy từ dưới (nét người dùng vẽ), <see cref="Outer"/> = phần hở nới thêm máng ở các mép không sát tường.</summary>
    public sealed class LedCove
    {
        public LedCove(List<Vector2> opening, List<Vector2> outer, bool[] onWall, double baseRaise)
        {
            Opening = opening;
            Outer = outer;
            OnWall = onWall;
            Base = baseRaise;
        }

        /// <summary>Đa giác CCW; cạnh không sát tường = mép gờ.</summary>
        public List<Vector2> Opening { get; }

        /// <summary>Đa giác CCW tới tấm đứng sau máng.</summary>
        public List<Vector2> Outer { get; }

        /// <summary>Cạnh i của <see cref="Opening"/> sát tường (không máng, không gờ).</summary>
        public bool[] OnWall { get; }

        /// <summary>Cao của trần thấp quanh khe (so với cao trần phòng).</summary>
        public double Base { get; }
    }

    public static partial class CeilingRules
    {
        /// <summary>Mép phần hở cách mặt hoàn thiện tường tối đa (mm) vẫn coi là sát tường; xa hơn về phía ngoài phòng cũng là sát tường (vẽ tới mặt lõi).</summary>
        public const double LedWallSnap = 30;

        /// <summary>
        /// Khe LED (người dùng 30/11: "đường vẽ là tự do … trên mặt bằng sẽ là rectange từ C tới tường", C = mép gờ): hình kín = chính phần hở; nét hở = mép gờ, phần hở là dải từ
        /// nét tới tường. Máng rộng <see cref="LedWidth"/> nằm NGOÀI phần hở (chạy vào trên trần thấp) dọc mọi mép không sát tường; trong <see cref="LedCove.Outer"/> mặt trần cao
        /// hơn trần thấp đúng <see cref="LedDepth"/>.
        /// </summary>
        public static List<LedCove> LedCoves(Room room, Func<int, double>? insets = null)
        {
            var result = new List<LedCove>();
            if (room?.LedLines is null || room.LedLines.Count == 0 || room.Boundary.Count < 3)
            {
                return result;
            }

            List<Vector2> ccw = FinishRuns.CounterClockwise(room.Points);
            List<Vector2> finish = (insets is null ? null : Inset(ccw, insets)) ?? ccw;
            List<Segment2> walls = Polyline2.Segments(finish, true);
            double width = LedWidth(room);
            foreach (CeilingLine line in room.LedLines)
            {
                List<Vector2> path = Polyline2.RemoveDuplicates(line.Points.ToList(), false);
                bool closed = path.Count > 3 && path[0].DistanceTo(path[path.Count - 1]) < 1;
                List<Vector2>? opening = closed ? path.Take(path.Count - 1).ToList() : OpeningToWall(path, finish);
                if (opening is null)
                {
                    continue;
                }

                opening = Corners(FinishRuns.CounterClockwise(Polyline2.RemoveDuplicates(opening, true)));
                if (opening.Count < 3 || Math.Abs(Polyline2.SignedArea(opening)) < 1000)
                {
                    continue;
                }

                // Mép sát tường được đặt đúng lên mặt hoàn thiện (vẽ hụt / lấn vài mm không sinh bậc trần vụn).
                double?[] gaps = Polyline2.Segments(opening, true).Select(e => WallGap(e, walls, finish)).ToArray();
                if (!(Inset(opening, i => i < gaps.Length && gaps[i] is double gap ? -gap : 0) is List<Vector2> snapped) || snapped.Count != gaps.Length
                    || Math.Abs(Polyline2.SignedArea(snapped)) < 1000)
                {
                    continue; // phần hở bẹp sát tường — không có khe
                }

                opening = snapped;
                bool[] onWall = gaps.Select(g => g.HasValue).ToArray();
                List<Vector2> outer = Inset(opening, i => i < onWall.Length && !onWall[i] ? -width : 0) ?? opening;
                result.Add(new LedCove(opening, outer, onWall, ZoneRaiseAt(room, Polyline2.Centroid(opening))));
            }

            return result;
        }

        /// <summary>
        /// Nét của khe cách mép gờ <paramref name="offset"/> ra phía máng, chỉ dọc các mép có gờ (dải LED trên mặt bằng): mọi mép đều có gờ → một vòng kín; không thì từng đoạn hở.
        /// </summary>
        public static List<(List<Vector2> Points, bool Closed)> LedStrips(LedCove cove, double offset)
        {
            var result = new List<(List<Vector2>, bool)>();
            bool[] onWall = cove.OnWall;
            List<Vector2>? shifted = Inset(cove.Opening, i => i < onWall.Length && !onWall[i] ? -offset : 0);
            int n = onWall.Length;
            if (shifted is null || shifted.Count != n)
            {
                return result;
            }

            int wall = Array.IndexOf(onWall, true);
            if (wall < 0)
            {
                result.Add((shifted, true));
                return result;
            }

            var run = new List<Vector2>();
            for (int k = 1; k <= n; k++)
            {
                int i = (wall + k) % n; // bắt đầu ngay sau một cạnh tường → mỗi chuỗi cạnh gờ liền nhau là một nét
                if (!onWall[i])
                {
                    if (run.Count == 0)
                    {
                        run.Add(shifted[i]);
                    }

                    run.Add(shifted[(i + 1) % n]);
                }
                else if (run.Count > 0)
                {
                    result.Add((run, false));
                    run = new List<Vector2>();
                }
            }

            return result;
        }

        /// <summary>Nét hở → phần hở: nối hai đầu vào tường gần nhất rồi đi men tường theo phía cho diện tích NHỎ hơn (qua góc phòng nếu hai đầu ở hai tường).</summary>
        private static List<Vector2>? OpeningToWall(List<Vector2> path, List<Vector2> wall)
        {
            if (path.Count < 2 || wall.Count < 3)
            {
                return null;
            }

            List<Segment2> edges = Polyline2.Segments(wall, true);
            int n = edges.Count;
            (int Edge, double T, Vector2 At) Foot(Vector2 p)
            {
                int best = Enumerable.Range(0, n).OrderBy(i => edges[i].DistanceTo(p)).First();
                double t = Math.Max(0, Math.Min(1, edges[best].ProjectParameter(p)));
                return (best, t, edges[best].PointAt(t));
            }

            (int startEdge, double startT, Vector2 startAt) = Foot(path[0]);
            (int endEdge, double endT, Vector2 endAt) = Foot(path[path.Count - 1]);
            List<Vector2>? chosen = null;
            double smallest = double.MaxValue;
            double length = Polyline2.Segments(path, false).Sum(s => s.Length);
            foreach (bool forward in new[] { true, false })
            {
                var points = new List<Vector2>(path) { endAt };
                bool direct = startEdge == endEdge && (forward ? startT >= endT : startT <= endT);
                for (int i = endEdge, guard = 0; !direct && guard < n; guard++)
                {
                    points.Add(wall[forward ? (i + 1) % n : i]);
                    i = (i + (forward ? 1 : n - 1)) % n;
                    if (i == startEdge)
                    {
                        break;
                    }
                }

                points.Add(startAt);
                points = Polyline2.RemoveDuplicates(points, true);
                double area = Math.Abs(Polyline2.SignedArea(points));
                if (area < smallest)
                {
                    smallest = area;
                    chosen = points;
                }
            }

            // Nét nằm ngay trên mặt tường (phần phía nhỏ chỉ là một vệt) → không có phần hở. KHÔNG lấy phía còn lại: đó là cả phòng.
            return chosen != null && chosen.Count >= 3 && smallest > length * LedWallSnap ? chosen : null;
        }

        /// <summary>
        /// Cạnh chạy dọc một mặt tường (cùng chiều, sát hoặc lấn ra ngoài mặt hoàn thiện) → khoảng cách từ cạnh tới mặt đó (dương = còn hụt trong phòng); null = mép gờ.
        /// </summary>
        private static double? WallGap(Segment2 edge, List<Segment2> walls, List<Vector2> finish)
        {
            double? best = null;
            foreach (Segment2 w in walls)
            {
                if (w.Length <= 1 || edge.Direction.Dot(w.Direction) < 0.998)
                {
                    continue;
                }

                // Xét ở giữa phần cạnh nằm ngang với mặt tường này (vẽ lố qua góc phòng thì giữa cả cạnh có thể ở ngoài mặt đó).
                double a0 = (edge.Start - w.Start).Dot(w.Direction);
                double a1 = (edge.End - w.Start).Dot(w.Direction);
                double from = Math.Max(0, a0);
                double to = Math.Min(w.Length, a1);
                if (to - from < 1)
                {
                    continue;
                }

                Vector2 at = edge.PointAt(((from + to) / 2 - a0) / (a1 - a0));
                double inside = (at - w.Start).Dot(w.Direction.PerpendicularLeft());
                if (inside <= LedWallSnap && (inside >= -LedWallSnap || !PolygonClip.Contains(finish, at)) && (best is null || Math.Abs(inside) < Math.Abs(best.Value)))
                {
                    best = inside;
                }
            }

            return best;
        }

        /// <summary>Bỏ đỉnh nằm giữa hai cạnh thẳng hàng cùng chiều (nới cạnh theo từng cạnh cần góc thật).</summary>
        private static List<Vector2> Corners(List<Vector2> points)
        {
            var result = new List<Vector2>(points);
            for (int i = 0; i < result.Count && result.Count > 3;)
            {
                Vector2 before = (result[i] - result[(i - 1 + result.Count) % result.Count]).Normalized();
                Vector2 after = (result[(i + 1) % result.Count] - result[i]).Normalized();
                if (Math.Abs(before.Cross(after)) < 1e-3 && before.Dot(after) > 0)
                {
                    result.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }

            return result;
        }
    }
}
