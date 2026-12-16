using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>Một mặt đứng nội thất của bộ triển khai phòng (TK2): tên A/B/C/D…, cạnh phòng được nhìn, hướng nhìn lúc chọn (để chọn lại khi biên đổi).</summary>
    [DataContract]
    public sealed class RoomDeployElevation
    {
        public RoomDeployElevation()
        {
            SetDefaults();
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = null!;

        /// <summary>Chỉ số cạnh biên phòng (theo <c>RoomGeometry.Analyze</c>, biên ngược kim đồng hồ).</summary>
        [DataMember(Name = "edge", Order = 2)]
        public int EdgeIndex { get; set; }

        /// <summary>Hướng nhìn (radian, toạ độ mô hình) — cạnh không còn → chọn cạnh có hướng gần nhất.</summary>
        [DataMember(Name = "look", Order = 3)]
        public double LookAngle { get; set; }

        [DataMember(Name = "enabled", Order = 4)]
        public bool Enabled { get; set; }

        /// <summary>Mặt cắt này có kích thước (TK7 — mỗi mặt cắt thiết lập riêng).</summary>
        [DataMember(Name = "dims", Order = 5)]
        public bool ShowDims { get; set; }

        /// <summary>Vẽ cửa / cửa sổ chi tiết (khuôn, cánh, lanh tô).</summary>
        [DataMember(Name = "openings", Order = 6)]
        public bool ShowOpenings { get; set; }

        /// <summary>Vẽ dầm (cắt + nhìn thấy).</summary>
        [DataMember(Name = "beams", Order = 7)]
        public bool ShowBeams { get; set; }

        /// <summary>Vẽ trần (lớp trần + khoảng trần).</summary>
        [DataMember(Name = "ceiling", Order = 8)]
        public bool ShowCeiling { get; set; }

        public RoomDeployElevation Clone() => (RoomDeployElevation)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Name ??= string.Empty;

        private void SetDefaults()
        {
            Name = string.Empty;
            EdgeIndex = -1;
            Enabled = true;
            ShowDims = true;
            ShowOpenings = true;
            ShowBeams = true;
            ShowCeiling = true;
        }
    }

    /// <summary>Cách xếp các hình trong khung triển khai.</summary>
    public static class RoomDeployLayouts
    {
        /// <summary>Mặt đứng xếp quanh mặt bằng theo hướng nhìn (A trên, B phải, C dưới, D trái).</summary>
        public const string Around = "around";

        /// <summary>Mặt bằng rồi các mặt cắt thành một hàng ngang (chân sàn thẳng hàng).</summary>
        public const string Row = "row";

        /// <summary>Mặt bằng bên trái, các mặt cắt lưới 2 cột bên phải (chân sàn thẳng hàng từng hàng).</summary>
        public const string Grid = "grid";

        public static string Normalize(string? value) => value == Row || value == Grid ? value! : Around;
    }

    /// <summary>Kiểu viền bao từng hình (TK11 — người dùng yêu cầu 02/11, tham khảo hồ sơ IGCONS).</summary>
    public static class DeployFrameStyles
    {
        public const string None = "none";

        public const string Rect = "rect";

        public const string Rounded = "rounded";

        public static string Normalize(string? value) => value == Rect || value == Rounded ? value! : None;
    }

    /// <summary>Viền bao các hình triển khai: kiểu, nét, khoảng cách, bo góc, layer / màu / nét in, hình nào có viền.</summary>
    [DataContract]
    public sealed class DeployFrameSettings
    {
        public DeployFrameSettings()
        {
            SetDefaults();
        }

        [DataMember(Name = "style", Order = 1)]
        public string Style { get; set; } = null!;

        /// <summary>Kiểu nét AutoCAD: DASHED / CONTINUOUS / DASHDOT.</summary>
        [DataMember(Name = "linetype", Order = 2)]
        public string Linetype { get; set; } = null!;

        /// <summary>Khoảng cách viền → hình (mm bản vẽ).</summary>
        [DataMember(Name = "offset", Order = 3)]
        public double Offset { get; set; }

        /// <summary>Bán kính bo góc (mm bản vẽ) — kiểu bo góc.</summary>
        [DataMember(Name = "radius", Order = 4)]
        public double Radius { get; set; }

        [DataMember(Name = "layer", Order = 5)]
        public string Layer { get; set; } = null!;

        /// <summary>Màu ACI (1–255).</summary>
        [DataMember(Name = "color", Order = 6)]
        public int Color { get; set; }

        /// <summary>Nét in (1/100 mm: 13, 18, 25, 35…).</summary>
        [DataMember(Name = "lineWeight", Order = 7)]
        public int LineWeight { get; set; }

        /// <summary>Tỷ lệ nét (LTSCALE riêng); 0 = theo tỷ lệ bản vẽ.</summary>
        [DataMember(Name = "ltScale", Order = 8)]
        public double LinetypeScale { get; set; }

        /// <summary>Hình có viền: "plan", tên mặt cắt (A, B…); rỗng = mọi hình.</summary>
        [DataMember(Name = "targets", Order = 9)]
        public List<string> Targets { get; set; } = null!;

        /// <summary>Khoảng viền → hình, mm GIẤY (TK13: viền bao cả dim / cos; nhân tỷ lệ từng hình). Thay <see cref="Offset"/> (mm bản vẽ, khóa cũ — bỏ qua).</summary>
        [DataMember(Name = "offsetMm", Order = 10)]
        public double OffsetPaper { get; set; }

        /// <summary>Bán kính bo góc, mm giấy. Thay <see cref="Radius"/>.</summary>
        [DataMember(Name = "radiusMm", Order = 11)]
        public double RadiusPaper { get; set; }

        /// <summary>Bề dày nét viền (global width của polyline), mm giấy — nhân tỷ lệ hình (người dùng 03/11); 0 = nét mảnh.</summary>
        [DataMember(Name = "width", Order = 12)]
        public double Width { get; set; }

        public bool Enabled => Style != DeployFrameStyles.None;

        public bool Applies(string key) => Enabled && (Targets.Count == 0 || Targets.Contains(key, StringComparer.OrdinalIgnoreCase));

        public DeployFrameSettings Clone()
        {
            var copy = (DeployFrameSettings)MemberwiseClone();
            copy.Targets = Targets.ToList();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Style = DeployFrameStyles.Normalize(Style);
            Linetype = string.IsNullOrWhiteSpace(Linetype) ? "DASHED" : Linetype.Trim().ToUpperInvariant();
            Layer = string.IsNullOrWhiteSpace(Layer) ? DefaultLayer : Layer.Trim();
            Targets = (Targets ?? new List<string>()).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            Offset = Math.Max(0, Offset);
            Radius = Math.Max(0, Radius);
            OffsetPaper = Math.Max(0, OffsetPaper);
            RadiusPaper = Math.Max(0, RadiusPaper);
            Width = Math.Max(0, Width);
            Color = Color >= 1 && Color <= 255 ? Color : 8;
        }

        public const string DefaultLayer = "TPA_TK_VIEN";

        private void SetDefaults()
        {
            Style = DeployFrameStyles.None;
            Linetype = "DASHED";
            Offset = 300;
            Radius = 300;
            Layer = DefaultLayer;
            Color = 8;
            LineWeight = 18;
            LinetypeScale = 0;
            Targets = new List<string>();
            OffsetPaper = 4;
            RadiusPaper = 4;
            Width = 0.3;
        }
    }

    /// <summary>
    /// Bộ triển khai phòng (TK2, ADR-0015, spec docs/specs/project/room-deploy.md): một khung <c>TPA_TK_PHONG_…</c> chứa mặt bằng phòng, các mặt bằng theo
    /// kịch bản (TK4) và các mặt đứng nội thất — mọi hình sinh lại từ mô hình chung (phòng, tường, cửa, cột, dầm, sàn) mỗi lần ⟳.
    /// </summary>
    [DataContract]
    public sealed class RoomDeploy
    {
        public const double DefaultScale = 50;

        /// <summary>Khổ chuẩn khi bộ Tự chọn tỷ lệ mà chưa chọn khổ (người dùng chốt B6 16/11: A3 ngang).</summary>
        public const string DefaultPaper = "A3";

        public RoomDeploy()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        [DataMember(Name = "roomId", Order = 2)]
        public string RoomId { get; set; } = null!;

        /// <summary>Tên riêng của bộ; rỗng = theo số + tên phòng.</summary>
        [DataMember(Name = "title", Order = 3)]
        public string Title { get; set; } = null!;

        /// <summary>Tỷ lệ (chữ / dim theo tỷ lệ này); hình vẽ đúng kích thước thật.</summary>
        [DataMember(Name = "scale", Order = 4)]
        public double Scale { get; set; }

        [DataMember(Name = "layout", Order = 5)]
        public string Layout { get; set; } = null!;

        /// <summary>Khoảng cách giữa các hình (mm thật); 0 = tự (6 × cao chữ).</summary>
        [DataMember(Name = "gap", Order = 6)]
        public double Gap { get; set; }

        [DataMember(Name = "elevations", Order = 7)]
        public List<RoomDeployElevation> Elevations { get; set; } = null!;

        [DataMember(Name = "showDims", Order = 8)]
        public bool ShowDims { get; set; }

        [DataMember(Name = "showLevels", Order = 9)]
        public bool ShowLevels { get; set; }

        [DataMember(Name = "showTitles", Order = 10)]
        public bool ShowTitles { get; set; }

        /// <summary>Mã cửa trên mặt cắt. Mặc định TẮT (người dùng 30/11: cửa chưa gán đúng model) — tên trường đổi từ "showOpeningCodes" để bộ cũ cũng tắt.</summary>
        [DataMember(Name = "doorCodes", Order = 11)]
        public bool ShowOpeningCodes { get; set; }

        /// <summary>Kịch bản bản vẽ (TK4) — mỗi kịch bản thêm một mặt bằng phòng.</summary>
        [DataMember(Name = "planTemplates", Order = 12)]
        public List<string> PlanTemplateIds { get; set; } = null!;

        /// <summary>Handle khung bản vẽ tạo kèm (0 = không có).</summary>
        [DataMember(Name = "sheetHandle", Order = 13)]
        public long SheetHandle { get; set; }

        /// <summary>Tên mẫu triển khai đã dùng (TK5) — chỉ để hiện lại trên bảng.</summary>
        [DataMember(Name = "preset", Order = 14)]
        public string Preset { get; set; } = null!;

        /// <summary>Khổ giấy (A4 … A0); rỗng = tự chọn khổ nhỏ nhất vừa (TK11).</summary>
        [DataMember(Name = "paper", Order = 15)]
        public string Paper { get; set; } = null!;

        [DataMember(Name = "landscape", Order = 16)]
        public bool Landscape { get; set; }

        /// <summary>
        /// Tự chọn tỷ lệ (B6, người dùng chốt 16/11): khổ chuẩn (<see cref="Paper"/>, trống = <see cref="DefaultPaper"/>), tỷ lệ chi tiết nhất mà MỌI hình đều vừa (cả bộ
        /// cùng tỷ lệ); 1/100 vẫn không vừa → khổ lớn hơn. Bộ mới mặc định bật.
        /// </summary>
        [DataMember(Name = "autoScale", Order = 17)]
        public bool AutoScale { get; set; }

        [DataMember(Name = "frame", Order = 18)]
        public DeployFrameSettings Frame { get; set; } = null!;

        /// <summary>Handle các đối tượng rời đã vẽ (TK6, ADR-0016) — ⟳ xóa / vẽ lại; nét sửa tay giữ lại.</summary>
        [DataMember(Name = "handles", Order = 19)]
        public List<long> Handles { get; set; } = null!;

        /// <summary>Chỗ đặt neo lúc vẽ (dời neo → dời cả bộ).</summary>
        [DataMember(Name = "anchorX", Order = 20)]
        public double AnchorX { get; set; }

        [DataMember(Name = "anchorY", Order = 21)]
        public double AnchorY { get; set; }

        /// <summary>Dấu dữ liệu nguồn lúc vẽ (phòng, tường, cửa…) — khác → tự vẽ lại sau khi sửa cấu kiện.</summary>
        [DataMember(Name = "sourceHash", Order = 22)]
        public string SourceHash { get; set; } = null!;

        /// <summary>Mã cấu kiện nguồn đã dùng (tường, cửa, dầm…) — để biết bộ nào cần vẽ lại.</summary>
        [DataMember(Name = "sources", Order = 23)]
        public List<string> Sources { get; set; } = null!;

        /// <summary>
        /// Mỗi hình một khung giấy (TK13, người dùng chốt 03/11: ô chọn, mặc định tách — bộ mới lấy theo lần trước trên máy). Tắt = gộp một khung. Bộ cũ (không có khóa) = gộp.
        /// </summary>
        [DataMember(Name = "sheetPerView", Order = 24)]
        public bool SheetPerView { get; set; }

        /// <summary>Handle các khung bản vẽ đã đặt (mỗi hình một khung).</summary>
        [DataMember(Name = "sheetHandles", Order = 25)]
        public List<long> SheetHandles { get; set; } = null!;

        /// <summary>Ký hiệu trên mặt bằng gốc: nét đứt bao phòng, hướng nhìn, trích đoạn (workflow v2 V3, 08/11). Bộ cũ thiếu → mặc định (bật).</summary>
        [DataMember(Name = "markup", Order = 26)]
        public DeployMarkup Markup { get; set; } = null!;

        /// <summary>Khổ / hướng / tỷ lệ riêng của từng hình (mini panel khung tên — B6b); không có = theo bộ ("Tự"). Thêm trường có mặc định → không tăng phiên bản.</summary>
        [DataMember(Name = "viewSheets", Order = 27, EmitDefaultValue = false)]
        public List<DeployViewSheet> ViewSheets { get; set; } = null!;

        /// <summary>Hình của từng khung trong <see cref="SheetHandles"/> (cùng thứ tự) — B6b; bộ cũ thiếu → theo thứ tự hình lúc tạo.</summary>
        [DataMember(Name = "sheetKeys", Order = 28, EmitDefaultValue = false)]
        public List<string> SheetKeys { get; set; } = null!;

        /// <summary>Khung cần có sau lần vẽ gần nhất (khổ / hướng / tỷ lệ / góc trái dưới) — lệnh đồng bộ khung tên cho khớp (B6b).</summary>
        [DataMember(Name = "sheetLayout", Order = 29, EmitDefaultValue = false)]
        public List<DeploySheetPlace> SheetLayout { get; set; } = null!;

        /// <summary>
        /// Chỗ riêng của từng hình do người dùng sắp bố cục (24/11: "dời mặt bằng trích đoạn thì các mặt cắt cũng dời theo" — không muốn; "việc move để sắp xếp bố cục … phải được tự
        /// do"): độ dời so với chỗ tự xếp + khung bao lúc vẽ (để nhận ra người dùng dời nguyên hình). Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "viewShifts", Order = 30, EmitDefaultValue = false)]
        public List<DeployViewShift> ViewShifts { get; set; } = null!;

        /// <summary>
        /// Đã xét dầm tự thêm cho phòng này (24/11 — tầng chưa có dầm → tool tạo dầm thật theo trục lưới qua phòng). Chỉ làm MỘT lần: người dùng xóa / sửa dầm sau đó thì tool
        /// không thêm lại (AGENTS.md mục 29). Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "autoBeams", Order = 31, EmitDefaultValue = false)]
        public bool AutoBeams { get; set; }

        /// <summary>
        /// Thiết lập riêng từng ghi chú vật liệu (mini panel, 25/11): chữ riêng (nút gạt "Riêng"), đầu / dáng leader. Không có mục = đồng bộ ô hoàn thiện của phòng, chấm tròn,
        /// dáng tự. Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "notes", Order = 32, EmitDefaultValue = false)]
        public List<DeployNoteSetting> Notes { get; set; } = null!;

        /// <summary>
        /// Thiết lập ký hiệu cos trên mặt cắt (mini panel cos, 25/11 — spec room-deploy câu 22): mẫu / phía chung "*", tên / số cos chung theo cao độ "lv:&lt;mm&gt;", riêng từng
        /// ký hiệu "&lt;hình&gt;/&lt;loại&gt;". Đồng bộ = lệnh ghi cùng mục cho MỌI bộ của bản vẽ. Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "levelMarks", Order = 33, EmitDefaultValue = false)]
        public List<DeployLevelMarkSetting> LevelMarks { get; set; } = null!;

        /// <summary>
        /// Phần ẩn riêng từng hình (R3, spec room-deploy câu 23 — mini panel viền / khung của hình): "&lt;hình&gt;/tag" = tag phòng, "&lt;hình&gt;/level" = cos mặt bằng. Thêm trường có
        /// mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "hiddenParts", Order = 34, EmitDefaultValue = false)]
        public List<string> HiddenParts { get; set; } = null!;

        /// <summary>
        /// Tỷ lệ riêng của HÌNH khác tỷ lệ khung (R3b — phóng như trích đoạn; khóa = hình, Scale = mẫu số tỷ lệ hình). Không có = theo khung. Thêm trường có mặc định → không
        /// tăng phiên bản.
        /// </summary>
        [DataMember(Name = "detailScales", Order = 35, EmitDefaultValue = false)]
        public List<DeployViewSheet> DetailScales { get; set; } = null!;

        /// <summary>
        /// Phòng trên NỀN ĐỐI TÁC (27/11, spec partner-base): mặt bằng = nét đối tác chép (đổi layer chuẩn) cắt theo phòng, tường = tường ngầm suy từ biên phòng
        /// (<see cref="PartnerRooms.Walls"/>) — không có tường tool. Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "partnerBase", Order = 36, EmitDefaultValue = false)]
        public bool PartnerBase { get; set; }

        /// <summary>
        /// Bộ của cụm hình người dùng COPY (02/12, <see cref="DeployCopies"/>): chỉ vẽ các hình này, không vẽ ký hiệu mặt bằng gốc. Rỗng = bộ thường (mọi hình). Thêm trường có mặc
        /// định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "views", Order = 37, EmitDefaultValue = false)]
        public List<string> Views { get; set; } = null!;

        /// <summary>Cụm chép không kèm tên mặt bằng → neo ẩn, không hiện tên.</summary>
        [DataMember(Name = "anchorHidden", Order = 38, EmitDefaultValue = false)]
        public bool AnchorHidden { get; set; }

        /// <summary>
        /// Sổ "handle → khóa" của các món có mã theo nội dung (16/12, <see cref="DeployItemKeys"/>, dạng <c>hex=khóa</c>): người dùng xóa món → lần vẽ sau vẫn biết khóa của nó (đối
        /// tượng đã mất sau lưu / mở). Thêm trường có mặc định → không tăng phiên bản.
        /// </summary>
        [DataMember(Name = "itemKeys", Order = 39, EmitDefaultValue = false)]
        public List<string> ItemKeys { get; set; } = null!;

        /// <summary>
        /// Khóa món người dùng đã XÓA (spec deploy-precision P5-D): vẽ lại không vẽ món đó tới khi nguồn đổi (khóa khác); "Vẽ lại cả nét sửa tay" xóa sổ này.
        /// </summary>
        [DataMember(Name = "removedKeys", Order = 40, EmitDefaultValue = false)]
        public List<string> RemovedKeys { get; set; } = null!;

        /// <summary>Bộ của cụm hình chép (không phải bộ lúc triển khai).</summary>
        public bool IsCopy => Views.Count > 0;

        /// <summary>Bộ có vẽ hình <paramref name="view"/>.</summary>
        public bool Draws(string view) => Views.Count == 0 || Views.Contains(view, StringComparer.Ordinal);

        /// <summary>Tỷ lệ riêng của hình <paramref name="view"/> (0 = theo khung).</summary>
        public double DetailScale(string view) =>
            DetailScales.FirstOrDefault(v => string.Equals(v.Key, view, StringComparison.Ordinal))?.Scale ?? 0;

        /// <summary>Đặt tỷ lệ riêng của hình (≤ 0 = về theo khung); trả true nếu đổi.</summary>
        public bool SetDetailScale(string view, double scale)
        {
            double current = DetailScale(view);
            double next = scale > 0 ? scale : 0;
            if (Math.Abs(current - next) < 1e-9)
            {
                return false;
            }

            DetailScales.RemoveAll(v => string.Equals(v.Key, view, StringComparison.Ordinal));
            if (next > 0)
            {
                DetailScales.Add(new DeployViewSheet { Key = view ?? string.Empty, Scale = next });
            }

            return true;
        }

        /// <summary>Phần <paramref name="part"/> của hình <paramref name="view"/> đang ẩn.</summary>
        public bool PartHidden(string view, string part) => HiddenParts.Contains((view ?? string.Empty) + "/" + part);

        /// <summary>Phần mặc định ẨN đang được bật hiện (vd. nét len / phào trên mặt bằng — <see cref="RoomDeployRules.SkirtingLinePart"/>).</summary>
        public bool PartShown(string view, string part) => PartHidden(view, part);

        /// <summary>Ẩn / hiện phần <paramref name="part"/> của hình <paramref name="view"/>; trả true nếu đổi.</summary>
        public bool SetPartHidden(string view, string part, bool hidden)
        {
            string key = (view ?? string.Empty) + "/" + part;
            if (HiddenParts.Contains(key) == hidden)
            {
                return false;
            }

            if (hidden)
            {
                HiddenParts.Add(key);
            }
            else
            {
                HiddenParts.RemoveAll(k => k == key);
            }

            return true;
        }

        /// <summary>Thiết lập của ghi chú <paramref name="id"/> trên hình <paramref name="view"/> (null = chưa có).</summary>
        public DeployNoteSetting? Note(string view, string id) =>
            Notes.FirstOrDefault(n => string.Equals(n.Key, DeployNoteRules.Key(view, id), StringComparison.Ordinal));

        /// <summary>Thiết lập của ghi chú (tạo mới nếu chưa có).</summary>
        public DeployNoteSetting NoteOrNew(string view, string id)
        {
            DeployNoteSetting? found = Note(view, id);
            if (found != null)
            {
                return found;
            }

            var created = new DeployNoteSetting { Key = DeployNoteRules.Key(view, id) };
            Notes.Add(created);
            return created;
        }

        /// <summary>
        /// Người dùng đổi khổ / tỷ lệ khung của hình <paramref name="key"/> (24/11: "khi tôi thay đổi khung tên tôi chọn, tôi không muốn các khung tên khác cũng tự động vẽ lại làm
        /// lệch khung"): mọi hình KHÁC đang theo bộ ("Tự") nhận khổ / hướng / tỷ lệ đang có (<see cref="SheetLayout"/> lần vẽ trước) làm riêng — tỷ lệ chung tính lại không kéo theo.
        /// </summary>
        public void KeepOtherSheets(string key)
        {
            foreach (DeploySheetPlace place in SheetLayout.Where(p => p.Key.Length > 0 && !string.Equals(p.Key, key, StringComparison.Ordinal) && p.Scale > 0))
            {
                if (ViewSheet(place.Key) is null)
                {
                    ViewSheets.Add(new DeployViewSheet { Key = place.Key, Paper = SheetPapers.Normalize(place.Paper), Landscape = place.Landscape, Scale = place.Scale });
                }
            }
        }

        /// <summary>Khổ / tỷ lệ riêng của hình <paramref name="key"/>; null = theo bộ.</summary>
        public DeployViewSheet? ViewSheet(string key) => ViewSheets.FirstOrDefault(v => string.Equals(v.Key, key, StringComparison.Ordinal));

        /// <summary>Khóa mục bù chung của các hình không phải mặt bằng chưa ghim (dời neo → các hình đó đứng yên).</summary>
        public const string OthersKey = "*";

        /// <summary>
        /// Gốc (toạ độ thật) đặt hình <paramref name="key"/>: hình người dùng đã dời nguyên → chỗ ghim; mặt bằng → theo neo (<paramref name="origin"/> + <paramref name="offset"/>);
        /// hình khác → theo neo + bù chung (dời neo không kéo theo).
        /// </summary>
        public Vector2 ViewOrigin(string key, bool isPlan, Vector2 origin, Vector2 offset)
        {
            DeployViewShift? own = ViewShifts.FirstOrDefault(v => string.Equals(v.Key, key, StringComparison.Ordinal));
            if (!isPlan && own != null && own.Pinned)
            {
                return new Vector2(own.X, own.Y);
            }

            if (isPlan)
            {
                return origin + offset;
            }

            DeployViewShift? others = ViewShifts.FirstOrDefault(v => v.Key == OthersKey);
            return origin + offset + (others is null ? Vector2.Zero : new Vector2(others.X, others.Y));
        }

        /// <summary>Mục độ dời của hình <paramref name="key"/> (tạo nếu chưa có).</summary>
        public DeployViewShift ShiftEntry(string key)
        {
            DeployViewShift? entry = ViewShifts.FirstOrDefault(v => string.Equals(v.Key, key, StringComparison.Ordinal));
            if (entry is null)
            {
                entry = new DeployViewShift { Key = key ?? string.Empty };
                ViewShifts.Add(entry);
            }

            return entry;
        }

        public RoomDeploy Clone()
        {
            var copy = (RoomDeploy)MemberwiseClone();
            copy.Elevations = Elevations.Select(e => e.Clone()).ToList();
            copy.PlanTemplateIds = PlanTemplateIds.ToList();
            copy.Frame = Frame.Clone();
            copy.Handles = Handles.ToList();
            copy.Sources = Sources.ToList();
            copy.SheetHandles = SheetHandles.ToList();
            copy.Markup = Markup.Clone();
            copy.ViewSheets = ViewSheets.Select(v => v.Clone()).ToList();
            copy.SheetKeys = SheetKeys.ToList();
            copy.SheetLayout = SheetLayout.Select(p => p.Clone()).ToList();
            copy.ViewShifts = ViewShifts.Select(v => v.Clone()).ToList();
            copy.Notes = Notes.Select(n => n.Clone()).ToList();
            copy.LevelMarks = LevelMarks.Select(n => n.Clone()).ToList();
            copy.HiddenParts = HiddenParts.ToList();
            copy.DetailScales = DetailScales.Select(v => v.Clone()).ToList();
            copy.Views = Views.ToList();
            copy.ItemKeys = ItemKeys.ToList();
            copy.RemovedKeys = RemovedKeys.ToList();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            RoomId ??= string.Empty;
            Title ??= string.Empty;
            Layout = RoomDeployLayouts.Normalize(Layout);
            Elevations = (Elevations ?? new List<RoomDeployElevation>()).Where(e => e != null).ToList();
            PlanTemplateIds = (PlanTemplateIds ?? new List<string>()).Where(t => !string.IsNullOrEmpty(t)).ToList();
            Preset ??= string.Empty;
            Paper = SheetPapers.Normalize(Paper);
            Frame ??= new DeployFrameSettings();
            Handles = (Handles ?? new List<long>()).Where(h => h != 0).ToList();
            SourceHash ??= string.Empty;
            Sources = (Sources ?? new List<string>()).Where(s => !string.IsNullOrEmpty(s)).ToList();
            SheetHandles = (SheetHandles ?? new List<long>()).Where(h => h != 0).ToList();
            Markup ??= new DeployMarkup();
            ViewSheets = (ViewSheets ?? new List<DeployViewSheet>()).Where(v => v != null && !string.IsNullOrEmpty(v.Key) && v.Scale > 0).ToList();
            SheetKeys = (SheetKeys ?? new List<string>()).Select(k => k ?? string.Empty).ToList();
            SheetLayout = (SheetLayout ?? new List<DeploySheetPlace>()).Where(p => p != null).ToList();
            ViewShifts = (ViewShifts ?? new List<DeployViewShift>()).Where(v => v != null && !string.IsNullOrEmpty(v.Key)).ToList();
            Notes = (Notes ?? new List<DeployNoteSetting>()).Where(n => n != null && !string.IsNullOrEmpty(n.Key)).ToList();
            LevelMarks = (LevelMarks ?? new List<DeployLevelMarkSetting>()).Where(n => n != null && !string.IsNullOrEmpty(n.Key)).ToList();
            HiddenParts = (HiddenParts ?? new List<string>()).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
            DetailScales = (DetailScales ?? new List<DeployViewSheet>()).Where(v => v != null && !string.IsNullOrEmpty(v.Key) && v.Scale > 0).ToList();
            Views = (Views ?? new List<string>()).Where(v => !string.IsNullOrEmpty(v)).ToList();
            ItemKeys = (ItemKeys ?? new List<string>()).Where(k => !string.IsNullOrEmpty(k)).ToList();
            RemovedKeys = (RemovedKeys ?? new List<string>()).Where(k => !string.IsNullOrEmpty(k)).Distinct().ToList();
            if (!(Scale > 0))
            {
                Scale = DefaultScale;
            }
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            RoomId = string.Empty;
            Title = string.Empty;
            Scale = DefaultScale;
            Layout = RoomDeployLayouts.Around;
            Gap = 0;
            Elevations = new List<RoomDeployElevation>();
            ShowDims = true;
            ShowLevels = true;
            ShowTitles = true;
            PlanTemplateIds = new List<string>();
            SheetHandle = 0;
            Preset = string.Empty;
            Paper = string.Empty;
            Landscape = true;
            AutoScale = true;
            Frame = new DeployFrameSettings();
            Handles = new List<long>();
            SourceHash = string.Empty;
            Sources = new List<string>();
            SheetPerView = false;
            SheetHandles = new List<long>();
            Markup = new DeployMarkup();
            ViewSheets = new List<DeployViewSheet>();
            SheetKeys = new List<string>();
            SheetLayout = new List<DeploySheetPlace>();
            ViewShifts = new List<DeployViewShift>();
            Notes = new List<DeployNoteSetting>();
            LevelMarks = new List<DeployLevelMarkSetting>();
            HiddenParts = new List<string>();
            DetailScales = new List<DeployViewSheet>();
            Views = new List<string>();
            ItemKeys = new List<string>();
            RemovedKeys = new List<string>();
        }
    }

    /// <summary>Khung tên của một hình (hoặc cả bộ khi gộp một khung): khổ / hướng / tỷ lệ / góc trái dưới (toạ độ thật) — B6b.</summary>
    [DataContract]
    public sealed class DeploySheetPlace
    {
        /// <summary>Handle khung bản vẽ (0 = chưa gắn khung).</summary>
        [DataMember(Name = "handle", Order = 1)]
        public long Handle { get; set; }

        /// <summary>Hình của khung ("plan", "A"…); rỗng = khung chung của bộ.</summary>
        [DataMember(Name = "key", Order = 2)]
        public string Key { get; set; } = string.Empty;

        [DataMember(Name = "paper", Order = 3)]
        public string Paper { get; set; } = string.Empty;

        [DataMember(Name = "landscape", Order = 4)]
        public bool Landscape { get; set; } = true;

        [DataMember(Name = "scale", Order = 5)]
        public double Scale { get; set; }

        [DataMember(Name = "x", Order = 6)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 7)]
        public double Y { get; set; }

        public DeploySheetPlace Clone() => (DeploySheetPlace)MemberwiseClone();
    }

    /// <summary>
    /// Chỗ của một hình trong bộ (24/11). Mục hình: <see cref="Pinned"/> → gốc hình ghim tại (<see cref="X"/>, <see cref="Y"/>) toạ độ thật (người dùng đã dời nguyên hình — không
    /// theo bố cục tự xếp nữa); <see cref="DrawnX"/> / <see cref="DrawnY"/> = gốc hình lần vẽ gần nhất. Mục <see cref="RoomDeploy.OthersKey"/>: (X, Y) = bù chung cho hình chưa ghim.
    /// </summary>
    [DataContract]
    public sealed class DeployViewShift
    {
        /// <summary>Hình: "plan", tên mặt cắt (A…), mã kịch bản; "*" = bù chung.</summary>
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        [DataMember(Name = "x", Order = 2)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 3)]
        public double Y { get; set; }

        /// <summary>Đã ghi gốc hình lần vẽ gần nhất (<see cref="DrawnX"/>, <see cref="DrawnY"/>).</summary>
        [DataMember(Name = "drawn", Order = 4, EmitDefaultValue = false)]
        public bool Drawn { get; set; }

        [DataMember(Name = "drawnX", Order = 5, EmitDefaultValue = false)]
        public double DrawnX { get; set; }

        [DataMember(Name = "drawnY", Order = 6, EmitDefaultValue = false)]
        public double DrawnY { get; set; }

        /// <summary>Người dùng đã dời nguyên hình → gốc ghim tại (X, Y).</summary>
        [DataMember(Name = "pinned", Order = 7, EmitDefaultValue = false)]
        public bool Pinned { get; set; }

        /// <summary>Gốc mô hình của hình lúc vẽ (<c>RoomViewDrawing.ModelOrigin</c>) + hệ số phóng — đổi nét trên giấy ngược về mô hình (đọc lại nét len / phào, 28/11).</summary>
        [DataMember(Name = "modelX", Order = 8, EmitDefaultValue = false)]
        public double ModelX { get; set; }

        [DataMember(Name = "modelY", Order = 9, EmitDefaultValue = false)]
        public double ModelY { get; set; }

        [DataMember(Name = "magnify", Order = 10, EmitDefaultValue = false)]
        public double Magnify { get; set; }

        public DeployViewShift Clone() => (DeployViewShift)MemberwiseClone();
    }

    /// <summary>Một hình lúc vẽ lại: người dùng đã dời nguyên hình chưa (mọi nét đo được lệch CÙNG <see cref="Moved"/> so với điểm mốc lúc vẽ — <see cref="DeployViewShifts.Uniform"/>).</summary>
    public sealed class DeployViewMove
    {
        public DeployViewMove(string key, bool allEdited, Vector2 moved)
        {
            Key = key ?? string.Empty;
            AllEdited = allEdited;
            Moved = moved;
        }

        public string Key { get; }

        /// <summary>Mọi nét đo được cùng lệch <see cref="Moved"/>.</summary>
        public bool AllEdited { get; }

        public Vector2 Moved { get; }

        /// <summary>Người dùng dời NGUYÊN hình (đa số nét — <see cref="DeployViewShifts.WholeMoveShare"/> — lệch cùng một vectơ ≥ 0,5).</summary>
        public bool WholeMoved => AllEdited && Moved.Length >= 0.5;
    }

    /// <summary>Bố cục bộ triển khai do người dùng sắp (24/11, AGENTS.md mục 29) — thuần, test <c>RoomDeployLayoutTests</c>.</summary>
    public static class DeployViewShifts
    {
        /// <summary>Sai số (mm) để coi các nét lệch cùng một vectơ.</summary>
        public const double SameMoveTolerance = 1;

        /// <summary>Phần nét tối thiểu (3/4) cùng lệch một vectơ để coi là dời nguyên hình.</summary>
        public const double WholeMoveShare = 0.75;

        /// <summary>
        /// Các độ lệch (điểm hiện tại − điểm mốc lúc vẽ) của những nét đo được trong một hình → vectơ chung nếu ĐA SỐ nét (≥ <see cref="WholeMoveShare"/>) lệch cùng một vectơ
        /// (sai số <see cref="SameMoveTolerance"/>); khác nhau (xoay, phóng, sửa nhiều nét) hoặc rỗng → null. Không đòi MỌI nét (11/12): khung bao chữ đo theo font (máy khác
        /// font / font thiếu → lệch vài mm) hoặc vài nét người dùng dời thêm làm cả hình bị coi là sửa tay → không bao giờ vẽ lại (cửa trên mặt cắt kẹt mẫu cũ). Nét lệch khác
        /// vectơ chung vẫn qua kiểm vân tay từng nét (sửa thật → giữ).
        /// </summary>
        public static Vector2? Uniform(IReadOnlyList<Vector2> deltas)
        {
            if (deltas is null || deltas.Count == 0)
            {
                return null;
            }

            // Gom theo ô lưới cỡ sai số (O(n)): ô đông nhất → vectơ ứng viên = trung bình ô đó → đếm mọi nét trong sai số quanh ứng viên.
            var buckets = new Dictionary<(long, long), List<Vector2>>();
            List<Vector2>? best = null;
            foreach (Vector2 d in deltas)
            {
                var key = ((long)Math.Floor(d.X / SameMoveTolerance), (long)Math.Floor(d.Y / SameMoveTolerance));
                if (!buckets.TryGetValue(key, out List<Vector2>? list))
                {
                    buckets[key] = list = new List<Vector2>();
                }

                list.Add(d);
                if (best is null || list.Count > best.Count)
                {
                    best = list;
                }
            }

            var candidate = new Vector2(best!.Average(d => d.X), best.Average(d => d.Y));
            List<Vector2> group = deltas.Where(d => (d - candidate).Length <= SameMoveTolerance).ToList();
            return group.Count >= deltas.Count * WholeMoveShare ? new Vector2(group.Average(d => d.X), group.Average(d => d.Y)) : (Vector2?)null;
        }

        /// <summary>
        /// Phần dời RIÊNG của một nét so với hình chứa nó: <paramref name="move"/> trừ độ lệch chung của đa số nét khác trong hình (<paramref name="others"/> — nhóm đông nhất cùng
        /// một vectơ; rỗng → 0). Dời cả hình (ký hiệu đi theo) → 0; chỉ dời ký hiệu → đúng độ dời đó; dời hình rồi dời thêm ký hiệu → phần thêm.
        /// </summary>
        public static Vector2 OwnMove(Vector2 move, IReadOnlyList<Vector2> others)
        {
            Vector2 common = Vector2.Zero;
            int best = 0;
            foreach (Vector2 candidate in others ?? Array.Empty<Vector2>())
            {
                int count = others!.Count(d => (d - candidate).Length <= SameMoveTolerance);
                if (count > best)
                {
                    best = count;
                    common = candidate;
                }
            }

            return move - common;
        }

        /// <summary>
        /// Cập nhật bố cục trước khi vẽ lại. Neo (tên mặt bằng) chỉ thuộc MẶT BẰNG: dời neo <paramref name="anchorDelta"/> → mặt bằng theo, hình khác ĐỨNG YÊN (bù chung). Hình bị
        /// dời nguyên → GHIM gốc hình tại gốc lần vẽ trước + độ dời (không theo bố cục tự xếp nữa); mặt bằng bị dời nguyên mà neo chưa theo → trả độ dời thêm cho neo. Mục của hình
        /// không còn trong bộ (<paramref name="viewKeys"/>) bị bỏ. Trả (dời thêm cho neo, hình bị dời nguyên → độ dời).
        /// </summary>
        public static (Vector2 AnchorExtra, Dictionary<string, Vector2> Moved) Apply(RoomDeploy deploy, string planKey, Vector2 anchorDelta, IEnumerable<DeployViewMove> moves,
            IEnumerable<string>? viewKeys = null)
        {
            if (deploy is null)
            {
                throw new ArgumentNullException(nameof(deploy));
            }

            var moved = new Dictionary<string, Vector2>(StringComparer.Ordinal);
            List<DeployViewMove> list = (moves ?? Enumerable.Empty<DeployViewMove>()).Where(m => m.WholeMoved).ToList();
            Vector2 planMove = anchorDelta;
            if (list.FirstOrDefault(m => m.Key == planKey) is DeployViewMove plan)
            {
                planMove = plan.Moved;
                moved[plan.Key] = plan.Moved;
            }

            Vector2 anchorExtra = planMove - anchorDelta;
            if (anchorExtra.Length < 0.5)
            {
                anchorExtra = Vector2.Zero;
                planMove = anchorDelta;
            }

            // Hình chưa ghim: gốc mới = gốc cũ + planMove → bù chung −planMove để đứng yên.
            if (planMove.Length >= 1e-9)
            {
                DeployViewShift others = deploy.ShiftEntry(RoomDeploy.OthersKey);
                others.X -= planMove.X;
                others.Y -= planMove.Y;
            }

            foreach (DeployViewMove move in list.Where(m => m.Key != planKey))
            {
                DeployViewShift entry = deploy.ShiftEntry(move.Key);
                if (!entry.Drawn)
                {
                    continue; // chưa biết gốc lần vẽ trước — không ghim được (nét giữ như sửa tay)
                }

                entry.Pinned = true;
                entry.X = entry.DrawnX + move.Moved.X;
                entry.Y = entry.DrawnY + move.Moved.Y;
                moved[move.Key] = move.Moved;
            }

            if (viewKeys != null)
            {
                var keep = new HashSet<string>(viewKeys, StringComparer.Ordinal) { RoomDeploy.OthersKey };
                deploy.ViewShifts.RemoveAll(v => !keep.Contains(v.Key));
            }

            return (anchorExtra, moved);
        }
    }

    /// <summary>Khổ / hướng / tỷ lệ riêng của một hình trong bộ (B6b — mini panel khung tên; "Tự" = xóa mục này).</summary>
    [DataContract]
    public sealed class DeployViewSheet
    {
        /// <summary>Hình: "plan", tên mặt cắt (A…), mã kịch bản.</summary>
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        /// <summary>Khổ A4 … A0; rỗng = khổ của bộ.</summary>
        [DataMember(Name = "paper", Order = 2)]
        public string Paper { get; set; } = string.Empty;

        [DataMember(Name = "landscape", Order = 3)]
        public bool Landscape { get; set; } = true;

        [DataMember(Name = "scale", Order = 4)]
        public double Scale { get; set; }

        public DeployViewSheet Clone() => (DeployViewSheet)MemberwiseClone();
    }

    /// <summary>Khổ giấy cho bộ triển khai.</summary>
    public static class SheetPapers
    {
        public static readonly IReadOnlyList<string> All = new[] { "A4", "A3", "A2", "A1", "A0" };

        /// <summary>A4…A0 (không phân biệt hoa thường); khác → rỗng (= tự chọn).</summary>
        public static string Normalize(string? value)
        {
            string v = (value ?? string.Empty).Trim().ToUpperInvariant();
            return All.Contains(v) ? v : string.Empty;
        }
    }

    public static class RoomDeployStorage
    {
        public const string DataType = "tpa.roomdeploy";

        /// <summary>Tiền tố block khung triển khai (block có tên — ADR-0011).</summary>
        public const string BlockPrefix = "TPA_TK_PHONG_";

        public static readonly EnvelopeSerializer<RoomDeploy> Serializer = new EnvelopeSerializer<RoomDeploy>(DataType, 1);

        public static bool IsDeploy(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>Thiết lập riêng của một ghi chú vật liệu trên mặt cắt (mini panel ghi chú, 25/11).</summary>
    [DataContract]
    public sealed class DeployNoteSetting
    {
        /// <summary>"&lt;hình&gt;/&lt;ghi chú&gt;" — <see cref="DeployNoteRules.Key"/>.</summary>
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        /// <summary>Chữ riêng (nút gạt "Riêng"); rỗng = đồng bộ ô hoàn thiện của phòng.</summary>
        [DataMember(Name = "text", Order = 2, EmitDefaultValue = false)]
        public string Text { get; set; } = string.Empty;

        /// <summary>Đầu leader (<see cref="DeployNoteRules.ArrowDot"/>…); rỗng = chấm tròn.</summary>
        [DataMember(Name = "arrow", Order = 3, EmitDefaultValue = false)]
        public string Arrow { get; set; } = string.Empty;

        /// <summary>Dáng leader (<see cref="DeployNoteRules.ShapeStraight"/> / <see cref="DeployNoteRules.ShapeSquare"/>); rỗng = tự (trần / sàn vuông góc, tường thẳng).</summary>
        [DataMember(Name = "shape", Order = 4, EmitDefaultValue = false)]
        public string Shape { get; set; } = string.Empty;

        public DeployNoteSetting Clone() => (DeployNoteSetting)MemberwiseClone();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Key ??= string.Empty;
            Text ??= string.Empty;
            Arrow ??= string.Empty;
            Shape ??= string.Empty;
        }
    }

    /// <summary>Một mẫu nội dung ghi chú vật liệu (thư viện trên máy, chia nhóm Trần / Tường / Sàn — người dùng chốt 25/11).</summary>
    [DataContract]
    public sealed class NotePreset
    {
        public NotePreset()
        {
        }

        public NotePreset(string kind, string text)
        {
            Kind = kind ?? string.Empty;
            Text = text ?? string.Empty;
        }

        /// <summary><see cref="RoomDeployRules.NoteCeiling"/> / <see cref="RoomDeployRules.NoteWall"/> / <see cref="RoomDeployRules.NoteFloor"/>.</summary>
        [DataMember(Name = "kind", Order = 1)]
        public string Kind { get; set; } = string.Empty;

        [DataMember(Name = "text", Order = 2)]
        public string Text { get; set; } = string.Empty;
    }

    /// <summary>
    /// Thư viện mẫu nội dung ghi chú vật liệu của người dùng (%AppData%\TPArch, dùng chung mọi bản vẽ — người dùng chốt 25/11 "Máy + theo loại"). Thuần — lưu / đọc ở module.
    /// </summary>
    [DataContract]
    public sealed class NotePresetLibrary
    {
        [DataMember(Name = "items", Order = 1)]
        public List<NotePreset> Items { get; set; } = new List<NotePreset>();

        /// <summary>Bộ mẫu ban đầu (lần đầu mở, chưa có file).</summary>
        public static NotePresetLibrary Defaults()
        {
            var library = new NotePresetLibrary();
            foreach (string text in new[] { "Trần thạch cao khung chìm", "Trần thạch cao chống ẩm khung chìm", "Trần thạch cao giật cấp", "Trần bê tông sơn nước" })
            {
                library.Items.Add(new NotePreset(RoomDeployRules.NoteCeiling, text));
            }

            foreach (string text in new[] { RoomDeployRules.DefaultWallFinish, "Ốp gạch men cao 2.4 m", "Sơn hiệu ứng", "Ốp gỗ trang trí" })
            {
                library.Items.Add(new NotePreset(RoomDeployRules.NoteWall, text));
            }

            foreach (string text in new[] { "Gạch ceramic 600x600", "Gạch granite 800x800", "Sàn gỗ công nghiệp", "Gạch chống trơn 300x300" })
            {
                library.Items.Add(new NotePreset(RoomDeployRules.NoteFloor, text));
            }

            return library;
        }

        /// <summary>Mẫu của một loại ghi chú, theo thứ tự (mới lưu lên đầu).</summary>
        public List<string> Of(string kind) => Items.Where(i => i.Kind == kind && !string.IsNullOrWhiteSpace(i.Text)).Select(i => i.Text).Distinct(StringComparer.Ordinal).ToList();

        /// <summary>Lưu chữ thành mẫu của loại (đã có → đưa lên đầu). Chữ rỗng → false.</summary>
        public bool Add(string kind, string text)
        {
            string clean = (text ?? string.Empty).Trim();
            if (clean.Length == 0 || string.IsNullOrEmpty(kind))
            {
                return false;
            }

            Items.RemoveAll(i => i.Kind == kind && string.Equals(i.Text, clean, StringComparison.Ordinal));
            Items.Insert(0, new NotePreset(kind, clean));
            return true;
        }

        /// <summary>Bỏ một mẫu khỏi loại. Trả có bỏ được không.</summary>
        public bool Remove(string kind, string text) => Items.RemoveAll(i => i.Kind == kind && string.Equals(i.Text, (text ?? string.Empty).Trim(), StringComparison.Ordinal)) > 0;

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Items = (Items ?? new List<NotePreset>()).Where(i => i != null).ToList();
    }
}
