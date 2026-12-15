using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Hatching;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.UI.Feedback;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.StandardsAssignCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>
    /// Gán / hút layer và vật liệu từ tab ⚙ Tiêu chuẩn (kiểu C 15/12, ADR-0028): bấm ô layer / vật liệu = gán cho đối tượng đang chọn (chưa chọn → chỉ chọn dòng, không hỏi);
    /// icon hút = bấm một đối tượng trên bản vẽ → tab chọn đúng dòng. Mỗi lần gán là MỘT bước UNDO. Đối tượng trên layer khóa → bỏ qua, báo số.
    /// </summary>
    public sealed class StandardsAssignCommands
    {
        [CommandMethod(SettingsCommandNames.LayerAssign, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void LayerAssign()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            LayerDefinition? layer = StandardsPick.PendingLayer;
            StandardsPick.PendingLayer = null;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            if (layer is null || string.IsNullOrWhiteSpace(layer.Layer))
            {
                ed.WriteMessage("\nTP-Arch: bấm một layer trên tab ⚙ Tiêu chuẩn.");
                return;
            }

            ObjectId[]? ids = Selection(ed);
            if (ids is null)
            {
                return;
            }

            try
            {
                int done = 0;
                int skipped = 0;
                doc.Database.Run(tr =>
                {
                    ObjectId layerId = SymbolTables.EnsureLayer(tr, doc.Database, layer);
                    foreach (ObjectId id in ids)
                    {
                        try
                        {
                            if (tr.GetObject(id, OpenMode.ForWrite, false, false) is Entity entity)
                            {
                                entity.LayerId = layerId;
                                done++;
                            }
                        }
                        catch (Autodesk.AutoCAD.Runtime.Exception)
                        {
                            skipped++; // layer khóa / đối tượng không mở ghi được
                        }
                    }
                });

                ed.SetImpliedSelection(Array.Empty<ObjectId>());
                string text = $"Đã đưa {done} đối tượng vào layer {layer.Layer}" + (skipped > 0 ? $" — bỏ qua {skipped} (layer khóa)" : string.Empty);
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                Toasts.Success(text);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi gán layer.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi gán layer — {ex.Message}");
                Toasts.Error("Không gán được layer — " + ex.Message);
            }
        }

        [CommandMethod(SettingsCommandNames.LayerPick, CommandFlags.Modal | CommandFlags.NoUndoMarker | CommandFlags.NoHistory)]
        public void LayerPick()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            PromptEntityResult picked = doc.Editor.GetEntity("\nBấm đối tượng để lấy layer: ");
            if (picked.Status != PromptStatus.OK)
            {
                return;
            }

            string name = doc.ReadOnly(tr => tr.GetObject(picked.ObjectId, OpenMode.ForRead) is Entity entity ? entity.Layer : string.Empty);
            if (name.Length == 0)
            {
                return;
            }

            StandardsPick.RaiseLayerPicked(name);
            Toasts.Info("Layer " + name);
        }

        [CommandMethod(SettingsCommandNames.MaterialAssign, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void MaterialAssign()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            MaterialDefinition? material = StandardsPick.PendingMaterial;
            StandardsPick.PendingMaterial = null;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            if (material is null || string.IsNullOrWhiteSpace(material.Hatch))
            {
                ed.WriteMessage("\nTP-Arch: bấm một vật liệu có mẫu hatch trên tab ⚙ Tiêu chuẩn.");
                return;
            }

            ObjectId[]? ids = Selection(ed);
            if (ids is null)
            {
                return;
            }

            try
            {
                int done = 0;
                int skipped = 0;
                double viewScale = StandardsPick.PendingScale > 0 ? StandardsPick.PendingScale : 100;
                double scale = HatchPatternCatalog.ScaleFor(doc.Database, material.Hatch, HatchDensity.PaperSpacingOrDefault(material.HatchSpacing), viewScale,
                    material.HatchScale);
                HatchPatternType type = HatchPatternCatalog.TypeOf(material.Hatch);
                doc.Database.Run(tr =>
                {
                    foreach (ObjectId id in ids)
                    {
                        try
                        {
                            if (tr.GetObject(id, OpenMode.ForWrite, false, false) is Hatch hatch)
                            {
                                hatch.PatternScale = scale > 0 ? scale : 1;
                                hatch.SetHatchPattern(type, material.Hatch);
                                if (Math.Abs(material.HatchAngle) > TPArch.Core.Geometry.Tolerance.Unit)
                                {
                                    hatch.PatternAngle = material.HatchAngleRadians; // góc chỉ đặt SAU khi có mẫu (EntityFactory.FillHatch)
                                    hatch.SetHatchPattern(type, material.Hatch);
                                }

                                hatch.EvaluateHatch(true);
                                done++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                        catch (Autodesk.AutoCAD.Runtime.Exception)
                        {
                            skipped++;
                        }
                    }
                });

                ed.SetImpliedSelection(Array.Empty<ObjectId>());
                if (done == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có hatch nào trong vùng chọn.");
                    Toasts.Warning("Chọn hatch để đổi vật liệu");
                    return;
                }

                string text = $"Đã đổi {done} hatch sang {material.Name}" + (skipped > 0 ? $" — bỏ qua {skipped} đối tượng không phải hatch / layer khóa" : string.Empty);
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                Toasts.Success(text);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi gán vật liệu.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi gán vật liệu — {ex.Message}");
                Toasts.Error("Không gán được vật liệu — " + ex.Message);
            }
        }

        [CommandMethod(SettingsCommandNames.MaterialPick, CommandFlags.Modal | CommandFlags.NoUndoMarker | CommandFlags.NoHistory)]
        public void MaterialPick()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            var options = new PromptEntityOptions("\nBấm một hatch để lấy vật liệu: ");
            options.SetRejectMessage("\nChỉ chọn hatch.");
            options.AddAllowedClass(typeof(Hatch), true);
            PromptEntityResult picked = doc.Editor.GetEntity(options);
            if (picked.Status != PromptStatus.OK)
            {
                return;
            }

            string pattern = doc.ReadOnly(tr => tr.GetObject(picked.ObjectId, OpenMode.ForRead) is Hatch hatch ? hatch.PatternName : string.Empty);
            if (pattern.Length == 0)
            {
                return;
            }

            StandardsPick.RaiseMaterialPicked(pattern);
        }

        /// <summary>
        /// Chỉ vùng chọn sẵn (pickfirst): chưa chọn gì → null, không hỏi — bấm ô trên tab khi chưa chọn chỉ là chọn dòng để sửa (dòng nhắc tab: "Chọn đối tượng → bấm").
        /// </summary>
        private static ObjectId[]? Selection(Editor ed)
        {
            PromptSelectionResult result = ed.SelectImplied();
            return result.Status == PromptStatus.OK && result.Value != null && result.Value.Count > 0 ? result.Value.GetObjectIds() : null;
        }
    }
}
