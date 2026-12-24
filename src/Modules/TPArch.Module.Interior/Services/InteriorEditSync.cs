using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Đồng bộ phòng / đồ nội thất sửa bằng lệnh AutoCAD trong phiên (ADR-0011 I6): MOVE tag phòng → biên tính lại theo tường tại điểm mới;
    /// COPY → đối tượng mới (mã mới); EATTEDIT / Properties sửa TEN_PHONG, SO_PHONG, vật liệu, cao trần, TEN / RONG / SAU (đồ dựng sẵn) →
    /// dữ liệu (sai → về như cũ + báo); dời / xoay đồ → chỉ đóng vân tay mới. Bộ theo dõi dùng chung: <see cref="EditSync"/>.
    /// </summary>
    internal static class InteriorEditSync
    {
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            foreach (BlockReference reference in Items(tr, db, scope))
            {
                if (Fingerprints.Read(tr, reference) is BimFingerprint stored
                    && (stored.Handle != reference.Handle.Value
                        || ToolBlocks.RelevantChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0
                        || (stored.Kind == BimKinds.Furniture
                            && ToolBlocks.DynamicChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0)))
                {
                    return true;
                }
            }

            return false;
        }

        public static List<string> Sync(Transaction tr, Database db, ProjectSettings settings, ICollection<long>? scope)
        {
            var messages = new List<string>();
            var timer = new SyncTimer();
            bool labelOnly = true; // chỉ dời tag phòng trong phòng: diện tích / tên không đổi → không vẽ lại bảng thống kê
            var rooms = new RoomRenderer(tr, db, settings);
            foreach (BlockReference reference in Items(tr, db, scope).ToList())
            {
                if (!(Fingerprints.Read(tr, reference) is BimFingerprint stored))
                {
                    continue; // vẽ trước I6 — chuyển ở lần vẽ lại sau
                }

                BimFingerprint actual = Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind);
                List<FieldChange> fields = ToolBlocks.RelevantChanges(stored, actual);
                List<FieldChange> dynamic = stored.Kind == BimKinds.Furniture ? ToolBlocks.DynamicChanges(stored, actual) : new List<FieldChange>();
                bool copy = stored.Handle != reference.Handle.Value;
                if (!copy && fields.Count == 0 && dynamic.Count == 0)
                {
                    continue;
                }

                List<FieldChange> edits = fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
                var writable = (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true);
                if (RoomReader.TryRead(tr, writable) is Room room)
                {
                    InteriorSyncResult result = InteriorSync.ApplyRoom(room, edits);
                    Report(messages, result, "phòng " + room.Name, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count && !copy)
                    {
                        continue; // chữ không đọc được → giữ chữ người dùng gõ, không vẽ đè
                    }

                    if (fields.Any(f => f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror)
                        || (fields.Any(f => f.Field == ChangeFields.Position) && !BoundaryKept(tr, writable, room)))
                    {
                        RefreshBoundary(tr, db, room, messages);
                        timer.Step("bien");
                    }

                    labelOnly &= fields.All(f => f.Field == ChangeFields.Position) && !copy && BoundaryKept(tr, writable, room);
                    rooms.Update(writable, room);
                    timer.Step("ve");
                }
                else if (FurnitureStore.TryRead(tr, writable) is Furniture item)
                {
                    labelOnly = false;
                    string id = copy && ToolBlocks.IsCopy(tr, db, writable, o => FurnitureStore.TryRead(tr, o) != null)
                        ? Guid.NewGuid().ToString("D")
                        : item.Id;
                    item.Id = id;
                    FurnitureModel? model = edits.Count > 0 && item.Source == FurnitureSource.File ? FurnitureLibrary.ModelOf(tr, writable.BlockTableRecord) : null;
                    InteriorSyncResult result = InteriorSync.ApplyFurniture(item, edits, model?.Fixed == false);
                    Report(messages, result, "đồ " + item.Name, edits.Count > 0);
                    if (!result.Ok && !copy && fields.Count == edits.Count && dynamic.Count == 0)
                    {
                        continue; // giữ chữ người dùng gõ
                    }

                    if (result.Ok && result.Resized)
                    {
                        writable.BlockTableRecord = FurnitureLibrary.EnsureBlock(tr, db, item, null, model);
                    }
                    else if (!result.Ok)
                    {
                        item = FurnitureStore.TryRead(tr, writable) ?? item; // về như cũ
                        item.Id = id; // bản sao vẫn giữ mã mới
                    }

                    if (dynamic.Count > 0 && FurnitureAdopter.ResizeFromBlock(tr, writable, item))
                    {
                        messages.Add($"đồ {item.Name}: cỡ theo tham số động {item.SizeText}");
                    }

                    FurnitureStore.Save(tr, writable, item);
                }
            }

            timer.Step("doc");
            if (!labelOnly)
            {
                RoomTables.UpdateAll(tr, db, settings);
                ToolBlocks.PurgeOrphans(tr, db, InteriorObjects.RoomPrefix);
                timer.Step("bang");
            }

            timer.Log(labelOnly ? "Đồng bộ phòng (chỉ dời tag)" : "Đồng bộ phòng / nội thất");
            return messages;
        }

        /// <summary>
        /// Biên phòng đọc theo tư thế tag còn đúng biên đã lưu — tag chỉ dời trong phòng (<see cref="RoomPose"/> giữ biên, 13/12) → không tìm lại biên theo tường (đọc mọi tường +
        /// xref mỗi lần dời tag: ~0,4 s trên file thật).
        /// </summary>
        private static bool BoundaryKept(Transaction tr, BlockReference reference, Room room)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            Room? stored = RoomStorage.IsRoom(envelope) ? RoomStorage.Serializer.Unwrap(envelope!) : null;
            return stored != null && stored.Boundary.Count >= 3 && stored.Boundary.Count == room.Boundary.Count
                && stored.Boundary.Zip(room.Boundary, (a, b) => Math.Abs(a.X - b.X) < TPArch.Core.Geometry.Tolerance.Length && Math.Abs(a.Y - b.Y) < TPArch.Core.Geometry.Tolerance.Length).All(same => same);
        }

        /// <summary>Biên phòng tính lại theo mặt tường cùng tầng tại điểm tag (không có vùng kín → giữ biên đã dời + báo).</summary>
        public static void RefreshBoundary(Transaction tr, Database db, Room room, List<string> messages)
        {
            (List<Segment2> lines, double extend) = RoomRenderer.FaceLines(tr, db, room.LevelId);
            List<Vector2>? boundary = RoomRules.FindBoundary(lines, extend, room.Label);
            if (boundary is null)
            {
                if (!room.FixedBoundary) // phòng theo nét CAD / polyline: biên đi theo tag, không có tường tool là bình thường
                {
                    messages.Add($"phòng {room.Name}: tag không nằm trong vùng tường kín — giữ biên cũ (dời tag vào trong phòng)");
                }

                return;
            }

            RoomRules.SetBoundary(room, boundary);
        }

        private static void Report(List<string> messages, InteriorSyncResult result, string label, bool edited)
        {
            if (!result.Ok)
            {
                messages.AddRange(result.Errors.Select(e => $"{label}: {e} — giữ chữ bạn gõ, chưa áp"));
            }
            else if (edited)
            {
                messages.Add($"cập nhật {label}");
                messages.AddRange(result.Notes);
            }
        }

        /// <summary>Block reference phòng / đồ trong không gian hiện tại (trong phạm vi).</summary>
        private static IEnumerable<BlockReference> Items(Transaction tr, Database db, ICollection<long>? scope)
        {
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass) || (scope != null && !scope.Contains(id.Handle.Value)))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (RoomReader.TryRead(tr, reference) != null || FurnitureStore.TryRead(tr, reference) != null)
                {
                    yield return reference;
                }
            }
        }
    }
}
