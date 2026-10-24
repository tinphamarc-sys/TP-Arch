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
        /// Ba lớp dim mỗi phía, NGOÀI khung bao lưới (gồm bóng tên trục): lớp 1 cách khung 2 × chữ, các lớp sau cách nhau 3 × chữ.
        /// Lớp 1 (chi tiết) = hai đầu mặt ngoài + mép mọi lỗ mở trên các đoạn tường mặt ngoài phía đó (đoạn chạm mép khung bao nhà, nằm
        /// dọc theo phía); lớp 2 (trục) = các trục vuông góc phía đó (≥ 2 trục); lớp 3 (tổng) = mặt ngoài → mặt ngoài (không có tường:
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
                double Line(int layer) => frame + (outward * ((2 * t) + ((layer - 1) * 3 * t)));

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
                    foreach (SectionSolid wall in list)
                    {
                        double along = horizontal ? wall.Footprint.Max(p => p.X) - wall.Footprint.Min(p => p.X) : wall.Footprint.Max(p => p.Y) - wall.Footprint.Min(p => p.Y);
                        double across = horizontal ? wall.Footprint.Max(p => p.Y) - wall.Footprint.Min(p => p.Y) : wall.Footprint.Max(p => p.X) - wall.Footprint.Min(p => p.X);
                        double nearest = side switch
                        {
                            'B' => wall.Footprint.Min(p => p.Y),
                            'T' => wall.Footprint.Max(p => p.Y),
                            'L' => wall.Footprint.Min(p => p.X),
                            _ => wall.Footprint.Max(p => p.X),
                        };
                        if (along <= across || Math.Abs(nearest - face) > Merge)
                        {
                            continue; // không phải đoạn mặt ngoài phía này
                        }

                        foreach (Vector2 p in wall.Footprint)
                        {
                            double across0 = horizontal ? p.Y : p.X;
                            if (Math.Abs(across0 - face) <= Merge)
                            {
                                points.Add(horizontal ? p.X : p.Y); // chỉ đỉnh nằm trên mặt ngoài
                            }
                        }

                        foreach (SolidOpening opening in wall.Openings)
                        {
                            points.Add(horizontal ? opening.A.X : opening.A.Y);
                            points.Add(horizontal ? opening.B.X : opening.B.Y);
                        }
                    }

                    AddChain(result, side, 1, horizontal, Line(1), -outward, points.Where(v => v >= lo - Merge && v <= hi + Merge));
                }

                // Lớp 2: trục vuông góc phía đó.
                IReadOnlyList<double> axes = horizontal ? grid.VerticalPositions : grid.HorizontalPositions;
                if (axes.Count >= 2)
                {
                    AddChain(result, side, 2, horizontal, Line(2), -outward, axes);
                }

                // Lớp 3: tổng.
                if (hasWalls)
                {
                    AddChain(result, side, 3, horizontal, Line(3), -outward, horizontal ? new[] { minX, maxX } : new[] { minY, maxY });
                }
                else if (axes.Count >= 2)
                {
                    AddChain(result, side, 3, horizontal, Line(3), -outward, new[] { axes.Min(), axes.Max() });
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
