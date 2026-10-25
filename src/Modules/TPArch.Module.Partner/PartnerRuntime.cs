using System.Collections.Generic;
using TPArch.Core.Abstractions;
using TPArch.Module.Partner.Services;

namespace TPArch.Module.Partner
{
    /// <summary>Đối tượng dùng chung giữa module và lệnh (AutoCAD tự tạo instance lớp lệnh). Gán trong <see cref="PartnerModule.Initialize"/>.</summary>
    internal static class PartnerRuntime
    {
        public static ITpaLogger? Logger { get; set; }

        /// <summary>Kết quả lần quét gần nhất (I2: tab bảng thay đổi đọc từ đây).</summary>
        public static List<PartnerScanResult> LastScan { get; } = new List<PartnerScanResult>();
    }
}
