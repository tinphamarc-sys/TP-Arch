using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Một block cửa trong bản vẽ: liên kết tường / lỗ mở, vân tay đã lưu, hiện trạng.</summary>
    internal sealed class DoorRefState
    {
        public DoorRefState(ObjectId id, OpeningRef link, BimFingerprint? stored, BimFingerprint actual)
        {
            Id = id;
            Link = link;
            Stored = stored;
            Actual = actual;
        }

        public ObjectId Id { get; }

        public OpeningRef Link { get; }

        public BimFingerprint? Stored { get; }

        public BimFingerprint Actual { get; }

        /// <summary>Bản do COPY / dán tạo ra (vân tay ghi handle khác).</summary>
        public bool IsCopy => Stored != null && Stored.Handle != Actual.Handle;
    }

    /// <summary>
    /// Đọc mọi block cửa (ADR-0011 I3) và so với dữ liệu tường — dùng chung cho đồng bộ trong phiên (<c>TPA_OPENING_SYNC</c>) và bộ theo dõi
    /// (chỉ hỏi "có cần đồng bộ không", không sửa gì).
    /// </summary>
    internal static class OpeningRefScanner
    {
        /// <summary>Mọi block cửa cấp ngoài cùng trong Model và các Layout.</summary>
        public static List<DoorRefState> All(Transaction tr, Database db)
        {
            var result = new List<DoorRefState>();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId blockId in table)
            {
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                if (!GroupBlockSpaces.IsLive(tr, db, block)) // + khối tầng còn trên bản vẽ (ADR-0022)
                {
                    continue;
                }

                foreach (ObjectId id in block)
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || reference.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    OpeningRef? link = ReadLink(tr, reference);
                    if (link is null)
                    {
                        continue;
                    }

                    BimFingerprint? stored = Fingerprints.Read(tr, reference);
                    result.Add(new DoorRefState(id, link, stored, Fingerprints.Capture(tr, reference, stored?.BimId ?? link.OpeningId, BimKinds.Door)));
                }
            }

            return result;
        }

        /// <summary>Trường đổi đáng đồng bộ: dời, xoay, lật, co giãn (SCALE = đổi bề rộng — 02/12), thuộc tính (bỏ qua layer / màu).</summary>
        public static List<FieldChange> RelevantChanges(BimFingerprint stored, BimFingerprint actual) =>
            ChangeScanner.Diff(stored, actual)
                .Where(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale
                    || f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)
                    || f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase)) // cửa block động (I8a)
                .ToList();

        /// <summary>
        /// Có block cửa / tường nào lệch dữ liệu (dời, xoay, sửa thuộc tính, copy, xóa cửa, tường dời / copy mà cửa chưa theo, cửa mồ côi)?
        /// <paramref name="scope"/> = handle các đối tượng vừa sửa trong phiên (bộ theo dõi); null = xét cả bản vẽ (gõ lệnh tay).
        /// </summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            if (scope != null && RawDoorCutter.NeedsSync(tr, db, scope))
            {
                return true; // cửa trên nét CAD bị xóa / dời / COPY → trả / cắt lại nét
            }

            if (scope != null && GroupBlockInserts.CameOrWent(tr, db, scope, GroupBlockGroups.Walls))
            {
                return true; // xóa / OOPS cả khối Tường đang đóng: không tường nào phải vẽ lại, bảng thống kê làm mới theo lệnh đồng bộ
            }

            var warnings = new List<string>();
            Dictionary<long, WallItem> walls = WallSelection.All(tr, db, warnings).ToDictionary(w => w.Id.Handle.Value);
            if (scope != null && (WallEraseLog.Of(db).Wants(db, scope) || WallRegionScanner.Strays(tr, db, scope, walls.Values).Count > 0))
            {
                return true; // OOPS đưa lại nét tường
            }

            Dictionary<long, DoorRefState> doors = All(tr, db).ToDictionary(d => d.Id.Handle.Value);
            foreach (DoorRefState door in doors.Values)
            {
                if (!InScope(scope, door.Id.Handle.Value) && !InScope(scope, door.Link.WallHandle))
                {
                    continue;
                }

                if (!walls.TryGetValue(door.Link.WallHandle, out WallItem? owner))
                {
                    if (!IsUnreadableWall(tr, db, door.Link.WallHandle))
                    {
                        return true; // mồ côi
                    }

                    continue;
                }

                if (owner.Wall.Id != door.Link.WallId || owner.Wall.Openings.All(o => o.Id != door.Link.OpeningId))
                {
                    return true; // mồ côi
                }

                if (door.Stored != null && (door.IsCopy || RelevantChanges(door.Stored, door.Actual).Count > 0))
                {
                    return true;
                }
            }

            foreach (WallItem item in walls.Values)
            {
                if (DeletedOpenings(db, item.Wall, scope).Count > 0)
                {
                    return true; // block cửa bị xóa
                }

                if (!InScope(scope, item.Id.Handle.Value))
                {
                    continue;
                }

                if (IsMoved(tr, item) || ForeignWalls(item, doors).Count > 0)
                {
                    return true; // tường bị dời / xoay / lật / copy → vẽ lại, cửa theo
                }

                (BimFingerprint Stored, BimFingerprint Actual)? state = WallState(tr, item);
                if (state.HasValue && (state.Value.Stored.Handle != state.Value.Actual.Handle
                    || WallAttributeChanges(state.Value.Stored, state.Value.Actual).Count > 0))
                {
                    return true; // bản sao tường / sửa thuộc tính tường (I4)
                }

                if (IsCarrierCopy(tr, item))
                {
                    return true; // bản sao nét tim (PASTEORIG / COPY tại chỗ, tường không cửa)
                }

                if (AxisEdit(tr, item) is WallAxisEditResult edit && !edit.Unchanged)
                {
                    return true; // nét tim bị sửa đỉnh (grip / PEDIT / Properties — W5a)
                }
            }

            if (scope != null && scope.Any(h => IsErasedCarrier(db, h)))
            {
                return true; // ERASE nét tim (tường không cửa) → dựng lại vùng gộp
            }

            // Vùng gộp bị sửa / xóa / chép (W4), nét hở vừa khép lại; bấm trúng hatch trong thân tường rồi Delete.
            return scope != null && WallRegionScanner.Find(tr, db, scope, WallSelectionWatcher.LastErase(db)).Any(r => r.Changed || r.Loose);
        }

        /// <summary>
        /// Nét tim tường nét rời (không phải bản COPY) so với đường tim tool vẽ theo dữ liệu (W5a): null = không phải nét tim polyline / dữ liệu hỏng; <c>Unchanged</c> =
        /// không bị sửa đỉnh.
        /// </summary>
        public static WallAxisEditResult? AxisEdit(Transaction tr, WallItem item)
        {
            DBObject obj = tr.GetObject(item.Id, OpenMode.ForRead);
            if (!(obj is Polyline) || IsCarrierCopy(tr, item))
            {
                return null;
            }

            if (!(TPArch.Cad.AutoCAD.Walls.WallEntities.VertexEdit(tr, obj) is TPArch.Cad.AutoCAD.Walls.CarrierVertexEdit edit))
            {
                return new WallAxisEditResult { Unchanged = true }; // chưa sửa đỉnh (kể cả MOVE / ROTATE / MIRROR / REVERSE — bước dời tường lo)
            }

            if (edit.Scale is double scale)
            {
                return new WallAxisEditResult { Reason = $"Tường {item.Wall.Name} không co giãn được (SCALE {scale:0.###}) — chỉ dời / xoay / lật; muốn đổi dài thì kéo đỉnh nét tim." };
            }

            try
            {
                // Mốc cũng bị dời (STRETCH bắt cả mốc): nền là dữ liệu GỐC (cửa ở chỗ cũ trên bản vẽ); không thì dữ liệu hiện tại (có thể đã nhận sửa vùng gộp ở bước 0).
                return WallAxisEdits.Apply(edit.Moved ? edit.Raw : item.Wall, edit.Vertices, edit.Closed);
            }
            catch (ArgumentException)
            {
                return null; // dữ liệu tường không hợp lệ (vẽ lại sẽ báo)
            }
        }

        /// <summary>Nét tim tường nét rời mang vân tay của handle khác (bản COPY / dán) — ADR-0021.</summary>
        public static bool IsCarrierCopy(Transaction tr, WallItem item)
        {
            DBObject obj = tr.GetObject(item.Id, OpenMode.ForRead);
            return obj is Curve && Fingerprints.Read(tr, obj) is BimFingerprint stamped && stamped.Handle != item.Id.Handle.Value;
        }

        /// <summary>Handle là nét tim tường nét rời đã bị xóa (đọc cả đối tượng đã xóa — XData còn).</summary>
        public static bool IsErasedCarrier(Database db, long handle)
        {
            if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !id.IsErased || !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve))))
            {
                return false;
            }

            try
            {
                using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    DBObject obj = tr.GetObject(id, OpenMode.ForRead, true);
                    bool carrier;
                    using (ResultBuffer? data = obj.GetXDataForApplication(TPArch.Cad.AutoCAD.Walls.WallEntities.CarrierApp))
                    {
                        carrier = data != null;
                    }

                    tr.Commit();
                    return carrier;
                }
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        public static bool InScope(ICollection<long>? scope, long handle) => scope is null || scope.Contains(handle);

        /// <summary>Vân tay đã lưu + hiện trạng của block tường (null nếu tường chưa có vân tay — vẽ trước I4).</summary>
        public static (BimFingerprint Stored, BimFingerprint Actual)? WallState(Transaction tr, WallItem item)
        {
            if (!(tr.GetObject(item.Id, OpenMode.ForRead) is BlockReference reference) || !(Fingerprints.Read(tr, reference) is BimFingerprint stored))
            {
                return null;
            }

            return (stored, Fingerprints.Capture(tr, reference, stored.BimId, BimKinds.Wall));
        }

        /// <summary>Thuộc tính tường bị sửa tay (dời / xoay / lật đã gộp vào dữ liệu khi đọc tường — không tính ở đây).</summary>
        public static List<FieldChange> WallAttributeChanges(BimFingerprint stored, BimFingerprint actual) =>
            ChangeScanner.Diff(stored, actual)
                .Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                .ToList();

        /// <summary>Block tường còn biến đổi (MOVE / ROTATE / MIRROR / COPY chưa vẽ lại).</summary>
        public static bool IsMoved(Transaction tr, WallItem item)
        {
            DBObject obj = tr.GetObject(item.Id, OpenMode.ForRead);
            return obj is BlockReference reference
                ? !reference.BlockTransform.IsEqualTo(Matrix3d.Identity)
                : TPArch.Cad.AutoCAD.Walls.WallEntities.CarrierMap(obj) != null; // nét tim tường nét rời bị dời / xoay / lật (ADR-0021)
        }

        /// <summary>
        /// Tường là BẢN COPY (kể cả PASTEORIG / COPY tại chỗ): <see cref="Wall.OpeningRefs"/> còn trỏ tới block cửa của tường KHÁC → trả handle
        /// tường gốc đó.
        /// </summary>
        public static HashSet<long> ForeignWalls(WallItem item, IReadOnlyDictionary<long, DoorRefState> doors)
        {
            long own = item.Id.Handle.Value;
            return new HashSet<long>(item.Wall.OpeningRefs.Values
                .Where(doors.ContainsKey)
                .Select(h => doors[h].Link.WallHandle)
                .Where(h => h != own));
        }

        /// <summary>
        /// Handle còn trỏ tới block reference có dữ liệu mà KHÔNG đọc được thành tường (dữ liệu hỏng / bản mới hơn) → không coi cửa của nó là
        /// mồ côi (không xóa, tránh mất thông tin BIM).
        /// </summary>
        public static bool IsUnreadableWall(Transaction tr, Database db, long handle) =>
            db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
            && tr.GetObject(id, OpenMode.ForRead) is Entity entity && (entity is BlockReference || entity is Curve) && !entity.ExtensionDictionary.IsNull;

        /// <summary>Lỗ mở có block cửa đã bị xóa (handle không còn / đã xóa) mà vẫn còn trong dữ liệu tường.</summary>
        public static List<string> DeletedOpenings(Database db, Wall wall, ICollection<long>? scope = null) =>
            wall.OpeningRefs
                .Where(p => InScope(scope, p.Value) && wall.Openings.Any(o => o.Id == p.Key)
                    && (!db.TryGetObjectId(new Handle(p.Value), out ObjectId id) || id.IsErased))
                .Select(p => p.Key)
                .ToList();

        /// <summary>Block cửa (handle <paramref name="door"/>) còn trên bản vẽ nhưng nay là cửa của tường khác <paramref name="wall"/>, hoặc đang đứng riêng.</summary>
        public static bool IsElsewhere(Transaction tr, Database db, long door, long wall) =>
            db.TryGetObjectId(new Handle(door), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
            && ReadLink(tr, reference)?.WallHandle != wall;

        private static OpeningRef? ReadLink(Transaction tr, BlockReference reference)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!OpeningRefStorage.IsOpeningRef(envelope))
            {
                return null;
            }

            try
            {
                return OpeningRefStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
