using TPArch.Core.Abstractions;

namespace TPArch.Module.Components
{
    /// <summary>Tên lệnh của module Cấu kiện — nguồn duy nhất cho [CommandMethod], nút tab, nút ribbon.</summary>
    public static class ComponentCommandNames
    {
        public const string ColumnPlace = "TPA_COLUMN_PLACE";         // Rê cột (hút giao trục) → bấm đặt; Xoay / Trục
        public const string ColumnGrid = "TPA_COLUMN_GRID";           // Quét khung → cột tại mọi giao trục trong khung
        public const string ColumnTypes = "TPA_COLUMN_TYPES";         // Bảng kiểu cột
        public const string ColumnQuickEdit = "TPA_COLUMN_QUICKEDIT"; // Mini panel sửa cột (một bước UNDO)
        public const string FromPartner = TpaCommandNames.XrefColumns;  // Cột tool từ hình kín của mặt bằng đối tác / xref (chuẩn hóa xref X4)
        public const string BeamDraw = "TPA_BEAM_DRAW";               // Vẽ dầm theo điểm (hút giao trục / tâm cột), nối tiếp tới Enter
        public const string BeamGrid = "TPA_BEAM_GRID";               // Quét khung → dầm trên mọi nhịp trục trong khung
        public const string BeamTypes = "TPA_BEAM_TYPES";             // Bảng kiểu dầm
        public const string BeamQuickEdit = "TPA_BEAM_QUICKEDIT";     // Mini panel sửa dầm (một bước UNDO)
        public const string SlabPick = "TPA_SLAB_PICK";               // Bấm trong vùng tường kín → sàn (P: chọn polyline kín)
        public const string SlabTypes = "TPA_SLAB_TYPES";             // Bảng kiểu sàn
        public const string SlabQuickEdit = "TPA_SLAB_QUICKEDIT";     // Mini panel sửa sàn (một bước UNDO)
        public const string Schedule = "TPA_COMPONENT_SCHEDULE";              // Đặt bảng thống kê cấu kiện
        public const string ScheduleUpdate = "TPA_COMPONENT_SCHEDULE_UPDATE"; // Vẽ lại mọi bảng thống kê cấu kiện
        public const string LintelSettings = TPArch.Core.Abstractions.TpaCommandNames.LintelSettings;           // Bảng thiết lập lanh tô
        public const string Regen = TpaCommandNames.ComponentRegen;   // Vẽ lại mọi cấu kiện theo kiểu + tầng
        public const string Sync = "TPA_COMPONENT_SYNC";              // Đồng bộ cột / dầm / sàn sửa bằng lệnh AutoCAD — cả không gian (ADR-0011 I5)
        public const string SyncAuto = "TPA_COMPONENT_SYNC_AUTO";     // Như trên, chỉ đối tượng vừa sửa trong phiên (EditSync tự gửi)
        public const string PartEdit = "TPA_PART_EDIT";               // Bảng nhỏ của cấu kiện vẽ rời trên mặt cắt / mặt đứng (một bước UNDO)
        public const string PartSyncAuto = "TPA_PART_SYNC_AUTO";      // Nhận lại cấu kiện vẽ rời vừa sửa bằng lệnh AutoCAD (EditSync tự gửi)
    }
}
