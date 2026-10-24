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

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            Sides ??= DimSides.All;
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Sides = DimSides.All;
        }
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
