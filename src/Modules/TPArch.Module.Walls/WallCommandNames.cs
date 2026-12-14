using TPArch.Core.Abstractions;

namespace TPArch.Module.Walls
{
    /// <summary>
    /// Tên lệnh AutoCAD của module Shop Tường — nguồn duy nhất, dùng cho [CommandMethod], nút palette, nút ribbon.
    /// Danh sách theo bảng chức năng trong tài liệu kế hoạch. Giai đoạn ghi ở cuối mỗi dòng.
    /// </summary>
    public static class WallCommandNames
    {
        public const string FromCurve = "TPA_WALL_FROMCURVE";   // Line/pline → Tường (P1)
        public const string Around = TPArch.Core.Abstractions.TpaCommandNames.WallAround;         // Polyline kín (mặt trong phòng) → tường bao PHÍA NGOÀI (Triển khai phòng TK1)
        public const string FromPartnerLines = TPArch.Core.Abstractions.TpaCommandNames.XrefWalls; // Tường chuẩn từ nét rời của mặt bằng đối tác / xref (pick nét + hatch mẫu — spec project/xref-normalize.md X2)
        public const string FromPartnerDoors = TPArch.Core.Abstractions.TpaCommandNames.XrefDoors; // Cửa tool từ block cửa đối tác (pick block mẫu — spec project/xref-normalize.md X3)
        public const string FromPartnerSeen = TPArch.Core.Abstractions.TpaCommandNames.XrefSeen; // Nét thấy chuẩn từ nét đối tác (pick mẫu + P pick thêm — chốt 01/12)
        public const string SeenEdit = "TPA_SEEN_EDIT";         // Mini panel nét thấy: đổi loại nét của nét đang chọn (chốt 01/12)
        public const string Draw = "TPA_WALL_DRAW";             // Vẽ tường (P1)
        public const string Edit = "TPA_WALL_EDIT";             // Chọn tường sửa (P1)
        public const string Update = "TPA_WALL_UPDATE";         // Cập nhật tường (lưu) (P1)
        public const string Delete = "TPA_WALL_DELETE";         // Xóa tường (P1)
        public const string Regen = TpaCommandNames.WallRegen;  // Vẽ lại mọi tường theo cài đặt — nút ở tab Cài đặt (P1)

        public const string OpeningAdd = "TPA_OPENING_ADD";     // Chèn lỗ mở / cửa (P2)
        public const string OpeningEdit = "TPA_OPENING_EDIT";   // Chọn cửa sửa (P2)
        public const string OpeningUpdate = "TPA_OPENING_UPDATE"; // Cập nhật cửa đang sửa (P2)
        public const string OpeningDelete = "TPA_OPENING_DELETE"; // Xóa cửa (P2)
        public const string OpeningFlip = "TPA_OPENING_FLIP";   // Lật cửa: bản lề / hướng mở (P2)
        public const string OpeningReplace = "TPA_OPENING_REPLACE"; // Thay cửa theo model trong thư viện (P2)
        public const string OpeningSample = "TPA_OPENING_SAMPLE"; // Mẫu 3 mặt của cửa từ mini panel cửa: quét nét mẫu / bỏ mẫu / vị trí trong tường (spec walls/door-views.md, 30/11)
        public const string OpeningQuickEdit = "TPA_OPENING_QUICKEDIT"; // Áp một thay đổi từ mini panel cho cửa đang chọn (R2c)
        public const string DoorDrag = TPArch.Core.Abstractions.TpaCommandNames.DoorDrag; // Kéo cửa ra từ ô mẫu MB / MĐ / MC trên mini panel cửa → bấm chỗ đặt (cửa tự do cùng mã, 14/12)
        public const string DoorTypes = "TPA_DOORTYPES";        // Bảng kiểu cửa D1, S1…: sửa kiểu → cửa cùng kiểu đổi theo (R2c)
        public const string DoorLibrary = "TPA_DOORLIB";        // Thư viện model cửa của người dùng (P2)
        public const string DoorLibraryFromBlock = "TPA_DOORLIB_BLOCK"; // Tạo model cửa từ nét vẽ (block) (P2)
        public const string Trim = "TPA_WALL_TRIM";             // Trim giao tường (P2)
        public const string QuickEdit = "TPA_WALL_QUICKEDIT";   // Áp một thay đổi từ mini panel cho tường đang chọn (R2b)
        public const string GripApply = "TPA_WALL_GRIPAPPLY";   // Áp lần kéo grip tường / cửa vừa xong (tự chạy sau GRIP_STRETCH, R2e)
        public const string Types = "TPA_WALLTYPES";            // Bảng kiểu tường: thêm / sửa / xóa kiểu, tường cùng kiểu đổi theo (R2a)
        public const string Split = "TPA_WALL_SPLIT";           // Tách tường như BREAK (BR1): 2 điểm / 1 điểm / cạnh → đoạn riêng hoặc xóa đoạn giữa (27/10, 28/10)
        public const string Merge = "TPA_WALL_MERGE";           // Gộp tường như JOIN (J1): tường gốc + nhiều tường nối đầu thành một (27/10, 28/10)
        public const string Explode = "TPA_WALL_EXPLODE";       // Tách rời tường gấp khúc thành từng đoạn như EXPLODE (X1) (29/10)
        public const string Fillet = "TPA_WALL_FILLET";         // Bo hai tường như FILLET (F1), bán kính nhớ riêng, mặc định 0 (27/10, 28/10)
        public const string Chamfer = "TPA_WALL_CHAMFER";       // Vát hai tường như CHAMFER (CHA1), khoảng vát nhớ riêng (28/10)
        public const string TrimCad = "TPA_WALL_TRIMCAD";       // Cắt đoạn tường giữa hai tường cắt qua như TRIM (TR1) — khác TPA_WALL_TRIM (trim giao) (28/10)
        public const string Extend = "TPA_WALL_EXTEND";         // Kéo dài đầu tường tới tường phía trước như EXTEND (EX1) (28/10)
        public const string Offset = "TPA_WALL_OFFSET";         // Tường song song cách một khoảng như OFFSET (O1), khoảng nhớ riêng (28/10)
        public const string Copy = "TPA_WALL_COPY";             // Chép tường (cả cửa) như COPY (CO1), nhiều bản (28/10)
        public const string Array = "TPA_WALL_ARRAY";           // Mảng chữ nhật tường như ARRAYRECT (AR1), số cột / hàng / khoảng nhớ riêng (28/10)

