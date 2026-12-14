using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Kiểu cửa (R2c, spec docs/specs/walls/door-types.md): bảng giữa màn hình. Lưu → ghi NOD + cập nhật MỌI cửa thuộc kiểu vừa đổi
    /// (giữ vị trí / bản lề / hướng mở; đổi bề rộng giữ khoảng cách tới nách gần) trong một transaction.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.DoorTypes)]
        public void DoorTypesCommand()
        {
            try
            {
                DoorTypesCommandBody();
            }
            finally
            {
                TPArch.Cad.AutoCAD.CommandResume.Run(WallCommandNames.DoorTypes); // V3: bảng mở từ ⚙ của mini panel lúc vẽ → đóng bảng là vẽ tiếp
            }
        }

        private void DoorTypesCommandBody()
        {
            Run("mã cửa", (doc, ed, settings) =>
            {
                DoorTypeStore? store = WallsRuntime.DoorTypes;
                Database db = doc.Database;
                var warnings = new List<string>();
                var types = new List<DoorType>();
                var tally = new DoorCodeTally();
                db.Run(tr =>
                {
                    types = DoorTypeStore.Read(tr, db, settings, out _);
                    tally = DoorCodeRules.Tally(types, DoorCodeCensus.Collect(tr, db, warnings)); // spec door-codes câu 2: File / Block / Xref
                });

                string select = string.Empty;
                if (store != null)
                {
                    select = store.PendingSelect.Length > 0 ? store.PendingSelect : store.CurrentId;
                    store.PendingSelect = string.Empty;
                }

                var viewModel = new DoorTypesDialogViewModel(types, tally, settings, select);
                var dialog = new DoorTypesDialog(viewModel);
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                SaveDoorCodes(ed, db, settings, types, dialog.Result, viewModel.Removals, viewModel.PurgeBlocks, viewModel.SelectedId);
            });
        }

        /// <summary>
        /// Lưu bảng Mã cửa (spec door-codes): ghi kiểu, chuyển / xóa cửa của mã bị xóa, cập nhật cửa của mã đổi (đổi tên, R × C, bậu…), dọn block cửa bỏ đi; một lệnh = một bước UNDO
        /// (gọi trong lệnh). <paramref name="types"/> = kiểu trước khi sửa, <paramref name="result"/> = sau.
        /// </summary>
        internal static void SaveDoorCodes(
            Editor ed, Database db, ProjectSettings settings, List<DoorType> types, List<DoorType> result, IReadOnlyDictionary<string, string> removals, bool purge, string selectedId)
        {
            DoorTypeStore? store = WallsRuntime.DoorTypes;
            var warnings = new List<string>();
            Dictionary<string, string> resolved = DoorCodeRules.Resolve(removals);
            var before = types.ToDictionary(t => t.Id, t => JsonCodec.Serialize(t), StringComparer.Ordinal);
            List<DoorType> changed = result
                .Where(t => !before.TryGetValue(t.Id, out string? json) || !string.Equals(json, JsonCodec.Serialize(t), StringComparison.Ordinal))
                .ToList();

            // Block cửa tự vẽ phải có trong bản vẽ trước khi vẽ lại (ngoài transaction).
            foreach (DoorType type in changed.Concat(result.Where(t => resolved.ContainsValue(t.Id))))
            {
                DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, warnings);
            }

            int updated = 0;
            int moved = 0;
            int deleted = 0;
            var renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                DoorTypeStore.Write(tr, db, result);
                if (resolved.Count > 0)
                {
                    (moved, deleted) = ApplyRemovals(tr, db, r, resolved, result, warnings); // câu 3: cửa của mã bị xóa → mã khác / xóa
                }

                if (changed.Count == 0)
                {
                    return;
                }

                updated += ApplyTypeChanges(tr, r, WallSelection.All(tr, db, warnings).Concat(NestedDoors.BlockWalls(tr, db, warnings)), changed, warnings);
                updated += UpdateFreeDoors(tr, db, r, changed); // cửa tự do theo kiểu (10/12)
            });

            if (moved + deleted > 0 && WallsRuntime.Session.IsEditingOpening)
            {
                WallsRuntime.Session.EndOpeningEdit(); // cửa đang mở panel có thể vừa bị xóa / đổi mã
                WallsRuntime.DoorPanel?.Hide();
            }

            if (store != null)
            {
                string current = DoorTypeRules.Find(result, selectedId) != null ? selectedId
                    : resolved.TryGetValue(store.CurrentId, out string? target) && target.Length > 0 ? target
                    : DoorTypeRules.Find(result, store.CurrentId) != null ? store.CurrentId : result[0].Id;
                store.CurrentId = current;
            }

            if (updated + moved + deleted > 0)
            {
                UpdateSchedules(db, settings);
            }

            int purged = purge ? db.Run(tr => PurgeDoorBlocks(tr, db)) : 0; // sau bảng thống kê: block bảng vừa dùng không bị dọn nhầm

            var parts = new List<string> { $"đã lưu {result.Count} mã cửa" };
            if (updated > 0)
            {
                parts.Add($"cập nhật {updated} cửa");
            }

            if (moved > 0)
            {
                parts.Add($"chuyển mã {moved} cửa");
            }

            if (deleted > 0)
            {
                parts.Add($"xóa {deleted} cửa");
            }

            if (purged > 0)
            {
                parts.Add($"dọn {purged} block cửa bỏ đi");
            }

            ed.WriteMessage("\nTP-Arch: " + string.Join(", ", parts) + ".");
            TPArch.UI.Feedback.Toasts.Success("Mã cửa: " + string.Join(", ", parts.Skip(1).DefaultIfEmpty("đã lưu")), group: "door.codes");
            PrintWarnings(ed, warnings.Concat(renderer.Warnings));
        }

        /// <summary>
        /// Cửa của mã bị xóa (spec door-codes câu 3) trong file + block: chuyển sang mã đích (giữ chỗ / bản lề / hướng mở; đổi bề rộng giữ khoảng tới nách gần) hoặc xóa (ô tường khép,
        /// cửa tự do + hình mặt đứng / mặt cắt kéo ra bị xóa). Cửa Riêng / cửa xref giữ nguyên. Trả (số cửa chuyển, số cửa xóa).
        /// </summary>
        private static (int Moved, int Deleted) ApplyRemovals(
            Transaction tr, Database db, WallRenderer r, IReadOnlyDictionary<string, string> resolved, IReadOnlyList<DoorType> result, List<string> warnings)
        {
            int moved = 0, deleted = 0, lost = 0;
            foreach (WallItem item in WallSelection.All(tr, db, warnings).Concat(NestedDoors.BlockWalls(tr, db, warnings)))
            {
                Wall wall = item.Wall;
                int wallMoved = 0, wallDeleted = 0;
                foreach (WallOpening opening in wall.Openings.ToList())
                {
                    switch (DoorCodeRules.Decide(opening, resolved, out string targetId))
                    {
                        case DoorCodeAction.Retype when DoorTypeRules.Find(result, targetId) is DoorType target:
                            DoorTypeRules.ApplyTo(target, opening, ResizedCenter(wall, opening, target.Width));
                            wallMoved++;
                            break;
                        case DoorCodeAction.Retype:
                            lost++;
                            break;
                        case DoorCodeAction.Delete:
                            wall.Openings.Remove(opening);
                            wallDeleted++;
                            break;
                    }
                }

                if (wallMoved + wallDeleted == 0)
                {
                    continue;
                }

                IReadOnlyList<string> errors = WallValidator.Validate(wall);
                if (errors.Count > 0)
                {
                    warnings.Add($"Tường {wall.Name}: không đổi được cửa — {errors[0]}"); // tường giữ nguyên (không ghi)
                    continue;
                }

                r.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), wall);
                moved += wallMoved;
                deleted += wallDeleted;
            }

            ObjectId model = SymbolUtilityServices.GetBlockModelSpaceId(db);
            var owners = new HashSet<ObjectId>();
            foreach ((ObjectId id, FreeDoor door) in FreeDoorEntities.All(tr, db).Concat(NestedDoors.BlockFreeDoors(tr, db)))
            {
                bool plan = FreeDoors.IsPlan(door);
                switch (DoorCodeRules.Decide(door.Opening, resolved, out string targetId))
                {
                    case DoorCodeAction.Retype when DoorTypeRules.Find(result, targetId) is DoorType target:
                        DoorTypeRules.ApplyTo(target, door.Opening, 0);
                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        r.RenderFreeDoor(reference.OwnerId, door, reference, Vector2.Zero, 0);
                        moved += plan ? 1 : 0; // hình mặt đứng / mặt cắt không phải cửa — không đếm
                        break;
                    case DoorCodeAction.Retype:
                        lost++;
                        break;
                    case DoorCodeAction.Delete:
                        Entity entity = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true); // cả cửa trên layer khóa
                        if (entity.OwnerId != model)
                        {
                            owners.Add(entity.OwnerId);
                        }

                        entity.Erase();
                        deleted += plan ? 1 : 0;
                        break;
                }
            }

            foreach (ObjectId owner in owners)
            {
                GroupBlockSpaces.RefreshChain(tr, owner); // cửa trong block: bản chèn vẽ lại ngay (một lần mỗi block)
            }

            if (lost > 0)
            {
                warnings.Add($"{lost} cửa giữ mã cũ — mã đích không còn trong bảng.");
            }

            return (moved, deleted);
        }

        /// <summary>Dọn (spec door-codes câu 4): xóa block cửa tool (<c>…_CUA_…</c>) không còn bản chèn / tham chiếu nào (AutoCAD Purge lọc). Trả số block đã xóa.</summary>
        private static int PurgeDoorBlocks(Transaction tr, Database db)
        {
            var candidates = new ObjectIdCollection();
            foreach (ObjectId id in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                if (tr.GetObject(id, OpenMode.ForRead) is BlockTableRecord record && !record.IsLayout && !record.IsAnonymous && !record.IsFromExternalReference
                    && !record.IsDependent && TPArch.Cad.AutoCAD.Interop.ToolBlocks.Is(record.Name, "TPA_CUA_"))
                {
                    candidates.Add(id);
                }
            }

            if (candidates.Count == 0)
            {
                return 0;
            }

            db.Purge(candidates); // chỉ còn lại các block không ai dùng
            int count = 0;
            foreach (ObjectId id in candidates)
            {
                tr.GetObject(id, OpenMode.ForWrite).Erase();
                count++;
            }

            return count;
        }

        /// <summary>
        /// Áp các kiểu vừa đổi cho mọi cửa trên tường thuộc kiểu đó (giữ vị trí / bản lề / hướng mở; đổi bề rộng giữ khoảng tới nách gần) rồi vẽ lại tường đổi — dùng chung cho bảng
        /// kiểu cửa và mini panel cửa Đồng bộ (11/12). Tường không hợp lệ sau khi đổi → bỏ qua + cảnh báo. Trả số cửa đã đổi.
        /// </summary>
        private static int ApplyTypeChanges(Transaction tr, WallRenderer r, IEnumerable<WallItem> walls, IReadOnlyCollection<DoorType> changed, List<string> warnings)
        {
            int updated = 0;
            foreach (WallItem item in walls)
            {
                Wall wall = item.Wall;
                int count = 0;
                foreach (WallOpening opening in wall.Openings.ToList())
                {
                    DoorType? type = changed.FirstOrDefault(t => t.Id == opening.TypeId);
                    if (type != null && DoorTypeRules.ApplyTo(type, opening, ResizedCenter(wall, opening, type.Width)))
                    {
                        count++;
                    }
                }

                if (count == 0)
                {
                    continue;
                }

                IReadOnlyList<string> errors = WallValidator.Validate(wall);
                if (errors.Count > 0)
                {
                    warnings.Add($"Tường {wall.Name}: không cập nhật được cửa — {errors[0]}");
                    continue;
                }

                var reference = (Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                r.Update(reference, wall);
                updated += count;
            }

            return updated;
        }
    }
}
