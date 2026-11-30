using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Định nghĩa block cửa theo mẫu <c>&lt;Mã dự án&gt;_CUA_&lt;mã&gt;_MB / MD / MC</c> (spec walls/door-views.md câu 9): dấu nội dung tool sinh ra ghi cuối Comments ("#…"). Dấu giống →
    /// dùng nguyên (sửa BEDIT của đối tác được giữ); khác → xóa nội dung, vẽ lại. Cùng tên mà lần vẽ này đã dựng nội dung KHÁC (cửa cùng mã khác cỡ, ô Riêng…) → tên phụ _2, _3…
    /// </summary>
    internal static class DoorBlockDefinitions
    {
        public const string Comment = "TP-Arch: cửa theo mẫu — sửa bằng BEDIT, đóng lại thì tool đọc thành mẫu mới cho mọi cửa cùng mã.";

        /// <param name="claimed">Tên thật → dấu nội dung đã dựng trong lần vẽ này (giữ qua cả lần vẽ của người gọi).</param>
        /// <param name="info">Mặt / cửa nguồn / cỡ — ghi kèm vân tay nội dung để đọc ngược sửa BEDIT (DV4, <see cref="DoorBlockRecords"/>).</param>
        /// <param name="fill">Vẽ nội dung vào định nghĩa (đang mở ghi, đã trống).</param>
        public static ObjectId Ensure(Transaction tr, Database db, string name, string marker, Dictionary<string, string> claimed, DoorBlockInfo info, Action<BlockTableRecord> fill)
        {
            string chosen = name;
            for (int k = 2; k < 50; k++)
            {
                if (!claimed.TryGetValue(ToolBlocks.Real(tr, db, chosen), out string? owner) || owner == marker)
                {
                    break;
                }

                chosen = name + "_" + k.ToString(CultureInfo.InvariantCulture);
            }

            string real = ToolBlocks.Real(tr, db, chosen);
            ObjectId id = ToolBlocks.Find(tr, db, chosen);
            if (!id.IsNull && claimed.TryGetValue(real, out string? done) && done == marker)
            {
                return id;
            }

            string tag = "#" + marker;
            BlockTableRecord record;
            if (!id.IsNull)
            {
                record = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if ((record.Comments ?? string.Empty).EndsWith(tag, StringComparison.Ordinal))
                {
                    if (DoorBlockRecords.Read(tr, record) is null)
                    {
                        // Block vẽ trước DV4: ghi thông tin + vân tay một lần (từ giờ BEDIT đọc lại được). Sửa tay có từ trước được coi là nội dung gốc.
                        record.UpgradeOpen();
                        DoorBlockRecords.Write(tr, record, info);
                    }

                    claimed[real] = marker;
                    return id;
                }

                record.UpgradeOpen();
                foreach (ObjectId old in record)
                {
                    if (!old.IsErased)
                    {
                        tr.GetObject(old, OpenMode.ForWrite, false, true).Erase();
                    }
                }
            }
            else
            {
                id = ToolBlocks.Create(tr, db, chosen, Comment);
                record = (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            }

            fill(record);
            record.Comments = Comment + " " + tag;
            DoorBlockRecords.Write(tr, record, info); // vân tay nội dung VỪA vẽ — khác sau này = có người sửa block
            claimed[real] = marker;
            return id;
        }
    }
}
