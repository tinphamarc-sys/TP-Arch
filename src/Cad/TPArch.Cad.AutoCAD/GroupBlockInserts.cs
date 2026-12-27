using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>Khối tầng vừa bị EXPLODE: dữ liệu cũ của khối + handle trong khối → handle của món vừa ra Model.</summary>
    public sealed class ExplodedGroup
    {
        internal ExplodedGroup(GroupBlockData data)
        {
            Data = data;
        }

        public GroupBlockData Data { get; }

        public HandleMap Moved { get; } = new HandleMap();
    }

    /// <summary>
    /// Bản chèn của khối tầng (block nhóm, ADR-0022) khi người dùng sửa cả khối bằng lệnh AutoCAD (AGENTS mục 29, 37). Khối là một món như mọi món khác: xóa → nội dung thôi là mô hình; EXPLODE →
    /// món ra Model là hàng thật, định nghĩa thành block thường; lật bỏ gốc / cắt rồi dán → bản chèn mới là bản gốc; dời / xoay / lật / phóng → nội dung nhận đúng tư thế đó.
    /// </summary>
    public static class GroupBlockInserts
    {
        /// <summary>
        /// Nội dung khối còn là mô hình: khối đang mở để sửa, còn bản chèn gốc, hoặc bản chèn nằm trong block người dùng tự gộp (BLOCK). Chỉ còn bản chép rời / hình của bộ triển khai → không:
        /// đó là hình chép, bản gốc người dùng đã xóa.
        /// </summary>
        public static bool Stands(Transaction tr, Database db, ObjectId blockId, GroupBlockData data)
        {
            if (data.Editing)
            {
                return true;
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            return !GroupBlockSpaces.SourceReference(tr, db, record, data).IsNull || References(tr, record).Any(r => !((BlockTableRecord)tr.GetObject(r.OwnerId, OpenMode.ForRead)).IsLayout);
        }

        /// <summary>
        /// Trong phạm vi vừa sửa có bản chèn GỐC của khối <paramref name="group"/> bị xóa, hoặc vừa OOPS về: mọi món trong khối thôi / lại là mô hình dù không món nào bị đụng tới → bảng thống kê
        /// phải đếm lại.
        /// </summary>
        public static bool CameOrWent(Transaction tr, Database db, ICollection<long> scope, string group)
        {
            foreach (long handle in scope)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && (id.IsErased || EditSync.WasRestored(db, handle)) && tr.GetObject(id, OpenMode.ForRead, true) is BlockReference reference
                    && !reference.BlockTableRecord.IsNull && !reference.BlockTableRecord.IsErased && GroupBlockSpaces.Read(tr, reference.BlockTableRecord) is GroupBlockData data
                    && data.SourceHandle == handle && string.Equals(data.Group, group, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Bản chèn thay bản gốc đã mất (MIRROR bỏ gốc, cắt rồi dán, xóa gốc rồi dời bản chép): bản ở Model người dùng vừa sửa (<paramref name="scope"/>; null = cả bản vẽ, chỉ nhận khi còn đúng
        /// một bản). Không có → Null.
        /// </summary>
        public static ObjectId Heir(Transaction tr, Database db, BlockTableRecord record, ICollection<long>? scope)
        {
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            List<ObjectId> found = References(tr, record).Where(r => r.OwnerId == modelId && (scope is null || scope.Contains(r.Handle.Value))).Select(r => r.ObjectId)
                .OrderBy(id => id.Handle.Value).ToList();
            return found.Count == 0 || (scope is null && found.Count > 1) ? ObjectId.Null : found[0];
        }

        /// <summary>
        /// Nội dung khối vừa được biến đổi theo tư thế của bản chèn gốc (<paramref name="place"/>): điểm gốc đi theo, bản chèn gốc về tư thế thẳng → màn hình y nguyên. Bản người dùng chép ở chỗ
        /// khác được xoay / lật / phóng bù → cũng đứng yên (AGENTS mục 31: sửa cái nào chỉ đổi cái đó).
        /// </summary>
        public static void Rebase(Transaction tr, ObjectId blockId, GroupBlockData data, BlockReference source, Matrix3d place)
        {
            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            List<ObjectId> others = References(tr, record).Select(r => r.ObjectId).Where(id => id != source.ObjectId).ToList();
            Point3d before = record.Origin, after = before.TransformBy(place);
            record.Origin = after;
            source.Normal = Vector3d.ZAxis;
            source.Position = new Point3d(after.X, after.Y, source.Position.Z);
            source.Rotation = 0;
            source.ScaleFactors = new Scale3d(1);
            Matrix3d back = Matrix3d.Displacement(after - before) * place.Inverse(); // phần xoay / lật / phóng phải bù; chỉ dời → không có gì để bù
            if (!back.IsEqualTo(Matrix3d.Identity, new Tolerance(1e-9, 1e-6)))
            {
                foreach (ObjectId id in others)
                {
                    try
                    {
                        var other = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        Matrix3d now = other.BlockTransform;
                        other.TransformBy(now * back * now.Inverse());
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Bản chép đã bị kéo méo (hai tỷ lệ khác nhau): AutoCAD không cho xoay bù — để nguyên bản chèn.
                    }
                }
            }

            data.OriginX = after.X;
            data.OriginY = after.Y;
            data.SourceHandle = source.Handle.Value;
            GroupBlockSpaces.Write(tr, blockId, data);
            GroupBlockSpaces.RefreshReferences(tr, blockId);
        }

        /// <summary>
        /// Khối tầng bị EXPLODE — bản chèn gốc mất, bản chép của nội dung nằm ở Model: món ở Model là hàng thật, định nghĩa cũ thành block thường của AutoCAD (hình giữ nguyên, chèn lại lúc nào
        /// cũng được). Không làm vậy thì món ở Model bị coi là bản chép nằm đè lên nội dung trong khối.
        /// </summary>
        /// <param name="scope">Đối tượng vừa sửa; null = cả Model.</param>
        public static List<ExplodedGroup> ReleaseExploded(Transaction tr, Database db, ICollection<long>? scope)
        {
            Dictionary<ObjectId, ExplodedGroup> exploded = Exploded(tr, db, scope);
            foreach (KeyValuePair<ObjectId, ExplodedGroup> group in exploded)
            {
                var record = (BlockTableRecord)tr.GetObject(group.Key, OpenMode.ForWrite);
                if (group.Value.Data.Group != GroupBlockGroups.Grid) // trục, bóng: bộ đồng bộ trục tự nhận bản thay
                {
                    Adopt(tr, db, record, group.Value.Moved);
                }

                foreach (ObjectId id in record.Cast<ObjectId>().Where(i => !i.IsErased).ToList())
                {
                    DBObject item = tr.GetObject(id, OpenMode.ForWrite, false, true); // cả khi layer đang khóa
                    EnvelopeStore.StripData(tr, item);
                    EnvelopeStore.StripMarks(item);
                }

                GroupBlockSpaces.Forget(tr, record);
            }

            return exploded.Values.ToList();
        }

        /// <summary>
        /// Món AutoCAD vừa chép ra Model CHÍNH LÀ món trong khối: mọi handle nó ghi (chính nó, tường ↔ cửa, nét ↔ hatch) đổi sang món ở Model. Nổ cùng lúc bản gốc lẫn bản chép của khối: món nằm
        /// đúng chỗ trong khối là chính nó, món kia thành bản COPY của món đó.
        /// </summary>
        private static void Adopt(Transaction tr, Database db, BlockTableRecord record, HandleMap moved)
        {
            var pieces = new List<(Entity Piece, Entity Source)>();
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity piece && HandleLinks.SelfOf(tr, piece) is long self && self != 0 && self != id.Handle.Value
                    && db.TryGetObjectId(new Handle(self), out ObjectId source) && !source.IsErased && tr.GetObject(source, OpenMode.ForRead) is Entity inside
                    && inside.OwnerId == record.ObjectId)
                {
                    pieces.Add((piece, inside));
                }
            }

            foreach (IGrouping<ObjectId, (Entity Piece, Entity Source)> same in pieces.GroupBy(p => p.Source.ObjectId))
            {
                moved.Add(same.Key.Handle.Value, same.OrderBy(p => Apart(p.Piece, p.Source)).First().Piece.Handle.Value);
            }

            foreach ((Entity piece, _) in pieces)
            {
                HandleLinks.Follow(tr, piece, moved);
            }
        }

        /// <summary>Hai món cách nhau bao xa (góc dưới trái khung bao); món không có khung bao → xa nhất.</summary>
        private static double Apart(Entity a, Entity b)
        {
            try
            {
                return a.GeometricExtents.MinPoint.DistanceTo(b.GeometricExtents.MinPoint);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return double.MaxValue;
            }
        }

        /// <summary>Trong phạm vi có món tách ra từ một khối tầng vừa bị EXPLODE (chỉ đọc).</summary>
        public static bool AnyExploded(Transaction tr, Database db, ICollection<long>? scope) => Exploded(tr, db, scope).Count > 0;

        private static Dictionary<ObjectId, ExplodedGroup> Exploded(Transaction tr, Database db, ICollection<long>? scope)
        {
            Dictionary<ObjectId, GroupBlockData> lost = GroupBlockSpaces.Definitions(tr, db).Where(d => !d.Data.Editing && !PartnerBlockRules.IsPartner(d.Data)
                && GroupBlockSpaces.SourceReference(tr, db, (BlockTableRecord)tr.GetObject(d.Id, OpenMode.ForRead), d.Data).IsNull).ToDictionary(d => d.Id, d => d.Data);
            var exploded = new Dictionary<ObjectId, ExplodedGroup>();
            if (lost.Count == 0)
            {
                return exploded;
            }

            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            IEnumerable<ObjectId> edited = scope is null ? ((BlockTableRecord)tr.GetObject(modelId, OpenMode.ForRead)).Cast<ObjectId>()
                : scope.Select(h => db.TryGetObjectId(new Handle(h), out ObjectId id) ? id : ObjectId.Null);
            foreach (ObjectId id in edited.Where(i => !i.IsNull && !i.IsErased).ToList())
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Entity piece && piece.OwnerId == modelId && Fingerprints.Read(tr, piece) is BimFingerprint stamp && stamp.Handle != id.Handle.Value
                    && db.TryGetObjectId(new Handle(stamp.Handle), out ObjectId original) && !original.IsErased && tr.GetObject(original, OpenMode.ForRead) is Entity inside
                    && lost.TryGetValue(inside.OwnerId, out GroupBlockData? data))
                {
                    if (!exploded.TryGetValue(inside.OwnerId, out ExplodedGroup? group))
                    {
                        exploded[inside.OwnerId] = group = new ExplodedGroup(data);
                    }

                    group.Moved.Add(stamp.Handle, id.Handle.Value);
                }
            }

            return exploded;
        }

        /// <summary>Bản chèn còn sống của người dùng: ở Model, ở layout, trong block người dùng tự gộp. Hình tool chép (bộ triển khai: thẻ TPA_REPR; trích đoạn, kịch bản: block vô danh) không tính.</summary>
        private static IEnumerable<BlockReference> References(Transaction tr, BlockTableRecord record)
        {
            foreach (ObjectId id in record.GetBlockReferenceIds(true, false))
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && !reference.OwnerId.IsErased && !Fingerprints.IsDeployRepresentation(reference)
                    && !((BlockTableRecord)tr.GetObject(reference.OwnerId, OpenMode.ForRead)).IsAnonymous)
                {
                    yield return reference;
                }
            }
        }
    }
}
