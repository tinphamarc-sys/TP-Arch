using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Vẽ lại vùng gộp mà DÙNG LẠI nét đang có trên bản vẽ thay vì xóa đi vẽ nét khác (AGENTS mục 29, 33, 37 — 25/12): vùng mới lấy nét của vùng cũ chung nhiều mặt tường nhất, vòng mới bắt
    /// đầu ở đúng góc vòng cũ bắt đầu → màu / layer / kiểu nét người dùng đổi, dim bám góc tường, GROUP, lựa chọn Previous không mất. Thuần — test <c>WallRegionReuseTests</c>.
    /// </summary>
    public static class WallRegionReuse
    {
        /// <summary>Đỉnh lệch không quá mức này (mm) → cùng một hình.</summary>
        public const double Tolerance = 0.01;

        private const double BulgeTolerance = 1e-6;

        /// <summary>
        /// Vòng <paramref name="fresh"/> bắt đầu ở đúng góc mà vòng <paramref name="like"/> bắt đầu (giao của cùng hai mặt tường; nhiều góc như thế → gần <paramref name="start"/> nhất, mặc
        /// định đỉnh đầu của <paramref name="like"/>). Nét hở giữ nguyên.
        /// </summary>
        public static WallRegionLoop Align(WallRegionLoop fresh, WallRegionLoop like, Vector2? start = null)
        {
            if (fresh.Open || like.Open || fresh.Points.Count < 2 || like.Points.Count == 0)
            {
                return fresh;
            }

            Vector2 at = start ?? like.Points[0];
            string before = SourceAt(like, like.Points.Count - 1);
            string after = SourceAt(like, 0);
            int index = Nearest(fresh, at, k => SourceAt(fresh, k - 1) == before && SourceAt(fresh, k) == after);
            return Rotated(fresh, Steadiest(fresh, like, at - like.Points[0], index >= 0 ? index : Nearest(fresh, at, _ => true)));
        }

        /// <summary>
        /// Đỉnh đầu để nhiều góc tường nhất giữ nguyên SỐ THỨ TỰ như vòng cũ (dim bám góc nhớ số thứ tự — <see cref="SameCorners"/>): ưu tiên góc còn nguyên chỗ, rồi góc của cùng hai mặt tường;
        /// không hơn <paramref name="start"/> → chính nó.
        /// </summary>
        /// <param name="moved">Nét trên bản vẽ đã được dời khỏi vòng <paramref name="like"/> bao xa.</param>
        private static int Steadiest(WallRegionLoop fresh, WallRegionLoop like, Vector2 moved, int start)
        {
            int n = fresh.Points.Count, shared = Math.Min(n, like.Points.Count);
            (int Still, int Same) Score(int turn)
            {
                int still = 0, same = 0;
                for (int i = 0; i < shared; i++)
                {
                    if (SameCorner(like, i, fresh, turn + i))
                    {
                        same++;
                        still += (like.Points[i] + moved).DistanceTo(fresh.Points[(turn + i) % n]) <= Tolerance ? 1 : 0;
                    }
                }

                return (still, same);
            }

            (int Still, int Same) best = Score(start);
            for (int turn = 0; turn < n && best.Still < shared; turn++)
            {
                (int Still, int Same) score = turn == start ? best : Score(turn);
                if (score.Still > best.Still || (score.Still == best.Still && score.Same > best.Same))
                {
                    (best, start) = (score, turn);
                }
            }

            return start;
        }

        private static bool SameCorner(WallRegionLoop a, int i, WallRegionLoop b, int j) => SourceAt(a, i - 1) == SourceAt(b, j - 1) && SourceAt(a, i) == SourceAt(b, j);

        /// <summary>
        /// Nét đang có các đỉnh <paramref name="current"/> (tool vẽ theo <paramref name="before"/>; null = không rõ) sắp được sửa thành <paramref name="after"/>: đỉnh thứ i còn là góc tường đó
        /// không. Dim người dùng bám nét nhớ số thứ tự đỉnh — đỉnh nào đổi số thì dim bám nó phải thôi liên kết, nếu không dim nhảy sang góc khác.
        /// </summary>
        public static bool[] SameCorners(IReadOnlyList<Vector2> current, WallRegionLoop? before, WallRegionLoop after)
        {
            WallRegionLoop now = WallRegionEdits.Drawn(after, out _);
            WallRegionLoop? old = before is null ? null : WallRegionEdits.Drawn(before, out _);
            int n = current?.Count ?? 0, m = now.Points.Count;
            bool named = old != null && old.Points.Count == n;
            var result = new bool[n];
            for (int i = 0; i < Math.Min(n, m); i++)
            {
                double moved = now.Points[i].DistanceTo(current![i]);
                if (i == 0 && n != m && !now.Open)
                {
                    continue; // cạnh tới đỉnh đầu là cạnh cuối cùng: số đỉnh đổi thì số thứ tự cạnh đó đổi
                }

                result[i] = moved <= Tolerance || (named
                    && SameCorner(old!, i, now, i) && !Enumerable.Range(0, m).Any(k => SameCorner(old!, i, now, k) && now.Points[k].DistanceTo(current[i]) < moved - Tolerance)); // hai má cửa cùng tên: góc gần hơn mới là nó
            }

            return result;
        }

        /// <summary>Cả vùng: vòng thứ i theo vòng cũ thứ i (<see cref="Align(WallRegionLoop, WallRegionLoop, Vector2?)"/>).</summary>
        public static WallRegion Align(WallRegion fresh, IReadOnlyList<WallRegionLoop> like) =>
            new WallRegion(fresh.Key, fresh.Loops.Select((loop, i) => i < like.Count ? Align(loop, like[i]) : loop).ToList());

        /// <summary>
        /// Nét <paramref name="current"/> trên bản vẽ đã đúng hình vòng <paramref name="loop"/> → vòng đó, bắt đầu ở đỉnh đầu của nét; <paramref name="reversed"/> = nét đi ngược chiều (vừa
        /// MIRROR). Khác hình → null.
        /// </summary>
        public static WallRegionLoop? Fit(WallRegionLoop loop, IReadOnlyList<BulgePoint> current, bool closed, out bool reversed)
        {
            reversed = false;
            int n = current?.Count ?? 0;
            if (n < 2 || closed == loop.Open || loop.Points.Count < n)
            {
                return null;
            }

            int start = closed ? Nearest(loop, current![0].Point, _ => true) : 0;
            if (loop.Points[start].DistanceTo(current![0].Point) > Tolerance && (closed || loop.Points[start].DistanceTo(current[n - 1].Point) > Tolerance))
            {
                return null; // phần lớn nét khác: dừng ở đây, khỏi gom cung
            }

            WallRegionLoop turned = Rotated(loop, start);
            WallRegionLoop drawn = WallRegionEdits.Drawn(turned, out List<double> bulges);
            if (drawn.Points.Count != n)
            {
                return null;
            }

            int edges = closed ? n : n - 1;
            bool Same(Func<int, int> vertex, Func<int, int> edge, double sign) =>
                Enumerable.Range(0, n).All(i => drawn.Points[i].DistanceTo(current![vertex(i)].Point) <= Tolerance)
                && Enumerable.Range(0, edges).All(i => Math.Abs(bulges[i] - (sign * current![edge(i)].Bulge)) <= BulgeTolerance);
            if (Same(i => i, i => i, 1))
            {
                return turned;
            }

            reversed = closed
                ? Same(i => (n - i) % n, i => n - 1 - i, -1)
                : Same(i => n - 1 - i, i => n - 2 - i, -1);
            return reversed ? turned : null;
        }

        /// <summary>
        /// Vùng mới dùng lại nét của vùng cũ nào: cùng loại (thân / lớp trát), chung nhiều mặt tường nhất; ngang nhau → trùng nét nhiều nhất, rồi gần nhất. Không chung mặt nào (tường vừa
        /// tách từng đoạn: mã tường đổi mà nét vẫn ở đó) → vùng cũ có biên ngoài gần như y hệt. Mỗi vùng cũ chỉ cho MỘT vùng mới (<c>Owner</c>); vùng mới còn lại (tường vừa bị chia) vẽ nét
        /// mới theo kiểu nét của vùng cũ nó tách ra (<c>Like</c>). −1 = không có.
        /// </summary>
        public static List<(int Owner, int Like)> Match(IReadOnlyList<WallRegion> fresh, IReadOnlyList<WallRegionData> old)
        {
            var faces = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var walls = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            for (int j = 0; j < old.Count; j++)
            {
                string kind = Kind(old[j].Key);
                foreach (string face in Sources(old[j].Loops.Select(l => (IEnumerable<string>?)l.Sources)))
                {
                    Note(faces, kind + face, j);
                }

                foreach (string wall in old[j].WallIds.Distinct())
                {
                    Note(walls, kind + wall, j);
                }
            }

            List<Vector2> middles = old.Select(o => o.Loops.Count > 0 ? Middle(o.Loops[0].ToLoop().Points) : Vector2.Zero).ToList();
            List<(WallRegionLoop? Loop, double Length)> outers = old.Select(o => o.Loops.Count > 0 ? o.Loops[0].ToLoop() : null).Select(l => (l, l is null ? 0 : Length(l))).ToList();
            const double Alike = 0.6; // tường khác áp vào tường này chung nhiều nhất một mặt: dưới nửa vòng
            var pairs = new List<(int Fresh, int Old, int Shared, double Covered, double Distance)>();
            for (int i = 0; i < fresh.Count; i++)
            {
                string kind = Kind(fresh[i].Key);
                Dictionary<int, int> shared = Count(faces, Sources(fresh[i].Loops.Select(l => (IEnumerable<string>?)l.Sources)).Select(s => kind + s));
                if (shared.Count == 0)
                {
                    shared = Count(walls, fresh[i].WallIds.Select(w => kind + w));
                }

                Vector2 middle = Middle(fresh[i].Outer.Points);
                double length = Length(fresh[i].Outer);
                for (int j = 0; j < old.Count; j++)
                {
                    if (!(outers[j].Loop is WallRegionLoop outer) || Kind(old[j].Key) != kind)
                    {
                        continue;
                    }

                    double covered = Covered(outer, fresh[i].Outer);
                    if (shared.TryGetValue(j, out int common) || (shared.Count == 0 && covered >= Math.Max(length, outers[j].Length) * Alike))
                    {
                        pairs.Add((i, j, common, Math.Round(covered), middle.DistanceTo(middles[j])));
                    }
                }
            }

            var owner = Enumerable.Repeat(-1, fresh.Count).ToArray();
            var like = Enumerable.Repeat(-1, fresh.Count).ToArray();
            var taken = new HashSet<int>();
            foreach ((int i, int j, int _, double _, double _) in pairs.OrderByDescending(p => p.Shared).ThenByDescending(p => p.Covered).ThenBy(p => p.Distance).ThenBy(p => p.Fresh)
                .ThenBy(p => p.Old))
            {
                if (like[i] < 0)
                {
                    like[i] = j;
                }

                if (owner[i] < 0 && taken.Add(j))
                {
                    owner[i] = j;
                }
            }

            return owner.Zip(like, (o, l) => (o, l)).ToList();
        }

        private static double Length(WallRegionLoop loop) => Polyline2.Length(loop.Points, !loop.Open);

        /// <summary>Bao nhiêu mm của nét <paramref name="line"/> còn nằm trên nét <paramref name="on"/>.</summary>
        private static double Covered(WallRegionLoop line, WallRegionLoop on)
        {
            if (line.Points.Count == 0 || on.Points.Count == 0 || line.Points.Max(p => p.X) < on.Points.Min(p => p.X) || on.Points.Max(p => p.X) < line.Points.Min(p => p.X)
                || line.Points.Max(p => p.Y) < on.Points.Min(p => p.Y) || on.Points.Max(p => p.Y) < line.Points.Min(p => p.Y))
            {
                return 0;
            }

            var others = new[] { on };
            double covered = 0;
            for (int i = 0; i < line.EdgeCount; i++)
            {
                Vector2 start = line.Points[i], end = line.Points[(i + 1) % line.Points.Count];
                double length = start.DistanceTo(end);
                covered += length > Tolerance ? length - Free(start, end, length, others).Sum(f => f.To - f.From) : 0;
            }

            return covered;
        }

        /// <summary>
        /// Vòng mới thứ i dùng lại vòng cũ thứ mấy của vùng đó (−1 = vẽ nét mới): biên ngoài lấy biên ngoài; lỗ lấy lỗ chung nhiều mặt tường nhất, ngang nhau → gần nhất.
        /// </summary>
        public static int[] MatchLoops(IReadOnlyList<WallRegionLoop> fresh, IReadOnlyList<WallRegionLoop> old)
        {
            int[] result = Enumerable.Repeat(-1, fresh.Count).ToArray();
            var pairs = new List<(int Fresh, int Old, int Shared, double Distance)>();
            for (int i = 0; i < fresh.Count; i++)
            {
                var faces = new HashSet<string>(fresh[i].Sources, StringComparer.Ordinal);
                for (int j = 0; j < old.Count; j++)
                {
                    if (fresh[i].IsHole == old[j].IsHole && fresh[i].Points.Count > 0 && old[j].Points.Count > 0)
                    {
                        pairs.Add((i, j, old[j].Sources.Distinct().Count(faces.Contains), Middle(fresh[i].Points).DistanceTo(Middle(old[j].Points))));
                    }
                }
            }

            var taken = new HashSet<int>();
            foreach ((int i, int j, int _, double _) in pairs.OrderByDescending(p => p.Shared).ThenBy(p => p.Distance).ThenBy(p => p.Fresh).ThenBy(p => p.Old))
            {
                if (result[i] < 0 && !taken.Contains(j))
                {
                    result[i] = j;
                    taken.Add(j);
                }
            }

            return result;
        }

        /// <summary>
        /// Phần của nét <paramref name="loop"/> mà không nét nào trong <paramref name="after"/> còn vẽ (tường của phần đó thôi là tường, nét phải nằm lại — AGENTS 37): các đoạn liền nhau nối
        /// thành một nét; cả vòng → một nét kín; không thiếu gì → rỗng.
        /// </summary>
        public static List<(List<Vector2> Points, bool Closed)> Missing(WallRegionLoop loop, IReadOnlyList<WallRegionLoop> after)
        {
            var chains = new List<(List<Vector2> Points, bool Closed)>();
            int n = loop.Points.Count;
            bool whole = loop.EdgeCount > 0 && !loop.Open;
            for (int i = 0; i < loop.EdgeCount; i++)
            {
                Vector2 start = loop.Points[i], end = loop.Points[(i + 1) % n];
                double length = start.DistanceTo(end);
                if (length <= Tolerance)
                {
                    continue;
                }

                foreach ((double from, double to) in Free(start, end, length, after))
                {
                    Vector2 a = start + ((end - start) * (from / length)), b = start + ((end - start) * (to / length));
                    List<Vector2>? last = chains.Count > 0 ? chains[chains.Count - 1].Points : null;
                    if (last != null && last[last.Count - 1].DistanceTo(a) <= Tolerance)
                    {
                        last.Add(b);
                    }
                    else
                    {
                        chains.Add((new List<Vector2> { a, b }, false));
                    }

                    whole &= to - from >= length - Tolerance;
                }

                whole &= chains.Count == 1;
            }

            if (whole && chains.Count == 1)
            {
                chains[0].Points.RemoveAt(chains[0].Points.Count - 1); // đi hết vòng: đỉnh cuối trùng đỉnh đầu
                chains[0] = (chains[0].Points, true);
            }
            else if (!loop.Open && chains.Count > 1 && chains[chains.Count - 1].Points is List<Vector2> tail && tail[tail.Count - 1].DistanceTo(chains[0].Points[0]) <= Tolerance)
            {
                tail.AddRange(chains[0].Points.Skip(1)); // đoạn vắt qua đỉnh đầu
                chains[0] = (tail, false);
                chains.RemoveAt(chains.Count - 1);
            }

            return chains;
        }

        /// <summary>
        /// Các mặt tường ("mã tường|vai trò") mà nét <paramref name="after"/> còn vẽ đúng chỗ nét <paramref name="gone"/> từng nằm, dù chỉ một đoạn: người dùng vừa bỏ nét trát đó thì các mặt
        /// này thôi trát.
        /// </summary>
        public static HashSet<string> FacesOn(IReadOnlyList<WallRegionLoop> after, IReadOnlyList<WallRegionLoop> gone)
        {
            var faces = new HashSet<string>(StringComparer.Ordinal);
            foreach (WallRegionLoop loop in after)
            {
                for (int i = 0; i < loop.EdgeCount; i++)
                {
                    Vector2 start = loop.Points[i], end = loop.Points[(i + 1) % loop.Points.Count];
                    double length = start.DistanceTo(end);
                    if (length > Tolerance && !faces.Contains(loop.Sources[i]) && Free(start, end, length, gone).Sum(f => f.To - f.From) < length - Tolerance)
                    {
                        faces.Add(loop.Sources[i]);
                    }
                }
            }

            return faces;
        }

        /// <summary>
        /// Nét người dùng vừa kéo (đỉnh <paramref name="current"/>) chỉ lệch hình tool định vẽ <paramref name="wanted"/> dưới <paramref name="limit"/> mm ở mọi góc → giữ đúng nét người dùng
        /// kéo.
        /// </summary>
        public static bool Near(WallRegionLoop wanted, IReadOnlyList<BulgePoint> current, bool closed, double limit)
        {
            if (wanted is null || current is null || current.Count < 2 || closed == wanted.Open)
            {
                return false;
            }

            List<Vector2> now = current.Select(v => v.Point).ToList();
            bool Along(IReadOnlyList<Vector2> points, IReadOnlyList<Vector2> line) =>
                points.All(p => Enumerable.Range(0, closed ? line.Count : line.Count - 1).Any(i => new Segment2(line[i], line[(i + 1) % line.Count]).DistanceTo(p) <= limit));
            return Along(now, wanted.Points) && Along(wanted.Points, now);
        }

        /// <summary>Các khoảng (mm từ <paramref name="start"/>) của một cạnh không nằm trên cạnh nào của <paramref name="others"/>.</summary>
        private static List<(double From, double To)> Free(Vector2 start, Vector2 end, double length, IReadOnlyList<WallRegionLoop> others)
        {
            const double Near = 0.5; // lệch dưới mức này (mm) coi như cùng nằm trên một nét
            Vector2 along = (end - start) / length;
            var free = new List<(double From, double To)> { (0, length) };
            foreach (WallRegionLoop other in others)
            {
                for (int i = 0; i < other.EdgeCount; i++)
                {
                    Vector2 p = other.Points[i] - start, q = other.Points[(i + 1) % other.Points.Count] - start;
                    if (Math.Abs(along.Cross(p)) > Near || Math.Abs(along.Cross(q)) > Near)
                    {
                        continue;
                    }

                    double from = Math.Min(along.Dot(p), along.Dot(q)), to = Math.Max(along.Dot(p), along.Dot(q));
                    free = free.SelectMany(f => new[] { (From: f.From, To: Math.Min(f.To, from)), (From: Math.Max(f.From, to), To: f.To) }.Where(r => r.To - r.From > Near)).ToList();
                }
            }

            return free.Select(f => (f.From <= Near ? 0 : f.From, f.To >= length - Near ? length : f.To)).ToList();
        }

        private static string Kind(string? key) => WallRegions.IsFinishKey(key) ? "f:" : "c:";

        private static IEnumerable<string> Sources(IEnumerable<IEnumerable<string>?> loops) =>
            loops.SelectMany(s => s ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrEmpty(s)).Distinct();

        private static void Note(Dictionary<string, List<int>> index, string key, int value)
        {
            if (!index.TryGetValue(key, out List<int>? list))
            {
                index[key] = list = new List<int>();
            }

            list.Add(value);
        }

        private static Dictionary<int, int> Count(Dictionary<string, List<int>> index, IEnumerable<string> keys)
        {
            var counts = new Dictionary<int, int>();
            foreach (int value in keys.SelectMany(k => index.TryGetValue(k, out List<int>? list) ? list : Enumerable.Empty<int>()))
            {
                counts[value] = counts.TryGetValue(value, out int count) ? count + 1 : 1;
            }

            return counts;
        }

        private static Vector2 Middle(IReadOnlyList<Vector2> points) => points.Count == 0
            ? Vector2.Zero
            : new Vector2((points.Min(p => p.X) + points.Max(p => p.X)) / 2, (points.Min(p => p.Y) + points.Max(p => p.Y)) / 2);

        private static string SourceAt(WallRegionLoop loop, int index)
        {
            int n = loop.Points.Count;
            int at = ((index % n) + n) % n;
            return at < loop.Sources.Count ? loop.Sources[at] : string.Empty;
        }

        private static int Nearest(WallRegionLoop loop, Vector2 at, Func<int, bool> allowed)
        {
            int best = -1;
            double distance = double.MaxValue;
            for (int k = 0; k < loop.Points.Count; k++)
            {
                double d = loop.Points[k].DistanceTo(at);
                if (d < distance - 1e-9 && allowed(k))
                {
                    best = k;
                    distance = d;
                }
            }

            return best;
        }

        private static WallRegionLoop Rotated(WallRegionLoop loop, int start) => start <= 0
            ? loop
            : new WallRegionLoop(loop.Points.Skip(start).Concat(loop.Points.Take(start)).ToList(), loop.Points.Select((_, i) => SourceAt(loop, start + i)).ToList(), loop.IsHole, loop.Open);
    }
}
