using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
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
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    redrawn = Sync(tr, db, r, scope, types, messages);
                });

                foreach (string message in messages.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + message.TrimEnd('.') + ".");
                }

                PrintWarnings(ed, renderer.Warnings);
                if (redrawn > 0)
                {
                    AutoJoin(ed, db, settings);
                }
            });
        }

        /// <summary>Thân lệnh đồng bộ (trong MỘT transaction); trả số tường đã vẽ lại.</summary>
        private static int Sync(Transaction tr, Database db, WallRenderer renderer, ICollection<long>? scope, List<DoorType> types, List<string> messages)
        {
            // Nét tim ẩn (người dùng chốt 01/12): bấm vào tường (vùng gộp) rồi Delete → AutoCAD xóa VÙNG; tool xóa đúng tường đã bấm (nét tim + cửa của nó), vùng dựng lại.
            bool wallErased = false;
            if (WallSelectionWatcher.TakePendingErase(db) is (HashSet<long> pickedRegions, long pickedWall)
                && pickedRegions.Any(h => db.TryGetObjectId(new Handle(h), out ObjectId region) && region.IsErased)
                && db.TryGetObjectId(new Handle(pickedWall), out ObjectId carrierId) && !carrierId.IsErased)
            {
                DBObject carrier = tr.GetObject(carrierId, OpenMode.ForWrite);
                string name = TPArch.Cad.AutoCAD.Walls.WallEntities.TryRead(tr, carrier, out Wall gone) ? gone.Name : string.Empty;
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
            SyncRegions(tr, db, renderer, scope, walls, dirty, messages, ref wallTypes, wallErased);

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
            var copySources = new HashSet<long>();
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
                        erase.Add(door.Id); // tường gốc không còn
                    }

                    continue; // tường đọc lỗi → giữ nguyên cửa (không mất dữ liệu)
                }

                if (owner.Wall.Id != door.Link.WallId)
                {
                    erase.Add(door.Id);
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
                    erase.Add(door.Id); // cửa gốc không còn trong tường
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
                        messages.AddRange(copy.Errors.Select(e => $"bỏ bản sao cửa: {e}"));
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
                dirty.Add(wallHandle); // lỗi → vẽ lại đưa cửa về chỗ cũ
                string label = opening.Name.Length > 0 ? opening.Name : "cửa";
                messages.AddRange(result.Ok
                    ? new[] { $"cập nhật {label} trên tường {owner.Wall.Name}" }.Concat(result.Notes)
                    : result.Errors.Select(e => $"{label}: {e} — trả về như cũ"));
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

            return dirty.Count;
        }

        /// <summary>
        /// Vùng gộp bị sửa (W4): kéo grip / STRETCH / MOVE / ROTATE → tường theo hình mới (Core <see cref="WallRegionApply"/>); không hiểu → GIỮ hình, cảnh báo (người dùng
        /// chốt 10/11); ERASE / COPY vùng → vẽ lại vùng từ tường (tường không đổi). Nét tim dời cùng lúc → theo nét tim (vùng vẽ lại).
        /// </summary>
        private static void SyncRegions(Transaction tr, Database db, WallRenderer renderer, ICollection<long>? scope, List<WallItem> walls,
            HashSet<long> dirty, List<string> messages, ref List<WallType>? wallTypes, bool wallErased = false)
        {
            List<RegionState> regions = WallRegionScanner.Find(tr, db, scope);
            if (regions.Count == 0)
            {
                return;
            }

            // Tường theo không gian + tầng (vùng chỉ gồm tường cùng không gian, cùng tầng — mã tường trùng ở không gian khác / bản COPY chưa đồng bộ không lẫn).
            var owner = new Dictionary<long, ObjectId>();
            foreach (WallItem item in walls)
            {
                owner[item.Id.Handle.Value] = tr.GetObject(item.Id, OpenMode.ForRead).OwnerId;
            }

            var edited = new HashSet<long>(regions.Where(r => r.Change == RegionChange.Edited && r.Data != null && r.Changed).Select(r => r.Outer));
            foreach (RegionState region in regions.Where(r => r.Change != RegionChange.Edited))
            {
                renderer.TouchLevel(region.Space, region.Level);
                if (region.Change == RegionChange.Erased && wallErased)
                {
                    continue; // Delete khi đang chọn một tường: tường đó đã xóa, vùng dựng lại từ các tường còn lại
                }

                messages.Add(region.Change == RegionChange.Erased
                    ? "vùng tường bị xóa — đã vẽ lại (muốn xóa tường: bấm vào tường rồi Delete)"
                    : "bỏ bản sao vùng tường (muốn chép tường: lệnh CO1)");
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
                        : WallRegionApply.Apply(region.Data, region.Current, byId, wallTypes, shared)));
                }

                // Nhiều vùng cùng bị sửa: không hiểu / xung đột / tường đang bị chặn → không áp, chặn lan (Core WallRegionBatch).
                string?[] reasons = WallRegionBatch.Decide(results.Select(r => r.Result).ToList(),
                    results.Select(r => (IReadOnlyCollection<string>)r.Region.Data!.WallIds).ToList(), blocked);
                for (int i = 0; i < results.Count; i++)
                {
                    (RegionState region, List<WallItem> owners, WallRegionApplyResult result) = results[i];
                    if (reasons[i] is string reason)
                    {
                        // Giữ hình người dùng sửa (không vẽ đè) tới lần tường tầng này được vẽ lại (sửa bằng tool / ⟳ Vẽ lại tường).
                        string names = string.Join(", ", owners.Select(w => w.Wall.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(4));
                        renderer.Keep(region.Space, region.Level, $"{(finishPass ? "Lớp trát" : "Vùng tường")} {names}: {reason.TrimEnd('.')}");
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

                    messages.AddRange(result.Notes);
                }
            }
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
