using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Vai trò một cạnh của vùng gộp đối với tường sinh ra nó (ADR-0021).</summary>
    public static class WallRegionRoles
    {
        /// <summary>Mặt trái tường (theo chiều đường vẽ).</summary>
        public const string Left = "left";

        public const string Right = "right";

        /// <summary>Đầu tường / má cửa / chỗ cắt nối — không nằm trên hai mặt.</summary>
        public const string End = "end";

        /// <summary>Nguồn cạnh "mã tường|vai trò".</summary>
        public static string Source(string wallId, string role) => (wallId ?? string.Empty) + "|" + (role ?? string.Empty);

        public static (string WallId, string Role) Parse(string? source)
        {
            string text = source ?? string.Empty;
            int bar = text.LastIndexOf('|');
            return bar < 0 ? (text, string.Empty) : (text.Substring(0, bar), text.Substring(bar + 1));
        }
    }

    /// <summary>Đầu vào gộp: hình thân (lõi) của MỘT tường sau làm sạch góc + khóa nhóm (tầng × vật liệu × layer × mẫu hatch).</summary>
    public sealed class WallRegionPiece
    {
        public WallRegionPiece(string key, string wallId, IEnumerable<IReadOnlyList<IReadOnlyList<Vector2>>> regions, IReadOnlyList<Vector2>? leftEdge,
            IReadOnlyList<Vector2>? rightEdge, bool closed = false, bool alone = false)
        {
            Closed = closed;
            Alone = alone;
            Key = key ?? string.Empty;
            WallId = wallId ?? string.Empty;
            Regions = (regions ?? Enumerable.Empty<IReadOnlyList<IReadOnlyList<Vector2>>>()).ToList();
            LeftEdge = leftEdge ?? Array.Empty<Vector2>();
            RightEdge = rightEdge ?? Array.Empty<Vector2>();
        }

        /// <summary>Tường cùng khóa gộp với nhau.</summary>
        public string Key { get; }

        public string WallId { get; }

        /// <summary>Các vùng thân tường (<see cref="WallShape.HatchRegions"/>): mỗi vùng là danh sách vòng, vòng đầu là biên ngoài.</summary>
        public List<IReadOnlyList<IReadOnlyList<Vector2>>> Regions { get; }

        /// <summary>Mép trái / phải liền (<see cref="WallShape.LeftEdge"/>) — để biết cạnh nào là mặt tường.</summary>
        public IReadOnlyList<Vector2> LeftEdge { get; }

        public IReadOnlyList<Vector2> RightEdge { get; }

        /// <summary>Tường kín (mép là vòng).</summary>
        public bool Closed { get; }

        /// <summary>Tường đang tắt trim giao (riêng tường này, hoặc tắt "Tự động"): chồng lên tường khác thì để nguyên hai nét, không hợp thân (<see cref="WallRegionOverlap"/>).</summary>
        public bool Alone { get; }
    }

    /// <summary>Một vòng của vùng gộp: đỉnh + nguồn từng cạnh (cạnh i nối đỉnh i → i+1, vòng kín).</summary>
    public sealed class WallRegionLoop
    {
        public WallRegionLoop(List<Vector2> points, List<string> sources, bool isHole, bool open = false)
        {
            Points = points;
            Sources = sources;
            IsHole = isHole;
            Open = open;
        }

        public List<Vector2> Points { get; }

        /// <summary><see cref="WallRegionRoles.Source"/> của cạnh i (cùng số phần tử với <see cref="Points"/>).</summary>
        public List<string> Sources { get; }

        /// <summary>Lỗ (đi cùng chiều kim đồng hồ); biên ngoài ngược chiều kim đồng hồ.</summary>
        public bool IsHole { get; }

        /// <summary>Nét HỞ (lớp trát một nét liền — người dùng 02/12): đỉnh cuối không nối về đỉnh đầu; nguồn cạnh cuối để trống.</summary>
        public bool Open { get; }

        /// <summary>Số cạnh: vòng kín = số đỉnh, nét hở = số đỉnh − 1.</summary>
        public int EdgeCount => Open ? Math.Max(0, Points.Count - 1) : Points.Count;
    }

    /// <summary>Vùng gộp: biên ngoài + các lỗ, mã các tường góp vào.</summary>
    public sealed class WallRegion
    {
        public WallRegion(string key, List<WallRegionLoop> loops)
        {
            Key = key;
            Loops = loops;
            WallIds = loops.SelectMany(l => l.Sources).Select(s => WallRegionRoles.Parse(s).WallId).Where(id => id.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        }

        public string Key { get; }

        /// <summary>Vòng đầu là biên ngoài, các vòng sau là lỗ.</summary>
        public List<WallRegionLoop> Loops { get; }

        public List<string> WallIds { get; }

        public WallRegionLoop Outer => Loops[0];
    }

    /// <summary>
    /// Gộp thân các tường cùng vật liệu thành vùng (ADR-0021, người dùng chốt 10/11 — "gộp tường cùng vật liệu"): sau làm sạch góc (<see cref="WallJoiner"/>) các thân tường
    /// chỉ CHẠM CẠNH, không chồng → gộp = chập đỉnh gần nhau, cắt cạnh tại đỉnh nằm trên nó (chữ T), bỏ cặp cạnh trùng ngược chiều, nối cạnh còn lại thành vòng. Mỗi cạnh
    /// giữ nguồn (tường + mặt trái / phải / đầu) để đọc lại sửa của đối tác. Thân tường chồng lên nhau (chép đè, nút nhiều tường) được hợp trước (<see cref="WallRegionOverlap"/>).
    /// Thuần — test <c>WallRegionTests</c>, <c>WallRegionOverlapTests</c>.
    /// </summary>
    public static class WallRegions
    {
        /// <summary>Đỉnh cách nhau dưới mức này (mm) coi là một.</summary>
        public const double SnapTolerance = 0.5;

        private const double BucketSize = 1000;

        /// <summary>Khóa gộp: cùng tầng, cùng vật liệu (→ cùng layer mép + mẫu hatch), cùng bật / tắt hatch.</summary>
        public static string KeyOf(Wall wall) =>
            (wall?.LevelId ?? string.Empty) + "|" + (wall?.MaterialId ?? string.Empty) + "|" + (wall?.Hatch == true ? "1" : "0");

        private const string FinishMark = "|finish:";

        /// <summary>Khóa gộp lớp trát (W5b): cùng tầng, cùng loại trát (<see cref="FinishType"/> — ngoài / trong → layer trát).</summary>
        public static string FinishKeyOf(Wall wall, string finishType) => (wall?.LevelId ?? string.Empty) + FinishMark + (finishType ?? string.Empty);

        /// <summary>Vùng là lớp trát (không phải lõi tường).</summary>
        public static bool IsFinishKey(string? key) => key != null && key.IndexOf(FinishMark, StringComparison.Ordinal) >= 0;

        /// <summary>Loại trát của khóa vùng trát (<see cref="FinishType"/>); rỗng nếu không phải vùng trát.</summary>
        public static string FinishTypeOf(string? key)
        {
            int at = key?.IndexOf(FinishMark, StringComparison.Ordinal) ?? -1;
            return at < 0 ? string.Empty : key!.Substring(at + FinishMark.Length);
        }

        /// <summary>Nguồn cạnh lõi / cột trong vùng trát (không thuộc tường nào — đọc lại coi là "đầu").</summary>
        private static readonly string CoreSource = WallRegionRoles.Source(string.Empty, WallRegionRoles.End);

        /// <summary>
        /// NÉT TRÁT của các tường MỘT tầng trong MỘT không gian (người dùng 02/12 thay W5b 11/11 "vùng kín": trát = MỘT NÉT LIỀN theo mặt ngoài lớp vữa, không vẽ lại mặt lõi):
        /// hợp nửa vỏ trát (<see cref="WallShape.LeftFinishShell"/>) mọi tường − mọi lõi tường (cả tường không trát, mọi vật liệu) − cột (<see cref="PolygonBoolean"/>) → đúng ở
        /// góc / chữ T / chữ X, vữa bọc đầu tường / má cửa; bỏ cạnh trùng lõi / cột (<see cref="FinishLines"/>). Cạnh trên nét trát của tường → vai trò mặt (trái / phải), cạnh khác →
        /// "đầu". Tường bo góc đặc có trát (<see cref="WallShape.FinishRegionsUnsupported"/>) không góp vỏ (vẽ nét rời).
        /// </summary>
        public static List<WallRegion> BuildFinishes(IEnumerable<(Wall Wall, WallShape Shape)> walls, IEnumerable<IReadOnlyList<Vector2>>? columns = null,
            double tolerance = SnapTolerance) => BuildFinishes(walls, columns, null, tolerance);

        /// <param name="fallback">Nhận mã tường của loại trát KHÔNG dựng trọn được vùng (phép trừ đa giác báo vòng hở / lỗ lạc) — người gọi vẽ nét trát rời cho các tường
        /// đó thay vì vẽ hình sai.</param>
        public static List<WallRegion> BuildFinishes(IEnumerable<(Wall Wall, WallShape Shape)> walls, IEnumerable<IReadOnlyList<Vector2>>? columns,
            ICollection<string>? fallback, double tolerance = SnapTolerance)
        {
            List<(Wall Wall, WallShape Shape)> list = (walls ?? Enumerable.Empty<(Wall, WallShape)>()).Where(w => w.Wall != null && w.Shape != null).ToList();
            var cutters = new List<SourcedLoop>();
            foreach ((Wall _, WallShape shape) in list)
            {
                foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in shape.HatchRegions.Count > 0 ? shape.HatchRegions : new List<IReadOnlyList<IReadOnlyList<Vector2>>> { shape.HatchLoops })
                {
                    for (int r = 0; r < region.Count; r++)
                    {
                        cutters.Add(PolygonBoolean.Oriented(new SourcedLoop(region[r], CoreSource), outer: r == 0));
                    }
                }
            }

            foreach (IReadOnlyList<Vector2> column in columns ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
            {
                if (column != null && column.Count >= 3)
                {
                    cutters.Add(PolygonBoolean.Oriented(new SourcedLoop(column, CoreSource), outer: true));
                }
            }

            // Vỏ trát MỌI loại gộp chung (người dùng 02/12: "sửa thành 1 nét liền" — trước đây hai loại trát là hai vùng, gặp nhau ở giữa đầu tường).
            Wall? sample = null;
            var loops = new List<SourcedLoop>();
            var types = new Dictionary<string, string>(StringComparer.Ordinal); // mặt trát → loại trát
            var owners = new HashSet<string>(StringComparer.Ordinal);
            double limit = (tolerance > 0 ? tolerance : SnapTolerance) * 2;
            foreach ((Wall wall, WallShape shape) in list.Where(w => !w.Shape.FinishRegionsUnsupported))
            {
                foreach (bool left in new[] { true, false })
                {
                    List<IReadOnlyList<IReadOnlyList<Vector2>>> shell = left ? shape.LeftFinishShell : shape.RightFinishShell;
                    IReadOnlyList<Vector2>? line = left ? shape.LeftFinish : shape.RightFinish;
                    if (shell.Count == 0 || line is null)
                    {
                        continue;
                    }

                    sample ??= wall;
                    owners.Add(wall.Id);
                    string face = WallRegionRoles.Source(wall.Id, left ? WallRegionRoles.Left : WallRegionRoles.Right);
                    types[face] = left ? wall.Finishes.Left.Type : wall.Finishes.Right.Type;

                    // Tường tự do: một vỏ chung cho cả hai mặt → cạnh nằm trên nét trát mặt kia nhận vai trò mặt kia.
                    IReadOnlyList<Vector2>? other = wall.IsFree ? (left ? shape.RightFinish : shape.LeftFinish) : null;
                    string otherFace = WallRegionRoles.Source(wall.Id, left ? WallRegionRoles.Right : WallRegionRoles.Left);
                    if (other != null)
                    {
                        types[otherFace] = left ? wall.Finishes.Right.Type : wall.Finishes.Left.Type;
                    }
                    string end = WallRegionRoles.Source(wall.Id, WallRegionRoles.End);
                    foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in shell)
                    {
                        for (int r = 0; r < region.Count; r++)
                        {
                            List<Vector2> points = Polyline2.RemoveDuplicates(region[r] ?? Array.Empty<Vector2>(), true);
                            var sources = new List<string>(points.Count);
                            for (int i = 0; i < points.Count; i++)
                            {
                                Vector2 a = points[i], b = points[(i + 1) % points.Count];
                                bool On(IReadOnlyList<Vector2> target) =>
                                    OnPolyline(target, wall.Closed, a, limit) && OnPolyline(target, wall.Closed, b, limit) && OnPolyline(target, wall.Closed, (a + b) / 2, limit);
                                sources.Add(On(line) ? face : other != null && On(other) ? otherFace : end);
                            }

                            loops.Add(PolygonBoolean.Oriented(new SourcedLoop(points, sources), outer: r == 0));
                        }
                    }
                }
            }

            var result = new List<WallRegion>();
            if (sample is null)
            {
                return result;
            }

            (double X0, double Y0, double X1, double Y1) box = Bounds(loops.SelectMany(l => l.Points), limit);
            List<SourcedLoop> near = cutters.Where(c => Overlaps(box, Bounds(c.Points, 0))).ToList();
            if (!PolygonBoolean.TryDifference(loops, near, out List<SourcedRegion> built, tolerance))
            {
                foreach (string id in owners)
                {
                    fallback?.Add(id);
                }

                return result;
            }

            foreach (SourcedLoop loop in built.SelectMany(r => new[] { r.Outer }.Concat(r.Holes)))
            {
                foreach (WallRegionLoop line in FinishLines(loop))
                {
                    result.Add(new WallRegion(FinishKeyOf(sample, MainType(line, types)), new List<WallRegionLoop> { line }));
                }
            }

            return result;
        }

        /// <summary>
        /// Nét trát của một vòng vùng trát: bỏ cạnh trùng mặt lõi / cột (đã có nét tường), phần còn lại = MỘT nét liền mỗi đoạn (vòng không chạm lõi = nét kín). Chiều nét giữ như
        /// vòng (ngoài lớp trát ở bên phải) để đọc lại khoảng kéo mặt trát.
        /// </summary>
        private static IEnumerable<WallRegionLoop> FinishLines(SourcedLoop loop)
        {
            int n = loop.Points.Count;
            bool[] drop = Enumerable.Range(0, n).Select(i => string.Equals(loop.Sources[i], CoreSource, StringComparison.Ordinal)).ToArray();
            if (!drop.Any(d => d))
            {
                yield return new WallRegionLoop(loop.Points.ToList(), loop.Sources.ToList(), isHole: false);
                yield break;
            }

            for (int start = 0; start < n; start++)
            {
                if (drop[start] || !drop[(start + n - 1) % n])
                {
                    continue; // không phải cạnh đầu của một đoạn liền
                }

                var points = new List<Vector2> { loop.Points[start] };
                var sources = new List<string>();
                for (int k = 0; k < n && !drop[(start + k) % n]; k++)
                {
                    points.Add(loop.Points[(start + k + 1) % n]);
                    sources.Add(loop.Sources[(start + k) % n]);
                }

                sources.Add(string.Empty);
                if (Polyline2.Length(points, false) > SnapTolerance * 2)
                {
                    yield return new WallRegionLoop(points, sources, isHole: false, open: true);
                }
            }
        }

        /// <summary>Loại trát chiếm nhiều chiều dài nhất của nét (→ layer trát).</summary>
        private static string MainType(WallRegionLoop line, IReadOnlyDictionary<string, string> types)
        {
            var lengths = new Dictionary<string, double>(StringComparer.Ordinal);
            for (int i = 0; i < line.EdgeCount; i++)
            {
                if (types.TryGetValue(line.Sources[i], out string? type))
                {
                    lengths.TryGetValue(type, out double sum);
                    lengths[type] = sum + line.Points[i].DistanceTo(line.Points[(i + 1) % line.Points.Count]);
                }
            }

            return lengths.Count > 0 ? lengths.OrderByDescending(l => l.Value).First().Key : types.Values.FirstOrDefault() ?? string.Empty;
        }

        private static (double X0, double Y0, double X1, double Y1) Bounds(IEnumerable<Vector2> points, double grow)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (Vector2 p in points)
            {
                x0 = Math.Min(x0, p.X);
                y0 = Math.Min(y0, p.Y);
                x1 = Math.Max(x1, p.X);
                y1 = Math.Max(y1, p.Y);
            }

            return (x0 - grow, y0 - grow, x1 + grow, y1 + grow);
        }

        private static bool Overlaps((double X0, double Y0, double X1, double Y1) a, (double X0, double Y0, double X1, double Y1) b) =>
            a.X0 <= b.X1 && b.X0 <= a.X1 && a.Y0 <= b.Y1 && b.Y0 <= a.Y1;

        /// <summary>Đầu vào gộp của một tường từ hình đã tính (<see cref="WallGeometry.Compute(Wall)"/> + cắt cột).</summary>
        public static WallRegionPiece PieceOf(Wall wall, WallShape shape) =>
            new WallRegionPiece(KeyOf(wall), wall.Id, shape.HatchRegions, shape.LeftEdge, shape.RightEdge, wall.Closed, (wall.NoJoin || shape.KeepApart) && !wall.IsFree);

        public static List<WallRegion> Build(IEnumerable<WallRegionPiece> pieces, double tolerance = SnapTolerance)
        {
            var result = new List<WallRegion>();
            foreach (IGrouping<string, WallRegionPiece> group in (pieces ?? Enumerable.Empty<WallRegionPiece>()).Where(p => p != null).GroupBy(p => p.Key, StringComparer.Ordinal))
            {
                result.AddRange(BuildGroup(group.Key, group.ToList(), tolerance > 0 ? tolerance : SnapTolerance));
            }

            return result;
        }

        private static List<WallRegion> BuildGroup(string key, List<WallRegionPiece> pieces, double tol)
        {
            WallRegionOverlap overlap = WallRegionOverlap.Resolve(pieces, p => LoopsOf(p, tol), tol);
            List<WallRegion> result = Join(key, overlap.Plain.SelectMany(p => LoopsOf(p, tol)).Concat(overlap.Merged), tol);
            result.AddRange(overlap.Covered.SelectMany(p => Join(key, LoopsOf(p, tol), tol)));
            return result;
        }

        /// <summary>Vòng thân một tường: biên ngoài ngược chiều kim đồng hồ, lỗ cùng chiều; mỗi cạnh nhớ mặt tường (trái / phải / đầu).</summary>
        internal static List<SourcedLoop> LoopsOf(WallRegionPiece piece, double tol = SnapTolerance)
        {
            var result = new List<SourcedLoop>();
            foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in piece.Regions)
            {
                for (int r = 0; r < region.Count; r++)
                {
                    List<Vector2> points = Polyline2.RemoveDuplicates(region[r] ?? Array.Empty<Vector2>(), true);
                    if (points.Count < 3)
                    {
                        continue;
                    }

                    double area = Polyline2.SignedArea(points);
                    if (Math.Abs(area) <= tol * tol)
                    {
                        continue;
                    }

                    bool outer = r == 0;
                    if ((outer && area < 0) || (!outer && area > 0))
                    {
                        points.Reverse();
                    }

                    result.Add(new SourcedLoop(points, points.Select((p, i) => WallRegionRoles.Source(piece.WallId, Role(piece, p, points[(i + 1) % points.Count], tol))).ToList()));
                }
            }

            return result;
        }

        /// <summary>Gộp các vòng chỉ chạm cạnh nhau thành vùng.</summary>
        private static List<WallRegion> Join(string key, IEnumerable<SourcedLoop> bodies, double tol)
        {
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
                    cell = new List<int>();
                    grid[(cx, cy)] = cell;
                }

                cell.Add(vertices.Count - 1);
                return vertices.Count - 1;
            }

            // 1. Cạnh có hướng (đỉnh đã chập).
            var edges = new List<(int A, int B, string Source)>();
            foreach (SourcedLoop body in bodies)
            {
                List<int> indices = body.Points.Select(Snap).ToList();
                for (int i = 0; i < indices.Count; i++)
                {
                    int a = indices[i];
                    int b = indices[(i + 1) % indices.Count];
                    if (a != b)
                    {
                        edges.Add((a, b, body.Sources[i]));
                    }
                }
            }

            // 2. Cắt cạnh tại đỉnh nằm trên nó (chân chữ T chạm mặt tường chính).
            var buckets = new Dictionary<(long, long), List<int>>();
            for (int i = 0; i < vertices.Count; i++)
            {
                (long, long) cell = ((long)Math.Floor(vertices[i].X / BucketSize), (long)Math.Floor(vertices[i].Y / BucketSize));
                if (!buckets.TryGetValue(cell, out List<int>? list))
                {
                    list = new List<int>();
                    buckets[cell] = list;
                }

                list.Add(i);
            }

            var split = new List<(int A, int B, string Source)>();
            foreach ((int a, int b, string source) in edges)
            {
                var segment = new Segment2(vertices[a], vertices[b]);
                double length = segment.Vector.Length;
                var inner = new List<(double T, int V)>();
                long x0 = (long)Math.Floor((Math.Min(segment.Start.X, segment.End.X) - tol) / BucketSize);
                long x1 = (long)Math.Floor((Math.Max(segment.Start.X, segment.End.X) + tol) / BucketSize);
                long y0 = (long)Math.Floor((Math.Min(segment.Start.Y, segment.End.Y) - tol) / BucketSize);
                long y1 = (long)Math.Floor((Math.Max(segment.Start.Y, segment.End.Y) + tol) / BucketSize);
                for (long cx = x0; cx <= x1; cx++)
                {
                    for (long cy = y0; cy <= y1; cy++)
                    {
                        if (!buckets.TryGetValue((cx, cy), out List<int>? list))
                        {
                            continue;
                        }

                        foreach (int v in list)
                        {
                            if (v == a || v == b || segment.DistanceTo(vertices[v]) > tol)
                            {
                                continue;
                            }

                            double t = segment.ProjectParameter(vertices[v]);
                            if (t * length > tol && (1 - t) * length > tol)
                            {
                                inner.Add((t, v));
                            }
                        }
                    }
                }

                int previous = a;
                foreach ((double _, int v) in inner.OrderBy(x => x.T))
                {
                    if (v != previous)
                    {
                        split.Add((previous, v, source));
                        previous = v;
                    }
                }

                if (previous != b)
                {
                    split.Add((previous, b, source));
                }
            }

            // 3. Bỏ cặp cạnh trùng ngược chiều (chỗ hai tường chạm nhau).
            var byKey = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < split.Count; i++)
            {
                (int, int) k = (split[i].A, split[i].B);
                if (!byKey.TryGetValue(k, out List<int>? list))
                {
                    list = new List<int>();
                    byKey[k] = list;
                }

                list.Add(i);
            }

            var removed = new bool[split.Count];
            foreach (KeyValuePair<(int, int), List<int>> forward in byKey)
            {
                if (forward.Key.Item1 > forward.Key.Item2 || !byKey.TryGetValue((forward.Key.Item2, forward.Key.Item1), out List<int>? backward))
                {
                    continue;
                }

                int pairs = Math.Min(forward.Value.Count, backward.Count);
                for (int i = 0; i < pairs; i++)
                {
                    removed[forward.Value[i]] = true;
                    removed[backward[i]] = true;
                }
            }

            // 4. Nối cạnh còn lại thành vòng; đỉnh nhiều nhánh → rẽ phải nhất (tách vùng chạm nhau tại một đỉnh).
            var outgoing = new Dictionary<int, List<int>>();
            for (int i = 0; i < split.Count; i++)
            {
                if (removed[i])
                {
                    continue;
                }

                if (!outgoing.TryGetValue(split[i].A, out List<int>? list))
                {
                    list = new List<int>();
                    outgoing[split[i].A] = list;
                }

                list.Add(i);
            }

            var used = new bool[split.Count];
            var loops = new List<WallRegionLoop>();
            for (int start = 0; start < split.Count; start++)
            {
                if (removed[start] || used[start])
                {
                    continue;
                }

                var points = new List<Vector2>();
                var sources = new List<string>();
                int current = start;
                bool closed = false;
                for (int guard = 0; guard <= split.Count; guard++)
                {
                    used[current] = true;
                    points.Add(vertices[split[current].A]);
                    sources.Add(split[current].Source);
                    int v = split[current].B;
                    if (v == split[start].A)
                    {
                        closed = true;
                        break;
                    }

                    Vector2 incoming = vertices[v] - vertices[split[current].A];
                    int next = -1;
                    double best = double.MaxValue;
                    foreach (int candidate in outgoing.TryGetValue(v, out List<int>? list) ? list : new List<int>())
                    {
                        if (used[candidate])
                        {
                            continue;
                        }

                        Vector2 outgoingDir = vertices[split[candidate].B] - vertices[v];
                        double turn = Math.Atan2(incoming.Cross(outgoingDir), incoming.Dot(outgoingDir));
                        if (turn < best)
                        {
                            best = turn;
                            next = candidate;
                        }
                    }

                    if (next < 0)
                    {
                        break;
                    }

                    current = next;
                }

                if (!closed || points.Count < 3)
                {
                    continue;
                }

                Simplify(points, sources);
                double area = Polyline2.SignedArea(points);
                if (points.Count >= 3 && Math.Abs(area) > tol * tol)
                {
                    loops.Add(new WallRegionLoop(points, sources, area < 0));
                }
            }

            // 5. Lỗ vào vùng ngoài nhỏ nhất chứa nó.
            List<WallRegionLoop> outers = loops.Where(l => !l.IsHole).OrderBy(l => Math.Abs(Polyline2.SignedArea(l.Points))).ToList();
            var holesOf = outers.ToDictionary(o => o, o => new List<WallRegionLoop>());
            foreach (WallRegionLoop hole in loops.Where(l => l.IsHole))
            {
                Vector2 probe = InnerProbe(hole);
                WallRegionLoop? owner = outers.FirstOrDefault(o => Contains(o.Points, probe));
                if (owner != null)
                {
                    holesOf[owner].Add(hole);
                }
            }

            return outers
                .OrderByDescending(o => Math.Abs(Polyline2.SignedArea(o.Points)))
                .Select(o => new WallRegion(key, new List<WallRegionLoop> { o }.Concat(holesOf[o]).ToList()))
                .ToList();
        }

        /// <summary>Cạnh nằm trên mặt trái / phải của tường (cả hai đầu cách mép dưới dung sai) hay là đầu / má cửa / chỗ cắt.</summary>
        private static string Role(WallRegionPiece piece, Vector2 a, Vector2 b, double tol)
        {
            double limit = tol * 2;
            if (OnPolyline(piece.LeftEdge, piece.Closed, a, limit) && OnPolyline(piece.LeftEdge, piece.Closed, b, limit) && OnPolyline(piece.LeftEdge, piece.Closed, (a + b) / 2, limit))
            {
                return WallRegionRoles.Left;
            }

            if (OnPolyline(piece.RightEdge, piece.Closed, a, limit) && OnPolyline(piece.RightEdge, piece.Closed, b, limit) && OnPolyline(piece.RightEdge, piece.Closed, (a + b) / 2, limit))
            {
                return WallRegionRoles.Right;
            }

            return WallRegionRoles.End;
        }

        private static bool OnPolyline(IReadOnlyList<Vector2> line, bool closed, Vector2 p, double limit)
        {
            for (int i = 0; i + 1 < line.Count; i++)
            {
                if (new Segment2(line[i], line[i + 1]).DistanceTo(p) <= limit)
                {
                    return true;
                }
            }

            // Mép tường kín: đoạn cuối nối về đầu.
            return closed && line.Count > 2 && new Segment2(line[line.Count - 1], line[0]).DistanceTo(p) <= limit;
        }

        /// <summary>Bỏ đỉnh thẳng hàng giữa hai cạnh cùng nguồn (cạnh bị cắt rồi còn lại liền nhau).</summary>
        private static void Simplify(List<Vector2> points, List<string> sources)
        {
            bool changed = true;
            while (changed && points.Count > 3)
            {
                changed = false;
                for (int i = 0; i < points.Count && points.Count > 3; i++)
                {
                    int prev = (i - 1 + points.Count) % points.Count;
                    int next = (i + 1) % points.Count;
                    if (!string.Equals(sources[prev], sources[i], StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var chord = new Segment2(points[prev], points[next]);
                    if (chord.Vector.Length > Tolerance.Length && chord.DistanceTo(points[i]) <= 1e-3)
                    {
                        points.RemoveAt(i);
                        sources.RemoveAt(i);
                        changed = true;
                        i--;
                    }
                }
            }
        }

        /// <summary>Điểm hơi lệch vào trong lỗ (lỗ cùng chiều kim đồng hồ → bên phải cạnh đầu) — tránh nằm đúng biên vùng ngoài.</summary>
        private static Vector2 InnerProbe(WallRegionLoop hole)
        {
            var first = new Segment2(hole.Points[0], hole.Points[1 % hole.Points.Count]);
            return first.PointAt(0.5) - (first.LeftNormal * Math.Min(1.0, first.Vector.Length * 0.01));
        }

        /// <summary>Điểm trong đa giác (tia ngang).</summary>
        internal static bool Contains(IReadOnlyList<Vector2> polygon, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < ((b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y)) + a.X)
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }
}
