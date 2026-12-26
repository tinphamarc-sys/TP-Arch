using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Nội dung khối "Hệ trục" đang đóng (ADR-0022) nhận đúng phép dời / xoay / lật / phóng người dùng vừa làm với cả khối — từng nét, từng bóng như thể người dùng làm lệnh đó với lưới rời; sau đó
    /// đồng bộ trục đọc như mọi lần sửa khác (AGENTS mục 29, 37).
    /// </summary>
    public static class GridBlockContent
    {
        /// <summary>Biến đổi mọi thứ trong định nghĩa. Neo lưới để nguyên: đồng bộ trục đặt lại ở nút 1-A mới. Trả handle các món đã đổi (phạm vi cho đồng bộ).</summary>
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
                    if (!(tr.GetObject(id, OpenMode.ForWrite, false, true) is Entity entity))
                    {
                        continue;
                    }

                    handles.Add(id.Handle.Value);
                    switch (entity)
                    {
                        case BlockReference anchor when GridReader.TryReadStored(tr, anchor)?.AxisRefs?.Count > 0:
                            break;
                        case BlockReference bubble when GridAxisReader.TryReadBubble(tr, bubble) != null:
                            GridBubblePose now = GridAxisReader.PoseOf(bubble);
                            GridBubbleBlocks.Carry(bubble, now, now.Through(map));
                            break;
                        case Polyline line when GridAxisCarrier.Is(line) || GridAxisCarrier.IsLeader(line):
                            Carry(line, map, matrix);
                            break;
                        default:
                            entity.TransformBy(matrix);
                            break;
                    }
                }
            }
            finally
            {
                locked.ForEach(layer => layer.IsLocked = true);
            }

            return handles;
        }

        /// <summary>Dấu trên nét, đường gãy vẫn ghi hình trước khi biến đổi: đồng bộ thấy đúng như người dùng vừa sửa từng nét.</summary>
        private static void Carry(Polyline line, PlanarMap map, Matrix3d matrix)
        {
            List<BulgePoint> moved = GridAxisCarrier.Read(line, out bool closed).Select(v => new BulgePoint(map.Apply(v.Point), map.Mirrored ? -v.Bulge : v.Bulge)).ToList();
            line.TransformBy(matrix); // bề rộng nét người dùng đặt phóng theo
            line.Normal = Vector3d.ZAxis;
            GridAxisCarrier.Write(line, moved, closed);
        }
    }
}
