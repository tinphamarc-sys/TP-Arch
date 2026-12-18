using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// X5 (spec xref-normalize "Triển khai trên file tổng"): đọc cấu kiện tool (tường, cột, dầm, sàn) nằm trong các XREF đã tải của file tổng — toạ độ đổi theo bản chèn xref
    /// cấp ngoài cùng ở Model, tầng theo tầng đã nhớ của xref (NOD <see cref="XrefNormalize.Key"/>, câu 7). CHỈ ĐỌC (giao dịch mở / đóng trên database của xref), đọc một lần
    /// mỗi giao dịch của file tổng. Xref lồng xref, xref chưa tải / không tìm thấy, bản chèn tỷ lệ khác 1 → bỏ qua.
    /// </summary>
    public static class XrefModels
    {
        private static readonly ConditionalWeakTable<Transaction, List<XrefModel>> Caches = new ConditionalWeakTable<Transaction, List<XrefModel>>();

        private static readonly Autodesk.AutoCAD.Runtime.RXClass ReferenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));

        private static readonly Autodesk.AutoCAD.Runtime.RXClass CurveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));

        /// <summary>Mọi bản chèn xref (đã tải) ở Model của <paramref name="db"/> cùng cấu kiện tool của nó (toạ độ file tổng).</summary>
        public static IReadOnlyList<XrefModel> Read(Transaction tr, Database db)
        {
            if (tr is null || db is null)
            {
                return Array.Empty<XrefModel>();
            }

            if (Caches.TryGetValue(tr, out List<XrefModel>? cached))
            {
                return cached;
            }

            var result = new List<XrefModel>();
            try
            {
                if (HasXref(tr, db))
                {
                    Collect(tr, db, result);
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Xref hỏng / đang tải lại: coi như không có.
            }

            Caches.Add(tr, result);
            return result;
        }

        /// <summary>Bộ nhớ dùng chung của một bản vẽ: số lần bản vẽ đổi (đếm trong sự kiện — chỉ cộng một số, mục 33) + kết quả đọc lần trước.</summary>
        private sealed class SharedEntry
        {
            public int Changes;
            public int Generation = -1;
            public string Stamp = string.Empty;
            public IReadOnlyList<XrefModel> Models = Array.Empty<XrefModel>();
        }

        /// <summary>
        /// Theo CON TRỎ database (11/12: <c>doc.Database</c> trả vỏ .NET mới mỗi lần gọi — khóa theo đối tượng .NET không bao giờ trùng). Database sắp hủy → bỏ mục (con trỏ có thể
        /// được dùng lại cho bản vẽ khác).
        /// </summary>
        private static readonly Dictionary<long, SharedEntry> Shared = new Dictionary<long, SharedEntry>();

        /// <summary>
        /// Như <see cref="Read"/> nhưng NHỚ qua các giao dịch — CHỈ cho việc ĐỌC (bấm chọn / mini panel, xét + dựng nguồn bộ triển khai — không sửa tường / cửa trả về). Đọc lại khi bản vẽ có đối tượng thêm / sửa /
        /// xóa (sự kiện chỉ đếm) hoặc xref tải lại / đổi (database xref khác). Người dùng 11/12: "bấm vào cửa bị khựng lag mới load được minitab" — file 38 bản chèn xref đọc lại
        /// toàn bộ ~0,5 s, hai lần mỗi lần bấm.
        /// </summary>
        public static IReadOnlyList<XrefModel> ReadShared(Transaction tr, Database db)
        {
            if (tr is null || db is null)
            {
                return Array.Empty<XrefModel>();
            }

            long key = db.UnmanagedObject.ToInt64();
            if (!Shared.TryGetValue(key, out SharedEntry? entry))
            {
                entry = new SharedEntry();
                Shared[key] = entry;
                SharedEntry watched = entry;
                db.ObjectAppended += (sender, e) => watched.Changes++;
                db.ObjectModified += (sender, e) => watched.Changes++;
                db.ObjectErased += (sender, e) => watched.Changes++;
                db.DatabaseToBeDestroyed += (sender, e) => Shared.Remove(key);
            }

            string stamp = XrefStamp(tr, db);
            if (entry.Generation == entry.Changes && entry.Stamp == stamp)
            {
                return entry.Models;
            }

            int generation = entry.Changes;
            IReadOnlyList<XrefModel> models = Read(tr, db);
            entry.Models = models;
            entry.Stamp = stamp;
            entry.Generation = generation;
            return models;
        }

        /// <summary>Dấu các xref của bản vẽ: block xref, đã tải chưa, database xref đang dùng (con trỏ — tải lại → database mới).</summary>
        private static string XrefStamp(Transaction tr, Database db)
        {
            var parts = new List<string>();
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record && record.IsFromExternalReference)
                {
                    Database? xdb = null;
                    try
                    {
                        xdb = record.IsResolved ? record.GetXrefDatabase(false) : null;
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        xdb = null;
                    }

                    parts.Add(id.Handle.Value + ":" + record.IsResolved + ":" + (xdb is null ? 0L : xdb.UnmanagedObject.ToInt64()));
                }
            }

            return string.Join("|", parts);
        }

        /// <summary>Tường của mọi xref (toạ độ file tổng).</summary>
        public static IEnumerable<Wall> Walls(Transaction tr, Database db) => Read(tr, db).SelectMany(x => x.Walls);

        /// <summary>Tiền tố tên gốc block bọc xref của bộ triển khai trước 02/12 (lượt 2) — nay mặt bằng là bản chèn xref thật, chỉ còn dọn (<see cref="DropWrapper"/>).</summary>
        public const string WrapperPrefix = "TPA_TK_XREF_";

        /// <summary>Block bọc của bản cũ không còn bản chèn nào → xóa.</summary>
        public static void DropWrapper(Transaction tr, Database db, string xrefName)
        {
            ObjectId id = ToolBlocks.Find(tr, db, WrapperPrefix + xrefName);
            if (!id.IsNull && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord block && ToolBlocks.CountLiveReferences(block) == 0)
            {
                block.UpgradeOpen();
                block.Erase();
            }
        }

        /// <summary>Bản chèn xref là mặt bằng của một bộ triển khai (thẻ nguồn) — không phải mô hình: không đọc tường / cột ở đó.</summary>
        private static bool IsDeployPlan(BlockReference reference)
        {
            using (ResultBuffer? tag = reference.GetXDataForApplication(DeployTag.App))
            {
                return tag != null;
            }
        }

        /// <summary>Bản vẽ có xref đã tải nào không (bảng block — không duyệt Model).</summary>
        public static bool HasXref(Transaction tr, Database db)
        {
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                var record = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (record.IsFromExternalReference && record.IsResolved)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Xref chứa cửa <paramref name="openingId"/> (mã ở file tổng) + cửa đó (bản chép, mã như trong xref); null = không có.</summary>
        public static (XrefModel Model, WallOpening Opening)? FindOpening(IEnumerable<XrefModel> models, string openingId)
        {
            foreach (XrefModel model in models)
            {
                if (model.DoorWalls.SelectMany(w => w.Openings).FirstOrDefault(o => o.Id == openingId) is WallOpening placed)
                {
                    WallOpening opening = placed.Clone();
                    opening.Id = model.RawId(placed.Id);
                    return (model, opening);
                }
            }

            return null;
        }

        /// <summary>Xref chứa cấu kiện (tường / cửa / cột / dầm / sàn) mã <paramref name="id"/> ở file tổng; null = không phải cấu kiện xref.</summary>
        public static XrefModel? FindOwner(IEnumerable<XrefModel> models, string id) =>
            string.IsNullOrEmpty(id) ? null : models.FirstOrDefault(m => m.Walls.Any(w => w.Id == id || w.Openings.Any(o => o.Id == id)) || m.FreeDoors.Any(w => w.Openings.Any(o => o.Id == id)) || m.Solids.Any(g => g.Any(s => s.SourceId == id)));

        /// <summary>
        /// Như <see cref="Read"/> + xref NẰM SÂU: xref trong block (kể cả block lồng block) và xref lồng xref (14/12, người dùng: "tag cửa … không thể quét xuyên qua xref /
        /// block"). Toạ độ đổi qua cả chuỗi bản chèn tới Model; <see cref="XrefModel.ReferenceId"/> = bản chèn ở Model chứa nó (để quét / bấm chọn bản chèn đó nhận cửa bên trong);
        /// mã cấu kiện mang hậu tố theo chuỗi handle (<see cref="XrefModelRules.NestedSuffix"/>) — hai bản chèn của cùng block không trùng mã. Xref chèn thẳng ở Model giữ nguyên
        /// mã như <see cref="Read"/>. Chỉ cho việc cần tìm CỬA (tag cửa, bảng cửa) — bộ triển khai / mặt cắt vẫn dùng <see cref="Read"/> (không đổi hình đã vẽ).
        /// </summary>
        public static IReadOnlyList<XrefModel> ReadDeep(Transaction tr, Database db)
        {
            IReadOnlyList<XrefModel> top = Read(tr, db);
            if (tr is null || db is null)
            {
                return top;
            }

            if (DeepCaches.TryGetValue(tr, out List<XrefModel>? cached))
            {
                return cached;
            }

            var result = new List<XrefModel>(top);
            try
            {
                if (HasXref(tr, db))
                {
                    Collect(tr, db, result, deep: true);
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Xref hỏng / đang tải lại: chỉ xref ở Model.
            }

            DeepCaches.Add(tr, result);
            return result;
        }

        private static readonly ConditionalWeakTable<Transaction, List<XrefModel>> DeepCaches = new ConditionalWeakTable<Transaction, List<XrefModel>>();

        /// <summary>Số cấp block lồng tối đa khi tìm xref nằm sâu (như quét lưới đọc lồng — GridScan).</summary>
        private const int MaxDepth = 8;

        /// <summary>
        /// Mọi chỗ đặt của định nghĩa <paramref name="record"/> tính tới Model: (biến đổi tới Model, bản chèn ở Model, chuỗi handle từ Model xuống). Đi NGƯỢC từ bản chèn lên chủ
        /// của nó (chỉ theo các chuỗi thật sự dẫn tới xref — không duyệt mọi block). Bản chèn ẩn, ở layout, mặt bằng bộ triển khai → bỏ.
        /// </summary>
        private static List<(Matrix3d Transform, ObjectId Top, List<long> Path)> Placements(Transaction tr, Database db, BlockTableRecord record, int depth, Func<Database, BlockTableRecord?> hostOf)
        {
            var found = new List<(Matrix3d, ObjectId, List<long>)>();
            if (depth > MaxDepth)
            {
                return found;
            }

            foreach (ObjectId refId in record.GetBlockReferenceIds(true, false))
            {
                if (!refId.IsErased && tr.GetObject(refId, OpenMode.ForRead) is BlockReference reference)
                {
                    found.AddRange(PlacementsOf(tr, db, reference, depth, hostOf));
                }
            }

            return found;
        }

        /// <summary>
        /// Chỗ đặt (tới Model của <paramref name="db"/>) của MỘT bản chèn, kể cả chính nó trong chuỗi handle. Bản chèn nằm trong DATABASE XREF khác (xref lồng xref: bản chèn
        /// của xref con ở Model của file xref cha) → đi tiếp qua block xref cha của file tổng (<paramref name="hostOf"/>). Ẩn / ở layout / mặt bằng bộ triển khai → không có.
        /// </summary>
        private static List<(Matrix3d Transform, ObjectId Top, List<long> Path)> PlacementsOf(Transaction tr, Database db, BlockReference reference, int depth,
            Func<Database, BlockTableRecord?> hostOf)
        {
            var found = new List<(Matrix3d, ObjectId, List<long>)>();
            if (depth > MaxDepth || !reference.Visible)
            {
                return found;
            }

            Database owned = reference.Database;
            bool foreign = owned != null && owned.UnmanagedObject != db.UnmanagedObject;
            ObjectId ownerModel = foreign ? SymbolUtilityServices.GetBlockModelSpaceId(owned) : SymbolUtilityServices.GetBlockModelSpaceId(db);
            if (reference.OwnerId == ownerModel)
            {
                if (!foreign)
                {
                    if (!IsDeployPlan(reference))
                    {
                        found.Add((reference.BlockTransform, reference.ObjectId, new List<long> { reference.Handle.Value }));
                    }
                }
                else if (hostOf(owned!) is BlockTableRecord host)
                {
                    // Ở Model của file xref cha → theo mọi chỗ đặt của block xref cha trong file tổng.
                    foreach ((Matrix3d up, ObjectId top, List<long> path) in Placements(tr, db, host, depth + 1, hostOf))
                    {
                        found.Add((up * reference.BlockTransform, top, path.Concat(new[] { reference.Handle.Value }).ToList()));
                    }
                }

                return found;
            }

            if (!(tr.GetObject(reference.OwnerId, OpenMode.ForRead) is BlockTableRecord owner) || owner.IsLayout)
            {
                return found; // ở layout / chủ lạ: không phải mô hình
            }

            foreach ((Matrix3d up, ObjectId top, List<long> path) in Placements(tr, db, owner, depth + 1, hostOf))
            {
                found.Add((up * reference.BlockTransform, top, path.Concat(new[] { reference.Handle.Value }).ToList()));
            }

            return found;
        }

        /// <summary>
        /// Bản chèn xref (đã tải) của file tổng, ở Model hoặc trong block, có tỷ lệ tới Model khác 1 — tool không đọc cấu kiện ở đó (<see cref="XrefModelRules.Readable"/>). Dùng để
        /// báo rõ khi quét không ra cửa (<see cref="XrefModelRules.ScaleNote"/>). Chỉ đọc.
        /// </summary>
        public static List<(string Name, double Scale)> Scaled(Transaction tr, Database db)
        {
            var found = new List<(string, double)>();
            if (tr is null || db is null || !HasXref(tr, db))
            {
                return found;
            }

            try
            {
                Func<Database, BlockTableRecord?> hostOf = XrefHosts(tr, db);
                foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record) || !record.IsFromExternalReference || !record.IsResolved)
                    {
                        continue;
                    }

                    foreach ((Matrix3d transform, ObjectId _, List<long> _) in Placements(tr, db, record, 0, hostOf))
                    {
                        CoordinateSystem3d cs = transform.CoordinateSystem3d;
                        if (!XrefModelRules.Readable(cs.Xaxis.Length, cs.Yaxis.Length))
                        {
                            found.Add((record.Name, cs.Xaxis.Length));
                        }
                    }
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // xref hỏng / đang tải lại: không báo gì thêm
            }

            return found;
        }

        /// <summary>Block xref của file tổng theo database xref đã tải (con trỏ database) — để đi từ Model của file xref cha lên bản chèn của nó.</summary>
        private static Func<Database, BlockTableRecord?> XrefHosts(Transaction tr, Database db)
        {
            var map = new Dictionary<long, BlockTableRecord>();
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record) || !record.IsFromExternalReference || !record.IsResolved)
                {
                    continue;
                }

                try
                {
                    if (record.GetXrefDatabase(false) is Database xdb)
                    {
                        map[xdb.UnmanagedObject.ToInt64()] = record;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // không đọc được database xref: bỏ
                }
            }

            return x => map.TryGetValue(x.UnmanagedObject.ToInt64(), out BlockTableRecord? found) ? found : null;
        }

        private static void Collect(Transaction tr, Database db, List<XrefModel> result, bool deep = false)
        {
            XrefNormalizeSettings? memory = null;
            try
            {
                memory = EnvelopeStore.ReadNamed(tr, db, XrefNormalize.Key) is DataEnvelope envelope ? XrefNormalize.Serializer.Unwrap(envelope) : null;
            }
            catch (System.Exception)
            {
                memory = null; // dữ liệu nhớ hỏng: tầng giữ như trong xref
            }

            List<BuildingLevel> masterLevels = ReadLevels(tr, db);
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForRead);
            var contents = new Dictionary<ObjectId, (List<Wall> Walls, List<List<SectionSolid>> Solids, List<BuildingLevel> Levels, List<Wall> FreeDoors, List<(List<Vector2> Outline, WallNiche Niche)> Niches)?>();
            var count = new Dictionary<string, int>(StringComparer.Ordinal); // đếm theo FILE: hai block xref khác tên cùng một file → mã không trùng (10/12)
            var applied = new HashSet<ObjectId>();
            Dictionary<string, string>? fileKeys = null;
            Func<XrefNormalizeEntry, string>? entryKeys = null;

            // Chỗ đặt cần đọc: bình thường = bản chèn xref ở Model; deep = chỗ đặt NẰM SÂU (xref trong block / xref lồng xref — xref ở Model đã có trong Read).
            var placements = new List<(BlockTableRecord Record, Matrix3d Transform, ObjectId Reference, long Handle, string? Suffix)>();
            if (!deep)
            {
                foreach (ObjectId id in model)
                {
                    if (id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass) || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                        || !reference.Visible)
                    {
                        continue;
                    }

                    var record = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                    if (record.IsFromExternalReference && record.IsResolved && !IsDeployPlan(reference))
                    {
                        placements.Add((record, reference.BlockTransform, reference.ObjectId, reference.Handle.Value, null));
                    }
                }
            }
            else
            {
                Func<Database, BlockTableRecord?> hostOf = XrefHosts(tr, db);
                foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record) || !record.IsFromExternalReference || !record.IsResolved)
                    {
                        continue;
                    }

                    foreach (ObjectId refId in record.GetBlockReferenceIds(true, false))
                    {
                        if (refId.IsErased || !(tr.GetObject(refId, OpenMode.ForRead) is BlockReference reference)
                            || (reference.Database.UnmanagedObject == db.UnmanagedObject && reference.OwnerId == modelId))
                        {
                            continue; // chèn thẳng ở Model của file tổng: đã đọc (Read)
                        }

                        foreach ((Matrix3d up, ObjectId top, List<long> path) in PlacementsOf(tr, db, reference, 1, hostOf))
                        {
                            placements.Add((record, up, top, reference.Handle.Value, XrefModelRules.NestedSuffix(path)));
                        }
                    }
                }
            }

            foreach ((BlockTableRecord record, Matrix3d transform, ObjectId referenceId, long handle, string? fixedSuffix) in placements)
            {
                CoordinateSystem3d cs = transform.CoordinateSystem3d;
                if (!XrefModelRules.Readable(cs.Xaxis.Length, cs.Yaxis.Length) || !cs.Zaxis.IsParallelTo(Vector3d.ZAxis))
                {
                    continue; // tỷ lệ khác 1 / nghiêng khỏi mặt XY: không đọc (bề dày tường không co giãn)
                }

                if (!contents.TryGetValue(record.ObjectId, out var content))
                {
                    content = ReadXref(record);
                    contents[record.ObjectId] = content;
                }

                if (content is null)
                {
                    continue;
                }

                fileKeys ??= FileKeys(tr, db);
                string fileKey = fileKeys.TryGetValue(record.Name, out string? known) ? known : FileKey(record, XrefFiles.HostPath(db));
                string suffix;
                if (fixedSuffix != null)
                {
                    suffix = fixedSuffix; // nằm sâu: hậu tố theo chuỗi handle, không đụng bộ đếm của xref ở Model (mã cũ giữ nguyên)
                }
                else
                {
                    count.TryGetValue(fileKey, out int index);
                    count[fileKey] = index + 1;
                    suffix = XrefModelRules.Suffix(index, handle);
                }

                bool mirrored = cs.Xaxis.CrossProduct(cs.Yaxis).DotProduct(Vector3d.ZAxis) < 0;
                Vector2 Map(Vector2 p) => new Point3d(p.X, p.Y, 0).TransformBy(transform).ToVector2();
                XrefNormalizeEntry? entry = XrefNormalize.Find(memory, record.Name);
                string levelId = XrefModelRules.RememberedLevel(entry?.LevelId, masterLevels); // nhớ tầng lỗi thời → tự suy như chưa nhớ
                if (applied.Add(record.ObjectId))
                {
                    // Cửa sửa trên file tổng, chờ ghi vào xref (02/12) — kể cả sửa ghi dưới tên block khác cùng file (10/12). Một lần cho mỗi block (nội dung đọc chung).
                    entryKeys ??= EntryKeys(db, fileKeys);
                    List<string> sameFile = fileKeys.Where(p => p.Value == fileKey).Select(p => p.Key)
                        .Concat((memory?.Entries ?? new List<XrefNormalizeEntry>()).Where(e => e.DoorEdits.Count > 0 && !fileKeys.ContainsKey(e.Block) && entryKeys(e) == fileKey).Select(e => e.Block))
                        .ToList(); // kể cả sửa ghi dưới tên block xref đã gỡ khỏi bản vẽ (10/12)
                    List<XrefDoorEdit> edits = XrefModelRules.DoorEdits(memory, record.Name, sameFile);
                    content.Value.Walls.ForEach(w => XrefDoorEdits.Apply(edits, w));
                    content.Value.FreeDoors.ForEach(w =>
                    {
                        if (XrefDoorEdits.Apply(edits, w))
                        {
                            FreeDoors.Refit(w); // cửa tự do trong xref (10/12): tường mang ảo dài / cao theo rộng / cao mới
                        }
                    });
                }

                List<Wall> walls = content.Value.Walls.Select(w => XrefModelRules.Place(w, Map, mirrored, levelId, suffix)).ToList();
                if (levelId.Length == 0)
                {
                    // Chưa nhớ tầng (file tổng mới, chưa mở tab xref — 03/12): mã tầng trong xref → tầng file tổng, như vậy dò / triển khai phòng nhận xref ngay.
                    Func<string, string> level = XrefModelRules.LevelMap(content.Value.Levels, masterLevels);
                    walls.ForEach(w => w.LevelId = level(w.LevelId));
                    List<string> used = walls.Select(w => w.LevelId).Distinct().ToList();
                    levelId = used.Count == 1 ? used[0] : string.Empty;
                }

                result.Add(new XrefModel(
                    record.Name,
                    levelId,
                    record.ObjectId,
                    referenceId,
                    transform,
                    walls,
                    content.Value.Solids.Select(g => g.Select(s => XrefModelRules.Place(s, Map, suffix)).ToList()).ToList())
                {
                    Suffix = suffix,
                    Path = record.PathName ?? string.Empty,
                    FreeDoors = content.Value.FreeDoors.Select(w => XrefModelRules.Place(w, Map, mirrored, levelId, suffix)).ToList(),
                    Niches = PlaceNiches(content.Value.Niches, Map, suffix),
                });
            }
        }

        /// <summary>Tên block xref → khóa file (Core <see cref="XrefModelRules.FileKey"/>) của mọi block xref còn trong bản vẽ.</summary>
        public static Dictionary<string, string> FileKeys(Transaction tr, Database db)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string host = XrefFiles.HostPath(db);
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record && record.IsFromExternalReference)
                {
                    map[record.Name] = FileKey(record, host);
                }
            }

            return map;
        }

        /// <summary>Khóa file của một mục nhớ xref: block còn → như <see cref="FileKeys"/>; đã gỡ → theo đường dẫn đã nhớ, tính từ file tổng.</summary>
        public static Func<XrefNormalizeEntry, string> EntryKeys(Database db, IReadOnlyDictionary<string, string> live)
        {
            string host = XrefFiles.HostPath(db);
            return entry => live.TryGetValue(entry.Block ?? string.Empty, out string? key)
                ? key
                : XrefModelRules.FileKey(XrefNormalize.Resolve(entry.Path, host), entry.Path, entry.Block ?? string.Empty);
        }

        /// <summary>Số sửa cửa chờ ghi vào xref còn trong bản vẽ (Core <see cref="XrefModelRules.Pending"/> — xref đã gỡ không tính). Chỉ đọc.</summary>
        public static int PendingEdits(Transaction tr, Database db, XrefNormalizeSettings? settings)
        {
            if (settings is null || settings.Entries.All(e => e.DoorEdits.Count == 0))
            {
                return 0;
            }

            Dictionary<string, string> live = FileKeys(tr, db);
            return XrefModelRules.Pending(settings, live, EntryKeys(db, live));
        }

        private static string FileKey(BlockTableRecord record, string host)
        {
            string? resolved = null;
            if (record.IsResolved)
            {
                try
                {
                    resolved = record.GetXrefDatabase(false)?.Filename;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    resolved = null; // không đọc được → theo đường dẫn lưu
                }
            }

            return XrefModelRules.FileKey(resolved ?? XrefNormalize.Resolve(record.PathName, host), record.PathName, record.Name); // chưa tải: đường dẫn lưu tính từ file tổng (khớp mục đã gỡ)
        }

        /// <summary>Tầng của dự án trong bản vẽ <paramref name="db"/> (rỗng = chưa có / hỏng).</summary>
        private static List<BuildingLevel> ReadLevels(Transaction tr, Database db)
        {
            try
            {
                return EnvelopeStore.ReadNamed(tr, db, ProjectStorage.Key) is DataEnvelope envelope ? ProjectStorage.Serializer.Unwrap(envelope).Levels : new List<BuildingLevel>();
            }
            catch (System.Exception)
            {
                return new List<BuildingLevel>();
            }
        }

        /// <summary>Hốc của xref theo toạ độ file tổng: dời đỉnh polyline theo bản chèn rồi đọc lại (soi gương vẫn đúng phía); mã hốc thêm hậu tố bản chèn như tường.</summary>
        private static List<PlacedNiche> PlaceNiches(List<(List<Vector2> Outline, WallNiche Niche)> niches, Func<Vector2, Vector2> map, string suffix)
        {
            var result = new List<PlacedNiche>();
            foreach ((List<Vector2> outline, WallNiche data) in niches)
            {
                if (NicheRules.FromOutline(outline.Select(map).ToList(), data) is (Vector2 Origin, Vector2 Dir, WallNiche Niche) read)
                {
                    read.Niche.Id = (read.Niche.Id ?? string.Empty) + suffix;
                    result.Add(new PlacedNiche(read.Niche, read.Origin, read.Dir));
                }
            }

            return result;
        }

        /// <summary>Cấu kiện tool ở Model của database xref (toạ độ xref) + tầng của dự án trong xref; không đọc được → null.</summary>
        private static (List<Wall> Walls, List<List<SectionSolid>> Solids, List<BuildingLevel> Levels, List<Wall> FreeDoors, List<(List<Vector2> Outline, WallNiche Niche)> Niches)? ReadXref(BlockTableRecord record)
        {
            Database? xdb;
            try
            {
                xdb = record.GetXrefDatabase(false);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }

            if (xdb is null)
            {
                return null;
            }

            var walls = new List<Wall>();
            var freeDoors = new List<Wall>();
            var solids = new List<List<SectionSolid>>();
            List<(List<Vector2> Outline, WallNiche Niche)> niches;
            List<BuildingLevel> levels;
            using (Transaction xtr = xdb.TransactionManager.StartOpenCloseTransaction())
            {
                levels = ReadLevels(xtr, xdb);
                ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(xdb);
                walls.AddRange(WallEntities.InSpace(xtr, modelId).Select(w => w.Wall)); // nét tim + block cũ + block nhóm (đường vẽ đã gộp phép dời)
                // Hốc tường trong xref (18/12 — người dùng đặt hốc trong file xref mặt bằng, triển khai ở file tổng): polyline hốc, dời theo bản chèn ở Collect.
                niches = walls.Count > 0 ? NicheEntities.Outlines(xtr, xdb) : new List<(List<Vector2>, WallNiche)>();
                foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(xtr, xdb, modelId))
                {
                    if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(ReferenceClass) || id.ObjectClass.IsDerivedFrom(CurveClass)))
                    {
                        continue;
                    }

                    try
                    {
                        if (!(xtr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity.ExtensionDictionary.IsNull || !entity.Visible
                            || !(EnvelopeStore.Read(xtr, entity) is DataEnvelope envelope))
                        {
                            continue;
                        }

                        if (ColumnStorage.IsColumn(envelope))
                        {
                            solids.Add(new List<SectionSolid> { SectionSolids.FromColumn(ColumnStorage.Serializer.Unwrap(envelope)) });
                        }
                        else if (BeamStorage.IsBeam(envelope))
                        {
                            solids.Add(new List<SectionSolid> { SectionSolids.FromBeam(BeamStorage.Serializer.Unwrap(envelope)) });
                        }
                        else if (SlabStorage.IsSlab(envelope))
                        {
                            solids.Add(new List<SectionSolid> { SectionSolids.FromSlab(SlabStorage.Serializer.Unwrap(envelope)) });
                        }
                        else if (FreeDoorStorage.IsFreeDoor(envelope) && entity is BlockReference free && FreeDoors.IsPlan(FreeDoorStorage.Serializer.Unwrap(envelope)))
                        {
                            // Cửa tự do (10/12): tường mang ảo theo bản chèn — mã = mã cửa + handle trong xref (FreeDoors.InstanceId), như file xref tự đọc.
                            freeDoors.Add(FreeDoorEntities.PlacedWall(free, FreeDoorStorage.Serializer.Unwrap(envelope)));
                        }
                    }
                    catch (System.Exception)
                    {
                        // Dữ liệu hỏng / bản mới hơn: bỏ qua cấu kiện đó.
                    }
                }

                xtr.Commit();
            }

            return (walls, solids, levels, freeDoors, niches);
        }
    }

    /// <summary>Một bản chèn xref ở Model của file tổng + cấu kiện tool trong đó (toạ độ file tổng).</summary>
    public sealed class XrefModel
    {
        public XrefModel(string name, string levelId, ObjectId blockId, ObjectId referenceId, Matrix3d transform, List<Wall> walls, List<List<SectionSolid>> solids)
        {
            Name = name;
            LevelId = levelId ?? string.Empty;
            BlockId = blockId;
            ReferenceId = referenceId;
            Transform = transform;
            Walls = walls;
            Solids = solids;
        }

        /// <summary>Tên block xref trong file tổng.</summary>
        public string Name { get; }

        /// <summary>Đường dẫn xref như lưu trong file tổng.</summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>Hậu tố mã cấu kiện của bản chèn này (<see cref="XrefModelRules.Suffix"/>).</summary>
        public string Suffix { get; set; } = string.Empty;

        /// <summary>Mã cấu kiện như trong file xref.</summary>
        public string RawId(string id) => Suffix.Length > 0 && id.EndsWith(Suffix, StringComparison.Ordinal) ? id.Substring(0, id.Length - Suffix.Length) : id;

        /// <summary>Tầng đã nhớ của xref (câu 7); rỗng = chưa nhớ (cấu kiện giữ tầng ghi trong xref).</summary>
        public string LevelId { get; }

        /// <summary>Xref thuộc tầng <paramref name="levelId"/> (chưa nhớ tầng / không lọc tầng → có).</summary>
        public bool OnLevel(string? levelId) => string.IsNullOrEmpty(levelId) || LevelId.Length == 0 || LevelId == levelId;

        /// <summary>Mặt bằng cột tool trong xref (toạ độ file tổng).</summary>
        public IEnumerable<IReadOnlyList<Vector2>> ColumnOutlines =>
            Solids.SelectMany(g => g).Where(s => s.Kind == SolidKinds.Column && s.Footprint.Count >= 3).Select(s => (IReadOnlyList<Vector2>)s.Footprint);

        public ObjectId BlockId { get; }

        public ObjectId ReferenceId { get; }

        /// <summary>Biến đổi bản chèn (toạ độ xref → file tổng).</summary>
        public Matrix3d Transform { get; }

        public List<Wall> Walls { get; }

        /// <summary>
        /// Cửa tự do trong xref (10/12): tường mang ảo <c>FreeDoors.Placed</c> (toạ độ file tổng) — KHÔNG phải tường (không vẽ, không vào mặt cắt / dò phòng); chỉ để bấm / Tag / sửa
        /// cửa như cửa trên tường (<see cref="DoorWalls"/>).
        /// </summary>
        public List<Wall> FreeDoors { get; set; } = new List<Wall>();

        /// <summary>
        /// Hốc tường (polyline hốc) trong xref, toạ độ file tổng — CHỈ để gắn vào bản chép tường lúc dựng hình triển khai / mặt cắt (<see cref="NicheRules.Attach"/>); tường của xref
        /// (<see cref="Walls"/>) dùng chung, không gắn thẳng vào.
        /// </summary>
        public List<PlacedNiche> Niches { get; set; } = new List<PlacedNiche>();

        /// <summary>Mọi "tường" mang cửa: tường thật + tường mang ảo của cửa tự do — dùng khi tìm / liệt kê CỬA.</summary>
        public IEnumerable<Wall> DoorWalls => Walls.Concat(FreeDoors);

        /// <summary>Khối cột / dầm / sàn (mỗi cấu kiện một nhóm, như bộ đọc mặt cắt).</summary>
        public List<List<SectionSolid>> Solids { get; }
    }
}
