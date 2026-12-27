using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Palette
{
    /// <summary>
    /// Một nhóm nút trên tab (vd. "Tường" của tab Vẽ). <see cref="Collapsible"/> = có nút ▾ thu gọn, <see cref="StartOpen"/> = mở lần đầu.
    /// Giao diện kiểu E (24/12, ADR-0035, spec docs/specs/ui/picture-tabs.md): tên nhóm một dòng trên, mỗi nút một hình minh hoạ + tên ngắn, cam chỉ khi rê chuột / lệnh đang chạy.
    /// <see cref="Compact"/> = chỉ icon, không chữ (hàng Sửa; tên lệnh + gõ tắt ở chú thích rê chuột). Mọi nhóm có tên đều thu / mở được (▾, nhớ trên máy).
    /// </summary>
    public sealed class CommandGroup
    {
        public CommandGroup(string id, string tab, string title, int order, bool collapsible = false, bool startOpen = true, string tone = PaletteTones.Accent,
            bool compact = false)
        {
            Id = id;
            Tab = tab;
            Title = title;
            Order = order;
            Collapsible = collapsible;
            StartOpen = startOpen;
            Tone = PaletteTones.NormalizeId(tone);
            Compact = compact;
        }

        /// <summary>Mã màu nhóm (<see cref="PaletteTones"/>) — nút không tô màu theo nhóm, giữ làm dữ liệu.</summary>
        public string Tone { get; }

        /// <summary>Chỉ icon, không chữ dưới (hàng Sửa của tab Vẽ).</summary>
        public bool Compact { get; }

        public string Id { get; }

        public string Tab { get; }

        public string Title { get; }

        public int Order { get; }

        public bool Collapsible { get; }

        public bool StartOpen { get; }
    }

    /// <summary>
    /// Một nút công cụ: lệnh <c>TPA_*</c> gửi đi, tên (chú thích rê chuột "Tên · gõ tắt"), hình minh hoạ <see cref="Picture"/> (<see cref="ToolPictures"/> — kiểu E 24/12); nhóm
    /// Compact dùng icon nét <c>Tpa.Icon.&lt;Icon&gt;</c> trong Dark.xaml.
    /// </summary>
    public sealed class CommandButton
    {
        /// <param name="label">Chữ trên nút — 1–2 chữ (AGENTS.md mục 11); bỏ trống = <paramref name="name"/>. Tên đầy đủ vẫn ở chú thích rê chuột.</param>
        /// <param name="picture">Mã hình minh hoạ (<see cref="ToolPictures"/>); bỏ trống = <paramref name="icon"/>.</param>
        public CommandButton(string command, string group, string name, string icon, string? label = null, string? picture = null)
        {
            Command = command;
            Group = group;
            Name = name;
            Icon = icon;
            Label = string.IsNullOrWhiteSpace(label) ? name : label!;
            Picture = string.IsNullOrWhiteSpace(picture) ? icon : picture!;
        }

        /// <summary>Chữ ngắn dưới / cạnh icon trên nút (vd. "Từ nét" cho "Tường từ nét CAD").</summary>
        public string Label { get; }

        public string Command { get; }

        public string Group { get; }

        public string Name { get; }

        public string Icon { get; }

        /// <summary>Mã hình minh hoạ trên nút (<see cref="ToolPictures"/>).</summary>
        public string Picture { get; }
    }

    /// <summary>
    /// Bảng lệnh → chỗ bấm (V2, spec docs/specs/ui/free-drawing.md mục 7; người dùng 05/12: "mỗi chức năng một chỗ"). MỘT nguồn cho:
    ///  - nút hình của các tab ghép (Kiến trúc, Nội thất, Bản vẽ, Ghi chú, Thống kê) và nhóm nút nhúng trong tab module (Trục &amp; Cos, Hồ sơ, Đối tác —
    ///    <c>TPArch.UI.Shell.CommandGroupHost</c>): giao diện dựng nút từ <see cref="Buttons"/>, không tab nào tự vẽ lại nút này;
    ///  - chỗ của mọi lệnh khác (<see cref="Elsewhere"/>: tab khác, mini panel, đầu khung, tự chạy, chỉ gõ).
    /// Test: lệnh có thật trong code mà không có chỗ → đỏ; một lệnh hai chỗ → đỏ; icon không có trong theme → đỏ. Lệnh <c>TPA_*</c> giữ nguyên tên.
    /// </summary>
    public static class CommandPlacements
    {
        /// <summary>Kiến trúc: tường, cửa, kết cấu + hàng Sửa (mã giữ "draw" của tab Vẽ cũ — ui.json nhớ tab theo mã).</summary>
        public const string DrawTab = "draw";

        /// <summary>Nội thất: phòng, đồ đạc, sàn, trần (24/12 tách khỏi tab Vẽ).</summary>
        public const string InteriorTab = "interior";

        /// <summary>Bản vẽ: mặt bằng, mặt cắt, mặt đứng, trích đoạn, triển khai phòng, 3D (tab Triển khai cũ).</summary>
        public const string DeployTab = "deploy";

        /// <summary>Ghi chú: dim, cos, tag, ký hiệu, khung tên (24/12 tách khỏi tab Triển khai).</summary>
        public const string NotesTab = "notes";
        public const string SchedulesTab = "schedules";

        /// <summary>Tab module có nhóm nút nhúng từ bảng này.</summary>
        public const string ProjectTabId = "project";
        public const string LevelsTabId = "levels";
        public const string PublishTabId = "publish";
        public const string PartnerTabId = "partner";

        /// <summary>Tab cũ (trước V2) → tab mới chứa nút của nó: lần mở palette đầu sau cập nhật vẫn về đúng chỗ.</summary>
        private static readonly Dictionary<string, string> OldTabs = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["walls"] = DrawTab,
            ["doors"] = DrawTab,
            ["components"] = DrawTab,
            ["views"] = DeployTab,
            ["annotate"] = NotesTab,
        };

        public static readonly IReadOnlyList<CommandGroup> Groups = new[]
        {
            // Kiểu E (24/12, ADR-0035, spec docs/specs/ui/picture-tabs.md): tab theo thứ tự làm hồ sơ, nút = hình minh hoạ + 1–3 chữ. "Từ nét / từ block" nằm cạnh công cụ vẽ
            // cùng loại đối tượng (trước là nhóm Chuẩn hóa). Hàng Sửa ở CUỐI, chỉ icon, mặc định mở (người dùng 18/12). Tone chỉ là dữ liệu — icon trung tính, không tô màu nhóm.
            new CommandGroup("draw.walls", DrawTab, "Tường", 10, tone: PaletteTones.Wall),
            new CommandGroup("draw.doors", DrawTab, "Cửa", 20, tone: PaletteTones.Door),
            new CommandGroup("draw.structure", DrawTab, "Kết cấu", 30, tone: PaletteTones.Structure),
            new CommandGroup("draw.edit", DrawTab, "Sửa", 100, collapsible: true, tone: PaletteTones.Edit, compact: true),

            new CommandGroup("interior.rooms", InteriorTab, "Phòng, đồ đạc", 10, tone: PaletteTones.Interior),
            new CommandGroup("interior.floor", InteriorTab, "Sàn", 20, tone: PaletteTones.Floor), // hoàn thiện sàn sau này vào đây (spec interior/skirting.md câu 1)
            new CommandGroup("interior.ceiling", InteriorTab, "Trần", 30, tone: PaletteTones.Ceiling),

            // Bản vẽ: khối module Mặt bằng (0 — mỗi nội dung một thẻ hình) → mặt cắt, mặt đứng → phòng, 3D → khối module Mẫu phòng (30).
            new CommandGroup("deploy.views", DeployTab, "Mặt cắt, mặt đứng", 10),
            new CommandGroup("deploy.rooms", DeployTab, "Phòng, 3D", 20, tone: PaletteTones.Model3d),

            // Ghi chú: khối module Ký hiệu cos (10) nằm ngay dưới nhóm cos.
            new CommandGroup("notes.dims", NotesTab, "Kích thước, cos", 0, tone: PaletteTones.Notes),
            new CommandGroup("notes.symbols", NotesTab, "Tên, ký hiệu", 20, tone: PaletteTones.Notes),

            new CommandGroup("schedules.tables", SchedulesTab, "Bảng", 0),

            new CommandGroup("project.templates", ProjectTabId, "Mẫu dự án", 0),
            new CommandGroup("levels.grid", LevelsTabId, "Lưới trục", 0),
            new CommandGroup("levels.levels", LevelsTabId, "Cao độ", 20),
            new CommandGroup("publish.set", PublishTabId, "Bộ bản vẽ", 0),
            new CommandGroup("partner.files", PartnerTabId, "Nhận file", 0),
            new CommandGroup("partner.cad", PartnerTabId, "Nền đối tác", 10),
        };

        /// <summary>Dòng gợi ý cuối tab ghép (kiểu C 15/12, HintBar tắt được — khóa nhớ <c>hints.&lt;id&gt;</c>): tab → (id, câu).</summary>
        public static readonly IReadOnlyDictionary<string, (string Id, string Text)> TabHints = new Dictionary<string, (string Id, string Text)>(StringComparer.Ordinal)
        {
            [SchedulesTab] = ("schedules.edit", "Bấm vào bảng đã đặt để đổi cột, nhóm, cách tính."),
        };

        public static readonly IReadOnlyList<CommandButton> Buttons = new[]
        {
            // Sửa (AGENTS.md mục 21: lệnh theo nhịp AutoCAD + 1)
            new CommandButton("TPA_WALL_FILLET", "draw.edit", "Bo tường", "Fillet", "Bo góc"),
            new CommandButton("TPA_WALL_CHAMFER", "draw.edit", "Vát tường", "Chamfer", "Vát góc"),
            new CommandButton("TPA_WALL_TRIMCAD", "draw.edit", "Cắt tường", "Cut", "Cắt"),
            new CommandButton("TPA_WALL_EXTEND", "draw.edit", "Kéo dài tường", "Extend", "Kéo dài"),
            new CommandButton("TPA_WALL_OFFSET", "draw.edit", "Offset tường", "Offset", "Offset"),
            new CommandButton("TPA_WALL_COPY", "draw.edit", "Chép tường", "Copy", "Chép"),
            new CommandButton("TPA_WALL_ARRAY", "draw.edit", "Mảng tường", "Array", "Mảng"),
            new CommandButton("TPA_WALL_SPLIT", "draw.edit", "Tách tường", "Split", "Tách"),
            new CommandButton("TPA_WALL_MERGE", "draw.edit", "Gộp tường", "Merge", "Gộp"),
            new CommandButton("TPA_WALL_EXPLODE", "draw.edit", "Tách rời tường", "Explode", "Tách rời"),
            new CommandButton("TPA_WALL_TRIM", "draw.edit", "Trim giao", "Trim", "Trim"),

            new CommandButton("TPA_WALL_DRAW", "draw.walls", "Vẽ tường", "Wall"),
            new CommandButton("TPA_XREF_WALLS", "draw.walls", "Tường từ nét", "LineToWall", "Từ nét", "WallLines"), // chuẩn hóa nét có sẵn (spec project/normalize.md): hút layer → quét chọn, ở bản vẽ bất kỳ
            new CommandButton("TPA_NICHE_ADD", "draw.walls", "Hốc tường", "Niche"), // spec walls/niche.md (18/12): đặt như cửa, sửa trên mini panel hốc
            new CommandButton("TPA_XREF_SEEN", "draw.walls", "Nét thấy", "Seen", picture: "SeenLines"), // bệ cửa sổ, lan can… từ nét có sẵn

            new CommandButton("TPA_OPENING_ADD", "draw.doors", "Đặt cửa", "Door"),
            new CommandButton("TPA_XREF_DOORS", "draw.doors", "Cửa từ block", "Door", "Từ block", "DoorBlock"),
            new CommandButton("TPA_DOORTYPES", "draw.doors", "Mã cửa", "DoorCode"), // bảng Mã cửa (người dùng 14/12, spec walls/door-codes.md) — cũng mở từ ⚙ mini panel cửa
            new CommandButton("TPA_DOORLIB", "draw.doors", "Thư viện cửa", "Library", "Thư viện", "DoorLib"),

            // Kết cấu (spec free-drawing mục 3): một nút mỗi cấu kiện; theo lưới = phím T trong lệnh, kiểu = ⚙ trên mini panel (V3 06/12).
            new CommandButton("TPA_COLUMN_PLACE", "draw.structure", "Đặt cột", "Column"),
            new CommandButton("TPA_XREF_COLUMNS", "draw.structure", "Cột từ nét", "Column", picture: "ColumnLines"),
            new CommandButton("TPA_BEAM_DRAW", "draw.structure", "Vẽ dầm", "Beam"),
            new CommandButton("TPA_SLAB_PICK", "draw.structure", "Tạo sàn", "Slab"),

            new CommandButton("TPA_ROOM_PLACE", "interior.rooms", "Đặt phòng", "Room"),
            new CommandButton("TPA_FURNITURE_PLACE", "interior.rooms", "Đặt đồ", "Furniture"),

            new CommandButton("TPA_SKIRTING", "interior.floor", "Len tường", "Skirting"), // len chân tường (21/12) — dùng chung bộ vẽ chỉ trần, theo sàn
            new CommandButton("TPA_CEILING_STEP", "interior.ceiling", "Giật cấp", "CeilingStep"),
            new CommandButton("TPA_CEILING_CURTAIN", "interior.ceiling", "Khe rèm", "Curtain"),
            new CommandButton("TPA_CEILING_LED", "interior.ceiling", "Khe LED", "Led"),
            new CommandButton("TPA_CEILING_MOLDING", "interior.ceiling", "Chỉ trần", "Molding"),
            new CommandButton("TPA_CEILING_APPLY", "interior.ceiling", "Áp trần", "ApplyCeiling"),

            new CommandButton("TPA_SECTION_VIEW", "deploy.views", "Mặt cắt", "Section"),
            new CommandButton("TPA_ELEVATION_VIEW", "deploy.views", "Mặt đứng", "Elevation"),
            new CommandButton("TPA_CALLOUT", "deploy.views", "Trích đoạn", "Callout"),
            new CommandButton("TPA_ROOM_DEPLOY", "deploy.rooms", "Triển khai phòng", "Room", "Triển khai", "RoomDeploy"),
            new CommandButton("TPA_3D_BUILD", "deploy.rooms", "Dựng 3D", "Cube"),
            new CommandButton("TPA_3D_VIEW", "deploy.rooms", "Xem 3D / mặt bằng", "Orbit", "Xem 3D"),

            new CommandButton("TPA_DIM_AUTO", "notes.dims", "Dim", "Dim"),
            new CommandButton("TPA_LEVELMARK", "notes.dims", "Ghi cos", "Levels"),
            new CommandButton("TPA_TAG_WALL", "notes.symbols", "Tag tường", "Wall", picture: "TagWall"),
            new CommandButton("TPA_TAG_DOOR", "notes.symbols", "Tag cửa", "Door", picture: "TagDoor"),
            new CommandButton("TPA_TAG_SYMBOLS", "notes.symbols", "Mẫu ký hiệu tag", "Tag", "Mẫu tag", "TagSymbols"), // bảng thiết kế ký hiệu tag

            // Bảng tự khớp khi sửa tường / cửa / cấu kiện (WallScheduleWatcher, ComponentScheduleWatcher) → không cần nút Cập nhật.
            new CommandButton("TPA_DOOR_SCHEDULE", "schedules.tables", "Bảng cửa", "Door", "Cửa", "TableDoor"),
            new CommandButton("TPA_DOOR_BOARD", "schedules.tables", "Bảng hình cửa", "DoorBoard", "Hình cửa"), // hình mặt đứng + mặt bằng theo mã (spec project/door-board.md)
            new CommandButton("TPA_WALL_SCHEDULE", "schedules.tables", "Bảng tường", "Wall", "Tường", "TableWall"),
            new CommandButton("TPA_COMPONENT_SCHEDULE", "schedules.tables", "Bảng cấu kiện", "Column", "Cấu kiện", "TableColumn"),
            new CommandButton("TPA_ROOM_SCHEDULE", "schedules.tables", "Bảng phòng", "Room", "Phòng", "TableRoom"),
            new CommandButton("TPA_FURNITURE_SCHEDULE", "schedules.tables", "Bảng đồ nội thất", "Furniture", "Nội thất", "TableFurniture"),
            new CommandButton("TPA_CEILING_MOLDING_SCHEDULE", "schedules.tables", "Bảng chỉ trần", "Molding", "Chỉ trần", "TableMolding"), // dài theo mặt tường × đơn giá (CT4, 21/12)
            new CommandButton("TPA_SKIRTING_SCHEDULE", "schedules.tables", "Bảng len", "Skirting", "Len", "TableSkirting"), // spec skirting.md câu 6: dài theo mặt tường, trừ khúc cửa

            // Mẫu dự án: layer, vật liệu, chữ, ký hiệu, kiểu, mẫu triển khai, khung tên — dùng lại cho dự án khác (V5).
            new CommandButton("TPA_TEMPLATE_SAVE", "project.templates", "Lưu thiết lập bản vẽ này thành mẫu", "Save", "Lưu mẫu", "TemplateSave"),
            new CommandButton("TPA_PROJECT_IMPORT", "project.templates", "Nhập file mẫu", "Import", "Nhập mẫu", "TemplateImport"),
            new CommandButton("TPA_PROJECT_RESET", "project.templates", "Về thiết lập gốc của tool", "Reset", "Mẫu gốc", "TemplateReset"),

            new CommandButton("TPA_GRID_QUICK", "levels.grid", "Lưới theo khoảng trục", "Grid", "Vẽ lưới"),
            new CommandButton("TPA_GRID_SINGLE", "levels.grid", "Một trục tự do", "Axis", "Trục đơn", "GridOne"),
            new CommandButton("TPA_GRID_FROM_CURVES", "levels.grid", "Lưới từ nét CAD", "ScanGrid", "Quét lưới", "GridLines"),
            new CommandButton("TPA_XREF_GRID", "levels.grid", "Lưới từ nét + tên trục có sẵn", "ScanGrid", "Kèm tên", "GridNamed"),
            new CommandButton("TPA_LEVEL_AXIS", "levels.levels", "Cao độ theo cao tầng", "Levels", "Vẽ cao độ", "LevelSet"),
            new CommandButton("TPA_LEVEL_SINGLE", "levels.levels", "Một cos tự do", "LevelSingle", "Cos đơn", "LevelOne"),
            new CommandButton("TPA_LEVEL_SCAN", "levels.levels", "Cao độ từ nét CAD", "Scope", "Quét cos", "LevelLines"),

            new CommandButton("TPA_SHEET_NEW", "publish.set", "Khung tên", "TitleBlock", picture: "Sheet"), // 24/12: về tab Hồ sơ, cạnh danh sách tờ (trước ở nhóm Chú thích)
            new CommandButton("TPA_SHEET_INDEX", "publish.set", "Bảng danh mục bản vẽ", "Table", "Danh mục", "SheetList"),
            new CommandButton("TPA_SHEET_RENUMBER", "publish.set", "Đánh lại số hiệu", "Tag", "Đánh số", "Renumber"),

            new CommandButton("TPA_PARTNER_SCAN", "partner.files", "Quét file đối tác gửi lại", "Import", "Quét file", "PartnerScan"),
            new CommandButton("TPA_PARTNER_SCAN_SELF", "partner.files", "Quét file đang mở", "Scope", "File này", "PartnerSelf"),
            new CommandButton("TPA_PARTNER_CHANGES", "partner.files", "Bảng thay đổi", "Table", "Thay đổi", "PartnerChanges"),
            new CommandButton("TPA_ADOPT", "partner.files", "Nhận block / nét thành của tool", "Add", "Nhận nuôi", "PartnerAdopt"),
            new CommandButton("TPA_XREF_NORMALIZE", "partner.cad", "Mở xref / block để làm bên trong", "Xref", "Mở xref", "OpenXref"), // Xong / Hủy / Dọn ở thanh đầu palette (V7)
        };

        private const string ProjectTab = "Tab Dự án";
        private const string LevelsTab = "Tab Trục & Cos";
        private const string PublishTab = "Tab Hồ sơ";
        private const string StandardsTab = "Tab ⚙ Tiêu chuẩn";
        private const string Header = "Đầu khung palette";
        private const string Rail = "Thanh icon dọc";
        private const string Panel = "Mini panel";
        private const string Auto = "Tự chạy (sau lệnh / sự kiện)";
        private const string Typed = "Chỉ gõ lệnh / ribbon";

        /// <summary>Lệnh không có nút trên tab ghép: chỗ người dùng bấm / cách lệnh chạy.</summary>
        public static readonly IReadOnlyDictionary<string, string> Elsewhere = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TPA_PROJECT_SAVE"] = ProjectTab + " (Lưu) / khối Ký hiệu cos (Lưu)",
            ["TPA_XREF_DONE"] = "Thanh Đang chuẩn hóa ở đầu palette (✓ Xong)",
            ["TPA_XREF_CANCEL"] = "Thanh Đang chuẩn hóa ở đầu palette (✕ Hủy)",
            ["TPA_BLOCK_OPEN"] = "Mở xref / block tự gọi khi bấm trúng block; gợi ý Mở khi chọn block đã chuẩn hóa",
            ["TPA_BLOCK_DONE"] = "Thanh Đang chuẩn hóa ở đầu palette (✓ Xong khi đang mở block)",
            ["TPA_XREF_SCOPE"] = "Thanh Đang chuẩn hóa ở đầu palette (Dọn ngoài vùng)",
            ["TPA_PROJECT_EXPORT"] = ProjectTab + " (Xuất trên thẻ mẫu)",

            ["TPA_LEVELS_FORM"] = Panel + " trục cos (Bảng cao độ) / bảng Vẽ cao độ",
            ["TPA_GRID_PLACE"] = LevelsTab + " (thẻ lưới đã lưu ★)",
            ["TPA_LEVEL_PLACE"] = LevelsTab + " (thẻ cao độ đã lưu ★)",
            ["TPA_LEVEL_SAVE"] = Panel + " trục cos (★ Lưu)",
            ["TPA_GRID_SAVE"] = Panel + " lưới (★ Lưu)",
            ["TPA_GRID_FORM"] = Panel + " lưới ▸ Bảng đầy đủ",
            ["TPA_GRID_AXIS"] = Panel + " lưới ▸ Vẽ trục",
            ["TPA_GRID_CHECK"] = Panel + " lưới ▸ Kiểm tra",
            ["TPA_LEVEL_AXIS_EDIT"] = Panel + " trục cos",
            ["TPA_DIM_SET_EDIT"] = Panel + " bộ dim",
            ["TPA_DOOR_TAG_EDIT"] = Panel + " ký hiệu cửa",
            ["TPA_VIEW_EDIT"] = Panel + " khung nhìn (đường cắt, mặt cắt, vùng trích, trích đoạn)",
            ["TPA_VIEW_GOTO"] = Panel + " khung nhìn (Đến hình)",
            ["TPA_VIEW_DRAW"] = Panel + " khung nhìn (Vẽ nửa còn thiếu)",
            ["TPA_PLAN_VIEW"] = Typed + " (khung mặt bằng tầng — bản vẽ cũ; V4 bỏ khỏi tab)",

            ["TPA_SCENARIO_VIEW"] = "Tab Bản vẽ › Mặt bằng (thẻ nội dung: kiến trúc, nội thất, lát sàn, trần…)", // V6-6: mặt bằng đã quét × nội dung
            ["TPA_VIEW_TEMPLATES"] = "Tab Bản vẽ › Mặt bằng (Sửa mẫu)",
            ["TPA_LEVELMARK_NEW"] = "Tab Ghi chú › khối Ký hiệu cos (+)",
            ["TPA_SECTION_SYMBOL"] = Typed + " (Mẫu ký hiệu cắt)",

            ["TPA_SHEET_GOTO"] = PublishTab,
            ["TPA_SHEET_MOVE"] = PublishTab,
            ["TPA_SHEET_EDIT"] = PublishTab,
            ["TPA_SHEET_SETUP"] = Panel + " khung tên",
            ["TPA_SHEET_ARRANGE"] = Panel + " khung tên (chọn nhiều)",

            ["TPA_SETTINGS_SAVE"] = StandardsTab + " (Bộ › Lưu)",
            ["TPA_SETTINGS_LOAD"] = StandardsTab + " (Bộ › bấm một bộ tiêu chuẩn)",
            ["TPA_SETTINGS_APPLY"] = StandardsTab + " (Áp vào bản vẽ)",
            ["TPA_LAYER_ASSIGN"] = StandardsTab + " (bấm ô layer khi đang chọn đối tượng)",
            ["TPA_LAYER_CURRENT"] = StandardsTab + " (bấm ô layer khi chưa chọn gì)",
            ["TPA_LAYER_ROUTE"] = StandardsTab + " (chuột phải ô layer › Làm layer dim / hatch)",
            ["TPA_LAYER_PICK"] = StandardsTab + " (hút layer)",
            ["TPA_MATERIAL_ASSIGN"] = StandardsTab + " (bấm ô vật liệu khi đang chọn hatch)",
            ["TPA_MATERIAL_HATCH"] = StandardsTab + " (bấm ô vật liệu khi chưa chọn gì → lệnh HATCH)",
            ["TPA_MATERIAL_PICK"] = StandardsTab + " (hút vật liệu)",
            ["TPA_DIM_SAMPLE_PICK"] = StandardsTab + " (Kiểu dim · hút mẫu)",
            ["TPA_DIM_APPLY"] = StandardsTab + " (Kiểu dim · Áp dim chọn)",

            ["TPA_SHORTCUTS"] = Header + " (⌨)",
            ["TPA_UPDATE"] = Header + " / tab Thiết lập (⬆)",
            ["TPA_VIEW_UPDATE"] = Header + " (⟳ Cập nhật tất cả)",
            ["TPA_WALL_REGEN"] = Header + " (⟳ Cập nhật tất cả)",
            ["TPA_COMPONENT_REGEN"] = Header + " (⟳ Cập nhật tất cả)",
            ["TPA_SHEET_UPDATE"] = Header + " (⟳ Cập nhật tất cả)",
            ["TPA_REFRESH_DONE"] = Header + " (cuối chuỗi ⟳)",
            ["TPA_SHARE_ASSIGN"] = Rail + " (Bộ dữ liệu dự án, dưới Đối tác)",
            ["TPA_SHARE_APPLY"] = Rail + " (Bộ dữ liệu dự án, dưới Đối tác)",
            ["TPA_XREF_UPDATE"] = Rail + " (Ghi xref — sáng cam khi có cửa chờ ghi)",
            ["TPA_GROUP_EDIT"] = Header + " (thanh Đang sửa block tầng) / ribbon",
            ["TPA_GROUP_SAVE"] = Header + " (thanh Đang sửa block tầng) / ribbon",
            ["TPA_PALETTE"] = Typed,
            ["TPA_DIAG"] = Typed,
            ["TPA_PERF"] = Typed + " (đo tốc độ bộ triển khai — gửi kèm log khi thấy chậm)",

            ["TPA_WALL_QUICKEDIT"] = Panel + " tường",

            // V3 06/12 (spec free-drawing mục 4): sửa / kiểu / bảng của MỘT loại đối tượng → mini panel của nó (không nút trùng tab ↔ panel).
            ["TPA_WALLTYPES"] = Panel + " tường (⚙ Kiểu — cả lúc vẽ)",
            ["TPA_WALL_DELETE"] = Panel + " tường (Xóa)",
            ["TPA_DOOR_CATEGORIES"] = Panel + " cửa › Nâng cao (Loại cửa)",
            ["TPA_LINTEL_SETTINGS"] = Panel + " cửa › Nâng cao (Lanh tô ⚙)",
            ["TPA_OPENING_REPLACE"] = Panel + " cửa › Nâng cao (Thay nhiều cửa)",
            ["TPA_OPENING_EDIT"] = Panel + " cửa (Dời)",
            ["TPA_OPENING_FLIP"] = Panel + " cửa (Lật bản lề / Mở vào ra) / gõ lệnh",
            ["TPA_OPENING_DELETE"] = Panel + " cửa (Xóa) / gõ lệnh",
            ["TPA_COLUMN_TYPES"] = Panel + " cột (⚙ Kiểu — cả lúc đặt)",
            ["TPA_BEAM_TYPES"] = Panel + " dầm (⚙ Kiểu — cả lúc vẽ)",
            ["TPA_SLAB_TYPES"] = Panel + " sàn (⚙ Kiểu — cả lúc tạo)",
            ["TPA_COLUMN_GRID"] = "Dòng lệnh Đặt cột (T Trục) / gõ lệnh",
            ["TPA_BEAM_GRID"] = "Dòng lệnh Vẽ dầm (T Trục) / gõ lệnh",
            ["TPA_ROOM_UPDATE"] = Panel + " phòng (⟳ Cập nhật theo tường) / " + Header + " (⟳)",
            ["TPA_OPENING_QUICKEDIT"] = Panel + " cửa",
            ["TPA_OPENING_SAMPLE"] = Panel + " cửa (mẫu 3 mặt)",
            ["TPA_DOOR_DRAG"] = Panel + " cửa (nhấn giữ kéo ô mẫu ra bản vẽ)",
            ["TPA_DOOR_SAMPLE"] = Panel + " cửa (ô mẫu)",
            ["TPA_SEEN_EDIT"] = Panel + " nét thấy",
            ["TPA_NICHE_EDIT"] = Panel + " hốc tường",
            ["TPA_COLUMN_QUICKEDIT"] = Panel + " cột",
            ["TPA_BEAM_QUICKEDIT"] = Panel + " dầm",
            ["TPA_SLAB_QUICKEDIT"] = Panel + " sàn",
            ["TPA_PART_EDIT"] = Panel + " cấu kiện vẽ rời (mặt cắt, mặt đứng)",
            ["TPA_ROOM_QUICKEDIT"] = Panel + " phòng",
            ["TPA_FURNITURE_QUICKEDIT"] = Panel + " đồ",
            ["TPA_FURNITURE_MOVE"] = "Tay nắm giữa món đồ đang chọn",
            ["TPA_CEILING_MOLDING_EDIT"] = Panel + " chỉ trần",
            ["TPA_CEILING_MOLDING_PICK"] = Panel + " chỉ trần (⌖ lấy biên dạng)",
            ["TPA_CEILING_MOLDING_BIND"] = Panel + " chỉ trần (⌖ Nét trần)",
            ["TPA_CEILING_MOLDING_INSERT"] = Panel + " chỉ trần (chuột phải biên dạng → Chèn ra bản vẽ)",
            ["TPA_SKIRTING_EDIT"] = Panel + " len tường",
            ["TPA_SKIRTING_PICK"] = Panel + " len tường (⌖ lấy biên dạng)",
            ["TPA_SKIRTING_BIND"] = Panel + " len tường (⌖ Nét sàn)",
            ["TPA_SKIRTING_INSERT"] = Panel + " len tường (chuột phải biên dạng → Chèn ra bản vẽ)",
            ["TPA_GRID_AXIS_EDIT"] = Panel + " trục",
            ["TPA_ROOM_DEPLOY_LINTEL"] = Panel + " lanh tô (hình triển khai)",
            ["TPA_ROOM_DEPLOY_PART"] = Panel + " cấu kiện (hình triển khai)",
            ["TPA_ROOM_DEPLOY_LEVEL"] = Panel + " ký hiệu cao độ (hình triển khai)",
            ["TPA_ROOM_DEPLOY_NOTE"] = Panel + " ghi chú vật liệu (hình triển khai)",
            ["TPA_ROOM_DEPLOY_MARKUP"] = Panel + " ký hiệu mặt bằng phòng",
            ["TPA_ROOM_DEPLOY_SETTINGS"] = Panel + " ký hiệu hướng nhìn (Thiết lập bộ)",
            ["TPA_ROOM_DEPLOY_APPLY"] = Panel + " Thiết lập bộ triển khai",
            ["TPA_ROOM_DEPLOY_CEILING_EDGE"] = Panel + " nét trần (dim ảo)",
            ["TPA_DEPLOY_SHEET_GOTO"] = Panel + " trích đoạn (phím Tab)",
            ["TPA_WALL_FROMCURVE"] = "Vẽ tường (phím N Từ nét ở lượt điểm đầu — 17/12)",
            ["TPA_WALL_ASSIGN"] = "Vẽ tường (phím L Theo lưới ở lượt điểm đầu — 17/12)",
            ["TPA_PARTNER_OPENING"] = Panel + " cửa nền đối tác",
            ["TPA_PARTNER_OPENING_ADD"] = Panel + " cửa nền đối tác (thêm ô cửa)",
            ["TPA_SELECT_ONLY"] = Panel + " (chip Chỉ chọn)",
            ["TPA_XREF_PICK"] = "Bấm cấu kiện xref trên hình triển khai",
            ["TPA_ROOM_DEPLOY_PICK"] = "Bấm cấu kiện trên hình triển khai (gốc trong block tầng)",
            ["TPA_DEPLOY_MATCH"] = "Nút trên thông báo \"không khớp\"",

            ["TPA_WALL_GRIPAPPLY"] = Auto,
            ["TPA_WALL_SCHEDULE_UPDATE"] = Auto,
            ["TPA_COMPONENT_SCHEDULE_UPDATE"] = Auto,
            ["TPA_GRID_GRIPAPPLY"] = Auto,
            ["TPA_OPENING_SYNC"] = Auto,
            ["TPA_OPENING_SYNC_AUTO"] = Auto,
            ["TPA_NICHE_SYNC_AUTO"] = Auto,
            ["TPA_CEILING_MOLDING_SYNC_AUTO"] = Auto,
            ["TPA_SKIRTING_DOORS_AUTO"] = Auto, // len đi theo cửa đi vừa dời / xóa / đổi rộng (24/12)
            ["TPA_COMPONENT_SYNC"] = Auto,
            ["TPA_COMPONENT_SYNC_AUTO"] = Auto,
            ["TPA_PART_SYNC_AUTO"] = Auto,
            ["TPA_INTERIOR_SYNC"] = Auto,
            ["TPA_INTERIOR_SYNC_AUTO"] = Auto,
            ["TPA_ROOM_WALLS_AUTO"] = Auto, // phòng cạnh tường vừa đổi tính lại (26/12)
            ["TPA_SYMBOL_SYNC"] = Auto,
            ["TPA_SYMBOL_SYNC_AUTO"] = Auto,
            ["TPA_VIEW_FOLLOW_AUTO"] = Auto, // đường cắt, vùng trích vừa sửa → đúng hình của nó vẽ lại (26/12)
            ["TPA_GROUP_MOVE_AUTO"] = Auto, // khối Tường / Vật dụng đang đóng vừa dời, xoay (26/12)
            ["TPA_DIM_SYNC_AUTO"] = Auto,
            ["TPA_LEVEL_AXIS_SYNC_AUTO"] = Auto,
            ["TPA_SHEET_SYNC"] = Auto,
            ["TPA_SHEET_SYNC_AUTO"] = Auto,
            ["TPA_TABLE_SYNC"] = Auto,
            ["TPA_TABLE_SYNC_AUTO"] = Auto,
            ["TPA_TABLE_QUICKEDIT"] = Panel + " bảng thống kê",
            ["TPA_ROOM_DEPLOY_SYNC"] = Auto,
            ["TPA_DOOR_BLOCK_SYNC"] = Auto,

            ["TPA_ROOM_FROM_PLINE"] = "Triển khai phòng gửi (polyline kín → phòng)",
            ["TPA_WALL_AROUND"] = "Triển khai phòng gửi (polyline kín → tường bao)",
            ["TPA_DOORLIB_BLOCK"] = "Bảng Thư viện cửa",
            ["TPA_OPENING_UPDATE"] = Typed + " (phiên sửa cửa cũ — bấm cửa = mini panel)",
            ["TPA_WALL_EDIT"] = Typed + " (phiên sửa tường cũ — bấm tường = mini panel)",
            ["TPA_WALL_UPDATE"] = Typed + " (phiên sửa tường cũ)",
            ["TPA_TAG_AUTO"] = Typed + " (tag tường + cửa một lần)",
            ["TPA_GROUP_PACK"] = Typed,
            ["TPA_GROUP_UNPACK"] = Typed,
        };

        /// <summary>Các nhóm của một tab, theo thứ tự hiện.</summary>
        public static IReadOnlyList<CommandGroup> GroupsOf(string tab) =>
            Groups.Where(g => string.Equals(g.Tab, tab, StringComparison.Ordinal)).OrderBy(g => g.Order).ToList();

        /// <summary>Nút của một nhóm, theo thứ tự khai báo.</summary>
        public static IReadOnlyList<CommandButton> ButtonsOf(string group) =>
            Buttons.Where(b => string.Equals(b.Group, group, StringComparison.Ordinal)).ToList();

        /// <summary>Tab chứa nút được ghép từ bảng này.</summary>
        public static IReadOnlyList<string> Tabs => Groups.Select(g => g.Tab).Distinct().ToList();

        /// <summary>Mã tab sau V2 (tab cũ đã gộp → tab mới; mã khác giữ nguyên).</summary>
        public static string CurrentTab(string? tabId)
        {
            string id = tabId ?? string.Empty;
            return OldTabs.TryGetValue(id, out string? now) ? now : id;
        }

        /// <summary>Chỗ của lệnh: "Tab › Nhóm" nếu là nút, chỗ khác nếu có; lệnh lạ → null.</summary>
        public static string? PlaceOf(string command)
        {
            CommandButton? button = Buttons.FirstOrDefault(b => string.Equals(b.Command, command, StringComparison.OrdinalIgnoreCase));
            if (button != null)
            {
                CommandGroup? group = Groups.FirstOrDefault(g => g.Id == button.Group);
                return group == null ? button.Group : group.Tab + " › " + group.Title;
            }

            return Elsewhere.TryGetValue((command ?? string.Empty).ToUpperInvariant(), out string? place) ? place : null;
        }

        /// <summary>
        /// Lỗi của bảng so với danh sách lệnh có thật (<paramref name="commands"/>): lệnh không có chỗ, lệnh hai chỗ, nút trỏ nhóm không có, chỗ của lệnh không tồn tại.
        /// Rỗng = đúng.
        /// </summary>
        public static List<string> Problems(IEnumerable<string> commands)
        {
            var problems = new List<string>();
            var real = new HashSet<string>((commands ?? Enumerable.Empty<string>()).Select(c => c.ToUpperInvariant()), StringComparer.Ordinal);
            var groupIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (CommandGroup group in Groups)
            {
                if (!groupIds.Add(group.Id))
                {
                    problems.Add("Nhóm trùng mã: " + group.Id);
                }
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (CommandButton button in Buttons)
            {
                if (!seen.Add(button.Command))
                {
                    problems.Add("Lệnh hai nút: " + button.Command);
                }

                if (!groupIds.Contains(button.Group))
                {
                    problems.Add($"Nút {button.Command} trỏ nhóm không có: {button.Group}");
                }

                if (Elsewhere.ContainsKey(button.Command))
                {
                    problems.Add("Lệnh vừa có nút vừa ở chỗ khác: " + button.Command);
                }

                if (real.Count > 0 && !real.Contains(button.Command))
                {
                    problems.Add("Nút gửi lệnh không có trong code: " + button.Command);
                }
            }

            foreach (string command in Elsewhere.Keys)
            {
                if (real.Count > 0 && !real.Contains(command))
                {
                    problems.Add("Bảng ghi lệnh không có trong code: " + command);
                }
            }

            foreach (string command in real.OrderBy(c => c, StringComparer.Ordinal))
            {
                if (!seen.Contains(command) && !Elsewhere.ContainsKey(command))
                {
                    problems.Add("Lệnh chưa có chỗ bấm: " + command);
                }
            }

            foreach (CommandGroup group in Groups)
            {
                if (!Buttons.Any(b => b.Group == group.Id))
                {
                    problems.Add("Nhóm rỗng: " + group.Id);
                }
            }

            return problems;
        }
    }
}
