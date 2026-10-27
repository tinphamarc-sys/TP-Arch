using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;

namespace TPArch.Core.Components
{
    /// <summary>
    /// Kiểu dầm có tên (R3b, kiểu Revit): mã (DM220x400), mô tả, tiết diện b × h, mác bê tông. Dầm mang <see cref="Beam.TypeId"/>;
    /// sửa kiểu → mọi dầm cùng kiểu đổi theo. Vị trí, lệch tim, tầng là của TỪNG dầm. Spec docs/specs/components/beams.md.
    /// </summary>
    [DataContract]
    public sealed class BeamType
    {
        public BeamType()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Mã ngắn, vd. "DM220x400".</summary>
        [DataMember(Name = "code", Order = 2)]
        public string Code { get; set; } = null!;

        [DataMember(Name = "description", Order = 3)]
        public string Description { get; set; } = null!;

        /// <summary>Bề rộng b (mm).</summary>
        [DataMember(Name = "width", Order = 4)]
        public double Width { get; set; }

        /// <summary>Chiều cao h (mm) — đỉnh dầm = cos sàn trên, đáy = đỉnh − h.</summary>
        [DataMember(Name = "depth", Order = 5)]
        public double Depth { get; set; }

        [DataMember(Name = "concrete", Order = 6)]
        public string Concrete { get; set; } = null!;

        /// <summary>"220×400".</summary>
        public string SizeText => BeamRules.SizeText(Width, Depth);

        public string Label => Description.Length == 0 ? Code : Code + " · " + Description;

