using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Sheets;
using TPArch.Module.Project.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_DEPLOY_SHEET_GOTO (phím Tab / nút "Đến bản vẽ" ở mini panel trích đoạn — người dùng chốt 10/11): chọn ký hiệu trích đoạn (hoặc bất kỳ nét nào của bộ triển khai)
    /// → zoom vừa khung bản vẽ ghi trên ký hiệu (số sửa tay → khung số đó, không → khung của bộ); bộ chưa đặt khung → zoom tới hình của bộ. Bấm lần hai (panel báo
    /// <see cref="DeployMarkupPanelHost.TakeGotoBack"/>) → về ký hiệu trích đoạn + nét đứt. Chỉ đổi khung nhìn; ZOOM P về chỗ cũ như AutoCAD.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        // Như TPA_SHEET_GOTO: có mốc UNDO (đổi TILEMODE là đổi bản vẽ — không mốc thì U gộp vào lệnh trước), Redraw giữ ký hiệu đang chọn (mini panel không tắt).
        [CommandMethod(ProjectCommandNames.DeploySheetGoto, CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void DeploySheetGotoCommand()
        {
            Run("đến bản vẽ của trích đoạn", (doc, ed, service) =>
            {
                DeployMarkupPanelHost? panel = ProjectRuntime.MarkupPanel;
                bool back = panel?.TakeGotoBack(doc) ?? false; // chiều quyết NGAY đầu lệnh (Tab / nút bấm lần hai = về)
                bool? landed = null;
                try
                {
                    landed = GotoSheet(doc, ed, back);
                }
                finally
                {
                    panel?.GotoDone(doc, landed); // luôn báo xong (Esc / lỗi → chiều giữ nguyên)
                }
            });
        }

        private const string GotoSheetFrame = "sheet";

        private const string GotoDrawing = "drawing";

        private const string GotoBack = "back";

        private const string GotoSection = "section";

        /// <summary>Không zoom — <c>Label</c> là lời báo (ô trống, mặt cắt tắt…).</summary>
        private const string GotoNone = "none";

        /// <summary>Zoom đến bản vẽ / về ký hiệu. Trả true = giờ ở bản vẽ (hoặc hình của bộ), false = ở ký hiệu, null = không zoom.</summary>
        private static bool? GotoSheet(Autodesk.AutoCAD.ApplicationServices.Document doc, Editor ed, bool back)
        {
            Database db = doc.Database;
            IReadOnlyList<long> anchors = PanelAnchors(doc);
            List<ObjectId>? picked = PickedForGoto(ed, anchors.Count > 0);
            if (picked is null)
            {
                return null; // Esc
            }

            DeployMarkupPanelHost? panel = ProjectRuntime.MarkupPanel;
            string panelKind = panel != null && panel.IsEditing && ReferenceEquals(panel.Owner, doc) ? panel.Kind : string.Empty;
            Vector2? cursor = panel?.GotoCursor(doc);
            (Vector2 Min, Vector2 Max, string Label, string Kind)? target = doc.ReadOnly(tr => GotoTarget(tr, db, picked, anchors, back, panelKind, cursor));
            if (target is null)
            {
                ed.WriteMessage("\nTP-Arch: chọn ký hiệu trích đoạn / hướng nhìn (hoặc nét của bộ triển khai) rồi gõ lại lệnh.");
                TPArch.UI.Feedback.Toasts.Warning("Chưa nhận ra ký hiệu", "deploy.goto");
                return null;
            }

            if (target.Value.Kind == GotoNone)
            {
                ed.WriteMessage($"\nTP-Arch: {target.Value.Label}.");
                TPArch.UI.Feedback.Toasts.Info(target.Value.Label, "deploy.goto");
                return null;
            }

            if (Convert.ToInt32(AcApp.GetSystemVariable("TILEMODE"), CultureInfo.InvariantCulture) == 0)
            {
                try
                {
                    AcApp.SetSystemVariable("TILEMODE", 1); // bản vẽ đặt trên Model (nguyên tắc giao diện 7)
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    ed.WriteMessage("\nTP-Arch: thoát Block Editor / REFEDIT trước rồi gõ lại.");
                    return null;
                }
            }

            (Vector2 min, Vector2 max, string label, string kind) = target.Value;
            Vector2 pad = (max - min) * 0.04;
            ZoomToBox(ed, min - pad, max + pad);
            ed.WriteMessage($"\nTP-Arch: {label}.");
            if (kind == GotoDrawing)
            {
                TPArch.UI.Feedback.Toasts.Info("Chưa đặt khung bản vẽ — đã zoom tới hình của bộ", "deploy.goto");
            }

            return kind != GotoBack;
        }

        /// <summary>Đối tượng đang chọn; không có mà mini panel đang mở (<paramref name="hasPanel"/>) → rỗng (dùng neo của panel); không → hỏi chọn. Esc → null.</summary>
        private static List<ObjectId>? PickedForGoto(Editor ed, bool hasPanel)
        {
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                return implied.Value.GetObjectIds().ToList();
            }

            if (hasPanel)
            {
                return new List<ObjectId>();
            }

            var options = new PromptEntityOptions("\nChọn ký hiệu trích đoạn: ");
            PromptEntityResult result = ed.GetEntity(options);
            return result.Status == PromptStatus.OK ? new List<ObjectId> { result.ObjectId } : null;
        }

        /// <summary>Neo bộ triển khai mini panel trích đoạn đang sửa (bấm nút trên panel khi vùng chọn đã mất).</summary>
        private static IReadOnlyList<long> PanelAnchors(Autodesk.AutoCAD.ApplicationServices.Document doc)
        {
            DeployMarkupPanelHost? panel = ProjectRuntime.MarkupPanel;
            return panel != null && panel.IsEditing && ReferenceEquals(panel.Owner, doc) ? panel.Anchors : Array.Empty<long>();
        }

        /// <summary>Khung bao cần zoom + chữ báo; không nhận ra bộ triển khai → null. Chỉ đọc.</summary>
        private static (Vector2 Min, Vector2 Max, string Label, string Kind)? GotoTarget(Transaction tr, Database db, IReadOnlyList<ObjectId> picked, IReadOnlyList<long> panelAnchors,
            bool back, string panelKind, Vector2? cursor)
        {
            List<(ObjectId Id, RoomDeploy Deploy)> deploys = ViewReader.All(tr, db).RoomDeploys;
            (ObjectId Id, RoomDeploy Deploy) found = default;
            string source = string.Empty;
            BlockReference? drawingSymbol = null; // ký hiệu hướng nhìn trên TRÍCH ĐOẠN (cùng chức năng Tab — AGENTS.md mục 31)
            foreach (ObjectId id in picked.Where(i => !i.IsErased))
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                {
                    continue;
                }

                DeployTag? tag = DeployRepresentation.Read(entity);
                string? deployId = tag?.DeployId;
                found = deploys.FirstOrDefault(d => d.Id == id || (deployId != null && d.Deploy.Id == deployId)); // nét của bộ hoặc chính neo
                if (!found.Id.IsNull)
                {
                    source = tag?.SourceId ?? string.Empty;
                    if (tag != null && tag.SourceId == DeployMarkupRules.ElevId && tag.View != DeployMarkupRules.ViewKey)
                    {
                        drawingSymbol = entity as BlockReference;
                    }

                    break;
                }
            }

            if (found.Id.IsNull && panelAnchors.Count > 0)
            {
                found = deploys.FirstOrDefault(d => d.Id.Handle.Value == panelAnchors[0]);
                source = panelKind;
                if (!found.Id.IsNull && ProjectRuntime.MarkupPanel?.InDrawing == true && panelKind == DeployMarkupRules.ElevId)
                {
                    drawingSymbol = DrawingElevSymbol(tr, db, found.Deploy); // panel mở từ ký hiệu trên trích đoạn → Tab theo chính ký hiệu đó
                }
            }

            if (found.Id.IsNull)
            {
                return null;
            }

            RoomDeploy deploy = found.Deploy;
            if (source == DeployMarkupRules.ElevId)
            {
                return SectionTarget(tr, db, deploy, back, cursor, drawingSymbol);
            }
            if (back)
            {
                // Về ký hiệu trích đoạn + nét đứt bao phòng + leader của bộ (vùng đang trích).
                var markup = new List<ObjectId>();
                foreach (long handle in deploy.Handles)
                {
                    if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                        && DeployRepresentation.Read(entity) is DeployTag tag && tag.View == DeployMarkupRules.ViewKey
                        && (tag.SourceId == DeployMarkupRules.CalloutId || tag.SourceId == DeployMarkupRules.BoxId))
                    {
                        markup.Add(id);
                    }
                }

                if (Extents(tr, markup) is { } area)
                {
                    return (area.Min, area.Max, "về ký hiệu trích đoạn", GotoBack);
                }
            }

            var frames = new List<(long Handle, string Number)>();
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(BlockReference))) || !(tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                    || reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                try
                {
                    DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                    if (SheetStorage.IsSheet(envelope))
                    {
                        frames.Add((id.Handle.Value, SheetStorage.Sheets.Unwrap(envelope!).Number ?? string.Empty));
                    }
                }
                catch (System.Exception)
                {
                    // Khung hỏng dữ liệu: bỏ qua.
                }
            }

            long own = deploy.SheetHandles.Count > 0 ? deploy.SheetHandles[0] : deploy.SheetHandle;
            long sheet = DeployMarkupRules.SheetTarget(deploy.Markup, own, frames);
            if (sheet != 0 && db.TryGetObjectId(new Handle(sheet), out ObjectId sheetId) && !sheetId.IsErased && Extents(tr, new[] { sheetId }) is { } frame)
            {
                string number = frames.FirstOrDefault(f => f.Handle == sheet).Number;
                return (frame.Min, frame.Max, string.IsNullOrEmpty(number) ? "đến khung bản vẽ" : "đến bản vẽ " + number, GotoSheetFrame);
            }

            // Bộ chưa đặt khung (hoặc khung đã xóa): zoom tới hình của bộ — neo + nét rời, trừ ký hiệu trên mặt bằng gốc.
            var parts = new List<ObjectId> { found.Id };
            foreach (long handle in deploy.Handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                    && DeployRepresentation.Read(entity) is DeployTag tag && tag.View != DeployMarkupRules.ViewKey)
                {
                    parts.Add(id);
                }
            }

            return Extents(tr, parts) is { } box ? (box.Min, box.Max, "bộ chưa đặt khung bản vẽ — zoom tới hình của bộ", GotoDrawing) : ((Vector2, Vector2, string, string)?)null;
        }

        /// <summary>
        /// Ký hiệu hướng nhìn (người dùng chốt 10/11 — "ô mặt cắt gần con trỏ"): đến = hình mặt cắt của ô A / B / C / D dưới con trỏ (tên mặt cắt lần vẽ trước
        /// <see cref="DeployMarkup.LastSlots"/> → nét của hình có thẻ View = tên đó); về = ký hiệu hướng nhìn + nét đứt bao phòng.
        /// </summary>
        /// <summary>Ký hiệu hướng nhìn trên mặt bằng trích đoạn của bộ; không có → null. Chỉ đọc.</summary>
        private static BlockReference? DrawingElevSymbol(Transaction tr, Database db, RoomDeploy deploy)
        {
            foreach (long handle in deploy.Handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is BlockReference reference
                    && DeployRepresentation.Read(reference) is DeployTag tag && tag.SourceKind == DeployMarkupRules.SourceKind && tag.SourceId == DeployMarkupRules.ElevId
                    && tag.View != DeployMarkupRules.ViewKey)
                {
                    return reference;
                }
            }

            return null;
        }

        /// <param name="drawingSymbol">Ký hiệu đang chọn nằm trên mặt bằng TRÍCH ĐOẠN → dùng chính nó (ô theo <see cref="DeployMarkup.DrawingSlots"/>), về = chính nó.</param>
        private static (Vector2 Min, Vector2 Max, string Label, string Kind)? SectionTarget(Transaction tr, Database db, RoomDeploy deploy, bool back, Vector2? cursor,
            BlockReference? drawingSymbol = null)
        {
            var markup = new List<ObjectId>();
            BlockReference? symbol = null;
            if (drawingSymbol != null)
            {
                markup.Add(drawingSymbol.ObjectId);
                symbol = drawingSymbol;
            }

            foreach (long handle in deploy.Handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                    && DeployRepresentation.Read(entity) is DeployTag tag && tag.View == DeployMarkupRules.ViewKey
                    && (tag.SourceId == DeployMarkupRules.ElevId || tag.SourceId == DeployMarkupRules.BoxId))
                {
                    if (drawingSymbol is null)
                    {
                        markup.Add(id);
                        symbol ??= tag.SourceId == DeployMarkupRules.ElevId ? entity as BlockReference : null;
                    }
                }
            }

            if (back)
            {
                return Extents(tr, markup) is { } area ? (area.Min, area.Max, "về ký hiệu hướng nhìn", GotoBack) : ((Vector2, Vector2, string, string)?)null;
            }

            if (symbol is null)
            {
                return null;
            }

            // Tâm ký hiệu: mẫu của tool = điểm chèn; block tự vẽ = tâm khung bao.
            var record = (BlockTableRecord)tr.GetObject(symbol.IsDynamicBlock ? symbol.DynamicBlockTableRecord : symbol.BlockTableRecord, OpenMode.ForRead);
            var center = new Vector2(symbol.Position.X, symbol.Position.Y);
            if (!record.Name.StartsWith(DeploySymbolKinds.Prefix(DeploySymbolKinds.Elevation), StringComparison.OrdinalIgnoreCase) && Extents(tr, new[] { symbol.ObjectId }) is { } box)
            {
                center = (box.Min + box.Max) / 2;
            }

            int slot = cursor is Vector2 at ? DeployMarkupRules.SlotAt(center, symbol.Rotation, at) : -1;
            if (slot < 0)
            {
                return (Vector2.Zero, Vector2.Zero, "Rê chuột vào ô A / B / C / D của ký hiệu rồi nhấn Tab", GotoNone);
            }

            List<string> names = drawingSymbol != null ? deploy.Markup.DrawingSlots : deploy.Markup.LastSlots;
            string name = slot < names.Count ? names[slot] : string.Empty;
            if (name.Length == 0)
            {
                return (Vector2.Zero, Vector2.Zero, $"Ô {DeployMarkupRules.SlotNames[slot].ToLowerInvariant()} không có mặt cắt", GotoNone);
            }

            RoomDeployElevation? elevation = deploy.Elevations.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.Ordinal));
            if (elevation != null && !elevation.Enabled)
            {
                return (Vector2.Zero, Vector2.Zero, $"Mặt cắt {name} đang tắt", GotoNone);
            }

            var parts = new List<ObjectId>();
            foreach (long handle in deploy.Handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity
                    && DeployRepresentation.Read(entity) is DeployTag tag && string.Equals(tag.View, name, StringComparison.Ordinal))
                {
                    parts.Add(id);
                }
            }

            return Extents(tr, parts) is { } view
                ? (view.Min, view.Max, "đến mặt cắt " + name, GotoSection)
                : (Vector2.Zero, Vector2.Zero, $"Chưa có hình mặt cắt {name} — bấm ⟳", GotoNone);
        }

        private static (Vector2 Min, Vector2 Max)? Extents(Transaction tr, IEnumerable<ObjectId> ids)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (ObjectId id in ids)
            {
                try
                {
                    if (tr.GetObject(id, OpenMode.ForRead, false, true) is Entity entity && entity.Bounds is Extents3d e)
                    {
                        x0 = Math.Min(x0, e.MinPoint.X);
                        y0 = Math.Min(y0, e.MinPoint.Y);
                        x1 = Math.Max(x1, e.MaxPoint.X);
                        y1 = Math.Max(y1, e.MaxPoint.Y);
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không có khung bao (neo trống): bỏ qua.
                }
            }

            if (x1 < x0 || y1 < y0)
            {
                return null;
            }

            var center = new Vector2((x0 + x1) / 2, (y0 + y1) / 2);
            var half = new Vector2(Math.Max(x1 - x0, 1000), Math.Max(y1 - y0, 1000)) / 2; // nét thẳng ngang / dọc: khung tối thiểu 1 m
            return (center - half, center + half);
        }
    }
}
