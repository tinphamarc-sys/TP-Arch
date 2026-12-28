using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Hạng mục đối tượng mà kịch bản bản vẽ (R5a) chọn chép / không chép. Đối tượng TP-Arch xếp theo loại dữ liệu; đối tượng AutoCAD
    /// thường theo loại entity (dim → <see cref="Dims"/>, chữ / leader → <see cref="Annotations"/>, còn lại → <see cref="Other"/>).
    /// </summary>
    public static class ViewCategories
    {
        public const string Grid = "grid";

        public const string Walls = "walls";

        public const string Columns = "columns";

        public const string Beams = "beams";

        public const string Slabs = "slabs";

        public const string Rooms = "rooms";

        public const string Furniture = "furniture";

        public const string Dims = "dims";

        public const string Annotations = "annotations";

        public const string Other = "other";

        /// <summary>Thứ tự hiển thị + tên trên bảng kịch bản.</summary>
        public static readonly IReadOnlyList<(string Id, string Name)> All = new[]
        {
            (Grid, "Lưới trục"),
            (Walls, "Tường + cửa"),
            (Columns, "Cột"),
            (Beams, "Dầm"),
            (Slabs, "Sàn"),
            (Rooms, "Tag phòng"),
            (Furniture, "Đồ nội thất"),
            (Dims, "Kích thước"),
            (Annotations, "Chữ, cos, ghi chú"),
            (Other, "Nét khác"),
        };

        /// <summary>
        /// Hạng mục theo loại dữ liệu TP-Arch. "" = KHÔNG BAO GIỜ chép (khung tên, trích đoạn, bảng thống kê, khung bản vẽ, kịch bản);
        /// null = không có dữ liệu TP-Arch (xếp theo loại entity).
        /// </summary>
        public static string? ForDataType(string? type)
        {
            if (string.IsNullOrEmpty(type))
            {
                return null;
            }

            switch (type)
            {
                case "tpa.grid":
                case "tpa.gridaxis": // nét trục Polyline (27/11; trước đó block trục ADR-0012)
                case "tpa.gridbubble": // ADR-0020: mỗi bóng trục một block
                    return Grid;
                case "tpa.wall":
                case "tpa.wallregion": // vùng gộp tường nét rời (ADR-0021)
                case "tpa.opening": // block cửa riêng (ADR-0011 I3)
                    return Walls;
                case "tpa.column":
                    return Columns;
                case "tpa.beam":
                    return Beams;
                case "tpa.slab":
                    return Slabs;
                case "tpa.room":
                    return Rooms;
                case "tpa.furniture":
                case "tpa.furnitureface": // hình của món trên mặt cắt / mặt đứng
                    return Furniture;
                case AnnotationStorage.DimSetType:
                    return Dims;
                case AnnotationStorage.TagSetType:
                case AnnotationStorage.TagItemType:
                case "tpa.levelmark":
                case "tpa.callout":
                case "tpa.sectioncut":
                    return Annotations;
                case "tpa.planview":
                case "tpa.detailview":
                case "tpa.sectionview":
                case "tpa.sheet":
                case "tpa.sheetindex":
                case ScenarioStorage.ViewType:
                case Model3dStorage.DataType:
                case RoomDeployStorage.DataType:
                    return string.Empty;
            }

            return type!.EndsWith("schedule", StringComparison.Ordinal) ? string.Empty : Other;
        }
    }

    /// <summary>Lớp vẽ thêm của kịch bản (không có trong mô hình): hatch lát sàn, ghi chú trần.</summary>
    public static class ViewOverlays
    {
        public const string None = "";

        public const string Floor = "floor";

        public const string Ceiling = "ceiling";

        public static readonly IReadOnlyList<(string Id, string Name)> All = new[]
        {
            (None, "Không"),
            (Floor, "Lát sàn (hatch + vật liệu + cos sàn)"),
            (Ceiling, "Trần (vật liệu + cos trần)"),
        };
    }

    /// <summary>
    /// Kịch bản bản vẽ (R5a, spec docs/specs/project/scenarios.md): tên, tên bản vẽ, nhóm khung bản vẽ, hạng mục chép từ mặt bằng tầng,
    /// lớp vẽ thêm. Lưu NOD <see cref="ScenarioStorage.TemplatesKey"/>; sửa kịch bản → ⟳ là mọi bản vẽ theo kịch bản đó đổi.
    /// </summary>
    [DataContract]
    public sealed class ViewTemplate
    {
        public ViewTemplate()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tên hiện trên tab, vd. "Mặt bằng kiến trúc".</summary>
        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        /// <summary>Tên bản vẽ (chữ hoa), vd. "MẶT BẰNG KIẾN TRÚC" — ghép tên tầng phía sau.</summary>
        [DataMember(Name = "title", Order = 3)]
        public string Title { get; set; } = null!;

        /// <summary>Nhóm khung bản vẽ (Kiến trúc / Nội thất / Kết cấu…) khi đặt vào khung.</summary>
        [DataMember(Name = "group", Order = 4)]
        public string Group { get; set; } = null!;

        [DataMember(Name = "categories", Order = 5)]
        public List<string> Categories { get; set; } = null!;

        /// <summary><see cref="ViewOverlays"/>.</summary>
        [DataMember(Name = "overlay", Order = 6)]
        public string Overlay { get; set; } = null!;

        public bool Includes(string category) => Categories.Contains(category, StringComparer.Ordinal);

        public ViewTemplate Clone() => JsonCodec.Deserialize<ViewTemplate>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            Name ??= string.Empty;
            Title ??= string.Empty;
            Group ??= "Kiến trúc";
            Categories ??= new List<string>();
            Categories.RemoveAll(c => c is null);
            Overlay ??= ViewOverlays.None;
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Name = string.Empty;
            Title = string.Empty;
            Group = "Kiến trúc";
            Categories = new List<string>();
            Overlay = ViewOverlays.None;
        }
    }

    [DataContract]
    public sealed class ViewTemplateSet
    {
        public ViewTemplateSet()
        {
            Items = new List<ViewTemplate>();
        }

        [DataMember(Name = "items", Order = 1)]
        public List<ViewTemplate> Items { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => Items = new List<ViewTemplate>();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Items ??= new List<ViewTemplate>();
            Items.RemoveAll(t => t is null);
        }
    }

    /// <summary>
    /// Bản vẽ theo kịch bản trên Model: bản chép mặt bằng một tầng (lọc theo hạng mục của kịch bản) + lớp vẽ thêm + tên bản vẽ.
    /// Lưu trên BlockReference; điểm chèn = vị trí giao trục đầu của bản chép. ⟳ = chép lại từ mặt bằng tầng.
    /// </summary>
    [DataContract]
    public sealed class ScenarioView
    {
        public ScenarioView()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        [DataMember(Name = "templateId", Order = 2)]
        public string TemplateId { get; set; } = null!;

        [DataMember(Name = "levelId", Order = 3)]
        public string LevelId { get; set; } = null!;

        /// <summary>Handle khung mặt bằng tầng nguồn (0 / mất → tìm mặt bằng cùng tầng).</summary>
        [DataMember(Name = "planHandle", Order = 4)]
        public long PlanHandle { get; set; }

        /// <summary>Tên tự đặt; rỗng = tên kịch bản + tên tầng.</summary>
        [DataMember(Name = "title", Order = 5)]
        public string Title { get; set; } = null!;

        /// <summary>Tỷ lệ riêng của bản vẽ kịch bản (B6c3: chú thích trong bản chép phóng / thu theo); 0 = tỷ lệ tầng nguồn.</summary>
        [DataMember(Name = "scale", Order = 6)]
        public double Scale { get; set; }

        /// <summary>Handle khung bản vẽ tạo kèm (0 = không có).</summary>
        [DataMember(Name = "sheetHandle", Order = 7)]
        public long SheetHandle { get; set; }

        /// <summary>
        /// Nguồn là MẶT BẰNG ĐÃ QUÉT (V6, nút Mặt bằng — <see cref="PlanScan.Id"/>): vùng chép = khung quét, gốc bản chép = điểm gốc mặt bằng; thay <see cref="PlanHandle"/>.
        /// Rỗng = nguồn là khung mặt bằng tầng như cũ.
        /// </summary>
        [DataMember(Name = "planScan", Order = 8, EmitDefaultValue = false)]
        public string PlanScanId { get; set; } = null!;

        public ScenarioView Clone() => (ScenarioView)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            TemplateId ??= string.Empty;
            LevelId ??= string.Empty;
            Title ??= string.Empty;
            PlanScanId ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            TemplateId = string.Empty;
            LevelId = string.Empty;
            Title = string.Empty;
            PlanScanId = string.Empty;
        }
    }

    /// <summary>Kiểu hatch lớp vẽ thêm: lưới ô vuông (gạch / tấm trần) hoặc nét song song (sàn gỗ).</summary>
    public sealed class FinishPattern
    {
        public const string GridKind = "grid";

        public const string LinesKind = "lines";

        public FinishPattern(string kind, double spacing)
        {
            Kind = kind;
            Spacing = spacing;
        }

        public string Kind { get; }

        /// <summary>Khoảng cách nét (mm thật).</summary>
        public double Spacing { get; }
    }

    /// <summary>Quy tắc kịch bản bản vẽ (thuần, test <c>ScenarioViewTests</c>).</summary>
    public static class ScenarioRules
    {
        private static readonly Regex TileRegex = new Regex(@"(\d{2,4})\s*[x×*]\s*(\d{2,4})", RegexOptions.CultureInvariant);

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Tỷ lệ của bản vẽ kịch bản (B6c3, người dùng chốt 17/11 câu 2): riêng của kịch bản → tỷ lệ tầng nguồn → 1:100.</summary>
        public static double ScaleOf(ScenarioView view, double levelScale) =>
            view != null && view.Scale > 0 ? view.Scale : levelScale > 0 ? levelScale : 100;

        /// <summary>
        /// Hệ số phóng chú thích trong bản chép = tỷ lệ kịch bản ÷ tỷ lệ tầng nguồn (tầng 1:100, kịch bản 1:50 → 0,5: chữ / bóng / dim nhỏ còn một nửa); 1 = chép nguyên.
        /// </summary>
        public static double AnnotationRatio(ScenarioView view, double levelScale) =>
            levelScale > 0 ? ScaleOf(view, levelScale) / levelScale : 1;

        /// <summary>
        /// Bộ kịch bản mặc định (Id cố định — bản vẽ chưa lưu kịch bản vẫn trỏ đúng): kiến trúc, kích thước, bố trí nội thất, lát sàn,
        /// trần, định vị kết cấu.
        /// </summary>
        public static List<ViewTemplate> Defaults() => new List<ViewTemplate>
        {
            Make("kt", "Mặt bằng kiến trúc", "MẶT BẰNG KIẾN TRÚC", "Kiến trúc", ViewOverlays.None,
                ViewCategories.Grid, ViewCategories.Walls, ViewCategories.Columns, ViewCategories.Rooms, ViewCategories.Dims,
                ViewCategories.Annotations, ViewCategories.Other),
            Make("kth", "Mặt bằng kích thước", "MẶT BẰNG KÍCH THƯỚC", "Kiến trúc", ViewOverlays.None,
                ViewCategories.Grid, ViewCategories.Walls, ViewCategories.Columns, ViewCategories.Dims, ViewCategories.Annotations),
            Make("nt", "Mặt bằng bố trí nội thất", "MẶT BẰNG BỐ TRÍ NỘI THẤT", "Nội thất", ViewOverlays.None,
                ViewCategories.Grid, ViewCategories.Walls, ViewCategories.Columns, ViewCategories.Rooms, ViewCategories.Furniture,
                ViewCategories.Annotations),
            Make("ls", "Mặt bằng lát sàn", "MẶT BẰNG LÁT SÀN", "Nội thất", ViewOverlays.Floor,
                ViewCategories.Grid, ViewCategories.Walls, ViewCategories.Columns, ViewCategories.Annotations),
            Make("tr", "Mặt bằng trần", "MẶT BẰNG TRẦN", "Nội thất", ViewOverlays.Ceiling,
                ViewCategories.Grid, ViewCategories.Walls, ViewCategories.Columns, ViewCategories.Beams),
            Make("kc", "Mặt bằng định vị cột, dầm, sàn", "MẶT BẰNG ĐỊNH VỊ CỘT, DẦM, SÀN", "Kết cấu", ViewOverlays.None,
                ViewCategories.Grid, ViewCategories.Walls, ViewCategories.Columns, ViewCategories.Beams, ViewCategories.Slabs,
                ViewCategories.Dims),
        };

        /// <summary>
        /// Tên ngắn dưới hình của thẻ nội dung (tab Bản vẽ): bỏ chữ ai cũng biết ở đầu — "Mặt bằng bố trí nội thất" → "Nội thất", "Mặt bằng lát sàn" → "Lát sàn"; tên người dùng
        /// tự đặt không bắt đầu bằng các chữ đó thì giữ nguyên.
        /// </summary>
        public static string ShortName(string? name)
        {
            string full = (name ?? string.Empty).Trim();
            string text = full;
            foreach (string lead in new[] { "mặt bằng", "bố trí", "định vị" })
            {
                if (text.Length > lead.Length && text.StartsWith(lead + " ", StringComparison.OrdinalIgnoreCase))
                {
                    text = text.Substring(lead.Length).TrimStart();
                }
            }

            if (string.Equals(text, "cột, dầm, sàn", StringComparison.OrdinalIgnoreCase))
            {
                return "Kết cấu"; // tên mẫu gốc quá dài cho một nút
            }

            return text.Length == 0 ? full : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        /// <summary>Mã icon (Core <c>ToolIcons</c>) theo thứ nổi bật nhất kịch bản chép: lát sàn / trần → đồ đạc → kết cấu → phòng → chỉ kích thước.</summary>
        public static string Icon(ViewTemplate template)
        {
            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            switch (template.Overlay)
            {
                case ViewOverlays.Floor:
                    return "PlanFloor";
                case ViewOverlays.Ceiling:
                    return "PlanCeiling";
            }

            return template.Includes(ViewCategories.Furniture) ? "PlanFurniture"
                : template.Includes(ViewCategories.Beams) || template.Includes(ViewCategories.Slabs) ? "PlanStructure"
                : template.Includes(ViewCategories.Rooms) ? "PlanArch"
                : template.Includes(ViewCategories.Dims) ? "PlanDims" : "Plan";
        }

        public static ViewTemplate? Find(IEnumerable<ViewTemplate> templates, string? id) =>
            string.IsNullOrEmpty(id) ? null : templates?.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.Ordinal));

        public static IReadOnlyList<string> Validate(IReadOnlyList<ViewTemplate> templates)
        {
            var errors = new List<string>();
            if (templates is null || templates.Count == 0)
            {
                errors.Add("Cần ít nhất một kịch bản.");
                return errors;
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ViewTemplate t in templates)
            {
                string name = (t.Name ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    errors.Add("Có kịch bản chưa có tên.");
                }
                else if (!names.Add(name))
                {
                    errors.Add($"Trùng tên kịch bản \"{name}\".");
                }

                if (string.IsNullOrWhiteSpace(t.Title))
                {
                    errors.Add($"Kịch bản \"{name}\" chưa có tên bản vẽ.");
                }

                if (t.Categories.Count == 0)
                {
                    errors.Add($"Kịch bản \"{name}\" chưa chọn hạng mục nào.");
                }
            }

            return errors;
        }

        /// <summary>Tên bản vẽ: tên tự đặt, hoặc tên kịch bản + tên tầng (chữ hoa): "MẶT BẰNG KIẾN TRÚC TẦNG 1".</summary>
        public static string Title(ScenarioView view, ViewTemplate? template, string? levelName)
        {
            if (!string.IsNullOrWhiteSpace(view.Title))
            {
                return view.Title.Trim();
            }

            string head = template is null ? "MẶT BẰNG (KỊCH BẢN ĐÃ XÓA)" : template.Title.Trim().ToUpper(Invariant);
            string level = string.IsNullOrWhiteSpace(levelName) ? "(TẦNG ĐÃ XÓA)" : levelName!.Trim().ToUpper(Invariant);
            return head + " " + level;
        }

        /// <summary>Tên khung bản vẽ: "Mặt bằng kiến trúc tầng 1".</summary>
        public static string SheetName(ViewTemplate template, string levelName) =>
            (template.Name.Trim() + " " + (levelName ?? string.Empty).Trim().ToLowerInvariant()).Trim();

        /// <summary>Vùng chép (toạ độ cục bộ của lưới): khung bao lưới + bóng tên, nới thêm <paramref name="margin"/>.</summary>
        public static (Vector2 Min, Vector2 Max) SourceRegion(GridSystem grid, double bubbleRadius, double margin)
        {
            (Vector2 min, Vector2 max) = ViewRules.GridBounds(grid, bubbleRadius);
            var m = new Vector2(margin, margin);
            return (min - m, max + m);
        }

        /// <summary>Khung bao cả bản vẽ (cục bộ): vùng chép + tên bản vẽ / tỷ lệ phía dưới (theo <see cref="ViewRules.PlanTitleLayout"/>).</summary>
        public static (Vector2 Min, Vector2 Max) ContentBounds(GridSystem grid, double bubbleRadius, double textHeight, double margin)
        {
            (Vector2 min, Vector2 max) = SourceRegion(grid, bubbleRadius, margin);
            (Vector2 gridMin, _) = ViewRules.GridBounds(grid, bubbleRadius);
            double bottom = gridMin.Y - (textHeight * 3) - (textHeight * 2 * 1.25) - (textHeight * 1.8);
            return (new Vector2(min.X, Math.Min(min.Y, bottom)), max);
        }

        /// <summary>
        /// Hatch lát sàn theo chữ vật liệu: có "AxB" (600x600, 800×800…) → lưới ô A; "gỗ" → nét song song 150; "gạch", "đá", "granite",
        /// "ceramic" không ghi cỡ → lưới 600; còn lại (láng, sơn epoxy, trống…) → không hatch.
        /// </summary>
        public static FinishPattern? FloorPattern(string? finish)
        {
            string text = (finish ?? string.Empty).Trim().ToLowerInvariant();
            if (text.Length == 0)
            {
                return null;
            }

            if (TileSize(text) is double size)
            {
                return new FinishPattern(FinishPattern.GridKind, size);
            }

            if (text.Contains("gỗ") || text.Contains("laminate") || text.Contains("parquet"))
            {
                return new FinishPattern(FinishPattern.LinesKind, 150);
            }

            if (text.Contains("gạch") || text.Contains("đá") || text.Contains("granite") || text.Contains("ceramic") || text.Contains("porcelain"))
            {
                return new FinishPattern(FinishPattern.GridKind, 600);
            }

            return null;
        }

        /// <summary>Hatch trần: có "AxB" → lưới ô A; "thả" / "tấm" không ghi cỡ → lưới 600; trần phẳng (thạch cao, sơn…) → không hatch.</summary>
        public static FinishPattern? CeilingPattern(string? finish)
        {
            string text = (finish ?? string.Empty).Trim().ToLowerInvariant();
            if (TileSize(text) is double size)
            {
                return new FinishPattern(FinishPattern.GridKind, size);
            }

            return text.Contains("thả") || text.Contains("tấm") ? new FinishPattern(FinishPattern.GridKind, 600) : null;
        }

        /// <summary>Cạnh ô đầu tiên trong chữ "600x600" (mm, 50–2000); không có → null.</summary>
        public static double? TileSize(string? text)
        {
            Match match = TileRegex.Match(text ?? string.Empty);
            if (!match.Success)
            {
                return null;
            }

            double size = double.Parse(match.Groups[1].Value, Invariant);
            return size >= 50 && size <= 2000 ? size : (double?)null;
        }

        /// <summary>Ghi chú lát sàn trong phòng: tên phòng, vật liệu sàn, cos sàn hoàn thiện.</summary>
        public static IReadOnlyList<string> FloorLabel(Room room)
        {
            var lines = new List<string> { RoomHead(room) };
            if (!string.IsNullOrWhiteSpace(room.FloorFinish))
            {
                lines.Add(room.FloorFinish.Trim());
            }

            lines.Add(ProjectRules.FormatCos(room.FloorElevation));
            return lines;
        }

        /// <summary>Ghi chú trần: tên phòng, vật liệu trần, "TRẦN +2.900" (cos sàn hoàn thiện + cao trần).</summary>
        public static IReadOnlyList<string> CeilingLabel(Room room)
        {
            var lines = new List<string> { RoomHead(room) };
            if (!string.IsNullOrWhiteSpace(room.CeilingFinish))
            {
                lines.Add(room.CeilingFinish.Trim());
            }

            lines.Add("TRẦN " + ProjectRules.FormatCos(room.FloorElevation + room.CeilingHeight));
            return lines;
        }

        /// <summary>Ô xếp các bản vẽ (cột = tầng, hàng = kịch bản, đi xuống): gốc ô (hàng, cột) so với ô đầu.</summary>
        public static Vector2 CellOffset(int row, int column, double cellWidth, double cellHeight) =>
            new Vector2(column * cellWidth, -row * cellHeight);

        private static string RoomHead(Room room)
        {
            string name = (room.Name ?? string.Empty).Trim().ToUpper(Invariant);
            return string.IsNullOrWhiteSpace(room.Number) ? name : room.Number.Trim() + ". " + name;
        }

        private static ViewTemplate Make(string id, string name, string title, string group, string overlay, params string[] categories) =>
            new ViewTemplate
            {
                Id = "tpl-" + id,
                Name = name,
                Title = title,
                Group = group,
                Overlay = overlay,
                Categories = categories.ToList(),
            };
    }

    public static class ScenarioStorage
    {
        public const string ViewType = "tpa.scenarioview";

        public const string TemplatesType = "tpa.viewtemplates";

        public const string TemplatesKey = "TPA_VIEWTEMPLATES";

        public static readonly EnvelopeSerializer<ScenarioView> Views = new EnvelopeSerializer<ScenarioView>(ViewType, 1);

        public static readonly EnvelopeSerializer<ViewTemplateSet> Templates = new EnvelopeSerializer<ViewTemplateSet>(TemplatesType, 1);

        public static bool IsView(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, ViewType, StringComparison.Ordinal);
    }
}
