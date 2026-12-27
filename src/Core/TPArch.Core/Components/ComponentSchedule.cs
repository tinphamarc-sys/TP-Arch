using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;

namespace TPArch.Core.Components
{
    /// <summary>
    /// Bảng thống kê cấu kiện (R3d) đặt trên Model — BlockReference mang "tpa.componentschedule". Cột / dầm / sàn / lanh tô theo kiểu:
    /// SL, kích thước, dài hoặc diện tích, bê tông, ván khuôn. Tự cập nhật sau lệnh cấu kiện và ⟳. Spec docs/specs/components/lintels.md.
    /// </summary>
    [DataContract]
    public sealed class ComponentSchedule
    {
        public ComponentSchedule()
        {
            SetDefaults();
        }

        [DataMember(Name = "scale", Order = 1)]
        public double Scale { get; set; }

        /// <summary>Chỉ cấu kiện của tầng này; rỗng = mọi tầng.</summary>
        [DataMember(Name = "levelId", Order = 2)]
        public string LevelId { get; set; } = null!;

        [DataMember(Name = "levelName", Order = 3)]
        public string LevelName { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            LevelId ??= string.Empty;
            LevelName ??= string.Empty;
        }

        private void SetDefaults()
        {
            Scale = 100;
            LevelId = string.Empty;
            LevelName = string.Empty;
        }
    }

    /// <summary>Một dòng thống kê: một kiểu cấu kiện.</summary>
    public sealed class ComponentScheduleRow
    {
        /// <summary>Khóa dòng trên bảng (<see cref="TableKeys"/>): loại + kiểu cấu kiện; đổi mã của kiểu vẫn là dòng ấy.</summary>
        public string Key { get; set; } = string.Empty;

        public string Group { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        public string Size { get; set; } = string.Empty;

        public int Count { get; set; }

        /// <summary>Tổng dài (m) hoặc diện tích (m²) — xem <see cref="Unit"/>.</summary>
        public double Measure { get; set; }

        /// <summary>"m" hoặc "m²".</summary>
        public string Unit { get; set; } = "m";

        public double Volume { get; set; }

        public double Formwork { get; set; }
    }

    /// <summary>Khối lượng một dầm sau khi trừ cột, giao dầm chính và phần sàn.</summary>
    public sealed class BeamMeasure
    {
        public BeamMeasure(Beam beam, double clearLength, double slabThickness)
        {
            Beam = beam;
            ClearLength = clearLength;
            SlabThickness = slabThickness;
        }

        public Beam Beam { get; }

        /// <summary>Dài thông thủy (mm): trừ phần trong cột và trong dầm chính.</summary>
        public double ClearLength { get; }

        /// <summary>Bề dày sàn đè lên dầm (mm, 0 = không có sàn) — trừ khỏi chiều cao khi tính BT / VK.</summary>
        public double SlabThickness { get; }

        public double NetDepth => Math.Max(0, Beam.Depth - SlabThickness);

        public double Volume => Beam.Width * NetDepth * ClearLength / 1e9;

        public double Formwork => ((2 * NetDepth) + Beam.Width) * ClearLength / 1e6;
    }

    public static class ComponentScheduleRules
    {
        public static readonly IReadOnlyList<string> Heads = new[] { "STT", "LOẠI", "MÃ", "KÍCH THƯỚC", "SL", "DÀI / DT", "BT (m³)", "VK (m²)" };

        public static readonly IReadOnlyList<double> Widths = new[] { 10.0, 16, 24, 34, 10, 22, 18, 18 };

