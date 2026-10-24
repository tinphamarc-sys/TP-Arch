using TPArch.Core.Abstractions;

namespace TPArch.Module.Sheets
{
    /// <summary>Tên lệnh của module Bộ bản vẽ — nguồn duy nhất cho [CommandMethod], nút tab, nút ribbon.</summary>
    public static class SheetsCommandNames
    {
        public const string New = "TPA_SHEET_NEW";            // Bảng khung bản vẽ → rê khung trên Model → bấm đặt
        public const string Edit = "TPA_SHEET_EDIT";          // Sửa tên / nhóm / khổ / tỷ lệ của khung
        public const string Goto = "TPA_SHEET_GOTO";          // Zoom vừa khung bản vẽ (bấm dòng trên tab)
        public const string Move = "TPA_SHEET_MOVE";          // Dời thứ tự trong nhóm (↑ / ↓) + đánh số lại
        public const string Renumber = "TPA_SHEET_RENUMBER";  // Đánh số lại cả bộ
        public const string Index = "TPA_SHEET_INDEX";        // Đặt bảng danh mục bản vẽ
        public const string Update = TpaCommandNames.SheetUpdate; // Vẽ lại khung tên + danh mục theo thông tin dự án
    }
}
