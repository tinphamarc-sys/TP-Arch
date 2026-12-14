using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Cửa tool tìm được (trên tường: handle tường; cửa tự do: handle chính block cửa tự do).</summary>
    internal sealed class NestedDoorHit
    {
        public NestedDoorHit(long handle, bool free, WallOpening opening, Wall? wall)
        {
            Handle = handle;
            Free = free;
            Opening = opening;
            Wall = wall;
        }

        public long Handle { get; }

        public bool Free { get; }

        public WallOpening Opening { get; }

        public Wall? Wall { get; }
    }

    /// <summary>
    /// Cửa tool nằm TRONG block (block tầng đã đóng — ADR-0022, block đối tác đã chuẩn hóa, block người dùng tạo) — người dùng 14/12: "nâng cấp phần đặt cửa có thể lấy cửa từ bất cứ
    /// chỗ nào … cửa đã chuẩn hóa của xref, trong block, cửa chuẩn hóa trong file làm việc bình thường, cửa trên hình triển khai". Bấm bản chèn block → cửa dưới con trỏ bên trong
    /// (<see cref="At"/>); hình triển khai trỏ về cửa trong block → tìm theo mã (<see cref="Find"/>). Mini panel cửa mở cho chính cửa đó (sửa ghi thẳng vào block, kéo ô mẫu ra được).
    /// Chỉ đọc (OpenCloseTransaction của người gọi).
    /// </summary>
    internal static class NestedDoors
    {
        /// <summary>Độ sâu block lồng tối đa khi dò dưới con trỏ (bản chèn → block → block).</summary>
        private const int MaxDepth = 3;

        /// <summary>Nới khung bao nét tường khi dò ô cửa (mm) — vùng cánh mở ra ngoài thân tường tới một bề rộng cửa lớn.</summary>
        private const double SwingReach = 2000;

        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        private static readonly RXClass CurveClass = RXObject.GetClass(typeof(Curve));

        /// <summary>Cửa tool <paramref name="openingId"/> ở bất kỳ định nghĩa block nào của bản vẽ (kể cả Model; không xref). null = không có.</summary>
        public static NestedDoorHit? Find(Transaction tr, Database db, string openingId)
        {
            if (string.IsNullOrEmpty(openingId))
            {
                return null;
            }

            ObjectId model = SymbolUtilityServices.GetBlockModelSpaceId(db);
            var warnings = new List<string>();
            var records = ((BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead)).Cast<ObjectId>().Where(id => id != model).ToList();
            records.Add(model); // block trước (hình triển khai trỏ vào cửa trong block), Model sau
            foreach (ObjectId recordId in records)
            {
                if (!(tr.GetObject(recordId, OpenMode.ForRead) is BlockTableRecord record) || record.IsFromExternalReference || record.IsDependent
                    || (record.IsLayout && recordId != model) || record.IsAnonymous)
                {
                    continue;
                }

                // Model đổi liên tục (chỉ mục dựng lại mỗi lần) → chỉ mở bản chèn như trước; block định nghĩa ít đổi → chỉ mục.
                IEnumerable<ObjectId> candidates = recordId == model ? record.Cast<ObjectId>() : IndexOf(tr, record).Carriers;
                foreach (ObjectId id in candidates)
                {
                    if (!id.ObjectClass.IsDerivedFrom(ReferenceClass) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                        || reference.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    if (!(EnvelopeStore.Read(tr, reference) is DataEnvelope envelope))
                    {
                        continue;
                    }

                    if (OpeningRefStorage.IsOpeningRef(envelope))
                    {
                        if (SafeUnwrap(envelope)?.OpeningId == openingId && Read(tr, id, warnings) is NestedDoorHit hit)
                        {
                            return hit;
                        }
                    }
                    else if (FreeDoorStorage.IsFreeDoor(envelope) && FreeDoorEntities.Read(tr, id) is FreeDoor free && free.Opening.Id == openingId)
                    {
                        return new NestedDoorHit(id.Handle.Value, true, free.Opening, null);
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Cửa tool dưới điểm <paramref name="at"/> (WCS) BÊN TRONG bản chèn <paramref name="insert"/> (block lồng tới <see cref="MaxDepth"/> lớp; xref không — cửa xref có panel riêng).
        /// Gần tâm khung bao nhất trong sai số <paramref name="reach"/> (mm, toạ độ bản vẽ). null = không trúng cửa nào.
        /// </summary>
        public static NestedDoorHit? At(Transaction tr, BlockReference insert, Point3d at, double reach) =>
            At(tr, insert, at, reach, 1, new List<string>(), new Dictionary<ObjectId, bool>());

        private static NestedDoorHit? At(Transaction tr, BlockReference insert, Point3d at, double reach, int depth, List<string> warnings, Dictionary<ObjectId, bool> hasData)
        {
            if (!HasData(tr, insert.BlockTableRecord, depth, hasData))
            {
                return null; // block không mang dữ liệu tool (đồ thư viện, block thường) — không mở gì thêm (mục 33)
            }

            var record = (BlockTableRecord)tr.GetObject(insert.BlockTableRecord, OpenMode.ForRead);
            BlockIndex index = IndexOf(tr, record);

            Point3d local;
            double scale;
            try
            {
                local = at.TransformBy(insert.BlockTransform.Inverse());
                scale = Math.Max(1e-9, Math.Abs(insert.ScaleFactors.X));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // bản chèn tỷ lệ 0 / suy biến
            }

            double tolerance = reach / scale;
            NestedDoorHit? best = null;
            double bestDistance = double.MaxValue;
            foreach (ObjectId id in index.Carriers.Concat(index.Nested))
            {
                if (id.IsErased)
                {
                    continue;
                }

                if (id.ObjectClass.IsDerivedFrom(CurveClass))
                {
                    // Bấm trúng ô cửa trên thân tường (khe hở — block cửa chỉ có ký hiệu cánh / khung ngoài thân tường): như bấm cửa ở Model (WallSelectionWatcher.OpeningAt).
                    if (best is null && WallOpeningAt(tr, id, local, tolerance, warnings) is NestedDoorHit body)
                    {
                        best = body;
                        bestDistance = 0;
                    }

                    continue;
                }

                if (!id.ObjectClass.IsDerivedFrom(ReferenceClass) || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference))
                {
                    continue;
                }

                if (reference.ExtensionDictionary.IsNull && (depth >= MaxDepth || !HasData(tr, reference.BlockTableRecord, depth + 1, hasData)))
                {
                    continue; // bản chèn lồng không có cửa bên trong: bỏ trước khi tính khung bao (tính khung bao duyệt cả block)
                }

                Extents3d box;
                try
                {
                    box = reference.GeometricExtents;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    continue;
                }

                if (local.X < box.MinPoint.X - tolerance || local.X > box.MaxPoint.X + tolerance || local.Y < box.MinPoint.Y - tolerance || local.Y > box.MaxPoint.Y + tolerance)
                {
                    continue; // khung bao không chứa điểm: không đọc dữ liệu (nhanh — mục 33)
                }

                NestedDoorHit? hit = reference.ExtensionDictionary.IsNull ? null : Read(tr, id, warnings);
                double distance = local.DistanceTo(new Point3d((box.MinPoint.X + box.MaxPoint.X) / 2, (box.MinPoint.Y + box.MaxPoint.Y) / 2, local.Z));
                if (hit is null && depth < MaxDepth)
                {
                    hit = At(tr, reference, local, tolerance, depth + 1, warnings, hasData);
                    distance = double.MaxValue / 2; // cửa lồng sâu hơn: sau cửa ở lớp này
                }

                if (hit != null && distance < bestDistance)
                {
                    best = hit;
                    bestDistance = distance;
                }
            }

            return best;
        }

        /// <summary>
        /// Nét mang tường (<paramref name="id"/>, toạ độ trong block) có ô cửa dưới <paramref name="local"/> → cửa đó. Chỉ đọc dữ liệu tường khi nét có từ điển mở rộng và khung bao (nới
        /// thêm một bề rộng cửa — vùng cánh mở) chứa điểm.
        /// </summary>
        private static NestedDoorHit? WallOpeningAt(Transaction tr, ObjectId id, Point3d local, double tolerance, List<string> warnings)
        {
            if (!(tr.GetObject(id, OpenMode.ForRead) is Curve curve) || curve.ExtensionDictionary.IsNull)
            {
                return null;
            }

            Extents3d box;
            try
            {
                box = curve.GeometricExtents;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }

            double margin = tolerance + SwingReach;
            if (local.X < box.MinPoint.X - margin || local.X > box.MaxPoint.X + margin || local.Y < box.MinPoint.Y - margin || local.Y > box.MaxPoint.Y + margin)
            {
                return null;
            }

            WallItem? item = WallSelection.TryRead(tr, id, warnings);
            WallOpening? opening = item is null ? null : WallSelectionWatcher.OpeningAt(item.Wall, local);
            return item != null && opening != null ? new NestedDoorHit(item.Id.Handle.Value, false, opening, item.Wall) : null;
        }

        /// <summary>
        /// Tường tool trong block THƯỜNG (block người dùng tạo bằng BLOCK…; block nhóm / đối tác đã có trong <see cref="WallSelection.All"/>) — sửa kiểu cửa phải tới cả cửa cùng mã
        /// ở đây (người dùng 14/12: "các cửa này cùng 1 mã thì là 1 block duy nhất"). Dùng chỉ mục: lần sau không mở lại nét không mang dữ liệu.
        /// </summary>
        public static List<WallItem> BlockWalls(Transaction tr, Database db, List<string> warnings)
        {
            var walls = new List<WallItem>();
            foreach (BlockTableRecord record in PlainBlocks(tr, db))
            {
                foreach (ObjectId id in IndexOf(tr, record).Carriers)
                {
                    if (!id.IsErased && id.ObjectClass.IsDerivedFrom(CurveClass) && WallSelection.TryRead(tr, id, warnings) is WallItem item)
                    {
                        walls.Add(item);
                    }
                }
            }

            return walls;
        }

        /// <summary>Cửa tự do trong block thường (như <see cref="BlockWalls"/>; Model + block nhóm: <see cref="FreeDoorEntities.All"/>).</summary>
        public static List<(ObjectId Id, FreeDoor Door)> BlockFreeDoors(Transaction tr, Database db)
        {
            var doors = new List<(ObjectId, FreeDoor)>();
            foreach (BlockTableRecord record in PlainBlocks(tr, db))
            {
                foreach (ObjectId id in IndexOf(tr, record).Carriers)
                {
                    if (!id.IsErased && id.ObjectClass.IsDerivedFrom(ReferenceClass) && FreeDoorEntities.Read(tr, id) is FreeDoor door)
                    {
                        doors.Add((id, door));
                    }
                }
            }

            return doors;
        }

        /// <summary>Định nghĩa block thường: không layout, xref, block phụ thuộc, block vô danh, block nhóm / mặt cắt nhóm.</summary>
        private static IEnumerable<BlockTableRecord> PlainBlocks(Transaction tr, Database db)
        {
            foreach (ObjectId recordId in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (tr.GetObject(recordId, OpenMode.ForRead) is BlockTableRecord record && !record.IsLayout && !record.IsFromExternalReference && !record.IsDependent
                    && !record.IsAnonymous && !GroupBlockSpaces.IsAnyGroup(tr, recordId))
                {
                    yield return record;
                }
            }
        }

        /// <summary>
        /// Chỉ mục một định nghĩa block (soát 14/12, mục 33 — bấm block lớn không mở lại hàng chục nghìn nét mỗi lần): nét / bản chèn CÓ từ điển mở rộng (có thể mang dữ liệu tool) và bản
        /// chèn lồng không có. Còn đúng khi danh sách id của block không đổi — kiểm bằng dấu của danh sách id (duyệt id không mở đối tượng). Chỉ chạy trên luồng AutoCAD.
        /// </summary>
        private sealed class BlockIndex
        {
            public BlockIndex(long stamp) => Stamp = stamp;

            public long Stamp { get; }

            public List<ObjectId> Carriers { get; } = new List<ObjectId>();

            public List<ObjectId> Nested { get; } = new List<ObjectId>();
        }

        private static readonly Dictionary<ObjectId, BlockIndex> Indexes = new Dictionary<ObjectId, BlockIndex>();

        private static BlockIndex IndexOf(Transaction tr, BlockTableRecord record)
        {
            long stamp = 17;
            foreach (ObjectId id in record)
            {
                stamp = unchecked((stamp * 31) + id.Handle.Value + (id.IsErased ? 1 : 0));
            }

            if (Indexes.TryGetValue(record.ObjectId, out BlockIndex? known) && known.Stamp == stamp)
            {
                return known;
            }

            var index = new BlockIndex(stamp);
            foreach (ObjectId id in record)
            {
                bool isReference = id.ObjectClass.IsDerivedFrom(ReferenceClass);
                if (id.IsErased || (!isReference && !id.ObjectClass.IsDerivedFrom(CurveClass)) || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                {
                    continue;
                }

                if (!entity.ExtensionDictionary.IsNull)
                {
                    index.Carriers.Add(id);
                }
                else if (isReference)
                {
                    index.Nested.Add(id);
                }
            }

            if (Indexes.Count > 1024)
            {
                Indexes.Clear(); // bản vẽ đã đóng để lại mục cũ — xóa hết, dựng lại khi cần
            }

            Indexes[record.ObjectId] = index;
            return index;
        }

        /// <summary>Block <paramref name="blockId"/> (lồng tới <see cref="MaxDepth"/>) có đối tượng mang dữ liệu tool. Nhớ trong một lần dò (<paramref name="memo"/>).</summary>
        private static bool HasData(Transaction tr, ObjectId blockId, int depth, Dictionary<ObjectId, bool> memo)
        {
            if (memo.TryGetValue(blockId, out bool known))
            {
                return known;
            }

            memo[blockId] = false; // chặn vòng lặp block tự chứa
            if (!(tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord record) || record.IsFromExternalReference || record.IsDependent || record.IsLayout
                || record.IsAnonymous) // block vô danh = hình chép của tool (trích đoạn, kịch bản — *U) / block động: không phải cửa gốc
            {
                return false;
            }

            BlockIndex index = IndexOf(tr, record);
            bool result = index.Carriers.Count > 0
                || (depth < MaxDepth && index.Nested.Any(id => !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference nested
                    && HasData(tr, nested.BlockTableRecord, depth + 1, memo)));
            memo[blockId] = result;
            return result;
        }

        /// <summary>Bản chèn <paramref name="id"/> là block cửa trên tường hoặc cửa tự do → cửa đó; khác → null.</summary>
        private static NestedDoorHit? Read(Transaction tr, ObjectId id, List<string> warnings)
        {
            if (FreeDoorEntities.Read(tr, id) is FreeDoor free)
            {
                return new NestedDoorHit(id.Handle.Value, true, free.Opening, null);
            }

            if (WallSelection.TryReadOpening(tr, id, warnings) is (WallItem item, string openingId)
                && item.Wall.Openings.FirstOrDefault(o => o.Id == openingId) is WallOpening opening)
            {
                return new NestedDoorHit(item.Id.Handle.Value, false, opening, item.Wall);
            }

            return null;
        }

        private static OpeningRef? SafeUnwrap(DataEnvelope envelope)
        {
            try
            {
                return OpeningRefStorage.Serializer.Unwrap(envelope);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Góc (và lật) trên bản vẽ của hướng <paramref name="angle"/> đo trong không gian chứa <paramref name="entity"/>: nằm trong block → qua bản chèn đầu tiên của block đó tới Model
        /// (block lồng: từng lớp). <paramref name="own"/> = phép biến đổi riêng của đối tượng (bản chèn cửa tự do) hoặc Identity. Block chèn nhiều chỗ khác góc → ưu tiên bản chèn
        /// người dùng đã bấm (<paramref name="preferred"/> — vùng chọn lúc mở panel).
        /// </summary>
        public static double WorldAngle(Transaction tr, Database db, ObjectId entity, double angle, Matrix3d own, IReadOnlyCollection<long>? preferred, out bool mirrored)
        {
            Matrix3d transform = own;
            ObjectId model = SymbolUtilityServices.GetBlockModelSpaceId(db);
            ObjectId owner = tr.GetObject(entity, OpenMode.ForRead).OwnerId;
            for (int guard = 0; owner != model && guard < MaxDepth + 1; guard++)
            {
                if (!(tr.GetObject(owner, OpenMode.ForRead) is BlockTableRecord record) || record.IsLayout)
                {
                    break; // không gian giấy: giữ góc trong không gian đó
                }

                List<ObjectId> inserts = record.GetBlockReferenceIds(true, false).Cast<ObjectId>().Where(id => !id.IsErased).ToList();
                ObjectId first = inserts.FirstOrDefault(id => preferred != null && preferred.Contains(id.Handle.Value));
                if (first.IsNull)
                {
                    first = inserts.FirstOrDefault();
                }

                if (first.IsNull)
                {
                    break; // block chưa chèn ở đâu: góc trong block
                }

                var reference = (BlockReference)tr.GetObject(first, OpenMode.ForRead);
                transform = reference.BlockTransform * transform;
                owner = reference.OwnerId;
            }

            Vector3d direction = new Vector3d(Math.Cos(angle), Math.Sin(angle), 0).TransformBy(transform);
            Vector3d x = Vector3d.XAxis.TransformBy(transform);
            Vector3d y = Vector3d.YAxis.TransformBy(transform);
            mirrored = x.X * y.Y - x.Y * y.X < 0;
            return mirrored ? Math.Atan2(-direction.Y, -direction.X) : Math.Atan2(direction.Y, direction.X); // lật (tỷ lệ X −1): góc như MIRROR rồi xoay
        }

        /// <summary>Mở mini panel cửa cho <paramref name="hit"/>, giữ theo vùng chọn hiện tại (<see cref="WallEditSession.PinOpening"/>). Không đổi vùng chọn.</summary>
        public static void Show(Document doc, NestedDoorHit hit, long[] pin)
        {
            WallEditSession session = WallsRuntime.Session;
            if (session.IsEditing)
            {
                session.EndEdit();
            }

            if (WallsRuntime.Panel?.IsEditing == true)
            {
                WallsRuntime.Panel.Hide();
            }

            WallOpening opening = hit.Opening;
            session.BeginOpeningEdit(doc, hit.Handle, opening.Id, OpeningTemplate.FromOpening(opening),
                (opening.Name.Length > 0 ? opening.Name + " " : string.Empty) + $"{opening.Width:0}×{opening.Height:0}", free: hit.Free);
            session.PinOpening(pin);
            WallsRuntime.DoorPanel?.ShowEdit(opening, hit.Wall);
        }

        /// <summary>
        /// Hình triển khai trỏ về cửa nằm trong block (module Công trình gọi qua <see cref="DoorDrags.ShowPanel"/>): tìm theo mã rồi mở panel, giữ theo vùng chọn hiện tại.
        /// </summary>
        public static bool ShowById(Document doc, string openingId)
        {
            if (doc is null || !ReferenceEquals(doc, Application.DocumentManager.MdiActiveDocument))
            {
                return false;
            }

            NestedDoorHit? hit;
            using (Transaction tr = doc.TransactionManager.StartOpenCloseTransaction())
            {
                hit = Find(tr, doc.Database, openingId);
                tr.Commit();
            }

            if (hit is null)
            {
                return false;
            }

            Show(doc, hit, Selection(doc.Editor));
            return true;
        }

        /// <summary>Handle các đối tượng đang chọn (rỗng = không chọn gì).</summary>
        public static long[] Selection(Editor ed)
        {
            PromptSelectionResult selection = ed.SelectImplied();
            return selection.Status == PromptStatus.OK && selection.Value != null
                ? selection.Value.GetObjectIds().Select(id => id.Handle.Value).OrderBy(h => h).ToArray()
                : Array.Empty<long>();
        }
    }
}
