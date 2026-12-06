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
    /// Kiểu tường (R2a, spec docs/specs/walls/wall-types.md): bảng giữa màn hình — danh sách kiểu + thông số + trát + hình xem trước.
    /// OK → ghi bộ kiểu vào NOD và vẽ lại MỌI tường thuộc kiểu vừa sửa trong cùng một transaction (UNDO một lần).
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.Types)]
        public void WallTypes()
        {
            try
            {
                WallTypesBody();
            }
            finally
            {
                TPArch.Cad.AutoCAD.CommandResume.Run(WallCommandNames.Types); // V3: bảng mở từ ⚙ của mini panel lúc vẽ → đóng bảng là vẽ tiếp
            }
        }

        private void WallTypesBody()
        {
            Run("thiết lập kiểu tường", (doc, ed, settings) =>
            {
                WallTypeStore? store = WallsRuntime.Types;
                Database db = doc.Database;
                var warnings = new List<string>();
                List<WallType> types = new List<WallType>();
                var usage = new Dictionary<string, int>(StringComparer.Ordinal);
                int untyped = 0;
                db.Run(tr =>
                {
                    types = WallTypeStore.Read(tr, db, settings, out _);
                    foreach (WallItem item in WallSelection.All(tr, db, warnings))
                    {
                        if (string.IsNullOrEmpty(item.Wall.TypeId))
                        {
                            untyped++;
                            continue;
                        }

                        usage[item.Wall.TypeId] = usage.TryGetValue(item.Wall.TypeId, out int n) ? n + 1 : 1;
                    }
                });

                string select = string.Empty;
                if (store != null)
                {
                    select = store.PendingSelect.Length > 0 ? store.PendingSelect : store.CurrentId;
                    store.PendingSelect = string.Empty;
                }

                var viewModel = new WallTypesDialogViewModel(types, usage, settings, select);
                var dialog = new WallTypesDialog(viewModel);
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                List<WallType> result = dialog.Result;
                var before = types.ToDictionary(t => t.Id, t => JsonCodec.Serialize(t), StringComparer.Ordinal);
                var changed = new HashSet<string>(
                    result.Where(t => !before.TryGetValue(t.Id, out string? json) || !string.Equals(json, JsonCodec.Serialize(t), StringComparison.Ordinal))
                        .Select(t => t.Id),
                    StringComparer.Ordinal);

                int updated = 0;
                var renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    WallTypeStore.Write(tr, db, result);
                    if (changed.Count == 0)
                    {
                        return;
                    }

                    // T2: phía ngoài tính trên bản vẽ TRƯỚC khi sửa (tường ngoài giữ mặt ngoài, dày thêm vào trong).
                    List<WallItem> items = WallSelection.All(tr, db, warnings);
                    List<Wall> snapshot = items.Select(i => JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(i.Wall))).ToList();
                    foreach (WallItem item in items)
                    {
                        WallType? type = WallTypeRules.Find(result, item.Wall.TypeId);
                        if (type is null || !changed.Contains(type.Id)
                            || !WallTypeRules.ApplyTo(type, item.Wall, WallExterior.ExteriorSideOnLevel(item.Wall, snapshot)))
                        {
                            continue;
                        }

                        var reference = (Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                        r.Update(reference, item.Wall);
                        updated++;
                    }
                });

                if (store != null && WallTypeRules.Find(result, viewModel.SelectedId) != null)
                {
                    store.CurrentId = viewModel.SelectedId;
                }

                ed.WriteMessage($"\nTP-Arch: đã lưu {result.Count} kiểu tường"
                    + (updated > 0 ? $", vẽ lại {updated} tường theo kiểu mới." : "."));
                if (untyped > 0)
                {
                    ed.WriteMessage($"\n  {untyped} tường cũ chưa có kiểu — bấm chọn tường, chọn kiểu ở tab Tường rồi ✔ Cập nhật để gán.");
                }

                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                if (updated > 0)
                {
                    AutoJoin(ed, db, settings); // đổi bề dày → chỗ giao tính lại
                }

                UpdateSchedules(db, settings, result); // mã / mô tả / khối lượng theo kiểu mới
            });
        }
    }
}