        public BeamType Clone() => JsonCodec.Deserialize<BeamType>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Code ??= string.Empty;
            Description ??= string.Empty;
            Concrete ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Code = "DM220x400";
            Description = string.Empty;
            Width = 220;
            Depth = 400;
            Concrete = "B20";
        }
    }

    /// <summary>Bộ kiểu dầm của một bản vẽ (NOD <see cref="BeamTypeStorage.Key"/>).</summary>
    [DataContract]
    public sealed class BeamTypeSet
    {
        public BeamTypeSet()
        {
            Types = new List<BeamType>();
        }

        [DataMember(Name = "types", Order = 1)]
        public List<BeamType> Types { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Types = new List<BeamType>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Types ??= new List<BeamType>();
            Types.RemoveAll(t => t is null);
        }
    }

    /// <summary>
    /// Một dầm trên mặt bằng: đường trục từ điểm đầu (X, Y) theo góc <see cref="Angle"/> dài <see cref="Length"/>; thân dầm rộng
    /// <see cref="Width"/> nằm hai bên trục dời <see cref="Offset"/> (dương = sang TRÁI theo chiều đi). BlockReference đặt TẠI ĐIỂM ĐẦU,
    /// xoay theo góc dầm → MOVE / ROTATE / COPY của AutoCAD dùng được.
    /// </summary>
    [DataContract]
    public sealed class Beam
    {
        public Beam()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tên vị trí, vd. "B/1-2" (trục B, nhịp 1–2) — rỗng nếu vẽ tự do.</summary>
        [DataMember(Name = "mark", Order = 2)]
        public string Mark { get; set; } = null!;

        [DataMember(Name = "typeId", Order = 3)]
        public string TypeId { get; set; } = null!;

        [DataMember(Name = "x", Order = 4)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 5)]
        public double Y { get; set; }

        /// <summary>Hướng trục dầm (radian).</summary>
        [DataMember(Name = "angle", Order = 6)]
        public double Angle { get; set; }

        [DataMember(Name = "length", Order = 7)]
        public double Length { get; set; }

        /// <summary>Thân dầm dời khỏi trục (mm, dương = sang trái theo chiều đi) — dầm biên bằng mặt ngoài cột.</summary>
        [DataMember(Name = "offset", Order = 8)]
        public double Offset { get; set; }

        [DataMember(Name = "width", Order = 9)]
        public double Width { get; set; }

        [DataMember(Name = "depth", Order = 10)]
        public double Depth { get; set; }

        [DataMember(Name = "concrete", Order = 11)]
        public string Concrete { get; set; } = null!;

        [DataMember(Name = "levelId", Order = 12)]
        public string LevelId { get; set; } = null!;

        /// <summary>Cao độ đỉnh dầm (mm) = cos sàn tầng trên khi theo tầng.</summary>
        [DataMember(Name = "topElevation", Order = 13)]
        public double TopElevation { get; set; }

        [DataMember(Name = "topByLevel", Order = 14)]
        public bool TopByLevel { get; set; }

        /// <summary>Gắn lưới (G2b): dầm trên nhịp trục → mã trục + nút đầu / cuối + lệch tim; null = vẽ tự do. Đi theo lưới ở G6.</summary>
        [DataMember(Name = "host", Order = 15, EmitDefaultValue = false)]
        public GridSpanHost? Host { get; set; }

        /// <summary>
        /// Dầm cong (G5b): bulge của trục từ điểm đầu tới điểm cuối (tan(góc quét / 4), dương = ngược chiều kim, tâm bên trái); 0 = dầm thẳng.
        /// <see cref="Length"/> / <see cref="Angle"/> vẫn là dây cung đầu → cuối. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "bulge", Order = 16, EmitDefaultValue = false)]
        public double Bulge { get; set; }

        public bool IsCurved => Math.Abs(Bulge) > 1e-9;

        public Vector2 Start
        {
            get => new Vector2(X, Y);
            set
            {
                X = value.X;
                Y = value.Y;
            }
        }

        public Vector2 Direction => new Vector2(Math.Cos(Angle), Math.Sin(Angle));

        public Vector2 End => Start + (Direction * Length);

        public double BottomElevation => TopElevation - Depth;

        public string SizeText => BeamRules.SizeText(Width, Depth);

        public Beam Clone() => JsonCodec.Deserialize<Beam>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Mark ??= string.Empty;
            TypeId ??= string.Empty;
            Concrete ??= string.Empty;
            LevelId ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Mark = string.Empty;
            TypeId = string.Empty;
            Width = 220;
            Depth = 400;
            Concrete = "B20";
            LevelId = string.Empty;
            TopElevation = 3600;
            TopByLevel = true;
        }
    }

    /// <summary>Một nhịp trục lưới (giữa hai giao trục liền nhau): điểm đầu, điểm cuối, tên "B/1-2" + chỗ gắn (mã trục, nút đầu / cuối — G2b).</summary>
    public readonly struct GridSpan
    {
        public GridSpan(Vector2 start, Vector2 end, string name, GridSpanHost? host = null, double bulge = 0)
        {
            Start = start;
            End = end;
            Name = name ?? string.Empty;
            Host = host;
            Bulge = bulge;
        }

        /// <summary>Nhịp cung (G5b): bulge từ <see cref="Start"/> tới <see cref="End"/>; 0 = nhịp thẳng.</summary>
        public double Bulge { get; }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public string Name { get; }

        /// <summary>Chỗ gắn (lệch 0); null = không phải nhịp của lưới.</summary>
        public GridSpanHost? Host { get; }
    }

    public static class BeamRules
    {
        public const string DefaultIdPrefix = "bt-default-";

        /// <summary>Đoạn nét ngắn hơn (mm) sau khi trim thì bỏ.</summary>
        public const double MinPiece = 1;

        /// <summary>Sai số "nằm trên biên" khi trim (mm): nét trùng mặt cột / mặt dầm khác coi là bị che.</summary>
        public const double ClipTolerance = 0.5;

        /// <summary>Bộ kiểu mặc định: DM220x300, DM220x400, DM220x500, DM300x600.</summary>
        public static List<BeamType> Defaults() => new List<BeamType>
        {
            Make(220, 300, "Dầm phụ 220×300"),
            Make(220, 400, "Dầm 220×400"),
            Make(220, 500, "Dầm 220×500"),
            Make(300, 600, "Dầm chính 300×600"),
        };

        public static BeamType? Find(IEnumerable<BeamType>? types, string? id) =>
            string.IsNullOrEmpty(id) ? null : types?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        public static string SizeText(double width, double depth) => Mm(width) + "×" + Mm(depth);

        public static string BaseCode(double width, double depth) => "DM" + Mm(width) + "x" + Mm(depth);

        public static string NextCode(IEnumerable<BeamType> types, double width, double depth)
        {
            var used = new HashSet<string>((types ?? Enumerable.Empty<BeamType>()).Select(t => t.Code), StringComparer.OrdinalIgnoreCase);
            string baseCode = BaseCode(width, depth);
            if (!used.Contains(baseCode))
            {
                return baseCode;
            }

            for (int i = 2; ; i++)
            {
                string code = baseCode + "-" + i.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(code))
                {
                    return code;
                }
            }
        }

        public static BeamType Duplicate(IEnumerable<BeamType> types, BeamType source)
        {
            BeamType copy = (source ?? throw new ArgumentNullException(nameof(source))).Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            copy.Code = NextCode(types, copy.Width, copy.Depth);
            return copy;
        }

        public static IReadOnlyList<string> Validate(IEnumerable<BeamType> types)
        {
            var errors = new List<string>();
            List<BeamType> list = (types ?? Enumerable.Empty<BeamType>()).ToList();
            if (list.Count == 0)
            {
                errors.Add("Cần ít nhất một kiểu dầm.");
            }

            foreach (BeamType type in list)
            {
                string name = type.Code.Trim().Length == 0 ? "(chưa có mã)" : type.Code.Trim();
                if (type.Code.Trim().Length == 0)
                {
                    errors.Add("Có kiểu dầm chưa có mã (vd. DM220x400).");
                }

                if (!(type.Width > 0) || !(type.Depth > 0))
                {
                    errors.Add($"Kiểu {name}: b và h phải > 0.");
                }
            }

            foreach (IGrouping<string, BeamType> duplicate in list.Where(t => t.Code.Trim().Length > 0)
                .GroupBy(t => t.Code.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                errors.Add($"Mã \"{duplicate.Key}\" bị trùng.");
            }

            return errors.Distinct().ToList();
        }

        /// <summary>Kiểu → dầm (b, h, bê tông). Giữ trục, lệch, tầng. Trả về true nếu dầm thay đổi.</summary>
        public static bool ApplyTo(BeamType type, Beam beam)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (beam is null)
            {
                throw new ArgumentNullException(nameof(beam));
            }

            string before = JsonCodec.Serialize(beam);
            beam.TypeId = type.Id;
            beam.Width = type.Width;
            beam.Depth = type.Depth;
            beam.Concrete = type.Concrete;
            return !string.Equals(before, JsonCodec.Serialize(beam), StringComparison.Ordinal);
        }

        /// <summary>Dầm mới từ kiểu theo trục <paramref name="start"/> → <paramref name="end"/>; <paramref name="bulge"/> ≠ 0 = dầm cong (G5b).</summary>
        public static Beam Create(BeamType type, Vector2 start, Vector2 end, double offset, string mark, double bulge = 0)
        {
            Vector2 d = end - start;
            if (d.Length < Tolerance.Length)
            {
                throw new ArgumentException("Dầm phải dài hơn 0.");
            }

            var beam = new Beam
            {
                Id = Guid.NewGuid().ToString("D"),
                Mark = mark ?? string.Empty,
                Angle = ColumnRules.NormalizeAngle(d.Angle),
                Length = d.Length,
                Offset = offset,
                Bulge = Math.Abs(bulge) > 1e-9 ? bulge : 0,
            };
            beam.Start = start;
            ApplyTo(type, beam);
            return beam;
        }

        /// <summary>Đỉnh dầm theo tầng = cos sàn tầng trên.</summary>
        public static void ApplyLevel(Beam beam, string levelId, double upperSlabElevation)
        {
            if (beam is null)
            {
                throw new ArgumentNullException(nameof(beam));
            }

            beam.LevelId = levelId ?? string.Empty;
            if (beam.TopByLevel)
            {
                beam.TopElevation = upperSlabElevation;
            }
        }

        /// <summary>
        /// Đổi chiều dài TRỤC (ô Dài của bảng nhỏ, G7): dầm thẳng = <see cref="SetLength"/>; dầm cong giữ góc quét + điểm đầu + hướng dây cung, đổi bán kính
        /// sao cho dài cung tại lệch tim = <paramref name="length"/>.
        /// </summary>
        public static void SetAxisLength(Beam beam, double length)
        {
            if (!(ArcOf(beam) is Walls.WallArc arc))
            {
                SetLength(beam, length);
                return;
            }

            double theta = Math.Abs(arc.Sweep);
            double chord = 2 * Math.Sin(theta / 2) * ((length / theta) + (arc.Turn * beam.Offset));
            if (length > Tolerance.Length && chord > Tolerance.Length)
            {
                beam.Length = chord;
            }
        }

        /// <summary>Đổi chiều dài, giữ điểm đầu.</summary>
        public static void SetLength(Beam beam, double length)
        {
            if (length > Tolerance.Length)
            {
                beam.Length = length;
            }
        }

        /// <summary>
        /// Trục dầm dời <paramref name="offset"/> (dương = trái, tính từ trục lưới — đã gồm cả <see cref="Beam.Offset"/> nếu người gọi cộng vào):
        /// dầm thẳng = 2 điểm; dầm cong = cung song song chia <paramref name="segments"/> dây cung (≤ 0 → tự tính, võng ≤ 0,5 mm).
        /// </summary>
        public static List<Vector2> AxisPoints(Beam beam, double offset, int segments = 0)
        {
            Vector2 a = beam.Start, b = beam.End;
            if (!beam.IsCurved || !(ArcOf(beam) is Walls.WallArc arc))
            {
                Vector2 n = beam.Direction.PerpendicularLeft() * offset;
                return new List<Vector2> { a + n, b + n };
            }

            double radius = arc.RadiusAt(offset);
            int count = segments > 0 ? segments : ChordCount(beam);
            double start = (a - arc.Center).Angle;
            var points = new List<Vector2>();
            for (int k = 0; k <= count; k++)
            {
                double angle = start + (arc.Sweep * k / count);
                points.Add(arc.Center + (new Vector2(Math.Cos(angle), Math.Sin(angle)) * radius));
            }

            return points;
        }

        /// <summary>Số dây cung của dầm cong (theo mép ngoài, võng ≤ 0,5 mm); dầm thẳng = 1.</summary>
        public static int ChordCount(Beam beam)
        {
            if (!beam.IsCurved || !(ArcOf(beam) is Walls.WallArc arc))
            {
                return 1;
            }

            double outer = arc.Radius + (Math.Abs(beam.Offset) + (beam.Width / 2));
            double half = Math.Acos(Math.Max(-1, 1 - (Walls.WallPath.MaxSagitta / outer)));
            return Math.Max(1, (int)Math.Ceiling(Math.Abs(arc.Sweep) / (2 * Math.Max(half, 1e-6))));
        }

        /// <summary>Cung trục dầm (tâm, bán kính, góc quét); dầm thẳng → null.</summary>
        public static Walls.WallArc? ArcOf(Beam beam) =>
            beam.IsCurved ? Walls.WallPath.ArcOf(new Walls.WallVertex(beam.X, beam.Y, beam.Bulge), new Walls.WallVertex(beam.End.X, beam.End.Y)) : null;

        /// <summary>Chiều dài trục dầm (tại lệch tim): thẳng = <see cref="Beam.Length"/>; cong = góc quét × bán kính.</summary>
        public static double AxisLength(Beam beam) =>
            ArcOf(beam) is Walls.WallArc arc ? arc.LengthAt(beam.Offset) : beam.Length;

        /// <summary>Điểm giữa trục dầm (tại lệch tim) + hướng tại đó.</summary>
        public static (Vector2 Point, Vector2 Direction) Middle(Beam beam)
        {
            if (ArcOf(beam) is Walls.WallArc arc)
            {
                double angle = (beam.Start - arc.Center).Angle + (arc.Sweep / 2);
                var radial = new Vector2(Math.Cos(angle), Math.Sin(angle));
                Vector2 tangent = radial.PerpendicularLeft() * arc.Turn;
                return (arc.Center + (radial * arc.RadiusAt(beam.Offset)), tangent);
            }

            Vector2 n = beam.Direction.PerpendicularLeft();
            return (beam.Start + (beam.Direction * (beam.Length / 2)) + (n * beam.Offset), beam.Direction);
        }

        /// <summary>
        /// Đường bao thân dầm: thẳng = <see cref="Corners"/>; cong = mép phải đi xuôi + mép trái đi ngược (ngược chiều kim đồng hồ, đa giác KHÔNG lồi).
        /// </summary>
        public static List<Vector2> Outline(Beam beam)
        {
            if (!beam.IsCurved)
            {
                return Corners(beam);
            }

            int count = ChordCount(beam);
            List<Vector2> right = AxisPoints(beam, beam.Offset - (beam.Width / 2), count);
            List<Vector2> left = AxisPoints(beam, beam.Offset + (beam.Width / 2), count);
            left.Reverse();
            return right.Concat(left).ToList();
        }

        /// <summary>Thân dầm thành các đa giác LỒI (vật che khi trim): thẳng = 4 góc; cong = mỗi dây cung một tứ giác.</summary>
        public static List<IReadOnlyList<Vector2>> Pieces(Beam beam)
        {
            if (!beam.IsCurved)
            {
                return new List<IReadOnlyList<Vector2>> { Corners(beam) };
            }

            int count = ChordCount(beam);
            List<Vector2> right = AxisPoints(beam, beam.Offset - (beam.Width / 2), count);
            List<Vector2> left = AxisPoints(beam, beam.Offset + (beam.Width / 2), count);
            var result = new List<IReadOnlyList<Vector2>>();
            for (int k = 0; k < count; k++)
            {
                result.Add(new List<Vector2> { right[k], right[k + 1], left[k + 1], left[k] });
            }

            return result;
        }

        /// <summary>Bốn góc thân dầm (bản vẽ): đầu-phải, cuối-phải, cuối-trái, đầu-trái (ngược chiều kim đồng hồ).</summary>
        public static List<Vector2> Corners(Beam beam)
        {
            Vector2 u = beam.Direction;
            Vector2 n = u.PerpendicularLeft();
            Vector2 a = beam.Start + (n * beam.Offset);
            Vector2 b = beam.End + (n * beam.Offset);
            double h = beam.Width / 2;
            return new List<Vector2> { a - (n * h), b - (n * h), b + (n * h), a + (n * h) };
        }

        /// <summary>Bốn cạnh thân dầm: mép phải, nắp cuối, mép trái, nắp đầu (dầm cong: mép = các dây cung nối tiếp).</summary>
        public static List<Segment2> Edges(Beam beam)
        {
            if (beam.IsCurved)
            {
                int count = ChordCount(beam);
                List<Vector2> right = AxisPoints(beam, beam.Offset - (beam.Width / 2), count);
                List<Vector2> left = AxisPoints(beam, beam.Offset + (beam.Width / 2), count);
                var edges = Polyline2.Segments(right, false);
                edges.Add(new Segment2(right[count], left[count]));
                left.Reverse();
                edges.AddRange(Polyline2.Segments(left, false));
                edges.Add(new Segment2(left[count], right[0]));
                return edges;
            }

            List<Vector2> c = Corners(beam);
            return new List<Segment2>
            {
                new Segment2(c[0], c[1]), new Segment2(c[1], c[2]), new Segment2(c[2], c[3]), new Segment2(c[3], c[0]),
            };
        }

        /// <summary>
        /// Phần nhìn thấy của các cạnh dầm sau khi TRIM: bỏ mọi đoạn nằm trong (hoặc trên biên) vật che — thân dầm khác, cột.
        /// Giao chữ T / chữ X / dầm liền nhịp tự sạch nét, không phải lưu gì.
        /// </summary>
        public static List<Segment2> VisibleEdges(Beam beam, IEnumerable<IReadOnlyList<Vector2>> obstacles)
        {
            List<IReadOnlyList<Vector2>> list = (obstacles ?? Enumerable.Empty<IReadOnlyList<Vector2>>()).ToList();
            var result = new List<Segment2>();
            foreach (Segment2 edge in Edges(beam))
            {
                result.AddRange(VisibleParts(edge, list));
            }

            return result;
        }

        /// <summary>
        /// Đoạn <paramref name="segment"/> trừ đi phần nằm trong các đa giác LỒI <paramref name="obstacles"/> (nới <paramref name="tolerance"/> mm;
        /// mặc định <see cref="ClipTolerance"/> để nét trùng biên cũng bị che).
        /// </summary>
        public static List<Segment2> VisibleParts(Segment2 segment, IEnumerable<IReadOnlyList<Vector2>> obstacles, double tolerance = ClipTolerance)
        {
            double length = segment.Length;
            var result = new List<Segment2>();
            if (length < MinPiece)
            {
                return result;
            }

            var hidden = new List<(double From, double To)>();
            foreach (IReadOnlyList<Vector2> polygon in obstacles ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
            {
                if (polygon != null && polygon.Count >= 3 && TryClip(segment, polygon, tolerance, out double t0, out double t1)
                    && (t1 - t0) * length > Tolerance.Length)
                {
                    hidden.Add((t0, t1));
                }
            }

            double cursor = 0;
            foreach ((double from, double to) in hidden.OrderBy(h => h.From))
            {
                if (from > cursor && (from - cursor) * length >= MinPiece)
                {
                    result.Add(new Segment2(segment.PointAt(cursor), segment.PointAt(from)));
                }

                cursor = Math.Max(cursor, to);
            }

            if ((1 - cursor) * length >= MinPiece)
            {
                result.Add(new Segment2(segment.PointAt(cursor), segment.End));
            }

            return result;
        }

        /// <summary>
        /// Cyrus–Beck: phần tham số [t0, t1] ⊂ [0, 1] của đoạn nằm trong đa giác lồi (nới ra <paramref name="tolerance"/> mm — nét trên
        /// biên coi là nằm trong). false nếu không giao.
        /// </summary>
        public static bool TryClip(Segment2 segment, IReadOnlyList<Vector2> polygon, double tolerance, out double t0, out double t1)
        {
            t0 = 0;
            t1 = 1;
            int n = polygon.Count;
            bool ccw = Polyline2.SignedArea(polygon) > 0;
            Vector2 d = segment.Vector;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % n];
                Vector2 e = b - a;
                if (e.Length < Tolerance.Length)
                {
                    continue;
                }

                // Pháp tuyến hướng RA NGOÀI.
                Vector2 outward = (ccw ? new Vector2(e.Y, -e.X) : new Vector2(-e.Y, e.X)).Normalized();
                double distance = (segment.Start - a).Dot(outward) - tolerance; // > 0: điểm đầu ở ngoài cạnh này
                double rate = d.Dot(outward);
                if (Math.Abs(rate) < 1e-12)
                {
                    if (distance > 0)
                    {
                        return false; // song song và nằm ngoài
                    }

                    continue;
                }

                double t = -distance / rate;
                if (rate < 0)
                {
                    t0 = Math.Max(t0, t); // đi vào
                }
                else
                {
                    t1 = Math.Min(t1, t); // đi ra
                }

                if (t0 > t1)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Chiều dài thông thủy (mm): trục dầm trừ phần nằm trong cột (dầm cong: tỷ lệ dây cung còn lại × dài cung thật).</summary>
        public static double ClearLength(Beam beam, IEnumerable<IReadOnlyList<Vector2>> columns)
        {
            if (beam.IsCurved)
            {
                List<IReadOnlyList<Vector2>> list = (columns ?? Enumerable.Empty<IReadOnlyList<Vector2>>()).ToList();
                List<Segment2> chords = Polyline2.Segments(AxisPoints(beam, beam.Offset), false);
                double total = chords.Sum(c => c.Length);
                double visible = chords.Sum(c => VisibleParts(c, list, 0).Sum(s => s.Length));
                return total <= 0 ? 0 : AxisLength(beam) * visible / total;
            }

            Vector2 n = beam.Direction.PerpendicularLeft() * beam.Offset;
            var axis = new Segment2(beam.Start + n, beam.End + n);
            return VisibleParts(axis, columns, 0).Sum(s => s.Length);
        }

        /// <summary>Bê tông (m³) = b × h × dài thông thủy.</summary>
        public static double ConcreteVolume(Beam beam, double clearLength) => beam.Width * beam.Depth * Math.Max(0, clearLength) / 1e9;

        /// <summary>Ván khuôn (m²) = (2h + b) × dài thông thủy (chưa trừ sàn).</summary>
        public static double FormworkArea(Beam beam, double clearLength) =>
            ((2 * beam.Depth) + beam.Width) * Math.Max(0, clearLength) / 1e6;

        /// <summary>
        /// Mọi nhịp của lưới: trên mỗi trục dọc, đoạn giữa hai trục ngang liền nhau (tên "1/A-B"); trên mỗi trục ngang, đoạn giữa hai
        /// trục dọc liền nhau ("A/1-2"). Đã xoay theo lưới.
        /// </summary>
        public static List<GridSpan> GridSpans(AxisGrid grid) =>
            GridSpans(PlacedGrid.FromAxisGrid(grid ?? throw new ArgumentNullException(nameof(grid))));

        /// <summary>
        /// Như trên, lưới v2 đã đặt (G1b — từ nhịp <see cref="LaidOutSpan"/>; nhịp cung → <see cref="GridSpan.Bulge"/> cho dầm cong, G5b): tên
        /// "trục/nút đầu-nút cuối" theo tên trục cắt ở hai nút, đi theo chiều trục (như v1: dọc từ dưới lên, ngang từ trái sang).
        /// </summary>
        public static List<GridSpan> GridSpans(PlacedGrid placed)
        {
            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            GridLayoutResult layout = placed.Layout();
            var spans = new List<GridSpan>();
            foreach (LaidOutSpan span in layout.Spans)
            {
                string axis = (layout.Axis(span.AxisId)?.Name ?? string.Empty).Trim();
                string Other(GridNodeRef node) => (layout.Axis(node.Other(span.AxisId))?.Name ?? string.Empty).Trim();
                double bulge = span.Curve.IsArc ? Math.Tan(span.Curve.Sweep / 4) : 0; // Curve2 cung luôn ngược chiều kim
                spans.Add(new GridSpan(span.Curve.Start, span.Curve.End, $"{axis}/{Other(span.From)}-{Other(span.To)}", GridHosts.ForSpan(span, 0), bulge));
            }

            return spans;
        }

        /// <summary>
        /// Gắn dầm vào nhịp (G2b): <paramref name="host"/> của nhịp (lệch 0) + lệch tim của dầm; dầm vẽ ngược chiều nhịp → đổi nút đầu / cuối.
        /// Không có nhịp → bỏ gắn.
        /// </summary>
        public static void Attach(Beam beam, GridSpan? span)
        {
            if (beam is null)
            {
                throw new ArgumentNullException(nameof(beam));
            }

            if (!(span?.Host is GridSpanHost source))
            {
                beam.Host = null;
                return;
            }

            bool reversed = beam.Start.DistanceTo(span.Value.End) < beam.Start.DistanceTo(span.Value.Start);
            beam.Host = new GridSpanHost
            {
                Axis = source.Axis,
                From = (reversed ? source.To : source.From).ToList(),
                To = (reversed ? source.From : source.To).ToList(),
                Offset = beam.Offset,
            };
        }

        /// <summary>
        /// Gắn dầm vẽ từ nút <paramref name="start"/> tới nút <paramref name="end"/> (G2b — có thể qua nhiều nhịp): hai nút cùng nằm trên một trục →
        /// host = trục chung + hai nút + lệch tim; không chung trục / không phải nút lưới → bỏ gắn.
        /// </summary>
        public static void AttachBetween(Beam beam, GridNode? start, GridNode? end)
        {
            if (beam is null)
            {
                throw new ArgumentNullException(nameof(beam));
            }

            beam.Host = null;
            if (!(start is GridNode a) || !(end is GridNode b) || !a.IsGridNode || !b.IsGridNode)
            {
                return;
            }

            var first = new[] { a.AxisU!, a.AxisV! };
            var second = new[] { b.AxisU!, b.AxisV! };
            string? axis = first.FirstOrDefault(id => second.Contains(id));
            if (axis is null || first.All(second.Contains))
            {
                return;
            }

            beam.Host = new GridSpanHost { Axis = axis, From = first.ToList(), To = second.ToList(), Offset = beam.Offset };
        }

        /// <summary>Nhịp có hai đầu trùng (chiều nào cũng được) đoạn <paramref name="a"/> → <paramref name="b"/>; không có → null.</summary>
        public static GridSpan? SpanBetween(IEnumerable<GridSpan> spans, Vector2 a, Vector2 b) =>
            (spans ?? Enumerable.Empty<GridSpan>()).Where(s =>
                (s.Start.DistanceTo(a) <= ColumnRules.SamePlace && s.End.DistanceTo(b) <= ColumnRules.SamePlace)
                || (s.Start.DistanceTo(b) <= ColumnRules.SamePlace && s.End.DistanceTo(a) <= ColumnRules.SamePlace))
                .Select(s => (GridSpan?)s).FirstOrDefault();

        /// <summary>
        /// Tên dầm từ tên hai giao trục hai đầu: "1-A" → "2-A" = "A/1-2"; "1-A" → "1-B" = "1/A-B"; không cùng trục / thiếu tên → rỗng.
        /// </summary>
        public static string MarkBetween(string? startNode, string? endNode)
        {
            string[] a = (startNode ?? string.Empty).Split('-');
            string[] b = (endNode ?? string.Empty).Split('-');
            if (a.Length != 2 || b.Length != 2 || a.Concat(b).Any(p => p.Length == 0))
            {
                return string.Empty;
            }

            if (a[1] == b[1] && a[0] != b[0])
            {
                return $"{a[1]}/{a[0]}-{b[0]}";
            }

            if (a[0] == b[0] && a[1] != b[1])
            {
                return $"{a[0]}/{a[1]}-{b[1]}";
            }

            return string.Empty;
        }

        /// <summary>Nhịp có CẢ HAI đầu trong khung (theo trục X / Y bản vẽ).</summary>
        public static List<GridSpan> InWindow(IEnumerable<GridSpan> spans, Vector2 corner1, Vector2 corner2)
        {
            double minX = Math.Min(corner1.X, corner2.X) - Tolerance.Length;
            double maxX = Math.Max(corner1.X, corner2.X) + Tolerance.Length;
            double minY = Math.Min(corner1.Y, corner2.Y) - Tolerance.Length;
            double maxY = Math.Max(corner1.Y, corner2.Y) + Tolerance.Length;
            bool Inside(Vector2 p) => p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY;
            return (spans ?? Enumerable.Empty<GridSpan>()).Where(s => Inside(s.Start) && Inside(s.End)).ToList();
        }

        /// <summary>Đã có dầm trùng trục này chưa (hai đầu trùng, bất kể chiều).</summary>
        public static bool Exists(IEnumerable<(Vector2 Start, Vector2 End)> axes, Vector2 start, Vector2 end) =>
            (axes ?? Enumerable.Empty<(Vector2, Vector2)>()).Any(a =>
                (a.Start.DistanceTo(start) <= ColumnRules.SamePlace && a.End.DistanceTo(end) <= ColumnRules.SamePlace)
                || (a.Start.DistanceTo(end) <= ColumnRules.SamePlace && a.End.DistanceTo(start) <= ColumnRules.SamePlace));

        /// <summary>Đa giác tiết diện cột trên mặt bằng (vật che khi trim dầm): chữ nhật 4 góc, tròn 24 cạnh.</summary>
        public static List<Vector2> ColumnOutline(Column column)
        {
            if (column.Shape != ColumnShape.Round)
            {
                return ColumnRules.Corners(column);
            }

            double r = column.Width / 2;
            return Enumerable.Range(0, 24).Select(i => column.Center + new Vector2(r * Math.Cos(i * Math.PI / 12), r * Math.Sin(i * Math.PI / 12))).ToList();
        }

        private static BeamType Make(double width, double depth, string description) => new BeamType
        {
            Id = DefaultIdPrefix + Mm(width) + "x" + Mm(depth),
            Code = BaseCode(width, depth),
            Description = description,
            Width = width,
            Depth = depth,
            Concrete = "B20",
        };

        private static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    public static class BeamStorage
    {
        public const string DataType = "tpa.beam";

        public static readonly EnvelopeSerializer<Beam> Serializer = new EnvelopeSerializer<Beam>(DataType, 1);

        public static bool IsBeam(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    public static class BeamTypeStorage
    {
        public const string DataType = "tpa.beamtypes";

        public const string Key = "TPA_BEAMTYPES";

        public static readonly EnvelopeSerializer<BeamTypeSet> Serializer = new EnvelopeSerializer<BeamTypeSet>(DataType, 1);
    }
}
