namespace TPArch.Module.Partner
{
    /// <summary>Tên lệnh AutoCAD của module Đối tác — nguồn duy nhất cho [CommandMethod], palette, ribbon.</summary>
    public static class PartnerCommandNames
    {
        /// <summary>Chọn file (hoặc cả thư mục) đối tác gửi lại → so 3 chiều với file đang mở → liệt kê thay đổi (I1: dòng lệnh).</summary>
        public const string Scan = "TPA_PARTNER_SCAN";
    }
}
