using TPArch.Core.Abstractions;

namespace TPArch.Module.Project
{
    /// <summary>Tên lệnh của module Công trình — nguồn duy nhất cho [CommandMethod], nút tab, nút ribbon.</summary>
    public static class ProjectCommandNames
    {
        public const string Save = "TPA_PROJECT_SAVE";          // Lưu khung công trình đang sửa trên tab vào bản vẽ (P2c)
        public const string LevelsForm = "TPA_LEVELS_FORM";     // Bảng thiết lập tầng & cao độ giữa màn hình (P2c)
        public const string LevelAxis = "TPA_LEVEL_AXIS";       // Vẽ cao độ: bảng gọn (Cao tầng / Cos đầu / Tên đầu, mẫu Bảng cao độ / ★) → bấm 2 điểm (±0.000 → đầu phải), mỗi tầng một nét + ký hiệu cos (V4 06/12, bảng gọn 13/12)
        public const string LevelAxisEdit = "TPA_LEVEL_AXIS_EDIT"; // Mini panel trục cos gửi: áp tên / cos / mẫu, theo lại Bảng cao độ (V4)
        public const string LevelAxisSyncAuto = "TPA_LEVEL_AXIS_SYNC_AUTO"; // Sau grip / MOVE / STRETCH / COPY / ERASE nét trục cos: đầu thẳng hàng + ký hiệu đi theo (EditSync tự gửi, 06/12)
        public const string LevelSingle = "TPA_LEVEL_SINGLE";   // Cos đơn: bấm điểm đầu → điểm cuối = một nét cos Riêng; cos tự tính theo bộ trục cos gần, xa → gõ cos (13/12)
        public const string LevelScan = "TPA_LEVEL_SCAN";       // Quét cao độ: chọn layer (xuyên block / xref) → quét nét ngang → bấm nét ±0.000 → bộ trục cos Riêng (13/12)
        public const string LevelSave = "TPA_LEVEL_SAVE";       // ★ Lưu bộ trục cos đang chọn vào cao độ đã lưu trên máy (mini panel trục cos — 13/12)
        public const string LevelPlace = "TPA_LEVEL_PLACE";     // Thẻ cao độ đã lưu ★ trên tab → bấm 2 điểm → bộ trục cos Riêng theo mẫu (13/12)
        public const string TemplateSave = "TPA_TEMPLATE_SAVE";   // Lưu thiết lập của bản vẽ thành template dự án trên máy (V5)
        public const string PackageExport = "TPA_PROJECT_EXPORT"; // Xuất một template dự án ra file .tpaproj (27/10 hồ sơ dự án → V5 template)
        public const string PackageImport = "TPA_PROJECT_IMPORT"; // Nạp template dự án: bảng tick nhóm, nhóm tick lấy theo template (tự sao lưu trước) (27/10 → V5)
        public const string ResetDefaults = "TPA_PROJECT_RESET";  // Gốc: cùng bảng tick nhóm với thiết lập gốc của tool (tự sao lưu trước) (27/10 → V5)
        public const string PlanView = "TPA_PLAN_VIEW";          // Mặt bằng tầng: lưới + tên bản vẽ + cos sàn (P2c-3)
        public const string LevelMark = "TPA_LEVELMARK";        // Ghi ký hiệu cos gắn tầng (P2c-3)
        public const string LevelMarkNew = "TPA_LEVELMARK_NEW"; // Tạo ký hiệu cos từ nét vẽ → thư viện cá nhân (P2c-3)
        public const string Callout = "TPA_CALLOUT";            // Trích đoạn: khung vùng trên mặt bằng → bản phóng to (P2c-4)
        public const string SectionView = "TPA_SECTION_VIEW";   // Mặt cắt: đường cắt A-A → khung cos tầng + trục + cấu kiện bị cắt / phía sau (P2c-5, R5b)
        public const string SectionSymbol = "TPA_SECTION_SYMBOL"; // Gắn block động ký hiệu mặt cắt của công ty cho đường cắt (ADR-0011 I8d)
        public const string ElevationView = "TPA_ELEVATION_VIEW"; // Mặt đứng: đường nhìn ngoài công trình → hình chiếu tường / cột / dầm / sàn (R5b)
        public const string Model3dBuild = "TPA_3D_BUILD";      // Dựng / dựng lại mô hình 3D: tường, cột, dầm, sàn mọi tầng (R5c)
        public const string Model3dView = "TPA_3D_VIEW";        // Đổi góc nhìn: mặt bằng ↔ 3D ISO quanh mô hình (R5c)
        public const string DimAuto = "TPA_DIM_AUTO";           // Dim quét chọn (V8a): quét tường / cửa / nét → bộ dim 4 phía (chi tiết / trục / tổng), tự theo khi sửa
        public const string DimSyncAuto = "TPA_DIM_SYNC_AUTO";  // V8a: tool tự gửi — bộ dim đang Đồng bộ vẽ lại các dim đổi sau khi tường / cửa đổi
        public const string DimSetEdit = "TPA_DIM_SET_EDIT";    // V8a: mini panel Bộ dim gửi (phía, Cập nhật, Gốc, Xóa)
        public const string TagAuto = "TPA_TAG_AUTO";           // Tag tự động tường + cửa một lần (R6b; giao diện dùng TagWall / TagDoor)
        public const string TagWall = "TPA_TAG_WALL";           // Tag tường: mã kiểu tường trong khung, mỗi mặt tường liền một tag (tags-v2 T1)
        public const string TagDoor = "TPA_TAG_DOOR";           // V8b: ký hiệu cửa quét chọn (block mẫu công ty, mini panel); trước V8b: tag cửa theo lưới (tags-v2 T1)
        public const string DoorTagEdit = "TPA_DOOR_TAG_EDIT";  // V8b: mini panel Ký hiệu cửa gửi (tỷ lệ, mẫu, dòng, xóa)
        public const string DoorBoard = "TPA_DOOR_BOARD";       // Bảng thống kê cửa dạng hình: quét cửa → mỗi mã một cột, mặt đứng + mặt bằng + dim (spec project/door-board.md)
        public const string ScenarioView = "TPA_SCENARIO_VIEW"; // Bản vẽ theo kịch bản: chép mặt bằng tầng theo hạng mục, đặt vào khung (R5a)
        public const string RoomDeploy = "TPA_ROOM_DEPLOY";     // Triển khai phòng: mặt bằng phòng + mặt đứng nội thất (+ kịch bản) trong một khung, ⟳ vẽ lại (TK2–TK5)
        public const string DeployMatch = "TPA_DEPLOY_MATCH"; // Cho khớp mặt bằng và mặt cắt phòng đã sửa tay (B5) — nút trên thông báo "không khớp"
        public const string RoomDeploySettings = "TPA_ROOM_DEPLOY_SETTINGS"; // Mở panel thiết lập bộ triển khai (nút trên mini panel hướng nhìn — thay bảng, V6-8)
        public const string RoomDeployApply = "TPA_ROOM_DEPLOY_APPLY"; // Áp thay đổi từ panel thiết lập bộ (V6-8)
        public const string RoomDeploySync = "TPA_ROOM_DEPLOY_SYNC"; // Vẽ lại bộ triển khai phòng có nguồn đổi / neo dời (bộ theo dõi tự gửi sau lệnh — TK6)
        public const string DeploySheetGoto = "TPA_DEPLOY_SHEET_GOTO"; // Ký hiệu trích đoạn → zoom tới khung bản vẽ ghi trên đó / về lại (phím Tab, nút trên mini panel — 10/11)
        public const string RoomDeployLintel = "TPA_ROOM_DEPLOY_LINTEL"; // Áp thay đổi từ mini panel lanh tô (bấm lanh tô trên mặt cắt triển khai — R5, 25/11)
        public const string RoomDeployPart = "TPA_ROOM_DEPLOY_PART"; // Áp thay đổi từ mini panel cấu kiện (sàn / trần / lớp sàn / tường nền trên mặt cắt — C1c, 28/11)
        public const string CeilingStep = "TPA_CEILING_STEP"; // Vẽ vùng giật cấp bằng PLINE của AutoCAD (29/11 — spec "Vẽ nét trần bằng PLINE")
        public const string CeilingCurtain = "TPA_CEILING_CURTAIN"; // Vẽ khung khe rèm
        public const string CeilingLed = "TPA_CEILING_LED"; // Vẽ phần hở khe LED
        public const string CeilingApply = "TPA_CEILING_APPLY"; // ✓ Cập nhật nét trần vào mặt cắt
        public const string RoomDeployCeilingEdge = "TPA_ROOM_DEPLOY_CEILING_EDGE"; // Dời một cạnh nét trần theo số gõ trên dim ảo (29/11)
        public const string DoorSample = "TPA_DOOR_SAMPLE"; // Quét nét mẫu một mặt cửa từ ô mẫu của mini panel cửa (spec walls/door-views.md, 30/11)
        public const string XrefNormalize = "TPA_XREF_NORMALIZE"; // Chuẩn hóa mặt bằng xref: bấm xref → mở thành tab (spec project/xref-normalize.md X1)
        public const string XrefNormalizeDone = "TPA_XREF_DONE"; // Trong tab xref: lưu, đóng, về file tổng, tải lại xref
        public const string XrefGrid = TPArch.Core.Abstractions.TpaCommandNames.XrefGrid; // Trong tab xref: lưới trục từ nét + bóng trục đối tác (X4)
        public const string XrefNormalizeCancel = "TPA_XREF_CANCEL"; // Trong tab xref: đóng không lưu
        public const string XrefUpdate = TPArch.Core.Abstractions.TpaCommandNames.XrefUpdate; // Ghi sửa cửa làm trên file tổng vào file xref, tải lại (nút Cập nhật xref — 02/12)
        public const string XrefPick = "TPA_XREF_PICK"; // Bấm cấu kiện xref trên hình triển khai → mở tab xref, chọn sẵn (02/12)
        public const string PartnerBlockOpen = "TPA_BLOCK_OPEN"; // V7c: mở block đối tác TẠI CHỖ để chuẩn hóa (bản chèn đang chọn / bấm) — Mở xref / block tự gọi khi bấm trúng block
        public const string PartnerBlockDone = "TPA_BLOCK_DONE"; // V7c: đóng lại các block đối tác đang mở tại chỗ (✓ Xong ở đầu palette)
        public const string XrefScope = "TPA_XREF_SCOPE"; // Trong tab xref: khung / đa giác phạm vi chuẩn hóa — xóa đối tượng nằm trọn ngoài (02/12)
        public const string DoorBlockSync = "TPA_DOOR_BLOCK_SYNC"; // Đọc lại block cửa theo mẫu bị sửa bằng BEDIT / REFEDIT thành mẫu mới (DV4 — tự gửi sau BCLOSE / REFCLOSE)
        public const string PartnerOpening = "TPA_PARTNER_OPENING"; // Áp thay đổi từ mini panel cửa nền đối tác (bấm cửa trên hình triển khai — đợt 2b, 28/11)
        public const string PartnerOpeningAdd = "TPA_PARTNER_OPENING_ADD"; // Nền đối tác: thêm ô cửa không có block — bấm 2 mép (đợt 2b, 28/11)
        public const string RoomDeployPick = "TPA_ROOM_DEPLOY_PICK"; // Bấm cấu kiện trên hình triển khai mà gốc trong block tầng đã đóng → mở block, chọn sẵn (R5, 25/11)
        public const string RoomDeployLevel = "TPA_ROOM_DEPLOY_LEVEL"; // Áp thay đổi từ mini panel ký hiệu cao độ trên mặt cắt phòng (25/11)
        public const string RoomDeployNote = "TPA_ROOM_DEPLOY_NOTE"; // Áp thay đổi từ mini panel ghi chú vật liệu trên mặt cắt (25/11)
        public const string RoomDeployMarkup = "TPA_ROOM_DEPLOY_MARKUP"; // Áp thay đổi từ mini panel ký hiệu mặt bằng gốc (nét đứt / hướng nhìn / trích đoạn — workflow v2 V4)
        public const string ViewTemplates = "TPA_VIEW_TEMPLATES"; // Bảng kịch bản bản vẽ giữa màn hình (R5a)
        public const string ViewUpdate = TpaCommandNames.ViewUpdate;     // Cập nhật mọi khung mặt bằng + ký hiệu cos theo khung công trình (P2c-3)
        public const string SymbolSync = "TPA_SYMBOL_SYNC";         // Đồng bộ ký hiệu cos / tên bản vẽ sửa bằng lệnh AutoCAD — cả Model (ADR-0011 I7)
        public const string SymbolSyncAuto = "TPA_SYMBOL_SYNC_AUTO"; // Như trên, chỉ đối tượng vừa sửa trong phiên (EditSync tự gửi)
        public const string ViewFollowAuto = "TPA_VIEW_FOLLOW_AUTO"; // Đường cắt, vùng trích, khung hình vừa sửa: đúng hình của nó vẽ lại (EditSync tự gửi sau cùng)
        public const string ViewEdit = "TPA_VIEW_EDIT"; // Áp thay đổi từ bảng nhỏ "Khung nhìn": đường cắt, mặt cắt, mặt đứng, vùng trích, trích đoạn
        public const string ViewGoto = "TPA_VIEW_GOTO"; // Từ đường cắt, vùng trích đến hình của nó và ngược lại (nút trên bảng nhỏ "Khung nhìn")
        public const string ViewDraw = "TPA_VIEW_DRAW"; // Vẽ nửa còn thiếu của cặp: hình chưa có, hoặc đường cắt, vùng trích đã xóa (nút trên bảng nhỏ)
        public const string GridForm = TpaCommandNames.GridForm; // Bảng lưới trục chung (v2 từ G2) → cập nhật mọi block lưới (P2c)
        public const string GridFromCurves = "TPA_GRID_FROM_CURVES"; // Nét CAD → trục: chọn line / arc / pline → gợi ý nhóm → bảng lưới (G2)
        public const string GridQuick = "TPA_GRID_QUICK";       // Vẽ lưới: bảng gọn (khoảng + tên đầu hai phương, mẫu ★) → bấm điểm gốc → một lưới RIÊNG (V4 06/12)
        public const string GridSingle = "TPA_GRID_SINGLE";     // Trục đơn: bấm điểm đầu → điểm cuối = một trục tự do (gần lưới → vào lưới đó; xa → lưới riêng mới) — 13/12
        public const string GridPlace = "TPA_GRID_PLACE";       // Thẻ lưới đã lưu ★ trên tab → bấm điểm gốc → một lưới riêng theo mẫu (V4)
        public const string GridSave = "TPA_GRID_SAVE";         // ★ Lưu lưới đang chọn vào thư viện cá nhân (mini panel lưới — V4)
        public const string GridCheck = "TPA_GRID_CHECK";       // Kiểm tra lưới chung: trùng tên, gần song song / trùng, nút sát, điểm gắn hỏng (G2)
        public const string GridAxis = "TPA_GRID_AXIS";         // Vẽ trục trên bản vẽ: song song cách / vuông góc / xoay quanh nút / đường / cung (G3)
        public const string GridAxisEdit = "TPA_GRID_AXIS_EDIT"; // Mini panel trục gửi: áp một thay đổi cho trục đang sửa (G3)
        public const string GridGripApply = "TPA_GRID_GRIPAPPLY"; // Grip thân / đầu trục vừa kéo → lưới chung (G3)
        public const string GroupPack = "TPA_GROUP_PACK";     // Đóng block tầng: tường / trục / vật dụng của mặt bằng → 3 block nhóm có tên (ADR-0022, B2)
        public const string GroupUnpack = "TPA_GROUP_UNPACK"; // Trả block tầng về đối tượng rời (ADR-0022, B2)
        public const string GroupEdit = "TPA_GROUP_EDIT";     // Mở block tầng để sửa bằng tool (giữ mã, trích đoạn hiện hình cũ) — B3
        public const string GroupMoveAuto = "TPA_GROUP_MOVE_AUTO"; // Khối Tường / Vật dụng đang đóng vừa bị dời, xoay, nổ: nội dung theo khối (EditSync tự gửi, chạy trước các bộ đồng bộ khác)
        public const string GroupSave = "TPA_GROUP_SAVE";     // Lưu block tầng đang sửa: gom lại vào block, trích đoạn cập nhật — B3
        public const string ShareAssign = "TPA_SHARE_ASSIGN"; // Gán / lập bộ dữ liệu chung của dự án cho file (icon Đồng bộ — spec project-share câu 4)
        public const string ShareApply = "TPA_SHARE_APPLY";   // Ghi các cập nhật thông tin dự án đang báo (bấm icon Đồng bộ — chỉ thông số, không vẽ lại)
        public const string Perf = "TPA_PERF";               // Đo tốc độ các bước đọc của bộ triển khai trên bản vẽ đang mở (chỉ đọc, ghi log — AGENTS.md mục 33, 16/12)
    }
}
