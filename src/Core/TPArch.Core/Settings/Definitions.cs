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

        /// <summary>Ký hiệu: TG, BTCT, TCL...</summary>
        [DataMember(Name = "code", Order = 3)]
        public string Code { get; set; }

        /// <summary>Tên mẫu hatch AutoCAD: ANSI31, CROSS, NET3...</summary>
        [DataMember(Name = "hatch", Order = 4)]
        public string Hatch { get; set; }

        /// <summary>Tỉ lệ hatch cũ (số cố định) — chỉ dùng dự phòng khi không đọc được định nghĩa mẫu; tỉ lệ thật tự tính từ <see cref="HatchSpacing"/> (ADR-0018).</summary>
        [DataMember(Name = "hatchScale", Order = 5)]
        public double HatchScale { get; set; }

        /// <summary>Mật độ hatch = khoảng nét khi in (mm trên giấy). Tỉ lệ hatch tự tính theo tỷ lệ bản vẽ (<c>HatchDensity.Scale</c>).</summary>
        [DataMember(Name = "hatchSpacing", Order = 6)]
        public double HatchSpacing { get; set; } = Hatching.HatchDensity.DefaultPaperSpacing;

        /// <summary>Góc xoay mẫu hatch (độ) — vd. kính / gương AR-RROOF xoay 45° (người dùng 30/11). 0 = như mẫu.</summary>
        [DataMember(Name = "hatchAngle", Order = 7, EmitDefaultValue = false)]
        public double HatchAngle { get; set; }

        /// <summary>
        /// Layer riêng khi vẽ / đổi hatch từ ô vật liệu (id dòng layer — người dùng chốt 17/12, spec settings/material-tiles.md). Rỗng = theo layer hatch (HPLAYER) của bộ
        /// chuẩn; không ghi JSON khi rỗng (dấu bộ cũ không đổi). Hatch tool tự vẽ (tường, mặt cắt) không dùng trường này.
        /// </summary>
        public string LayerId
        {
            get => _layerId ?? string.Empty;
            set => _layerId = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        [DataMember(Name = "layerId", Order = 8, EmitDefaultValue = false)]
        private string? _layerId;

        /// <summary>
        /// Màu riêng của hatch vẽ / đổi từ ô vật liệu (người dùng chốt 17/12 lượt 5: "mặc định là màu by layer"): <see cref="MaterialColors.ByLayer"/> (256, mặc định — không ghi
        /// JSON), <see cref="MaterialColors.ByBlock"/> (0) hoặc màu Index 1–255. Số khác → ByLayer. Như <see cref="LayerId"/>: hatch tool tự vẽ (tường, mặt cắt) không dùng.
        /// </summary>
        public short Color
        {
            get => _color ?? MaterialColors.ByLayer;
            set => _color = MaterialColors.IsValid(value) && value != MaterialColors.ByLayer ? value : (short?)null;
        }

        [DataMember(Name = "color", Order = 9, EmitDefaultValue = false)]
        private short? _color;

        /// <summary>Góc hatch theo radian (vẽ AutoCAD).</summary>
        public double HatchAngleRadians => HatchAngle * System.Math.PI / 180;

        public bool HasHatch => !string.IsNullOrWhiteSpace(Hatch);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Id = string.Empty;
            Name = string.Empty;
            Code = string.Empty;
            Hatch = string.Empty;
            HatchScale = 200;
            HatchSpacing = Hatching.HatchDensity.DefaultPaperSpacing;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
            Code ??= string.Empty;
            Hatch ??= string.Empty;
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

        /// <summary>AutoCAD Color Index 1–255 (khi có <see cref="TrueColor"/> thì là màu ACI gần nhất — hiện ở tab Tiêu chuẩn).</summary>
        [DataMember(Name = "color", Order = 4)]
        public short Color { get; set; }

        /// <summary>Màu RGB "R,G,B" (vd. "179,89,0"); rỗng = dùng <see cref="Color"/>. Đổi màu ở tab Tiêu chuẩn (chọn ACI) → xóa.</summary>
        [DataMember(Name = "trueColor", Order = 5)]
        public string TrueColor { get; set; } = string.Empty;

        /// <summary>Kiểu nét (DASHED, ACAD_ISO04W100…); rỗng = Continuous.</summary>
        [DataMember(Name = "linetype", Order = 6)]
        public string Linetype { get; set; } = string.Empty;

        /// <summary>Độ dày nét in, 1/100 mm (35 = 0,35 mm); −3 = mặc định của AutoCAD.</summary>
        [DataMember(Name = "lineweight", Order = 7)]
        public int LineWeight { get; set; } = LayerStyles.DefaultLineWeight;

        /// <summary>Độ trong suốt 0–90 (%).</summary>
        [DataMember(Name = "transparency", Order = 8)]
        public int Transparency { get; set; }

        /// <summary>
        /// Kiểu nét / độ dày / trong suốt do người dùng chỉnh ở tab (chuột phải ô layer, 17/12): Áp chuẩn đặt cả giá trị mặc định (Continuous, độ dày Mặc định, 0 %) lên layer
        /// đã có. false (bảng cũ, chưa chỉnh) → chỉ đặt thuộc tính khác mặc định, giữ kiểu nét / độ dày người dùng tự đặt trong bản vẽ. Thêm trường có mặc định — không tăng version.
        /// </summary>
        [DataMember(Name = "styleSet", Order = 9, EmitDefaultValue = false)]
        public bool StyleSet { get; set; }

        /// <summary>
        /// Độ giãn nét của layer (người dùng chốt 17/12): HỆ SỐ NHÂN vào độ giãn tool tự tính theo tỷ lệ bản vẽ cho mọi nét tool vẽ lên layer này (0,5 = gạch dày gấp đôi).
        /// 0 = chưa đặt = 1 (<see cref="LayerStyles.LinetypeFactor(LayerDefinition)"/>). Thêm trường có mặc định — không tăng version.
        /// </summary>
        [DataMember(Name = "ltScale", Order = 10, EmitDefaultValue = false)]
        public double LinetypeScale { get; set; }

        /// <summary>Bản sao đủ mọi thuộc tính.</summary>
        public LayerDefinition Clone() => new LayerDefinition(Id, Name, Layer, Color)
        {
            TrueColor = TrueColor,
            Linetype = Linetype,
            LineWeight = LineWeight,
            Transparency = Transparency,
            StyleSet = StyleSet,
            LinetypeScale = LinetypeScale,
        };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Id = string.Empty;
            Name = string.Empty;
            Layer = string.Empty;
            Color = 7;
            TrueColor = string.Empty;
            Linetype = string.Empty;
            LineWeight = LayerStyles.DefaultLineWeight;
            Transparency = 0;
            LinetypeScale = 0;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
            Layer ??= string.Empty;
            TrueColor ??= string.Empty;
            Linetype ??= string.Empty;
        }
    }
}
