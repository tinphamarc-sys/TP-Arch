using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Phần chung của block CÓ TÊN + thuộc tính mà tool vẽ (ADR-0011 I4–I6: cấu kiện, phòng, đồ…): tạo / đặt tên / dọn block, ATTDEF,
    /// AttributeReference, nhận ra bản COPY. Gọi trong transaction của lệnh.
    /// </summary>
    public static class ToolBlocks
    {
        /// <summary>
        /// Block tool tạo trong từng giao dịch: GetBlockReferenceIds KHÔNG thấy tham chiếu tạo trong giao dịch đang mở (kể cả forceValidity; IsNewObject = false) → hàm dọn
        /// coi block mới là mồ côi và xóa (lỗi 09/11: COPY trục báo "chép trục → trục mới" nhưng trục mới biến mất). Dọn bỏ qua block có trong danh sách này.
        /// </summary>
        private static readonly ConditionalWeakTable<Transaction, HashSet<ObjectId>> Created = new ConditionalWeakTable<Transaction, HashSet<ObjectId>>();

        private static bool CreatedIn(Transaction tr, ObjectId id) => Created.TryGetValue(tr, out HashSet<ObjectId>? made) && made.Contains(id);

        /// <summary>Mã dự án dùng trong tên block, đọc một lần mỗi giao dịch (đổi Mã dự án → <see cref="RenameAll"/> đặt lại).</summary>
        private static readonly ConditionalWeakTable<Transaction, CodeSlot> Codes = new ConditionalWeakTable<Transaction, CodeSlot>();

        private sealed class CodeSlot
        {
            public List<string>? Known; // [0] = mã hiện tại, sau đó mã cũ
        }

        private static List<string> KnownCodes(Transaction tr, Database db)
        {
            CodeSlot slot = Codes.GetValue(tr, _ => new CodeSlot());
            if (slot.Known is null)
            {
                slot.Known = ToolBlockNames.KnownCodes(LevelAnnotationScale.Read(tr, db)?.Info);
                ToolBlockNames.Remember(slot.Known); // nhận ra block mang mã hiện tại / mã cũ, không nhận nhầm block người dùng
            }

            return slot.Known;
        }

        /// <summary>
        /// Mã dự án của bản vẽ cho tên block (người dùng 27/11: block tool mang mã ký hiệu dự án thay "TPA" — <see cref="ToolBlockNames"/>): ô Mã dự án / rút từ tên / "DA".
        /// </summary>
        public static string Code(Transaction tr, Database db) => KnownCodes(tr, db)[0];

        /// <summary>Tên gốc <c>TPA_…</c> → tên block trên bản vẽ này (mã dự án). Tên khác giữ nguyên.</summary>
        public static string Real(Transaction tr, Database db, string name) => ToolBlockNames.Apply(name, Code(tr, db));

        /// <summary>Tên block trên bản vẽ (mã bất kỳ) là block tool loại <paramref name="prefix"/> (tiền tố gốc, vd. <c>TPA_TRUC_</c>).</summary>
        public static bool Is(string? name, string prefix) => ToolBlockNames.HasPrefix(name, prefix);

        /// <summary>
        /// Định nghĩa block theo tên gốc <paramref name="name"/>: tên theo mã dự án, chưa có thì tên cũ <c>TPA_…</c> / mã cũ đã biết (bản vẽ chưa ⟳ đổi tên); không có / đã
        /// xóa → <see cref="ObjectId.Null"/>.
        /// </summary>
        public static ObjectId Find(Transaction tr, Database db, string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return ObjectId.Null;
            }

            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (string candidate in new[] { Real(tr, db, name), name })
            {
                if (table.Has(candidate) && !table[candidate].IsErased)
                {
                    return table[candidate];
                }
            }

            string canonical = ToolBlockNames.Canonical(name);
            if (!ToolBlockNames.IsTool(canonical))
            {
                return ObjectId.Null;
            }

            // Mã cũ của dự án (chưa ⟳ sau khi đổi Mã dự án) — chỉ các mã đã lưu, không dò cả bảng block.
            foreach (string code in KnownCodes(tr, db))
            {
                string candidate = ToolBlockNames.Apply(canonical, code);
                if (table.Has(candidate) && !table[candidate].IsErased)
                {
                    return table[candidate];
                }
            }

            if (!string.Equals(canonical, name, StringComparison.OrdinalIgnoreCase) && table.Has(canonical) && !table[canonical].IsErased)
            {
                return table[canonical];
            }

            return ObjectId.Null;
        }

        private static bool Editing()
        {
            try
            {
                object editor = Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("BLOCKEDITOR");
                object refedit = Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("REFEDITNAME");
                return Convert.ToInt32(editor, CultureInfo.InvariantCulture) != 0 || !string.IsNullOrEmpty(refedit as string);
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        /// <summary>Block tool vừa nạp / chép từ file khác (tên TPA_… hoặc mã khác) → đổi tên theo mã dự án của bản vẽ này (tên mới đã có → giữ). Trả id.</summary>
        public static ObjectId Normalize(Transaction tr, Database db, ObjectId blockId)
        {
            if (blockId.IsNull || blockId.IsErased || !(tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord block) || block.IsLayout || block.IsAnonymous)
            {
                return blockId;
            }

            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            if (ToolBlockNames.Renamed(block.Name, Code(tr, db)) is string target && !(table.Has(target) && !table[target].IsErased))
            {
                block.UpgradeOpen();
                block.Name = target;
            }

            return blockId;
        }

        /// <summary>
        /// Đổi tên MỌI block tool sang mã dự án hiện tại (người dùng 27/11: tự đổi hết khi ⟳ / đổi Mã dự án) — cả tên <c>TPA_…</c> cũ lẫn mã cũ. Tên mới đã có block khác
        /// dùng → giữ tên cũ (ghi vào <paramref name="warnings"/>). Trả số block đã đổi. Gọi trong giao dịch ghi.
        /// </summary>
        public static int RenameAll(Transaction tr, Database db, ICollection<string>? warnings = null)
        {
            if (Editing())
            {
                return 0; // đang BEDIT / REFEDIT: không đổi tên block đang mở — ⟳ sau làm
            }

            if (Codes.TryGetValue(tr, out CodeSlot? slot))
            {
                slot.Known = null; // Mã dự án có thể vừa đổi trong giao dịch này
            }

            string code = Code(tr, db);
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var plan = new List<(ObjectId Id, string Name)>();
            foreach (ObjectId id in table)
            {
                if (id.IsErased)
                {
                    continue;
                }

                var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (block.IsLayout || block.IsAnonymous || block.IsFromExternalReference || block.IsDependent)
                {
                    continue;
                }

                if (ToolBlockNames.Renamed(block.Name, code) is string target)
                {
                    plan.Add((id, target));
                }
            }

            int renamed = 0;
            foreach ((ObjectId id, string target) in plan)
            {
                if (table.Has(target) && !table[target].IsErased)
                {
                    warnings?.Add("Không đổi tên block sang " + target + ": tên đã có block khác dùng.");
                    continue;
                }

                var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite);
                block.Name = target;
                renamed++;
            }

            return renamed;
        }

        /// <summary>
        /// Số bản chèn còn sống. BLOCK ĐỘNG: bản chèn đã kéo tay nắm trỏ sang block ẩn danh <c>*U</c> — phải đếm cả các block đó (lỗi 02/12: block động của người dùng bị coi là mồ côi,
        /// xóa định nghĩa → mọi bản chèn thành block thường).
        /// </summary>
        public static int CountLiveReferences(BlockTableRecord block)
        {
            int count = block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(id => !id.IsErased);
            if (count == 0 && block.IsDynamicBlock)
            {
                Transaction? tr = block.Database.TransactionManager.TopTransaction;
                foreach (ObjectId anonymous in block.GetAnonymousBlockIds())
                {
                    if (anonymous.IsErased)
                    {
                        continue;
                    }

                    if (tr is null)
                    {
                        return 1; // không mở đọc được → coi như còn dùng (không bao giờ xóa nhầm)
                    }

                    count += ((BlockTableRecord)tr.GetObject(anonymous, OpenMode.ForRead)).GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(id => !id.IsErased);
                }
            }

            return count;
        }

        /// <summary>Định nghĩa thật của bản chèn (block động → định nghĩa gốc, không phải block ẩn danh <c>*U</c>).</summary>
        public static ObjectId DefinitionOf(BlockReference reference) => reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;

        /// <summary>
        /// Số tham chiếu còn sống đặt THẲNG trong Model / layout (bỏ qua bản chép lồng trong khung trích đoạn / bản vẽ kịch bản — chúng được chép
        /// lại khi vẽ lại khung đó).
        /// </summary>
        public static int CountTopLevelReferences(Transaction tr, BlockTableRecord block) =>
            block.GetBlockReferenceIds(true, false).Cast<ObjectId>()
                .Count(id => !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && !reference.OwnerId.IsNull
                    && tr.GetObject(reference.OwnerId, OpenMode.ForRead) is BlockTableRecord owner && owner.IsLayout);

        /// <summary>Block mới có tên (trùng tên block đang dùng → thêm hậu tố).</summary>
        public static ObjectId Create(Transaction tr, Database db, string name, string comment)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = FreeName(tr, db, name, ObjectId.Null), Origin = Point3d.Origin, Comments = comment };
            ObjectId id = table.Add(block);
            tr.AddNewlyCreatedDBObject(block, true);
            Created.GetOrCreateValue(tr).Add(id);
            return id;
        }

        /// <summary>Tên chưa có block nào dùng: block cùng tên không còn tham chiếu (OOPS cũng không đưa lại được) → xóa; còn thì thêm "_2", "_3"…</summary>
        public static string FreeName(Transaction tr, Database db, string name, ObjectId self)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            name = Real(tr, db, name); // tên gốc TPA_… → mã dự án (27/11)
            string candidate = name;
            for (int i = 2; table.Has(candidate); i++)
            {
                ObjectId existing = table[candidate];
                if (existing == self || existing.IsErased)
                {
                    return candidate;
                }

                var other = (BlockTableRecord)tr.GetObject(existing, OpenMode.ForRead);
                if (Unused(other))
                {
                    other.UpgradeOpen();
                    other.Erase();
                    return candidate;
                }

                candidate = name + "_" + i.ToString(CultureInfo.InvariantCulture);
            }

            return candidate;
        }

        /// <summary>
        /// Block riêng của một đối tượng (dầm, sàn): dùng chung với bản khác / ẩn danh cũ / không đúng tiền tố → block mới; còn lại xóa nội dung,
        /// đổi tên nếu cần. Trả về id block để vẽ vào. <paramref name="ignoreNestedCopies"/>: bản chép lồng trong khung nhìn không tính là "dùng
        /// chung" (ký hiệu: bản chép đổi theo cũng được, khung nhìn chép lại ở ⟳) — tránh mỗi lần vẽ lại lại tách block mới.
        /// </summary>
        public static ObjectId Prepare(Transaction tr, Database db, BlockReference reference, string name, string prefix, string comment,
            bool ignoreNestedCopies = false)
        {
            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            int users = ignoreNestedCopies ? CountTopLevelReferences(tr, block) : CountLiveReferences(block);
            if (users > 1 || block.IsAnonymous || !Is(block.Name, prefix))
            {
                ObjectId oldId = block.ObjectId;
                reference.BlockTableRecord = Create(tr, db, name, comment);
                PurgeUnused(tr, oldId, prefix);
                return reference.BlockTableRecord;
            }

            block.UpgradeOpen();
            foreach (ObjectId id in block)
            {
                tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
            }

            if (!string.Equals(block.Name, Real(tr, db, name), StringComparison.OrdinalIgnoreCase))
            {
                block.Name = FreeName(tr, db, name, block.ObjectId);
            }

            return block.ObjectId;
        }

        /// <summary>
        /// Như <see cref="Prepare"/> nhưng GIỮ nội dung: nét, chữ người dùng thêm hoặc sửa khi mở khối (BEDIT / REFEDIT) còn nguyên (AGENTS mục 29). Đang dùng chung với bản khác (COPY), ẩn danh cũ hoặc không đúng
        /// tiền tố → chép cả nội dung sang block mới; còn lại chỉ đổi tên nếu cần. Nét của tool: bộ vẽ sửa tại chỗ sau khi gọi.
        /// </summary>
        /// <param name="ignoreNestedCopies">Bản chép nằm trong khối khác (trích đoạn, bộ triển khai) không tính là dùng chung.</param>
        /// <param name="keepName">Khối của tool mà người dùng đã đổi tên (RENAME): dùng tiếp, giữ tên họ đặt.</param>
        public static ObjectId Own(Transaction tr, Database db, BlockReference reference, string name, string prefix, string comment, bool ignoreNestedCopies = false,
            bool keepName = false)
        {
            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            bool renamed = keepName && !block.IsAnonymous && !Is(block.Name, prefix) && block.Comments == comment;
            if ((ignoreNestedCopies ? CountTopLevelReferences(tr, block) : CountLiveReferences(block)) > 1 || block.IsAnonymous || (!renamed && !Is(block.Name, prefix)))
            {
                ObjectId oldId = block.ObjectId;
                ObjectId madeId = Create(tr, db, name, comment);
                ((BlockTableRecord)tr.GetObject(madeId, OpenMode.ForWrite)).Origin = block.Origin;
                var parts = new ObjectIdCollection(block.Cast<ObjectId>().Where(id => !id.IsErased).ToArray());
                if (parts.Count > 0)
                {
                    db.DeepCloneObjects(parts, madeId, new IdMapping(), false);
                }

                tr.ForWriting(reference).BlockTableRecord = madeId;
                PurgeUnused(tr, oldId, prefix);
                return madeId;
            }

            string wanted = renamed || string.Equals(block.Name, Real(tr, db, name), StringComparison.OrdinalIgnoreCase) ? block.Name : FreeName(tr, db, name, block.ObjectId);
            if (!string.Equals(block.Name, wanted, StringComparison.OrdinalIgnoreCase))
            {
                tr.ForWriting(block).Name = wanted;
            }

            return block.ObjectId;
        }

        /// <summary>
        /// Khối do tool vẽ: tên có tiền tố, khối ẩn danh của bản vẽ cũ, hoặc người dùng chỉ đổi tên (còn ghi chú của tool). Khối động, khối khác người dùng tự thay vào → false: tool
        /// chỉ thay chữ, không vẽ đè (người dùng 02/12).
        /// </summary>
        public static bool Ours(Transaction tr, BlockReference reference, string prefix, string comment)
        {
            if (reference.IsDynamicBlock)
            {
                return false;
            }

            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            return block.IsAnonymous || Is(block.Name, prefix) || block.Comments == comment;
        }

        /// <summary>Không còn bản chèn nào, và không bản chèn nào vừa xóa còn trở lại được (<see cref="EditSync.MayComeBack"/>).</summary>
        private static bool Unused(BlockTableRecord block) => CountLiveReferences(block) == 0 && !EditSync.MayComeBack(block.ObjectId);

        /// <summary>Block (ẩn danh cũ hoặc có tiền tố của tool) không còn ai dùng → xóa.</summary>
        public static void PurgeUnused(Transaction tr, ObjectId blockId, string prefix)
        {
            if (blockId.IsNull || blockId.IsErased)
            {
                return;
            }

            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            if (!CreatedIn(tr, blockId) && !IsDynamicInstance(block) && (block.IsAnonymous || Is(block.Name, prefix)) && Unused(block))
            {
                block.UpgradeOpen();
                block.Erase();
            }
        }

        /// <summary>Block ẩn danh là trạng thái của một block ĐỘNG (AutoCAD tự quản lý) — tool không xóa.</summary>
        private static bool IsDynamicInstance(BlockTableRecord block)
        {
            if (!block.IsAnonymous)
            {
                return false;
            }

            using (ResultBuffer? data = block.GetXDataForApplication("AcDbBlockRepBTag"))
            {
                return data != null;
            }
        }

        /// <summary>Dọn mọi block có các tiền tố này không còn ai dùng (bản chép trong khung nhìn đã vẽ lại, ERASE của AutoCAD).</summary>
        public static void PurgeOrphans(Transaction tr, Database db, params string[] prefixes)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId id in table)
            {
                if (id.IsErased)
                {
                    continue;
                }

                var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (!CreatedIn(tr, id) && prefixes.Any(p => Is(block.Name, p)) && Unused(block))
                {
                    block.UpgradeOpen();
                    block.Erase();
                }
            }
        }

        /// <summary>Trường đáng đồng bộ giữa vân tay và hiện trạng: dời, xoay, lật, thuộc tính (bỏ qua layer / màu / tên block).</summary>
        public static List<FieldChange> RelevantChanges(BimFingerprint stored, BimFingerprint actual) =>
            ChangeScanner.Diff(stored, actual)
                .Where(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror
                    || f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                .ToList();

        /// <summary>Tham số động khác vân tay (kéo tay nắm block động — ADR-0011 I8c).</summary>
        public static List<FieldChange> DynamicChanges(BimFingerprint stored, BimFingerprint actual) =>
            ChangeScanner.Diff(stored, actual).Where(f => f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase)).ToList();

        /// <summary>
        /// Có sửa chưa đồng bộ (vân tay ≠ hiện trạng, cùng handle) — vd. file đối tác mở thẳng chưa quét. Lệnh vẽ lại hàng loạt không được ghi
        /// đè im lặng những sửa này (ADR-0011 nguyên tắc 4).
        /// </summary>
        public static bool HasPendingEdits(Transaction tr, BlockReference reference)
        {
            if (!(Fingerprints.Read(tr, reference) is BimFingerprint stored))
            {
                return false;
            }

            return stored.Handle == reference.Handle.Value
                && RelevantChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0;
        }

        /// <summary>Như <see cref="AddAttributeDefinitions"/>, chỉ thêm định nghĩa còn thiếu — khối giữ nội dung (<see cref="Own"/>) thì không thành hai bộ.</summary>
        public static void EnsureAttributeDefinitions(Transaction tr, Database db, ObjectId blockId, IEnumerable<(string Tag, string Prompt)> tags, Point3d at)
        {
            var have = new HashSet<string>(((BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead)).Cast<ObjectId>().Where(id => !id.IsErased)
                .Select(id => tr.GetObject(id, OpenMode.ForRead)).OfType<AttributeDefinition>().Select(d => d.Tag), StringComparer.OrdinalIgnoreCase);
            List<(string Tag, string Prompt)> missing = tags.Where(t => !have.Contains(t.Tag)).ToList();
            if (missing.Count > 0)
            {
                AddAttributeDefinitions(tr, db, blockId, missing, at);
            }
        }

        /// <summary>Thuộc tính ẩn (layer 0, khóa vị trí) tại <paramref name="at"/> (toạ độ của block).</summary>
        public static void AddAttributeDefinitions(Transaction tr, Database db, ObjectId blockId, IEnumerable<(string Tag, string Prompt)> tags, Point3d at)
        {
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);
            foreach ((string tag, string prompt) in tags)
            {
                var attribute = new AttributeDefinition
                {
                    Tag = tag,
                    Prompt = prompt,
                    TextString = string.Empty,
                    Height = 50,
                    Invisible = true,
                    LockPositionInBlock = true,
                    Position = at,
                };
                attribute.SetDatabaseDefaults(db);
                attribute.LayerId = db.LayerZero;
                EntityFactory.ReadableText(tr, db, attribute);
                block.AppendEntity(attribute);
                tr.AddNewlyCreatedDBObject(attribute, true);
            }
        }

        /// <summary>
        /// Nét trên layer 0 của khối ký hiệu lấy màu, kiểu nét theo bản chèn: người dùng đổi màu ký hiệu là thấy ngay (AGENTS mục 37). Khối vẽ trước 26/12 để ByLayer, chỉ ăn màu của layer.
        /// Nét người dùng đã cho màu riêng (BEDIT) thì để yên.
        /// </summary>
        /// <param name="texts">Cả chữ (chữ nằm layer khác bản chèn thì thôi).</param>
        public static void FollowInsert(Transaction tr, ObjectId blockId, bool texts)
        {
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
            foreach (ObjectId id in block)
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity && entity.LayerId == block.Database.LayerZero && entity.Color.IsByLayer && !(entity is Wipeout)
                    && (texts || !(entity is AttributeDefinition)))
                {
                    tr.ForWriting(entity).SetByBlock();
                }
            }
        }

        /// <summary>
        /// Chữ người dùng đã dời, xoay, đổi màu, cỡ trên bản chèn (<see cref="AttributeEdits"/>; không có tag nào = còn y như khối). Đọc TRƯỚC khi vẽ lại (đổi định nghĩa / Scale / chỗ), đưa vào
        /// <see cref="SetAttributes"/> để giữ — người dùng 24/11: "tự do move các đối tượng trong khung tên … không được tự phục hồi".
        /// </summary>
        public static AttributeEdits MovedAttributes(Transaction tr, BlockReference reference)
        {
            var result = new AttributeEdits(reference != null && Mirrored(reference));
            if (reference is null)
            {
                return result;
            }

            Dictionary<string, AttributeDefinition> definitions = Definitions(tr, reference);
            Matrix3d place = reference.BlockTransform;
            Dictionary<string, string>? written = Fingerprints.Read(tr, reference)?.Attributes;
            foreach (AttributeReference attribute in LiveAttributes(tr, reference))
            {
                string? before = null;
                written?.TryGetValue(attribute.Tag.ToUpperInvariant(), out before);
                if (definitions.TryGetValue(attribute.Tag, out AttributeDefinition? definition)
                    && AttributeEdit.Read(attribute, definition, place, result.Mirrored, reference.Database, before) is AttributeEdit edit)
                {
                    result[attribute.Tag] = edit;
                }
            }

            return result;
        }

        /// <summary>ATTDEF của khối theo tag (trùng tag → cái đầu).</summary>
        private static Dictionary<string, AttributeDefinition> Definitions(Transaction tr, BlockReference reference)
        {
            var result = new Dictionary<string, AttributeDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead))
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition && !definition.Constant && !result.ContainsKey(definition.Tag))
                {
                    result[definition.Tag] = definition;
                }
            }

            return result;
        }

        /// <summary>
        /// Ẩn / hiện thuộc tính trên bản chèn (AttributeReference.Invisible — chữ vẫn còn, đối tác bật lại bằng Properties): thuộc tính có tên trong <paramref name="managed"/>
        /// → ẩn nếu có trong <paramref name="hidden"/>, ngược lại hiện; thuộc tính khác giữ nguyên. Gọi SAU <see cref="SetAttributes"/>.
        /// </summary>
        public static void SetHidden(Transaction tr, BlockReference reference, IEnumerable<string> managed, IEnumerable<string> hidden)
        {
            var managedSet = new HashSet<string>(managed ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var hiddenSet = new HashSet<string>(hidden ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in reference.AttributeCollection.Cast<ObjectId>().ToList())
            {
                // Mở GHI thẳng (thuộc tính vừa tạo ở SetAttributes đã mở ghi trong cùng giao dịch — UpgradeOpen sẽ báo eWasOpenForWrite; layer khóa vẫn ghi được).
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForWrite, false, true) is AttributeReference attribute) || !managedSet.Contains(attribute.Tag))
                {
                    continue;
                }

                bool invisible = hiddenSet.Contains(attribute.Tag);
                if (attribute.Invisible != invisible)
                {
                    attribute.Invisible = invisible;
                }
            }
        }

        /// <summary>Thuộc tính đang ẩn (Invisible) trên bản chèn, trong số <paramref name="managed"/> — đọc ngược ẩn / hiện người dùng / đối tác đã đổi bằng Properties.</summary>
        public static HashSet<string> HiddenTags(Transaction tr, BlockReference reference, IEnumerable<string> managed)
        {
            var managedSet = new HashSet<string>(managed ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in reference.AttributeCollection.Cast<ObjectId>().ToList())
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is AttributeReference attribute && managedSet.Contains(attribute.Tag)
                    && attribute.Invisible)
                {
                    result.Add(attribute.Tag);
                }
            }

            return result;
        }

        /// <summary>
        /// Thuộc tính CÒN SỐNG của bản chèn (chỉ đọc). <see cref="SetAttributes"/> xóa thuộc tính cũ rồi thêm mới — mã đã xóa VẪN nằm trong <c>AttributeCollection</c> tới khi lưu /
        /// mở lại bản vẽ, mở nó ra là <c>eWasErased</c> (07/12: đổi mẫu ký hiệu trục cos xong, lần sửa kế báo lỗi). Mọi vòng duyệt <c>AttributeCollection</c> phải bỏ mã đã xóa
        /// — dùng hàm này (test <c>AttributeLoopRepoTests</c> chặn vòng duyệt thiếu kiểm).
        /// </summary>
        public static IEnumerable<AttributeReference> LiveAttributes(Transaction tr, BlockReference reference)
        {
            foreach (ObjectId id in reference.AttributeCollection)
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is AttributeReference attribute)
                {
                    yield return attribute;
                }
            }
        }

        /// <summary>Bản chèn đã mang đúng chữ <paramref name="values"/> ở mọi thuộc tính đó (chỉ đọc) — chữ không đổi thì không tạo lại thuộc tính (AGENTS mục 33).</summary>
        public static bool SameAttributes(Transaction tr, BlockReference reference, IReadOnlyDictionary<string, string> values)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AttributeReference attribute in LiveAttributes(tr, reference))
            {
                if (!values.TryGetValue(attribute.Tag, out string? text))
                {
                    continue;
                }

                if (!string.Equals(attribute.TextString, text, StringComparison.Ordinal))
                {
                    return false;
                }

                found.Add(attribute.Tag);
            }

            return found.Count == values.Count;
        }

        /// <summary>
        /// Đổi chữ ngay trên thuộc tính đang có: màu, cỡ, chỗ, góc người dùng đã sửa còn nguyên (AGENTS mục 29). Chữ đã đúng → không mở ghi. Bản chèn thiếu thuộc tính mà định nghĩa của nó có →
        /// dựng lại (<see cref="SetAttributes"/>).
        /// </summary>
        public static void SetTexts(Transaction tr, BlockReference reference, IReadOnlyDictionary<string, string> values)
        {
            var missing = new HashSet<string>(values.Keys, StringComparer.OrdinalIgnoreCase);
            Dictionary<string, AttributeDefinition>? definitions = null;
            foreach (AttributeReference attribute in LiveAttributes(tr, reference))
            {
                if (!values.TryGetValue(attribute.Tag, out string? text))
                {
                    continue;
                }

                missing.Remove(attribute.Tag);
                if (!string.Equals(attribute.TextString, text, StringComparison.Ordinal))
                {
                    AttributeDefinition? definition = null;
                    if (attribute.Justify == AttachmentPoint.BaseLeft)
                    {
                        (definitions ??= Definitions(tr, reference)).TryGetValue(attribute.Tag, out definition);
                    }

                    AttributeEdit.Write(tr.ForWriting(attribute), text, definition, reference.BlockTransform, reference.Database);
                }
            }

            if (missing.Count > 0 && Defines(tr, reference, missing))
            {
                SetAttributes(tr, tr.ForWriting(reference), values, MovedAttributes(tr, reference));
            }
        }

        /// <summary><see cref="SetTexts"/> lúc này không phải sửa gì: chữ đã đúng, thuộc tính thiếu thì khối cũng không khai báo (người dùng tự đổi khối).</summary>
        public static bool HasTexts(Transaction tr, BlockReference reference, IReadOnlyDictionary<string, string> values)
        {
            var missing = new HashSet<string>(values.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (AttributeReference attribute in LiveAttributes(tr, reference))
            {
                if (!values.TryGetValue(attribute.Tag, out string? text))
                {
                    continue;
                }

                if (!string.Equals(attribute.TextString, text, StringComparison.Ordinal))
                {
                    return false;
                }

                missing.Remove(attribute.Tag);
            }

            return missing.Count == 0 || !Defines(tr, reference, missing);
        }

        /// <summary>Khối của bản chèn có khai báo ít nhất một thuộc tính trong <paramref name="tags"/>.</summary>
        private static bool Defines(Transaction tr, BlockReference reference, HashSet<string> tags) =>
            ((BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead)).Cast<ObjectId>()
                .Any(id => !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition && !definition.Constant && tags.Contains(definition.Tag));

        public static bool Mirrored(BlockReference reference) => reference.ScaleFactors.X * reference.ScaleFactors.Y * reference.ScaleFactors.Z < 0;

        /// <summary>
        /// AttributeReference trên block reference: xóa cái cũ, thêm theo ATTDEF của block, giá trị từ <paramref name="values"/>. <paramref name="moved"/> (từ
        /// <see cref="MovedAttributes"/>, đọc trước khi vẽ lại) → chữ đặt ở ATTDEF + phần người dùng đã sửa (đổi tỷ lệ / khổ / ATTDEF vẫn đúng chỗ tương đối).
        /// </summary>
        public static void SetAttributes(Transaction tr, BlockReference reference, IReadOnlyDictionary<string, string> values, AttributeEdits? moved = null)
        {
            // Thuộc tính không do tool quản lý (không có trong values) giữ chữ cũ.
            var old = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in reference.AttributeCollection.Cast<ObjectId>().ToList())
            {
                if (!id.IsErased)
                {
                    var existing = (AttributeReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                    old[existing.Tag] = existing.TextString;
                    existing.Erase();
                }
            }

            bool mirrored = Mirrored(reference);
            Matrix3d place = reference.BlockTransform;
            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            foreach (ObjectId entityId in block)
            {
                if (!(tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition definition) || definition.Constant)
                {
                    continue;
                }

                var attribute = new AttributeReference();
                attribute.SetAttributeFromBlock(definition, place);
                attribute.TextString = values.TryGetValue(definition.Tag, out string? value) ? value
                    : old.TryGetValue(definition.Tag, out string? kept) ? kept : definition.TextString;
                reference.AttributeCollection.AppendAttribute(attribute);
                tr.AddNewlyCreatedDBObject(attribute, true);
                AttributeEdit? edit = null;
                moved?.TryGetValue(definition.Tag, out edit);
                edit?.Dress(attribute);
                AttributeEdit.Place(attribute, definition, place, mirrored, moved?.Mirrored == mirrored ? edit : null, reference.Database);
            }
        }

        /// <summary>
        /// Bản COPY của AutoCAD: vân tay ghi handle khác VÀ bản gốc (handle đó) còn sống, cùng loại dữ liệu → cần mã mới. Gốc không còn (MIRROR
        /// xóa gốc / cắt + dán) → vẫn là đối tượng đó.
        /// </summary>
        public static bool IsCopy(Transaction tr, Database db, BlockReference reference, Func<DBObject, bool> sameKind)
        {
            if (!(Fingerprints.Read(tr, reference) is BimFingerprint stamped) || stamped.Handle == reference.Handle.Value)
            {
                return false;
            }

            return db.TryGetObjectId(new Handle(stamped.Handle), out ObjectId source) && !source.IsErased && sameKind(tr.GetObject(source, OpenMode.ForRead));
        }
    }
}
