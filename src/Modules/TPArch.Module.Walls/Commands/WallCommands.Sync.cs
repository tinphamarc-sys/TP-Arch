using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    public sealed partial class WallCommands
    {
        /// <summary>
        /// TPA_OPENING_SYNC — đưa dữ liệu tường theo các block cửa / tường người dùng vừa sửa bằng lệnh AutoCAD (ADR-0011 I3, I4): cửa — dời /
        /// xoay / lật / sửa thuộc tính MA_KIEU · RONG · CAO · CAO_DO, COPY (thêm cửa), ERASE (bỏ cửa), block cửa mồ côi (xóa); tường — dời / copy
        /// (vẽ lại, cửa đi theo, bản sao thành tường mới), sửa đỉnh nét tim (W5a), vùng gộp bị kéo (W4); thông số tường chỉ sửa bằng tool (ADR-0021). Sửa
        /// không hợp lệ → về như cũ + báo. <see cref="OpeningSyncWatcher"/> tự gửi bản _AUTO lúc rảnh (chỉ đồng bộ đối tượng vừa sửa trong
        /// phiên); gõ tay = đồng bộ cả bản vẽ (kể cả sửa sẵn trong file đối tác — muốn xem trước thì dùng tab Đối tác → "Quét file đang mở").
        /// </summary>
        [CommandMethod(WallCommandNames.OpeningSync, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SyncOpenings() => RunSync(null);

        /// <summary>TPA_OPENING_SYNC_AUTO — <see cref="OpeningSyncWatcher"/> gửi: chỉ các đối tượng vừa sửa (không còn phạm vi → bỏ qua).</summary>
        [CommandMethod(WallCommandNames.OpeningSyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncOpeningsAuto()
        {
            Database? db = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : OpeningSyncWatcher.TakeScope(db);
            if (scope != null)
            {
                RunSync(scope);
            }
        }

        private static void RunSync(HashSet<long>? scope)
        {
            Run("đồng bộ cửa", (doc, ed, settings) =>
            {
                Database db = doc.Database;

                // Đổi MA_KIEU sang kiểu dùng block thư viện → nạp block trước (ngoài transaction), như lệnh đặt cửa.
                var messages = new List<string>();
                List<DoorType> types = db.Run(tr => DoorTypeStore.Read(tr, db, settings, out _));
                foreach (DoorType type in types)
                {
                    DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, messages);
                }

                int redrawn = 0;
                int placedDoors = 0;
                var movedDoors = new HashSet<ObjectId>(); // cửa đứng riêng vừa dời / chép
                bool newTypes = false;
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    redrawn = Sync(tr, db, r, scope, types, messages, movedDoors, out newTypes, out placedDoors);
                });
                EditSync.ForgetRestored(db);
                if (newTypes)
                {
                    WallsRuntime.Types?.Refresh(); // kiểu tường tự tạo theo bề dày kéo tay
                }

                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }

                PrintWarnings(ed, renderer.Warnings);
                if (redrawn > 0)
                {
                    AutoJoin(ed, db, settings, movedDoors);
                }
                else if (placedDoors > 0)
                {
                    AttachStandingDoors(ed, db, settings, movedDoors); // MOVE / COPY cửa đứng riêng lên tường
                    UpdateSchedules(db, settings);
                }
            });
        }

        /// <summary>Thân lệnh đồng bộ (trong MỘT transaction); trả số tường đã vẽ lại.</summary>
        private static int Sync(Transaction tr, Database db, WallRenderer renderer, ICollection<long>? scope, List<DoorType> types, List<string> messages, ICollection<ObjectId> movedDoors,
            out bool newTypes, out int placedDoors)
        {
            newTypes = false;

            // Cửa trên nét CAD (spec door-free-place phần 2): xóa → nét liền lại; dời / xoay / đổi rộng → trả nét, cắt lại chỗ mới; COPY → bản chép tự cắt.
            placedDoors = RawDoorCutter.Sync(tr, db, renderer, scope, movedDoors, out int keptLines);
            if (keptLines > 0)
            {
                messages.Add($"giữ {keptLines} nét tường bạn đã sửa (không nối lại)");
            }

            // Nét tim ẩn (người dùng chốt 01/12): bấm vào tường (vùng gộp) rồi Delete → AutoCAD xóa VÙNG; tool xóa đúng tường đã bấm (nét tim + cửa của nó), vùng dựng lại.
            bool wallErased = false;
            if (WallSelectionWatcher.TakePendingErase(db) is (HashSet<long> pickedRegions, long pickedWall)
                && pickedRegions.Any(h => db.TryGetObjectId(new Handle(h), out ObjectId region) && region.IsErased)
                && db.TryGetObjectId(new Handle(pickedWall), out ObjectId carrierId) && !carrierId.IsErased)
            {
                DBObject carrier = tr.GetObject(carrierId, OpenMode.ForWrite);
                string name = string.Empty;
                if (WallEntities.TryRead(tr, carrier, out Wall gone))
                {
                    name = gone.Name;
                    WallRenderer.Remember(gone); // Ctrl+X rồi Ctrl+V
                    renderer.TouchLevel(carrier.OwnerId, gone.LevelId);
                }

                carrier.Erase();
                scope?.Add(pickedWall);
                wallErased = true;
                messages.Add(name.Length > 0 ? $"đã xóa tường {name}" : "đã xóa tường");
            }

            List<WallItem> walls = WallSelection.All(tr, db, messages);
            Dictionary<long, WallItem> byHandle = walls.ToDictionary(w => w.Id.Handle.Value);

            Dictionary<long, DoorRefState> doors = OpeningRefScanner.All(tr, db).ToDictionary(d => d.Id.Handle.Value);
            var dirty = new HashSet<long>();
            var erase = new HashSet<ObjectId>();
            List<WallType>? wallTypes = null;

            // 0. Vùng gộp tường bị kéo grip / STRETCH / MOVE / ROTATE / ERASE / COPY bằng lệnh AutoCAD (W4, ADR-0021).
            var created = new List<(Wall Wall, ObjectId Space)>();
            var removedWalls = new HashSet<long>();
            var copySources = new HashSet<long>();
            var pasted = new HashSet<string>(StringComparer.Ordinal); // mã tường đã xóa được dán lại (cửa dán kèm do tường mới tự vẽ)
            SyncRegions(tr, db, renderer, scope, walls, dirty, messages, ref wallTypes, ref newTypes, wallErased, created, removedWalls, copySources, pasted);
            foreach (long handle in removedWalls)
            {
                dirty.Remove(handle);
                WallRenderer.Remember(byHandle[handle].Wall); // Ctrl+X rồi Ctrl+V
                byHandle.Remove(handle);
                walls.RemoveAll(w => w.Id.Handle.Value == handle);
                renderer.Erase((Entity)tr.GetObject(db.TryGetObjectId(new Handle(handle), out ObjectId gone) ? gone : ObjectId.Null, OpenMode.ForWrite, false, true));
                foreach (long door in doors.Keys.Where(d => db.TryGetObjectId(new Handle(d), out ObjectId doorId) && doorId.IsErased).ToList())
                {
                    doors.Remove(door);
                }
            }

            // 0b. Nét tim bị sửa đỉnh bằng grip / PEDIT / Properties (W5a — người dùng chốt 11/11: nét tim mới = đường vẽ, cửa giữ chỗ). Sau vùng gộp: STRETCH bắt cả
            // vùng lẫn nét tim → vùng áp trước, nét tim còn khác mới áp tiếp. Không áp được → vẽ lại đưa nét tim về như cũ + báo.
            foreach (WallItem item in walls.Where(w => OpeningRefScanner.InScope(scope, w.Id.Handle.Value)))
            {
                if (!(OpeningRefScanner.AxisEdit(tr, item) is WallAxisEditResult edit) || edit.Unchanged)
                {
                    continue;
                }

                dirty.Add(item.Id.Handle.Value);
                if (edit.Failed)
                {
                    messages.Add($"{edit.Reason.TrimEnd('.')} — trả nét tim về như cũ");
                    continue;
                }

                item.Wall = edit.Updated!;
                messages.Add($"cập nhật tường {item.Wall.Name} theo nét tim đã sửa");
                messages.AddRange(edit.Notes);
            }

            // Nét tim tường nét rời bị ERASE bằng lệnh AutoCAD (ADR-0021) → dựng lại vùng gộp của không gian đó; gõ lệnh tay → mọi không gian (tầng có vùng sửa tay
            // chưa hiểu vẫn giữ hình — renderer.Keep).
            if (scope is null)
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId blockId in table)
                {
                    renderer.TouchSpace(blockId);
                }
            }
            else
            {
                foreach (long handle in scope)
                {
                    if (OpeningRefScanner.IsErasedCarrier(db, handle) && db.TryGetObjectId(new Handle(handle), out ObjectId erased))
                    {
                        renderer.TouchSpace(tr.GetObject(erased, OpenMode.ForRead, true).OwnerId, force: true);
                    }
                }
            }
            // COPY tường (kể cả kèm cửa / dán tại chỗ): tường bản sao tự sinh cửa khi vẽ lại; bản sao cửa của tường gốc → chỉ xóa.
            foreach (WallItem item in walls.Where(w => OpeningRefScanner.InScope(scope, w.Id.Handle.Value)))
            {
                HashSet<long> foreign = OpeningRefScanner.ForeignWalls(item, doors);
                if (foreign.Count > 0)
                {
                    copySources.UnionWith(foreign);
                    dirty.Add(item.Id.Handle.Value);
                }
            }

            // Bản sao nét tim (COPY tại chỗ / PASTEORIG, tường không cửa): vẽ lại → tường mới (Update gọi MakeCopy).
            foreach (WallItem item in walls.Where(w => OpeningRefScanner.InScope(scope, w.Id.Handle.Value) && OpeningRefScanner.IsCarrierCopy(tr, w)))
            {
                dirty.Add(item.Id.Handle.Value);
            }

            var movedWalls = new HashSet<long>(walls
                .Where(w => OpeningRefScanner.InScope(scope, w.Id.Handle.Value) && OpeningRefScanner.IsMoved(tr, w))
                .Select(w => w.Id.Handle.Value));

            // 1. Block cửa bị xóa → bỏ lỗ mở (nhớ lại: MIRROR / dán có thể tạo bản mới rồi xóa bản gốc → bản mới thay chỗ bản gốc).
            var removed = new Dictionary<string, WallOpening>(StringComparer.Ordinal);
            foreach (WallItem item in walls)
            {
                foreach (string openingId in OpeningRefScanner.DeletedOpenings(db, item.Wall, scope))
                {
                    WallOpening? gone = item.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
                    if (gone != null)
                    {
                        WallRenderer.RememberDoor(item.Wall, gone); // Ctrl+X rồi Ctrl+V, OOPS
                        item.Wall.Openings.Remove(gone);
                        removed[Key(item.Id.Handle.Value, openingId)] = gone;
                    }

                    item.Wall.OpeningRefs.Remove(openingId);
                    dirty.Add(item.Id.Handle.Value);
                }

                if (movedWalls.Contains(item.Id.Handle.Value))
                {
                    dirty.Add(item.Id.Handle.Value); // tường dời / xoay / lật → vẽ lại về gốc (cửa đi theo, vân tay mới)
                }
            }

            // 1b. Block tường CŨ (I4, bản vẽ chưa chuyển): bản COPY → tường mới; sửa thuộc tính MA_KIEU / DAY / CAO / CAO_DO_CHAN → KHÔNG áp nữa (ADR-0021: thông số tường
            // chỉ sửa bằng tool — W5 dọn I4) — vẽ lại chuyển tường sang nét tim + vùng gộp, thuộc tính về như dữ liệu.
            foreach (WallItem item in walls.Where(w => OpeningRefScanner.InScope(scope, w.Id.Handle.Value)))
            {
                (BimFingerprint Stored, BimFingerprint Actual)? state = OpeningRefScanner.WallState(tr, item);
                if (!state.HasValue)
                {
                    continue;
                }

                if (state.Value.Stored.Handle != state.Value.Actual.Handle)
                {
                    dirty.Add(item.Id.Handle.Value); // WallRenderer.Update cấp mã mới cho bản sao
                    continue;
                }

                if (OpeningRefScanner.WallAttributeChanges(state.Value.Stored, state.Value.Actual).Count > 0)
                {
                    dirty.Add(item.Id.Handle.Value);
                    messages.Add($"tường {item.Wall.Name}: thông số tường chỉ sửa bằng tool (bảng sửa tường) — thuộc tính trả về như cũ, tường chuyển sang dạng nét rời");
                }
            }

            // Cửa rời tường mà không xóa thứ người dùng vừa đặt (AGENTS mục 29): block cửa thành cửa tự do ngay tại chỗ; block cũ chỉ bỏ khi phải thay bằng block mới.
            int stood = 0;
            bool Stand(DoorRefState door, LooseDoor loose, bool pulled)
            {
                ObjectId placed = MakeStanding(tr, db, renderer, door, loose, pulled);
                if (placed.IsNull)
                {
                    return false;
                }

                stood++;
                if (placed == door.Id)
                {
                    erase.Remove(door.Id);
                }
                else
                {
                    erase.Add(door.Id);
                }

                return true;
            }

            // Cửa dán / chép ngoài tường gốc, OOPS đưa lại: vào tường trúng chỗ, không có → cửa đứng riêng (không còn biết thông số cửa → block thường).
            void Orphan(DoorRefState door, WallOpening? opening, WallItem? owner)
            {
                if ((!door.IsCopy && !EditSync.WasRestored(db, door.Id.Handle.Value)) || pasted.Contains(door.Link.WallId))
                {
                    erase.Add(door.Id);
                    return;
                }

                Wall? from = owner?.Wall;
                bool home = opening is null; // tường gốc không còn cửa này → cũng nhận được
                if (opening is null && WallRenderer.WithGoneDoor(door.Link.WallId, door.Link.OpeningId) is Wall before)
                {
                    from = before; // cắt rồi dán, OOPS: tường đã bỏ cửa nhưng tool còn nhớ
                    opening = before.Openings.First(o => o.Id == door.Link.OpeningId);
                }

                LooseDoor? loose = opening is null || from is null || door.Stored is null ? null : StandingDoors.Loosen(from, opening, null, door.Stored, door.Actual);
                if (loose != null && door.IsCopy)
                {
                    loose.Door.Opening.Id = Guid.NewGuid().ToString("D"); // bản chép là cửa mới
                }

                if (Rehost(tr, door, loose, owner, walls, types, dirty, home))
                {
                    erase.Add(door.Id);
                    return;
                }

                if (loose != null && Stand(door, loose, false))
                {
                    messages.Add($"{DoorLabel(opening!)} đứng riêng — có chỗ trên tường là tự gắn");
                    return;
                }

                erase.Remove(door.Id);
                EnvelopeStore.StripData(tr, tr.GetObject(door.Id, OpenMode.ForWrite, false, true));
                messages.Add("cửa dán / chép không nằm trên tường — để thành block thường");
            }

            // 2. Từng block cửa vừa sửa.
            foreach (DoorRefState door in doors.Values)
            {
                if (!OpeningRefScanner.InScope(scope, door.Id.Handle.Value) && !OpeningRefScanner.InScope(scope, door.Link.WallHandle))
                {
                    continue;
                }

                if (!byHandle.TryGetValue(door.Link.WallHandle, out WallItem? owner))
                {
                    if (!OpeningRefScanner.IsUnreadableWall(tr, db, door.Link.WallHandle))
                    {
                        Orphan(door, null, null); // tường gốc không còn
                    }

                    continue; // tường đọc lỗi → giữ nguyên cửa (không mất dữ liệu)
                }

                if (owner.Wall.Id != door.Link.WallId)
                {
                    Orphan(door, null, null); // trùng số hiệu với tường của bản vẽ khác (cửa dán từ file khác)
                    continue;
                }

                long wallHandle = owner.Id.Handle.Value;
                WallOpening? opening = owner.Wall.Openings.FirstOrDefault(o => o.Id == door.Link.OpeningId);
                bool revived = false;
                if (opening is null && door.IsCopy && removed.TryGetValue(Key(wallHandle, door.Link.OpeningId), out WallOpening? source))
                {
                    // Bản gốc đã xóa, còn bản mới → coi như dời / lật cửa gốc.
                    removed.Remove(Key(wallHandle, door.Link.OpeningId));
                    owner.Wall.Openings.Add(source);
                    opening = source;
                    revived = true;
                }

                if (opening is null)
                {
                    Orphan(door, null, owner); // cửa gốc không còn trong tường
                    continue;
                }

                if (door.Stored is null)
                {
                    continue;
                }

                if (door.IsCopy)
                {
                    erase.Add(door.Id); // vẽ lại tường sinh block cửa chuẩn (cả cho bản sao)
                    dirty.Add(wallHandle);
                }

                if (door.IsCopy && !revived)
                {
                    if (copySources.Contains(wallHandle))
                    {
                        continue; // cửa đi kèm tường bản sao
                    }

                    OpeningSyncResult copy = OpeningSync.AddCopy(owner.Wall, opening, CopyPoint(owner.Wall, opening, door.Stored, door.Actual));
                    if (!copy.Ok)
                    {
                        // Bản chép nằm ngoài tường gốc: vào tường khác nếu trúng, không thì để lại thành block thường (02/12 — không xóa thứ người dùng vừa chép).
                        Orphan(door, opening, owner);
                        continue;
                    }

                    // Bản sao lật / xoay 180° (MIRROR giữ bản gốc) → hướng mở theo bản sao.
                    WallOpening added = owner.Wall.Openings[owner.Wall.Openings.Count - 1];
                    List<FieldChange> turn = OpeningRefScanner.RelevantChanges(door.Stored, door.Actual)
                        .Where(f => f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror).ToList();
                    OpeningSyncResult turned = OpeningSync.Apply(owner.Wall, added, turn, door.Stored, door.Actual, types);
                    messages.Add($"thêm cửa (bản sao) vào tường {owner.Wall.Name}");
                    messages.AddRange(turned.Errors.Select(e => $"bản sao cửa: {e} — giữ hướng như bản gốc"));
                    continue;
                }

                List<FieldChange> fields = OpeningRefScanner.RelevantChanges(door.Stored, door.Actual);
                if (movedWalls.Contains(wallHandle))
                {
                    // Dời / xoay / lật tường cùng cửa: cửa đi theo tường (vẽ lại) — chỉ giữ phần sửa thuộc tính / tham số động.
                    fields.RemoveAll(f => !f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)
                        && !f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase));
                }

                if (fields.Count == 0)
                {
                    continue;
                }

                OpeningSyncResult result = OpeningSync.Apply(owner.Wall, opening, fields, door.Stored, door.Actual, types);
                string label = DoorLabel(opening);
                if (result.Ok)
                {
                    dirty.Add(wallHandle);
                    messages.AddRange(new[] { $"cập nhật {label} trên tường {owner.Wall.Name}" }.Concat(result.Notes));
                    continue;
                }

                // Chữ sai nhưng chỗ đặt vẫn hợp lệ → áp phần dời / xoay / lật / co giãn, giữ chữ người dùng gõ.
                List<FieldChange> pose = fields.Where(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror
                    || f.Field == ChangeFields.Scale).ToList();
                if (pose.Count > 0 && pose.Count < fields.Count && OpeningSync.Apply(owner.Wall, opening, pose, door.Stored, door.Actual, types).Ok)
                {
                    dirty.Add(wallHandle);
                    messages.AddRange(result.Errors.Select(e => $"{label}: {e} — chỉ áp chỗ đặt"));
                    continue;
                }

                if (pose.Count > 0)
                {
                    // Người dùng dời / xoay / SCALE cửa tới chỗ tường cũ không chứa được (02/12 — không trả về chỗ cũ): tường khác chứa được → cửa của tường đó; không → cửa rời tường, ô cửa khép
                    // lại, block đứng nguyên chỗ người dùng đặt và VẪN LÀ CỬA (giữ mã, kiểu, mẫu, mini panel): kéo ra hẳn ngoài tường (10/12), chạm cửa khác, quá đầu tường, xoay lệch →
                    // đứng riêng; đưa vào chỗ trống trên tường là tự gắn lại (24/12).
                    LooseDoor? loose = StandingDoors.Loosen(owner.Wall, opening, result.Wanted, door.Stored, door.Actual);
                    owner.Wall.Openings.Remove(opening);
                    owner.Wall.OpeningRefs.Remove(opening.Id);
                    dirty.Add(wallHandle);
                    if (Rehost(tr, door, loose, owner, walls, types, dirty))
                    {
                        erase.Add(door.Id); // tường mới tự vẽ cửa của nó
                        messages.Add($"{label} chuyển sang tường khác");
                    }
                    else if (loose != null && Stand(door, loose, result.Detached))
                    {
                        messages.Add($"{label} rời tường {owner.Wall.Name}, đứng riêng — " + (result.Detached ? "kéo lại vào tường là tự gắn" : "có chỗ trên tường là tự gắn"));
                    }
                    else
                    {
                        erase.Remove(door.Id);
                        EnvelopeStore.StripData(tr, tr.GetObject(door.Id, OpenMode.ForWrite, false, true));
                        messages.Add($"{label} rời khỏi tường {owner.Wall.Name} — để thành block thường (Nhận nuôi để gắn lại vào tường)");
                    }

                    continue;
                }

                messages.AddRange(result.Errors.Select(e => $"{label}: {e} — giữ chữ bạn gõ, chưa áp")); // thuộc tính không đọc được: không vẽ đè
            }

            foreach (WallOpening gone in removed.Values)
            {
                messages.Add($"bỏ cửa {gone.Name} đã xóa");
            }

            foreach (ObjectId id in erase.Where(i => !i.IsErased))
            {
                tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
            }

            foreach (long handle in dirty)
            {
                WallItem item = byHandle[handle];
                renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
            }

            foreach ((Wall wall, ObjectId space) in created)
            {
                renderer.Create(wall, space);
            }

            placedDoors += stood;
            return dirty.Count + created.Count + removedWalls.Count;
        }

        private static string DoorLabel(WallOpening opening) => opening.Name.Length > 0 ? opening.Name : "cửa";

        /// <summary>
        /// Đưa cửa <paramref name="door"/> vào tường khác ở chỗ người dùng vừa đặt: còn dữ liệu cửa (<paramref name="loose"/>) → giữ mã ô cửa, bản lề, phía mở đúng như đang thấy (Core
        /// <see cref="StandingDoors.Attach"/>); block dán không còn dữ liệu cửa gốc → như nhận nuôi (<see cref="DoorAdoption"/>). <paramref name="home"/> = tường gốc cũng nhận (nó không
        /// còn cửa này). false = không nằm trên tường nào / không đủ chỗ.
        /// </summary>
        private static bool Rehost(Transaction tr, DoorRefState door, LooseDoor? loose, WallItem? owner, List<WallItem> walls, List<DoorType> types, HashSet<long> dirty, bool home = false)
        {
            ObjectId space = tr.GetObject(door.Id, OpenMode.ForRead, false, true).OwnerId;
            List<WallItem> others = walls.Where(w => (home || !ReferenceEquals(w, owner)) && !w.Wall.IsFree && tr.GetObject(w.Id, OpenMode.ForRead).OwnerId == space
                && (owner is null || (w.Wall.LevelId ?? string.Empty) == (owner.Wall.LevelId ?? string.Empty))).ToList();
            if (loose != null)
            {
                if (StandingDoors.Attach(others.Select(w => w.Wall).ToList(), loose.Door, loose.Placed, out int host, turn: true) != StandingAttach.Attached)
                {
                    return false;
                }

                dirty.Add(others[host].Id.Handle.Value);
                return true;
            }

            AdoptedDoor? adopted = DoorAdoption.Read(door.Actual, types, WallsRuntime.Library.Load().Models, WallsRuntime.CurrentOpening(WallsRuntime.Settings.GetCurrent()));
            if (adopted is null)
            {
                return false;
            }

            int? index = DoorAdoption.FindWall(others.Select(w => w.Wall).ToList(), adopted.Center);
            if (!index.HasValue || !DoorAdoption.Add(others[index.Value].Wall, adopted).Ok)
            {
                return false;
            }

            dirty.Add(others[index.Value].Id.Handle.Value);
            return true;
        }

        /// <summary>
        /// Vùng gộp bị sửa (W4): kéo grip / STRETCH / MOVE / ROTATE → tường theo hình mới (Core <see cref="WallRegionApply"/>); không hiểu → GIỮ hình, cảnh báo (người dùng
        /// chốt 10/11); ERASE / COPY vùng → vẽ lại vùng từ tường (tường không đổi). Nét tim dời cùng lúc → theo nét tim (vùng vẽ lại).
        /// </summary>
        private static void SyncRegions(Transaction tr, Database db, WallRenderer renderer, ICollection<long>? scope, List<WallItem> walls,
            HashSet<long> dirty, List<string> messages, ref List<WallType>? wallTypes, ref bool newTypes, bool wallErased,
            List<(Wall Wall, ObjectId Space)> created, HashSet<long> removed, HashSet<long> copySources, HashSet<string> pasted)
        {
            (Dictionary<long, List<Vector2>> Picks, HashSet<long> Windowed)? eraseSelection = WallSelectionWatcher.TakeErase(db);
            List<RegionState> regions = WallRegionScanner.Find(tr, db, scope);
            if (regions.Count == 0)
            {
                return;
            }

            wallTypes ??= WallTypeStore.Read(tr, db, WallsRuntime.Settings.GetCurrent(), out _);

            // Tường theo không gian + tầng (vùng chỉ gồm tường cùng không gian, cùng tầng — mã tường trùng ở không gian khác / bản COPY chưa đồng bộ không lẫn).
            var owner = new Dictionary<long, ObjectId>();
            foreach (WallItem item in walls)
            {
                owner[item.Id.Handle.Value] = tr.GetObject(item.Id, OpenMode.ForRead).OwnerId;
            }

            var edited = new HashSet<long>(regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && r.Changed).Select(r => r.Outer));
            // Chép / xóa vùng tường bằng lệnh AutoCAD (02/12 — tự do): chép = tường mới, xóa = xóa tường (Delete khi đang chọn MỘT tường: chỉ tường đó, đã xử lý ở trên).
            List<RegionState> touched = regions.Where(r => r.Change != RegionChange.Edited).ToList();
            if (touched.Count > 0)
            {
                foreach (RegionState region in touched)
                {
                    renderer.TouchLevel(region.Space, region.Level);
                }

                SyncTouched(tr, renderer, WallRegionScanner.Touched(tr, db, scope), walls, owner, wallTypes, ref newTypes, wallErased, eraseSelection, dirty, created, removed, copySources, pasted,
                    messages);
                walls = walls.Where(w => !removed.Contains(w.Id.Handle.Value)).ToList();
            }

            // Lượt 1: vùng LÕI. Lượt 2: vùng TRÁT (W5b — kéo mặt trát = đổi bề dày trát), chỉ cho tường lõi không đổi (STRETCH bắt cả lõi lẫn trát ở đầu tường → lõi
            // quyết định, trát vẽ lại theo dữ liệu); tường có vùng lõi không hiểu / nét tim dời → vùng trát của nó cũng giữ hình.
            var blocked = new HashSet<string>(StringComparer.Ordinal); // tường có mảnh vùng không áp được — vùng khác không được đổi tường đó
            var applied = new HashSet<string>(StringComparer.Ordinal);
            foreach (bool finishPass in new[] { false, true })
            {
                var results = new List<(RegionState Region, List<WallItem> Owners, WallRegionApplyResult Result)>();
                foreach (RegionState region in regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && edited.Contains(r.Outer)
                    && WallRegions.IsFinishKey(r.Data!.Key) == finishPass))
                {
                    var ids = new HashSet<string>(region.Data!.WallIds, StringComparer.Ordinal);
                    List<WallItem> owners = walls.Where(w => ids.Contains(w.Wall.Id) && owner[w.Id.Handle.Value] == region.Space
                        && (w.Wall.LevelId ?? string.Empty) == region.Level).ToList();
                    if (owners.Any(w => OpeningRefScanner.IsMoved(tr, w) || OpeningRefScanner.IsCarrierCopy(tr, w)))
                    {
                        renderer.TouchLevel(region.Space, region.Level); // nét tim dời / chép cùng lúc → tường theo nét tim
                        blocked.UnionWith(region.Data.WallIds);
                        continue;
                    }

                    // Tường còn mảnh ở vùng khác (cùng loại) KHÔNG bị sửa (cửa / cột chia tường) → chỉ kéo đầu được.
                    var shared = new HashSet<string>(region.Neighbours.Where(n => !edited.Contains(n.Key)).SelectMany(n => n.Value), StringComparer.Ordinal);
                    wallTypes ??= WallTypeStore.Read(tr, db, WallsRuntime.Settings.GetCurrent(), out _);
                    Dictionary<string, Wall> byId = owners.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Wall, StringComparer.Ordinal);
                    // Tường trong vùng trát đã đổi lõi ở lượt 1 → bỏ qua cạnh của chúng (tầng vẽ lại), vẫn áp mặt trát tường khác.
                    List<string> changedCore = region.Data.WallIds.Where(applied.Contains).ToList();
                    results.Add((region, owners, finishPass
                        ? WallRegionApply.ApplyFinish(region.Data, region.Current, byId, wallTypes, shared, changedCore)
                        : WallRegionApply.Apply(region.Data, region.Current, byId, wallTypes, shared, wallTypes)));
                }

                // Nhiều vùng cùng bị sửa: không hiểu / xung đột / tường đang bị chặn → không áp, chặn lan (Core WallRegionBatch).
                string?[] reasons = WallRegionBatch.Decide(results.Select(r => r.Result).ToList(),
                    results.Select(r => (IReadOnlyCollection<string>)r.Region.Data!.WallIds).ToList(), blocked);
                for (int i = 0; i < results.Count; i++)
                {
                    (RegionState region, List<WallItem> owners, WallRegionApplyResult result) = results[i];
                    if (reasons[i] is string reason && !finishPass && !owners.Any(o => blocked.Contains(o.Wall.Id)))
                    {
                        // Hình bất kỳ (02/12 — sửa tự do): đúng các tường bị sửa thành tường tự do / tường chuẩn mới theo hình người dùng vẽ.
                        List<WallItem> level = walls.Where(w => owner[w.Id.Handle.Value] == region.Space && (w.Wall.LevelId ?? string.Empty) == region.Level).ToList();
                        Dictionary<string, Wall> all = level.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Wall, StringComparer.Ordinal);
                        WallRegionApplyResult free = WallRegionFree.Convert(region.Data!, region.Current, all, wallTypes, w => renderer.Shape(w, region.Space, all.Values));
                        if (!free.Unknown)
                        {
                            foreach (KeyValuePair<string, Wall> updated in free.Updated)
                            {
                                WallItem item = level.First(w => w.Wall.Id == updated.Key);
                                item.Wall = updated.Value;
                                dirty.Add(item.Id.Handle.Value);
                                if (applied.Add(updated.Key))
                                {
                                    messages.Add($"tường {updated.Value.Name} theo hình đã sửa" + (updated.Value.IsFree ? " (tường tự do)" : string.Empty));
                                }
                            }

                            created.AddRange(free.Added.Select(w => (w, region.Space)));
                            removed.UnionWith(level.Where(w => free.Removed.Contains(w.Wall.Id)).Select(w => w.Id.Handle.Value));
                            dirty.ExceptWith(removed);
                            newTypes |= free.TypesChanged;
                            messages.AddRange(free.Notes);
                            renderer.TouchLevel(region.Space, region.Level);
                            continue;
                        }
                    }

                    if (reasons[i] is string)
                    {
                        // Giữ hình người dùng sửa (không vẽ đè) — chỉ vẽ lại khi chính tường đó đổi (WallRenderer.HandEdited).
                        string reason2 = reasons[i]!;
                        string names = string.Join(", ", owners.Select(w => w.Wall.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(4));
                        renderer.Keep(region.Space, region.Level, $"{(finishPass ? "Lớp trát" : "Vùng tường")} {names}: {reason2.TrimEnd('.')}");
                        blocked.UnionWith(region.Data!.WallIds);
                        continue;
                    }

                    foreach (KeyValuePair<string, Wall> updated in result.Updated)
                    {
                        WallItem item = owners.First(w => w.Wall.Id == updated.Key);
                        item.Wall = updated.Value;
                        dirty.Add(item.Id.Handle.Value);
                        if (applied.Add(updated.Key))
                        {
                            messages.Add($"cập nhật tường {updated.Value.Name} theo {(finishPass ? "lớp trát" : "vùng")} đã sửa");
                        }
                    }

                    newTypes |= result.TypesChanged;
                    messages.AddRange(result.Notes);
                }
            }

            if (newTypes)
            {
                WallTypeStore.Write(tr, db, wallTypes);
            }
        }

        /// <summary>
        /// Vùng tường bị CHÉP (COPY / MIRROR giữ gốc / ARRAY / dán) → tường mới đúng chỗ bản chép; bị XÓA → xóa tường (còn mảnh bên kia cửa / cột thì giữ mảnh đó); nét trát bị xóa hết →
        /// mặt đó thôi trát. Nét trát chép riêng → nét AutoCAD thường (người dùng 02/12: không xóa / vẽ lại thứ người dùng vừa làm).
        /// </summary>
        private static void SyncTouched(Transaction tr, WallRenderer renderer, TouchedRegions touched, List<WallItem> walls, Dictionary<long, ObjectId> owner,
            List<WallType> types, ref bool newTypes, bool wallErased, (Dictionary<long, List<Vector2>> Picks, HashSet<long> Windowed)? eraseSelection, HashSet<long> dirty,
            List<(Wall Wall, ObjectId Space)> created, HashSet<long> removed, HashSet<long> copySources, HashSet<string> pasted, List<string> messages)
        {
            var levels = touched.Copies.Select(c => (c.Space, c.Level)).Concat(touched.Erased.Select(e => (e.Space, e.Level))).Distinct().ToList();
            var coreCopied = new HashSet<(ObjectId, string)>(touched.Copies.Select(c => (c.Space, c.Level)));
            foreach ((ObjectId id, ObjectId space, string level) in touched.OtherCopies)
            {
                if (!coreCopied.Contains((space, level)))
                {
                    WallEntities.Untag(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true)); // chép riêng nét trát / lỗ → nét thường
                }
            }

            foreach ((ObjectId space, string level) in levels)
            {
                List<WallItem> items = walls.Where(w => owner[w.Id.Handle.Value] == space && (w.Wall.LevelId ?? string.Empty) == level).ToList();
                Dictionary<string, Wall> all = items.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Wall, StringComparer.Ordinal);
                WallShape Shape(Wall w) => renderer.Shape(w, space, all.Values);
                List<(Wall Wall, WallShape Shape)> shapes;
                try
                {
                    shapes = all.Values.Select(w => (w, Shape(w))).ToList();
                }
                catch (ArgumentException)
                {
                    continue; // có tường dữ liệu hỏng
                }

                List<WallRegion> drawn = WallRegions.Build(shapes.Select(s => WallRegions.PieceOf(s.Wall, s.Shape)));

                // Bản chép: gom theo cùng phép dời; tường có mọi vùng được chép → chép nguyên tường kèm cửa. Nét tim cũng được chép (bản vẽ cũ) → nét tim lo, không tạo hai lần.
                var carrierCopies = new HashSet<string>(items.Where(w => OpeningRefScanner.IsCarrierCopy(tr, w)).Select(w => w.Wall.Id), StringComparer.Ordinal);
                var source = new Dictionary<string, Wall>(all, StringComparer.Ordinal);
                foreach (string id in touched.Copies.SelectMany(c => c.Data.WallIds).Where(id => !source.ContainsKey(id)).Distinct())
                {
                    if (WallRenderer.Gone.TryGetValue(id, out Wall? cut))
                    {
                        source[id] = cut; // Ctrl+X rồi Ctrl+V: tường đã xóa, dán lại
                    }
                }

                var copies = new List<(WallRegion Region, WallRegionEdit Map)>();
                foreach ((ObjectId id, ObjectId _, string _, WallRegionData data, IReadOnlyList<BulgePoint> vertices) in touched.Copies.Where(c => c.Space == space && c.Level == level))
                {
                    WallRegionEdit map = WallRegionEdits.InterpretDrawn(data.Loops[0].ToLoop(), vertices);
                    var region = new WallRegion(data.Key, data.Loops.Select(l => l.ToLoop()).ToList());
                    if (region.WallIds.Any(carrierCopies.Contains))
                    {
                        continue;
                    }

                    if ((map.Moved || map.Unchanged) && region.WallIds.Any(source.ContainsKey))
                    {
                        copies.Add((region, map));
                        pasted.UnionWith(region.WallIds.Where(w => !all.ContainsKey(w)));
                    }
                    else
                    {
                        WallEntities.Untag(tr, (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true)); // bản chép đã biến dạng → polyline thường
                    }
                }

                foreach (List<(WallRegion Region, WallRegionEdit Map)> group in SameMaps(copies))
                {
                    var complete = new HashSet<string>(group.SelectMany(g => g.Region.WallIds).Distinct()
                        .Where(id => drawn.Count(r => r.WallIds.Contains(id)) <= group.Count(g => g.Region.WallIds.Contains(id))), StringComparer.Ordinal);
                    var done = new HashSet<string>(StringComparer.Ordinal);
                    int count = 0;
                    foreach ((WallRegion region, WallRegionEdit map) in group)
                    {
                        WallRegionApplyResult copy = WallRegionFree.Copy(region, p => map.Unchanged ? p : map.Map(p), map.Mirrored, complete, done, source, types, Shape);
                        foreach (Wall fresh in copy.Added)
                        {
                            fresh.LevelId = level; // bản dán mang tầng của vùng dán
                        }

                        created.AddRange(copy.Added.Select(w => (w, space)));
                        newTypes |= copy.TypesChanged;
                        count += copy.Added.Count;
                    }

                    copySources.UnionWith(items.Where(w => complete.Contains(w.Wall.Id)).Select(w => w.Id.Handle.Value));
                    if (count > 0)
                    {
                        messages.Add($"chép {count} tường");
                    }
                }

                if (wallErased)
                {
                    continue; // Delete khi đang chọn một tường
                }

                var here = touched.Erased.Where(e => e.Space == space && e.Level == level).ToList();
                if (here.Count == 0)
                {
                    continue;
                }

                if (!(eraseSelection is (Dictionary<long, List<Vector2>> picks, HashSet<long> windowed)))
                {
                    // Không phải lệnh xóa (EXPLODE, JOIN, OVERKILL… cũng làm mất polyline) → vùng vẽ lại, không xóa tường.
                    messages.Add("vùng tường bị tách / gộp bằng lệnh khác — đã vẽ lại theo tường");
                    continue;
                }

                // Bấm từng nét (E rồi bấm, hoặc bấm nhiều nét rồi Delete): xóa đúng tường gần chỗ bấm, không phải cả dãy tường nối nhau.
                List<WallItem> picked = here.Where(e => picks.ContainsKey(e.Handle)).SelectMany(e => picks[e.Handle])
                    .Select(at => items.OrderBy(w => WallSelection.Distance(w.Wall, at)).FirstOrDefault()).Where(w => w != null).Select(w => w!).Distinct().ToList();
                if (picked.Count > 0)
                {
                    removed.UnionWith(picked.Select(w => w.Id.Handle.Value));
                    dirty.ExceptWith(removed);
                    messages.Add($"đã xóa {picked.Count} tường");
                }

                // Quét khung: xóa mọi tường của vùng nằm trong vùng chọn.
                List<IReadOnlyList<BulgePoint>> gone = here.Where(e => e.Outer && !e.Finish && windowed.Contains(e.Handle) && !picks.ContainsKey(e.Handle)).Select(e => e.Vertices).ToList();
                List<WallRegion> erased = drawn.Where(r => gone.Any(v => SameLoop(r.Outer, v))).ToList();
                if (erased.Count == 0 && picked.Count == 0 && here.Any(e => !e.Finish))
                {
                    messages.Add("vùng tường đã vẽ lại (bấm vào tường rồi Delete để xóa tường)");
                }

                if (erased.Count > 0)
                {
                    WallRegionApplyResult rest = WallRegionFree.Erase(erased, all, types, Shape);
                    if (!rest.Unknown)
                    {
                        foreach (KeyValuePair<string, Wall> kept in rest.Updated)
                        {
                            WallItem item = items.First(w => w.Wall.Id == kept.Key);
                            item.Wall = kept.Value;
                            dirty.Add(item.Id.Handle.Value);
                        }

                        List<WallItem> dead = items.Where(w => rest.Removed.Contains(w.Wall.Id)).ToList();
                        removed.UnionWith(dead.Select(w => w.Id.Handle.Value));
                        created.AddRange(rest.Added.Select(w => (w, space)));
                        newTypes |= rest.TypesChanged;
                        if (dead.Count > 0)
                        {
                            messages.Add($"đã xóa {dead.Count} tường");
                        }
                    }
                }

                // Nét trát: mặt có MỌI nét trát bị xóa → thôi trát mặt đó.
                List<IReadOnlyList<BulgePoint>> lines = here.Where(e => e.Finish && !picks.ContainsKey(e.Handle)).Select(e => e.Vertices).ToList();
                if (lines.Count > 0)
                {
                    List<WallRegion> finishes = WallRegions.BuildFinishes(shapes, renderer.ColumnOutlines(space, level));
                    var left = new HashSet<string>(StringComparer.Ordinal);
                    var lost = new HashSet<string>(StringComparer.Ordinal);
                    foreach (WallRegion line in finishes)
                    {
                        (lines.Any(v => SameLoop(line.Outer, v)) ? lost : left).UnionWith(line.Outer.Sources);
                    }

                    foreach (string face in lost.Where(s => !left.Contains(s)))
                    {
                        (string wallId, string role) = WallRegionRoles.Parse(face);
                        WallItem? item = items.FirstOrDefault(w => w.Wall.Id == wallId && !removed.Contains(w.Id.Handle.Value));
                        if (item is null || (role != WallRegionRoles.Left && role != WallRegionRoles.Right))
                        {
                            continue;
                        }

                        (role == WallRegionRoles.Left ? item.Wall.Finishes.Left : item.Wall.Finishes.Right).Type = FinishType.None;
                        item.Wall.TypeId = string.Empty;
                        dirty.Add(item.Id.Handle.Value);
                        messages.Add($"tường {item.Wall.Name}: bỏ trát mặt {(role == WallRegionRoles.Left ? "trái" : "phải")}");
                    }
                }
            }
        }

        /// <summary>Gom các bản chép cùng một phép dời / xoay / lật (lệch dưới 2 mm ở chỗ vùng đó).</summary>
        private static List<List<(WallRegion Region, WallRegionEdit Map)>> SameMaps(List<(WallRegion Region, WallRegionEdit Map)> copies)
        {
            Vector2 Apply(WallRegionEdit map, Vector2 p) => map.Unchanged ? p : map.Map(p);
            var groups = new List<List<(WallRegion Region, WallRegionEdit Map)>>();
            foreach ((WallRegion Region, WallRegionEdit Map) copy in copies)
            {
                List<(WallRegion Region, WallRegionEdit Map)>? same = groups.FirstOrDefault(g => g[0].Map.Mirrored == copy.Map.Mirrored
                    && copy.Region.Outer.Points.All(p => Apply(g[0].Map, p).DistanceTo(Apply(copy.Map, p)) <= 2));
                if (same is null)
                {
                    groups.Add(same = new List<(WallRegion Region, WallRegionEdit Map)>());
                }

                same.Add(copy);
            }

            return groups;
        }

        /// <summary>Polyline <paramref name="vertices"/> chính là vòng <paramref name="loop"/> tool vẽ (đỉnh đầu có thể khác).</summary>
        private static bool SameLoop(WallRegionLoop loop, IReadOnlyList<BulgePoint> vertices)
        {
            WallRegionLoop drawn = WallRegionEdits.Drawn(loop, out _);
            return drawn.Points.Count == vertices.Count && vertices.All(v => drawn.Points.Any(p => p.DistanceTo(v.Point) <= WallRegionEdits.Tolerance));
        }

        /// <summary>
        /// Điểm neo của bản COPY block cửa: block thường đặt tại neo → vị trí bản sao; block động (I8a) đặt tại mép bản lề → ảnh của neo cửa gốc qua
        /// phép biến đổi gốc → bản sao.
        /// </summary>
        private static Vector2 CopyPoint(Wall wall, WallOpening source, BimFingerprint stored, BimFingerprint actual)
        {
            (Vector2 Point, double Angle)? anchor = source.Style.IsDynamic ? OpeningObjects.Anchor(wall, source) : null;
            return anchor.HasValue ? DynamicDoors.CopyAnchor(anchor.Value.Point, stored, actual) : new Vector2(actual.X, actual.Y);
        }

        private static string Key(long wallHandle, string openingId) => wallHandle.ToString(CultureInfo.InvariantCulture) + "/" + openingId;
    }
}
