using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Nội dung khối Tường / Vật dụng đang đóng (ADR-0022) nhận đúng phép dời / xoay / lật / phóng người dùng vừa làm với cả khối: từng nét, từng cửa, cột, món đồ như thể họ chọn hết rồi làm lệnh đó
    /// khi khối còn mở. Bộ đồng bộ của từng loại đọc tiếp như mọi lần sửa khác (AGENTS mục 29, 37). Khối "Hệ trục": <see cref="Grids.GridBlockContent"/>.
    /// </summary>
    public static class GroupBlockContent
    {
        /// <summary>Trả handle các món đã đổi (cho <see cref="Interop.EditSync.Queue"/>).</summary>
        public static List<long> Transform(Transaction tr, ObjectId blockId, PlanarMap map)
        {
            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            Matrix3d matrix = map.ToMatrix3d();
            var handles = new List<long>();
            List<LayerTableRecord> locked = PartnerBlockSpaces.Unlock(tr, record);
            try
            {
                foreach (ObjectId id in record.Cast<ObjectId>().Where(i => !i.IsErased).ToList())
                {
                    if (tr.GetObject(id, OpenMode.ForWrite, false, true) is Entity entity)
                    {
                        entity.TransformBy(matrix);
                        handles.Add(id.Handle.Value);
                    }
                }
            }
            finally
            {
                locked.ForEach(layer => layer.IsLocked = true);
            }

            return handles;
        }
    }
}
