namespace TPArch.Module.Interior
{
    /// <summary>Tên lệnh của module Nội thất — nguồn duy nhất cho [CommandMethod], nút tab, nút ribbon.</summary>
    public static class InteriorCommandNames
    {
        public const string RoomPlace = "TPA_ROOM_PLACE";              // Bấm trong vùng tường → phòng (tag tại điểm bấm)
        public const string RoomFromPolyline = TPArch.Core.Abstractions.TpaCommandNames.RoomFromPolyline;  // Polyline kín (biên thông thủy) → phòng biên cố định (Triển khai phòng TK1)
        public const string RoomQuickEdit = "TPA_ROOM_QUICKEDIT";      // Mini panel sửa phòng (một bước UNDO)
        public const string RoomUpdate = TPArch.Core.Abstractions.TpaCommandNames.RoomUpdate; // Tính lại biên mọi phòng theo tường + vẽ lại bảng thống kê phòng
        public const string RoomWallsAuto = "TPA_ROOM_WALLS_AUTO";     // Tường vừa đổi: chỉ phòng cạnh đó tính lại biên, diện tích (EditSync tự gửi, sau mọi lệnh đồng bộ)
        public const string RoomSchedule = "TPA_ROOM_SCHEDULE";        // Đặt bảng thống kê phòng
        public const string FurniturePlace = "TPA_FURNITURE_PLACE";    // Chọn đồ trên bảng nhỏ → rê (áp tường) → bấm đặt
        public const string FurnitureQuickEdit = "TPA_FURNITURE_QUICKEDIT"; // Mini panel sửa đồ (một bước UNDO)
        public const string FurnitureMove = "TPA_FURNITURE_MOVE";           // Tay nắm giữa món đang chọn: dời có hút (một bước UNDO)
        public const string FurnitureSchedule = "TPA_FURNITURE_SCHEDULE";   // Đặt bảng thống kê đồ nội thất
        public const string Sync = "TPA_INTERIOR_SYNC";                // Đồng bộ phòng / đồ sửa bằng lệnh AutoCAD — cả không gian (ADR-0011 I6)
        public const string SyncAuto = "TPA_INTERIOR_SYNC_AUTO";       // Như trên, chỉ đối tượng vừa sửa trong phiên (EditSync tự gửi)

        // Chỉ trần (spec docs/specs/interior/ceiling-molding.md, 20/12)
        public const string Molding = "TPA_CEILING_MOLDING";              // Nút "Chỉ trần" (nhóm Trần): vẽ trên mặt bằng (bấm theo mặt tường / N Từ nét / P Phòng) hoặc mặt cắt (C)
        public const string MoldingEdit = "TPA_CEILING_MOLDING_EDIT";     // Mini panel sửa chỉ (một bước UNDO)
        public const string MoldingPick = "TPA_CEILING_MOLDING_PICK";     // ⌖ Lấy biên dạng từ polyline kín trên bản vẽ → thư viện
        public const string MoldingBind = "TPA_CEILING_MOLDING_BIND";     // ⌖ Nét trần: gắn chỉ vào phòng, cos theo trần
        public const string MoldingInsert = "TPA_CEILING_MOLDING_INSERT"; // Chuột phải biên dạng → Chèn ra bản vẽ (polyline để sửa)
        public const string MoldingSyncAuto = "TPA_CEILING_MOLDING_SYNC_AUTO"; // Sau MOVE / COPY / ERASE / grip chỉ: nét gân vẽ lại (EditSync tự gửi)
        public const string MoldingSchedule = "TPA_CEILING_MOLDING_SCHEDULE"; // Đặt bảng thống kê chỉ trần (dài × đơn giá — tự cập nhật)

        // Len chân tường (spec docs/specs/interior/skirting.md, 21/12) — dùng chung bộ vẽ / panel / thư viện / bảng của chỉ trần, theo SÀN. Đồng bộ sau lệnh AutoCAD: chung MoldingSyncAuto.
        public const string Skirting = "TPA_SKIRTING";                    // Nút "Len tường" (nhóm Sàn): bấm theo mặt tường / N Từ nét / P Phòng (dừng ở cửa đi) / C Mặt cắt
        public const string SkirtingEdit = "TPA_SKIRTING_EDIT";           // Mini panel sửa len (một bước UNDO)
        public const string SkirtingPick = "TPA_SKIRTING_PICK";           // ⌖ Lấy biên dạng len từ polyline kín → thư viện len
        public const string SkirtingBind = "TPA_SKIRTING_BIND";           // ⌖ Nét sàn: gắn len vào phòng, cos theo sàn hoàn thiện
        public const string SkirtingInsert = "TPA_SKIRTING_INSERT";       // Chuột phải biên dạng len → Chèn ra bản vẽ
        public const string SkirtingSchedule = "TPA_SKIRTING_SCHEDULE";   // Đặt bảng thống kê len (dài theo mặt tường, đã trừ khúc cửa)
        public const string SkirtingDoorsAuto = "TPA_SKIRTING_DOORS_AUTO"; // Cửa đi vừa dời / xóa / đổi rộng / thêm: len nối chỗ cũ, cắt chỗ mới (SkirtingDoorWatcher tự gửi)
    }
}
