using TPArch.Core.Abstractions;
using TPArch.Module.Sheets.Services;

namespace TPArch.Module.Sheets
{
    /// <summary>Dịch vụ dùng chung cho lệnh. Gán trong <see cref="SheetsModule.Initialize"/>.</summary>
    internal static class SheetsRuntime
    {
        public static SheetService? Service { get; set; }

        public static ISettingsService? Settings { get; set; }

        public static IProjectService? Project { get; set; }

        public static ITpaLogger? Logger { get; set; }

        public static ITpaHost? Host { get; set; }

        /// <summary>
        /// Đang chạy <c>TPA_SHEET_SETUP</c> (người dùng đổi khổ / tỷ lệ ở bảng nhỏ): khung có chữ sửa tay chưa đồng bộ → nhận rồi đổi (23/11). Lệnh tự chạy (⟳, đồng bộ bộ
        /// triển khai) KHÔNG tự nhận — sửa của đối tác vẫn qua tab Thay đổi (ADR-0011).
        /// </summary>
        public static bool AdoptPendingEdits { get; set; }

        /// <summary>Mini panel khung bản vẽ (B6b).</summary>
        public static SheetPanelHost? Panel { get; set; }

        /// <summary>Mini panel sắp xếp nhiều khung (27/11).</summary>
        public static SheetArrangeHost? Arrange { get; set; }
    }
}
