using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Block ĐỐI TÁC mở tại chỗ để chuẩn hóa (V7c, spec <c>docs/specs/project/normalize.md</c> mục 4 — người dùng chốt 07/12 "tool tự mở tại chỗ như Mở block tầng"). Dùng lại
    /// hạ tầng block nhóm (<see cref="GroupBlockSpaces"/>, ADR-0022): lần đầu "nhận" block — nội dung định nghĩa dời sang TOẠ ĐỘ THẬT theo bản chèn vừa bấm, điểm gốc định nghĩa
    /// = điểm chèn (mọi bản chèn nhìn y như cũ), ghi dữ liệu block nhóm loại <see cref="GroupBlockGroups.Partner"/> (tên block GIỮ NGUYÊN) → mở như block tầng (nội dung về Model
    /// giữ handle, bản chèn khác hiện bản chụp). Xong → đối tượng cũ còn sống + đối tượng vẽ trong phiên về lại định nghĩa. Tường / cửa tool nằm trong block đọc được như block
    /// nhóm. Mọi hàm chạy trong giao dịch của lệnh (một lệnh = một bước UNDO; Hủy = Ctrl+Z).
    /// </summary>
    public static class PartnerBlockSpaces
    {
        /// <summary>Thông tin bản chèn cho <see cref="PartnerBlockRules.Problem"/>; không phải bản chèn block → null.</summary>
        public static PartnerBlockInsert? Describe(Transaction tr, Database db, ObjectId referenceId)
        {
            if (referenceId.IsNull || referenceId.IsErased || !(tr.GetObject(referenceId, OpenMode.ForRead) is BlockReference reference))
            {
                return null;
            }

            var record = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            Scale3d scale = reference.ScaleFactors;
            var insert = new PartnerBlockInsert
            {
                InModel = reference.OwnerId == SymbolUtilityServices.GetBlockModelSpaceId(db),
                Dynamic = reference.IsDynamicBlock || record.IsDynamicBlock || record.IsAnonymous,
                HasAttributes = record.HasAttributeDefinitions || reference.AttributeCollection.Count > 0,
                ToolObject = Fingerprints.Read(tr, reference) != null || EnvelopeStore.Read(tr, reference) != null,
                Group = GroupBlockSpaces.ReadAny(tr, record.ObjectId),
                Rotation = reference.Rotation,
                ScaleX = scale.X,
                ScaleY = scale.Y,
                ScaleZ = scale.Z,
                Flat = reference.Normal.IsParallelTo(Vector3d.ZAxis) && reference.Normal.DotProduct(Vector3d.ZAxis) > 0,
                Shift = (reference.Position - record.Origin).Length,
            };

            foreach (ObjectId id in record)
            {
                if (id.IsErased)
                {
                    continue;
                }

                insert.Count++;
                if (!insert.HasToolObjects && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                    && ((!entity.ExtensionDictionary.IsNull && Fingerprints.Read(tr, entity) != null) || WallEntities.RegionTag(entity) != null))
                {
                    insert.HasToolObjects = true;
                }
            }

            return insert;
        }

        /// <summary>
        /// Mở tại chỗ block của bản chèn <paramref name="referenceId"/>. Không mở được → <paramref name="problem"/> (bản vẽ không đổi), trả 0. Mở được → số đối tượng đã về
        /// Model, <paramref name="name"/> = tên block.
        /// </summary>
        public static int Open(Transaction tr, Database db, ObjectId referenceId, out string name, out string? problem)
        {
            name = string.Empty;
            PartnerBlockInsert? insert = Describe(tr, db, referenceId);
            if (insert is null)
            {
                problem = "đó không phải block";
                return 0;
            }

            problem = PartnerBlockRules.Problem(insert);
            if (problem != null)
            {
                return 0;
            }

            var reference = (BlockReference)tr.GetObject(referenceId, OpenMode.ForRead);
            ObjectId blockId = reference.BlockTableRecord;
            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            name = record.Name;

            // Nhận block: nội dung sang toạ độ thật theo bản chèn này (chỉ tịnh tiến — bản chèn xoay / phóng đã bị từ chối), điểm gốc = điểm chèn → mọi bản chèn giữ nguyên hình.
            Vector3d shift = reference.Position - record.Origin;
            if (shift.Length > TPArch.Core.Geometry.Tolerance.Length)
            {
                Matrix3d move = Matrix3d.Displacement(shift);
                List<LayerTableRecord> locked = Unlock(tr, record);
                try
                {
                    foreach (ObjectId id in record)
                    {
                        if (!id.IsErased && tr.GetObject(id, OpenMode.ForWrite, false, true) is Entity entity)
                        {
                            entity.TransformBy(move);
                        }
                    }
                }
                finally
                {
                    locked.ForEach(layer => layer.IsLocked = true);
                }

                record.Origin = reference.Position;
            }

            GroupBlockData data = insert.Group ?? new GroupBlockData { Group = GroupBlockGroups.Partner };
            data.Location = record.Name;
            data.OriginX = record.Origin.X;
            data.OriginY = record.Origin.Y;
            data.SourceHandle = reference.Handle.Value;
            data.PartnerEdit = null;
            GroupBlockSpaces.Write(tr, blockId, data);

            int count = GroupBlockSpaces.Open(tr, db, blockId);
            GroupBlockData? open = GroupBlockSpaces.Read(tr, blockId);
            if (open is null || !open.Editing)
            {
                problem = "chưa mở được block";
                return 0;
            }

            // Mốc phiên: đối tượng tạo từ đây trở đi = vẽ trong lúc mở; vùng = khung bao nội dung vừa lấy ra.
            (Vector2 min, Vector2 max) = Extents(tr, db, open.Members) ?? (new Vector2(record.Origin.X, record.Origin.Y), new Vector2(record.Origin.X, record.Origin.Y));
            open.PartnerEdit = PartnerBlockRules.Session(db.Handseed.Value, min, max);
            GroupBlockSpaces.Write(tr, blockId, open);
            return count;
        }

        /// <summary>Mở lại block đối tác ĐÃ chuẩn hóa <paramref name="blockId"/> qua bản chèn gốc của nó (vd. bấm cấu kiện trên hình triển khai).</summary>
        public static int Reopen(Transaction tr, Database db, ObjectId blockId, out string name, out string? problem)
        {
            name = string.Empty;
            GroupBlockData? data = GroupBlockSpaces.Read(tr, blockId);
            if (!PartnerBlockRules.IsPartner(data))
            {
                problem = "đó không phải block đối tác đã chuẩn hóa";
                return 0;
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            name = record.Name;
            ObjectId source = GroupBlockSpaces.SourceReference(tr, db, record, data!);
            if (source.IsNull)
            {
                problem = "không còn bản chèn gốc của block ở Model — INSERT block về chỗ cũ rồi mở lại";
                return 0;
            }

            return Open(tr, db, source, out name, out problem);
        }

        /// <summary>Các block đối tác đang mở tại chỗ của bản vẽ (id định nghĩa + tên).</summary>
        public static List<(ObjectId Id, string Name)> Editing(Transaction tr, Database db) =>
            GroupBlockSpaces.Definitions(tr, db).Where(d => d.Data.Editing && PartnerBlockRules.IsPartner(d.Data))
                .Select(d => (d.Id, ((BlockTableRecord)tr.GetObject(d.Id, OpenMode.ForRead)).Name)).ToList();

        /// <summary>
        /// Xong: đối tượng lấy ra lúc mở còn sống ở Model + đối tượng vẽ trong phiên (<see cref="PartnerBlockRules.Joins"/>) về lại định nghĩa (giữ handle, thứ tự vẽ); bản chèn
        /// khác trỏ lại định nghĩa, bỏ bản chụp. Bản chèn gốc đã bị xóa mà còn nội dung → chèn lại tại điểm gốc. Trả số đối tượng về block; không phải block đang mở → -1.
        /// </summary>
        public static int Close(Transaction tr, Database db, ObjectId blockId)
        {
            GroupBlockData? data = GroupBlockSpaces.Read(tr, blockId);
            if (data is null || !data.Editing || !PartnerBlockRules.IsPartner(data))
            {
                return -1;
            }

            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            var taken = new HashSet<ObjectId>();
            var ids = new ObjectIdCollection();
            foreach (long handle in data.Members)
            {
                if (handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity member
                    && member.OwnerId == modelId && taken.Add(id))
                {
                    ids.Add(id);
                }
            }

            PartnerBlockEdit? edit = data.PartnerEdit;
            if (edit != null)
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForRead))
                {
                    if (id.IsErased || id.Handle.Value < edit.Seed || taken.Contains(id) || !(tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity))
                    {
                        continue;
                    }

                    bool deploy = Fingerprints.IsDeployRepresentation(entity);
                    string? kind = entity.ExtensionDictionary.IsNull ? null : Fingerprints.Read(tr, entity)?.Kind;
                    if (PartnerBlockRules.Joins(edit, id.Handle.Value, Center(entity), kind, WallEntities.RegionTag(entity) != null, deploy) && taken.Add(id))
                    {
                        ids.Add(id);
                    }
                }
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            if (ids.Count > 0 && GroupBlockSpaces.SourceReference(tr, db, record, data).IsNull)
            {
                var reference = new BlockReference(record.Origin, blockId);
                reference.SetDatabaseDefaults(db);
                var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForWrite);
                ObjectId source = model.AppendEntity(reference);
                tr.AddNewlyCreatedDBObject(reference, true);
                data.SourceHandle = source.Handle.Value;
            }

            GroupBlockSpaces.Return(tr, db, blockId, ids);
            data.PartnerEdit = null;
            data.Members = new List<long>();
            GroupBlockSpaces.Write(tr, blockId, data); // còn Editing — Close bên dưới bỏ trạng thái + bản chụp
            GroupBlockSpaces.Close(tr, db, blockId);
            return ids.Count;
        }

        /// <summary>Mở khóa tạm các layer của nội dung block (TransformBy trên layer khóa ném lỗi); nơi gọi khóa lại.</summary>
        internal static List<LayerTableRecord> Unlock(Transaction tr, BlockTableRecord record)
        {
            var locked = new List<LayerTableRecord>();
            var seen = new HashSet<ObjectId>();
            foreach (ObjectId id in record)
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && seen.Add(entity.LayerId)
                    && tr.GetObject(entity.LayerId, OpenMode.ForRead) is LayerTableRecord layer && layer.IsLocked)
                {
                    layer.UpgradeOpen();
                    layer.IsLocked = false;
                    locked.Add(layer);
                }
            }

            return locked;
        }

        private static (Vector2 Min, Vector2 Max)? Extents(Transaction tr, Database db, IEnumerable<long> handles)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (long handle in handles)
            {
                if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity))
                {
                    continue;
                }

                try
                {
                    Extents3d e = entity.GeometricExtents;
                    minX = Math.Min(minX, e.MinPoint.X);
                    minY = Math.Min(minY, e.MinPoint.Y);
                    maxX = Math.Max(maxX, e.MaxPoint.X);
                    maxY = Math.Max(maxY, e.MaxPoint.Y);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Đối tượng không có khung bao (điểm rỗng, tia…): bỏ qua.
                }
            }

            return minX > maxX ? ((Vector2, Vector2)?)null : (new Vector2(minX, minY), new Vector2(maxX, maxY));
        }

        private static Vector2? Center(Entity entity)
        {
            try
            {
                Extents3d e = entity.GeometricExtents;
                return new Vector2((e.MinPoint.X + e.MaxPoint.X) / 2, (e.MinPoint.Y + e.MaxPoint.Y) / 2);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }
    }
}
