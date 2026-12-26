namespace TPArch.Module.Partner
{
    /// <summary>Tên lệnh AutoCAD của module Đối tác — nguồn duy nhất cho [CommandMethod], palette, ribbon.</summary>
    public static class PartnerCommandNames
    {
        /// <summary>Chọn file (hoặc cả thư mục) đối tác gửi lại → so 3 chiều với file đang mở → mở bảng thay đổi.</summary>
        public const string Scan = "TPA_PARTNER_SCAN";

        /// <summary>Quét chính file đang mở (file đối tác gửi lại mở thẳng) — so với vân tay / mục lục trong file → bảng thay đổi.</summary>
        public const string ScanSelf = "TPA_PARTNER_SCAN_SELF";

        /// <summary>Mở lại bảng thay đổi của lần quét gần nhất (áp từng mục / áp hết, zoom).</summary>
        public const string Changes = "TPA_PARTNER_CHANGES";

        /// <summary>
        /// Đồng bộ bảng thống kê / danh mục (AutoCAD Table, ADR-0011 I7d) người dùng sửa bằng lệnh AutoCAD: ô tên phòng / tên bản vẽ → mô hình, chữ khác giữ đúng như
        /// người dùng để. Gõ tay = cả bản vẽ.
        /// </summary>
        public const string TableSync = "TPA_TABLE_SYNC";

        /// <summary>Như trên, chỉ bảng vừa sửa trong phiên (bộ theo dõi dùng chung EditSync tự gửi).</summary>
        public const string TableSyncAuto = "TPA_TABLE_SYNC_AUTO";

        /// <summary>Việc vừa bấm ở mini panel của bảng: ẩn / hiện hàng, cột, lấy lại chữ của tool.</summary>
        public const string TableQuickEdit = "TPA_TABLE_QUICKEDIT";

        /// <summary>
        /// Nhận nuôi (ADR-0011 I8b): chọn block cửa / nội thất thư viện chưa có dữ liệu BIM, nét trên layer tim tường → cửa / đồ / tường của tool.
        /// </summary>
        public const string Adopt = "TPA_ADOPT";
    }
}
