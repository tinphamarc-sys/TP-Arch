using TPArch.Core.Abstractions;
using TPArch.Module.Partner.Services;

namespace TPArch.Module.Partner
{
    /// <summary>Đối tượng dùng chung giữa module và lệnh (AutoCAD tự tạo instance lớp lệnh). Gán trong <see cref="PartnerModule.Initialize"/>.</summary>
    internal static class PartnerRuntime
    {
        public static ITpaLogger? Logger { get; set; }

        /// <summary>Kết quả lần quét gần nhất + nhật ký cho tab (null trước khi module nạp xong).</summary>
        public static PartnerState? State { get; set; }

        /// <summary>Mini panel của bảng thống kê / danh mục.</summary>
        public static TablePanelHost? TablePanel { get; set; }
    }
}
