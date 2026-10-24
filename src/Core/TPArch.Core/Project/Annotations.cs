using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Bộ chú thích tự động gắn với MỘT lưới (mặt bằng tầng) — R6b, spec docs/specs/project/annotations.md. Dim (tpa.dimset) hoặc tag
    /// (tpa.tagset); block đặt tại gốc + góc của lưới, nội dung toạ độ lưới, ⟳ vẽ lại theo mô hình.
    /// </summary>
    [DataContract]
    public sealed class AnnotationSet
    {
        public AnnotationSet()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Handle block lưới của mặt bằng.</summary>
        [DataMember(Name = "gridHandle", Order = 2)]
        public long GridHandle { get; set; }

        /// <summary>Phía dim: chuỗi chữ B (dưới), T (trên), L (trái), R (phải). Tag: bỏ qua.</summary>
        [DataMember(Name = "sides", Order = 3)]
        public string Sides { get; set; } = null!;

        /// <summary>Bộ tag: kiểu ghi tag tường (<see cref="TagModes"/>; thiếu = gọn). Bộ dim: bỏ qua.</summary>
        [DataMember(Name = "tagMode", Order = 4, EmitDefaultValue = false)]
        public string TagMode { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            Sides ??= DimSides.All;
            TagMode ??= TagModes.Compact;
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Sides = DimSides.All;
            TagMode = TagModes.Compact;
        }
    }

    /// <summary>Kiểu ghi tag tường (spec docs/specs/project/tags-v2.md T1).</summary>
    public static class TagModes
    {
        /// <summary>Gọn (mặc định): chỉ tag kiểu khác kiểu phổ biến nhất + ghi chú "Tường không ghi ký hiệu là …".</summary>
        public const string Compact = "compact";

        /// <summary>Đầy đủ: một tag cho mỗi mặt tường liền cùng kiểu.</summary>
        public const string Full = "full";

        public static bool IsFull(string? mode) => string.Equals(mode, Full, StringComparison.Ordinal);
    }

    /// <summary>Kết quả tag tường của một mặt bằng: các tag + mã chủ đạo (kiểu Gọn) để ghi chú dưới tên bản vẽ.</summary>
    public sealed class WallTagResult
    {
        public List<TagPlacement> Tags { get; } = new List<TagPlacement>();

        /// <summary>Kiểu Gọn: mã kiểu tường không ghi tag; null = không có ghi chú.</summary>
        public string? DominantCode { get; set; }

        public string Note => DominantCode is null ? string.Empty : "Tường không ghi ký hiệu là " + DominantCode;
    }

    public static class DimSides
    {
        public const string Bottom = "B";

        public const string Top = "T";

        public const string Left = "L";

        public const string Right = "R";

        public const string All = "BTLR";

        /// <summary>Hai phía thường dùng: dưới + trái.</summary>
        public const string BottomLeft = "BL";
    }

    /// <summary>Một chuỗi dim (toạ độ lưới): đường dim nằm ngang (dim theo X) hoặc đứng (dim theo Y) tại <see cref="Line"/>.</summary>
    public sealed class DimChain
    {
        public string Side { get; set; } = string.Empty;

        /// <summary>1 = chi tiết (gần nhà nhất), 2 = trục, 3 = tổng.</summary>
        public int Layer { get; set; }

        /// <summary>true: dim theo X, đường dim y = <see cref="Line"/>; false: dim theo Y, đường dim x = <see cref="Line"/>.</summary>
        public bool Horizontal { get; set; }

        public double Line { get; set; }

        /// <summary>Phía công trình so với đường dim (+1 / −1 theo trục vuông góc) — chân đường gióng đặt về phía này.</summary>
        public double Toward { get; set; }

        public List<double> Stations { get; } = new List<double>();
    }

    /// <summary>Một tag (toạ độ lưới): chữ căn giữa tại <see cref="At"/>, góc đọc được, có khung chữ nhật hay không.</summary>
    public sealed class TagPlacement
    {
        public Vector2 At { get; set; }

        public double Rotation { get; set; }

        public string Text { get; set; } = string.Empty;

        public bool Boxed { get; set; }
    }

    /// <summary>Quy tắc dim tự động + tag (thuần, test <c>AnnotationTests</c>).</summary>
    public static class AnnotationRules
    {
        /// <summary>Hai điểm dim gần hơn mức này coi là một (mm).</summary>
        public const double Merge = 1;

        /// <summary>
        /// Tối đa ba lớp dim mỗi phía, NGOÀI khung bao lưới (gồm bóng tên trục): chuỗi đầu cách khung 2 × chữ, các chuỗi sau cách nhau 3 × chữ.
        /// Lớp 1 (chi tiết) = hai đầu mặt ngoài + hai đầu mỗi mặt ngoài liền + mép mọi lỗ mở trên các đoạn tường mặt ngoài phía đó (đoạn chạm
        /// mép khung bao nhà, nằm dọc theo phía) — bỏ nếu trùng số lớp trục / tổng; lớp 2 (trục) = các trục vuông góc phía đó (≥ 2 trục); lớp 3 (tổng) = mặt ngoài → mặt ngoài (không có tường:
        /// trục đầu → trục cuối). <paramref name="walls"/>: khối đứng của tường (toạ độ lưới); <paramref name="grid"/>: lưới gốc 0, góc 0.
        /// </summary>
        public static List<DimChain> DimChains(AxisGrid grid, IReadOnlyList<SectionSolid> walls, double bubbleRadius, double textHeight, string sides)
        {
            var result = new List<DimChain>();
            (Vector2 gmin, Vector2 gmax) = ViewRules.GridBounds(grid, bubbleRadius);
            List<SectionSolid> list = (walls ?? Array.Empty<SectionSolid>()).Where(w => w.Footprint.Count >= 3).ToList();
            bool hasWalls = list.Count > 0;
            double minX = hasWalls ? list.Min(w => w.Footprint.Min(p => p.X)) : 0;
            double maxX = hasWalls ? list.Max(w => w.Footprint.Max(p => p.X)) : 0;
            double minY = hasWalls ? list.Min(w => w.Footprint.Min(p => p.Y)) : 0;
            double maxY = hasWalls ? list.Max(w => w.Footprint.Max(p => p.Y)) : 0;
            double t = textHeight;

            foreach (char side in (sides ?? DimSides.All).ToUpperInvariant().Distinct())
            {
                bool horizontal = side == 'B' || side == 'T';
                if (!(horizontal || side == 'L' || side == 'R'))
                {
                    continue;
                }

                // Hướng ra ngoài: dưới / trái = −1, trên / phải = +1.
                double outward = side == 'B' || side == 'L' ? -1 : 1;
                double frame = side switch
                {
                    'B' => gmin.Y,
                    'T' => gmax.Y,
                    'L' => gmin.X,
                    _ => gmax.X,
                };
                var candidates = new List<DimChain>();

                // Lớp 1: chi tiết mặt ngoài.
                if (hasWalls)
                {
                    double face = side switch
                    {
                        'B' => minY,
                        'T' => maxY,
                        'L' => minX,
                        _ => maxX,
                    };
                    double lo = horizontal ? minX : minY;
                    double hi = horizontal ? maxX : maxY;
                    var points = new List<double> { lo, hi };
                    var facade = new List<(double Lo, double Hi)>();
                    foreach (SectionSolid wall in list)
                    {
                        // Phần chân tường nằm trên mặt ngoài — kể cả tường vuông góc (góc nhà thuộc tường đầu hồi): mặt ngoài liền.
                        List<double> onFace = wall.Footprint
                            .Where(p => Math.Abs((horizontal ? p.Y : p.X) - face) <= Merge)
                            .Select(p => horizontal ? p.X : p.Y)
                            .ToList();
                        if (onFace.Count >= 2)
                        {
                            facade.Add((onFace.Min(), onFace.Max()));
                        }

                        double along = horizontal ? wall.Footprint.Max(p => p.X) - wall.Footprint.Min(p => p.X) : wall.Footprint.Max(p => p.Y) - wall.Footprint.Min(p => p.Y);
                        double across = horizontal ? wall.Footprint.Max(p => p.Y) - wall.Footprint.Min(p => p.Y) : wall.Footprint.Max(p => p.X) - wall.Footprint.Min(p => p.X);
                        if (along <= across || onFace.Count < 2)
                        {
                            continue; // lỗ mở: chỉ của đoạn tường nằm dọc mặt ngoài phía này
                        }

                        foreach (SolidOpening opening in wall.Openings)
                        {
                            points.Add(horizontal ? opening.A.X : opening.A.Y);
                            points.Add(horizontal ? opening.B.X : opening.B.Y);
                        }
                    }

                    // Đoạn tường nối tiếp trên cùng mặt ngoài (tách ở chỗ tường trong đâm vào) = một mặt liền: chỉ lấy hai đầu mỗi
                    // mặt liền, không lấy chỗ nối (người dùng 24/10: chỗ nối sinh đoạn 40 / 3600 lặp lại lớp trục).
                    foreach ((double a, double b) in Union(facade))
                    {
                        points.Add(a);
                        points.Add(b);
                    }

                    AddChain(candidates, side, 1, horizontal, 0, -outward, points.Where(v => v >= lo - Merge && v <= hi + Merge));
                }

                // Lớp 2: trục vuông góc phía đó.
                IReadOnlyList<double> axes = horizontal ? grid.VerticalPositions : grid.HorizontalPositions;
                if (axes.Count >= 2)
                {
                    AddChain(candidates, side, 2, horizontal, 0, -outward, axes);
                }

                // Lớp 3: tổng.
                if (hasWalls)
                {
                    AddChain(candidates, side, 3, horizontal, 0, -outward, horizontal ? new[] { minX, maxX } : new[] { minY, maxY });
                }
                else if (axes.Count >= 2)
                {
                    AddChain(candidates, side, 3, horizontal, 0, -outward, new[] { axes.Min(), axes.Max() });
                }

                // Bỏ chuỗi trùng số: chi tiết trùng tổng / trục (mặt ngoài không có lỗ mở), tổng trùng trục (chỉ 2 trục, không tường).
                DimChain? detail = candidates.FirstOrDefault(c => c.Layer == 1);
                DimChain? axis = candidates.FirstOrDefault(c => c.Layer == 2);
                DimChain? total = candidates.FirstOrDefault(c => c.Layer == 3);
                if (detail != null && (SameStations(detail, total) || SameStations(detail, axis)))
                {
                    candidates.Remove(detail);
                }

                if (total != null && SameStations(total, axis))
                {
                    candidates.Remove(total);
                }

                // Xếp từ trong ra: chuỗi đầu cách khung 2 × chữ, chuỗi sau cách nhau 3 × chữ (không chừa chỗ cho chuỗi đã bỏ).
                for (int k = 0; k < candidates.Count; k++)
                {
                    candidates[k].Line = frame + (outward * ((2 * t) + (k * 3 * t)));
                }

                result.AddRange(candidates);
            }

            return result;
        }

        /// <summary>
        /// Khoảng cần chừa DƯỚI khung bao lưới cho các chuỗi dim phía dưới (mm, ≥ 0): tới đường dim ngoài cùng + đầu đường gióng thò ra
        /// (DIMEXE 1,2 mm giấy ≈ 0,5 × chữ). Tên bản vẽ đặt dưới khoảng này để không đè lên dim.
        /// </summary>
        public static double BottomReserve(IEnumerable<DimChain> chains, double gridMinY, double textHeight)
        {
            List<DimChain> bottom = (chains ?? Array.Empty<DimChain>()).Where(c => c.Side == DimSides.Bottom).ToList();
            return bottom.Count == 0 ? 0 : (gridMinY - bottom.Min(c => c.Line)) + (textHeight * 0.5);
        }

        private static bool SameStations(DimChain a, DimChain? b) =>
            b != null && a.Stations.Count == b.Stations.Count && a.Stations.Zip(b.Stations, (x, y) => Math.Abs(x - y) <= Merge).All(ok => ok);

        /// <summary>Hợp các khoảng chồng / chạm nhau (hở ≤ <see cref="Merge"/>).</summary>
        private static List<(double Lo, double Hi)> Union(List<(double Lo, double Hi)> intervals)
        {
            var result = new List<(double Lo, double Hi)>();
            foreach ((double lo, double hi) in intervals.OrderBy(i => i.Lo))
            {
                if (result.Count > 0 && lo <= result[result.Count - 1].Hi + Merge)
                {
                    (double plo, double phi) = result[result.Count - 1];
                    result[result.Count - 1] = (plo, Math.Max(phi, hi));
                }
                else
                {
                    result.Add((lo, hi));
                }
            }

            return result;
        }

        /// <summary>
        /// Tag tường của cả mặt bằng (spec tags-v2 T1): gộp đoạn cùng mã, song song, cùng đường giữa bề dày, nối nhau thành "mặt tường liền";
        /// Đầy đủ = một tag mỗi mặt liền, Gọn = chỉ mặt liền khác mã chủ đạo (tổng chiều dài lớn nhất) + ghi chú. Tag đặt trên đoạn có khoảng
        /// tường liền dài nhất của mặt liền; bên trái đường vẽ, trừ khi bên trái là phía ngoài nhà (đi ra xa tường không gặp tường nào, phía
        /// phải thì gặp) → bên phải. Giới hạn: góc trong của nhà chữ L (đi ra vẫn gặp cánh kia) coi như tường trong.
        /// </summary>
        public static WallTagResult WallTags(IReadOnlyList<Wall> walls, Func<Wall, string> codeOf, double textHeight, string? mode)
        {
            if (codeOf is null)
            {
                throw new ArgumentNullException(nameof(codeOf));
            }

            var result = new WallTagResult();
            List<WallSegmentInfo> segments = WallSegments(walls ?? Array.Empty<Wall>(), codeOf);
            if (segments.Count == 0)
            {
                return result;
            }

            List<List<WallSegmentInfo>> runs = Runs(segments);
            string dominant = segments.GroupBy(s => s.Code, StringComparer.Ordinal)
                .Select((g, order) => (Code: g.Key, Length: g.Sum(s => s.Line.Length), Order: order))
                .OrderByDescending(x => x.Length).ThenBy(x => x.Order)
                .First().Code;
            bool full = TagModes.IsFull(mode);
            if (!full)
            {
                result.DominantCode = dominant;
            }

            foreach (List<WallSegmentInfo> run in runs.Where(r => full || r[0].Code != dominant))
            {
                WallSegmentInfo best = run.OrderByDescending(s => s.FreeHi - s.FreeLo).First();
                double mid = (best.FreeLo + best.FreeHi) / 2;
                double reach = (best.Wall.Thickness / 2) + (textHeight * 1.4);
                Vector2 left = best.Frame.PointAt(best.Segment, mid, best.Wall.CenterOffset + reach);
                Vector2 right = best.Frame.PointAt(best.Segment, mid, best.Wall.CenterOffset - reach);
                Vector2 normal = best.Frame.Normal(best.Segment);

                // Bên trái là phía ngoài nhà khi đi ra xa không gặp tường nào mà phía bên phải thì gặp (tường đứng riêng: giữ bên trái).
                bool useRight = !HitsWall(left, normal, segments, best) && HitsWall(right, -normal, segments, best);
                result.Tags.Add(new TagPlacement
                {
                    At = useRight ? right : left,
                    Rotation = Readable(best.Frame.Direction(best.Segment).Angle),
                    Text = best.Code,
                    Boxed = true,
                });
            }

            return result;
        }

        private sealed class WallSegmentInfo
        {
            public Wall Wall = null!;
            public WallPathFrame Frame = null!;
            public int Segment;
            public string Code = string.Empty;

            /// <summary>Đường giữa bề dày (đường vẽ dời <see cref="Wall.CenterOffset"/>).</summary>
            public Segment2 Line;

            /// <summary>Khoảng tường liền dài nhất (không lỗ mở), tính từ đầu đoạn.</summary>
            public double FreeLo;
            public double FreeHi;
        }

        private static List<WallSegmentInfo> WallSegments(IEnumerable<Wall> walls, Func<Wall, string> codeOf)
        {
            var result = new List<WallSegmentInfo>();
            foreach (Wall wall in walls.Where(w => w != null))
            {
                string code = (codeOf(wall) ?? string.Empty).Trim();
                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (code.Length == 0 || path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                for (int k = 0; k < frame.Segments.Count; k++)
                {
                    Segment2 segment = frame.Segments[k];
                    if (segment.Length <= Merge)
                    {
                        continue;
                    }

                    double s0 = frame.SegmentStart(k);
                    double length = segment.Length;
                    IEnumerable<(double Lo, double Hi)> holes = (wall.Openings ?? new List<WallOpening>())
                        .Select(o => (o.Start - s0, o.End - s0))
                        .Where(h => h.Item2 > 0 && h.Item1 < length);
                    List<(double Lo, double Hi)> free = SectionCutter.Subtract(0, length, holes);
                    (double lo, double hi) = free.Count == 0 ? (0.0, length) : free.OrderByDescending(f => f.Hi - f.Lo).First();
                    result.Add(new WallSegmentInfo
                    {
                        Wall = wall,
                        Frame = frame,
                        Segment = k,
                        Code = code,
                        Line = segment.Offset(wall.CenterOffset),
                        FreeLo = lo,
                        FreeHi = hi,
                    });
                }
            }

            return result;
        }

        /// <summary>Gộp đoạn thành mặt tường liền: cùng mã, song song, cùng đường giữa bề dày (≤ 1 mm), nối / chồng nhau (khe ≤ 1 mm).</summary>
        private static List<List<WallSegmentInfo>> Runs(List<WallSegmentInfo> segments)
        {
            int[] parent = Enumerable.Range(0, segments.Count).ToArray();
            int Find(int i) => parent[i] == i ? i : (parent[i] = Find(parent[i]));
            double parallel = Math.Sin(0.01 * Math.PI / 180);
            for (int i = 0; i < segments.Count; i++)
            {
                for (int j = i + 1; j < segments.Count; j++)
                {
                    Segment2 a = segments[i].Line, b = segments[j].Line;
                    if (segments[i].Code != segments[j].Code || Math.Abs(a.Direction.Cross(b.Direction)) > parallel
                        || Math.Abs(a.Direction.Cross(b.Start - a.Start)) > Merge || Math.Abs(a.Direction.Cross(b.End - a.Start)) > Merge)
                    {
                        continue;
                    }

                    Vector2 u = a.Direction;
                    double a0 = Math.Min(a.Start.Dot(u), a.End.Dot(u)), a1 = Math.Max(a.Start.Dot(u), a.End.Dot(u));
                    double b0 = Math.Min(b.Start.Dot(u), b.End.Dot(u)), b1 = Math.Max(b.Start.Dot(u), b.End.Dot(u));
                    if (b0 <= a1 + Merge && a0 <= b1 + Merge)
                    {
                        parent[Find(i)] = Find(j);
                    }
                }
            }

            return Enumerable.Range(0, segments.Count).GroupBy(Find).Select(g => g.Select(i => segments[i]).ToList()).ToList();
        }

        /// <summary>Đi từ <paramref name="from"/> theo <paramref name="direction"/> có gặp đường giữa của tường nào (trừ đoạn đang tag)?</summary>
        private static bool HitsWall(Vector2 from, Vector2 direction, List<WallSegmentInfo> segments, WallSegmentInfo self)
        {
            var ray = new Segment2(from, from + direction);
            foreach (WallSegmentInfo other in segments)
            {
                if (ReferenceEquals(other, self))
                {
                    continue;
                }

                if (ray.TryIntersectLines(other.Line, out _, out double along, out double t)
                    && along > 0 && t >= -Merge / other.Line.Length && t <= 1 + (Merge / other.Line.Length))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Tag kiểu tường (có khung): trên đoạn dài nhất, giữa khoảng tường liền dài nhất (không có lỗ mở), lệch sang TRÁI đường vẽ
        /// nửa bề dày + 1,4 × chữ, chữ xoay theo tường (đọc được).
        /// </summary>
        public static TagPlacement? WallTag(Wall wall, string code, double textHeight)
        {
            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2 || string.IsNullOrWhiteSpace(code))
            {
                return null;
            }

            var frame = new WallPathFrame(path, wall.Closed);
            int best = 0;
            for (int k = 1; k < frame.Segments.Count; k++)
            {
                if (frame.Segments[k].Length > frame.Segments[best].Length)
                {
                    best = k;
                }
            }

            double s0 = frame.SegmentStart(best);
            double length = frame.Segments[best].Length;
            IEnumerable<(double Lo, double Hi)> holes = (wall.Openings ?? new List<WallOpening>())
                .Select(o => (o.Start - s0, o.End - s0))
                .Where(h => h.Item2 > 0 && h.Item1 < length);
            List<(double Lo, double Hi)> free = SectionCutter.Subtract(0, length, holes);
            (double lo, double hi) = free.Count == 0 ? (0.0, length) : free.OrderByDescending(f => f.Hi - f.Lo).First();
            double offset = wall.CenterOffset + (wall.Thickness / 2) + (textHeight * 1.4);
            return new TagPlacement
            {
                At = frame.PointAt(best, (lo + hi) / 2, offset),
                Rotation = Readable(frame.Direction(best).Angle),
                Text = code.Trim(),
                Boxed = true,
            };
        }

        /// <summary>
        /// Tag kiểu cửa: tại tâm ô cửa, lệch ra phía KHÔNG mở cánh (cánh mở trái → tag bên phải đường vẽ và ngược lại) nửa bề dày +
        /// 1,4 × chữ, chữ theo tường. <paramref name="codeOf"/> trả mã (D1, S1…) của cửa.
        /// </summary>
        public static List<TagPlacement> DoorTags(Wall wall, Func<WallOpening, string> codeOf, double textHeight)
        {
            var result = new List<TagPlacement>();
            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2 || wall.Openings is null)
            {
                return result;
            }

            var frame = new WallPathFrame(path, wall.Closed);
            foreach (WallOpening opening in wall.Openings)
            {
                string code = codeOf?.Invoke(opening) ?? string.Empty;
                if (string.IsNullOrWhiteSpace(code) || !frame.Locate(opening.Station, out int segment, out double t))
                {
                    continue;
                }

                double side = string.Equals(opening.Swing, OpeningSwing.Left, StringComparison.Ordinal) ? -1 : 1;
                double offset = wall.CenterOffset + (side * ((wall.Thickness / 2) + (textHeight * 1.4)));
                result.Add(new TagPlacement
                {
                    At = frame.PointAt(segment, t, offset),
                    Rotation = Readable(frame.Direction(segment).Angle),
                    Text = code.Trim(),
                });
            }

            return result;
        }

        /// <summary>Góc chữ đọc được: đưa về (−90°, 90°].</summary>
        public static double Readable(double angle)
        {
            double a = Math.IEEERemainder(angle, 2 * Math.PI);
            if (a > (Math.PI / 2) + 1e-9)
            {
                a -= Math.PI;
            }
            else if (a <= (-Math.PI / 2) + 1e-9)
            {
                a += Math.PI;
            }

            return a;
        }

        private static void AddChain(List<DimChain> result, char side, int layer, bool horizontal, double line, double toward, IEnumerable<double> values)
        {
            var chain = new DimChain { Side = side.ToString(), Layer = layer, Horizontal = horizontal, Line = line, Toward = toward };
            foreach (double v in values.OrderBy(v => v))
            {
                if (chain.Stations.Count == 0 || v - chain.Stations[chain.Stations.Count - 1] > Merge)
                {
                    chain.Stations.Add(v);
                }
            }

            if (chain.Stations.Count >= 2)
            {
                result.Add(chain);
            }
        }
    }

    public static class AnnotationStorage
    {
        public const string DimSetType = "tpa.dimset";

        public const string TagSetType = "tpa.tagset";

        public static readonly EnvelopeSerializer<AnnotationSet> DimSets = new EnvelopeSerializer<AnnotationSet>(DimSetType, 1);

        public static readonly EnvelopeSerializer<AnnotationSet> TagSets = new EnvelopeSerializer<AnnotationSet>(TagSetType, 1);

        public static bool IsDimSet(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DimSetType, StringComparison.Ordinal);

        public static bool IsTagSet(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, TagSetType, StringComparison.Ordinal);
    }
}
