using System;
using System.Collections.Generic;
using System.Linq;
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
                double targetTile = LayerStyles.LinetypeFactor(layer);
                doc.Database.Run(tr =>
                {
                    ObjectId layerId = SymbolTables.EnsureLayer(tr, doc.Database, layer);
                    double targetDrawing = LayerLinetypeScales.Read(tr, layerId);
                    foreach (ObjectId id in ids)
                    {
                        try
                        {
                            if (tr.GetObject(id, OpenMode.ForWrite, false, false) is Entity entity)
                            {
                                // Độ giãn nét theo ô (người dùng 18/12: "chọn vào nét … thông số phải theo nút"): nét người dùng = hệ số ô; nét tool giữ phần tự tính.
                                if (LayerLinetypeScales.Applies(entity))
                                {
                                    double? scale = LinetypeFollow.Assigned(entity.LinetypeScale, LayerLinetypeScales.HasToolData(entity),
                                        StandardsPick.LayerFactor(entity.Layer), targetTile, LayerLinetypeScales.Read(tr, entity.LayerId), targetDrawing);
                                    if (scale.HasValue)
                                    {
                                        entity.LinetypeScale = scale.Value;
                                    }
                                }

                                entity.LayerId = layerId;
                                if (entity.ColorIndex != 256)
                                {
                                    entity.ColorIndex = 256; // bấm ô layer = màu theo layer (người dùng 22/12: "các nút layer … mặc định là màu by layer")
                                }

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
                string text = $"Đã đưa {done} đối tượng vào layer {layer.Layer}" + FactorNote(layer) + (skipped > 0 ? $" — bỏ qua {skipped} (layer khóa)" : string.Empty);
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

        /// <summary>
        /// Bấm ô layer làm hiện hành → màu vẽ mới (CECOLOR) về ByLayer (người dùng 22/12: "các nút layer trong tab tiêu chuẩn … mặc định là màu by layer"). Đã ByLayer thì không đụng.
        /// Như bấm layer + chọn ByLayer trên thanh Properties — người dùng chủ động bấm, không trả lại.
        /// </summary>
        private static void ColorByLayer()
        {
            if (!string.Equals(AcApp.GetSystemVariable("CECOLOR") as string, "BYLAYER", StringComparison.OrdinalIgnoreCase))
            {
                AcApp.SetSystemVariable("CECOLOR", "BYLAYER");
            }
        }

        /// <summary>Chữ thêm vào thông báo khi ô có độ giãn nét khác 1: " · giãn nét ×5".</summary>
        private static string FactorNote(LayerDefinition layer)
        {
            double factor = LayerStyles.LinetypeFactor(layer);
            return Math.Abs(factor - 1) < 1e-9 ? string.Empty : " · giãn nét ×" + TileFieldInput.Format(factor);
        }

        /// <summary>
        /// Bấm ô layer khi chưa chọn đối tượng (người dùng chốt 17/12): layer thành layer hiện hành — bản vẽ chưa có thì tạo theo bộ chuẩn (kể cả layer hệ thống: người dùng chủ động
        /// bấm). Layer đóng băng → không đặt được (như lệnh LAYER của AutoCAD), báo; layer tắt → vẫn đặt, nhắc.
        /// </summary>
        [CommandMethod(SettingsCommandNames.LayerCurrent, CommandFlags.Modal | CommandFlags.NoHistory)]
        public void LayerCurrent()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            LayerDefinition? layer = StandardsPick.PendingLayer;
            StandardsPick.PendingLayer = null;
            if (doc is null || layer is null || string.IsNullOrWhiteSpace(layer.Layer))
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                if (string.Equals(AcApp.GetSystemVariable("CLAYER") as string, layer.Layer, StringComparison.OrdinalIgnoreCase))
                {
                    LinetypeFollower.Sync(doc); // đã hiện hành: chỉ đồng bộ độ giãn nét vẽ mới theo ô (vd. vừa đổi số trên ô) — không mở giao dịch
                    ColorByLayer();
                    Toasts.Info("Layer hiện hành: " + layer.Layer + FactorNote(layer));
                    return; // đã là hiện hành → không mở giao dịch (không thêm bước UNDO rỗng)
                }

                string state = doc.Database.Run(tr =>
                {
                    ObjectId id = SymbolTables.EnsureLayer(tr, doc.Database, layer);
                    var record = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (record.IsFrozen)
                    {
                        return "frozen";
                    }

                    doc.Database.Clayer = id;
                    return record.IsOff ? "off" : string.Empty;
                });

                if (state == "frozen")
                {
                    ed.WriteMessage("\nTP-Arch: layer " + layer.Layer + " đang đóng băng — không đặt làm hiện hành được.");
                    Toasts.Warning("Layer " + layer.Layer + " đang đóng băng");
                    return;
                }

                StandardsPick.SetCurrentLayer(layer.Layer);
                LinetypeFollower.Sync(doc); // sự kiện CLAYER đã đặt — gọi lại cho chắc (đặt rồi thì không đổi gì)
                ColorByLayer();
                string text = "Layer hiện hành: " + layer.Layer + FactorNote(layer) + (state == "off" ? " (đang tắt)" : string.Empty);
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                Toasts.Success(text);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi đặt layer hiện hành.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi đặt layer hiện hành — {ex.Message}");
                Toasts.Error("Không đặt được layer hiện hành — " + ex.Message);
            }
        }

        /// <summary>
        /// Chuột phải ô layer › Làm layer dim / hatch (người dùng chốt 17/12): đặt DIMLAYER / HPLAYER — dim / hatch người dùng vẽ tự vào layer đó; "Theo layer hiện hành" = "."
        /// như AutoCAD gốc. Tab đã ghi lựa chọn vào bản nháp bộ chuẩn; Áp chuẩn đặt lại cho bản vẽ khác (<see cref="ApplyRoutes"/>).
        /// </summary>
        [CommandMethod(SettingsCommandNames.LayerRoute, CommandFlags.Modal | CommandFlags.NoHistory)]
        public void LayerRoute()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            LayerRouteKind? kind = StandardsPick.PendingRoute;
            LayerDefinition? layer = StandardsPick.PendingRouteLayer;
            StandardsPick.PendingRoute = null;
            StandardsPick.PendingRouteLayer = null;
            if (doc is null || kind is null)
            {
                return;
            }

            try
            {
                string label = kind == LayerRouteKind.Dim ? "dim" : "hatch";
                bool hasLayer = layer != null && !string.IsNullOrWhiteSpace(layer.Layer);
                if (hasLayer && !LayerExists(doc, layer!.Layer))
                {
                    doc.Database.Run(tr => SymbolTables.EnsureLayer(tr, doc.Database, layer!));
                }

                SetRoute(kind.Value, hasLayer ? layer!.Layer : LayerGroups.UseCurrent);
                string text = hasLayer ? $"Layer {label}: {layer!.Layer}" : $"Layer {label}: theo layer hiện hành";
                doc.Editor.WriteMessage("\nTP-Arch: " + text + ".");
                Toasts.Success(text);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi đặt layer dim / hatch.", ex);
                doc.Editor.WriteMessage($"\nTP-Arch: lỗi khi đặt layer dim / hatch — {ex.Message}");
                Toasts.Error("Không đặt được layer dim / hatch — " + ex.Message);
            }
        }

        /// <summary>Áp chuẩn: DIMLAYER / HPLAYER theo bộ chuẩn (gọi SAU giao dịch áp layer — layer thường đã có). Chỉ đặt biến khác giá trị hiện có.</summary>
        internal static void ApplyRoutes(Document doc, ProjectSettings settings)
        {
            foreach ((LayerRouteKind kind, string id) in new[] { (LayerRouteKind.Dim, settings.DimLayer), (LayerRouteKind.Hatch, settings.HatchLayer) })
            {
                string value = LayerGroups.RouteValue(settings, id);
                if (value != LayerGroups.UseCurrent && !LayerExists(doc, value))
                {
                    value = LayerGroups.UseCurrent; // tên layer lỗi / chưa tạo được → không để biến trỏ layer không có
                }

                SetRoute(kind, value);
            }
        }

        private static void SetRoute(LayerRouteKind kind, string value)
        {
            string name = kind == LayerRouteKind.Dim ? "DIMLAYER" : "HPLAYER";
            string current = AcApp.GetSystemVariable(name) as string ?? string.Empty;
            if (value == LayerGroups.UseCurrent ? IsUseCurrent(current) : string.Equals(current, value, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            AcApp.SetSystemVariable(name, value);
        }

        /// <summary>DIMLAYER / HPLAYER đang "theo layer hiện hành" ("." — AutoCAD có bản trả chữ "Use Current").</summary>
        private static bool IsUseCurrent(string value) =>
            value.Length == 0 || value == LayerGroups.UseCurrent || value.StartsWith("Use Current", StringComparison.OrdinalIgnoreCase);

        private static bool LayerExists(Document doc, string name)
        {
            try
            {
                return doc.ReadOnly(tr => ((LayerTable)tr.GetObject(doc.Database.LayerTableId, OpenMode.ForRead)).Has(name));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return false; // tên không hợp lệ
            }
        }

        /// <summary>
        /// Hút layer (người dùng chốt 19/12, spec settings/harvest.md): bấm liên tiếp các đối tượng, Enter = xong; mỗi lần đọc tên + màu / kiểu nét / độ dày / trong suốt của layer
        /// rồi báo tab — tab thêm ô layer nếu chưa có (vào bản nháp, bấm Lưu để giữ). Chỉ đọc bản vẽ.
        /// </summary>
        [CommandMethod(SettingsCommandNames.LayerPick, CommandFlags.Modal | CommandFlags.NoUndoMarker | CommandFlags.NoHistory)]
        public void LayerPick()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            var options = new PromptEntityOptions("\nChọn đối tượng để thêm layer [Enter = xong]: ") { AllowNone = true };
            while (true)
            {
                PromptEntityResult picked = doc.Editor.GetEntity(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return; // Enter / Esc = xong
                }

                try
                {
                    PickedLayer? layer = doc.ReadOnly(tr => ReadLayer(tr, picked.ObjectId));
                    if (layer != null)
                    {
                        StandardsPick.RaiseLayerPicked(layer);
                    }
                }
                catch (System.Exception ex)
                {
                    SettingsRuntime.Logger?.Error("Không đọc được layer của đối tượng.", ex);
                    doc.Editor.WriteMessage("\nTP-Arch: không đọc được layer — " + ex.Message);
                }
            }
        }

        private static PickedLayer? ReadLayer(Transaction tr, ObjectId id)
        {
            if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(tr.GetObject(entity.LayerId, OpenMode.ForRead) is LayerTableRecord record))
            {
                return null;
            }

            var layer = new PickedLayer { Name = record.Name, LineWeight = (int)record.LineWeight };
            Autodesk.AutoCAD.Colors.Color color = record.Color;
            if (color.IsByColor)
            {
                layer.TrueColor = color.Red + "," + color.Green + "," + color.Blue;
                layer.Color = Autodesk.AutoCAD.Colors.EntityColor.LookUpAci(color.Red, color.Green, color.Blue);
            }
            else
            {
                layer.Color = color.ColorIndex;
            }

            if (tr.GetObject(record.LinetypeObjectId, OpenMode.ForRead) is LinetypeTableRecord linetype)
            {
                layer.Linetype = linetype.Name;
            }

            if (record.Transparency.IsByAlpha)
            {
                layer.Transparency = LayerStyles.TransparencyPercent(record.Transparency.Alpha);
            }

            return layer;
        }

        /// <summary>
        /// Bấm ô vật liệu khi chưa chọn gì (người dùng chốt 17/12, spec settings/material-tiles.md): đặt HPNAME / HPSCALE / HPANG theo vật liệu (tỉ lệ tự tính như Đổi hatch) rồi
        /// chạy lệnh HATCH gốc của AutoCAD. Vật liệu có layer riêng → HPLAYER = layer đó trong lúc HATCH chạy, trả lại khi HATCH xong / hủy (<see cref="HatchLayerRestore"/>);
        /// không có → hatch theo HPLAYER của bộ chuẩn (không đụng biến). Màu vật liệu (mặc định ByLayer — 17/12 lượt 5) → HPCOLOR tương tự, chỉ đổi khi hatch mới chưa ra đúng
        /// màu đó (<see cref="MaterialColors.SameHatchVariable"/>). HPNAME / HPSCALE / HPANG để nguyên như AutoCAD nhớ mẫu lần trước.
        /// </summary>
        [CommandMethod(SettingsCommandNames.MaterialHatch, CommandFlags.Modal | CommandFlags.NoHistory)]
        public void MaterialHatch()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            MaterialDefinition? material = StandardsPick.PendingMaterial;
            LayerDefinition? layer = StandardsPick.PendingMaterialLayer;
            StandardsPick.PendingMaterial = null;
            StandardsPick.PendingMaterialLayer = null;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            if (material is null || string.IsNullOrWhiteSpace(material.Hatch))
            {
                ed.WriteMessage("\nTP-Arch: vật liệu chưa có mẫu hatch — chuột phải ô › Mẫu hatch….");
                Toasts.Warning("Vật liệu chưa có mẫu hatch");
                return;
            }

            HatchLayerRestore.RestoreNow(); // lần chờ trước (HATCH chưa chạy) trả TRƯỚC khi đọc giá trị cũ — không thì nó đè biến vừa đặt
            try
            {
                try
                {
                    AcApp.SetSystemVariable("HPNAME", material.Hatch);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    ed.WriteMessage($"\nTP-Arch: AutoCAD không tìm thấy mẫu hatch {material.Hatch}.");
                    Toasts.Warning("Máy chưa có mẫu " + material.Hatch + " — Thêm thư viện hatch");
                    return; // không chạy HATCH với mẫu lần trước (người dùng tưởng là vật liệu này)
                }

                double viewScale = StandardsPick.PendingScale > 0 ? StandardsPick.PendingScale : 100;
                double scale = HatchPatternCatalog.ScaleFor(doc.Database, material.Hatch, HatchDensity.PaperSpacingOrDefault(material.HatchSpacing), viewScale,
                    material.HatchScale);
                AcApp.SetSystemVariable("HPSCALE", scale > 0 ? scale : 1.0);
                AcApp.SetSystemVariable("HPANG", material.HatchAngleRadians);

                var saved = new List<KeyValuePair<string, string>>();
                var set = new List<KeyValuePair<string, string>>();
                if (layer != null && !string.IsNullOrWhiteSpace(layer.Layer))
                {
                    string old = AcApp.GetSystemVariable("HPLAYER") as string ?? string.Empty;
                    if (!string.Equals(old, layer.Layer, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!LayerExists(doc, layer.Layer))
                        {
                            doc.Database.Run(tr => SymbolTables.EnsureLayer(tr, doc.Database, layer));
                        }

                        saved.Add(new KeyValuePair<string, string>("HPLAYER", IsUseCurrent(old) ? LayerGroups.UseCurrent : old));
                        set.Add(new KeyValuePair<string, string>("HPLAYER", layer.Layer));
                    }
                }

                string oldColor = AcApp.GetSystemVariable("HPCOLOR") as string ?? string.Empty;
                if (!MaterialColors.SameHatchVariable(oldColor, AcApp.GetSystemVariable("CECOLOR") as string, material.Color))
                {
                    saved.Add(new KeyValuePair<string, string>("HPCOLOR", oldColor.Trim().Length == 0 ? MaterialColors.UseCurrent : oldColor));
                    set.Add(new KeyValuePair<string, string>("HPCOLOR", MaterialColors.HatchVariable(material.Color)));
                }

                if (saved.Count > 0)
                {
                    HatchLayerRestore.Arm(doc, saved); // nhớ TRƯỚC khi đổi biến: lỗi giữa chừng (catch → RestoreNow) vẫn trả đủ
                    foreach (KeyValuePair<string, string> variable in set)
                    {
                        AcApp.SetSystemVariable(variable.Key, variable.Value);
                    }
                }

                doc.SendStringToExecute("_.HATCH ", true, false, false);
            }
            catch (System.Exception ex)
            {
                HatchLayerRestore.RestoreNow();
                SettingsRuntime.Logger?.Error("Lỗi khi bắt đầu hatch theo vật liệu.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi bắt đầu hatch — {ex.Message}");
                Toasts.Error("Không bắt đầu được hatch — " + ex.Message);
            }
        }

        [CommandMethod(SettingsCommandNames.MaterialAssign, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void MaterialAssign()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            MaterialDefinition? material = StandardsPick.PendingMaterial;
            LayerDefinition? layer = StandardsPick.PendingMaterialLayer;
            StandardsPick.PendingMaterial = null;
            StandardsPick.PendingMaterialLayer = null;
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
                bool withLayer = layer != null && !string.IsNullOrWhiteSpace(layer.Layer);
                doc.Database.Run(tr =>
                {
                    ObjectId layerId = ObjectId.Null;
                    foreach (ObjectId id in ids)
                    {
                        try
                        {
                            if (tr.GetObject(id, OpenMode.ForWrite, false, false) is Hatch hatch)
                            {
                                if (withLayer)
                                {
                                    if (layerId.IsNull)
                                    {
                                        layerId = SymbolTables.EnsureLayer(tr, doc.Database, layer!); // chỉ tạo khi vùng chọn thật có hatch
                                    }

                                    hatch.LayerId = layerId; // vật liệu có layer riêng → hatch vào layer đó (spec material-tiles)
                                }

                                hatch.ColorIndex = material.Color; // màu vật liệu (mặc định ByLayer = 256, ByBlock = 0 — 17/12 lượt 5)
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
                Toasts.Success(text);            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi gán vật liệu.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi gán vật liệu — {ex.Message}");
                Toasts.Error("Không gán được vật liệu — " + ex.Message);
            }
        }

        /// <summary>
        /// Hút vật liệu (người dùng chốt 19/12, spec settings/harvest.md): bấm liên tiếp các hatch, Enter = xong; mỗi lần đọc mẫu / tỉ lệ / góc / màu / layer rồi báo tab — tab thêm
        /// ô vật liệu nếu mẫu chưa có (bản nháp, bấm Lưu). Máy chưa có mẫu → dựng lại từ nét hatch, chờ Lưu chép vào thư viện TP Arch (dùng chung mọi máy).
        /// </summary>
        [CommandMethod(SettingsCommandNames.MaterialPick, CommandFlags.Modal | CommandFlags.NoUndoMarker | CommandFlags.NoHistory)]
        public void MaterialPick()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            var options = new PromptEntityOptions("\nChọn hatch để thêm vật liệu [Enter = xong]: ") { AllowNone = true };
            options.SetRejectMessage("\nChỉ chọn hatch.");
            options.AddAllowedClass(typeof(Hatch), true);
            while (true)
            {
                PromptEntityResult picked = doc.Editor.GetEntity(options);
                if (picked.Status != PromptStatus.OK)
                {
                    return; // Enter / Esc = xong
                }

                try
                {
                    (PickedHatch? hatch, HatchPattern? drawn) = doc.ReadOnly(tr => ReadHatch(tr, picked.ObjectId));
                    if (hatch is null)
                    {
                        continue;
                    }

                    HatchPattern? pattern = HatchPatternCatalog.Find(hatch.Pattern, doc.Database);
                    if (pattern is null && drawn != null && drawn.Families.Count > 0)
                    {
                        StandardsPick.AddPendingPattern(drawn); // chép vào thư viện TP Arch khi bấm Lưu (19/12)
                        TPArch.UI.Hatching.HatchPreviewCache.Reset();
                        hatch.PatternPending = true;
                        pattern = drawn;
                    }

                    hatch.NativeSpacing = HatchDensity.NativeSpacing(pattern);
                    StandardsPick.RaiseMaterialPicked(hatch);
                }
                catch (System.Exception ex) when (ex is System.IO.IOException || ex is System.UnauthorizedAccessException)
                {
                    Toasts.Error("Không ghi được mẫu hatch vào thư mục TP Arch — " + ex.Message);
                    doc.Editor.WriteMessage("\nTP-Arch: không ghi được mẫu hatch — " + ex.Message);
                }
                catch (System.Exception ex)
                {
                    SettingsRuntime.Logger?.Error("Không đọc được hatch.", ex);
                    doc.Editor.WriteMessage("\nTP-Arch: không đọc được hatch — " + ex.Message);
                }
            }
        }

        /// <summary>Thông số hatch + định nghĩa mẫu dựng lại từ nét của hatch (mọi kiểu trừ User-defined — 19/12: hatch đối tác kiểu PreDefined cũng dựng; chỉ dùng khi máy chưa có mẫu). Hatch User-defined (U, không tên mẫu) → báo, bỏ qua.</summary>
        private static (PickedHatch? Hatch, HatchPattern? Drawn) ReadHatch(Transaction tr, ObjectId id)
        {
            if (!(tr.GetObject(id, OpenMode.ForRead) is Hatch hatch) || string.IsNullOrWhiteSpace(hatch.PatternName))
            {
                return (null, null);
            }

            if (hatch.PatternType == HatchPatternType.UserDefined)
            {
                Toasts.Info("Hatch kiểu User-defined (nét song song tự đặt) chưa thêm được thành vật liệu");
                return (null, null);
            }

            Autodesk.AutoCAD.Colors.Color color = hatch.Color;
            short aci = color.IsByLayer ? MaterialColors.ByLayer
                : color.IsByBlock ? MaterialColors.ByBlock
                : color.IsByColor ? Autodesk.AutoCAD.Colors.EntityColor.LookUpAci(color.Red, color.Green, color.Blue)
                : color.ColorIndex;
            double angle = hatch.PatternAngle * 180 / System.Math.PI;
            var picked = new PickedHatch
            {
                Pattern = hatch.PatternName.Trim().ToUpperInvariant(),
                Scale = hatch.PatternScale,
                AngleDegrees = angle,
                Color = aci,
                Layer = hatch.Layer,
            };

            return (picked, HatchPatternCatalog.FromHatch(hatch));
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
