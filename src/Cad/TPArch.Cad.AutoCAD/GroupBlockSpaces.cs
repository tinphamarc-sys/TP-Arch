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

        /// <summary>
        /// Dữ liệu block nhóm MẶT BẰNG (chứa mô hình) của định nghĩa <paramref name="blockId"/>; không phải block nhóm (kể cả block của xref, dữ liệu hỏng) hoặc là block mặt cắt
        /// phòng (B5 — hình vẽ, không phải mô hình: <see cref="ReadAny"/>) → null.
        /// </summary>
        public static GroupBlockData? Read(Transaction tr, ObjectId blockId) => ReadAny(tr, blockId) is GroupBlockData data && !data.IsSection ? data : null;

        /// <summary>Block nhóm của tool bất kể loại (mặt bằng tầng / mặt cắt phòng) — để loại khỏi danh sách block người dùng chọn.</summary>
        public static bool IsAnyGroup(Transaction tr, ObjectId blockId) => ReadAny(tr, blockId) != null;

        /// <summary>
        /// Đổi Mã dự án (người dùng 27/11: tự đổi tên hết) → mọi block nhóm (mặt bằng tầng + mặt cắt phòng) thay đoạn mã cũ trong tên bằng mã mới (Core
        /// <c>GroupBlockNames.RenameCode</c>). Block đang mở sửa (REFEDIT, có bản chụp) / tên mới đã có block khác → giữ tên. Trả số block đã đổi.
        /// </summary>
        public static int RenameCode(Transaction tr, Database db, string oldCode, string newCode)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var plan = new List<(ObjectId Id, string Name)>();
            foreach (ObjectId id in table)
            {
                if (id.IsErased || !(ReadAny(tr, id) is GroupBlockData data) || data.Editing || PartnerBlockRules.IsPartner(data))
                {
                    continue; // block đối tác (V7c) giữ tên của đối tác
                }

                var record = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (TPArch.Core.Project.GroupBlockNames.RenameCode(record.Name, oldCode, newCode) is string target)
                {
                    plan.Add((id, target));
                }
            }

            int renamed = 0;
            foreach ((ObjectId id, string target) in plan)
            {
                if (table.Has(target) && !table[target].IsErased)
                {
                    continue;
                }

                ((BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite)).Name = target;
                renamed++;
            }

            return renamed;
        }

        /// <summary>Mọi block mặt cắt phòng (B5) của bản vẽ.</summary>
        public static List<(ObjectId Id, GroupBlockData Data)> SectionDefinitions(Transaction tr, Database db)
        {
            var result = new List<(ObjectId, GroupBlockData)>();
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (ReadAny(tr, id) is GroupBlockData data && data.IsSection)
                {
                    result.Add((id, data));
                }
            }

            return result;
        }

        /// <summary>Dữ liệu block nhóm mọi loại (đọc một lần mỗi giao dịch); không phải → null.</summary>
        public static GroupBlockData? ReadAny(Transaction tr, ObjectId blockId)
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

        /// <summary>Ghi lại dữ liệu block nhóm (mọi loại) + bỏ nhớ của giao dịch.</summary>
        public static void Write(Transaction tr, ObjectId blockId, GroupBlockData data)
        {
            Caches.Remove(tr);
            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            EnvelopeStore.WriteKey(tr, record, GroupBlockStorage.Key, GroupBlockStorage.Serializer.Wrap(data));
        }

        /// <summary>Định nghĩa thôi là block nhóm (người dùng EXPLODE khối — <see cref="GroupBlockInserts.ReleaseExploded"/>): bỏ dữ liệu + ghi chú của tool, thành block thường.</summary>
        internal static void Forget(Transaction tr, BlockTableRecord record)
        {
            EnvelopeStore.StripData(tr, record);
            record.Comments = string.Empty;
            Caches.Remove(tr);
        }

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

        /// <summary>
        /// Các block nhóm còn trên bản vẽ (<see cref="GroupBlockInserts.Stands"/>) — nội dung của chúng là mô hình. Người dùng đã xóa bản chèn gốc → định nghĩa còn đó cho OOPS / INSERT, nhưng
        /// tường, trục bên trong không còn được tính (AGENTS mục 29: thứ thấy trên màn hình là đúng).
        /// </summary>
        public static List<(ObjectId Id, GroupBlockData Data)> Standing(Transaction tr, Database db)
        {
            List<(ObjectId Id, GroupBlockData Data)> all = Definitions(tr, db);
            Cache cache = Caches.GetValue(tr, _ => new Cache());
            return cache.Standing ??= all.Where(d => GroupBlockInserts.Stands(tr, db, d.Id, d.Data)).ToList();
        }

        /// <summary>
        /// Không gian có đối tượng mô hình đang thấy: layout (Model / Paper), hoặc định nghĩa khối tầng còn trên bản vẽ (<see cref="Standing"/>). Khối người dùng đã xóa bản chèn → false: tường, cửa trong
        /// đó không đếm, không vẽ lại, để nguyên chờ OOPS.
        /// </summary>
        public static bool IsLive(Transaction tr, Database db, BlockTableRecord space) => space.IsLayout || (IsGroup(tr, space.ObjectId) && Standing(tr, db).Any(d => d.Id == space.ObjectId));

        /// <summary>Đối tượng ở Model + trong mọi block nhóm còn trên bản vẽ (thứ tự: Model trước).</summary>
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

            foreach ((ObjectId blockId, GroupBlockData _) in Standing(tr, db))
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
            // Đơn vị block = đơn vị bản vẽ (mặc định của định nghĩa mới là inch → đối tác INSERT tay bị phóng 25,4 lần — thấy khi thử 12/11).
            if (record.Units != db.Insunits)
            {
                record.Units = db.Insunits;
            }

            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            if (ids.Count > 0)
            {
                ObjectIdCollection ordered = InDrawOrder(tr, modelId, ids);
                Move(tr, record, ordered);
                Reorder(tr, record, ordered, toBottom: false);
            }

            ObjectId source = SourceReference(tr, db, record, data);
            if (source.IsNull)
            {
                var reference = new BlockReference(record.Origin, blockId);
                reference.SetDatabaseDefaults(db);
                if (!layerId.IsNull)
                {
                    reference.LayerId = layerId;
                }

                var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForWrite);
                source = model.AppendEntity(reference);
                tr.AddNewlyCreatedDBObject(reference, true);
            }

            data.SourceHandle = source.Handle.Value;
            MarkSource(tr, source);
            EnvelopeStore.WriteKey(tr, record, GroupBlockStorage.Key, GroupBlockStorage.Serializer.Wrap(data));
            Caches.Remove(tr);
            RefreshReferences(tr, blockId);
            return blockId;
        }

        /// <summary>
        /// Trả các đối tượng <paramref name="ids"/> (đang ở Model) về định nghĩa block nhóm <paramref name="blockId"/> — giữ handle + thứ tự vẽ; KHÔNG đổi tên / đơn vị /
        /// điểm gốc / dữ liệu block (block đối tác V7c: <see cref="PartnerBlockSpaces.Close"/>; block tầng dùng <see cref="Pack"/>).
        /// </summary>
        public static void Return(Transaction tr, Database db, ObjectId blockId, ObjectIdCollection ids)
        {
            Caches.Remove(tr);
            if (ids.Count == 0)
            {
                return;
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            ObjectIdCollection ordered = InDrawOrder(tr, SymbolUtilityServices.GetBlockModelSpaceId(db), ids);
            Move(tr, record, ordered);
            Reorder(tr, record, ordered, toBottom: false);
            RefreshReferences(tr, blockId);
        }

        /// <summary>
        /// Bản chèn GỐC có extension dictionary (rỗng) → bộ theo dõi sửa (<c>EditSync</c>, chỉ ghi block có dictionary) nhận MOVE / ROTATE bản chèn gốc → đồng bộ (block Hệ trục
        /// dời = lưới dời — người dùng 26/11). Bản chèn trích đoạn không cần.
        /// </summary>
        public static void MarkSource(Transaction tr, ObjectId source)
        {
            try
            {
                if (!source.IsNull && !source.IsErased && tr.GetObject(source, OpenMode.ForRead) is BlockReference reference && reference.ExtensionDictionary.IsNull)
                {
                    ((BlockReference)tr.GetObject(source, OpenMode.ForWrite, false, true)).CreateExtensionDictionary(); // cả khi bản chèn ở layer khóa
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không đánh dấu được (bản vẽ chỉ đọc…): MOVE bản chèn gốc chưa đồng bộ tự động — lệnh đồng bộ tay vẫn nhận.
            }
        }

        /// <summary>Trả mọi đối tượng của block nhóm về Model (giữ handle, xuống dưới cùng thứ tự vẽ — chú thích vẫn nằm trên), xóa mọi bản chèn + định nghĩa.</summary>
        public static int Unpack(Transaction tr, Database db, ObjectId blockId)
        {
            Caches.Remove(tr);
            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            ObjectIdCollection ids = InDrawOrder(tr, blockId, Live(record));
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

        /// <summary>Đối tượng còn sống của một không gian (ObjectIdCollection từ mảng rỗng ném lỗi — thêm từng cái).</summary>
        private static ObjectIdCollection Live(BlockTableRecord record)
        {
            var ids = new ObjectIdCollection();
            foreach (ObjectId id in record)
            {
                if (!id.IsErased)
                {
                    ids.Add(id);
                }
            }

            return ids;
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

        /// <summary>
        /// Như <see cref="RefreshReferences"/> cho MỌI block (block nhóm, block người dùng chứa tường / cửa — 14/12 "kéo cửa từ mọi nơi") và đi ngược lên block chứa bản chèn (block lồng,
        /// tới <paramref name="depth"/> lớp) — bản chèn ở Model vẽ lại ngay, không đợi REGEN.
        /// </summary>
        public static void RefreshChain(Transaction tr, ObjectId blockId, int depth = 3)
        {
            if (depth <= 0 || !(tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord record) || record.IsLayout)
            {
                return;
            }

            var owners = new HashSet<ObjectId>();
            foreach (ObjectId referenceId in record.GetBlockReferenceIds(true, false))
            {
                if (!referenceId.IsErased && tr.GetObject(referenceId, OpenMode.ForWrite, false, true) is BlockReference reference)
                {
                    reference.RecordGraphicsModified(true);
                    owners.Add(reference.OwnerId);
                }
            }

            foreach (ObjectId owner in owners)
            {
                RefreshChain(tr, owner, depth - 1);
            }
        }

        /// <summary>Mọi block nhóm vẽ lại (cuối ⟳ / Vẽ lại tường).</summary>
        public static void RefreshAll(Transaction tr, Database db)
        {
            foreach ((ObjectId id, GroupBlockData data) in Definitions(tr, db).ToList())
            {
                RefreshReferences(tr, id);
                if (!data.IsSection && !PartnerBlockRules.IsPartner(data)) // block đối tác: bản chèn của đối tác, không gắn gì thêm
                {
                    MarkSource(tr, SourceReference(tr, db, (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead), data)); // block đóng trước 26/11
                }
            }
        }

        /// <summary>
        /// Bản chèn GỐC (mặt bằng gốc) của block nhóm: handle ghi trong dữ liệu; chưa ghi → bản chèn ở Model đặt tại điểm gốc block. Không có → Null.
        /// </summary>
        public static ObjectId SourceReference(Transaction tr, Database db, BlockTableRecord record, GroupBlockData data)
        {
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            if (data.SourceHandle != 0 && db.TryGetObjectId(new Handle(data.SourceHandle), out ObjectId id) && !id.IsErased
                && tr.GetObject(id, OpenMode.ForRead) is BlockReference stored && stored.OwnerId == modelId && stored.BlockTableRecord == record.ObjectId)
            {
                return id;
            }

            foreach (ObjectId referenceId in record.GetBlockReferenceIds(true, false))
            {
                if (!referenceId.IsErased && tr.GetObject(referenceId, OpenMode.ForRead) is BlockReference reference && reference.OwnerId == modelId
                    && reference.Position.DistanceTo(record.Origin) < 1e-3)
                {
                    return referenceId;
                }
            }

            return ObjectId.Null;
        }

        /// <summary>
        /// Mở block nhóm để sửa bằng tool (B3): chụp nội dung sang block <see cref="GroupBlockData.SnapshotName"/> và cho mọi bản chèn KHÁC bản gốc (trích đoạn) trỏ tạm sang
        /// bản chụp; chuyển nội dung về Model (giữ handle — tool sửa như đối tượng rời); ghi trạng thái đang sửa. Đang sửa rồi → không làm gì. Trả số đối tượng.
        /// </summary>
        public static int Open(Transaction tr, Database db, ObjectId blockId)
        {
            Caches.Remove(tr);
            GroupBlockData? data = Read(tr, blockId);
            if (data is null || data.Editing)
            {
                return 0;
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            ObjectId source = SourceReference(tr, db, record, data);
            ObjectIdCollection ids = InDrawOrder(tr, blockId, Live(record));

            // Bản chụp cho trích đoạn (hình cũ tới khi Lưu).
            string snapshotName = GroupBlockData.SnapshotName(record.Name);
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            ObjectId snapshotId;
            if (table.Has(snapshotName))
            {
                snapshotId = table[snapshotName]; // còn sót (lần trước lỗi / đối tác sửa) → xóa nội dung cũ, chụp lại
                foreach (ObjectId old in (BlockTableRecord)tr.GetObject(snapshotId, OpenMode.ForRead))
                {
                    if (!old.IsErased)
                    {
                        tr.GetObject(old, OpenMode.ForWrite, false, true).Erase();
                    }
                }
            }
            else
            {
                var snapshot = new BlockTableRecord
                {
                    Name = snapshotName, Origin = record.Origin, Units = record.Units, Comments = "TP-Arch: hình tạm của " + record.Name + " trong lúc sửa — tự xóa khi Lưu.",
                };
                snapshotId = table.Add(snapshot);
                tr.AddNewlyCreatedDBObject(snapshot, true);
            }

            if (ids.Count > 0)
            {
                using var mapping = new IdMapping();
                db.DeepCloneObjects(ids, snapshotId, mapping, false);
                var clones = new ObjectIdCollection();
                foreach (ObjectId original in ids)
                {
                    if (mapping.Contains(original) && mapping[original] is IdPair pair && pair.IsCloned && !pair.Value.IsNull)
                    {
                        clones.Add(pair.Value);
                        // Bản chụp chỉ để nhìn: bỏ dữ liệu tool (không bị đọc nhầm thành tường / cửa thứ hai) — giữ dữ liệu AutoCAD (block động, XCLIP).
                        if (tr.GetObject(pair.Value, OpenMode.ForWrite) is Entity clone && !clone.ExtensionDictionary.IsNull)
                        {
                            StripData(tr, clone);
                        }
                    }
                }

                Reorder(tr, (BlockTableRecord)tr.GetObject(snapshotId, OpenMode.ForRead), clones, toBottom: false); // thứ tự vẽ như định nghĩa
            }

            foreach (ObjectId referenceId in record.GetBlockReferenceIds(true, false))
            {
                if (referenceId != source && !referenceId.IsErased && tr.GetObject(referenceId, OpenMode.ForWrite, false, true) is BlockReference other)
                {
                    other.BlockTableRecord = snapshotId;
                }
            }

            if (ids.Count > 0)
            {
                var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                Move(tr, model, ids);
                Reorder(tr, model, ids, toBottom: true);
            }

            data.Editing = true;
            data.Snapshot = snapshotName;
            data.Members = ids.Cast<ObjectId>().Select(i => i.Handle.Value).ToList(); // Lưu gom lại đủ (B3)
            data.SourceHandle = source.IsNull ? data.SourceHandle : source.Handle.Value;
            EnvelopeStore.WriteKey(tr, record, GroupBlockStorage.Key, GroupBlockStorage.Serializer.Wrap(data));
            Caches.Remove(tr);
            RefreshReferences(tr, blockId);
            return ids.Count;
        }

        /// <summary>
        /// Kết thúc sửa (sau khi đối tượng đã đóng lại vào định nghĩa — <see cref="Pack"/>): bản chèn trích đoạn trỏ lại định nghĩa, xóa bản chụp, bỏ trạng thái đang sửa.
        /// </summary>
        public static void Close(Transaction tr, Database db, ObjectId blockId)
        {
            Caches.Remove(tr);
            GroupBlockData? data = Read(tr, blockId);
            if (data is null || !data.Editing)
            {
                return;
            }

            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (data.Snapshot.Length > 0 && table.Has(data.Snapshot))
            {
                var snapshot = (BlockTableRecord)tr.GetObject(table[data.Snapshot], OpenMode.ForWrite);
                foreach (ObjectId referenceId in snapshot.GetBlockReferenceIds(true, false))
                {
                    if (!referenceId.IsErased && tr.GetObject(referenceId, OpenMode.ForWrite, false, true) is BlockReference view)
                    {
                        view.BlockTableRecord = blockId;
                    }
                }

                snapshot.Erase();
            }

            var record = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            data.Editing = false;
            data.Snapshot = string.Empty;
            EnvelopeStore.WriteKey(tr, record, GroupBlockStorage.Key, GroupBlockStorage.Serializer.Wrap(data));
            Caches.Remove(tr);
            RefreshReferences(tr, blockId);
        }

        /// <summary>
        /// Bỏ dữ liệu tool (mục <c>TPA*</c> trong extension dictionary) của một bản sao chỉ để nhìn; giữ mục của AutoCAD (block động, XCLIP). Dictionary hết mục → gỡ (gỡ khi
        /// còn mục → eContainerNotEmpty).
        /// </summary>
        private static void StripData(Transaction tr, Entity clone) => EnvelopeStore.StripData(tr, clone);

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
            if (ids.Count == 0)
            {
                return ids; // ObjectIdCollection từ mảng rỗng ném lỗi
            }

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
                    order.MoveToTop(ids);
                }

                // MoveToTop / MoveToBottom giữ thứ tự TƯƠNG ĐỐI đang có ở không gian đích — đối tượng vừa chuyển sang chưa có thứ tự nên xếp theo handle (thử 07/12: hatch
                // tường vẽ sau cùng nổi lên trên nét sau một lượt mở → đóng). Đặt lại đúng thứ tự trong danh sách = thứ tự vẽ ở không gian nguồn.
                if (ids.Count > 1)
                {
                    order.SetRelativeDrawOrder(ids);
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

            public List<(ObjectId Id, GroupBlockData Data)>? Standing { get; set; }
        }
    }
}
