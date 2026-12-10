using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Kiểu cửa có tên (R2c, như Revit): mã D1 / S1…, mô tả, loại (Cài đặt), ký hiệu, B × H, cao đáy, chi tiết vẽ / model thư viện.
    /// Cửa mang <see cref="WallOpening.TypeId"/>; sửa kiểu → mọi cửa cùng kiểu đổi theo. Vị trí, bản lề, hướng mở là của TỪNG cửa.
    /// Spec docs/specs/walls/door-types.md.
    /// </summary>
    [DataContract]
    public sealed class DoorType
    {
        public DoorType()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Mã ngắn = số hiệu ghi trên bản vẽ / thống kê, vd. "D1".</summary>
        [DataMember(Name = "code", Order = 2)]
        public string Code { get; set; } = null!;

        [DataMember(Name = "description", Order = 3)]
        public string Description { get; set; } = null!;

        /// <summary>Id loại cửa trong Cài đặt (Cửa đi, Cửa sổ…).</summary>
        [DataMember(Name = "doorTypeId", Order = 4)]
        public string DoorTypeId { get; set; } = null!;

        /// <summary>Kiểu ký hiệu (<see cref="DoorSymbol"/>); rỗng = theo loại.</summary>
        [DataMember(Name = "symbol", Order = 5)]
        public string Symbol { get; set; } = null!;

        [DataMember(Name = "width", Order = 6)]
        public double Width { get; set; }

        [DataMember(Name = "height", Order = 7)]
        public double Height { get; set; }

        [DataMember(Name = "sillHeight", Order = 8)]
        public double SillHeight { get; set; }

        [DataMember(Name = "style", Order = 9)]
        public OpeningStyle Style { get; set; } = null!;

        /// <summary>Cấu tạo (khung, cánh, kính, phụ kiện) hiện ở hàng CẤU TẠO của bảng cửa (spec project/door-board.md B4); rỗng = để trống.</summary>
        [DataMember(Name = "construction", Order = 10, EmitDefaultValue = false)]
        public string Construction { get; set; } = null!;

        /// <summary>"900×2200".</summary>
        public string SizeText => string.Format(CultureInfo.InvariantCulture, "{0:0.#}×{1:0.#}", Width, Height);

        public DoorType Clone() => JsonCodec.Deserialize<DoorType>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Code ??= string.Empty;
            Description ??= string.Empty;
            DoorTypeId ??= string.Empty;
            Symbol ??= string.Empty;
            Construction ??= string.Empty;
            Style = (Style ?? new OpeningStyle()).Normalize();
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Code = "D1";
            Description = string.Empty;
            DoorTypeId = string.Empty;
            Symbol = string.Empty;
            Construction = string.Empty;
            Width = 900;
            Height = 2200;
            SillHeight = 0;
            Style = new OpeningStyle();
        }
    }

    /// <summary>Bộ kiểu cửa của một bản vẽ (NOD <see cref="DoorTypeStorage.Key"/>).</summary>
    [DataContract]
    public sealed class DoorTypeSet
    {
        public DoorTypeSet()
        {
            Types = new List<DoorType>();
        }

        [DataMember(Name = "types", Order = 1)]
        public List<DoorType> Types { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Types = new List<DoorType>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Types ??= new List<DoorType>();
            Types.RemoveAll(t => t is null);
        }
    }

    public static class DoorTypeRules
    {
        public const string DefaultIdPrefix = "dt-default-";

        /// <summary>Bộ mặc định: D1 cửa đi 900, D2 cửa 2 cánh 1400, DT cửa trượt 1800, S1 cửa sổ 1200×1400 (đáy 900), L1 lỗ thủng 800.</summary>
        public static List<DoorType> Defaults(ProjectSettings? settings) => new List<DoorType>
        {
            Make(settings, "D1", "Cửa đi 1 cánh", DoorSymbol.Door1),
            Make(settings, "D2", "Cửa đi 2 cánh", DoorSymbol.Door2),
            Make(settings, "DT", "Cửa trượt", DoorSymbol.Sliding),
            Make(settings, "S1", "Cửa sổ", DoorSymbol.Window),
            Make(settings, "L1", "Lỗ thủng", DoorSymbol.Hole),
        };

        public static DoorType? Find(IEnumerable<DoorType>? types, string? id) =>
            string.IsNullOrEmpty(id) ? null : types?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        /// <summary>Mã mới chưa trùng cùng tiền tố chữ: "D1" → "D2", "D3"…; "S1" → "S2".</summary>
        public static string NextCode(IEnumerable<DoorType> types, string sample)
        {
            var used = new HashSet<string>((types ?? Enumerable.Empty<DoorType>()).Select(t => t.Code), StringComparer.OrdinalIgnoreCase);
            string prefix = new string((sample ?? "D").TakeWhile(c => !char.IsDigit(c)).ToArray());
            if (prefix.Length == 0)
            {
                prefix = "D";
            }

            for (int i = 1; ; i++)
            {
                string code = prefix + i.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(code))
                {
                    return code;
                }
            }
        }

        public static DoorType Duplicate(IEnumerable<DoorType> types, DoorType source)
        {
            DoorType copy = (source ?? throw new ArgumentNullException(nameof(source))).Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            copy.Code = NextCode(types, source.Code);
            return copy;
        }

        public static IReadOnlyList<string> Validate(IEnumerable<DoorType> types)
        {
            var errors = new List<string>();
            List<DoorType> list = (types ?? Enumerable.Empty<DoorType>()).ToList();
            if (list.Count == 0)
            {
                errors.Add("Cần ít nhất một kiểu cửa.");
            }

            foreach (DoorType type in list)
            {
                string name = type.Code.Trim().Length == 0 ? "(chưa có mã)" : type.Code;
                if (type.Code.Trim().Length == 0)
                {
                    errors.Add("Có kiểu cửa chưa có mã (vd. D1).");
                }

                if (!(type.Width > 0) || !(type.Height > 0))
                {
                    errors.Add($"Kiểu {name}: bề rộng và chiều cao phải > 0.");
                }

                if (type.SillHeight < 0)
                {
                    errors.Add($"Kiểu {name}: cao đáy không được âm.");
                }
            }

            foreach (IGrouping<string, DoorType> duplicate in list.Where(t => t.Code.Trim().Length > 0)
                .GroupBy(t => t.Code.Trim(), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            {
                errors.Add($"Mã \"{duplicate.Key}\" bị trùng.");
            }

            return errors.Distinct().ToList();
        }

        /// <summary>Thông số đặt cửa theo kiểu (tên cửa = mã kiểu).</summary>
        public static OpeningTemplate ToTemplate(DoorType type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            return new OpeningTemplate
            {
                TypeId = type.Id,
                DoorTypeId = type.DoorTypeId,
                Name = type.Code,
                Symbol = type.Symbol,
                Width = type.Width,
                Height = type.Height,
                SillHeight = type.SillHeight,
                Style = type.Style.Clone(),
            };
        }

        /// <summary>Thông số từ bảng "Thông tin cửa" đưa vào kiểu (giữ Id, mã, mô tả).</summary>
        public static void FromTemplate(DoorType type, OpeningTemplate template)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            type.DoorTypeId = template.DoorTypeId ?? string.Empty;
            type.Symbol = template.Symbol ?? string.Empty;
            type.Width = template.Width;
            type.Height = template.Height;
            type.SillHeight = template.SillHeight;
            type.Style = (template.Style ?? new OpeningStyle()).Clone().Normalize();
        }

        /// <summary>
        /// Áp kiểu vào một cửa đã đặt (giữ vị trí, bản lề, hướng mở). <paramref name="center"/> = tâm mới (người gọi tính theo quy tắc
        /// "đổi bề rộng giữ khoảng cách tới nách gần"). Trả về true nếu cửa đổi.
        /// </summary>
        public static bool ApplyTo(DoorType type, WallOpening opening, double center)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            string before = JsonCodec.Serialize(opening);
            ToTemplate(type).ApplyTo(opening);
            opening.Station = center;
            return !string.Equals(before, JsonCodec.Serialize(opening), StringComparison.Ordinal);
        }

        /// <summary>Loại cửa trong Cài đặt hợp với ký hiệu (cùng Symbol, hoặc đoán theo id); không có → loại đầu tiên.</summary>
        public static string CategoryFor(ProjectSettings? settings, string symbol)
        {
            List<DoorTypeDefinition> categories = settings?.DoorTypes ?? new List<DoorTypeDefinition>();
            DoorTypeDefinition? hit = categories.FirstOrDefault(d => d.Symbol == symbol)
                ?? categories.FirstOrDefault(d => DoorSymbol.Guess(d.Id) == symbol)
                ?? (symbol == DoorSymbol.Door2 || symbol == DoorSymbol.Door4 || symbol == DoorSymbol.Sliding
                    ? categories.FirstOrDefault(d => (string.IsNullOrEmpty(d.Symbol) ? DoorSymbol.Guess(d.Id) : d.Symbol) == DoorSymbol.Door1)
                    : null)
                ?? categories.FirstOrDefault();
            return hit?.Id ?? string.Empty;
        }

        private static DoorType Make(ProjectSettings? settings, string code, string description, string symbol)
        {
            OpeningTemplate size = OpeningTemplate.DefaultFor(string.Empty, symbol);
            return new DoorType
            {
                Id = DefaultIdPrefix + code.ToLowerInvariant(),
                Code = code,
                Description = description + " " + size.Width.ToString("0", CultureInfo.InvariantCulture),
                DoorTypeId = CategoryFor(settings, symbol),
                Symbol = symbol,
                Width = size.Width,
                Height = size.Height,
                SillHeight = size.SillHeight,
                Style = new OpeningStyle().Normalize(),
            };
        }
    }

    public static class DoorTypeStorage
    {
        public const string DataType = "tpa.doortypes";

        public const string Key = "TPA_DOORTYPES";

        public static readonly EnvelopeSerializer<DoorTypeSet> Serializer = new EnvelopeSerializer<DoorTypeSet>(DataType, 1);
    }
}
