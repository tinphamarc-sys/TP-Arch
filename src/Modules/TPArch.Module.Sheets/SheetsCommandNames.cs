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
        public const string Sync = "TPA_SHEET_SYNC";          // Đồng bộ khung tên sửa bằng lệnh AutoCAD — cả Model (ADR-0011 I7)
        public const string SyncAuto = "TPA_SHEET_SYNC_AUTO"; // Như trên, chỉ khung vừa sửa trong phiên (EditSync tự gửi)
        public const string Update = TpaCommandNames.SheetUpdate; // Vẽ lại khung tên + danh mục theo thông tin dự án
        public const string Setup = "TPA_SHEET_SETUP";        // Đổi khổ / hướng / tỷ lệ khung từ mini panel khung tên (B6b)
        public const string Arrange = "TPA_SHEET_ARRANGE";    // Xếp các khung đang chọn thành hàng thẳng đáy, cách đều (27/11)
    }
}
