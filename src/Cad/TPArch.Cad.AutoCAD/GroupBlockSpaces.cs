using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Block nhóm (ADR-0022, spec room-deploy "Workflow v3"): mặt bằng gốc của tầng = 3 block có tên (Tường / Hệ trục / Vật dụng). Định nghĩa giữ TOẠ ĐỘ THẬT
    /// (điểm gốc block = gốc 1-A, bản chèn gốc ở Model đặt đúng điểm đó) → đối tượng trong định nghĩa đọc thẳng như đối tượng ở Model. Lớp đọc chung: mọi bộ đọc mô hình
    /// dùng <see cref="IsModelSpace"/> / <see cref="ModelEntities"/> / <see cref="SpaceEntities"/> thay cho "chỉ Model / layout".
    /// </summary>
    public static class GroupBlockSpaces
    {
        /// <summary>Kết quả đọc theo giao dịch (bộ đọc gọi cho từng đối tượng — không mở dictionary / giải JSON lặp lại). Pack / Unpack xóa.</summary>
        private static readonly ConditionalWeakTable<Transaction, Cache> Caches = new ConditionalWeakTable<Transaction, Cache>();

        /// <summary>Dữ liệu block nhóm của định nghĩa <paramref name="blockId"/>; không phải block nhóm (kể cả block của xref, dữ liệu hỏng) → null.</summary>
        public static GroupBlockData? Read(Transaction tr, ObjectId blockId)
        {
            if (blockId.IsNull || blockId.IsErased)
            {
                return null;
            }

            Cache cache = Caches.GetValue(tr, _ => new Cache());
            if (cache.Data.TryGetValue(blockId, out GroupBlockData? known))
            {
                return known;
            }

            GroupBlockData? data = null;
            if (tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord block && !block.ExtensionDictionary.IsNull && !block.IsLayout
                && !block.IsFromExternalReference && !block.IsDependent)
            {
                try
                {
                    DataEnvelope? envelope = EnvelopeStore.ReadKey(tr, block, GroupBlockStorage.Key);
                    data = GroupBlockStorage.IsGroupBlock(envelope) ? GroupBlockStorage.Serializer.Unwrap(envelope!) : null;
                }
                catch (System.Exception)
                {
                    data = null; // hỏng / bản mới hơn: coi như block thường
                }
            }

            cache.Data[blockId] = data;
            return data;
        }

        public static bool IsGroup(Transaction tr, ObjectId blockId) => Read(tr, blockId) != null;

        /// <summary>Không gian chứa đối tượng mô hình: layout (Model / Paper) hoặc định nghĩa block nhóm.</summary>
        public static bool IsModelSpace(Transaction tr, ObjectId spaceId) =>
            !spaceId.IsNull && !spaceId.IsErased && tr.GetObject(spaceId, OpenMode.ForRead) is BlockTableRecord space && (space.IsLayout || IsGroup(tr, spaceId));

        /// <summary>Mọi định nghĩa block nhóm của bản vẽ (đọc một lần mỗi giao dịch).</summary>
        public static List<(ObjectId Id, GroupBlockData Data)> Definitions(Transaction tr, Database db)
        {
            Cache cache = Caches.GetValue(tr, _ => new Cache());
            if (cache.Definitions != null)
            {
                return cache.Definitions;
            }

            var result = new List<(ObjectId, GroupBlockData)>();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId id in table)
            {
                if (Read(tr, id) is GroupBlockData data)
                {
                    result.Add((id, data));
                }
            }

            cache.Definitions = result;
            return result;
        }

        /// <summary>Đối tượng ở Model + trong mọi định nghĩa block nhóm (thứ tự: Model trước).</summary>
        public static IEnumerable<ObjectId> ModelEntities(Transaction tr, Database db) =>
            SpaceEntities(tr, db, SymbolUtilityServices.GetBlockModelSpaceId(db));

        /// <summary>
        /// Đối tượng của không gian <paramref name="spaceId"/>; là Model → thêm đối tượng trong mọi block nhóm (mặt bằng gốc đã đóng block vẫn đọc được). Dùng cho
        /// bộ đọc "mọi … trong không gian hiện tại".
        /// </summary>
        public static IEnumerable<ObjectId> SpaceEntities(Transaction tr, Database db, ObjectId spaceId)
        {
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead))
            {
                yield return id;
            }

            if (spaceId != SymbolUtilityServices.GetBlockModelSpaceId(db))
            {
                yield break;
            }

            foreach ((ObjectId blockId, GroupBlockData _) in Definitions(tr, db))
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead))
                {
                    yield return id;
                }
            }
        }

        /// <summary>
        /// Đóng các đối tượng <paramref name="ids"/> (đang ở Model) vào block nhóm <paramref name="name"/>: chưa có → tạo định nghĩa (điểm gốc = gốc dữ liệu); thiếu bản chèn gốc
        /// ở Model → chèn tại đúng điểm gốc. Chuyển bằng <c>AssumeOwnershipOf</c> — GIỮ handle; giữ thứ tự vẽ (hatch dưới nét); layer khóa mở tạm rồi khóa lại. Trả id định nghĩa.
        /// </summary>
        public static ObjectId Pack(Transaction tr, Database db, string name, GroupBlockData data, ObjectIdCollection ids, ObjectId layerId)
        {
            Caches.Remove(tr);
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            ObjectId blockId;
            if (table.Has(name))
            {
                blockId = table[name];
            }
            else
            {
                table.UpgradeOpen();
                var block = new BlockTableRecord
                {
                    Name = name,
                    Origin = new Point3d(data.OriginX, data.OriginY, 0),
                    Comments = "TP-Arch: block nhóm (" + data.Group + ") — sửa bằng REFEDIT / BEDIT, mọi trích đoạn đổi theo.",
                };
                blockId = table.Add(block);
                tr.AddNewlyCreatedDBObject(block, true);
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            EnvelopeStore.WriteKey(tr, record, GroupBlockStorage.Key, GroupBlockStorage.Serializer.Wrap(data));
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            if (ids.Count > 0)
            {
                ObjectIdCollection ordered = InDrawOrder(tr, modelId, ids);
                Move(tr, record, ordered);
                Reorder(tr, record, ordered, toBottom: false);
            }

            if (!HasModelReference(tr, record, modelId))
            {
                var reference = new BlockReference(record.Origin, blockId);
                reference.SetDatabaseDefaults(db);
                if (!layerId.IsNull)
                {
                    reference.LayerId = layerId;
                }

                var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForWrite);
                model.AppendEntity(reference);
                tr.AddNewlyCreatedDBObject(reference, true);
            }

            Caches.Remove(tr);
            RefreshReferences(tr, blockId);
            return blockId;
        }

        /// <summary>Trả mọi đối tượng của block nhóm về Model (giữ handle, xuống dưới cùng thứ tự vẽ — chú thích vẫn nằm trên), xóa mọi bản chèn + định nghĩa.</summary>
        public static int Unpack(Transaction tr, Database db, ObjectId blockId)
        {
            Caches.Remove(tr);
            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            ObjectIdCollection ids = InDrawOrder(tr, blockId, new ObjectIdCollection(record.Cast<ObjectId>().Where(i => !i.IsErased).ToArray()));
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            if (ids.Count > 0)
            {
                var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForWrite);
                Move(tr, model, ids);
                Reorder(tr, model, ids, toBottom: true);
            }

            foreach (ObjectId referenceId in record.GetBlockReferenceIds(true, false))
            {
                if (!referenceId.IsErased)
                {
                    tr.GetObject(referenceId, OpenMode.ForWrite, false, true).Erase(); // cả bản chèn trên layer khóa (bản chép trong trích đoạn / kịch bản)
                }
            }

            record.Erase();
            Caches.Remove(tr);
            return ids.Count;
        }

        /// <summary>Bản chèn của block nhóm vẽ lại ngay (nội dung định nghĩa vừa đổi trong lệnh tool — không chờ REGEN).</summary>
        public static void RefreshReferences(Transaction tr, ObjectId blockId)
        {
            if (!(tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord record))
            {
                return;
            }

            foreach (ObjectId referenceId in record.GetBlockReferenceIds(true, false))
            {
                if (!referenceId.IsErased && tr.GetObject(referenceId, OpenMode.ForWrite, false, true) is BlockReference reference)
                {
                    reference.RecordGraphicsModified(true);
                }
            }
        }

        /// <summary>Mọi block nhóm vẽ lại (cuối ⟳ / Vẽ lại tường).</summary>
        public static void RefreshAll(Transaction tr, Database db)
        {
            foreach ((ObjectId id, GroupBlockData _) in Definitions(tr, db))
            {
                RefreshReferences(tr, id);
            }
        }

        private static bool HasModelReference(Transaction tr, BlockTableRecord record, ObjectId modelId) =>
            record.GetBlockReferenceIds(true, false).Cast<ObjectId>()
                .Any(id => !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && reference.OwnerId == modelId);

        /// <summary>Chuyển chủ (giữ handle); đối tượng trên layer khóa → mở khóa tạm, khóa lại sau.</summary>
        private static void Move(Transaction tr, BlockTableRecord target, ObjectIdCollection ids)
        {
            var locked = new List<LayerTableRecord>();
            foreach (ObjectId id in ids)
            {
                if (tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && tr.GetObject(entity.LayerId, OpenMode.ForRead) is LayerTableRecord layer
                    && layer.IsLocked && !locked.Contains(layer))
                {
                    layer.UpgradeOpen();
                    layer.IsLocked = false;
                    locked.Add(layer);
                }
            }

            try
            {
                target.AssumeOwnershipOf(ids);
            }
            finally
            {
                foreach (LayerTableRecord layer in locked)
                {
                    layer.IsLocked = true;
                }
            }
        }

        /// <summary>Sắp <paramref name="ids"/> theo thứ tự vẽ ở không gian nguồn (dưới → trên).</summary>
        private static ObjectIdCollection InDrawOrder(Transaction tr, ObjectId spaceId, ObjectIdCollection ids)
        {
            try
            {
                var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
                var order = (DrawOrderTable)tr.GetObject(space.DrawOrderTableId, OpenMode.ForRead);
                var rank = new Dictionary<ObjectId, int>();
                int i = 0;
                foreach (ObjectId id in order.GetFullDrawOrder(0))
                {
                    rank[id] = i++;
                }

                return new ObjectIdCollection(ids.Cast<ObjectId>().OrderBy(id => rank.TryGetValue(id, out int r) ? r : int.MaxValue).ToArray());
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return ids;
            }
        }

        /// <summary>Thứ tự vẽ ở không gian đích = thứ tự cũ; <paramref name="toBottom"/> → cả nhóm xuống dưới cùng.</summary>
        private static void Reorder(Transaction tr, BlockTableRecord space, ObjectIdCollection ids, bool toBottom)
        {
            try
            {
                var order = (DrawOrderTable)tr.GetObject(space.DrawOrderTableId, OpenMode.ForWrite);
                if (toBottom)
                {
                    order.MoveToBottom(ids);
                }
                else
                {
                    order.MoveToTop(ids); // theo thứ tự trong danh sách = thứ tự vẽ cũ
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không sắp được thứ tự vẽ: hình vẫn đúng, chỉ có thể hatch đè nét tới lần vẽ lại sau.
            }
        }

        private sealed class Cache
        {
            public Dictionary<ObjectId, GroupBlockData?> Data { get; } = new Dictionary<ObjectId, GroupBlockData?>();

            public List<(ObjectId Id, GroupBlockData Data)>? Definitions { get; set; }
        }
    }
}
