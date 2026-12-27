using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Khối "Hệ trục" đang đóng (block nhóm, ADR-0022) bị sửa bằng lệnh AutoCAD — MOVE, ROTATE, MIRROR, SCALE, grip điểm chèn, cắt rồi dán, EXPLODE. Người dùng 26/11: "hệ lưới cột vẽ ra ở bất cứ
    /// trường hợp nào đều move tự do được, tool tự lưu thông tin để BIM"; AGENTS mục 29, 37: hình sau lệnh giữ nguyên, không trả về. Định nghĩa giữ TOẠ ĐỘ THẬT, nên phép người dùng vừa làm với khối
    /// chuyển hết vào nội dung (<see cref="GridBlockContent"/>), bản chèn về tư thế thẳng — màn hình không đổi; <see cref="GridAxisEditSync"/> rồi đọc như lưới rời vừa bị sửa y như vậy. Chỉ lưới
    /// đổi, tường / cột / dầm đứng yên (người dùng chốt 26/11). Khối Tường / Vật dụng: <see cref="GroupBlockMoveSync"/>.
    /// </summary>
    internal static class GroupGridMoveSync
    {
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope) => Edits(tr, db, scope).Count > 0;

        /// <summary>
        /// Đưa mọi sửa trên khối vào nội dung của nó, TRƯỚC khi đọc trục trên bản vẽ. Trả true nếu có nội dung đổi chỗ; <paramref name="scope"/> thêm các nét, bóng vừa đổi.
        /// </summary>
        public static bool Settle(Transaction tr, Database db, ref ICollection<long>? scope, List<string> messages)
        {
            Release(tr, db, scope);
            bool moved = false;
            foreach (GroupBlockEdit edit in Edits(tr, db, scope))
            {
                List<long> changed = edit.Settle(tr, place => GridBlockContent.Transform(tr, edit.Block, place), "số liệu lưới giữ như cũ", messages);
                if (changed.Count == 0)
                {
                    continue;
                }

                scope = scope is null ? null : new HashSet<long>(scope.Concat(changed));
                messages.Add($"khối {((BlockTableRecord)tr.GetObject(edit.Block, OpenMode.ForRead)).Name}: lưới trục theo chỗ mới (tường, cột giữ nguyên)");
                moved = true;
            }

            return moved;
        }

        /// <summary>Khối tầng (loại nào cũng vậy) vừa bị EXPLODE: món ở Model là hàng thật, Triển khai phòng không tự đóng mặt bằng đó lại.</summary>
        public static void Release(Transaction tr, Database db, ICollection<long>? scope)
        {
            foreach (ExplodedGroup exploded in GroupBlockInserts.ReleaseExploded(tr, db, scope))
            {
                GroupBlockPacker.LeaveOpen(tr, db, exploded.Data.LevelId, exploded.Moved.Of(exploded.Data.GridHandle));
                DimRegionStore.Relink(tr, db, exploded.Moved);
            }
        }

        /// <summary>Khối Hệ trục (không đang mở sửa) có bản chèn gốc lệch tư thế thẳng, hoặc bản chèn gốc đã mất mà có bản khác thay, trong phạm vi sửa. Chỉ trả khối có gì đó để ghi.</summary>
        private static List<GroupBlockEdit> Edits(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new List<GroupBlockEdit>();
            foreach ((ObjectId blockId, GroupBlockData data) in GroupBlockSpaces.Definitions(tr, db))
            {
                if (string.Equals(data.Group, GroupBlockGroups.Grid, StringComparison.Ordinal) && GroupBlockEdit.Of(tr, db, blockId, data, scope) is GroupBlockEdit edit)
                {
                    result.Add(edit);
                }
            }

            return result;
        }
    }
}