        // Tab "MB Tường" — spec docs/specs/walls/plan-walls.md
        public const string GridForm = TpaCommandNames.GridForm; // Form lưới trục chung — lệnh của module Công trình (P2c)
        public const string AssignToPlan = "TPA_WALL_ASSIGN";   // Áp tường lên mặt bằng: chọn nét tim → tường (P2)
        public const string Adjust = "TPA_WALL_ADJUST";         // Điều chỉnh tường: kích thước, lệch trái/tim/phải (P2)
        public const string OpeningPlace = "TPA_OPENING_PLACE"; // Đặt cửa: điểm đầu [Center/Left/Right] + hướng (P2)
        public const string OpeningSync = "TPA_OPENING_SYNC";   // Đồng bộ block cửa sửa bằng lệnh AutoCAD vào tường — cả bản vẽ (ADR-0011 I3)
        public const string OpeningSyncAuto = "TPA_OPENING_SYNC_AUTO"; // Như trên, chỉ đối tượng vừa sửa trong phiên (OpeningSyncWatcher tự gửi)
        public const string Schedule = "TPA_WALL_SCHEDULE";     // Bảng thống kê tường theo kiểu, tự cập nhật (R2d)
        public const string ScheduleUpdate = "TPA_WALL_SCHEDULE_UPDATE"; // Vẽ lại mọi bảng thống kê tường + cửa (R2d, R6a)
        public const string DoorSchedule = "TPA_DOOR_SCHEDULE";  // Bảng thống kê cửa theo kiểu D1 / S1, tự cập nhật (R6a)

        public const string Tag = "TPA_TAG";                    // Ghi chú tường (P4)
        public const string TagRotate = "TPA_TAG_ROTATE";       // Xoay hướng ghi chú (P4)
        public const string Dim = "TPA_WALL_DIM";               // Dim tường (P4)

        // Các lệnh dưới đây có ở nhiều tab (cả module Components) → dự kiến chuyển sang module dùng chung ở P4 (ADR khi đó).
        public const string DimOuter = "TPA_DIM_OUTER";         // Dim tường bao (P4)
        public const string DimGrid = "TPA_DIM_GRID";           // Dim theo trục (P4)
        public const string QtoComponents = "TPA_QTO_COMPONENTS"; // Xuất thống kê cấu kiện (P4)
        public const string QtoEstimate = "TPA_QTO_ESTIMATE";   // Xuất khối lượng ra dự toán (P4)
        public const string QtoExcel = "TPA_QTO_EXCEL";         // Xuất khối lượng → Excel (P4)
        public const string QtoTable = "TPA_QTO_TABLE";         // Xuất khối lượng → CAD (P4)
        public const string QtoLocate = "TPA_QTO_LOCATE";       // Soi sang Excel (P4)
        public const string QtoFollow = "TPA_QTO_FOLLOW";       // Bám theo Excel (P4)

        public const string Section = "TPA_SECTION";            // Vẽ mặt cắt (P5)
        public const string Stack3D = "TPA_3D_STACK";           // Ghép tầng 3D (P5)
        public const string Build3D = "TPA_3D_BUILD";           // Tạo mô hình 3D (P5)
        public const string Clear3D = "TPA_3D_CLEAR";           // Xóa khối 3D (P5)
        public const string ViewIso = "TPA_VIEW_ISO";           // Góc nhìn ISO (P5)
        public const string ViewTop = "TPA_VIEW_TOP";           // Về Top (P5)
    }
}
