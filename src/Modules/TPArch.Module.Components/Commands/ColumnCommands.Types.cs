using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using ColumnType = TPArch.Core.Components.ColumnType;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Module.Components.Services;
using TPArch.Module.Components.ViewModels;
using TPArch.Module.Components.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Components.Commands
{
    /// <summary>
    /// Kiểu cột (R3a): bảng giữa màn hình — danh sách kiểu + tiết diện + hình xem trước. OK → ghi bộ kiểu vào NOD và vẽ lại MỌI cột
    /// thuộc kiểu vừa sửa trong cùng một transaction (UNDO một lần).
    /// </summary>
    public sealed partial class ComponentCommands
    {
        [CommandMethod(ComponentCommandNames.ColumnTypes)]
        public void ColumnTypes()
        {
            try
            {
                ColumnTypesBody();
            }
            finally
            {
                TPArch.Cad.AutoCAD.CommandResume.Run(ComponentCommandNames.ColumnTypes); // V3: bảng mở từ ⚙ của mini panel lúc vẽ → đóng bảng là vẽ tiếp
            }
        }

        private void ColumnTypesBody()
        {
            Run("thiết lập kiểu cột", (doc, ed, settings) =>
            {
                ColumnTypeStore? store = ComponentsRuntime.ColumnTypes;
                Database db = doc.Database;
                List<ColumnType> types = new List<ColumnType>();
                var usage = new Dictionary<string, int>(StringComparer.Ordinal);
                db.Run(tr =>
                {
                    types = ColumnTypeStore.Read(tr, db, out _);
                    foreach (ColumnItem item in ColumnReader.All(tr, db))
                    {
                        string id = item.Column.TypeId;
                        if (id.Length > 0)
                        {
                            usage[id] = usage.TryGetValue(id, out int n) ? n + 1 : 1;
                        }
                    }
                });

                string select = string.Empty;
                if (store != null)
                {
                    select = store.PendingSelect.Length > 0 ? store.PendingSelect : store.CurrentId;
                    store.PendingSelect = string.Empty;
                }

                var viewModel = new ColumnTypesDialogViewModel(types, usage, MaterialOptions(settings), select);
                var dialog = new ColumnTypesDialog(viewModel);
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                List<ColumnType> result = dialog.Result;
                var before = types.ToDictionary(t => t.Id, t => JsonCodec.Serialize(t), StringComparer.Ordinal);
                var changed = new HashSet<string>(
                    result.Where(t => !before.TryGetValue(t.Id, out string? json) || !string.Equals(json, JsonCodec.Serialize(t), StringComparison.Ordinal))
                        .Select(t => t.Id),
                    StringComparer.Ordinal);

                int updated = 0;
                var warnings = new List<string>();
                db.Run(tr =>
                {
                    ColumnTypeStore.Write(tr, db, result);
                    if (changed.Count == 0)
                    {
                        return;
                    }

                    var renderer = new ColumnRenderer(tr, db, settings);
                    foreach (ColumnItem item in ColumnReader.All(tr, db))
                    {
                        ColumnType? type = ColumnRules.Find(result, item.Column.TypeId);
                        if (type is null || !changed.Contains(type.Id) || !ColumnRules.ApplyTo(type, item.Column))
                        {
                            continue;
                        }

                        renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Column);
                        updated++;
                    }

                    warnings.AddRange(renderer.Warnings);
                    if (updated > 0)
                    {
                        new BeamRenderer(tr, db, settings).RetrimAll(); // tiết diện cột đổi → nét dầm cắt lại
                    }
                });

                if (store != null && ColumnRules.Find(result, viewModel.SelectedId) != null)
                {
                    store.CurrentId = viewModel.SelectedId;
                }

                ed.WriteMessage($"\nTP-Arch: đã lưu {result.Count} kiểu cột" + (updated > 0 ? $", vẽ lại {updated} cột theo kiểu mới." : "."));
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Danh sách vật liệu cho ô Vật liệu của bảng Kiểu cột: vật liệu bản vẽ (⚙ Tiêu chuẩn), thiếu bê tông cốt thép thì thêm bản dùng sẵn.</summary>
        private static List<OptionItem> MaterialOptions(ProjectSettings settings)
        {
            var items = settings.Materials.Where(m => m != null && m.Id.Length > 0).Select(m => new OptionItem(m.Id, m.Name)).ToList();
            if (items.All(i => i.Value != ConstructionMaterials.Concrete))
            {
                MaterialDefinition concrete = ConstructionMaterials.Find(null, ConstructionMaterials.Concrete)!;
                items.Insert(0, new OptionItem(concrete.Id, concrete.Name));
            }

            return items;
        }
    }
}
