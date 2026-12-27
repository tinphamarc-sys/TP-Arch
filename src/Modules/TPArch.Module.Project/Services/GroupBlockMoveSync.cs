using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Khối Tường, khối Vật dụng đang đóng (block nhóm, ADR-0022) bị sửa bằng lệnh AutoCAD: MOVE, ROTATE, MIRROR, SCALE, grip điểm chèn, cắt rồi dán, EXPLODE. AGENTS mục 29, 37: hình sau lệnh giữ
    /// nguyên, số liệu đọc theo hình. Định nghĩa giữ TOẠ ĐỘ THẬT nên phép người dùng vừa làm chuyển hết vào nội dung (<see cref="GroupBlockContent"/>), bản chèn về tư thế thẳng: màn hình không đổi,
    /// mở khối ra thì tường, đồ nằm đúng chỗ đang thấy. Chạy TRƯỚC các bộ đồng bộ khác (<see cref="EditSync.RegisterFirst"/>); sau đó tường, cột, phòng đọc như vừa dời từng món rời. Khối "Hệ trục" đi
    /// cùng đồng bộ trục (<see cref="GroupGridMoveSync"/>).
    /// </summary>
    internal static class GroupBlockMoveSync
    {
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long> scope) => Edits(tr, db, scope).Count > 0 || Exploded(tr, db, scope);

        /// <summary>Đưa mọi sửa trên khối vào nội dung của nó. Trả handle các món vừa đổi chỗ.</summary>
        public static List<long> Settle(Transaction tr, Database db, ICollection<long> scope, List<string> messages)
        {
            GroupGridMoveSync.Release(tr, db, scope);
            var changed = new List<long>();
            var moved = new List<string>();
            foreach (GroupBlockEdit edit in Edits(tr, db, scope))
            {
                List<long> content = edit.Settle(tr, place => GroupBlockContent.Transform(tr, edit.Block, place), "số liệu tường, đồ trong khối giữ như cũ", messages);
                if (content.Count > 0)
                {
                    moved.Add(((BlockTableRecord)tr.GetObject(edit.Block, OpenMode.ForRead)).Name);
                    changed.AddRange(content);
                }
            }

            if (moved.Count > 0)
            {
                messages.Add($"khối {string.Join(", ", moved)}: nội dung theo chỗ mới");
            }

            return changed;
        }

        /// <summary>Khối Tường / Vật dụng (không đang mở sửa) có bản chèn vừa sửa. Chỉ xét block trong phạm vi: nhẹ cả khi bản vẽ nhiều block.</summary>
        private static List<GroupBlockEdit> Edits(Transaction tr, Database db, ICollection<long> scope)
        {
            var result = new List<GroupBlockEdit>();
            var seen = new HashSet<ObjectId>();
            foreach (long handle in scope)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                    && GroupBlockSpaces.Read(tr, reference.BlockTableRecord) is GroupBlockData data && data.Group != GroupBlockGroups.Grid && !PartnerBlockRules.IsPartner(data)
                    && seen.Add(reference.BlockTableRecord) && GroupBlockEdit.Of(tr, db, reference.BlockTableRecord, data, scope) is GroupBlockEdit edit)
                {
                    result.Add(edit);
                }
            }

            return result;
        }

        /// <summary>Khối vừa bị EXPLODE: có món trong phạm vi là bản tách ra của nội dung một khối đã mất bản chèn gốc.</summary>
        private static bool Exploded(Transaction tr, Database db, ICollection<long> scope)
        {
            string last = EditSync.LastCommand(db);
            return (last.Length == 0 || last == "EXPLODE" || last == "XPLODE") && GroupBlockInserts.AnyExploded(tr, db, scope);
        }
    }
}
