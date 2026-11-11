using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Geometry
{
    /// <summary>Một vòng kín có nguồn từng cạnh (cạnh i nối đỉnh i → i+1, vòng kín).</summary>
    public sealed class SourcedLoop
    {
        public SourcedLoop(IReadOnlyList<Vector2> points, string source = "")
            : this(points, Enumerable.Repeat(source ?? string.Empty, points?.Count ?? 0).ToList())
        {
        }

        public SourcedLoop(IReadOnlyList<Vector2> points, IReadOnlyList<string> sources)
        {
            Points = (points ?? Array.Empty<Vector2>()).ToList();
            Sources = (sources ?? Array.Empty<string>()).ToList();
            while (Sources.Count < Points.Count)
            {
                Sources.Add(string.Empty);
            }
        }

        public List<Vector2> Points { get; }

        public List<string> Sources { get; }

        /// <summary>Diện tích có dấu (dương = ngược chiều kim đồng hồ = biên ngoài; âm = lỗ).</summary>
        public double SignedArea => Polyline2.SignedArea(Points);
    }

    /// <summary>Một vùng kết quả: biên ngoài (ngược chiều kim đồng hồ) + các lỗ (cùng chiều).</summary>
    public sealed class SourcedRegion
    {
        public SourcedRegion(SourcedLoop outer, List<SourcedLoop> holes)
        {
            Outer = outer;
            Holes = holes;
        }

        public SourcedLoop Outer { get; }

        public List<SourcedLoop> Holes { get; }

        public double Area => Math.Abs(Outer.SignedArea) - Holes.Sum(h => Math.Abs(h.SignedArea));
    }

    /// <summary>
    /// Hợp / trừ đa giác tổng quát (W5b — vùng trát = vỏ trát − lõi tường − cột): chia mọi cạnh tại giao điểm, mỗi đoạn xét số vòng quấn hai bên → giữ đoạn làm biên kết
    /// quả, nối thành vòng. Vòng đầu vào: biên ngoài ngược chiều kim đồng hồ, lỗ cùng chiều; bên trong = số vòng quấn &gt; 0 (đầu vào chồng nhau được). Mỗi đoạn giữ nguồn
    /// cạnh gốc (ưu tiên toán hạng thứ nhất) — đọc lại vùng bị sửa (ADR-0021). Thuần — test <c>PolygonBooleanTests</c>.
    /// </summary>
    public static class PolygonBoolean
    {
        private const double CellSize = 1000;

        /// <summary>Hợp các vòng. Không dựng trọn (vòng hở / lỗ lạc) → <see cref="InvalidOperationException"/>.</summary>
        public static List<SourcedRegion> Union(IEnumerable<SourcedLoop> loops, double tolerance = 0.5) =>
            TryUnion(loops, out List<SourcedRegion> result, tolerance) ? result : throw new InvalidOperationException("Không dựng trọn được vùng (hợp đa giác).");

        /// <summary><paramref name="subject"/> trừ <paramref name="cutters"/>. Không dựng trọn → <see cref="InvalidOperationException"/>.</summary>
        public static List<SourcedRegion> Difference(IEnumerable<SourcedLoop> subject, IEnumerable<SourcedLoop> cutters, double tolerance = 0.5) =>
            TryDifference(subject, cutters, out List<SourcedRegion> result, tolerance) ? result : throw new InvalidOperationException("Không dựng trọn được vùng (trừ đa giác).");

        /// <summary>Hợp; false = không dựng trọn (vòng không khép / lỗ không thuộc biên ngoài nào) — người gọi dùng cách vẽ dự phòng, KHÔNG vẽ hình sai.</summary>
        public static bool TryUnion(IEnumerable<SourcedLoop> loops, out List<SourcedRegion> result, double tolerance = 0.5) =>
            Overlay(loops, Enumerable.Empty<SourcedLoop>(), difference: false, tolerance, out result);

        /// <summary>Trừ; false = không dựng trọn (xem <see cref="TryUnion"/>).</summary>
        public static bool TryDifference(IEnumerable<SourcedLoop> subject, IEnumerable<SourcedLoop> cutters, out List<SourcedRegion> result, double tolerance = 0.5) =>
            Overlay(subject, cutters, difference: true, tolerance, out result);

        /// <summary>Vòng theo chiều chuẩn: <paramref name="outer"/> → ngược chiều kim đồng hồ, lỗ → cùng chiều (đảo cả nguồn cạnh).</summary>
        public static SourcedLoop Oriented(SourcedLoop loop, bool outer)
        {
            double area = loop.SignedArea;
            if ((outer && area >= 0) || (!outer && area <= 0))
            {
                return loop;
            }

            int n = loop.Points.Count;
            var points = new List<Vector2>(n);
            var sources = new List<string>(n);
            for (int k = 0; k < n; k++)
            {
                points.Add(loop.Points[(n - k) % n]);
                sources.Add(loop.Sources[(n - k - 1 + n) % n]); // cạnh mới k: điểm (n−k) → (n−k−1) = cạnh cũ n−k−1 đi ngược
            }

            return new SourcedLoop(points, sources);
        }

        private static bool Overlay(IEnumerable<SourcedLoop> first, IEnumerable<SourcedLoop> second, bool difference, double tolerance, out List<SourcedRegion> output)
        {
            output = new List<SourcedRegion>();
            double tol = tolerance > 0 ? tolerance : 0.5;
            var vertices = new List<Vector2>();
            var grid = new Dictionary<(long, long), List<int>>();
            int Snap(Vector2 p)
            {
                long cx = (long)Math.Floor(p.X / tol);
                long cy = (long)Math.Floor(p.Y / tol);
                for (long dx = -1; dx <= 1; dx++)
                {
                    for (long dy = -1; dy <= 1; dy++)
                    {
                        if (grid.TryGetValue((cx + dx, cy + dy), out List<int>? list))
                        {
                            foreach (int i in list)
                            {
                                if (vertices[i].DistanceTo(p) <= tol)
                                {
                                    return i;
                                }
                            }
                        }
                    }
                }

                vertices.Add(p);
                if (!grid.TryGetValue((cx, cy), out List<int>? cell))
                {
                    grid[(cx, cy)] = cell = new List<int>();
                }

                cell.Add(vertices.Count - 1);
                return vertices.Count - 1;
            }

            // 1. Cạnh có hướng của hai toán hạng (đỉnh đã chập).
            var edges = new List<(int A, int B, string Source, int Operand)>();
            void Collect(IEnumerable<SourcedLoop> loops, int operand)
            {
                foreach (SourcedLoop loop in loops ?? Enumerable.Empty<SourcedLoop>())
                {
                    int n = loop.Points.Count;
                    if (n < 3)
                    {
                        continue;
                    }

                    for (int i = 0; i < n; i++)
                    {
                        Vector2 a = loop.Points[i];
                        Vector2 b = loop.Points[(i + 1) % n];
                        int ia = Snap(a);
                        int ib = Snap(b);
                        if (ia != ib)
                        {
                            edges.Add((ia, ib, loop.Sources[i], operand));
                        }
                    }
                }
            }

            Collect(first, 0);
            Collect(second, 1);

            // 2. Chia cạnh tại giao điểm / đỉnh nằm trên cạnh (lưới ô để chỉ xét cặp gần nhau).
            var splits = edges.Select(_ => new HashSet<int>()).ToList();
            var cells = new Dictionary<(long, long), List<int>>();
            for (int i = 0; i < edges.Count; i++)
            {
                foreach ((long, long) cell in CellsOf(vertices[edges[i].A], vertices[edges[i].B], tol))
                {
                    if (!cells.TryGetValue(cell, out List<int>? list))
                    {
                        cells[cell] = list = new List<int>();
                    }

                    list.Add(i);
                }
            }

            // Khung bao từng cạnh (nới sai số); mỗi cặp chỉ xét ở MỘT ô — ô chứa góc dưới-trái phần giao hai khung (không cần tập nhớ cặp đã xét).
            var boxes = edges.Select(e =>
            {
                Vector2 a = vertices[e.A], b = vertices[e.B];
                return (X0: Math.Min(a.X, b.X) - tol, Y0: Math.Min(a.Y, b.Y) - tol, X1: Math.Max(a.X, b.X) + tol, Y1: Math.Max(a.Y, b.Y) + tol);
            }).ToList();
            foreach (KeyValuePair<(long, long), List<int>> cell in cells)
            {
                List<int> list = cell.Value;
                for (int x = 0; x < list.Count; x++)
                {
                    var bi = boxes[list[x]];
                    for (int y = x + 1; y < list.Count; y++)
                    {
                        var bj = boxes[list[y]];
                        if (bi.X0 > bj.X1 || bj.X0 > bi.X1 || bi.Y0 > bj.Y1 || bj.Y0 > bi.Y1)
                        {
                            continue;
                        }

                        long cx = (long)Math.Floor(Math.Max(bi.X0, bj.X0) / CellSize);
                        long cy = (long)Math.Floor(Math.Max(bi.Y0, bj.Y0) / CellSize);
                        if (cx != cell.Key.Item1 || cy != cell.Key.Item2)
                        {
                            continue; // cặp này xét ở ô khác
                        }

                        Intersect(Math.Min(list[x], list[y]), Math.Max(list[x], list[y]));
                    }
                }
            }

            void Intersect(int i, int j)
            {
                Vector2 p1 = vertices[edges[i].A], p2 = vertices[edges[i].B];
                Vector2 q1 = vertices[edges[j].A], q2 = vertices[edges[j].B];
                Vector2 d1 = p2 - p1, d2 = q2 - q1;
                double len1 = d1.Length, len2 = d2.Length;
                double cross = d1.Cross(d2);
                if (Math.Abs(cross) > 1e-9 * len1 * len2)
                {
                    double t = (q1 - p1).Cross(d2) / cross;
                    double u = (q1 - p1).Cross(d1) / cross;
                    double slackT = tol / len1, slackU = tol / len2;
                    if (t >= -slackT && t <= 1 + slackT && u >= -slackU && u <= 1 + slackU)
                    {
                        int v = Snap(p1 + (d1 * Math.Min(Math.Max(t, 0), 1)));
                        splits[i].Add(v);
                        splits[j].Add(v);
                    }

                    return;
                }

                // Song song: chồng lên nhau → đầu đoạn này nằm trên đoạn kia là điểm chia.
                var s1 = new Segment2(p1, p2);
                var s2 = new Segment2(q1, q2);
                foreach ((Segment2 on, int target, int v) in new[] { (s1, i, edges[j].A), (s1, i, edges[j].B), (s2, j, edges[i].A), (s2, j, edges[i].B) })
                {
                    if (on.DistanceTo(vertices[v]) <= tol)
                    {
                        splits[target].Add(v);
                    }
                }
            }

            // 3. Đoạn con; gộp đoạn trùng (cùng hai đỉnh).
            var fragments = new Dictionary<(int, int), List<(int From, string Source, int Operand)>>();
            for (int i = 0; i < edges.Count; i++)
            {
                (int a, int b, string source, int operand) = edges[i];
                var segment = new Segment2(vertices[a], vertices[b]);
                List<int> chain = splits[i].Where(v => v != a && v != b).OrderBy(v => segment.ProjectParameter(vertices[v])).ToList();
                chain.Insert(0, a);
                chain.Add(b);
                for (int k = 0; k + 1 < chain.Count; k++)
                {
                    int u = chain[k], w = chain[k + 1];
                    if (u == w)
                    {
                        continue;
                    }

                    (int, int) key = u < w ? (u, w) : (w, u);
                    if (!fragments.TryGetValue(key, out var list))
                    {
                        fragments[key] = list = new List<(int, string, int)>();
                    }

                    list.Add((u, source, operand));
                }
            }

            // Số vòng quấn tính trên CHÍNH các đoạn đã chia (đỉnh đã chập, mọi lần lặp, đúng hướng gốc) — phân loại khớp hình đã chập (cạnh gần trùng không lệch
            // phía); chỉ mục theo dải Y để mỗi lần dò chỉ duyệt đoạn cắt ngang dải đó.
            var bands = new Dictionary<long, List<(Vector2 A, Vector2 B, int Operand)>>();
            foreach (KeyValuePair<(int, int), List<(int From, string Source, int Operand)>> fragment in fragments)
            {
                foreach ((int from, string _, int operand) in fragment.Value)
                {
                    int to = from == fragment.Key.Item1 ? fragment.Key.Item2 : fragment.Key.Item1;
                    Vector2 a = vertices[from], b = vertices[to];
                    if (a.Y == b.Y)
                    {
                        continue; // đoạn nằm ngang không đổi số vòng quấn
                    }

                    long y0 = (long)Math.Floor(Math.Min(a.Y, b.Y) / CellSize);
                    long y1 = (long)Math.Floor(Math.Max(a.Y, b.Y) / CellSize);
                    for (long y = y0; y <= y1; y++)
                    {
                        if (!bands.TryGetValue(y, out var band))
                        {
                            bands[y] = band = new List<(Vector2, Vector2, int)>();
                        }

                        band.Add((a, b, operand));
                    }
                }
            }

            // Mỗi dải xếp theo X lớn nhất của đoạn: tia dò đi về +X chỉ cắt đoạn có X lớn nhất ≥ X điểm dò → tìm nhị phân điểm bắt đầu.
            var sorted = new Dictionary<long, ((Vector2 A, Vector2 B, int Operand)[] Edges, double[] MaxX)>();
            foreach (KeyValuePair<long, List<(Vector2 A, Vector2 B, int Operand)>> band in bands)
            {
                (Vector2 A, Vector2 B, int Operand)[] edgesByX = band.Value.OrderBy(e => Math.Max(e.A.X, e.B.X)).ToArray();
                sorted[band.Key] = (edgesByX, edgesByX.Select(e => Math.Max(e.A.X, e.B.X)).ToArray());
            }

            // 4. Giữ đoạn mà một bên trong kết quả, một bên ngoài; hướng sao cho bên trong ở bên TRÁI.
            var kept = new List<(int A, int B, string Source)>();
            foreach (KeyValuePair<(int, int), List<(int From, string Source, int Operand)>> fragment in fragments)
            {
                Vector2 a = vertices[fragment.Key.Item1], b = vertices[fragment.Key.Item2];
                Vector2 d = b - a;
                double length = d.Length;
                if (length <= 1e-9)
                {
                    continue;
                }

                Vector2 mid = (a + b) / 2;
                Vector2 normal = new Vector2(-d.Y, d.X) / length;
                double eps = Math.Min(tol * 0.02, length * 0.25);

                // Dò MỘT phía (trái); phía phải suy ra: băng qua đoạn có hướng a → b từ trái sang phải, số vòng quấn giảm đúng tổng hướng các lần lặp của đoạn.
                (int w0, int w1) = Windings(mid + (normal * eps));
                int s0 = 0, s1 = 0;
                foreach ((int origin, string _, int operand) in fragment.Value)
                {
                    int dir = origin == fragment.Key.Item1 ? 1 : -1;
                    if (operand == 0)
                    {
                        s0 += dir;
                    }
                    else
                    {
                        s1 += dir;
                    }
                }

                bool left = InResult(w0, w1);
                bool right = InResult(w0 - s0, w1 - s1);
                if (left == right)
                {
                    continue;
                }

                (int from, int to) = left ? (fragment.Key.Item1, fragment.Key.Item2) : (fragment.Key.Item2, fragment.Key.Item1);
                var sources = fragment.Value;
                string source = sources.Where(s => s.From == from && s.Operand == 0).Select(s => s.Source).FirstOrDefault()
                    ?? sources.Where(s => s.Operand == 0).Select(s => s.Source).FirstOrDefault()
                    ?? sources.Where(s => s.From == from).Select(s => s.Source).FirstOrDefault()
                    ?? sources[0].Source;
                kept.Add((from, to, source));
            }

            bool InResult(int w0, int w1) => difference ? w0 > 0 && w1 <= 0 : w0 > 0 || w1 > 0;

            (int, int) Windings(Vector2 p)
            {
                int w0 = 0, w1 = 0;
                if (!sorted.TryGetValue((long)Math.Floor(p.Y / CellSize), out var band))
                {
                    return (0, 0);
                }

                // Đoạn có X lớn nhất < X điểm dò nằm hẳn bên trái → không cắt tia về +X.
                int lo = 0, hi = band.MaxX.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (band.MaxX[mid] < p.X)
                    {
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                for (int k = lo; k < band.Edges.Length; k++)
                {
                    (Vector2 a, Vector2 b, int operand) = band.Edges[k];
                    int w = Winding(p, a, b);
                    if (operand == 0)
                    {
                        w0 += w;
                    }
                    else
                    {
                        w1 += w;
                    }
                }

                return (w0, w1);
            }

            // 5. Nối thành vòng: ở đỉnh nhiều nhánh rẽ TRÁI nhất (bên trong ở bên trái → bám sát vùng đang đi, tách vùng chạm nhau tại một đỉnh).
            var outgoing = new Dictionary<int, List<int>>();
            for (int i = 0; i < kept.Count; i++)
            {
                if (!outgoing.TryGetValue(kept[i].A, out List<int>? list))
                {
                    outgoing[kept[i].A] = list = new List<int>();
                }

                list.Add(i);
            }

            var used = new bool[kept.Count];
            var loops = new List<SourcedLoop>();
            bool complete = true;
            for (int start = 0; start < kept.Count; start++)
            {
                if (used[start])
                {
                    continue;
                }

                var points = new List<Vector2>();
                var sources = new List<string>();
                int current = start;
                int guard = kept.Count + 1;
                bool closed = false;
                while (!used[current] && guard-- > 0)
                {
                    used[current] = true;
                    points.Add(vertices[kept[current].A]);
                    sources.Add(kept[current].Source);
                    int at = kept[current].B;
                    if (at == kept[start].A)
                    {
                        closed = true;
                        break;
                    }

                    if (!outgoing.TryGetValue(at, out List<int>? next))
                    {
                        break;
                    }

                    Vector2 incoming = vertices[at] - vertices[kept[current].A];
                    int best = -1;
                    double bestTurn = double.MinValue;
                    foreach (int candidate in next)
                    {
                        if (used[candidate])
                        {
                            continue;
                        }

                        Vector2 outward = vertices[kept[candidate].B] - vertices[at];
                        double turn = Math.Atan2(incoming.Cross(outward), incoming.Dot(outward));
                        if (turn > bestTurn)
                        {
                            bestTurn = turn;
                            best = candidate;
                        }
                    }

                    if (best < 0)
                    {
                        break;
                    }

                    current = best;
                }

                if (!closed)
                {
                    complete = false; // chuỗi không về được điểm đầu — không dựng hình sai
                    continue;
                }

                if (points.Count >= 3)
                {
                    SourcedLoop loop = Simplify(points, sources, tol);
                    double perimeter = loop.Points.Select((q, k) => q.DistanceTo(loop.Points[(k + 1) % loop.Points.Count])).Sum();
                    if (loop.Points.Count >= 3 && Math.Abs(loop.SignedArea) > perimeter * tol * 0.5)
                    {
                        loops.Add(loop); // vệt mỏng hơn nửa sai số (hai cạnh gần trùng) bị bỏ
                    }
                }
            }

            output = Group(loops, tol, out bool grouped);
            return complete && grouped;
        }

        /// <summary>Đóng góp số vòng quấn của cạnh a → b tại p.</summary>
        private static int Winding(Vector2 p, Vector2 a, Vector2 b)
        {
            if (a.Y <= p.Y)
            {
                if (b.Y > p.Y && (b - a).Cross(p - a) > 0)
                {
                    return 1;
                }
            }
            else if (b.Y <= p.Y && (b - a).Cross(p - a) < 0)
            {
                return -1;
            }

            return 0;
        }

        /// <summary>Lỗ (âm) vào biên ngoài nhỏ nhất chứa nó.</summary>
        private static List<SourcedRegion> Group(List<SourcedLoop> loops, double tol, out bool complete)
        {
            complete = true;
            List<SourcedLoop> outers = loops.Where(l => l.SignedArea > 0).OrderBy(l => l.SignedArea).ToList();
            var regions = outers.Select(o => new SourcedRegion(o, new List<SourcedLoop>())).ToList();
            foreach (SourcedLoop hole in loops.Where(l => l.SignedArea < 0))
            {
                // Điểm ngay trong vùng (bên trái cạnh đầu của lỗ đi cùng chiều kim đồng hồ).
                Vector2 a = hole.Points[0], b = hole.Points[1 % hole.Points.Count];
                Vector2 d = b - a;
                Vector2 probe = ((a + b) / 2) + (new Vector2(-d.Y, d.X) / Math.Max(d.Length, 1e-9) * Math.Min(tol * 0.02, d.Length * 0.25));
                SourcedRegion? owner = regions.FirstOrDefault(r => Contains(r.Outer.Points, probe));
                if (owner is null)
                {
                    complete = false; // lỗ không thuộc biên ngoài nào — bỏ thì vùng bị lấp kín
                    continue;
                }

                owner.Holes.Add(hole);
            }

            return regions;
        }

        private static bool Contains(IReadOnlyList<Vector2> loop, Vector2 p)
        {
            int w = 0;
            for (int i = 0; i < loop.Count; i++)
            {
                w += Winding(p, loop[i], loop[(i + 1) % loop.Count]);
            }

            return w != 0;
        }

        /// <summary>Bỏ đỉnh thẳng hàng giữa hai cạnh cùng nguồn.</summary>
        private static SourcedLoop Simplify(List<Vector2> points, List<string> sources, double tol)
        {
            bool changed = true;
            while (changed && points.Count > 3)
            {
                changed = false;
                for (int i = 0; i < points.Count && points.Count > 3; i++)
                {
                    int prev = (i - 1 + points.Count) % points.Count;
                    int next = (i + 1) % points.Count;
                    if (sources[prev] != sources[i])
                    {
                        continue;
                    }

                    var chord = new Segment2(points[prev], points[next]);
                    if (chord.DistanceTo(points[i]) <= tol * 0.01)
                    {
                        points.RemoveAt(i);
                        sources.RemoveAt(i);
                        changed = true;
                        i--;
                    }
                }
            }

            return new SourcedLoop(points, sources);
        }

        private static IEnumerable<(long, long)> CellsOf(Vector2 a, Vector2 b, double tol)
        {
            long x0 = (long)Math.Floor((Math.Min(a.X, b.X) - tol) / CellSize);
            long x1 = (long)Math.Floor((Math.Max(a.X, b.X) + tol) / CellSize);
            long y0 = (long)Math.Floor((Math.Min(a.Y, b.Y) - tol) / CellSize);
            long y1 = (long)Math.Floor((Math.Max(a.Y, b.Y) + tol) / CellSize);
            for (long x = x0; x <= x1; x++)
            {
                for (long y = y0; y <= y1; y++)
                {
                    yield return (x, y);
                }
            }
        }
    }
}
