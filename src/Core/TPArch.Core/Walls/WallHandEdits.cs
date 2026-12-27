using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một cạnh của nét đang xét: từ <see cref="From"/> tới đầu cạnh kế; <see cref="Gap"/> = chỗ hở, không có nét.</summary>
    public readonly struct HandStep
    {
        public HandStep(Vector2 from, double bulge = 0, bool gap = false)
        {
            From = from;
            Bulge = bulge;
            Gap = gap;
        }

        public Vector2 From { get; }

        public double Bulge { get; }

        public bool Gap { get; }

        internal bool Straight => !Gap && Math.Abs(Bulge) <= WallPath.StraightBulge;
    }

    /// <summary>Một khúc nét người dùng sửa tay: cùng điểm đầu, điểm cuối, hình tool đã vẽ và hình người dùng để lại.</summary>
    public sealed class HandEdit
    {
        public HandEdit(IReadOnlyList<HandStep> was, IReadOnlyList<HandStep> now, Vector2 end)
        {
            Was = was;
            Now = now;
            End = end;
        }

        /// <summary>Các cạnh tool đã vẽ ở khúc này (rỗng = thêm hẳn một mỏm tại một điểm).</summary>
        public IReadOnlyList<HandStep> Was { get; }

        /// <summary>Các cạnh người dùng để lại (rỗng = cắt phăng về một điểm).</summary>
        public IReadOnlyList<HandStep> Now { get; }

        public Vector2 End { get; }

        public Vector2 Start => Was.Count > 0 ? Was[0].From : Now.Count > 0 ? Now[0].From : End;

        /// <summary>Có chỗ hở (BREAK, TRIM, PEDIT › Open).</summary>
        public bool HasGap => Now.Any(s => s.Gap);
    }

    /// <summary>Hình thật phải vẽ cho một vòng vùng gộp: hình tool định vẽ, thay các khúc người dùng đã sửa tay.</summary>
    public sealed class HandDrawn
    {
        public HandDrawn(List<BulgePoint> points, bool closed)
        {
            Points = points;
            Closed = closed;
        }

        public List<BulgePoint> Points { get; private set; }

        public bool Closed { get; }

        /// <summary>Nét kín bắt đầu ở đỉnh gần <paramref name="at"/> nhất (đỉnh đầu của nét đang có: dim bám góc nhớ số thứ tự đỉnh).</summary>
        public HandDrawn StartAt(Vector2 at)
        {
            if (Closed && Points.Count > 1)
            {
                int first = Enumerable.Range(0, Points.Count).OrderBy(i => Points[i].Point.DistanceTo(at)).First();
                Points = Points.Skip(first).Concat(Points.Take(first)).ToList();
            }

            return this;
        }
    }

    /// <summary>
    /// Nét tường sửa tay (ADR-0021, AGENTS mục 29 / 37: "hình bạn sửa giữ đến khi chính tường đó đổi"). Một vùng gộp là cả nhà: thêm một cửa ở đầu này là cả vùng phải vẽ lại, nên phải biết
    /// khúc nét nào người dùng đã sửa (<see cref="Find"/>: hình tool vẽ lần trước so với nét đang có) để đặt lại đúng khúc đó vào hình mới (<see cref="Merge"/>). Khúc nào tool định vẽ khác lần
    /// trước (chính tường đó đổi) thì vẽ theo tường. Thuần — test <c>WallHandEditsTests</c>.
    /// </summary>
    public static class WallHandEdits
    {
        /// <summary>Đỉnh lệch không quá mức này (mm) → cùng một điểm.</summary>
        private const double Same = 0.05;

        private const double SameBulge = 1e-4;

        /// <summary>
        /// Các khúc nét <paramref name="now"/> khác hình tool đã vẽ <paramref name="was"/>. Rỗng = không khác. null = khác hẳn, không còn cạnh nào nguyên để dò (cả nét là của người dùng).
        /// </summary>
        /// <param name="closed">Nét đang có là nét kín.</param>
        public static List<HandEdit>? Find(WallRegionLoop was, IReadOnlyList<BulgePoint> now, bool closed)
        {
            if (was is null)
            {
                throw new ArgumentNullException(nameof(was));
            }

            List<HandStep> before = Plain(Ring(was));
            List<HandStep> after = Plain(Ring(now ?? Array.Empty<BulgePoint>(), closed));
            if (before.Count < 2 || after.Count < 2)
            {
                return null;
            }

            List<(int Was, int Now)> kept = Intact(before, after);
            List<HandStep> reversed = Reversed(after);
            List<(int Was, int Now)> turned = Intact(before, reversed);
            if (turned.Count > kept.Count)
            {
                (kept, after) = (turned, reversed); // nét đi ngược chiều (PEDIT › Reverse, JOIN)
            }

            if (kept.Count == 0)
            {
                return null;
            }

            var edits = new List<HandEdit>();
            for (int k = 0; k < kept.Count; k++)
            {
                (int Was, int Now) from = kept[k], to = kept[(k + 1) % kept.Count];
                List<HandStep> old = Between(before, from.Was, to.Was, kept.Count == 1), fresh = Between(after, from.Now, to.Now, kept.Count == 1);
                if (Trim(old, fresh, before[to.Was].From) is HandEdit edit)
                {
                    edits.Add(edit);
                }
            }

            return edits;
        }

        /// <summary>
        /// Hình phải vẽ cho từng vòng tool định vẽ <paramref name="wanted"/>, giữ các khúc sửa tay <paramref name="edits"/>; null = vòng đó không có khúc nào → vẽ như thường. Khúc sửa tay nằm ở
        /// vòng nào cũng được (thêm cửa: nét ngoài và nét trong nhập một). Tool định vẽ khác ở đúng khúc đó → bỏ khúc sửa tay.
        /// </summary>
        public static HandDrawn?[] Merge(IReadOnlyList<WallRegionLoop> wanted, IReadOnlyList<HandEdit> edits)
        {
            var result = new HandDrawn?[wanted?.Count ?? 0];
            if (wanted is null || edits is null || edits.Count == 0)
            {
                return result;
            }

            List<List<HandStep>> rings = wanted.Select(Ring).ToList();
            var placed = wanted.Select(_ => new List<(Spot From, Spot To, HandEdit Edit)>()).ToList();
            foreach (HandEdit edit in edits)
            {
                for (int i = 0; i < rings.Count; i++)
                {
                    if (Locate(rings[i], edit) is (Spot, Spot) place)
                    {
                        placed[i].Add((place.From, place.To, edit));
                        break;
                    }
                }
            }

            for (int i = 0; i < rings.Count; i++)
            {
                if (placed[i].Count > 0)
                {
                    result[i] = Assemble(rings[i], placed[i]);
                }
            }

            return result;
        }

        /// <summary>Hai hình là một (đỉnh thẳng hàng thêm / bớt, đổi đỉnh đầu, đi ngược chiều không tính): không phải đụng tới nét đang có.</summary>
        public static bool SameFigure(IReadOnlyList<BulgePoint> a, bool closedA, IReadOnlyList<BulgePoint> b, bool closedB)
        {
            List<HandStep> first = Plain(Ring(a ?? Array.Empty<BulgePoint>(), closedA)), second = Plain(Ring(b ?? Array.Empty<BulgePoint>(), closedB));
            if (first.Count != second.Count || first.Count < 2)
            {
                return false;
            }

            return Intact(first, second).Count == first.Count || Intact(first, Reversed(second)).Count == first.Count;
        }

        /// <summary>Hai lần tool định vẽ một vòng ra cùng một hình.</summary>
        public static bool SameFigure(WallRegionLoop a, WallRegionLoop b) =>
            a != null && b != null && a.Open == b.Open && SameFigure(Shown(a), !a.Open, Shown(b), !b.Open);

        /// <summary>Đỉnh thứ i sau khi sửa hình vẫn đúng chỗ cũ (dim bám đỉnh nhớ số thứ tự).</summary>
        public static bool[] SamePlaces(IReadOnlyList<BulgePoint> before, IReadOnlyList<BulgePoint> after) =>
            before.Select((v, i) => i < after.Count && (i > 0 || before.Count == after.Count) && after[i].Point.DistanceTo(v.Point) <= Same).ToArray();

        /// <summary>Đỉnh + cung đúng như polyline tool vẽ ra cho vòng này.</summary>
        public static List<BulgePoint> Shown(WallRegionLoop loop)
        {
            WallRegionLoop drawn = WallRegionEdits.Drawn(loop, out List<double> bulges);
            return drawn.Points.Select((p, i) => new BulgePoint(p, bulges[i])).ToList();
        }

        // ---------- Nét → các cạnh nối vòng (nét hở: cạnh cuối là chỗ hở) ----------

        private static List<HandStep> Ring(WallRegionLoop loop) => Ring(Shown(loop), !loop.Open);

        private static List<HandStep> Ring(IReadOnlyList<BulgePoint> points, bool closed)
        {
            var ring = new List<HandStep>();
            for (int i = 0; i < points.Count; i++)
            {
                bool last = i == points.Count - 1;
                if (!last && points[i].Point.DistanceTo(points[i + 1].Point) <= Same)
                {
                    continue; // hai đỉnh chồng nhau
                }

                ring.Add(new HandStep(points[i].Point, last && !closed ? 0 : points[i].Bulge, last && !closed));
            }

            if (ring.Count > 1 && ring[ring.Count - 1].From.DistanceTo(ring[0].From) <= Same)
            {
                ring.RemoveAt(ring.Count - 1); // vẽ lặp đỉnh đầu: thật ra là nét kín
            }

            return ring;
        }

        private static List<HandStep> Reversed(List<HandStep> ring)
        {
            int n = ring.Count;
            return Enumerable.Range(0, n).Select(k =>
            {
                HandStep edge = ring[((n - 1 - k) % n + n) % n];
                return new HandStep(ring[(n - k) % n].From, -edge.Bulge, edge.Gap);
            }).ToList();
        }

        /// <summary>Bỏ đỉnh thẳng hàng.</summary>
        private static List<HandStep> Plain(List<HandStep> ring)
        {
            List<HandStep> left = ring.ToList();
            for (int i = 0; i < left.Count && left.Count > 2; i++)
            {
                HandStep previous = left[(i - 1 + left.Count) % left.Count], at = left[i];
                Vector2 next = left[(i + 1) % left.Count].From;
                if (previous.Straight && at.Straight && (next - at.From).Dot(at.From - previous.From) > 0 && new Segment2(previous.From, next).DistanceTo(at.From) <= Same)
                {
                    left.RemoveAt(i);
                    i = Math.Max(-1, i - 2);
                }
            }

            return left;
        }

        /// <summary>Các cặp cạnh còn nguyên (cùng hai đầu, cùng cung), đúng thứ tự quanh vòng.</summary>
        private static List<(int Was, int Now)> Intact(List<HandStep> was, List<HandStep> now)
        {
            var pairs = new List<(int Was, int Now)>();
            for (int i = 0; i < was.Count; i++)
            {
                for (int j = 0; j < now.Count; j++)
                {
                    if (was[i].Gap == now[j].Gap && Math.Abs(was[i].Bulge - now[j].Bulge) <= SameBulge && was[i].From.DistanceTo(now[j].From) <= Same
                        && was[(i + 1) % was.Count].From.DistanceTo(now[(j + 1) % now.Count].From) <= Same)
                    {
                        pairs.Add((i, j));
                        break;
                    }
                }
            }

            // Quanh vòng chỉ được đi tới: cạnh nhảy lùi (hình tự cắt lạ) thì bỏ.
            int turns = 0;
            for (int k = 0; k < pairs.Count; k++)
            {
                turns += pairs[(k + 1) % pairs.Count].Now <= pairs[k].Now ? 1 : 0;
            }

            return pairs.Count > 0 && turns > 1 ? new List<(int, int)>() : pairs;
        }

        /// <summary>Các cạnh nằm giữa cạnh <paramref name="from"/> và cạnh <paramref name="to"/> (đi tới, vòng qua đỉnh đầu).</summary>
        private static List<HandStep> Between(List<HandStep> ring, int from, int to, bool around)
        {
            var steps = new List<HandStep>();
            for (int k = (from + 1) % ring.Count; (around ? steps.Count < ring.Count - 1 : k != to) && steps.Count < ring.Count; k = (k + 1) % ring.Count)
            {
                steps.Add(ring[k]);
            }

            return steps;
        }

        // ---------- Thu khúc sửa tay về đúng chỗ khác nhau ----------

        private static HandEdit? Trim(List<HandStep> was, List<HandStep> now, Vector2 end)
        {
            if (was.Count == 0 && now.Count == 0)
            {
                return null;
            }

            TrimStart(was, now, end);
            List<HandStep> wasBack = Back(was, end, out Vector2 start), nowBack = Back(now, end, out Vector2 startNow);
            if (was.Count == 0)
            {
                start = startNow;
            }

            TrimStart(wasBack, nowBack, start);
            Vector2 last = wasBack.Count > 0 ? wasBack[0].From : nowBack.Count > 0 ? nowBack[0].From : end;
            was = Back(wasBack, start, out _);
            now = Back(nowBack, start, out _);
            return was.Count == 0 && now.Count == 0 ? null : new HandEdit(was, now, last);
        }

        /// <summary>Bỏ phần đầu hai khúc nằm chồng nhau: cắt hở giữa một cạnh dài thì khúc sửa tay chỉ là chỗ hở, không phải cả cạnh.</summary>
        private static void TrimStart(List<HandStep> was, List<HandStep> now, Vector2 end)
        {
            while (was.Count > 0 && now.Count > 0)
            {
                HandStep a = was[0], b = now[0];
                Vector2 toA = was.Count > 1 ? was[1].From : end, toB = now.Count > 1 ? now[1].From : end;
                bool together = toA.DistanceTo(toB) <= Same;
                if (a.Gap != b.Gap || !a.Straight || !b.Straight)
                {
                    if (a.Gap != b.Gap || !together || Math.Abs(a.Bulge - b.Bulge) > SameBulge)
                    {
                        return;
                    }

                    was.RemoveAt(0);
                    now.RemoveAt(0);
                    continue;
                }

                Vector2 u = toA - a.From, v = toB - b.From;
                bool shorter = u.Length <= v.Length;
                if (u.Dot(v) <= 0 || (shorter ? new Segment2(b.From, toB).DistanceTo(toA) : new Segment2(a.From, toA).DistanceTo(toB)) > Same)
                {
                    return;
                }

                was.RemoveAt(0);
                now.RemoveAt(0);
                if (!together && shorter)
                {
                    now.Insert(0, new HandStep(toA));
                }
                else if (!together)
                {
                    was.Insert(0, new HandStep(toB));
                }
            }
        }

        /// <summary>Khúc đi ngược chiều; <paramref name="start"/> = điểm đầu của khúc xuôi.</summary>
        private static List<HandStep> Back(List<HandStep> steps, Vector2 end, out Vector2 start)
        {
            start = steps.Count > 0 ? steps[0].From : end;
            var back = new List<HandStep>();
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                back.Add(new HandStep(i + 1 < steps.Count ? steps[i + 1].From : end, -steps[i].Bulge, steps[i].Gap));
            }

            return back;
        }

        // ---------- Đặt khúc sửa tay vào hình mới ----------

        /// <summary>Một chỗ trên vòng: cạnh thứ mấy, cách đầu cạnh bao xa (mm; đúng đỉnh = 0).</summary>
        private readonly struct Spot
        {
            public Spot(int edge, double along, Vector2 point)
            {
                Edge = edge;
                Along = along;
                Point = point;
            }

            public int Edge { get; }

            public double Along { get; }

            public Vector2 Point { get; }
        }

        /// <summary>Khúc <paramref name="edit"/> nằm ở đâu trên vòng tool định vẽ (hình khúc đó phải y như lần trước); null = không còn.</summary>
        private static (Spot From, Spot To)? Locate(List<HandStep> ring, HandEdit edit)
        {
            for (int i = 0; i < ring.Count; i++)
            {
                if (At(ring, i, edit.Start) is Spot from && Walk(ring, from, edit) is Spot to)
                {
                    return (from, to);
                }
            }

            return null;
        }

        /// <summary>Điểm <paramref name="point"/> trên cạnh <paramref name="edge"/> (không kể đầu cuối của cạnh — đó là đầu cạnh sau).</summary>
        private static Spot? At(List<HandStep> ring, int edge, Vector2 point)
        {
            Vector2 start = ring[edge].From, end = ring[(edge + 1) % ring.Count].From;
            if (start.DistanceTo(point) <= Same)
            {
                return new Spot(edge, 0, start);
            }

            if (!ring[edge].Straight || end.DistanceTo(point) <= Same || new Segment2(start, end).DistanceTo(point) > Same)
            {
                return null;
            }

            return new Spot(edge, (point - start).Dot((end - start).Normalized()), point);
        }

        private static Spot? Walk(List<HandStep> ring, Spot from, HandEdit edit)
        {
            Spot at = from;
            int passed = 0;
            for (int k = 0; k < edit.Was.Count; k++)
            {
                HandStep step = edit.Was[k];
                Vector2 target = k + 1 < edit.Was.Count ? edit.Was[k + 1].From : edit.End;
                while (at.Point.DistanceTo(target) > Same)
                {
                    HandStep edge = ring[at.Edge];
                    Vector2 end = ring[(at.Edge + 1) % ring.Count].From;
                    if (edge.Gap != step.Gap || passed > ring.Count)
                    {
                        return null;
                    }

                    if (!edge.Straight || !step.Straight)
                    {
                        if (at.Along > 0 || Math.Abs(edge.Bulge - step.Bulge) > SameBulge || end.DistanceTo(target) > Same)
                        {
                            return null;
                        }

                        at = new Spot((at.Edge + 1) % ring.Count, 0, end);
                        passed++;
                        continue;
                    }

                    Vector2 left = end - at.Point, way = target - at.Point;
                    if (left.Dot(way) <= 0)
                    {
                        return null;
                    }

                    if (left.Length > way.Length + Same)
                    {
                        if (new Segment2(at.Point, end).DistanceTo(target) > Same)
                        {
                            return null;
                        }

                        at = new Spot(at.Edge, at.Along + way.Length, target);
                        continue;
                    }

                    if (new Segment2(at.Point, target).DistanceTo(end) > Same)
                    {
                        return null; // hình mới rẽ chỗ khác
                    }

                    at = new Spot((at.Edge + 1) % ring.Count, 0, end);
                    passed++;
                }
            }

            return at;
        }

        /// <summary>Vòng mới, các khúc sửa tay thay vào chỗ của nó. Chồng nhau → giữ khúc trước; quá một chỗ hở → chỉ giữ chỗ hở đầu (một nét chỉ hở được một chỗ).</summary>
        private static HandDrawn? Assemble(List<HandStep> ring, List<(Spot From, Spot To, HandEdit Edit)> places)
        {
            var use = new List<(Spot From, Spot To, HandEdit Edit)>();
            double end = double.MinValue, limit = double.MaxValue;
            bool gap = false;
            int own = ring.Count(s => s.Gap);
            foreach ((Spot From, Spot To, HandEdit Edit) place in places.OrderBy(p => Order(ring, p.From)))
            {
                double from = Order(ring, place.From), to = Order(ring, place.To);
                to += to < from || (to == from && place.Edit.Was.Count > 0) ? ring.Count : 0;
                int gaps = own - place.Edit.Was.Count(s => s.Gap) + place.Edit.Now.Count(s => s.Gap);
                if (from < end || to > limit || gaps > 1 || (gap && place.Edit.HasGap))
                {
                    continue;
                }

                limit = use.Count == 0 ? from + ring.Count : limit;
                end = to;
                gap |= place.Edit.HasGap;
                use.Add(place);
            }

            if (use.Count == 0)
            {
                return null;
            }

            var steps = new List<HandStep>();
            for (int k = 0; k < use.Count; k++)
            {
                steps.AddRange(use[k].Edit.Now);
                Spot from = use[k].To, to = use[(k + 1) % use.Count].From;
                steps.Add(new HandStep(from.Point, ring[from.Edge].Bulge, ring[from.Edge].Gap));
                bool around = Order(ring, to) <= Order(ring, from) && !(use.Count > 1 && from.Edge == to.Edge && Math.Abs(from.Along - to.Along) <= 1e-9);
                for (int edge = from.Edge; edge != to.Edge || around;)
                {
                    around = false;
                    edge = (edge + 1) % ring.Count;
                    steps.Add(ring[edge]);
                }
            }

            // Điểm đứng yên (khúc bắt đầu đúng đỉnh) để lại cạnh dài 0.
            for (int i = 0; i < steps.Count && steps.Count > 2; i++)
            {
                if (steps[i].From.DistanceTo(steps[(i + 1) % steps.Count].From) <= Same)
                {
                    steps.RemoveAt(i);
                    i--;
                }
            }

            int open = steps.FindIndex(s => s.Gap);
            if (steps.Count < 2 || steps.Count(s => s.Gap) > 1)
            {
                return null;
            }

            List<HandStep> ordered = open < 0 ? steps : steps.Skip(open + 1).Concat(steps.Take(open + 1)).ToList(); // nét hở bắt đầu ngay sau chỗ hở
            return new HandDrawn(ordered.Select(s => new BulgePoint(s.From, s.Gap ? 0 : s.Bulge)).ToList(), open < 0);
        }

        private static double Order(List<HandStep> ring, Spot spot) =>
            spot.Edge + (spot.Along / Math.Max(spot.Along + 1, ring[spot.Edge].From.DistanceTo(ring[(spot.Edge + 1) % ring.Count].From) + 1));
    }
}