        /// <summary>
        /// Khối lượng từng dầm (cùng thứ tự <paramref name="beams"/>): dài thông thủy = trục trừ phần nằm trong cột cùng tầng và trong dầm
        /// CHÍNH (dầm cao hơn; cao bằng nhau thì dầm đứng trước trong danh sách là chính); trừ bề dày sàn cùng tầng đè lên dầm.
        /// </summary>
        public static List<BeamMeasure> Beams(IReadOnlyList<Beam> beams, IEnumerable<Column> columns, IEnumerable<Slab> slabs)
        {
            List<Column> columnList = (columns ?? Enumerable.Empty<Column>()).ToList();
            List<Slab> slabList = (slabs ?? Enumerable.Empty<Slab>()).ToList();
            var result = new List<BeamMeasure>();
            for (int i = 0; i < beams.Count; i++)
            {
                Beam beam = beams[i];
                var obstacles = columnList.Where(c => c.LevelId == beam.LevelId)
                    .Select(c => (IReadOnlyList<Vector2>)BeamRules.ColumnOutline(c)).ToList();
                for (int j = 0; j < beams.Count; j++)
                {
                    Beam other = beams[j];
                    if (j != i && other.LevelId == beam.LevelId
                        && (other.Depth > beam.Depth + Tolerance.Length || (Math.Abs(other.Depth - beam.Depth) <= Tolerance.Length && j < i)))
                    {
                        obstacles.AddRange(BeamRules.Pieces(other)); // dầm cong: từng tứ giác dây cung (G5b)
                    }
                }

                double clear = BeamRules.ClearLength(beam, obstacles);
                result.Add(new BeamMeasure(beam, clear, SlabOver(beam, slabList)));
            }

            return result;
        }

        /// <summary>Bề dày sàn lớn nhất cùng tầng phủ lên giữa dầm (thử hai bên trục); không có → 0.</summary>
        public static double SlabOver(Beam beam, IEnumerable<Slab> slabs)
        {
            (Vector2 middle, Vector2 direction) = BeamRules.Middle(beam); // dầm cong: giữa cung (G5b)
            Vector2 n = direction.PerpendicularLeft();
            double side = Math.Max(1, (beam.Width / 2) - 1);
            Vector2 left = middle + (n * side);
            Vector2 right = middle - (n * side);
            double thickness = 0;
            foreach (Slab slab in slabs ?? Enumerable.Empty<Slab>())
            {
                if (slab.LevelId == beam.LevelId && (SlabRules.Covers(slab, left) || SlabRules.Covers(slab, right)))
                {
                    thickness = Math.Max(thickness, slab.Thickness);
                }
            }

            return thickness < beam.Depth ? thickness : 0;
        }

        /// <summary>
        /// Gộp theo kiểu: cột, dầm, sàn (theo thứ tự kiểu), lanh tô (theo tiết diện). Cấu kiện chưa có kiểu / kiểu đã xóa → dòng theo
        /// tiết diện có dấu "?". <paramref name="levelId"/> rỗng = mọi tầng.
        /// </summary>
        public static List<ComponentScheduleRow> Rows(
            IEnumerable<Column> columns, IReadOnlyList<ColumnType> columnTypes,
            IEnumerable<BeamMeasure> beams, IReadOnlyList<BeamType> beamTypes,
            IEnumerable<Slab> slabs, IReadOnlyList<SlabType> slabTypes,
            IEnumerable<Lintel> lintels, string? levelId)
        {
            bool Keep(string level) => string.IsNullOrEmpty(levelId) || string.Equals(level, levelId, StringComparison.Ordinal);
            var rows = new List<ComponentScheduleRow>();

            rows.AddRange(Group(
                (columns ?? Enumerable.Empty<Column>()).Where(c => Keep(c.LevelId)),
                c => ColumnRules.Find(columnTypes, c.TypeId) is ColumnType t ? (Order(columnTypes, t), t.Code, t.Id) : (1000, ColumnRules.BaseCode(c.Shape, c.Width, c.Depth) + "?", string.Empty),
                c => c.SizeText,
                "Cột", "m",
                c => c.Height / 1000, ColumnRules.ConcreteVolume, ColumnRules.FormworkArea));

            rows.AddRange(Group(
                (beams ?? Enumerable.Empty<BeamMeasure>()).Where(b => Keep(b.Beam.LevelId)),
                b => BeamRules.Find(beamTypes, b.Beam.TypeId) is BeamType t ? (Order(beamTypes, t), t.Code, t.Id) : (1000, BeamRules.BaseCode(b.Beam.Width, b.Beam.Depth) + "?", string.Empty),
                b => b.Beam.SizeText,
                "Dầm", "m",
                b => b.ClearLength / 1000, b => b.Volume, b => b.Formwork));

            rows.AddRange(Group(
                (slabs ?? Enumerable.Empty<Slab>()).Where(s => Keep(s.LevelId)),
                s => SlabRules.Find(slabTypes, s.TypeId) is SlabType t ? (Order(slabTypes, t), t.Code, t.Id) : (1000, SlabRules.BaseCode(s.Thickness) + "?", string.Empty),
                s => "dày " + SlabRules.Mm(s.Thickness),
                "Sàn", "m²",
                SlabRules.Area, SlabRules.ConcreteVolume, SlabRules.FormworkArea));

            rows.AddRange(Group(
                (lintels ?? Enumerable.Empty<Lintel>()).Where(l => Keep(l.LevelId)),
                l => ((int)Math.Round(l.Width * 1000 + l.Height), "LT" + LintelRules.Mm(l.Width), string.Empty),
                l => l.SizeText,
                "Lanh tô", "m",
                l => l.Length / 1000, l => l.Volume, l => l.Formwork));

            return rows;
        }

