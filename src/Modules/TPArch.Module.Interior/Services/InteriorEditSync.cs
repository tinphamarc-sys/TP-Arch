using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Đồng bộ phòng / đồ nội thất sửa bằng lệnh AutoCAD trong phiên (ADR-0011 I6). Tag phòng dời, xoay, lật, phóng: đọc ra người dùng chỉ chỉnh chữ, dời cả phòng, hay mang tên sang phòng khác (Core
    /// <see cref="RoomTagMoves"/>), tư thế người dùng để thì giữ; COPY → phòng mới (mã mới); xóa tag → cos của nó mất theo, OOPS / dán lại thì có lại. EATTEDIT / Properties sửa TEN_PHONG, SO_PHONG,
    /// vật liệu, cao trần, TEN / RONG / SAU (đồ dựng sẵn) → dữ liệu (sai → giữ chữ + báo); dời / xoay đồ → chỉ đóng vân tay mới. Bộ theo dõi dùng chung: <see cref="EditSync"/>.
    /// </summary>
    internal static class InteriorEditSync
    {
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            foreach (BlockReference reference in Items(tr, db, scope))
            {
                if (!(Fingerprints.Read(tr, reference) is BimFingerprint stored))
                {
                    continue;
                }

                BimFingerprint actual = Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind);
                if (stored.Handle != reference.Handle.Value || Changes(stored, actual).Count > 0 || (stored.Kind == BimKinds.Furniture && ToolBlocks.DynamicChanges(stored, actual).Count > 0)
                    || (IsBack(db, reference, stored) && RoomReader.Stored(tr, reference) is Room room && (RoomRenderer.HasRemovedLevelMark(db, room) || RoomTables.Any(tr, db))))
                {
                    return true;
                }
            }

            string last = EditSync.LastCommand(db);
            return ErasedTags(tr, db, scope).Any(t => ((EditSync.IsErase(last) || EditSync.IsBreakUp(last)) && RoomRenderer.HasLevelMark(tr, db, t.Tag, t.Room)) || RoomTables.Any(tr, db));
        }

        public static List<string> Sync(Transaction tr, Database db, ProjectSettings settings, ICollection<long>? scope)
        {
            var messages = new List<string>();
            var timer = new SyncTimer();
            bool tables = false; // chỉ dời tag phòng trong phòng: diện tích / tên không đổi → không vẽ lại bảng thống kê
            var rooms = new RoomRenderer(tr, db, settings);
            var around = new RoomSurroundings(tr, db, Tracer(db, settings));
            bool? alone = null;

            string last = EditSync.LastCommand(db);
            foreach ((BlockReference tag, Room gone) in ErasedTags(tr, db, scope))
            {
                if (EditSync.IsErase(last) || EditSync.IsBreakUp(last))
                {
                    RoomRenderer.ReleaseLevelMark(tr, db, tag, gone, EditSync.IsErase(last));
                }

                tables = true;
            }

            foreach (BlockReference reference in Items(tr, db, scope).ToList())
            {
                if (!(Fingerprints.Read(tr, reference) is BimFingerprint stored))
                {
                    continue; // vẽ trước I6 — chuyển ở lần vẽ lại sau
                }

                BimFingerprint actual = Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind);
                List<FieldChange> fields = Changes(stored, actual);
                List<FieldChange> dynamic = stored.Kind == BimKinds.Furniture ? ToolBlocks.DynamicChanges(stored, actual) : new List<FieldChange>();
                bool copy = stored.Handle != reference.Handle.Value, back = IsBack(db, reference, stored);
                if (!copy && !back && fields.Count == 0 && dynamic.Count == 0)
                {
                    continue;
                }

                List<FieldChange> edits = fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
                if (RoomReader.Stored(tr, reference) is Room room)
                {
                    IReadOnlyList<Vector2> before = room.Points;
                    if (RoomPose.Carry(tr, reference, room, stored) is Func<Vector2, Vector2> map)
                    {
                        alone ??= OnlyLabels(tr, db, scope);
                        if (RoomTagMoves.Apply(room, map, copy, alone.Value, around) == RoomTagResult.Outside)
                        {
                            messages.Add(copy ? $"phòng {room.Name}: quanh tên phòng chưa có tường kín — giữ biên cũ" : $"phòng {room.Name}: tên phòng đang ở ngoài phòng — diện tích giữ nguyên");
                        }

                        timer.Step("bien");
                    }

                    InteriorSyncResult result = InteriorSync.ApplyRoom(room, edits);
                    Report(messages, result, "phòng " + room.Name, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count && !copy && !back)
                    {
                        continue; // chữ không đọc được → giữ chữ người dùng gõ, không vẽ đè
                    }

                    tables |= copy || back || edits.Count > 0 || before.Count != room.Points.Count || (before.Count >= 3 && !RoomRules.SameBoundary(before, room.Points));
                    rooms.Update((BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true), room, scope: scope);
                    EditSync.ForgetRestored(db, reference.Handle.Value);
                    timer.Step("ve");
                    continue;
                }

                var writable = (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true);
                if (FurnitureStore.TryRead(tr, writable) is Furniture item)
                {
                    tables = true;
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
            if (RoomWallFollower.Notes(db).Any)
            {
                tables |= RoomWallFollower.Run(tr, db, rooms, around, messages); // kéo cả tường lẫn tên phòng: phòng bên cạnh cũng xong trong bước này
                timer.Step("tuong");
            }

            if (tables)
            {
                RoomTables.UpdateAll(tr, db, settings);
                ToolBlocks.PurgeOrphans(tr, db, InteriorObjects.RoomPrefix); // tag vừa xóa còn OOPS được → định nghĩa ở lại (EditSync.MayComeBack)
                timer.Step("bang");
            }

            timer.Log(tables ? "Đồng bộ phòng / nội thất" : "Đồng bộ phòng (chỉ dời tag)");
            return messages;
        }

        /// <summary>Những gì khác vân tay đáng đồng bộ; tag phòng tính cả SCALE (cos dưới tag phóng theo).</summary>
        private static List<FieldChange> Changes(BimFingerprint stored, BimFingerprint actual)
        {
            List<FieldChange> fields = ToolBlocks.RelevantChanges(stored, actual);
            if (stored.Kind == BimKinds.Room)
            {
                fields.AddRange(ChangeScanner.Diff(stored, actual).Where(f => f.Field == ChangeFields.Scale));
            }

            return fields;
        }

        /// <summary>Tag phòng vừa được OOPS đưa lại.</summary>
        private static bool IsBack(Database db, BlockReference reference, BimFingerprint stored) => stored.Kind == BimKinds.Room && EditSync.WasRestored(db, reference.Handle.Value);

        /// <summary>Tag phòng vừa mất hẳn (xóa, EXPLODE, đóng block…); cắt rồi dán lại trong cùng lượt → phòng vẫn còn, không tính.</summary>
        private static List<(BlockReference Tag, Room Room)> ErasedTags(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new List<(BlockReference Tag, Room Room)>();
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            foreach (long handle in scope ?? Array.Empty<long>())
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && id.IsErased && id.ObjectClass.IsDerivedFrom(referenceClass)
                    && tr.GetObject(id, OpenMode.ForRead, true) is BlockReference tag && RoomReader.Erased(tr, tag) is Room room)
                {
                    result.Add((tag, room));
                }
            }

            if (result.Count > 0)
            {
                var living = new HashSet<string>(RoomReader.All(tr, db).Select(r => r.Room.Id), StringComparer.Ordinal);
                result.RemoveAll(t => living.Contains(t.Room.Id));
            }

            return result;
        }

        /// <summary>Cả lượt sửa này người dùng chỉ đụng tới chữ (tên phòng, cos) và nét len / phào → tường, nét CAD của phòng chắc chắn không đi cùng.</summary>
        private static bool OnlyLabels(Transaction tr, Database db, ICollection<long>? scope)
        {
            if (scope is null)
            {
                return false; // gõ lệnh đồng bộ tay: không biết đã sửa gì
            }

            foreach (long handle in EditSync.Touched(db))
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                {
                    continue;
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                bool label = obj is BlockReference reference
                    ? RoomReader.Stored(tr, reference) != null || RoomLevelMarkStorage.TryRead(EnvelopeStore.Read(tr, reference)) != null
                    : MoldingEntities.IsCarrier(obj) || MoldingEntities.PartOwner(obj) != 0;
                if (!label)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Dò vùng kín của nét CAD quanh điểm (như lệnh BOUNDARY) — cần màn hình của bản vẽ đang mở.</summary>
        private static Func<Vector2, List<Vector2>?>? Tracer(Database db, ProjectSettings settings)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            return doc is null || doc.Database != db ? (Func<Vector2, List<Vector2>?>?)null
                : point => Commands.RoomCommands.TraceCadBoundary(doc.Editor, settings, point.ToPoint3d().TransformBy(doc.Editor.CurrentUserCoordinateSystem.Inverse()))?.Points;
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
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass) || (scope != null && !scope.Contains(id.Handle.Value)))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (RoomReader.Stored(tr, reference) != null || FurnitureStore.TryRead(tr, reference) != null)
                {
                    yield return reference;
                }
            }
        }
    }
}
