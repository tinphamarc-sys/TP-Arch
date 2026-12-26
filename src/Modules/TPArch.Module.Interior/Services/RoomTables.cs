using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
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

        /// <summary>Bản vẽ có bảng nào đọc từ phòng không (chỉ đọc) — không có thì xóa một phòng chẳng phải vẽ lại gì.</summary>
        public static bool Any(Transaction tr, Database db)
        {
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId spaceId in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
                if (space.IsLayout && space.Cast<ObjectId>().Any(id => id.ObjectClass.IsDerivedFrom(referenceClass) && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                    && !reference.ExtensionDictionary.IsNull && EnvelopeStore.Read(tr, reference) is DataEnvelope envelope
                    && (RoomScheduleStorage.IsSchedule(envelope) || FurnitureScheduleStorage.IsSchedule(envelope) || MoldingScheduleStorage.IsSchedule(envelope))))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
