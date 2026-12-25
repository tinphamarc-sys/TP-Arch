using System;
using Autodesk.AutoCAD.DatabaseServices;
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
            if (!Unnamed(tr, reference) && reference.ToPose().Near(new BlockPose(room.Label)))
            {
                return room; // tag đứng thẳng đúng điểm tag: hầu hết các phòng — không đọc vân tay
            }

            BimFingerprint? stamp = Fingerprints.Read(tr, reference);
            if (!(Carry(tr, reference, room, stamp) is Func<Vector2, Vector2> map))
            {
                return room;
            }

            bool pasted = IsPasted(reference, stamp);
            if (!pasted && RoomRules.MoveTagInside(room, map(room.Label)))
            {
                return room; // chỉ dời / xoay / lật / phóng tên phòng (13/12, 26/12): biên giữ nguyên — nội thất không tìm lại biên, bộ triển khai không vẽ lại
            }

            RoomRules.MapPose(room, map, pasted);
            return room;
        }

        /// <summary>
        /// Phép đưa tag từ tư thế lúc tool ghi (<paramref name="stamp"/> = vân tay) sang tư thế đang đứng, kể cả xoay, lật, phóng; tag chưa đổi gì → null. <paramref name="room"/> = dữ liệu đúng như
        /// lúc ghi.
        /// </summary>
        public static Func<Vector2, Vector2>? Carry(Transaction tr, BlockReference reference, Room room, BimFingerprint? stamp)
        {
            // Tag mới (I6): block TPA_PHONG_… đặt tại điểm tag. Tag cũ: block *U đặt tại gốc toạ độ.
            BlockPose then = Unnamed(tr, reference) ? new BlockPose(Vector2.Zero)
                : stamp is null ? new BlockPose(room.Label) : new BlockPose(room.Label, stamp.Rotation, stamp.ScaleX, stamp.ScaleY);
            BlockPose now = reference.ToPose();
            return now.Near(then) ? (Func<Vector2, Vector2>?)null : BlockPose.Map(then, now);
        }

        /// <summary>Tag là đối tượng khác với lúc tool ghi: bản COPY, dán, chèn từ bản vẽ khác.</summary>
        public static bool IsPasted(BlockReference reference, BimFingerprint? stamp) => stamp != null && stamp.Handle != 0 && stamp.Handle != reference.Handle.Value;

        /// <summary>Tag vẽ trước I6: block ẩn danh <c>*U</c> đặt tại gốc toạ độ, chữ nằm sẵn đúng chỗ trong block.</summary>
        public static bool Unnamed(Transaction tr, BlockReference reference) => ((BlockTableRecord)tr.GetObject(ToolBlocks.DefinitionOf(reference), OpenMode.ForRead)).IsAnonymous;
    }
}
