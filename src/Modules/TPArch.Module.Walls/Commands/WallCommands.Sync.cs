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
                WallEraseLog.Of(db).End(renderer);
                ForgetRestored(db, scope);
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

        /// <summary>Nét tường, cửa vừa OOPS đã nhận lại xong → từ đây là sửa thường. Cột, tên phòng, trục… đưa lại cùng lúc là việc của module khác chạy sau: để nguyên cho họ.</summary>
        private static void ForgetRestored(Database db, HashSet<long>? scope)
        {
            if (scope is null)
            {
                EditSync.ForgetRestored(db);
                return;
            }

            List<long> back = scope.Where(h => EditSync.WasRestored(db, h)).ToList();
            if (back.Count == 0)
            {
                return;
            }

            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (long handle in back)
                {
                    DBObject? obj = db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? tr.GetObject(id, OpenMode.ForRead) : null;
                    if (obj is null || obj is Curve || obj is Hatch || RawDoorCutter.Read(obj) != null || OpeningRefStorage.IsOpeningRef(EnvelopeStore.Read(tr, obj)))
                    {
                        EditSync.ForgetRestored(db, handle);
                    }
                }

                tr.Commit();
            }
        }

        /// <summary>Thân lệnh đồng bộ (trong MỘT transaction); trả số tường đã vẽ lại.</summary>
        private static int Sync(Transaction tr, Database db, WallRenderer renderer, ICollection<long>? scope, List<DoorType> types, List<string> messages, ICollection<ObjectId> movedDoors,
            out bool newTypes, out int placedDoors)
        {
            newTypes = false;

            // OOPS đưa lại nét tường: lấy lại nét tim, cửa, hatch tool đã xóa theo.
            WallEraseLog log = WallEraseLog.Of(db);
            ICollection<long>? shapes = scope; // nét vùng đọc lại thành tường
            bool returned = log.Wants(db, scope);
            if (returned)
            {
                shapes = new HashSet<long>(scope!.Except(log.Restore(tr, db, renderer)));
                messages.Add("đã lấy lại tường vừa xóa");
            }

            bool broken = EditSync.IsBreakUp(EditSync.LastCommand(db)); // EXPLODE, đóng block, REGION…: thứ mất đi đã thành thứ khác của người dùng
            bool erasing = false;
            if (scope != null)
            {
                WallEraseSelection? erase = WallSelectionWatcher.LastErase(db);
                List<long> lines = WallRegionScanner.ErasedLines(tr, db, scope, erase);
                renderer.Erased.UnionWith(lines); // tường còn lại giữ màu / layer / hatch của nét vừa xóa
                erasing = lines.Count > 0 && erase != null;
                if (erasing)
                {
                    log.Begin(lines);
                }
                else if (lines.Count > 0)
                {
                    log.Forget();
                }
            }

            // Cửa trên nét CAD (spec door-free-place phần 2): xóa → nét liền lại; dời / xoay / đổi rộng → trả nét, cắt lại chỗ mới; COPY → bản chép tự cắt.
            placedDoors = RawDoorCutter.Sync(tr, db, renderer, scope, movedDoors, out int keptLines);
            if (keptLines > 0)
            {
                messages.Add($"giữ {keptLines} nét tường bạn đã sửa (không nối lại)");
            }

            // Nét tim ẩn (người dùng chốt 01/12): bấm vào tường (vùng gộp) rồi Delete → AutoCAD xóa VÙNG; tool xóa đúng tường đã bấm (nét tim + cửa của nó), vùng dựng lại.
            bool wallErased = false;
            var deletedWalls = new List<(Wall Wall, ObjectId Space)>(); // tường người dùng vừa xóa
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
                    deletedWalls.Add((gone, carrier.OwnerId));
                    renderer.TouchLevel(carrier.OwnerId, gone.LevelId);
                }

                renderer.Remove(carrier);
                scope?.Add(pickedWall);
                wallErased = true;
                messages.Add(name.Length > 0 ? $"đã xóa tường {name}" : "đã xóa tường");
            }

            List<WallItem> walls = WallSelection.All(tr, db, messages);
            Dictionary<long, WallItem> byHandle = walls.ToDictionary(w => w.Id.Handle.Value);

            Dictionary<long, DoorRefState> doors = OpeningRefScanner.All(tr, db).ToDictionary(d => d.Id.Handle.Value);
            var dirty = new HashSet<long>();
            var leaving = new Dictionary<ObjectId, string?>(); // block cửa thôi ở chỗ cũ → mã ô cửa nó thành (null = theo chỗ); tường nào vẽ cửa đó thì nhận lại đúng block này, không ai nhận → xóa
            List<WallType>? wallTypes = null;

            // 0. Vùng gộp tường bị kéo grip / STRETCH / MOVE / ROTATE / ERASE / COPY bằng lệnh AutoCAD (W4, ADR-0021).
            var created = new List<(Wall Wall, ObjectId Space)>();
            var removedWalls = new HashSet<long>();
            var copySources = new HashSet<long>();
            var pasted = new HashSet<string>(StringComparer.Ordinal); // mã tường đã xóa được dán lại (cửa dán kèm do tường mới tự vẽ)
            Dictionary<long, Wall> drawn = walls.ToDictionary(w => w.Id.Handle.Value, w => w.Wall); // tường lúc tool vẽ cửa — tường sửa theo vùng / nét tim là đối tượng mới
            Dictionary<long, Wall>? intact = erasing ? walls.ToDictionary(w => w.Id.Handle.Value, w => WallStorage.Clone(w.Wall)) : null; // OOPS trả lại
            var released = new Dictionary<long, Wall>(); // tường (cả hay một đoạn) vừa tách thành nét người dùng → dữ liệu lúc còn nguyên
            var loosened = new Dictionary<long, Wall>(); // tường có cửa vừa phải rời ra vì nét người dùng vẽ (má cửa kéo lấn vào cửa / kéo xiên ra cả hai bên)
            if (scope != null)
            {
                foreach (IGrouping<(ObjectId Space, string Level), (ObjectId Space, string Level, long Outer)> stray in WallRegionScanner.Strays(tr, db, scope, walls).GroupBy(s => (s.Space, s.Level)))
                {
                    Disown(tr, stray.Key.Space, stray.Key.Level, new Dictionary<long, WallRegion>(), new HashSet<long>(stray.Select(s => s.Outer)), Array.Empty<string>());
                }

                foreach ((ObjectId space, string level) in WallRegionScanner.Restored(tr, db, scope))
                {
                    renderer.TouchLevel(space, level); // nét về nhận lại chỗ của nó, hatch bám nét lại
                }
            }

            HashSet<long> deleted = SyncRegions(tr, db, renderer, shapes, walls, doors.Values, dirty, messages, ref wallTypes, ref newTypes, wallErased, created, removedWalls, copySources, pasted,
                released, loosened);
            foreach (long handle in released.Keys.Concat(loosened.Keys))
            {
                scope?.Add(handle); // xét cả cửa của đoạn đã tách
            }

            foreach (Wall freed in released.Values)
            {
                renderer.Faces.Free(freed); // nét vẫn ở đó: phòng bên cạnh giữ diện tích
            }

            // Bỏ hẳn một tường. Tường đã tách thành nét người dùng: chỉ nét tim (ẩn) mất, cửa của nó ở lại.
            void Drop(long handle)
            {
                dirty.Remove(handle);
                WallItem item = byHandle[handle];
                WallRenderer.Remember(item.Wall); // Ctrl+X rồi Ctrl+V
                byHandle.Remove(handle);
                walls.Remove(item);
                var carrier = (Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                if (released.ContainsKey(handle))
                {
                    renderer.TouchLevel(carrier.OwnerId, item.Wall.LevelId ?? string.Empty);
                    renderer.Remove(carrier);
                }
                else
                {
                    renderer.Erase(carrier);
                }

                foreach (long door in doors.Keys.Where(d => db.TryGetObjectId(new Handle(d), out ObjectId doorId) && (doorId.IsErased || renderer.IsSpare(doorId))).ToList())
                {
                    doors.Remove(door);
                }
            }

            if (intact != null)
            {
                deletedWalls.AddRange(intact.Where(w => deleted.Contains(w.Key) && !released.ContainsKey(w.Key)).Select(w => (w.Value, tr.GetObject(byHandle[w.Key].Id, OpenMode.ForRead).OwnerId)));
            }

            foreach (long handle in removedWalls)
            {
                Drop(handle);
            }

            if (deletedWalls.Count > 0)
            {
                // Phòng bên cạnh dùng chung vách với tường vừa xóa: lấy lại vách của nó, phòng không bị hở.
                deletedWalls.AddRange(Snapshot(tr, walls.Select(w => (w.Id, drawn[w.Id.Handle.Value]))));
                dirty.UnionWith(GiveBack(tr, walls, deletedWalls, item => Drop(item.Id.Handle.Value)).Select(i => i.Handle.Value));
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
                    if (ReferenceEquals(item.Wall, drawn[item.Id.Handle.Value])) // nét tường đã nhận hình mới (SCALE cả tường) thì nét tim chỉ việc theo
                    {
                        messages.Add($"{edit.Reason.TrimEnd('.')} — trả nét tim về như cũ");
                    }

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
                        DBObject lost = tr.GetObject(erased, OpenMode.ForRead, true);
                        renderer.TouchSpace(lost.OwnerId, force: true);
                        if (WallEntities.ReadErased(tr, lost) is Wall gone)
                        {
                            renderer.Faces.Note(gone, null);
                        }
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
            var emptied = new HashSet<long>();
            bool gapTypes = false;
            foreach (WallItem item in walls)
            {
                foreach (string openingId in OpeningRefScanner.DeletedOpenings(db, item.Wall, scope))
                {
                    if (broken)
                    {
                        string label = DoorLabel(item.Wall.Openings.First(o => o.Id == openingId));
                        wallTypes ??= WallTypeStore.Read(tr, db, WallsRuntime.Settings.GetCurrent(), out _);
                        if (LeaveGap(tr, item, openingId, wallTypes, dirty, emptied, created, ref gapTypes))
                        {
                            messages.Add($"{label} đã tách thành nét của bạn — chỗ trống trên tường giữ nguyên");
                            continue;
                        }
                    }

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

            foreach (long handle in emptied)
            {
                Drop(handle); // cửa choán hết tường
            }

            if (gapTypes)
            {
                WallTypeStore.Write(tr, db, wallTypes!);
                newTypes = true;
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

            // Cửa rời tường mà không xóa thứ người dùng vừa đặt (AGENTS mục 29): block cửa thành cửa tự do ngay tại chỗ.
            int stood = 0;
            bool Stand(DoorRefState door, LooseDoor loose, bool pulled, bool stay = false)
            {
                if (MakeStanding(tr, db, renderer, door, loose, pulled, stay).IsNull)
                {
                    return false;
                }

                stood++;
                leaving.Remove(door.Id);
                return true;
            }

            // Cửa dán / chép ngoài tường gốc, OOPS đưa lại: vào tường trúng chỗ, không có → cửa đứng riêng (không còn biết thông số cửa → block thường).
            void Orphan(DoorRefState door, WallOpening? opening, WallItem? owner, OpeningSyncResult? refused = null)
            {
                if ((!door.IsCopy && !EditSync.WasRestored(db, door.Id.Handle.Value)) || pasted.Contains(door.Link.WallId))
                {
                    leaving[door.Id] = door.IsCopy ? null : door.Link.OpeningId;
                    return;
                }

                Wall? from = owner?.Wall;
                bool home = opening is null; // tường gốc không còn cửa này → cũng nhận được
                if (opening is null && WallRenderer.WithGoneDoor(door.Link.WallId, door.Link.OpeningId) is Wall before)
                {
                    from = before; // cắt rồi dán, OOPS: tường đã bỏ cửa nhưng tool còn nhớ
                    opening = before.Openings.First(o => o.Id == door.Link.OpeningId);
                }

                LooseDoor? loose = opening is null || from is null || door.Stored is null ? null : StandingDoors.Loosen(from, opening, refused?.Wanted, door.Stored, door.Actual);
                if (loose != null && door.IsCopy)
                {
                    loose.Door.Opening.Id = Guid.NewGuid().ToString("D"); // bản chép là cửa mới
                }

                if (Rehost(tr, door, loose, owner, walls, types, dirty, home))
                {
                    leaving[door.Id] = loose?.Door.Opening.Id;
                    return;
                }

                if (loose != null && Stand(door, loose, refused?.Detached == true))
                {
                    messages.Add($"{DoorLabel(opening!)} đứng riêng — " + (refused?.Detached == true ? "kéo vào tường là tự gắn" : "có chỗ trên tường là tự gắn"));
                    return;
                }

                leaving.Remove(door.Id);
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

                if ((released.TryGetValue(door.Link.WallHandle, out Wall? whole) || loosened.TryGetValue(door.Link.WallHandle, out whole)) && !door.IsCopy && whole.Openings.FirstOrDefault(o => o.Id == door.Link.OpeningId) is WallOpening left
                    && !(byHandle.TryGetValue(door.Link.WallHandle, out WallItem? part) && part.Wall.Openings.Any(o => o.Id == left.Id)) && !created.Any(c => c.Wall.Openings.Any(o => o.Id == left.Id)))
                {
                    // Đoạn tường quanh cửa vừa tách thành nét người dùng / nét tường vừa vẽ không còn chừa chỗ cho cửa: cửa đứng nguyên chỗ và vẫn là cửa.
                    LooseDoor? still = door.Stored is null ? null : StandingDoors.Loosen(whole, left, null, door.Stored, door.Actual);
                    if (still != null && Stand(door, still, pulled: false, stay: true))
                    {
                        messages.Add($"{DoorLabel(left)} đứng riêng nguyên chỗ");
                    }
                    else
                    {
                        EnvelopeStore.StripData(tr, tr.GetObject(door.Id, OpenMode.ForWrite, false, true));
                    }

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

                if (door.IsCopy && !revived)
                {
                    if (copySources.Contains(wallHandle))
                    {
                        leaving[door.Id] = null;
                        dirty.Add(wallHandle);
                        continue; // cửa đi kèm tường bản sao: tường đó nhận theo chỗ
                    }

                    // Bản chép là cửa mới, đặt như một lần dời cửa gốc tới đó. Không vào được tường gốc (ở ngoài, xoay lệch, không đủ chỗ) → tường khác nếu trúng, không thì đứng riêng đúng chỗ
                    // người dùng chép (02/12 — không xóa, không hút vào tường).
                    OpeningSyncResult copy = OpeningSync.Duplicate(owner.Wall, opening, OpeningRefScanner.RelevantChanges(door.Stored, door.Actual), door.Stored, door.Actual, types);
                    if (!copy.Ok)
                    {
                        Orphan(door, opening, owner, copy);
                        continue;
                    }

                    leaving[door.Id] = owner.Wall.Openings[owner.Wall.Openings.Count - 1].Id; // cửa mới của tường: vẽ lại ngay trên bản chép
                    dirty.Add(wallHandle);
                    messages.Add($"thêm cửa (bản sao) vào tường {owner.Wall.Name}");
                    messages.AddRange(copy.Notes);
                    continue;
                }

                if (door.IsCopy)
                {
                    leaving[door.Id] = opening.Id; // bản mới thay bản gốc đã xóa
                    dirty.Add(wallHandle);
                }

                List<FieldChange> fields = OpeningRefScanner.RelevantChanges(door.Stored, door.Actual);
                Wall? before = drawn.TryGetValue(wallHandle, out Wall? old) && !ReferenceEquals(old, owner.Wall) ? old : null; // tường cũng vừa đổi theo vùng / nét tim người dùng sửa
                if (movedWalls.Contains(wallHandle) || (before != null && OpeningSync.WentAlong(before, owner.Wall, opening.Id, door.Stored, door.Actual)))
                {
                    // Dời / xoay / lật / phóng tường cùng cửa: cửa đi theo tường (vẽ lại) — chỉ giữ phần sửa thuộc tính / tham số động.
                    fields.RemoveAll(f => !f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)
                        && !f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase));
                }

                if (fields.Count == 0)
                {
                    continue;
                }

                OpeningSyncResult result = OpeningSync.Apply(owner.Wall, opening, fields, door.Stored, door.Actual, types, before);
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
                if (pose.Count > 0 && pose.Count < fields.Count && OpeningSync.Apply(owner.Wall, opening, pose, door.Stored, door.Actual, types, before).Ok)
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
                    WallOpening then = before?.Openings.FirstOrDefault(o => o.Id == opening.Id) ?? opening;
                    LooseDoor? loose = StandingDoors.Loosen(before ?? owner.Wall, then, result.Wanted, door.Stored, door.Actual);
                    owner.Wall.Openings.Remove(opening);
                    owner.Wall.OpeningRefs.Remove(opening.Id);
                    dirty.Add(wallHandle);
                    if (Rehost(tr, door, loose, owner, walls, types, dirty))
                    {
                        leaving[door.Id] = loose?.Door.Opening.Id;
                        messages.Add($"{label} chuyển sang tường khác");
                    }
                    else if (loose != null && Stand(door, loose, result.Detached))
                    {
                        messages.Add($"{label} rời tường {owner.Wall.Name}, đứng riêng — " + (result.Detached ? "kéo lại vào tường là tự gắn" : "có chỗ trên tường là tự gắn"));
                    }
                    else
                    {
                        leaving.Remove(door.Id);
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

            foreach (KeyValuePair<ObjectId, string?> door in leaving.Where(d => !d.Key.IsErased))
            {
                renderer.Spare((BlockReference)tr.GetObject(door.Key, OpenMode.ForRead), door.Value);
            }

            // Vách chung: tường vừa chép / kéo tới trùng khít tường đang có → dữ liệu chỉ còn một tường.
            List<ObjectId> reshaped = dirty.Where(h => drawn.TryGetValue(h, out Wall? was) && WallShares.Reshaped(was, byHandle[h].Wall)).Select(h => byHandle[h].Id).ToList();
            var sharing = new HashSet<ObjectId>();
            if ((created.Count > 0 || reshaped.Count > 0) && Share(tr, walls, reshaped, created, sharing))
            {
                messages.Add(SharedNote);
            }

            dirty.UnionWith(sharing.Select(i => i.Handle.Value));

            int redrawn = dirty.Count + created.Count + removedWalls.Count + (returned ? 1 : 0) + (wallErased ? 1 : 0); // tường vừa mất: tường nối góc với nó phải tính lại đầu
            if (redrawn > 0 && WallsRuntime.AutoJoin)
            {
                dirty.UnionWith(JoinFirst(tr, walls, created).Select(w => w.Id.Handle.Value));
            }

            foreach (long handle in dirty)
            {
                WallItem item = byHandle[handle];
                renderer.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                if (intact != null && intact.TryGetValue(handle, out Wall? was))
                {
                    log.Change(item.Id, was, item.Wall);
                }
            }

            foreach ((Wall wall, ObjectId space) in created)
            {
                ObjectId fresh = renderer.Create(wall, space);
                if (erasing)
                {
                    log.Add(fresh, wall);
                }
            }

            placedDoors += stood;
            return redrawn;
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
        /// Vùng gộp bị sửa (W4): kéo góc / STRETCH → góc tường nào bị kéo thì đỉnh tường đó đi theo (Core <see cref="WallRegionStretch"/>); MOVE / ROTATE / SCALE, kéo một mặt → Core
        /// <see cref="WallRegionApply"/>; hình bất kỳ → <see cref="WallRegionFree"/>; không hiểu → GIỮ hình, cảnh báo (người dùng chốt 10/11). ERASE / COPY vùng → <see cref="SyncTouched"/>.
        /// Nét tim dời cùng lúc → theo nét tim (vùng vẽ lại). Trả các tường mất vì người dùng XÓA nét (không kể tường đọc lại thành tường khác).
        /// </summary>
        private static HashSet<long> SyncRegions(Transaction tr, Database db, WallRenderer renderer, ICollection<long>? scope, List<WallItem> walls, IEnumerable<DoorRefState> doors,
            HashSet<long> dirty, List<string> messages, ref List<WallType>? wallTypes, ref bool newTypes, bool wallErased,
            List<(Wall Wall, ObjectId Space)> created, HashSet<long> removed, HashSet<long> copySources, HashSet<string> pasted, Dictionary<long, Wall> released,
            Dictionary<long, Wall> loosened)
        {
            WallEraseSelection? erase = WallSelectionWatcher.TakeErase(db);
            List<RegionState> regions = WallRegionScanner.Find(tr, db, scope, erase);
            var deleted = new HashSet<long>();
            if (regions.Count == 0)
            {
                return deleted;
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

                SyncTouched(tr, db, renderer, WallRegionScanner.Touched(tr, db, scope), walls, owner, wallTypes, ref newTypes, wallErased, erase, dirty, created, removed, copySources,
                    pasted, released, messages);
                deleted.UnionWith(removed);
                walls = walls.Where(w => !removed.Contains(w.Id.Handle.Value)).ToList();
            }

            // Lượt 1: vùng LÕI. Lượt 2: vùng TRÁT (W5b — kéo mặt trát = đổi bề dày trát), chỉ cho tường lõi không đổi (STRETCH bắt cả lõi lẫn trát ở đầu tường → lõi
            // quyết định, trát vẽ lại theo dữ liệu); tường có vùng lõi không hiểu / nét tim dời → vùng trát của nó cũng giữ hình.
            var blocked = new HashSet<string>(StringComparer.Ordinal); // tường có mảnh vùng không áp được — vùng khác không được đổi tường đó
            var applied = new HashSet<string>(StringComparer.Ordinal);
            var stretched = new HashSet<long>();
            foreach (RegionState region in regions.Where(r => r.Loose && !r.Changed))
            {
                renderer.TouchLevel(region.Space, region.Level); // nét cắt hở / mất nét trong nay đủ lại: hatch bám nét lại
            }

            foreach (RegionState region in regions.Where(r => r.Opened && r.Data != null))
            {
                // BREAK, TRIM, PEDIT › Open: nét hở không đọc thành tường được — giữ đúng nét người dùng, tường giữ dữ liệu.
                edited.Remove(region.Outer);
                blocked.UnionWith(region.Data!.WallIds);
                renderer.FillOpened(region.Outer);
                string names = string.Join(", ", walls.Where(w => region.Data.WallIds.Contains(w.Wall.Id) && w.Wall.Name.Length > 0).Select(w => w.Wall.Name).Distinct().Take(4));
                renderer.Keep(region.Space, region.Level, $"{(WallRegions.IsFinishKey(region.Data.Key) ? "Lớp trát" : "Tường")} {names}: nét đã cắt hở");
            }

            foreach (IGrouping<(ObjectId Space, string Level), RegionState> level in regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && edited.Contains(r.Outer)
                && !WallRegions.IsFinishKey(r.Data!.Key)).GroupBy(r => (r.Space, r.Level)).ToList())
            {
                List<WallItem> items = walls.Where(w => owner[w.Id.Handle.Value] == level.Key.Space && (w.Wall.LevelId ?? string.Empty) == level.Key.Level).ToList();
                stretched.UnionWith(Stretch(tr, renderer, level.Key.Space, level.ToList(), items, DoorMoves(doors, items, scope), dirty, applied, messages));
            }

            renderer.Read.UnionWith(stretched);

            foreach (bool finishPass in new[] { false, true })
            {
                if (finishPass)
                {
                    // Cả nét trát bị dời / xoay / lật / phóng mà tường đứng yên: nét đó là của người dùng, mặt tường nó phủ thôi trát — như xóa nét trát.
                    foreach (IGrouping<(ObjectId Space, string Level), RegionState> level in regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && edited.Contains(r.Outer)
                        && WallRegions.IsFinishKey(r.Data!.Key) && !r.Data.WallIds.Any(id => blocked.Contains(id) || applied.Contains(id)) && WallRegionApply.IsStray(r.Data, r.Current))
                        .GroupBy(r => (r.Space, r.Level)).ToList())
                    {
                        List<WallItem> items = walls.Where(w => owner[w.Id.Handle.Value] == level.Key.Space && (w.Wall.LevelId ?? string.Empty) == level.Key.Level).ToList();
                        List<RegionState> strays = level.Where(r => !items.Any(w => r.Data!.WallIds.Contains(w.Wall.Id) && (OpeningRefScanner.IsMoved(tr, w) || OpeningRefScanner.IsCarrierCopy(tr, w))))
                            .ToList();
                        if (strays.Count == 0)
                        {
                            continue;
                        }

                        renderer.TouchLevel(level.Key.Space, level.Key.Level);
                        edited.ExceptWith(Unplaster(tr, db, renderer, level.Key.Space, level.Key.Level, strays.SelectMany(r => r.Data!.Loops).SelectMany(l => l.Sources).Distinct().ToList(),
                            strays.Select(r => r.Outer).ToList(), items, created, dirty, messages));
                    }
                }

                var results = new List<(RegionState Region, List<WallItem> Owners, WallRegionApplyResult Result)>();
                foreach (RegionState region in regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && edited.Contains(r.Outer) && !stretched.Contains(r.Outer)
                    && WallRegions.IsFinishKey(r.Data!.Key) == finishPass))
                {
                    var ids = new HashSet<string>(region.Data!.WallIds, StringComparer.Ordinal);
                    List<WallItem> owners = walls.Where(w => ids.Contains(w.Wall.Id) && owner[w.Id.Handle.Value] == region.Space
                        && (w.Wall.LevelId ?? string.Empty) == region.Level).ToList();
                    if (owners.Any(w => OpeningRefScanner.IsMoved(tr, w) || OpeningRefScanner.IsCarrierCopy(tr, w)))
                    {
                        renderer.TouchLevel(region.Space, region.Level); // nét tim dời / chép cùng lúc → tường theo nét tim
                        renderer.Read.Add(region.Outer);
                        blocked.UnionWith(region.Data.WallIds);
                        continue;
                    }

                    // Tường còn mảnh ở vùng khác (cùng loại) KHÔNG bị sửa (cửa / cột chia tường) → chỉ kéo đầu được.
                    var shared = new HashSet<string>(region.Neighbours.Where(n => !edited.Contains(n.Key)).SelectMany(n => n.Value), StringComparer.Ordinal);
                    wallTypes ??= WallTypeStore.Read(tr, db, WallsRuntime.Settings.GetCurrent(), out _);
                    Dictionary<string, Wall> byId = owners.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Wall, StringComparer.Ordinal);
                    // Tường trong vùng trát đã đổi lõi ở lượt 1 → bỏ qua cạnh của chúng (tầng vẽ lại), vẫn áp mặt trát tường khác.
                    List<string> changedCore = region.Data.WallIds.Where(applied.Contains).ToList();
                    if (finishPass && (owners.Any(w => w.Wall.IsFree && changedCore.Contains(w.Wall.Id)) || (changedCore.Count > 0 && created.Any(c => c.Space == region.Space && c.Wall.IsFree))))
                    {
                        renderer.Dragged.Add(region.Outer);
                    }

                    results.Add((region, owners, finishPass
                        ? WallRegionApply.ApplyFinish(region.Data, region.Current, byId, wallTypes, shared, changedCore)
                        : WallRegionApply.Apply(region.Data, region.Current, byId, wallTypes, shared, wallTypes)));
                }

                // Nhiều vùng cùng bị sửa: không hiểu / xung đột / tường đang bị chặn → không áp, chặn lan (Core WallRegionBatch).
                string?[] reasons = WallRegionBatch.Decide(results.Select(r => r.Result).ToList(),
                    results.Select(r => (IReadOnlyCollection<string>)r.Region.Data!.WallIds).ToList(), blocked);
                var shaped = new HashSet<long>(); // vùng đã đọc theo hình
                foreach (var level in Enumerable.Range(0, results.Count).Where(i => !finishPass && reasons[i] != null && !results[i].Owners.Any(o => blocked.Contains(o.Wall.Id)))
                    .Select(i => results[i].Region).GroupBy(r => (r.Space, r.Level)).ToList())
                {
                    // Hình bất kỳ (02/12 — sửa tự do): đúng các tường bị sửa thành tường tự do / tường chuẩn mới theo hình người dùng vẽ. Các vùng cùng tầng đọc chung một lượt (kéo
                    // xiên cả hai má một cửa là hai vùng của một tường).
                    List<WallItem> items = walls.Where(w => owner[w.Id.Handle.Value] == level.Key.Space && (w.Wall.LevelId ?? string.Empty) == level.Key.Level).ToList();
                    Dictionary<string, WallItem> byId = items.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
                    Dictionary<WallRegionNow, RegionState> asked = level.ToDictionary(r => new WallRegionNow(r.Data!, r.Current));
                    var failed = new Dictionary<WallRegionNow, string>();
                    WallRegionApplyResult free = WallRegionFree.Convert(asked.Keys.ToList(), byId.ToDictionary(w => w.Key, w => w.Value.Wall, StringComparer.Ordinal), wallTypes,
                        (w, all) => renderer.Shape(w, level.Key.Space, all), DoorMoves(doors, items, scope).Keys, failed);
                    foreach (WallItem item in items.Where(w => w.Wall.Openings.Any(o => free.Loosened.Contains(o.Id))))
                    {
                        loosened[item.Id.Handle.Value] = item.Wall;
                    }

                    foreach (KeyValuePair<string, Wall> updated in free.Updated)
                    {
                        WallItem item = byId[updated.Key];
                        item.Wall = updated.Value;
                        dirty.Add(item.Id.Handle.Value);
                        if (applied.Add(updated.Key))
                        {
                            messages.Add($"tường {updated.Value.Name} theo hình đã sửa" + (updated.Value.IsFree ? " (tường tự do)" : string.Empty));
                        }
                    }

                    foreach (Wall wall in free.Updated.Values.Concat(free.Added))
                    {
                        free.Loosened.ForEach(id => wall.OpeningRefs.Remove(id)); // block cửa rời tường: vẽ lại tường không đụng tới
                    }

                    created.AddRange(free.Added.Select(w => (w, level.Key.Space)));
                    removed.UnionWith(items.Where(w => free.Removed.Contains(w.Wall.Id)).Select(w => w.Id.Handle.Value));
                    dirty.ExceptWith(removed);
                    newTypes |= free.TypesChanged;
                    messages.AddRange(free.Notes);
                    foreach (RegionState region in asked.Where(r => !failed.ContainsKey(r.Key)).Select(r => r.Value))
                    {
                        shaped.Add(region.Outer);
                        renderer.Read.Add(region.Outer);
                        renderer.TouchLevel(region.Space, region.Level);
                    }
                }

                for (int i = 0; i < results.Count; i++)
                {
                    (RegionState region, List<WallItem> owners, WallRegionApplyResult result) = results[i];
                    if (shaped.Contains(region.Outer))
                    {
                        continue;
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

                    renderer.Read.Add(region.Outer);
                    newTypes |= result.TypesChanged;
                    messages.AddRange(result.Notes);
                }
            }

            if (newTypes)
            {
                WallTypeStore.Write(tr, db, wallTypes);
            }

            return deleted;
        }

        /// <summary>
        /// Kéo góc / STRETCH các vùng LÕI của một tầng: đọc cả cụm tường dính nhau MỘT lần (Core <see cref="WallRegionStretch"/>) — phòng kéo nửa bên vẫn là một tường kín, tường nối góc
        /// vẫn nối góc, cửa trong khung chọn đi theo. Trả handle các vùng đã đọc xong; vùng còn lại (dời nguyên khối, kéo một mặt, hình bất kỳ) để hai lượt sau.
        /// </summary>
        private static List<long> Stretch(Transaction tr, WallRenderer renderer, ObjectId space, List<RegionState> regions, List<WallItem> items, Dictionary<string, Vector2> doors,
            HashSet<long> dirty, HashSet<string> applied, List<string> messages)
        {
            var read = new List<long>();
            var handles = new HashSet<long>(regions.Select(r => r.Outer));
            var elsewhere = new HashSet<string>(regions.SelectMany(r => r.Neighbours.Where(n => !handles.Contains(n.Key)).SelectMany(n => n.Value)), StringComparer.Ordinal);
            bool whole = regions.All(r => r.Current.Select((c, i) => (Now: c, Index: i)).All(c => c.Now != null && WallRegionEdits.InterpretDrawn(r.Data!.Loops[c.Index].ToLoop(), c.Now).Moved)
                && !r.Data!.WallIds.Any(elsewhere.Contains));
            if (whole || items.Any(w => OpeningRefScanner.IsMoved(tr, w) || OpeningRefScanner.IsCarrierCopy(tr, w)))
            {
                return read; // dời / xoay / phóng nguyên khối, hoặc nét tim cũng đổi → cách đọc cũ đã đúng
            }

            var now = regions.Select(r => (Region: r, Now: new WallRegionNow(r.Data!, r.Current))).ToList();
            IEnumerable<WallRegionNow> still = regions.SelectMany(r => r.NeighbourData).Where(n => !handles.Contains(n.Key)).GroupBy(n => n.Key).Select(g => new WallRegionNow(g.First().Value));
            Dictionary<string, WallItem> byId = items.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            WallRegionStretchResult result = WallRegionStretch.Apply(now.Select(n => n.Now).Concat(still).ToList(), byId.ToDictionary(w => w.Key, w => w.Value.Wall, StringComparer.Ordinal),
                (w, all) => renderer.Shape(w, space, all), doors);
            foreach (KeyValuePair<string, Wall> updated in result.Updated)
            {
                WallItem item = byId[updated.Key];
                item.Wall = updated.Value;
                dirty.Add(item.Id.Handle.Value);
                applied.Add(updated.Key);
                messages.Add($"cập nhật tường {updated.Value.Name} theo vùng đã sửa");
            }

            foreach ((RegionState region, WallRegionNow _) in now.Where(n => result.Read.Contains(n.Now)))
            {
                read.Add(region.Outer);
                renderer.TouchLevel(space, region.Level);
            }

            return read;
        }

        /// <summary>Block cửa vừa được DỜI cùng lệnh (không xoay / lật / phóng) của các tường <paramref name="items"/>: mã ô cửa → khoảng dời.</summary>
        private static Dictionary<string, Vector2> DoorMoves(IEnumerable<DoorRefState> doors, List<WallItem> items, ICollection<long>? scope)
        {
            var handles = new HashSet<long>(items.Select(w => w.Id.Handle.Value));
            var moves = new Dictionary<string, Vector2>(StringComparer.Ordinal);
            foreach (DoorRefState door in doors.Where(d => d.Stored != null && !d.IsCopy && handles.Contains(d.Link.WallHandle) && OpeningRefScanner.InScope(scope, d.Id.Handle.Value)))
            {
                List<string> fields = OpeningRefScanner.RelevantChanges(door.Stored!, door.Actual).Select(f => f.Field).ToList();
                if (fields.Contains(ChangeFields.Position) && !fields.Contains(ChangeFields.Rotation) && !fields.Contains(ChangeFields.Mirror) && !fields.Contains(ChangeFields.Scale))
                {
                    moves[door.Link.OpeningId] = new Vector2(door.Actual.X - door.Stored!.X, door.Actual.Y - door.Stored.Y);
                }
            }

            return moves;
        }

        /// <summary>
        /// Vùng tường bị CHÉP (COPY / MIRROR giữ gốc / ARRAY / dán) → tường mới đúng chỗ bản chép; bị XÓA → xóa tường (còn mảnh bên kia cửa / cột thì giữ mảnh đó); nét trát bị xóa hết →
        /// mặt đó thôi trát. Nét trát chép riêng → nét AutoCAD thường (người dùng 02/12: không xóa / vẽ lại thứ người dùng vừa làm).
        /// </summary>
        private static void SyncTouched(Transaction tr, Database db, WallRenderer renderer, TouchedRegions touched, List<WallItem> walls, Dictionary<long, ObjectId> owner,
            List<WallType> types, ref bool newTypes, bool wallErased, WallEraseSelection? erase, HashSet<long> dirty,
            List<(Wall Wall, ObjectId Space)> created, HashSet<long> removed, HashSet<long> copySources, HashSet<string> pasted, Dictionary<long, Wall> released, List<string> messages)
        {
            var levels = touched.Copies.Select(c => (c.Space, c.Level)).Concat(touched.Erased.Select(e => (e.Space, e.Level))).Distinct().ToList();
            var coreCopied = new HashSet<(ObjectId, string)>(touched.Copies.Select(c => (c.Space, c.Level)));
            WallPickLog? pointed = erase?.Log;
            int deleted = 0;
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
                        WallRegionApplyResult copy = WallRegionFree.Copy(region, p => map.Unchanged ? p : map.Map(p), map.Mirrored, complete, done, source, types, Shape, map.Unchanged ? 1 : map.Scale);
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

                List<ErasedLine> here = touched.Erased.Where(e => e.Space == space && e.Level == level && (!e.Hatch || erase?.MeansWall(e.Handle) == true)).ToList();
                if (here.Count == 0)
                {
                    continue;
                }

                // ERASE: xóa tường theo nét đã bấm / quét. EXPLODE, đóng block, REGION, LISP…: nét đã thành thứ khác của người dùng, tool thôi quản đoạn tường đó, thứ còn lại nằm nguyên chỗ.
                string last = EditSync.LastCommand(db);
                bool broken = pointed is null && (EditSync.IsBreakUp(last) || EditSync.IsErase(last));
                if (pointed is null && !broken)
                {
                    messages.Add("vùng tường bị tách / gộp bằng lệnh khác — đã vẽ lại theo tường"); // OVERKILL, REFEDIT…
                    continue;
                }

                // Nét đã mất là của vùng nào, vùng gồm những tường nào.
                var regions = new Dictionary<long, WallRegion>();
                var outlines = new Dictionary<long, WallRegion>(); // theo biên ngoài: nét ngoài, nét trong, hatch của một vùng phải ra cùng MỘT vùng
                var targets = new Dictionary<long, IReadOnlyList<Wall>>();
                foreach (ErasedLine line in here.OrderByDescending(e => e.Outer))
                {
                    WallRegion? region = line.Finish || (line.Vertices.Count == 0 && !line.Hatch) ? null
                        : line.Around != 0 && outlines.TryGetValue(line.Around, out WallRegion? around) ? around
                        : line.Data is { Loops: { Count: > 0 } } data ? new WallRegion(data.Key, data.Loops.Select(l => l.ToLoop()).ToList()) // nét người dùng đã sửa hình vẫn biết là tường nào
                        : line.Hatch ? null
                        : line.Outer ? drawn.FirstOrDefault(r => SameLoop(r.Outer, line.Vertices))
                        : drawn.FirstOrDefault(r => r.Loops.Skip(1).Any(l => SameLoop(l, line.Vertices)));
                    if (region != null)
                    {
                        regions[line.Handle] = region;
                        outlines[line.Around] = region;
                    }

                    List<Wall> own = region?.WallIds.Where(all.ContainsKey).Select(id => all[id]).ToList() ?? new List<Wall>();
                    targets[line.Handle] = own.Count > 0 ? own : all.Values.ToList();
                }

                // Bấm từng tường (E rồi bấm, hoặc bấm mấy tường rồi Delete): xóa đúng những tường đó, không phải cả dãy tường nối nhau.
                List<Wall> clicked = pointed?.ClickedWalls(targets) ?? new List<Wall>();
                List<WallItem> picked = items.Where(w => clicked.Contains(w.Wall)).ToList();
                removed.UnionWith(picked.Select(w => w.Id.Handle.Value));
                dirty.ExceptWith(removed);
                deleted += picked.Count;

                // Quét khung: khúc tường nào khung chạm tới thì mất. Không biết chọn bằng cách nào (Ctrl + A, LISP, EXPLODE…) → cả vùng, như AutoCAD.
                var erased = new Dictionary<long, WallRegion>();
                var swept = new Dictionary<WallRegion, HashSet<string>>(); // vùng → tường trúng khung (không có ở đây = mọi tường)
                foreach (ErasedLine line in here.Where(e => regions.ContainsKey(e.Handle)))
                {
                    WallRegion region = regions[line.Handle];
                    if (pointed?.Knows(line.Handle) != true)
                    {
                        if (line.Outer)
                        {
                            erased[line.Handle] = region;
                            swept.Remove(region);
                        }

                        continue;
                    }

                    List<Wall> hit = pointed.Swept(targets[line.Handle], region, line.Handle, line.Outer).Except(clicked).ToList();
                    if (hit.Count > 0 && (swept.ContainsKey(region) || !erased.ContainsValue(region)))
                    {
                        erased[line.Handle] = region;
                        if (!swept.TryGetValue(region, out HashSet<string>? names))
                        {
                            swept[region] = names = new HashSet<string>(StringComparer.Ordinal);
                        }

                        names.UnionWith(hit.Select(w => w.Id));
                    }
                }

                if (erased.Count == 0 && picked.Count == 0 && here.Any(e => !e.Finish && !e.Outer && e.Vertices.Count > 0))
                {
                    foreach (long outer in here.Where(e => !e.Outer && e.Vertices.Count > 0).Select(e => e.Around).Distinct())
                    {
                        renderer.FillOpened(outer); // AutoCAD vừa tô hatch lấn vào trong phòng
                    }

                    messages.Add("nét trong của tường đã bỏ — tường vẫn còn (bấm vào tường rồi Delete để xóa tường)");
                }

                if (erased.Count > 0)
                {
                    WallRegionApplyResult rest = WallRegionFree.Erase(erased.Values.Distinct().ToList(), all, types, Shape,
                        (region, id) => !swept.TryGetValue(region, out HashSet<string>? names) || names.Contains(id));
                    if (!rest.Unknown)
                    {
                        if (broken)
                        {
                            Release(tr, renderer, space, level, erased, all, rest);
                            foreach (WallItem item in items.Where(w => rest.Removed.Contains(w.Wall.Id) || rest.Updated.ContainsKey(w.Wall.Id)))
                            {
                                released[item.Id.Handle.Value] = WallStorage.Clone(item.Wall);
                            }

                            string names = string.Join(", ", erased.Values.SelectMany(r => r.WallIds).Distinct().Where(all.ContainsKey).Select(id => all[id].Name).Where(n => n.Length > 0).Distinct().Take(4));
                            messages.Add($"tường {names} đã tách thành nét của bạn".Replace("  ", " "));
                        }

                        foreach (KeyValuePair<string, Wall> kept in rest.Updated)
                        {
                            WallItem item = items.First(w => w.Wall.Id == kept.Key);
                            item.Wall = kept.Value;
                            dirty.Add(item.Id.Handle.Value);
                        }

                        List<WallItem> dead = items.Where(w => rest.Removed.Contains(w.Wall.Id)).ToList();
                        removed.UnionWith(dead.Select(w => w.Id.Handle.Value));
                        dirty.ExceptWith(removed);
                        created.AddRange(rest.Added.Select(w => (w, space)));
                        newTypes |= rest.TypesChanged;
                        deleted += broken ? 0 : dead.Count;
                    }
                }

                // Nét trát bị xóa / tách ra mà tường ở đó vẫn còn → mặt tường đó thôi trát. Khung quét trúng cả thân tường thì nét trát chỉ mất ở những tường bị xóa.
                List<ErasedLine> bare = here.Where(e => e.Finish && pointed?.Clicked(e.Handle) != true && (swept.Count == 0 || pointed?.Knows(e.Handle) != true)).ToList();
                if (bare.Count > 0)
                {
                    List<WallItem> kept = items.Where(w => !removed.Contains(w.Id.Handle.Value)).ToList();
                    List<WallRegionLoop> now = Finishes(renderer, space, level, kept.Select(w => w.Wall)
                        .Concat(created.Where(c => c.Space == space && (c.Wall.LevelId ?? string.Empty) == level).Select(c => c.Wall)).ToList());
                    List<WallRegionLoop> gone = bare.SelectMany(e => e.Data?.Loops.Select(l => l.ToLoop()) ?? now.Where(l => SameLoop(l, e.Vertices))).ToList();
                    Unplaster(tr, db, renderer, space, level, WallRegionReuse.FacesOn(now, gone), Array.Empty<long>(), kept, created, dirty, messages);
                }
            }

            if (deleted > 0)
            {
                messages.Add($"đã xóa {deleted} tường");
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

        private static string Key(long wallHandle, string openingId) => wallHandle.ToString(CultureInfo.InvariantCulture) + "/" + openingId;
    }
}
