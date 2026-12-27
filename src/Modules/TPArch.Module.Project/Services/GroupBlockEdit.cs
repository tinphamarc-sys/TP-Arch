using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>Một khối tầng đang đóng mà bản chèn gốc vừa bị người dùng dời / xoay / lật / phóng, hoặc vừa có bản khác thay (MIRROR bỏ gốc, cắt rồi dán).</summary>
    internal sealed class GroupBlockEdit
    {
        /// <summary>
        /// Ghi ở <see cref="GroupBlockData.SeenHash"/>: khối đang bị kéo méo, đã báo người dùng. Sau đó dời / chép khối méo không còn gì để ghi → không gửi lệnh đồng bộ: một lệnh tự chạy mà không đổi gì thì
        /// Ctrl+Z phải bấm hai lần (AGENTS mục 20).
        /// </summary>
        private const string Skewed = "meo";

        private readonly GroupBlockData _data;
        private readonly ObjectId _insert;
        private readonly PlanarMap? _place;

        private GroupBlockEdit(ObjectId block, GroupBlockData data, ObjectId insert, PlanarMap? place)
        {
            Block = block;
            _data = data;
            _insert = insert;
            _place = place;
        }

        public ObjectId Block { get; }

        /// <summary>Bản chèn gốc của khối trong phạm vi sửa mà lệch tư thế thẳng, hoặc bản vừa thay nó; không có gì để đọc → null. Khối đang mở để sửa (B3) → null: nội dung đang ở Model.</summary>
        public static GroupBlockEdit? Of(Transaction tr, Database db, ObjectId blockId, GroupBlockData data, ICollection<long>? scope)
        {
            if (data.Editing)
            {
                return null;
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            ObjectId insert = GroupBlockSpaces.SourceReference(tr, db, record, data);
            insert = insert.IsNull ? GroupBlockInserts.Heir(tr, db, record, scope) : insert;
            if (insert.IsNull || (scope != null && !scope.Contains(insert.Handle.Value)))
            {
                return null;
            }

            PlanarMap? place = ((BlockReference)tr.GetObject(insert, OpenMode.ForRead)).BlockTransform.ToPlanarMap(record.Origin); // null = kéo méo (hai chiều khác nhau, nghiêng)
            bool news = place is null ? data.SeenHash != Skewed : !Still(place) || data.SeenHash == Skewed;
            return news || data.SourceHandle != insert.Handle.Value ? new GroupBlockEdit(blockId, data, insert, place) : null;
        }

        /// <summary>
        /// Chuyển phép của người dùng vào nội dung (<paramref name="transform"/>), bản chèn về tư thế thẳng → màn hình y nguyên. Trả món đã đổi; rỗng = chỉ ghi lại bản chèn, hoặc khối bị kéo méo (giữ
        /// đúng hình, báo một lần kèm <paramref name="kept"/>).
        /// </summary>
        public List<long> Settle(Transaction tr, Func<PlanarMap, List<long>> transform, string kept, List<string> messages)
        {
            var insert = (BlockReference)tr.GetObject(_insert, OpenMode.ForWrite, false, true); // cả khi bản chèn ở layer khóa
            GroupBlockSpaces.MarkSource(tr, _insert);
            bool told = _data.SeenHash == Skewed;
            _data.SeenHash = _place is null ? Skewed : string.Empty;
            _data.SourceHandle = insert.Handle.Value;
            if (_place is null || Still(_place))
            {
                if (_place is null && !told)
                {
                    messages.Add($"khối {((BlockTableRecord)tr.GetObject(Block, OpenMode.ForRead)).Name}: hai chiều phóng khác nhau → giữ đúng hình bạn để, {kept}");
                }

                GroupBlockSpaces.Write(tr, Block, _data);
                return new List<long>();
            }

            List<long> changed = transform(_place);
            GroupBlockInserts.Rebase(tr, Block, _data, insert, _place.ToMatrix3d());
            return changed;
        }

        private static bool Still(PlanarMap place) => place.IsIdentity(1e-5, 1e5);
    }
}
