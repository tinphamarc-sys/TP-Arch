using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Dữ liệu phòng (JSON trên tag) theo CHỖ tag đang đứng: tag bị dời / xoay / dán sang chỗ khác mà chưa ghi lại → biên + điểm tag theo tư thế tag (I6). Tag là bản chép / dán
    /// (vân tay mang handle đối tượng khác — chép cả phòng, Ctrl+V từ bản vẽ khác 09/12) → nét len / phào / trần của phòng cũng đi theo (Core <see cref="RoomRules.MapPose"/>).
    /// Dùng chung cho module Nội thất (đọc phòng) và Triển khai (nguồn bộ triển khai) — hai bên luôn thấy CÙNG một phòng. Chỉ đọc.
    /// </summary>
    public static class RoomPose
    {
        public static Room Apply(Transaction tr, BlockReference reference, Room room)
        {
            // Tag mới (I6): block TPA_PHONG_… đặt tại điểm tag → biến đổi tính từ tư thế lúc vẽ (dời tới điểm tag). Tag cũ: block *U tại gốc.
            Matrix3d transform = reference.BlockTransform;
            var block = (BlockTableRecord)tr.GetObject(ToolBlocks.DefinitionOf(reference), OpenMode.ForRead);
            if (ToolBlocks.Is(block.Name, InteriorObjects.RoomPrefix))
            {
                transform = transform * Matrix3d.Displacement(new Vector3d(-room.LabelX, -room.LabelY, 0));
            }

            if (transform.IsEqualTo(Matrix3d.Identity))
            {
                return room;
            }

            bool pasted = Fingerprints.Read(tr, reference) is BimFingerprint stamp && stamp.Handle != 0 && stamp.Handle != reference.Handle.Value;
            if (!pasted && transform.IsEqualTo(Matrix3d.Displacement(transform.Translation)) && RoomRules.MoveTagInside(room, Apply(room.Label, transform)))
            {
                return room; // chỉ dời tag trong phòng (13/12): biên giữ nguyên — nội thất không tìm lại biên, bộ triển khai không vẽ lại
            }

            RoomRules.MapPose(room, p => Apply(p, transform), pasted);
            return room;
        }

        private static Vector2 Apply(Vector2 p, Matrix3d transform)
        {
            Point3d q = new Point3d(p.X, p.Y, 0).TransformBy(transform);
            return new Vector2(q.X, q.Y);
        }
    }
}
