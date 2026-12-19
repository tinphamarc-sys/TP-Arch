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
            SeenMaterials = AddedMaterials.ToList(); // bảng tạo mới đã có đủ vật liệu mặc định (chỉ bảng CŨ đọc từ bản vẽ mới được thêm)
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

        /// <summary>Cấu tạo mặc định sàn / trần / len (Triển khai phòng TK7 — standards/project-defaults.json mục "construction").</summary>
        [DataMember(Name = "construction", Order = 13)]
        public ConstructionSettings Construction { get; set; } = null!;

        /// <summary>
        /// Vật liệu mặc định MỚI của tool đã từng thêm vào bảng của bản vẽ (vd. "glass" — 30/11): thêm MỘT lần cho bảng cũ; người dùng xóa đi thì không thêm lại.
        /// </summary>
        [DataMember(Name = "seenMaterials", Order = 14, EmitDefaultValue = false)]
        public List<string>? SeenMaterials { get; set; }

        /// <summary>
        /// Layer dim (biến DIMLAYER — dim người dùng vẽ tự vào layer này; người dùng chốt 17/12, spec settings/system-layers.md): id layer trong <see cref="Layers"/>.
        /// null = mặc định (<see cref="LayerIds.Dim"/>, không ghi ra JSON để dấu bộ cũ không đổi); rỗng = theo layer hiện hành như AutoCAD gốc. Đọc qua <see cref="DimLayer"/>.
        /// </summary>
        [DataMember(Name = "dimLayer", Order = 15, EmitDefaultValue = false)]
        public string? DimLayerId { get; set; }

        /// <summary>Layer hatch (biến HPLAYER) — như <see cref="DimLayerId"/>, mặc định <see cref="LayerIds.WallHatch"/>. Đọc qua <see cref="HatchLayer"/>.</summary>
        [DataMember(Name = "hatchLayer", Order = 16, EmitDefaultValue = false)]
        public string? HatchLayerId { get; set; }

        /// <summary>Số lẻ đơn vị dài + nút gạt theo tool (19/12, spec settings/drawing-units.md). null = không theo tool, số lẻ 0.</summary>
        [DataMember(Name = "units", Order = 17, EmitDefaultValue = false)]
        public UnitsSettings? Units { get; set; }

        /// <summary>Id layer dim đang dùng (rỗng = theo layer hiện hành).</summary>
        public string DimLayer
        {
            get => DimLayerId ?? LayerIds.Dim;
            set => DimLayerId = string.Equals(value, LayerIds.Dim, StringComparison.Ordinal) ? null : value ?? string.Empty;
        }

        /// <summary>Id layer hatch đang dùng (rỗng = theo layer hiện hành).</summary>
        public string HatchLayer
        {
            get => HatchLayerId ?? LayerIds.WallHatch;
            set => HatchLayerId = string.Equals(value, LayerIds.WallHatch, StringComparison.Ordinal) ? null : value ?? string.Empty;
        }

        /// <summary>Vật liệu mặc định thêm sau (theo thứ tự) — bảng vật liệu cũ tự có thêm một lần.</summary>
        public static readonly IReadOnlyList<string> AddedMaterials = new[] { ConstructionMaterials.Glass };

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
            Construction ??= new ConstructionSettings();
            Materials.RemoveAll(m => m is null);
            AddNewDefaultMaterials();
            DoorTypes.RemoveAll(d => d is null);
            Layers.RemoveAll(l => l is null);
            FixOldDefaultLayerNames(Layers);
        }

        /// <summary>
        /// Tên layer mặc định cũ viết sai hoa / thường → tên đúng của bảng công ty (người dùng 17/12: "A_illustrator, chữ i ghi thường"). Chỉ đổi đúng giá trị mặc định cũ của các
        /// dòng tool (người dùng tự đặt tên khác thì giữ); Áp chuẩn đổi tên layer trong bản vẽ theo (<c>SymbolTables.EnsureLayer</c> đổi chữ hoa / thường).
        /// </summary>
        public static void FixOldDefaultLayerNames(List<LayerDefinition> layers)
        {
            foreach (LayerDefinition layer in layers)
            {
                if (OldDefaultNames.TryGetValue(layer.Layer ?? string.Empty, out string? fixedName) && OldDefaultIds.Contains(layer.Id))
                {
                    layer.Layer = fixedName;
                }
            }
        }

        private static readonly Dictionary<string, string> OldDefaultNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["A_Illustrator"] = "A_illustrator",
        };

        private static readonly HashSet<string> OldDefaultIds = new HashSet<string>(StringComparer.Ordinal)
        {
            LayerIds.FinishInner, LayerIds.FinishOuter, LayerIds.Illustrator,
        };

        /// <summary>Bảng vật liệu của bản vẽ chưa từng có vật liệu mặc định mới (<see cref="AddedMaterials"/>) → thêm bản dùng sẵn, ghi đã thêm.</summary>
        public void AddNewDefaultMaterials()
        {
            SeenMaterials ??= new List<string>();
            foreach (string id in AddedMaterials)
            {
                if (SeenMaterials.Contains(id))
                {
                    continue;
                }

                SeenMaterials.Add(id);
                if (FindMaterial(id) is null && ConstructionMaterials.Find(null, id) is MaterialDefinition builtin)
                {
                    Materials.Add(new MaterialDefinition(builtin.Id, builtin.Name, builtin.Code, builtin.Hatch, builtin.HatchScale)
                    {
                        HatchSpacing = builtin.HatchSpacing,
                        HatchAngle = builtin.HatchAngle,
                    });
                }
            }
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
            Construction = new ConstructionSettings();
            DimLayerId = null;
            HatchLayerId = null;
            Units = null;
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

        /// <summary>Chủ trì / kiểm tra / giai đoạn — chỉ để template mang khối Khung tên của tab Dự án (kiểu C 15/12); khung tên đọc từ thông tin dự án.</summary>
        [DataMember(Name = "lead", Order = 3, EmitDefaultValue = false)]
        public string Lead { get; set; } = string.Empty;

        [DataMember(Name = "checker", Order = 4, EmitDefaultValue = false)]
        public string Checker { get; set; } = string.Empty;

        [DataMember(Name = "phase", Order = 5, EmitDefaultValue = false)]
        public string Phase { get; set; } = string.Empty;

        /// <summary>Ô khung tên: giá trị ở ⚙ Tiêu chuẩn, trống → giá trị cũ của dự án (bản vẽ trước 27/10).</summary>
        public static string Pick(string? setting, string? legacy) =>
            string.IsNullOrWhiteSpace(setting) ? (legacy ?? string.Empty).Trim() : setting!.Trim();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Company ??= string.Empty;
            Author ??= string.Empty;
            Lead ??= string.Empty;
            Checker ??= string.Empty;
            Phase ??= string.Empty;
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
