namespace TPArch.Module.Interior
{
    /// <summary>Tên lệnh của module Nội thất — nguồn duy nhất cho [CommandMethod], nút tab, nút ribbon.</summary>
    public static class InteriorCommandNames
    {
        public const string RoomPlace = "TPA_ROOM_PLACE";              // Bấm trong vùng tường → phòng (tag tại điểm bấm)
        public const string RoomQuickEdit = "TPA_ROOM_QUICKEDIT";      // Mini panel sửa phòng (một bước UNDO)
        public const string RoomUpdate = TPArch.Core.Abstractions.TpaCommandNames.RoomUpdate; // Tính lại biên mọi phòng theo tường + vẽ lại bảng thống kê phòng
        public const string RoomSchedule = "TPA_ROOM_SCHEDULE";        // Đặt bảng thống kê phòng
        public const string FurniturePlace = "TPA_FURNITURE_PLACE";    // Chọn đồ trên bảng nhỏ → rê (áp tường) → bấm đặt
        public const string FurnitureQuickEdit = "TPA_FURNITURE_QUICKEDIT"; // Mini panel sửa đồ (một bước UNDO)
        public const string FurnitureSchedule = "TPA_FURNITURE_SCHEDULE";   // Đặt bảng thống kê đồ nội thất
    }
}
