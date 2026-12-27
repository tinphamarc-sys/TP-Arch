namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Tên lệnh được gọi từ module KHÁC module khai báo nó (vd. tab Cài đặt gọi lệnh vẽ lại tường).
    /// Lệnh nội bộ của module vẫn khai báo trong &lt;Module&gt;CommandNames của module đó.
    /// </summary>
    public static class TpaCommandNames
    {
        /// <summary>Vẽ tường (module Tường) — bảng nhỏ của tường trên mặt cắt mở bảng kiểu rồi vẽ tiếp (module Cấu kiện, 24/12).</summary>
        public const string WallDraw = "TPA_WALL_DRAW";

        /// <summary>Đặt cửa, đặt hốc (module Tường) — bảng nhỏ của cửa, hốc trên mặt cắt mở bảng kiểu rồi vẽ tiếp (module Cấu kiện, 25/12).</summary>
        public const string OpeningAdd = "TPA_OPENING_ADD";
        public const string NicheAdd = "TPA_NICHE_ADD";

        /// <summary>Vẽ lại mọi tường theo cài đặt hiện tại (module Walls; nút "Áp dụng lại cho tường" ở tab Cài đặt).</summary>
        public const string WallRegen = "TPA_WALL_REGEN";
        public const string Shortcuts = "TPA_SHORTCUTS"; // Bảng phím tắt (gõ tắt lệnh + phím trong lúc vẽ) — lệnh của Host

        /// <summary>Form lưới trục chung của công trình (module Công trình; nút "Lưới trục" ở tab Shop Tường).</summary>
        public const string GridForm = "TPA_GRID_FORM";

        /// <summary>Cập nhật mọi khung nhìn (mặt bằng, trích đoạn, mặt cắt, cos) theo khung công trình (module Công trình; nút ⟳ đầu khung).</summary>
        public const string ViewUpdate = "TPA_VIEW_UPDATE";

        /// <summary>Vẽ lại mọi khung bản vẽ + danh mục theo thông tin dự án (module Bộ bản vẽ; nút ⟳ đầu khung).</summary>
        public const string SheetUpdate = "TPA_SHEET_UPDATE";

        /// <summary>Vẽ lại mọi cấu kiện (cột…) theo kiểu + cao độ tầng (module Cấu kiện; nút ⟳ đầu khung).</summary>
        public const string ComponentRegen = "TPA_COMPONENT_REGEN";

        /// <summary>Tính lại biên mọi phòng theo tường + bảng thống kê phòng (module Nội thất; nút ⟳ đầu khung).</summary>
        public const string RoomUpdate = "TPA_ROOM_UPDATE";

        /// <summary>Bảng Ký hiệu tag (module Cài đặt; mở từ tab Chú thích — 02/11).</summary>
        public const string TagSymbols = "TPA_TAG_SYMBOLS";

        /// <summary>Bảng Loại cửa: tiền tố đánh số D-1 / W-1 + cách vẽ (module Cài đặt; mở từ tab Cửa — 02/11).</summary>
        public const string DoorCategories = "TPA_DOOR_CATEGORIES";

        /// <summary>Bảng thiết lập lanh tô (module Cấu kiện) — mở từ "▸ Nâng cao" của mini panel cửa (module Tường, V3 06/12).</summary>
        public const string LintelSettings = "TPA_LINTEL_SETTINGS";

        /// <summary>Cửa sổ Thư viện cửa TP_Doors (module Tường) — mở từ ô chọn nhanh của mini panel cửa (cửa tool vẽ + cửa nền đối tác).</summary>
        public const string DoorLibrary = "TPA_DOORLIB";

        /// <summary>Kiểm tra / tải bản mới của TP-Arch (Host, ADR-0014; nút ⬆ đầu khung, tab Thiết lập).</summary>
        public const string Update = "TPA_UPDATE";

        /// <summary>Áp bộ tiêu chuẩn đã lưu lên bản vẽ đang mở (nút Áp đầu tab Tiêu chuẩn; module Cài đặt — ADR-0031). Bản vẽ chỉ đổi khi người dùng bấm.</summary>
        public const string SettingsApply = "TPA_SETTINGS_APPLY";

        /// <summary>
        /// "Cập nhật tất cả" — thứ tự vẽ lại: mô hình trước (tường → cấu kiện → phòng), khung nhìn sau (trích đoạn / kịch bản / triển khai chép lại từ mô hình đã cập nhật),
        /// khung bản vẽ cuối. Dùng cho nút ⟳ đầu khung và sau khi lưu ⚙ Tiêu chuẩn.
        /// </summary>
        public static readonly string[] RefreshAll = { WallRegen, ComponentRegen, RoomUpdate, ViewUpdate, SheetUpdate, RefreshDone };

        /// <summary>Cuối chuỗi ⟳: một thông báo nhỏ "Đã cập nhật tất cả" (Host, Quy chuẩn UI v2 — không tạo bước UNDO, không vào lệnh lặp lại).</summary>
        public const string RefreshDone = "TPA_REFRESH_DONE";

        /// <summary>Lọc vùng chọn về một loại (chip "Chỉ chọn" trên mini panel — Host, Quy chuẩn UI v2 E1; không tạo bước UNDO).</summary>
        public const string SelectOnly = "TPA_SELECT_ONLY";

        /// <summary>Polyline kín → phòng biên cố định (module Nội thất) — tab Triển khai (module Công trình) gửi (TK3).</summary>
        public const string RoomFromPolyline = "TPA_ROOM_FROM_PLINE";

        /// <summary>Polyline kín → tường bao phía ngoài (module Tường) — tab Triển khai gửi (TK3).</summary>
        public const string WallAround = "TPA_WALL_AROUND";

        /// <summary>Tường chuẩn từ nét rời mặt bằng đối tác / xref (module Tường) — tab Triển khai › Mặt bằng xref gửi (spec project/xref-normalize.md X2).</summary>
        public const string XrefWalls = "TPA_XREF_WALLS";

        /// <summary>Cửa tool từ block cửa đối tác trên tường đã chuẩn hóa (module Tường) — tab Triển khai › Mặt bằng xref gửi (spec project/xref-normalize.md X3).</summary>
        public const string XrefDoors = "TPA_XREF_DOORS";

        /// <summary>Kéo ô mẫu MB / MĐ / MC trên mini panel cửa ra bản vẽ → cửa cùng mã (module Tường) — panel cửa xref ở file tổng gửi (14/12).</summary>
        public const string DoorDrag = "TPA_DOOR_DRAG";

        /// <summary>Ghi các sửa cửa làm trên file tổng vào file xref rồi tải lại (module Công trình — nút Cập nhật xref; module Tường gợi ý sau khi kiểu cửa nối với xref đổi, 14/12).</summary>
        public const string XrefUpdate = "TPA_XREF_UPDATE";

        /// <summary>Nét thấy chuẩn từ nét đối tác (bệ cửa sổ, lan can… — pick mẫu + pick thêm; module Tường) — tab Triển khai › Mặt bằng xref gửi (chốt 01/12).</summary>
        public const string XrefSeen = "TPA_XREF_SEEN";

        /// <summary>Cột tool từ hình kín của mặt bằng đối tác (module Cấu kiện) — tab Triển khai › Mặt bằng xref gửi (spec project/xref-normalize.md X4).</summary>
        public const string XrefColumns = "TPA_XREF_COLUMNS";

        /// <summary>Lưới trục tool từ nét trục + bóng trục của đối tác (module Công trình) — tab Triển khai › Mặt bằng xref gửi (spec project/xref-normalize.md X4).</summary>
        public const string XrefGrid = "TPA_XREF_GRID";
    }
}
