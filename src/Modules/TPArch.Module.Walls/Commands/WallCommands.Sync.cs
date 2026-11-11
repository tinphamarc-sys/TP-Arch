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
        /// (vẽ lại, cửa đi theo, bản sao thành tường mới), sửa thuộc tính MA_KIEU · DAY · CAO · CAO_DO_CHAN. Sửa
        /// không hợp lệ → cửa về như cũ + báo. <see cref="OpeningSyncWatcher"/> tự gửi bản _AUTO lúc rảnh (chỉ đồng bộ đối tượng vừa sửa trong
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
            List<WallItem> walls = WallSelection.All(tr, db, messages);
            Dictionary<long, WallItem> byHandle = walls.ToDictionary(w => w.Id.Handle.Value);

            Dictionary<long, DoorRefState> doors = OpeningRefScanner.All(tr, db).ToDictionary(d => d.Id.Handle.Value);
            var dirty = new HashSet<long>();
            var erase = new HashSet<ObjectId>();
            List<WallType>? wallTypes = null;

            // 0. Vùng gộp tường bị kéo grip / STRETCH / MOVE / ROTATE / ERASE / COPY bằng lệnh AutoCAD (W4, ADR-0021).
            SyncRegions(tr, db, renderer, scope, walls, dirty, messages, ref wallTypes);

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

            // 1b. Block tường vừa sửa (I4): bản COPY → tường mới; sửa thuộc tính MA_KIEU / DAY / CAO / CAO_DO_CHAN → dữ liệu tường.
            foreach (WallItem item in walls.Where(w => OpeningRefScanner.InScope(scope, w.Id.Handle.Value)))
            {
                (BimFingerprint Stored, BimFingerprint Actual)? state = OpeningRefScanner.WallState(tr, item);
                if (!state.HasValue)
                {
                    continue;
                }

                BimFingerprint stored = state.Value.Stored;
                BimFingerprint actual = state.Value.Actual;

                if (stored.Handle != actual.Handle)
                {
                    dirty.Add(item.Id.Handle.Value); // WallRenderer.Update cấp mã mới cho bản sao
                    continue;
                }

                List<FieldChange> edits = OpeningRefScanner.WallAttributeChanges(stored, actual);
                if (edits.Count == 0)
                {
                    continue;
                }

                wallTypes ??= WallTypeStore.Read(tr, db, WallsRuntime.Settings.GetCurrent(), out _);
                int exterior = WallExterior.ExteriorSideOnLevel(item.Wall, walls.Select(w => w.Wall));
                WallSyncResult result = WallSync.ApplyAttributes(item.Wall, edits, wallTypes, exterior);
                dirty.Add(item.Id.Handle.Value); // lỗi → vẽ lại đưa thuộc tính về như cũ
                messages.AddRange(result.Ok
                    ? new[] { $"cập nhật tường {item.Wall.Name}" }.Concat(result.Notes)
                    : result.Errors.Select(e => $"tường {item.Wall.Name}: {e} — trả về như cũ"));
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
            HashSet<long> dirty, List<string> messages, ref List<WallType>? wallTypes)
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
            var results = new List<(RegionState Region, List<WallItem> Owners, WallRegionApplyResult Result)>();
            var blocked = new HashSet<string>(StringComparer.Ordinal); // tường có mảnh vùng không áp được — vùng khác không được đổi tường đó
            foreach (RegionState region in regions)
            {
                if (region.Change == RegionChange.Erased)
                {
                    renderer.TouchLevel(region.Space, region.Level);
                    messages.Add("vùng tường bị xóa — đã vẽ lại (muốn xóa tường thì xóa nét tim)");
                    continue;
                }

                if (region.Change == RegionChange.Copy)
                {
                    renderer.TouchLevel(region.Space, region.Level);
                    messages.Add("bỏ bản sao vùng tường (muốn chép tường thì COPY nét tim)");
                    continue;
                }

                if (region.Data is null || !edited.Contains(region.Outer))
                {
                    continue;
                }

                var ids = new HashSet<string>(region.Data.WallIds, StringComparer.Ordinal);
                List<WallItem> owners = walls.Where(w => ids.Contains(w.Wall.Id) && owner[w.Id.Handle.Value] == region.Space
                    && (w.Wall.LevelId ?? string.Empty) == region.Level).ToList();
                if (owners.Any(w => OpeningRefScanner.IsMoved(tr, w) || OpeningRefScanner.IsCarrierCopy(tr, w)))
                {
                    renderer.TouchLevel(region.Space, region.Level); // nét tim dời / chép cùng lúc → tường theo nét tim
                    blocked.UnionWith(region.Data.WallIds);
                    continue;
                }

                // Tường còn mảnh ở vùng khác KHÔNG bị sửa (cửa / cột chia tường) → chỉ kéo đầu được.
                var shared = new HashSet<string>(region.Neighbours.Where(n => !edited.Contains(n.Key)).SelectMany(n => n.Value), StringComparer.Ordinal);
                wallTypes ??= WallTypeStore.Read(tr, db, WallsRuntime.Settings.GetCurrent(), out _);
                Dictionary<string, Wall> byId = owners.GroupBy(w => w.Wall.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Wall, StringComparer.Ordinal);
                results.Add((region, owners, WallRegionApply.Apply(region.Data, region.Current, byId, wallTypes, shared)));
            }

            // Một tường ở nhiều vùng cùng bị sửa (STRETCH qua cửa): các vùng phải cho cùng một kết quả, khác → không hiểu cả các vùng đó.
            var outcome = new Dictionary<string, Wall>(StringComparer.Ordinal);
            var conflicts = new HashSet<string>(StringComparer.Ordinal);
            foreach ((_, _, WallRegionApplyResult result) in results.Where(r => !r.Result.Unknown))
            {
                foreach (KeyValuePair<string, Wall> updated in result.Updated)
                {
                    if (outcome.TryGetValue(updated.Key, out Wall? earlier) && !WallRegionApply.SameResult(earlier, updated.Value))
                    {
                        conflicts.Add(updated.Key);
                    }

                    outcome[updated.Key] = updated.Value;
                }
            }

            // Vùng không áp được (không hiểu / xung đột / nét tim dời) → mọi vùng khác đổi cùng tường đó cũng không áp (một mảnh dời cả tường sẽ làm mất hình mảnh kia);
            // lặp tới khi không loại thêm vùng nào.
            var reasons = new Dictionary<int, string>();
            bool more = true;
            while (more)
            {
                more = false;
                for (int i = 0; i < results.Count; i++)
                {
                    if (reasons.ContainsKey(i))
                    {
                        continue;
                    }

                    WallRegionApplyResult result = results[i].Result;
                    string? reason = result.Unknown ? result.Reason
                        : result.Updated.Keys.Any(conflicts.Contains) ? "Một tường bị sửa khác nhau ở hai vùng."
                        : result.Updated.Keys.Any(blocked.Contains) ? "Tường còn mảnh ở vùng khác chưa hiểu được."
                        : null;
                    if (reason != null)
                    {
                        reasons[i] = reason;
                        blocked.UnionWith(results[i].Region.Data!.WallIds);
                        more = true;
                    }
                }
            }

            var applied = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < results.Count; i++)
            {
                (RegionState region, List<WallItem> owners, WallRegionApplyResult result) = results[i];
                if (reasons.TryGetValue(i, out string? reason))
                {
                    // Giữ hình người dùng sửa (không vẽ đè) tới lần tường tầng này được vẽ lại (sửa bằng tool / ⟳ Vẽ lại tường).
                    string names = string.Join(", ", owners.Select(w => w.Wall.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(4));
                    renderer.Keep(region.Space, region.Level, $"Vùng tường {names}: {reason.TrimEnd('.')}");
                    continue;
                }

                foreach (KeyValuePair<string, Wall> updated in result.Updated)
                {
                    WallItem item = owners.First(w => w.Wall.Id == updated.Key);
                    item.Wall = updated.Value;
                    dirty.Add(item.Id.Handle.Value);
                    if (applied.Add(updated.Key))
                    {
                        messages.Add($"cập nhật tường {updated.Value.Name} theo vùng đã sửa");
                    }
                }

                messages.AddRange(result.Notes);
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
