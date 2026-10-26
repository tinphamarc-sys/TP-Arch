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
    }
}
