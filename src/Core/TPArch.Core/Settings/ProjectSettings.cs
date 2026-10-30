using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Cài đặt dự án của MỘT bản vẽ (tab "Cài đặt"). Spec: docs/specs/settings/settings-data.md, ADR-0005.
    /// Lưu trong bản vẽ dạng DataEnvelope "tpa.settings" (xem <see cref="SettingsStorage"/>).
    ///
    /// Lớp có setter vì tab Cài đặt sửa trực tiếp trên bản sao (<see cref="SettingsStorage.Clone"/>);
    /// không bao giờ sửa bản đang dùng chung.
    /// DataContractJsonSerializer KHÔNG gọi constructor → giá trị mặc định đặt trong <see cref="SetDefaults"/>.
    /// </summary>
    [DataContract]
    public sealed class ProjectSettings
    {
        public ProjectSettings()
        {
            SetDefaults();
        }

        /// <summary>Mẫu số tỷ lệ bản vẽ: 50 nghĩa là 1:50.</summary>
        [DataMember(Name = "drawingScale", Order = 1)]
        public double DrawingScale { get; set; }

        /// <summary>Chiều cao chữ trên giấy (mm), mặc định 2.5.</summary>
        [DataMember(Name = "paperTextHeightMm", Order = 2)]
        public double PaperTextHeightMm { get; set; }

        [DataMember(Name = "levels", Order = 3)]
        public LevelSettings Levels { get; set; } = null!;

        [DataMember(Name = "wallHeight", Order = 4)]
        public WallHeightSettings WallHeight { get; set; } = null!;

        [DataMember(Name = "materials", Order = 5)]
        public List<MaterialDefinition> Materials { get; set; } = null!;

        [DataMember(Name = "doorTypes", Order = 6)]
        public List<DoorTypeDefinition> DoorTypes { get; set; } = null!;

        [DataMember(Name = "layers", Order = 7)]
        public List<LayerDefinition> Layers { get; set; } = null!;

        [DataMember(Name = "naming", Order = 8)]
        public NamingSettings Naming { get; set; } = null!;

        /// <summary>Sai số / ngưỡng lưới trục v2 (standards/project-defaults.json mục "grid").</summary>
        [DataMember(Name = "grid", Order = 9)]
        public Grids.GridTolerances Grid { get; set; } = null!;

        /// <summary>Dim tự động: dimspace theo tỷ lệ (standards/project-defaults.json mục "dim").</summary>
        [DataMember(Name = "dim", Order = 10)]
        public DimSettings Dim { get; set; } = null!;

        /// <summary>Ký hiệu tag tường / cửa / cửa sổ của hồ sơ công ty (standards/symbols.json; spec tags-v2 T3).</summary>
        [DataMember(Name = "tagSymbols", Order = 11)]
        public TagSymbolSettings TagSymbols { get; set; } = null!;

        /// <summary>Khung tên — hồ sơ công ty / người vẽ (27/10: chuyển từ tab Dự án sang ⚙ Tiêu chuẩn; trống = lấy thông tin cũ của dự án).</summary>
        [DataMember(Name = "titleBlock", Order = 12)]
        public TitleBlockSettings TitleBlock { get; set; } = null!;

        /// <summary>
        /// Vật liệu hoàn thiện / kết cấu (bê tông, vữa, sơn, gạch ốp, gỗ, đá, thạch cao, kính…) cho 3D, mặt cắt, khai triển, bảng hoàn thiện
        /// (chặng M6, standards/materials.json mục "finishes"). Rỗng (bản vẽ cũ) → <see cref="Bim3d.MaterialLibrary.DefaultFinishes"/>.
        /// </summary>
        [DataMember(Name = "finishMaterials", Order = 13, EmitDefaultValue = false)]
        public List<MaterialDefinition> FinishMaterials { get; set; } = null!;

        public MaterialDefinition? FindMaterial(string? id) =>
            id is null ? null : Materials.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal));

        public DoorTypeDefinition? FindDoorType(string? id) =>
            id is null ? null : DoorTypes.FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.Ordinal));

        public LayerDefinition? FindLayer(string id) =>
            Layers.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.Ordinal));

        /// <summary>Layer theo id chuẩn (<see cref="LayerIds"/>); thiếu thì trả về layer dự phòng "TPA_KHAC" màu 7.</summary>
        public LayerDefinition GetLayer(string id) =>
            FindLayer(id) ?? new LayerDefinition(id, id, "TPA_KHAC", 7);

        public NamingRule? FindNamingRule(string objectType) =>
            Naming.Rules.FirstOrDefault(r => string.Equals(r.ObjectType, objectType, StringComparison.Ordinal));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            // JSON thiếu trường / ghi null → giữ cấu trúc hợp lệ để code dùng không phải kiểm tra null.
            Levels ??= new LevelSettings();
            WallHeight ??= new WallHeightSettings();
            Materials ??= new List<MaterialDefinition>();
            DoorTypes ??= new List<DoorTypeDefinition>();
            Layers ??= new List<LayerDefinition>();
            Naming ??= new NamingSettings();
            Grid ??= new Grids.GridTolerances();
            Dim ??= new DimSettings();
            TagSymbols ??= new TagSymbolSettings();
            TitleBlock ??= new TitleBlockSettings();
            FinishMaterials ??= new List<MaterialDefinition>();
            FinishMaterials.RemoveAll(m => m is null);
            Materials.RemoveAll(m => m is null);
            DoorTypes.RemoveAll(d => d is null);
            Layers.RemoveAll(l => l is null);
        }

        private void SetDefaults()
        {
            DrawingScale = 50;
            PaperTextHeightMm = 2.5;
            Levels = new LevelSettings();
            WallHeight = new WallHeightSettings();
            Materials = new List<MaterialDefinition>();
            DoorTypes = new List<DoorTypeDefinition>();
            Layers = new List<LayerDefinition>();
            Naming = new NamingSettings();
            Grid = new Grids.GridTolerances();
            Dim = new DimSettings();
            TagSymbols = new TagSymbolSettings();
            TitleBlock = new TitleBlockSettings();
            FinishMaterials = new List<MaterialDefinition>();
        }
    }

    /// <summary>Ô khung tên thuộc hồ sơ công ty / người vẽ (không thuộc dự án): đơn vị thiết kế, người vẽ.</summary>
    [DataContract]
    public sealed class TitleBlockSettings
    {
        [DataMember(Name = "company", Order = 1)]
        public string Company { get; set; } = string.Empty;

        [DataMember(Name = "author", Order = 2)]
        public string Author { get; set; } = string.Empty;

        /// <summary>Ô khung tên: giá trị ở ⚙ Tiêu chuẩn, trống → giá trị cũ của dự án (bản vẽ trước 27/10).</summary>
        public static string Pick(string? setting, string? legacy) =>
            string.IsNullOrWhiteSpace(setting) ? (legacy ?? string.Empty).Trim() : setting!.Trim();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Company ??= string.Empty;
            Author ??= string.Empty;
        }
    }

    /// <summary>Cao độ dùng để tính chiều cao tường và đáy dầm (mm).</summary>
    [DataContract]
    public sealed class LevelSettings
    {
        public LevelSettings()
        {
            SetDefaults();
        }

        /// <summary>Cao độ sàn – chân tường.</summary>
        [DataMember(Name = "wallBaseElevation", Order = 1)]
        public double WallBaseElevation { get; set; }

        /// <summary>Cao độ sàn trên.</summary>
        [DataMember(Name = "upperSlabElevation", Order = 2)]
        public double UpperSlabElevation { get; set; }

        /// <summary>Chiều cao dầm.</summary>
        [DataMember(Name = "beamDepth", Order = 3)]
        public double BeamDepth { get; set; }

        /// <summary>
        /// Tầng (khung công trình, ADR-0006) mà bộ cao độ này thuộc về — tường mới ghi lại để "Áp dụng lại" tính theo đúng tầng.
        /// Rỗng = cao độ cũ ở tab Cài đặt (không ghi ra JSON khi rỗng).
        /// </summary>
        [DataMember(Name = "levelId", Order = 4, EmitDefaultValue = false)]
        public string LevelId { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => LevelId ??= string.Empty;

        private void SetDefaults()
        {
            LevelId = string.Empty;
            WallBaseElevation = 0;
            UpperSlabElevation = 3600;
            BeamDepth = 400;
        }
    }

    /// <summary>Chiều cao tường: tự tính từ cao độ, hoặc nhập tay.</summary>
    [DataContract]
    public sealed class WallHeightSettings
    {
        public WallHeightSettings()
        {
            SetDefaults();
        }

        [DataMember(Name = "manual", Order = 1)]
        public bool Manual { get; set; }

        [DataMember(Name = "manualValue", Order = 2)]
        public double ManualValue { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Manual = false;
            ManualValue = 3200;
        }
    }
}
