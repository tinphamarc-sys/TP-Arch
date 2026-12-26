using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Khối "Hệ trục" đang đóng (block nhóm, ADR-0022) bị sửa bằng lệnh AutoCAD — MOVE, ROTATE, MIRROR, SCALE, grip điểm chèn, cắt rồi dán, EXPLODE. Người dùng 26/11: "hệ lưới cột vẽ ra ở bất cứ
    /// trường hợp nào đều move tự do được, tool tự lưu thông tin để BIM"; AGENTS mục 29, 37: hình sau lệnh giữ nguyên, không trả về. Định nghĩa giữ TOẠ ĐỘ THẬT, nên phép của bản chèn gốc được
    /// chuyển hết vào nội dung (<see cref="GridBlockContent"/>), bản chèn về tư thế thẳng — màn hình không đổi; <see cref="GridAxisEditSync"/> rồi đọc như lưới rời vừa bị sửa y như vậy: CHỈ lưới
    /// đổi, tường / cột / dầm đứng yên (người dùng chốt 26/11). Khối đang mở để sửa (B3) → bỏ qua, nội dung đang ở Model.
    /// </summary>
    internal static class GroupGridMoveSync
    {
        /// <summary>
        /// Ghi ở <see cref="GroupBlockData.SeenHash"/>: khối đang bị kéo méo, đã báo người dùng. Sau đó dời / chép khối méo không còn gì để ghi → không gửi lệnh đồng bộ: một lệnh rỗng theo sau làm
        /// Ctrl+Z phải bấm hai lần (AGENTS mục 20).
        /// </summary>
        private const string Skewed = "meo";

        private sealed class Edit
        {
            public Edit(ObjectId block, GroupBlockData data, ObjectId insert, PlanarMap? place)
            {
                Block = block;
                Data = data;
                Insert = insert;
                Place = place;
            }

            public ObjectId Block { get; }

            public GroupBlockData Data { get; }

            /// <summary>Bản chèn gốc, hoặc bản vừa thay nó (MIRROR bỏ gốc, dán).</summary>
            public ObjectId Insert { get; }

            /// <summary>Phép người dùng vừa làm với khối; null = kéo méo (hai chiều khác nhau, nghiêng).</summary>
            public PlanarMap? Place { get; }
        }

        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope) => Edits(tr, db, scope).Count > 0;

        /// <summary>
        /// Đưa mọi sửa trên khối vào nội dung của nó, TRƯỚC khi đọc trục trên bản vẽ. Trả true nếu có nội dung đổi chỗ; <paramref name="scope"/> thêm các nét, bóng vừa đổi trong khối.
        /// </summary>
        public static bool Settle(Transaction tr, Database db, ref ICollection<long>? scope, List<string> messages)
        {
            foreach (ExplodedGroup exploded in GroupBlockInserts.ReleaseExploded(tr, db, scope))
            {
                GroupBlockPacker.LeaveOpen(tr, db, exploded.Data.LevelId, exploded.Moved.TryGetValue(exploded.Data.GridHandle, out long grid) ? grid : exploded.Data.GridHandle);
            }

            bool moved = false;
            foreach (Edit edit in Edits(tr, db, scope))
            {
                string name = ((BlockTableRecord)tr.GetObject(edit.Block, OpenMode.ForRead)).Name;
                var insert = (BlockReference)tr.GetObject(edit.Insert, OpenMode.ForWrite, false, true); // cả khi bản chèn ở layer khóa
                GroupBlockSpaces.MarkSource(tr, edit.Insert);
                bool told = edit.Data.SeenHash == Skewed;
                edit.Data.SeenHash = edit.Place is null ? Skewed : string.Empty;
                edit.Data.SourceHandle = insert.Handle.Value;
                if (edit.Place is null || Still(edit.Place))
                {
                    if (edit.Place is null && !told)
                    {
                        messages.Add($"khối {name}: hai chiều phóng khác nhau → giữ đúng hình bạn để, số liệu lưới giữ như cũ");
                    }

                    GroupBlockSpaces.Write(tr, edit.Block, edit.Data);
                    continue;
                }

                List<long> changed = GridBlockContent.Transform(tr, edit.Block, edit.Place);
                GroupBlockInserts.Rebase(tr, edit.Block, edit.Data, insert, edit.Place.ToMatrix3d());
                scope = scope is null ? null : new HashSet<long>(scope.Concat(changed));
                messages.Add($"khối {name}: lưới trục theo chỗ mới (tường, cột giữ nguyên)");
                moved = true;
            }

            return moved;
        }

        /// <summary>Khối Hệ trục (không đang mở sửa) có bản chèn gốc lệch tư thế thẳng, hoặc bản chèn gốc đã mất mà có bản khác thay, trong phạm vi sửa. Chỉ trả khối có thứ phải ghi.</summary>
        private static List<Edit> Edits(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new List<Edit>();
            foreach ((ObjectId blockId, GroupBlockData data) in GroupBlockSpaces.Definitions(tr, db))
            {
                if (!string.Equals(data.Group, GroupBlockGroups.Grid, StringComparison.Ordinal) || data.Editing)
                {
                    continue;
                }

                var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                ObjectId insert = GroupBlockSpaces.SourceReference(tr, db, record, data);
                insert = insert.IsNull ? GroupBlockInserts.Heir(tr, db, record, scope) : insert;
                if (insert.IsNull || (scope != null && !scope.Contains(insert.Handle.Value)))
                {
                    continue;
                }

                PlanarMap? place = ((BlockReference)tr.GetObject(insert, OpenMode.ForRead)).BlockTransform.ToPlanarMap(record.Origin);
                bool news = place is null ? data.SeenHash != Skewed : !Still(place) || data.SeenHash == Skewed;
                if (news || data.SourceHandle != insert.Handle.Value)
                {
                    result.Add(new Edit(blockId, data, insert, place));
                }
            }

            return result;
        }

        private static bool Still(PlanarMap place) => place.IsIdentity(1e-5, 1e5);
    }
}
