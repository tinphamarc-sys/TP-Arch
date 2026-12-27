using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>Khúc cửa đi / lỗ tường trên mặt bằng mà len dừng lại (đoạn A → B trên đường tim tường, <see cref="Reach"/> = nửa dày tường + dư).</summary>
    public readonly struct SkirtingGap
    {
        public SkirtingGap(Vector2 a, Vector2 b, double reach)
        {
            A = a;
            B = b;
            Reach = reach;
        }

        public Vector2 A { get; }

        public Vector2 B { get; }

        /// <summary>Mặt tường cách đường tim không quá chừng này (mm) thì coi là cùng tường với khúc cửa.</summary>
        public double Reach { get; }
    }

    /// <summary>Một khúc len sau khi cắt ở cửa: đỉnh theo mặt tường, kín (đi quanh phòng không có cửa) hay hở.</summary>
    public sealed class SkirtingPiece
    {
        public SkirtingPiece(List<Vector2> points, bool closed)
        {
            Points = points;
            Closed = closed;
        }

        public List<Vector2> Points { get; }

        public bool Closed { get; }
    }

    /// <summary>
    /// Len chân tường trên mặt bằng (spec <c>docs/specs/interior/skirting.md</c> câu 2, người dùng chốt 21/12): đường len = mặt tường; đi qua cửa đi / lỗ tường thì TỰ DỪNG ở má cửa
    /// (gạt [Cắt cửa | Liền]); cửa sổ không cắt. Core, có test.
    /// </summary>
    public static class SkirtingRules
    {
        /// <summary>Cửa có bậu cao hơn chừng này (mm) là cửa sổ — len đi qua (giống <c>RoomOpening.IsWindow</c>).</summary>
        public const double DoorSill = 1;

        /// <summary>Dư ngoài nửa dày tường khi dò mặt tường cùng khúc cửa (mm) — giống <c>RoomDeployRules.Openings</c>.</summary>
        public const double ReachSlack = 30;

        /// <summary>Khúc len ngắn hơn chừng này (mm) sau khi cắt → bỏ.</summary>
        public const double MinPiece = 5;

        /// <summary>Đoạn đường len song song khúc cửa ít nhất chừng này (|cos góc|) mới bị cắt.</summary>
        internal const double ParallelMin = 0.9;

        /// <summary>Hai đầu khúc len cách nhau không quá chừng này (mm) theo phương ngang khi nối Liền.</summary>
        private const double BridgeLateral = 5;

        /// <summary>Khúc cửa đi / lỗ tường của mọi tường (bỏ cửa sổ — bậu &gt; <see cref="DoorSill"/>).</summary>
        public static List<SkirtingGap> DoorGaps(IEnumerable<Wall>? walls)
        {
            var result = new List<SkirtingGap>();
            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                if (wall?.Openings is null || wall.Openings.Count == 0)
                {
                    continue;
                }

                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                foreach (WallOpening opening in wall.Openings)
                {
                    if (opening.Width <= 0 || opening.SillHeight > DoorSill || !frame.Locate(opening.Station, out int segment, out double t))
                    {
                        continue;
                    }

                    Vector2 center = frame.PointAt(segment, t, wall.CenterOffset);
                    Vector2 dir = frame.Direction(segment);
                    result.Add(new SkirtingGap(center - (dir * (opening.Width / 2)), center + (dir * (opening.Width / 2)), (wall.Thickness / 2) + ReachSlack));
                }
            }

            return result;
        }

        /// <summary>Từng đoạn tường (đường tim + tầm mặt tường) — chỗ nào còn là mặt tường (<see cref="SkirtingDoors"/>).</summary>
        public static List<SkirtingGap> WallSpans(Wall wall)
        {
            var result = new List<SkirtingGap>();
            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count >= 2)
            {
                var frame = new WallPathFrame(path, wall.Closed);
                for (int i = 0; i < frame.Segments.Count; i++)
                {
                    result.Add(new SkirtingGap(frame.PointAt(i, 0, wall.CenterOffset), frame.PointAt(i, frame.Segments[i].Length, wall.CenterOffset), (wall.Thickness / 2) + ReachSlack));
                }
            }

            return result;
        }

        /// <summary>Ô cửa nằm ngay trên mặt tường (cửa vẽ bằng nét CAD, <see cref="DoorSwings"/> tìm thấy trên biên phòng) → khúc len dừng.</summary>
        public static List<SkirtingGap> FaceGaps(IEnumerable<Segment2>? openings) =>
            (openings ?? Enumerable.Empty<Segment2>()).Where(o => !o.IsDegenerate).Select(o => new SkirtingGap(o.Start, o.End, ReachSlack)).ToList();

        /// <summary>
        /// Cắt đường len ở các khúc cửa: mỗi đoạn song song khúc cửa, nằm trong tầm mặt tường của nó → bỏ phần chiếu của khúc cửa lên đoạn. Không chạm cửa nào → trả nguyên đường (kín vẫn kín);
        /// đường kín bị cắt → các khúc hở bắt đầu sau một khúc cửa. Khúc ngắn hơn <see cref="MinPiece"/> bỏ.
        /// </summary>
        public static List<SkirtingPiece> Cut(IReadOnlyList<Vector2> path, bool closed, IReadOnlyList<SkirtingGap>? gaps) => Cut(path, closed, seg => Holes(seg, gaps));

        /// <summary>Như trên, chỗ cắt trên từng đoạn (khoảng tham số [0, 1] đã gộp, tăng dần) do bên gọi cho.</summary>
        internal static List<SkirtingPiece> Cut(IReadOnlyList<Vector2> path, bool closed, Func<Segment2, List<(double T0, double T1)>> holesOf)
        {
            var result = new List<SkirtingPiece>();
            List<Vector2> pts = Polyline2.RemoveDuplicates(path ?? Array.Empty<Vector2>(), closed);
            if (pts.Count < 2)
            {
                return result;
            }

            closed = closed && pts.Count >= 3;
            int count = closed ? pts.Count : pts.Count - 1;
            var holes = new List<(double T0, double T1)>[count];
            bool any = false;
            for (int i = 0; i < count; i++)
            {
                holes[i] = holesOf(new Segment2(pts[i], pts[(i + 1) % pts.Count]));
                any |= holes[i].Count > 0;
            }

            if (!any)
            {
                result.Add(new SkirtingPiece(pts, closed));
                return result;
            }

            // Đi dọc đường, ghi các khúc đặc; đường kín: bắt đầu ngay sau lỗ đầu tiên, đi đủ một vòng.
            int start = 0;
            double startT = 0;
            if (closed)
            {
                start = Array.FindIndex(holes, h => h.Count > 0);
                startT = holes[start][0].T1;
            }

            var current = new List<Vector2>();
            void Flush()
            {
                if (current.Count >= 2 && Polyline2.Length(current, false) >= MinPiece)
                {
                    result.Add(new SkirtingPiece(current.ToList(), false));
                }

                current = new List<Vector2>();
            }

            for (int k = 0; k <= count; k++)
            {
                int i = closed ? (start + k) % count : k;
                if (!closed && k == count)
                {
                    break;
                }

                if (closed && k == count && i != start)
                {
                    break;
                }

                var seg = new Segment2(pts[i], pts[(i + 1) % pts.Count]);
                double from = 0, to = 1;
                if (closed && k == 0)
                {
                    from = startT;
                }

                if (closed && k == count)
                {
                    to = holes[start][0].T0; // vòng về lỗ đầu tiên
                }

                double t = from;
                foreach ((double t0, double t1) in holes[i])
                {
                    if (t1 <= t || t0 >= to)
                    {
                        continue;
                    }

                    if (t0 > t)
                    {
                        Add(current, seg.PointAt(t));
                        Add(current, seg.PointAt(t0));
                    }

                    Flush();
                    t = Math.Max(t, t1);
                }

                if (to > t)
                {
                    Add(current, seg.PointAt(t));
                    Add(current, seg.PointAt(to));
                }
            }

            Flush();
            return result;
        }

        /// <summary>
        /// Gạt Liền trên các khúc len đang chọn: nối hai đầu khúc thẳng hàng cách nhau không quá <paramref name="maxGap"/> (khúc cửa đã cắt) thành một; nối về chính nó → kín.
        /// </summary>
        public static List<SkirtingPiece> Bridge(IEnumerable<SkirtingPiece>? pieces, double maxGap)
        {
            var open = new List<List<Vector2>>();
            var result = new List<SkirtingPiece>();
            foreach (SkirtingPiece piece in pieces ?? Enumerable.Empty<SkirtingPiece>())
            {
                if (piece.Closed || piece.Points.Count < 2)
                {
                    result.Add(piece);
                }
                else
                {
                    open.Add(piece.Points.ToList());
                }
            }

            bool joined = true;
            while (joined)
            {
                joined = false;
                for (int i = 0; i < open.Count && !joined; i++)
                {
                    for (int j = 0; j < open.Count && !joined; j++)
                    {
                        if (i == j)
                        {
                            continue;
                        }

                        foreach ((bool revA, bool revB) in new[] { (false, false), (false, true), (true, false) })
                        {
                            List<Vector2> first = revA ? Enumerable.Reverse(open[i]).ToList() : open[i];
                            List<Vector2> next = revB ? Enumerable.Reverse(open[j]).ToList() : open[j];
                            if (Aligned(first, next, maxGap))
                            {
                                var merged = first.Concat(next).ToList();
                                open[Math.Min(i, j)] = merged;
                                open.RemoveAt(Math.Max(i, j));
                                joined = true;
                                break;
                            }
                        }
                    }
                }
            }

            foreach (List<Vector2> pts in open)
            {
                // Hai đầu của cùng một khúc thẳng hàng (khúc cửa duy nhất trên đường kín) → kín.
                bool loop = pts.Count >= 3 && ((pts[0] - pts[pts.Count - 1]).Length < Tolerance.Length || Aligned(pts, pts, maxGap));
                List<Vector2> clean = Polyline2.RemoveDuplicates(Straighten(pts, loop), loop);
                result.Add(new SkirtingPiece(clean, loop && clean.Count >= 3));
            }

            return result;
        }

        /// <summary>Cuối <paramref name="a"/> nối được vào đầu <paramref name="b"/>: khe ≤ <paramref name="maxGap"/>, thẳng hàng với đoạn cuối của a và đoạn đầu của b.</summary>
        private static bool Aligned(List<Vector2> a, List<Vector2> b, double maxGap)
        {
            Vector2 end = a[a.Count - 1], begin = b[0];
            double gap = (begin - end).Length;
            if (gap > maxGap)
            {
                return false;
            }

            if (gap < Tolerance.Length)
            {
                return true;
            }

            Vector2 dirA = (end - a[a.Count - 2]).Normalized(), dirB = (b[1] - begin).Normalized();
            Vector2 across = begin - end;
            return across.Dot(dirA) > 0 && Math.Abs(dirA.Cross(across)) <= BridgeLateral && dirA.Dot(dirB) > ParallelMin;
        }

        /// <summary>Bỏ đỉnh nằm giữa đoạn thẳng (chỗ khúc cửa vừa nối) — đường len gọn như vẽ một lần. <paramref name="only"/> = chỉ xét các đỉnh này.</summary>
        internal static List<Vector2> Straighten(List<Vector2> pts, bool closed, Func<Vector2, bool>? only = null)
        {
            var result = new List<Vector2>();
            int n = pts.Count;
            for (int i = 0; i < n; i++)
            {
                bool ends = !closed && (i == 0 || i == n - 1);
                if (!ends && only?.Invoke(pts[i]) != false)
                {
                    Vector2 prev = pts[(i - 1 + n) % n], next = pts[(i + 1) % n];
                    Vector2 d1 = pts[i] - prev, d2 = next - pts[i];
                    if (d1.Length > Tolerance.Length && d2.Length > Tolerance.Length && Math.Abs(d1.Normalized().Cross(d2.Normalized())) < 1e-6 && d1.Dot(d2) > 0)
                    {
                        continue;
                    }
                }

                result.Add(pts[i]);
            }

            return result;
        }

        /// <summary>Khoảng tham số [0, 1] trên đoạn bị khúc cửa che (đã gộp, tăng dần).</summary>
        internal static List<(double T0, double T1)> Holes(Segment2 seg, IReadOnlyList<SkirtingGap>? gaps)
        {
            var spans = new List<(double, double)>();
            if (seg.IsDegenerate || gaps is null)
            {
                return spans;
            }

            Vector2 dir = seg.Direction;
            foreach (SkirtingGap gap in gaps)
            {
                Vector2 g = gap.B - gap.A;
                if (g.Length < Tolerance.Length || Math.Abs(g.Normalized().Dot(dir)) < ParallelMin)
                {
                    continue;
                }

                Vector2 mid = (gap.A + gap.B) * 0.5;
                if (Math.Abs(dir.Cross(mid - seg.Start)) > gap.Reach)
                {
                    continue; // khúc cửa ở tường khác
                }

                double ta = seg.ProjectParameter(gap.A), tb = seg.ProjectParameter(gap.B);
                double t0 = Math.Max(0, Math.Min(ta, tb)), t1 = Math.Min(1, Math.Max(ta, tb));
                if ((t1 - t0) * seg.Length > Tolerance.Length)
                {
                    spans.Add((t0, t1));
                }
            }

            return Merge(spans);
        }

        /// <summary>Gộp các khoảng chồng / chạm nhau, tăng dần.</summary>
        internal static List<(double T0, double T1)> Merge(IEnumerable<(double T0, double T1)> spans)
        {
            var merged = new List<(double T0, double T1)>();
            foreach ((double t0, double t1) in spans.OrderBy(s => s.T0))
            {
                int last = merged.Count - 1;
                if (last >= 0 && t0 <= merged[last].T1)
                {
                    merged[last] = (merged[last].T0, Math.Max(merged[last].T1, t1));
                }
                else
                {
                    merged.Add((t0, t1));
                }
            }

            return merged;
        }

        private static void Add(List<Vector2> points, Vector2 p)
        {
            if (points.Count == 0 || (points[points.Count - 1] - p).Length > Tolerance.Length)
            {
                points.Add(p);
            }
        }
    }
}
