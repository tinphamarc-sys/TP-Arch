using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace TPArch.Core.Settings
{
    /// <summary>Một lớp cấu tạo (sàn / trần): tên, vật liệu (mã trong danh sách vật liệu ⚙ Tiêu chuẩn), dày (mm).</summary>
    [DataContract]
    public sealed class ConstructionLayer
    {
        public ConstructionLayer()
        {
            Name = string.Empty;
            MaterialId = string.Empty;
        }

        public ConstructionLayer(string name, string materialId, double thickness)
        {
            Name = name ?? string.Empty;
            MaterialId = materialId ?? string.Empty;
            Thickness = thickness;
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; }

        [DataMember(Name = "material", Order = 2)]
        public string MaterialId { get; set; }

        [DataMember(Name = "thickness", Order = 3)]
        public double Thickness { get; set; }

        public ConstructionLayer Clone() => (ConstructionLayer)MemberwiseClone();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name ??= string.Empty;
            MaterialId ??= string.Empty;
        }
    }

    /// <summary>
    /// Cấu tạo mặc định của hồ sơ công ty (Triển khai phòng TK7, người dùng chốt 02/11: mô hình thiếu cấu tạo → lấy mặc định ⚙ Tiêu chuẩn, hiện rõ và sửa được trên bảng,
    /// ghi vào phòng thành dữ liệu thật). standards/project-defaults.json mục "construction".
    /// </summary>
    [DataContract]
    public sealed class ConstructionSettings
    {
        public ConstructionSettings()
        {
            SetDefaults();
        }

        /// <summary>Dày sàn kết cấu (mm) khi mô hình chưa có sàn.</summary>
        [DataMember(Name = "slabThickness", Order = 1)]
        public double SlabThickness { get; set; }

        /// <summary>Lớp sàn, từ mặt sàn hoàn thiện đi xuống.</summary>
        [DataMember(Name = "floorLayers", Order = 2)]
        public List<ConstructionLayer> FloorLayers { get; set; } = null!;

        /// <summary>Lớp trần, từ mặt dưới trần đi lên.</summary>
        [DataMember(Name = "ceilingLayers", Order = 3)]
        public List<ConstructionLayer> CeilingLayers { get; set; } = null!;

        /// <summary>Cao len chân tường (mm); 0 = không.</summary>
        [DataMember(Name = "skirtingHeight", Order = 4)]
        public double SkirtingHeight { get; set; }

        public ConstructionSettings Clone() => new ConstructionSettings
        {
            SlabThickness = SlabThickness,
            FloorLayers = FloorLayers.Select(l => l.Clone()).ToList(),
            CeilingLayers = CeilingLayers.Select(l => l.Clone()).ToList(),
            SkirtingHeight = SkirtingHeight,
        };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            FloorLayers = (FloorLayers ?? new List<ConstructionLayer>()).Where(l => l != null && l.Thickness > 0).ToList();
            CeilingLayers = (CeilingLayers ?? new List<ConstructionLayer>()).Where(l => l != null && l.Thickness > 0).ToList();
            if (!(SlabThickness > 0))
            {
                SlabThickness = 120;
            }
        }

        private void SetDefaults()
        {
            SlabThickness = 120;
            FloorLayers = new List<ConstructionLayer>
            {
                new ConstructionLayer("Gạch lát", ConstructionMaterials.Tile, 10),
                new ConstructionLayer("Vữa lót", ConstructionMaterials.Screed, 40),
            };
            CeilingLayers = new List<ConstructionLayer> { new ConstructionLayer("Trần thạch cao khung chìm", ConstructionMaterials.Gypsum, 9) };
            SkirtingHeight = 100;
        }
    }

    /// <summary>
    /// Vật liệu cấu tạo dùng sẵn (mã cố định). Bản vẽ có vật liệu cùng mã trong ⚙ Tiêu chuẩn → dùng của bản vẽ; không có → dùng mẫu này (hatch hiện rõ, sửa được bằng
    /// cách thêm vật liệu cùng mã ở tab Tiêu chuẩn).
    /// </summary>
    public static class ConstructionMaterials
    {
        public const string Concrete = "concrete";

        public const string Screed = "screed";

        public const string Plaster = "plaster";

        public const string Tile = "tile";

        public const string Gypsum = "gypsum";

        /// <summary>Tường gạch (cùng mã với standards/materials.json) — tường suy từ nền đối tác cắt trên mặt cắt (28/11: "mất hatch").</summary>
        public const string Brick = "brick-fired";

        /// <summary>Kính / gương (người dùng 30/11: hatch AR-RROOF xoay 45°) — có trong mọi bản vẽ kể cả bảng vật liệu cũ chưa có.</summary>
        public const string Glass = "glass";

        public static readonly IReadOnlyList<MaterialDefinition> Builtin = new[]
        {
            new MaterialDefinition { Id = Brick, Name = "Tường gạch", Code = "TG", Hatch = "ANSI31", HatchScale = 200, HatchSpacing = 2 },
            new MaterialDefinition { Id = Concrete, Name = "Bê tông cốt thép", Code = "BTCT", Hatch = "BT-01", HatchScale = 2, HatchSpacing = 2 },
            new MaterialDefinition { Id = Screed, Name = "Vữa xi măng", Code = "VXM", Hatch = "AR-SAND", HatchScale = 1, HatchSpacing = 1.5 },
            new MaterialDefinition { Id = Plaster, Name = "Vữa trát", Code = "VT", Hatch = "AR-SAND", HatchScale = 1, HatchSpacing = 1.5 },
            new MaterialDefinition { Id = Tile, Name = "Gạch lát / ốp", Code = "G", Hatch = "ANSI37", HatchScale = 5, HatchSpacing = 2 },
            new MaterialDefinition { Id = Gypsum, Name = "Tấm thạch cao", Code = "TC", Hatch = "ANSI31", HatchScale = 3, HatchSpacing = 2 },
            new MaterialDefinition { Id = Glass, Name = "Kính / gương", Code = "KINH", Hatch = "AR-RROOF", HatchScale = 1, HatchSpacing = 3, HatchAngle = 45 },
        };

        /// <summary>Vật liệu theo mã: danh sách của bản vẽ trước, rồi vật liệu dùng sẵn.</summary>
        public static MaterialDefinition? Find(IEnumerable<MaterialDefinition>? drawing, string? id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            return (drawing ?? Enumerable.Empty<MaterialDefinition>()).FirstOrDefault(m => m != null && string.Equals(m.Id, id, StringComparison.Ordinal))
                ?? Builtin.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal));
        }
    }
}
