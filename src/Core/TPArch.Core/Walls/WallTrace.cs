using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một tường dò được từ nét rời: tim từ <see cref="Start"/> tới <see cref="End"/>, bề dày giữ đúng khoảng cách hai mặt nét gốc (số lẻ giữ nguyên).</summary>
    public sealed class TracedWall
    {
        public TracedWall(Vector2 start, Vector2 end, double thickness)
        {
            Start = start;
            End = end;
            Thickness = thickness;
        }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public double Thickness { get; }

        public double Length => Start.DistanceTo(End);

        public override string ToString() => $"{Start} → {End} dày {Thickness:0.###}";
    }

    /// <summary>Kết quả dò tường: tường dò được + mặt nét không thuộc tường nào (dài hơn bề dày tối đa — hình đặc biệt / nét lạ, tool báo và GIỮ nét gốc ở đó).</summary>
    public sealed class WallTraceResult
    {
        public List<TracedWall> Walls { get; } = new List<TracedWall>();

        public List<Segment2> Unused { get; } = new List<Segment2>();

        /// <summary>
        /// Vùng tường HÌNH TỰ DO (người dùng chốt 30/11 — tường vát / hình đặc biệt "bám theo nét gốc"): phần vùng hatch tường của đối tác không thuộc dải tường dày đều nào (vd. tường
        /// mặt tiền mặt trong thẳng, mặt ngoài xiên). Đường bao kín, toạ độ thật — tool vẽ thành tường vùng tự do.
        /// </summary>
        public List<List<Vector2>> Regions { get; } = new List<List<Vector2>>();

        /// <summary>Vùng hatch tường (chỉ số trong danh sách đưa vào) mà mỗi vùng tự do lấy ra — hatch đó GIỮ tới khi tool vẽ tường vùng tự do; hatch khác đã thành tường, xóa được.</summary>
        public List<HashSet<int>> RegionAreas { get; } = new List<HashSet<int>>();

        /// <summary>Số nét đối tác đã nắn (hở / lệch / xiên ≤ dung sai — <see cref="LineSnap"/>) trước khi dò.</summary>
        public int Adjusted { get; set; }

        /// <summary>Số vùng tự do dựng theo NÉT (ô kín của nét); còn lại dựng theo hatch vì nét không khép kín.</summary>
        public int RegionsFromLines { get; set; }

        internal LineSnapResult? Snap { get; set; }

        /// <summary>
        /// Nét gốc <paramref name="face"/> sau khi nắn (đầu nét theo <see cref="LineSnapResult.Map"/>) — xét "đã chuẩn hóa → xóa" trên nét ĐÃ NẮN (thử AutoCAD 01/12: mặt trong
        /// tường sau xiên 2,8 mm bị giữ lại vì đầu xa lệch quá dung sai so với tường đã nắn thẳng).
        /// </summary>
        public Segment2 Snapped(Segment2 face) => Snap is null ? face : new Segment2(Snap.Map(face.Start), Snap.Map(face.End));
    }

    /// <summary>
    /// Dò tường từ NÉT RỜI của mặt bằng đối tác (spec <c>docs/specs/project/xref-normalize.md</c>, chặng X2): nét mặt tường (đường, cạnh polyline) trên các layer người dùng pick → mọi
    /// cặp nét song song cách nhau trong [<see cref="MinThickness"/>, <see cref="MaxThickness"/>] mà không có nét song song nào nằm giữa = một dải tường (tim giữa hai nét, bề dày =
    /// khoảng cách — giữ số lẻ, câu 5). Dải cùng đường tim + cùng bề dày nối liền thì gộp; hở ở chỗ có cửa (điểm block cửa nằm trong khe) thì nối qua; đầu dải chạm mặt dải khác
    /// (góc L / T / chữ thập) kéo tới tim dải đó để tường tool nối góc kín (bộ nối góc của tool lo phần còn lại). Thuần hình học — không biết layer / block.
    /// </summary>
    public static class WallTrace
    {
        /// <summary>Bề dày tường nhỏ nhất / lớn nhất được nhận (mm) — hai nét gần hơn là nét đôi / lớp hoàn thiện, xa hơn là hai tường khác nhau qua phòng.</summary>
        public const double MinThickness = 50;

        public const double MaxThickness = 450;

        /// <summary>Khe cửa nối qua được tối đa (mm).</summary>
        public const double MaxOpening = 3500;

        /// <summary>Lệch hướng cho phép giữa hai nét "song song" (sin góc).</summary>
        private const double Parallel = 0.003;

        /// <summary>Hai mặt tường lệch hướng tối đa (sin góc, ~0,7°) mà vẫn ghép thành một dải — đối tác vẽ tường xiên không song song (ảnh 02/12, lượt 5).</summary>
        private const double MaxSkew = 0.012;

        /// <summary>Bề dày hai đầu đoạn chung chênh tối đa (mm) khi ghép hai mặt gần song song.</summary>
        private const double MaxTaper = 12;

        /// <summary>Sai số vị trí khi gộp nét trùng / dải cùng tim (mm).</summary>
        private const double Snap = 1.0;

        /// <summary>Đoạn dải ngắn hơn bỏ qua (mm) — mẩu thừa ở góc.</summary>
        private const double MinPiece = 20;

        /// <param name="faces">Nét mặt tường (đường, cạnh polyline) trên các layer tường người dùng pick.</param>
        /// <param name="openingPoints">Điểm chèn block cửa — khe tường có điểm cửa thì nối qua.</param>
        /// <param name="wallAreas">Vùng hatch tường của đối tác (nếu có, người dùng pick layer hatch tường): dải có tim nằm ngoài mọi vùng → không phải tường (khoảng rỗng hộp
        /// kỹ thuật, khe giữa hai tường — thử file thật 30/11). Rỗng = không lọc.</param>
        public static WallTraceResult Trace(IEnumerable<Segment2> faces, IEnumerable<Vector2>? openingPoints = null, IEnumerable<IReadOnlyList<Vector2>>? wallAreas = null)
        {
            var result = new WallTraceResult();
            // Nắn nét trước (người dùng 01/12): hở / lệch / xiên nhỏ → bắt đúng nét gốc, tránh tường lệch 1,4 mm, dày 199,838…
            LineSnapResult snap = LineSnap.Snap(faces ?? Enumerable.Empty<Segment2>());
            List<Segment2> snapped = snap.Segments;
            result.Adjusted = snap.Adjusted;
            result.Snap = snap;
            List<Line> lines = MergeCollinear(snapped);
            List<Vector2> openings = (openingPoints ?? Enumerable.Empty<Vector2>()).ToList();
            // Hatch đối tác bám nét gốc (cả nét xiên) → đổi đỉnh hatch theo nét đã nắn: hatch chỉ là ranh "ô nào là tường", hình theo NÉT đã chuẩn hóa (người dùng 01/12).
            List<IReadOnlyList<Vector2>> areas = (wallAreas ?? Enumerable.Empty<IReadOnlyList<Vector2>>()).Where(a => a != null && a.Count >= 3)
                .Select(a => (IReadOnlyList<Vector2>)a.Select(snap.Map).ToList()).ToList();

            var strips = new List<Strip>();
            foreach (Line line in lines)
            {
                strips.AddRange(StripsFrom(line, lines, 1));
                strips.AddRange(StripsFrom(line, lines, -1)); // hai phía: nét gần song song có thể chuẩn hóa ngược chiều (thử file thật — tường sau lệch 2,8 mm)
            }

            strips = MergeStrips(strips);
            if (areas.Count > 0)
            {
                strips = strips.Where(s => InAreas(s, areas)).ToList();
            }

            strips = DropCrossPieces(strips);
            strips = BridgeOpenings(strips, openings);
            ExtendToJunctions(strips);
            strips = MergeStrips(strips);

            foreach (Strip strip in strips.Where(s => s.B - s.A >= MinPiece))
            {
                result.Walls.Add(new TracedWall(strip.Point(strip.A), strip.Point(strip.B), Math.Round(strip.T, 3)));
            }

            // Vùng tự do: ưu tiên ô kín của NÉT (hatch chỉ để biết ô nào là tường); phần hatch nét không khép kín thì dựng theo hatch như trước.
            foreach ((List<Vector2> region, HashSet<int> from) in LineRegions(snapped, areas, strips))
            {
                result.Regions.Add(region);
                result.RegionAreas.Add(from);
                result.RegionsFromLines++;
            }

            foreach ((List<Vector2> region, HashSet<int> from) in FreeRegions(areas, strips, result.Regions.ToList(), snapped))
            {
                result.Regions.Add(region);
                result.RegionAreas.Add(from);
            }

            for (int i = 0; i < result.Regions.Count; i++)
            {
                result.Regions[i] = OnGrid(result.Regions[i], snap.OriginX, snap.OriginY);
            }

            foreach (Line line in lines.Where(l => l.B - l.A > MaxThickness && l.Used < (l.B - l.A) / 2))
            {
                result.Unused.Add(new Segment2(line.Point(line.A), line.Point(line.B)));
            }

            return result;
        }

        /// <summary>
        /// Nét gốc <paramref name="face"/> nằm trọn trong phần đã chuẩn hóa — HỢP các tường dò được (thân tường nới nửa bề dày ở hai đầu — gồm nét đầu tường, góc) và các vùng
        /// tường tự do <paramref name="regions"/> (trong hoặc trên biên) → xóa được (câu 2). Nét dài chạy qua nhiều tường (mặt ngoài liền cả dãy) cũng tính (thử file thật 01/12:
        /// trước chỉ xét từng tường → nét đó còn lại đè lên tường tool). Nét có đoạn nằm ngoài (nét lạ) → giữ.
        /// </summary>
        public static bool Covered(IEnumerable<TracedWall> walls, Segment2 face, double tolerance = Tolerance.Draft) => Covered(walls, null, face, tolerance);

        public static bool Covered(IEnumerable<TracedWall> walls, IEnumerable<IReadOnlyList<Vector2>>? regions, Segment2 face, double tolerance = Tolerance.Draft)
        {
            var boxes = new List<(Vector2 Start, Vector2 U, Vector2 N, double Length, double Half)>();
            foreach (TracedWall wall in walls ?? Enumerable.Empty<TracedWall>())
            {
                double length = wall.Length;
                if (length >= Tolerance.Length)
                {
                    Vector2 u = (wall.End - wall.Start) / length;
                    boxes.Add((wall.Start, u, new Vector2(-u.Y, u.X), length, (wall.Thickness / 2) + tolerance));
                }
            }

            List<IReadOnlyList<Vector2>> loops = (regions ?? Enumerable.Empty<IReadOnlyList<Vector2>>()).Where(r => r != null && r.Count >= 3).ToList();
            bool Inside(Vector2 p)
            {
                foreach ((Vector2 start, Vector2 u, Vector2 n, double length, double half) in boxes)
                {
                    double along = (p - start).Dot(u), across = (p - start).Dot(n);
                    if (along >= -half && along <= length + half && Math.Abs(across) <= half)
                    {
                        return true;
                    }
                }

                foreach (IReadOnlyList<Vector2> loop in loops)
                {
                    if (PolygonClip.Contains(loop, p) || Enumerable.Range(0, loop.Count).Any(i => new Segment2(loop[i], loop[(i + 1) % loop.Count]).DistanceTo(p) <= tolerance))
                    {
                        return true;
                    }
                }

                return false;
            }

            int steps = Math.Max(1, (int)Math.Ceiling(face.Length / 20));
            for (int i = 0; i <= steps; i++)
            {
                if (!Inside(face.Start + (face.Vector * ((double)i / steps))))
                {
                    return false;
                }
            }

            return boxes.Count > 0 || loops.Count > 0;
        }

        /// <summary>Đường thẳng vô hạn hướng <see cref="U"/> (chuẩn hóa: góc trong [0, π)), vị trí ngang <see cref="C"/> = p·N, khoảng dọc [<see cref="A"/>, <see cref="B"/>] = p·U.</summary>
        private sealed class Line
        {
            public Vector2 U;
            public Vector2 N;
            public double C;
            public double A;
            public double B;
            public double Used;

            public Vector2 Point(double t) => (U * t) + (N * C);
        }

        /// <summary>Dải tường: tim ở vị trí ngang <see cref="C"/>, dày <see cref="T"/>, dọc [<see cref="A"/>, <see cref="B"/>].</summary>
        private sealed class Strip
        {
            public Vector2 U;
            public Vector2 N;
            public double C;
            public double T;
            public double A;
            public double B;

            /// <summary>Hai nét mặt của dải chạy tới đâu (dọc, khung dải) — nét mặt chạy QUA đầu dải là dấu hiệu dải còn tiếp ở chỗ giao (thử file thật 01/12).</summary>
            public double LineA;
            public double LineB;

            public Vector2 Point(double t) => (U * t) + (N * C);
        }

        private static (Vector2 U, Vector2 N) Frame(Vector2 direction)
        {
            Vector2 u = direction.Normalized();
            if (u.Y < -Tolerance.Unit || (Math.Abs(u.Y) <= Tolerance.Unit && u.X < 0))
            {
                u = u * -1; // góc trong [0, π): hai nét ngược chiều cùng một khung
            }

            return (u, new Vector2(-u.Y, u.X));
        }

        private static bool SameDirection(Vector2 a, Vector2 b) => Math.Abs(a.Cross(b)) <= Parallel;

        /// <summary>Nét → đường thẳng; nét trùng / chồng (file đối tác hay vẽ đè, polyline cạnh trùng) gộp thành một.</summary>
        private static List<Line> MergeCollinear(IEnumerable<Segment2> faces)
        {
            var raw = new List<Line>();
            foreach (Segment2 face in faces ?? Enumerable.Empty<Segment2>())
            {
                if (face.Length < Snap)
                {
                    continue;
                }

                (Vector2 u, Vector2 n) = Frame(face.Vector);
                double t0 = face.Start.Dot(u), t1 = face.End.Dot(u);
                raw.Add(new Line { U = u, N = n, C = ((face.Start + face.End) / 2).Dot(n), A = Math.Min(t0, t1), B = Math.Max(t0, t1) });
            }

            var merged = new List<Line>();
            foreach (Line line in raw.OrderBy(l => Math.Atan2(l.U.Y, l.U.X)).ThenBy(l => l.C).ThenBy(l => l.A))
            {
                Line? host = merged.LastOrDefault(m => SameDirection(m.U, line.U) && Math.Abs(m.C - Cross(line, m)) <= Snap && line.A <= m.B + Snap
                    && line.B >= m.A - Snap);
                if (host != null)
                {
                    host.A = Math.Min(host.A, Along(line, host, line.A));
                    host.B = Math.Max(host.B, Along(line, host, line.B));
                    continue;
                }

                merged.Add(line);
            }

            return merged;
        }

        /// <summary>Vị trí ngang của <paramref name="line"/> trong khung của <paramref name="frame"/>.</summary>
        private static double Cross(Line line, Line frame) => line.Point((line.A + line.B) / 2).Dot(frame.N);

        private static double Along(Line line, Line frame, double t) => line.Point(t).Dot(frame.U);

        /// <summary>
        /// Dải tường từ một nét về phía +N: nét song song gần nhất phủ từng đoạn của nét này (gần trước, phần còn hở xét nét xa hơn), cách trong khoảng bề dày → dải. Mỗi cặp chỉ
        /// sinh một lần (từ nét phía −N).
        /// </summary>
        private static IEnumerable<Strip> StripsFrom(Line line, List<Line> lines, int side)
        {
            var open = new List<(double A, double B)> { (line.A, line.B) };
            var others = lines.Where(o => !ReferenceEquals(o, line) && Math.Abs(o.U.Cross(line.U)) <= MaxSkew)
                .Select(o => (Line: o, D: side * (Cross(o, line) - line.C)))
                .Where(x => x.D > Snap && x.D <= MaxThickness + Snap)
                .OrderBy(x => x.D)
                .ToList();
            foreach ((Line other, double d) in others)
            {
                double oa = Math.Min(Along(other, line, other.A), Along(other, line, other.B));
                double ob = Math.Max(Along(other, line, other.A), Along(other, line, other.B));
                var next = new List<(double A, double B)>();
                bool skew = !SameDirection(other.U, line.U);
                foreach ((double a, double b) in open)
                {
                    double from = Math.Max(a, oa), to = Math.Min(b, ob);
                    if (to - from < MinPiece || (skew && (d < MinThickness - Snap || Math.Abs(line.U.Cross(other.U)) * (to - from) > MaxTaper)))
                    {
                        next.Add((a, b)); // nét lệch hướng quá / quá gần: không ghép, không che
                        continue;
                    }

                    if (skew)
                    {
                        yield return Skewed(line, other, from, to, oa, ob);
                        line.Used += to - from;
                        other.Used += to - from;
                    }
                    else if (d >= MinThickness - Snap)
                    {
                        // Bề dày về bội 5 mm khi lệch ≤ 4 mm (người dùng 16/12: "tường dày 98, 99, 97 phải là 100"), giữ MẶT THẲNG HÀNG với tường bên cạnh (spec deploy-precision P3).
                        double t = LineSnap.Round(d);
                        yield return new Strip
                        {
                            U = line.U, N = line.N, C = line.C + (side * KeptFaceCenter(d, t, line.A, line.B, oa, ob, from, to)), T = t, A = from, B = to,
                            LineA = Math.Min(line.A, oa), LineB = Math.Max(line.B, ob),
                        };
                        line.Used += to - from;
                        other.Used += to - from;
                    }

                    // Nét gần hơn bề dày tối thiểu (nét đôi, lớp hoàn thiện) vẫn che: không ghép xuyên qua nó sang nét xa hơn.
                    if (from - a >= MinPiece)
                    {
                        next.Add((a, from));
                    }

                    if (b - to >= MinPiece)
                    {
                        next.Add((to, b));
                    }
                }

                open = next;
                if (open.Count == 0)
                {
                    yield break;
                }
            }
        }

        /// <summary>
        /// Tim dải (khoảng cách từ mặt <c>line</c>, về phía mặt kia) khi bề dày đo <paramref name="measured"/> làm tròn thành <paramref name="rounded"/> (spec deploy-precision P3, 16/12):
        /// mặt nào chạy DÀI QUA đoạn dải (thẳng hàng với tường / mặt phòng bên cạnh — nét gộp chung) mà mặt kia không → giữ mặt đó, đổi phía còn lại; cả hai / không mặt nào →
        /// giữ tim. Bề dày không đổi → tim giữa.
        /// </summary>
        public static double KeptFaceCenter(double measured, double rounded, double lineA, double lineB, double otherA, double otherB, double from, double to)
        {
            if (Math.Abs(measured - rounded) < 1e-9)
            {
                return measured / 2;
            }

            bool lineRuns = lineA < from - MinPiece || lineB > to + MinPiece;
            bool otherRuns = otherA < from - MinPiece || otherB > to + MinPiece;
            if (lineRuns && !otherRuns)
            {
                return rounded / 2; // giữ mặt line
            }

            if (otherRuns && !lineRuns)
            {
                return measured - (rounded / 2); // giữ mặt kia
            }

            return measured / 2;
        }

        /// <summary>
        /// Dải từ hai nét mặt GẦN song song (đối tác vẽ tường xiên từng đoạn, hai mặt lệch nhau 0,3–0,7° — ảnh 02/12, lượt 5: ba cửa sổ trên tường xiên không chuẩn hóa được vì đoạn tường
        /// giữa chúng thành vùng tự do): tim theo phân giác hai nét, qua trung điểm đoạn chung, bề dày đo ở giữa (làm tròn như dải thường). Tường tool thẳng đều — mặt lệch nét
        /// gốc tối đa nửa độ côn (≤ <see cref="MaxTaper"/> / 2).
        /// </summary>
        private static Strip Skewed(Line line, Line other, double from, double to, double oa, double ob)
        {
            Vector2 p1 = line.Point((from + to) / 2);
            Vector2 o0 = other.Point(other.A);
            Vector2 p2 = o0 + (other.U * (p1 - o0).Dot(other.U));
            (Vector2 u, Vector2 n) = Frame(line.U + (other.U.Dot(line.U) < 0 ? other.U * -1 : other.U));
            double a = line.Point(from).Dot(u), b = line.Point(to).Dot(u);
            double la = line.Point(Math.Min(line.A, oa)).Dot(u), lb = line.Point(Math.Max(line.B, ob)).Dot(u);
            return new Strip
            {
                U = u, N = n, C = ((p1 + p2) / 2).Dot(n), T = LineSnap.Round(p1.DistanceTo(p2)), A = Math.Min(a, b), B = Math.Max(a, b), LineA = Math.Min(la, lb), LineB = Math.Max(la, lb),
            };
        }

        /// <summary>Vùng tự do nhỏ hơn thì bỏ (mm²) — góc vuông còn hở ở chỗ hai tường gặp nhau, mẩu nét lệch.</summary>
        public const double MinRegionArea = 10000;

        /// <summary>
        /// Tường vùng tự do THEO NÉT: chia mặt phẳng bằng nét đã nắn (<see cref="LineFaces"/>) → ô nằm trong hatch tường (≥ 90 % điểm thử) mà không thuộc dải tường dày đều (dưới 50 %)
        /// → gộp ô kề nhau theo cạnh chung → đường bao. Ô có đảo nét bên trong / vùng gộp có lỗ → bỏ (đường hatch lo).
        /// </summary>
        private static IEnumerable<(List<Vector2> Region, HashSet<int> From)> LineRegions(List<Segment2> faces, List<IReadOnlyList<Vector2>> areas, List<Strip> strips)
        {
            if (areas.Count == 0)
            {
                yield break;
            }

            LineFaces graph = LineFaces.Build(faces);
            var picked = new List<LineFace>();
            var sources = new Dictionary<int, HashSet<int>>();
            foreach (LineFace face in graph.Faces)
            {
                if (face.Holes.Count > 0 || face.Area < 100)
                {
                    continue;
                }

                List<Vector2> samples = Samples(face.Outer);
                if (samples.Count == 0)
                {
                    continue;
                }

                int inHatch = 0, inStrip = 0;
                var from = new HashSet<int>();
                foreach (Vector2 p in samples)
                {
                    bool hit = false;
                    for (int a = 0; a < areas.Count; a++)
                    {
                        if (PolygonClip.Contains(areas[a], p))
                        {
                            hit = true;
                            from.Add(a);
                        }
                    }

                    inHatch += hit ? 1 : 0;
                    inStrip += strips.Any(s => InStrip(s, p)) ? 1 : 0;
                }

                // Ô gần như kín hatch mới dựng theo nét. Ô chỉ khép nhờ nét KHÔNG phải tường (cột trong block — ảnh người dùng 02/12: ô "gờ chữ L + hốc 100 × 100 + đỉnh cột"
                // 63 % hatch bị đắp kín cả hốc) → để đường hatch dựng đúng phần có hatch.
                if (inHatch >= 0.9 * samples.Count && inStrip < 0.5 * samples.Count)
                {
                    picked.Add(face);
                    sources[face.Index] = from;
                }
            }

            if (picked.Count == 0)
            {
                yield break;
            }

            List<List<Vector2>> loops = graph.Union(picked.Select(f => f.Index));
            List<List<Vector2>> holes = loops.Where(l => Polyline2.SignedArea(l) < 0).ToList();
            foreach (List<Vector2> outer in loops.Where(l => Polyline2.SignedArea(l) > 0))
            {
                if (holes.Any(h => h.Any(p => PolygonClip.Contains(outer, p) && !outer.Any(q => q.DistanceTo(p) < 1e-3))))
                {
                    continue; // vùng có lỗ → để đường hatch lo
                }

                double area = Polyline2.SignedArea(outer);
                double perimeter = Polyline2.Length(outer, true);
                if (area < MinRegionArea || perimeter <= 0 || 2 * area / perimeter < 15)
                {
                    continue;
                }

                var from = new HashSet<int>();
                foreach (LineFace face in picked.Where(f => Samples(f.Outer).Take(1).Any(p => PolygonClip.Contains(outer, p))))
                {
                    from.UnionWith(sources[face.Index]);
                }

                // Ô nét thông sang dải tường dày đều (vách 100 hở đáy nhập vào ô mặt tiền — ảnh người dùng 02/12: vùng tự do chồng lên vách → vách không hợp khối, dời cửa trên vách
                // còn hatch vùng tự do) → trừ dải tường; vùng chỉ còn phần không thuộc tường nào, chạm tường theo mặt.
                if (!PolygonBoolean.TryDifference(new[] { PolygonBoolean.Oriented(new SourcedLoop(outer, "net"), true) }, StripCutters(strips), out List<SourcedRegion> rest))
                {
                    yield return (outer, from);
                    continue;
                }

                foreach (SourcedRegion piece in rest.SelectMany(r => SplitHoles(r)))
                {
                    if (Thick(piece.Outer.Points))
                    {
                        yield return (Polyline2.RemoveDuplicates(SnapToStrips(piece.Outer.Points, strips), true), from);
                    }
                }
            }
        }

        /// <summary>
        /// Cạnh gần thẳng trục (lệch ≤ 0,5 mm suốt cạnh) của vùng tự do → đúng lưới 1 mm như mặt tường (người dùng 02/12: không còn phần thập phân — đỉnh 108299,91 lẻ ra do hatch
        /// lệch 0,16 mm). Cạnh xiên giữ; đỉnh chung với cạnh xiên dời ≤ 0,5 mm.
        /// </summary>
        private static List<Vector2> OnGrid(List<Vector2> loop, double originX, double originY)
        {
            var points = loop.ToList();
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % n];
                double dx = Math.Abs(b.X - a.X), dy = Math.Abs(b.Y - a.Y);
                if (dy <= 0.5 && dx > 10 * dy)
                {
                    double y = UnitGrid.Round((a.Y + b.Y) / 2, originY);
                    points[i] = new Vector2(a.X, y);
                    points[(i + 1) % n] = new Vector2(b.X, y);
                }
                else if (dx <= 0.5 && dy > 10 * dx)
                {
                    double x = UnitGrid.Round((a.X + b.X) / 2, originX);
                    points[i] = new Vector2(x, a.Y);
                    points[(i + 1) % n] = new Vector2(x, b.Y);
                }
            }

            return Polyline2.RemoveDuplicates(points, true);
        }

        /// <summary>Đủ lớn (≥ <see cref="MinRegionArea"/>) và đủ dày (2 × diện tích / chu vi ≥ 15 mm) để là tường — không phải mẩu thừa ở mép dải.</summary>
        private static bool Thick(IReadOnlyList<Vector2> loop)
        {
            double area = Math.Abs(Polyline2.SignedArea(loop));
            double perimeter = Polyline2.Length(loop, true);
            return area >= MinRegionArea && perimeter > 0 && 2 * area / perimeter >= 15;
        }

        /// <summary>Dao cắt = hình chữ nhật mỗi dải tường nới <see cref="Snap"/> (chừa sai số; đỉnh vùng sau đó kéo về đúng cạnh dải — <see cref="SnapToStrips"/>).</summary>
        private static List<SourcedLoop> StripCutters(List<Strip> strips) => strips.Select(s => new SourcedLoop(new List<Vector2>
        {
            s.Point(s.A) - (s.N * ((s.T / 2) + Snap)) - (s.U * Snap),
            s.Point(s.B) - (s.N * ((s.T / 2) + Snap)) + (s.U * Snap),
            s.Point(s.B) + (s.N * ((s.T / 2) + Snap)) + (s.U * Snap),
            s.Point(s.A) + (s.N * ((s.T / 2) + Snap)) - (s.U * Snap),
        }, "dai")).ToList();

        /// <summary>
        /// Vùng có lỗ → các mảnh KHÔNG lỗ, cắt thẳng qua giữa lỗ (cắt đứng khi vùng bè ngang, cắt ngang khi vùng cao): tường vùng tự do chỉ là MỘT đường bao, vùng gộp của tool
        /// ghép các mảnh lại nên lỗ vẫn trống (ảnh người dùng 02/12: hốc 100 × 100 cạnh cột góc phải bị lấp vì trước chỉ lấy biên ngoài). Thuần.
        /// </summary>
        internal static List<SourcedRegion> SplitHoles(SourcedRegion region, int depth = 0)
        {
            if (region.Holes.Count == 0 || depth > 8)
            {
                return new List<SourcedRegion> { region };
            }

            List<Vector2> outer = region.Outer.Points, hole = region.Holes[0].Points;
            double x0 = outer.Min(p => p.X) - 10, x1 = outer.Max(p => p.X) + 10, y0 = outer.Min(p => p.Y) - 10, y1 = outer.Max(p => p.Y) + 10;
            double cx = (hole.Min(p => p.X) + hole.Max(p => p.X)) / 2, cy = (hole.Min(p => p.Y) + hole.Max(p => p.Y)) / 2;
            bool vertical = (y1 - y0) <= (x1 - x0);
            List<SourcedLoop> Box(double a0, double b0, double a1, double b1) => new List<SourcedLoop>
            {
                new SourcedLoop(new List<Vector2> { new Vector2(a0, b0), new Vector2(a1, b0), new Vector2(a1, b1), new Vector2(a0, b1) }, "cat"),
            };
            List<SourcedLoop> subject = new[] { PolygonBoolean.Oriented(region.Outer, true) }.Concat(region.Holes.Select(h => PolygonBoolean.Oriented(h, false))).ToList();
            var pieces = new List<SourcedRegion>();
            foreach (List<SourcedLoop> cutter in vertical
                ? new[] { Box(cx, y0, x1, y1), Box(x0, y0, cx, y1) }
                : new[] { Box(x0, cy, x1, y1), Box(x0, y0, x1, cy) })
            {
                if (!PolygonBoolean.TryDifference(subject, cutter, out List<SourcedRegion> part))
                {
                    return new List<SourcedRegion> { region };
                }

                pieces.AddRange(part);
            }

            return pieces.SelectMany(p => SplitHoles(p, depth + 1)).ToList();
        }

        /// <summary>
        /// Vùng dựng theo HATCH phải có nét tường đối tác bao quanh: phần biên không nằm trên cạnh dải tường / vùng đã dựng (chỗ vùng chạm tường) thì ≥ 40 % phải nằm trên nét
        /// mặt tường (≤ 2 mm) — phần còn lại cho chỗ giáp cột (gờ trên đỉnh cột: một nửa biên là đỉnh cột) (nét cột nằm trong block, chưa phải nét tường). Hatch đặc che nét (hatch đen chồng ra ngoài tường — ảnh người dùng 02/12: tool đắp thành hộp lồi dưới tường) không có nét bao → bỏ.
        /// </summary>
        private static bool LinedBoundary(IReadOnlyList<Vector2> loop, List<Segment2> faces, List<Segment2> inner)
        {
            const double near = 2, step = 20;
            double free = 0, lined = 0;
            foreach (Segment2 edge in Polyline2.Segments(loop.ToList(), true))
            {
                int n = Math.Max(1, (int)Math.Ceiling(edge.Length / step));
                double piece = edge.Length / n;
                for (int k = 0; k < n; k++)
                {
                    Vector2 p = edge.Start + (edge.Vector * ((k + 0.5) / n));
                    if (inner.Any(e => e.DistanceTo(p) <= near))
                    {
                        continue;
                    }

                    free += piece;
                    lined += faces.Any(f => f.DistanceTo(p) <= near) ? piece : 0;
                }
            }

            return free < 1 || lined >= 0.4 * free;
        }

        /// <summary>Điểm thử trong đa giác: lưới 16 × 16 trên khung bao, giữ điểm nằm trong.</summary>
        private static List<Vector2> Samples(IReadOnlyList<Vector2> polygon)
        {
            double x0 = polygon.Min(p => p.X), x1 = polygon.Max(p => p.X), y0 = polygon.Min(p => p.Y), y1 = polygon.Max(p => p.Y);
            var result = new List<Vector2>();
            const int steps = 16;
            for (int i = 0; i < steps; i++)
            {
                for (int j = 0; j < steps; j++)
                {
                    var p = new Vector2(x0 + ((x1 - x0) * (i + 0.5) / steps), y0 + ((y1 - y0) * (j + 0.5) / steps));
                    if (PolygonClip.Contains(polygon, p))
                    {
                        result.Add(p);
                    }
                }
            }

            return result;
        }

        private static bool InStrip(Strip strip, Vector2 p)
        {
            double along = p.Dot(strip.U), across = p.Dot(strip.N);
            return along >= strip.A - Snap && along <= strip.B + Snap && Math.Abs(across - strip.C) <= (strip.T / 2) + Snap;
        }

        /// <summary>Vùng hatch tường trừ đi hình chữ nhật mọi dải tường (và vùng tự do đã dựng theo nét) → phần còn lại đủ lớn và đủ dày = tường vùng tự do.</summary>
        private static IEnumerable<(List<Vector2> Region, HashSet<int> From)> FreeRegions(List<IReadOnlyList<Vector2>> areas, List<Strip> strips,
            List<List<Vector2>> done, List<Segment2> faces)
        {
            if (areas.Count == 0)
            {
                yield break;
            }

            var subject = areas.Select((a, i) => new SourcedLoop(a.ToList(), "a" + i.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToList();
            List<SourcedLoop> cutters = StripCutters(strips).Concat(done.Select(r => new SourcedLoop(Grow(r, Snap), "net"))).ToList();
            // Giữ LỖ của vùng gộp (tường chữ U + tường sau = một vùng có lỗ — lấy mỗi vòng ngoài thì lòng chữ U thành "tường", thử file thật).
            // Hợp cả nhóm không dựng trọn (hatch đối tác tự cắt / lệch vụn — "Lỗi khi dựng tường từ nét đối tác", log 10/12) → hợp TỪNG vùng, vùng nào vẫn hỏng thì bỏ: tường theo
            // nét vẫn dựng, chỉ thiếu vùng hỏng đó (trước: cả lệnh lỗi, không dựng được gì).
            List<SourcedRegion> unions = PolygonBoolean.TryUnion(subject, out List<SourcedRegion> all) ? all
                : subject.SelectMany(s => PolygonBoolean.TryUnion(new[] { s }, out List<SourcedRegion> one) ? one : new List<SourcedRegion>()).ToList();
            IEnumerable<SourcedLoop> merged = unions
                .SelectMany(r => new[] { PolygonBoolean.Oriented(r.Outer, true) }.Concat(r.Holes.Select(h => PolygonBoolean.Oriented(h, false))));
            if (!PolygonBoolean.TryDifference(merged, cutters, out List<SourcedRegion> rest))
            {
                yield break;
            }

            // Cạnh chỗ vùng chạm tường / vùng đã dựng (không cần nét đối tác ở đó).
            List<Segment2> inner = cutters.SelectMany(c => Polyline2.Segments(c.Points, true)).ToList();
            foreach (SourcedRegion region in rest)
            {
                var from = new HashSet<int>(region.Outer.Sources.Concat(region.Holes.SelectMany(h => h.Sources))
                    .Where(x => x.Length > 1 && x[0] == 'a' && int.TryParse(x.Substring(1), out _)).Select(x => int.Parse(x.Substring(1), System.Globalization.CultureInfo.InvariantCulture)));
                if (!LinedBoundary(region.Outer.Points, faces, inner))
                {
                    continue;
                }

                foreach (SourcedRegion piece in SplitHoles(region))
                {
                    if (Thick(piece.Outer.Points))
                    {
                        yield return (Polyline2.RemoveDuplicates(SnapToStrips(piece.Outer.Points, strips), true), from);
                    }
                }
            }
        }

        /// <summary>Nới đa giác (ngược chiều kim) ra ngoài <paramref name="distance"/> — dao cắt vùng đã dựng theo nét, chừa sai số như dải tường.</summary>
        private static List<Vector2> Grow(List<Vector2> polygon, double distance)
        {
            List<Vector2> clean = Polyline2.RemoveDuplicates(polygon, true);
            List<Vector2> ccw = Polyline2.SignedArea(clean) >= 0 ? clean : Enumerable.Reverse(clean).ToList();
            return Polyline2.Offset(ccw, true, -distance, 2 * distance);
        }

        /// <summary>
        /// Đỉnh vùng tự do lệch ≤ 1,5 mm khỏi cạnh dải tường (vùng = hatch trừ dải NỚI 1 mm) → kéo về đúng cạnh dải (gần hai cạnh không song song → góc của chúng): vùng và
        /// tường chạm vào nó chung cạnh thật, vùng gộp tool nối liền không còn nét chia (thử file thật 01/12).
        /// </summary>
        private static List<Vector2> SnapToStrips(IReadOnlyList<Vector2> points, List<Strip> strips)
        {
            const double reach = 1.5 * Snap;
            var edges = new List<Segment2>();
            foreach (Strip strip in strips)
            {
                Vector2 a = strip.Point(strip.A) - (strip.N * (strip.T / 2)), b = strip.Point(strip.B) - (strip.N * (strip.T / 2));
                Vector2 c = strip.Point(strip.B) + (strip.N * (strip.T / 2)), d = strip.Point(strip.A) + (strip.N * (strip.T / 2));
                edges.AddRange(new[] { new Segment2(a, b), new Segment2(b, c), new Segment2(c, d), new Segment2(d, a) });
            }

            var result = new List<Vector2>();
            foreach (Vector2 p in points)
            {
                List<Segment2> near = edges.Where(e => e.DistanceTo(p) <= reach).OrderBy(e => e.DistanceTo(p)).ToList();
                Vector2 moved = p;
                Segment2? cross = near.Skip(1).Cast<Segment2?>().FirstOrDefault(e => Math.Abs(e!.Value.Direction.Cross(near[0].Direction)) > 0.5);
                if (cross is Segment2 second && near[0].TryIntersectLines(second, out Vector2 corner, out _, out _) && corner.DistanceTo(p) <= 2 * reach)
                {
                    moved = corner;
                }
                else if (near.Count > 0)
                {
                    moved = near[0].Start + (near[0].Vector * Math.Max(0, Math.Min(1, near[0].ProjectParameter(p))));
                }

                result.Add(moved);
            }

            return result;
        }

        /// <summary>
        /// Dải nằm trong vùng hatch tường: ít nhất 4 / 6 điểm thử (¼, ½, ¾ chiều dài × lệch ±¼ bề dày — tránh đúng tim: tường hai lớp hatch có tim nằm ĐÚNG đường ranh hai hatch)
        /// nằm trong. Dải nửa trong nửa ngoài hatch (ghép nhầm mặt tường với nét gờ bên cạnh — thử file thật 01/12) bị loại.
        /// </summary>
        private static bool InAreas(Strip strip, List<IReadOnlyList<Vector2>> areas)
        {
            int inside = 0;
            foreach (double along in new[] { 0.25, 0.5, 0.75 })
            {
                double t = strip.A + ((strip.B - strip.A) * along);
                foreach (double across in new[] { strip.T / 4, -strip.T / 4 })
                {
                    Vector2 p = (strip.U * t) + (strip.N * (strip.C + across));
                    inside += areas.Any(a => PolygonClip.Contains(a, p)) ? 1 : 0;
                }
            }

            return inside >= 4;
        }

        /// <summary>
        /// Hình chữ nhật nhỏ (trụ, đầu tường vẽ khép kín) sinh HAI dải vuông góc chồng lên nhau (dọc dày 100 dài 250, ngang dày 250 dài 100 — thử file thật): giữ dải "ra dáng tường"
        /// hơn (dài / dày lớn hơn), bỏ dải kia.
        /// </summary>
        private static List<Strip> DropCrossPieces(List<Strip> strips)
        {
            var drop = new HashSet<Strip>();
            foreach (Strip a in strips)
            {
                foreach (Strip b in strips)
                {
                    if (ReferenceEquals(a, b) || SameDirection(a.U, b.U) || drop.Contains(a) || drop.Contains(b))
                    {
                        continue;
                    }

                    double shape = (a.B - a.A) / a.T;
                    if (shape >= (b.B - b.A) / b.T || shape >= 1)
                    {
                        continue; // chỉ bỏ dải "bè" (dài < dày) khi nó chồng lên một dải ra dáng tường hơn
                    }

                    Vector2 mid = a.Point((a.A + a.B) / 2);
                    double along = mid.Dot(b.U), across = mid.Dot(b.N);
                    if (along >= b.A - Snap && along <= b.B + Snap && Math.Abs(across - b.C) <= (b.T / 2) + Snap)
                    {
                        drop.Add(a);
                    }
                }
            }

            return strips.Where(s => !drop.Contains(s)).ToList();
        }

        /// <summary>Gộp dải cùng hướng + cùng tim + cùng bề dày, nối liền / chồng nhau.</summary>
        private static List<Strip> MergeStrips(List<Strip> strips)
        {
            var result = new List<Strip>();
            foreach (Strip strip in strips.OrderBy(s => Math.Atan2(s.U.Y, s.U.X)).ThenBy(s => s.C).ThenBy(s => s.T).ThenBy(s => s.A))
            {
                // Dải TRÙNG (chồng nhau quá nửa chiều dài) bề dày lệch tới 2,5 % vẫn là một tường: hai nét hơi xiên (lệch 1 mm / 5 m) cho hai dải đo ở hai trung điểm khác
                // nhau → hai tường chồng (thử file thật 01/12). Dải nối tiếp nhau thì bề dày phải khớp (giữ đúng số lẻ từng đoạn).
                Strip? host = result.LastOrDefault(r => SameDirection(r.U, strip.U) && Math.Abs(r.C - CenterIn(strip, r)) <= Snap
                    && Math.Abs(r.T - strip.T) <= (Duplicate(r, strip) ? Math.Max(Snap, r.T * 0.025) : Snap)
                    && AlongIn(strip, r, strip.A) <= r.B + Snap && AlongIn(strip, r, strip.B) >= r.A - Snap);
                if (host != null)
                {
                    host.A = Math.Min(host.A, AlongIn(strip, host, strip.A));
                    host.B = Math.Max(host.B, AlongIn(strip, host, strip.B));
                    host.LineA = Math.Min(host.LineA, Math.Min(AlongIn(strip, host, strip.LineA), AlongIn(strip, host, strip.LineB)));
                    host.LineB = Math.Max(host.LineB, Math.Max(AlongIn(strip, host, strip.LineA), AlongIn(strip, host, strip.LineB)));
                    continue;
                }

                result.Add(new Strip { U = strip.U, N = strip.N, C = strip.C, T = strip.T, A = strip.A, B = strip.B, LineA = strip.LineA, LineB = strip.LineB });
            }

            return result.Count == strips.Count ? result : MergeStrips(result);
        }

        private static bool Duplicate(Strip host, Strip strip)
        {
            double a = Math.Min(AlongIn(strip, host, strip.A), AlongIn(strip, host, strip.B)), b = Math.Max(AlongIn(strip, host, strip.A), AlongIn(strip, host, strip.B));
            double overlap = Math.Min(b, host.B) - Math.Max(a, host.A);
            return overlap > 0.5 * Math.Min(b - a, host.B - host.A);
        }

        private static double CenterIn(Strip strip, Strip frame) => strip.Point((strip.A + strip.B) / 2).Dot(frame.N);

        private static double AlongIn(Strip strip, Strip frame, double t) => strip.Point(t).Dot(frame.U);

        /// <summary>Hai dải cùng tim + bề dày, hở một khe có điểm block cửa nằm trong → nối qua (cửa đặt vào sau, chặng X3).</summary>
        private static List<Strip> BridgeOpenings(List<Strip> strips, List<Vector2> openings)
        {
            if (openings.Count == 0)
            {
                return strips;
            }

            bool joined = true;
            while (joined)
            {
                joined = false;
                foreach (Strip first in strips)
                {
                    Strip? second = strips.Where(s => !ReferenceEquals(s, first) && SameDirection(s.U, first.U) && Math.Abs(CenterIn(s, first) - first.C) <= Snap
                            && Math.Abs(s.T - first.T) <= Snap)
                        .Select(s => (Strip: s, A: Math.Min(AlongIn(s, first, s.A), AlongIn(s, first, s.B))))
                        .Where(x => x.A > first.B && x.A - first.B <= MaxOpening)
                        .OrderBy(x => x.A)
                        .Select(x => x.Strip)
                        .FirstOrDefault();
                    if (second is null)
                    {
                        continue;
                    }

                    double gapFrom = first.B, gapTo = Math.Min(AlongIn(second, first, second.A), AlongIn(second, first, second.B));
                    bool door = openings.Any(p => p.Dot(first.U) >= gapFrom - Snap && p.Dot(first.U) <= gapTo + Snap && Math.Abs(p.Dot(first.N) - first.C) <= (first.T / 2) + 50);
                    if (!door)
                    {
                        continue;
                    }

                    first.B = Math.Max(AlongIn(second, first, second.A), AlongIn(second, first, second.B));
                    strips.Remove(second);
                    joined = true;
                    break;
                }
            }

            return strips;
        }

        /// <summary>
        /// Đầu dải dừng ở mặt một dải khác (góc L / T / chữ thập — nét mặt tường gãy ở chỗ giao): kéo đầu dải tới tim dải kia nếu chỗ giao cách đầu không quá nửa bề dày dải kia và nằm
        /// trong dải kia (nới nửa bề dày dải này). Hai đầu của góc L cùng kéo → gặp nhau ở tim góc.
        /// </summary>
        /// <summary>Đầu <paramref name="atB"/> của dải có dải CÙNG HƯỚNG bắt đầu ngay đó (dọc lệch ≤ sai số, hai thân chồng ngang) — tường đổi bề dày / lệch tim nối tiếp.</summary>
        private static bool Continued(Strip strip, bool atB, List<Strip> strips)
        {
            double end = atB ? strip.B : strip.A;
            foreach (Strip other in strips)
            {
                if (ReferenceEquals(other, strip) || !SameDirection(other.U, strip.U))
                {
                    continue;
                }

                double a = Math.Min(AlongIn(other, strip, other.A), AlongIn(other, strip, other.B));
                double b = Math.Max(AlongIn(other, strip, other.A), AlongIn(other, strip, other.B));
                double near = atB ? a : b;
                bool beyond = atB ? b > end : a < end;
                if (beyond && Math.Abs(near - end) <= Snap && Math.Abs(CenterIn(other, strip) - strip.C) < ((strip.T + other.T) / 2) - Snap)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>sin / cos góc giữa hai dải (|sin| dưới 0,5 — gần song song — tính như vuông góc: chỗ giao xa, không kéo).</summary>
        private static (double Sin, double Cos) Slant(Strip a, Strip b)
        {
            double sin = Math.Abs(a.U.Cross(b.U));
            return sin < 0.5 ? (1, 0) : (sin, Math.Abs(a.U.Dot(b.U)));
        }

        /// <summary>
        /// Tường ĐỔI BỀ DÀY ngay chỗ giao (ảnh 02/12, lượt 5 — tường 200 phía trên, 100 phía dưới, phẳng mặt ngoài, tường ngang chạm vào đúng chỗ đổi): bên kia dải <paramref name=across/>
        /// có dải CÙNG HƯỚNG chồng ngang bắt đầu đúng ở mặt xa của nó. Dải này dày hơn → kéo QUA chỗ giao tới đầu dải kia (hai tường nối tiếp, tường ngang đâm vào tường dày); mỏng
        /// hơn → đứng yên (dải dày lo chỗ giao). Trước: cả hai cùng kéo về tim → bộ nối góc nối hai tường đổi dày ở giữa, hở một góc 100 × 25. Không có → (null, false).
        /// </summary>
        private static (double? Through, bool Stay) ThroughJunction(Strip strip, bool atB, Strip across, double to, List<Strip> strips)
        {
            double end = atB ? strip.B : strip.A;
            double sign = atB ? 1 : -1;
            (double sin, double cos) = Slant(strip, across);
            double farFace = to + (sign * (across.T / 2) / sin);
            foreach (Strip other in strips)
            {
                if (ReferenceEquals(other, strip) || !SameDirection(other.U, strip.U) || Math.Abs(CenterIn(other, strip) - strip.C) >= ((strip.T + other.T) / 2) - Snap)
                {
                    continue;
                }

                double a = Math.Min(AlongIn(other, strip, other.A), AlongIn(other, strip, other.B));
                double b = Math.Max(AlongIn(other, strip, other.A), AlongIn(other, strip, other.B));
                double near = atB ? a : b;
                double tolerance = (2 * Snap) + ((Math.Max(strip.T, other.T) / 2) * cos / sin);
                if ((near - end) * sign <= Snap || Math.Abs(near - farFace) > tolerance)
                {
                    continue;
                }

                if (strip.T > other.T + Snap)
                {
                    return (near, false);
                }

                if (strip.T < other.T - Snap)
                {
                    return (null, true);
                }
            }

            return (null, false);
        }

        private static void ExtendToJunctions(List<Strip> strips)
        {
            var moves = new List<(Strip Strip, bool AtB, double To)>();
            foreach (Strip strip in strips)
            {
                foreach (bool atB in new[] { false, true })
                {
                    double end = atB ? strip.B : strip.A;
                    if (Continued(strip, atB, strips))
                    {
                        continue; // tường cùng hướng nối tiếp ngay đầu này (tường 200 → tường 100 phẳng mặt ngoài) — đầu đã kín, không kéo sang tường vuông góc
                    }

                    double lineEnd = atB ? strip.LineB : strip.LineA; // nét mặt chạy tới đây
                    double best = double.MaxValue;
                    double? target = null;
                    Strip? across = null;
                    bool bestOnLine = false;
                    foreach (Strip other in strips)
                    {
                        if (ReferenceEquals(other, strip) || SameDirection(other.U, strip.U))
                        {
                            continue;
                        }

                        var line = new Segment2(strip.Point(strip.A), strip.Point(strip.B));
                        var otherLine = new Segment2(other.Point(other.A), other.Point(other.B));
                        if (!line.TryIntersectLines(otherLine, out Vector2 x, out _, out _))
                        {
                            continue;
                        }

                        double along = x.Dot(strip.U);
                        double outward = atB ? along - end : end - along;
                        // Hai dải chéo nhau (tường xiên gặp tường thẳng — ảnh 02/12, lượt 5: tường xiên bị cắt đôi ở chỗ vách chạm vào): tim dải kia cách mặt nó (T/2)/sin, mặt xiên
                        // cắt ngang bề dày dải này lệch thêm (T/2)·cos/sin — trước chỉ tính vuông góc → hụt 2–7 mm, hai đoạn tường xiên không nối, khe thành vùng tự do.
                        (double sin, double cos) = Slant(strip, other);
                        double skewSlack = cos > 0.01 ? Math.Max(Snap, 0.1 * Math.Min(strip.T, other.T)) : 0; // mặt xiên đối tác vẽ côn vài mm (thử 02/12, lượt 5)
                        double reach = (((other.T / 2) + ((strip.T / 2) * cos)) / sin) + Snap + skewSlack;
                        double alongOther = x.Dot(other.U);
                        double slack = (((strip.T / 2) + ((other.T / 2) * cos)) / sin) + Snap + skewSlack;
                        if (outward < -reach || outward > reach || alongOther < other.A - slack || alongOther > other.B + slack)
                        {
                            continue;
                        }

                        // Nét mặt của dải chạy QUA chỗ giao này và dừng đúng ở MẶT XA tường kia (vách mà nét dưới chạy tới mặt ngoài tường gãy khúc — thử file thật 01/12)
                        // → ưu tiên chỗ giao đó; không thì chỗ giao gần nhất như trước (nét mặt chạy liền qua nhiều tường không tính).
                        bool onLine = outward > Snap && Math.Abs((atB ? lineEnd - along : along - lineEnd) - (other.T / 2)) <= 2 * Snap;
                        if (onLine ? (!bestOnLine || Math.Abs(outward) > best) : (!bestOnLine && Math.Abs(outward) < best))
                        {
                            best = Math.Abs(outward);
                            target = along;
                            across = other;
                            bestOnLine = onLine;
                        }
                    }

                    if (target is double to && best > Snap / 10)
                    {
                        (double? through, bool stay) = ThroughJunction(strip, atB, across!, to, strips);
                        if (!stay)
                        {
                            moves.Add((strip, atB, through ?? to));
                        }
                    }
                }
            }

            foreach ((Strip strip, bool atB, double to) in moves)
            {
                if (atB)
                {
                    strip.B = Math.Max(strip.B, to);
                }
                else
                {
                    strip.A = Math.Min(strip.A, to);
                }
            }
        }
    }
}
