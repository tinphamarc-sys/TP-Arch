using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Components
{
    /// <summary>
    /// Kiểu sàn có tên (R3c): mã (S120), mô tả, bề dày, mác bê tông. Sàn mang <see cref="Slab.TypeId"/>; sửa kiểu → mọi sàn cùng kiểu đổi
    /// theo. Biên, tầng, cos là của TỪNG sàn. Spec docs/specs/components/slabs.md.
    /// </summary>
    [DataContract]
    public sealed class SlabType
    {
        public SlabType()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        [DataMember(Name = "code", Order = 2)]
        public string Code { get; set; } = null!;

        [DataMember(Name = "description", Order = 3)]
        public string Description { get; set; } = null!;

        /// <summary>Bề dày (mm).</summary>
        [DataMember(Name = "thickness", Order = 4)]
        public double Thickness { get; set; }

        [DataMember(Name = "concrete", Order = 5)]
        public string Concrete { get; set; } = null!;

        public string SizeText => "dày " + SlabRules.Mm(Thickness);

        public string Label => Description.Length == 0 ? Code : Code + " · " + Description;

        public SlabType Clone() => JsonCodec.Deserialize<SlabType>(JsonCodec.Serialize(this));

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
            Code = "S120";
            Description = string.Empty;
            Thickness = 120;
            Concrete = "B20";
        }
    }

    [DataContract]
    public sealed class SlabTypeSet
    {
        public SlabTypeSet()
        {
            Types = new List<SlabType>();
        }

        [DataMember(Name = "types", Order = 1)]
        public List<SlabType> Types { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Types = new List<SlabType>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Types ??= new List<SlabType>();
            Types.RemoveAll(t => t is null);
        }
    }

    /// <summary>Một đỉnh biên sàn (toạ độ bản vẽ).</summary>
    [DataContract]
    public sealed class SlabVertex
    {
        public SlabVertex()
        {
        }

        public SlabVertex(double x, double y)
        {
            X = x;
            Y = y;
        }

        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 2)]
        public double Y { get; set; }
    }

    /// <summary>
    /// Một sàn: biên kín (đa giác, toạ độ bản vẽ — BlockReference ở gốc, MOVE / ROTATE gộp vào biên khi đọc), nhãn tại
    /// (<see cref="LabelX"/>, <see cref="LabelY"/>), bề dày + bê tông chép từ kiểu, tầng, cos mặt sàn.
    /// </summary>
    [DataContract]
    public sealed class Slab
    {
        public Slab()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tên ô sàn, vd. "S1" (đánh số khi tạo).</summary>
        [DataMember(Name = "mark", Order = 2)]
        public string Mark { get; set; } = null!;

        [DataMember(Name = "typeId", Order = 3)]
        public string TypeId { get; set; } = null!;

        [DataMember(Name = "boundary", Order = 4)]
        public List<SlabVertex> Boundary { get; set; } = null!;

        [DataMember(Name = "labelX", Order = 5)]
        public double LabelX { get; set; }

        [DataMember(Name = "labelY", Order = 6)]
        public double LabelY { get; set; }

        [DataMember(Name = "thickness", Order = 7)]
        public double Thickness { get; set; }

        [DataMember(Name = "concrete", Order = 8)]
        public string Concrete { get; set; } = null!;

        [DataMember(Name = "levelId", Order = 9)]
        public string LevelId { get; set; } = null!;

        /// <summary>Cos mặt sàn (mm) = cos sàn tầng trên khi <see cref="TopByLevel"/>.</summary>
        [DataMember(Name = "topElevation", Order = 10)]
        public double TopElevation { get; set; }

        [DataMember(Name = "topByLevel", Order = 11)]
        public bool TopByLevel { get; set; }

        public IReadOnlyList<Vector2> Points => Boundary.Select(v => new Vector2(v.X, v.Y)).ToList();

        public Vector2 Label
        {
            get => new Vector2(LabelX, LabelY);
            set
            {
                LabelX = value.X;
                LabelY = value.Y;
            }
        }

        public Slab Clone() => JsonCodec.Deserialize<Slab>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Mark ??= string.Empty;
            TypeId ??= string.Empty;
            Boundary ??= new List<SlabVertex>();
            Boundary.RemoveAll(v => v is null);
            Concrete ??= string.Empty;
            LevelId ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Mark = string.Empty;
            TypeId = string.Empty;
            Boundary = new List<SlabVertex>();
            Thickness = 120;
            Concrete = "B20";
            LevelId = string.Empty;
            TopElevation = 3600;
            TopByLevel = true;
        }
    }

    public static class SlabRules
    {
        public const string DefaultIdPrefix = "st-default-";

        /// <summary>Bộ kiểu mặc định: S100, S120, S150.</summary>
        public static List<SlabType> Defaults() => new List<SlabType>
        {
            Make(100, "Sàn 100 (sê nô, ô nhỏ)"),
            Make(120, "Sàn BTCT 120"),
            Make(150, "Sàn BTCT 150"),
        };

        public static SlabType? Find(IEnumerable<SlabType>? types, string? id) =>
            string.IsNullOrEmpty(id) ? null : types?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        public static string BaseCode(double thickness) => "S" + Mm(thickness);

        public static string NextCode(IEnumerable<SlabType> types, double thickness)
        {
            var used = new HashSet<string>((types ?? Enumerable.Empty<SlabType>()).Select(t => t.Code), StringComparer.OrdinalIgnoreCase);
            string baseCode = BaseCode(thickness);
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

        public static SlabType Duplicate(IEnumerable<SlabType> types, SlabType source)
        {
            SlabType copy = (source ?? throw new ArgumentNullException(nameof(source))).Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            copy.Code = NextCode(types, copy.Thickness);
            return copy;
        }

        public static IReadOnlyList<string> Validate(IEnumerable<SlabType> types)
        {
            var errors = new List<string>();
            List<SlabType> list = (types ?? Enumerable.Empty<SlabType>()).ToList();
            if (list.Count == 0)
            {
                errors.Add("Cần ít nhất một kiểu sàn.");
            }

            foreach (SlabType type in list)
            {
                string name = type.Code.Trim().Length == 0 ? "(chưa có mã)" : type.Code.Trim();
                if (type.Code.Trim().Length == 0)
                {
                    errors.Add("Có kiểu sàn chưa có mã (vd. S120).");
                }

                if (!(type.Thickness > 0))
                {
                    errors.Add($"Kiểu {name}: bề dày phải > 0.");
                }
            }

            foreach (IGrouping<string, SlabType> duplicate in list.Where(t => t.Code.Trim().Length > 0)
                .GroupBy(t => t.Code.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                errors.Add($"Mã \"{duplicate.Key}\" bị trùng.");
            }

            return errors.Distinct().ToList();
        }

        public static bool ApplyTo(SlabType type, Slab slab)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (slab is null)
            {
                throw new ArgumentNullException(nameof(slab));
            }

            string before = JsonCodec.Serialize(slab);
            slab.TypeId = type.Id;
            slab.Thickness = type.Thickness;
            slab.Concrete = type.Concrete;
            return !string.Equals(before, JsonCodec.Serialize(slab), StringComparison.Ordinal);
        }

        /// <summary>Sàn mới từ kiểu với biên <paramref name="boundary"/> (≥ 3 đỉnh, tự xếp ngược chiều kim đồng hồ), nhãn tại <paramref name="label"/>.</summary>
        public static Slab Create(SlabType type, IReadOnlyList<Vector2> boundary, Vector2 label, string mark)
        {
            List<Vector2> points = RegionFinder.Simplify(boundary ?? throw new ArgumentNullException(nameof(boundary)));
            if (points.Count < 3 || Math.Abs(Polyline2.SignedArea(points)) < 1)
            {
                throw new ArgumentException("Biên sàn phải là vùng kín có diện tích.");
            }

            if (Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            var slab = new Slab
            {
                Id = Guid.NewGuid().ToString("D"),
                Mark = mark ?? string.Empty,
                Boundary = points.Select(p => new SlabVertex(p.X, p.Y)).ToList(),
            };
            slab.Label = RegionFinder.Contains(points, label) ? label : Centroid(points);
            ApplyTo(type, slab);
            return slab;
        }

        public static void ApplyLevel(Slab slab, string levelId, double upperSlabElevation)
        {
            slab.LevelId = levelId ?? string.Empty;
            if (slab.TopByLevel)
            {
                slab.TopElevation = upperSlabElevation;
            }
        }

        /// <summary>Diện tích (m²).</summary>
        public static double Area(Slab slab) => ArcFit.Area(slab.Points) / 1e6; // biên theo tường / dầm cong: công thức cung thật (G5b)

        /// <summary>Chu vi (m).</summary>
        public static double Perimeter(Slab slab) => ArcFit.Perimeter(slab.Points) / 1000;

        /// <summary>Bê tông (m³) = diện tích × dày.</summary>
        public static double ConcreteVolume(Slab slab) => Area(slab) * slab.Thickness / 1000;

        /// <summary>Ván khuôn đáy (m²) = diện tích (chưa trừ đáy dầm / tường đỡ).</summary>
        public static double FormworkArea(Slab slab) => Area(slab);

        /// <summary>Nhãn: "S1 · S120 · +3.600".</summary>
        public static string LabelText(Slab slab, string typeCode)
        {
            string level = (slab.TopElevation >= 0 ? "+" : "−") + (Math.Abs(slab.TopElevation) / 1000).ToString("0.000", CultureInfo.InvariantCulture);
            var parts = new List<string>();
            if (slab.Mark.Length > 0)
            {
                parts.Add(slab.Mark);
            }

            parts.Add(typeCode.Length > 0 ? typeCode : "S" + Mm(slab.Thickness));
            parts.Add(level);
            return string.Join(" · ", parts);
        }

        /// <summary>Tên ô sàn kế tiếp: "S" + số lớn nhất đang có + 1.</summary>
        public static string NextMark(IEnumerable<string> marks)
        {
            int max = 0;
            foreach (string mark in marks ?? Enumerable.Empty<string>())
            {
                if (mark != null && mark.Length > 1 && (mark[0] == 'S' || mark[0] == 's')
                    && int.TryParse(mark.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > max)
                {
                    max = n;
                }
            }

            return "S" + (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Đã có sàn cùng tầng phủ điểm này chưa.</summary>
        public static bool Covers(Slab slab, Vector2 point) => RegionFinder.Contains(slab.Points, point);

        /// <summary>Trọng tâm đa giác (dùng khi điểm nhãn nằm ngoài biên).</summary>
        public static Vector2 Centroid(IReadOnlyList<Vector2> points)
        {
            double area = Polyline2.SignedArea(points);
            if (Math.Abs(area) < 1e-9)
            {
                return new Vector2(points.Average(p => p.X), points.Average(p => p.Y));
            }

            double cx = 0;
            double cy = 0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                double cross = a.Cross(b);
                cx += (a.X + b.X) * cross;
                cy += (a.Y + b.Y) * cross;
            }

            return new Vector2(cx / (6 * area), cy / (6 * area));
        }

        internal static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static SlabType Make(double thickness, string description) => new SlabType
        {
            Id = DefaultIdPrefix + Mm(thickness),
            Code = BaseCode(thickness),
            Description = description,
            Thickness = thickness,
            Concrete = "B20",
        };
    }

    public static class SlabStorage
    {
        public const string DataType = "tpa.slab";

        public static readonly EnvelopeSerializer<Slab> Serializer = new EnvelopeSerializer<Slab>(DataType, 1);

        public static bool IsSlab(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    public static class SlabTypeStorage
    {
        public const string DataType = "tpa.slabtypes";

        public const string Key = "TPA_SLABTYPES";

        public static readonly EnvelopeSerializer<SlabTypeSet> Serializer = new EnvelopeSerializer<SlabTypeSet>(DataType, 1);
    }
}
