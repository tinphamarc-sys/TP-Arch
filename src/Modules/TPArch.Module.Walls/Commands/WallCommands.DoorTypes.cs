using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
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
            Run("thiết lập kiểu cửa", (doc, ed, settings) =>
            {
                DoorTypeStore? store = WallsRuntime.DoorTypes;
                Database db = doc.Database;
                var warnings = new List<string>();
                var types = new List<DoorType>();
                var usage = new Dictionary<string, int>(StringComparer.Ordinal);
                db.Run(tr =>
                {
                    types = DoorTypeStore.Read(tr, db, settings, out _);
                    foreach (WallItem item in WallSelection.All(tr, db, warnings))
                    {
                        foreach (WallOpening opening in item.Wall.Openings.Where(o => o.TypeId.Length > 0))
                        {
                            usage[opening.TypeId] = usage.TryGetValue(opening.TypeId, out int n) ? n + 1 : 1;
                        }
                    }
                });

                string select = string.Empty;
                if (store != null)
                {
                    select = store.PendingSelect.Length > 0 ? store.PendingSelect : store.CurrentId;
                    store.PendingSelect = string.Empty;
                }

                var viewModel = new DoorTypesDialogViewModel(types, usage, settings, select);
                var dialog = new DoorTypesDialog(viewModel);
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                List<DoorType> result = dialog.Result;
                var before = types.ToDictionary(t => t.Id, t => JsonCodec.Serialize(t), StringComparer.Ordinal);
                List<DoorType> changed = result
                    .Where(t => !before.TryGetValue(t.Id, out string? json) || !string.Equals(json, JsonCodec.Serialize(t), StringComparison.Ordinal))
                    .ToList();

                // Block cửa tự vẽ phải có trong bản vẽ trước khi vẽ lại (ngoài transaction).
                foreach (DoorType type in changed)
                {
                    DoorBlocks.EnsureFor(db, WallsRuntime.Library, type.Style, warnings);
                }

                int updated = 0;
                var renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    DoorTypeStore.Write(tr, db, result);
                    if (changed.Count == 0)
                    {
                        return;
                    }

                    updated += ApplyTypeChanges(tr, r, WallSelection.All(tr, db, warnings).Concat(NestedDoors.BlockWalls(tr, db, warnings)), changed, warnings);
                    updated += UpdateFreeDoors(tr, db, r, changed); // cửa tự do theo kiểu (10/12)
                });

                if (store != null && DoorTypeRules.Find(result, viewModel.SelectedId) != null)
                {
                    store.CurrentId = viewModel.SelectedId;
                }

                ed.WriteMessage($"\nTP-Arch: đã lưu {result.Count} kiểu cửa" + (updated > 0 ? $", cập nhật {updated} cửa theo kiểu mới." : "."));
                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
            });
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
