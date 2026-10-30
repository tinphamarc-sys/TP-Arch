using System.Runtime.Serialization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Vật liệu tường. <see cref="Id"/> là khóa nội bộ (tường lưu materialId) — không đổi khi người dùng đổi tên.
    /// <see cref="Code"/> / <see cref="Hatch"/> rỗng = người dùng chưa chọn (tường vẽ không hatch).
    /// </summary>
    [DataContract]
    public sealed class MaterialDefinition
    {
        public MaterialDefinition()
            : this(string.Empty, string.Empty, string.Empty, string.Empty, 200)
        {
        }

        public MaterialDefinition(string id, string name, string code, string hatch, double hatchScale)
        {
            Id = id;
            Name = name;
            Code = code;
            Hatch = hatch;
            HatchScale = hatchScale;
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; }

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; }

        /// <summary>Ký hiệu: GDN, GKN, AAC...</summary>
        [DataMember(Name = "code", Order = 3)]
        public string Code { get; set; }

        /// <summary>Tên mẫu hatch AutoCAD: ANSI31, CROSS, NET3...</summary>
        [DataMember(Name = "hatch", Order = 4)]
        public string Hatch { get; set; }

        [DataMember(Name = "hatchScale", Order = 5)]
        public double HatchScale { get; set; }

        /// <summary>Màu bề mặt trong mô hình 3D, "#RRGGBB" (chặng M6); rỗng = màu mặc định theo loại cấu kiện.</summary>
        [DataMember(Name = "color", Order = 6, EmitDefaultValue = false)]
        public string Color { get; set; } = string.Empty;

        /// <summary>Hatch BỀ MẶT trên mặt đứng / khai triển (gạch ốp 300x600, gỗ…) — khác <see cref="Hatch"/> là hatch MẶT CẮT; rỗng = không.</summary>
        [DataMember(Name = "surfaceHatch", Order = 7, EmitDefaultValue = false)]
        public string SurfaceHatch { get; set; } = string.Empty;

        [DataMember(Name = "surfaceHatchScale", Order = 8, EmitDefaultValue = false)]
        public double SurfaceHatchScale { get; set; }

        /// <summary>Trong suốt 0–1 trong 3D (kính); 0 = đục.</summary>
        [DataMember(Name = "transparency", Order = 9, EmitDefaultValue = false)]
        public double Transparency { get; set; }

        public bool HasHatch => !string.IsNullOrWhiteSpace(Hatch);

        public MaterialDefinition Clone() => (MaterialDefinition)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Id = string.Empty;
            Name = string.Empty;
            Code = string.Empty;
            Hatch = string.Empty;
            HatchScale = 200;
            Color = string.Empty;
            SurfaceHatch = string.Empty;
            SurfaceHatchScale = 0;
            Transparency = 0;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
            Code ??= string.Empty;
            Hatch ??= string.Empty;
            Color ??= string.Empty;
            SurfaceHatch ??= string.Empty;
        }
    }

    /// <summary>
    /// Loại cửa. <see cref="Code"/> = tiền tố đánh số khi ghi chú: D-1, W-1, VK-1...
    /// <see cref="Symbol"/> = kiểu ký hiệu vẽ (<see cref="DoorSymbol"/>); dữ liệu cũ thiếu trường này → đoán theo id.
    /// </summary>
    [DataContract]
    public sealed class DoorTypeDefinition
    {
        public DoorTypeDefinition()
            : this(string.Empty, string.Empty, string.Empty, DoorSymbol.Door1)
        {
        }

        public DoorTypeDefinition(string id, string name, string code)
            : this(id, name, code, DoorSymbol.Guess(id))
        {
        }

        public DoorTypeDefinition(string id, string name, string code, string symbol)
        {
            Id = id;
            Name = name;
            Code = code;
            Symbol = symbol;
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; }

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; }

        [DataMember(Name = "code", Order = 3)]
        public string Code { get; set; }

        [DataMember(Name = "symbol", Order = 4)]
        public string Symbol { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Id = string.Empty;
            Name = string.Empty;
            Code = string.Empty;
            Symbol = string.Empty;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
            Code ??= string.Empty;
            Symbol = DoorSymbol.Normalize(Symbol, Id);
        }
    }

    /// <summary>Layer + màu cho một loại đối tượng. <see cref="Id"/> là một trong <see cref="LayerIds"/>.</summary>
    [DataContract]
    public sealed class LayerDefinition
    {
        public LayerDefinition()
            : this(string.Empty, string.Empty, string.Empty, 7)
        {
        }

        public LayerDefinition(string id, string name, string layer, short color)
        {
            Id = id;
            Name = name;
            Layer = layer;
            Color = color;
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; }

        /// <summary>Tên hiển thị của đối tượng: "Tim tường".</summary>
        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; }

        /// <summary>Tên layer trong bản vẽ: "TPA_TIMTUONG".</summary>
        [DataMember(Name = "layer", Order = 3)]
        public string Layer { get; set; }

        /// <summary>AutoCAD Color Index 1–255.</summary>
        [DataMember(Name = "color", Order = 4)]
        public short Color { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Id = string.Empty;
            Name = string.Empty;
            Layer = string.Empty;
            Color = 7;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
            Layer ??= string.Empty;
        }
    }
}
