using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Core.Settings;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Mọi bảng thống kê đọc từ phòng (bảng phòng; cột Phòng của bảng đồ, chỉ trần, len): đặt / sửa / đổi số / đổi biên phòng → gọi một chỗ này, trong cùng bước UNDO (24/12: đổi tên
    /// phòng mà bảng chỉ trần còn tên cũ). Bản vẽ chưa có chỉ → không tìm bảng chỉ.
    /// </summary>
    internal static class RoomTables
    {
        public static void UpdateAll(Transaction tr, Database db, ProjectSettings settings)
        {
            RoomScheduleRenderer.UpdateAll(tr, db, settings);
            FurnitureScheduleRenderer.UpdateAll(tr, db, settings);
            if (MoldingEntities.Any(tr, db))
            {
                MoldingScheduleRenderer.UpdateAll(tr, db, settings);
            }
        }
    }
}