        public static TableSpec Table(IReadOnlyList<ComponentScheduleRow> rows, ComponentSchedule schedule)
        {
            string title = "THỐNG KÊ CẤU KIỆN" + (string.IsNullOrEmpty(schedule.LevelName) ? string.Empty : " — " + schedule.LevelName.ToUpperInvariant());
            var body = rows.Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(CultureInfo.InvariantCulture), r.Group, r.Code, r.Size, r.Count.ToString(CultureInfo.InvariantCulture),
                N2(r.Measure) + " " + r.Unit, N3(r.Volume), N2(r.Formwork),
            }).ToList();
            string[] totals =
            {
                string.Empty, "TỔNG", string.Empty, string.Empty, rows.Sum(r => r.Count).ToString(CultureInfo.InvariantCulture), string.Empty,
                N3(rows.Sum(r => r.Volume)), N2(rows.Sum(r => r.Formwork)),
            };
            return new TableSpec(title, Heads, Widths, body, schedule.Scale, new[] { 1, 3 }, totals, rows.Select(r => r.Key).ToList(),
                gone => Table(rows.Where(r => !gone.Contains(r.Key)).ToList(), schedule));
        }

        private static IEnumerable<ComponentScheduleRow> Group<T>(
            IEnumerable<T> items, Func<T, (int Order, string Code, string TypeId)> key, Func<T, string> size, string group, string unit,
            Func<T, double> measure, Func<T, double> volume, Func<T, double> formwork)
        {
            var rows = new Dictionary<string, (int Order, ComponentScheduleRow Row, HashSet<string> Sizes)>(StringComparer.Ordinal);
            foreach (T item in items)
            {
                (int order, string code, string typeId) = key(item);
                if (!rows.TryGetValue(code, out var entry))
                {
                    entry = (order, new ComponentScheduleRow { Key = group + ":" + (typeId.Length > 0 ? typeId : code), Group = group, Code = code, Unit = unit }, new HashSet<string>(StringComparer.Ordinal));
                    rows[code] = entry;
                }

                entry.Row.Count++;
                entry.Row.Measure += measure(item);
                entry.Row.Volume += volume(item);
                entry.Row.Formwork += formwork(item);
                entry.Sizes.Add(size(item));
            }

            foreach (var entry in rows.Values.OrderBy(e => e.Order).ThenBy(e => e.Row.Code, StringComparer.Ordinal))
            {
                entry.Row.Size = string.Join(", ", entry.Sizes.OrderBy(s => s, StringComparer.Ordinal));
                yield return entry.Row;
            }
        }

        private static int Order<T>(IReadOnlyList<T> list, T item) where T : class
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (ReferenceEquals(list[i], item))
                {
                    return i;
                }
            }

            return 999;
        }

        private static string N2(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);

        private static string N3(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);
    }

    public static class ComponentScheduleStorage
    {
        public const string DataType = "tpa.componentschedule";

        public static readonly EnvelopeSerializer<ComponentSchedule> Serializer = new EnvelopeSerializer<ComponentSchedule>(DataType, 1);

        public static bool IsSchedule(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
