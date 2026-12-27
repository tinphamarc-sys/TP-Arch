using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Services;
using TPArch.Module.Sheets.ViewModels;
using TPArch.Module.Sheets.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Sheets.Commands.SheetsCommands))]

namespace TPArch.Module.Sheets.Commands
{
    /// <summary>
    /// Bộ bản vẽ trên Model (R1b, spec docs/specs/ui/README.md mục 4): khung bản vẽ (giấy + khung tên), zoom tới khung, đánh số,
    /// bảng danh mục. Mọi khung / danh mục vẽ lại trong cùng transaction của lệnh — UNDO một lần là về như cũ.
    /// </summary>
    public sealed partial class SheetsCommands
    {
        /// <summary>Bảng khung bản vẽ giữa màn hình → rê khung giấy trên Model (con trỏ ở tâm) → bấm đặt. Cả bộ đánh số lại.</summary>
        [CommandMethod(SheetsCommandNames.New)]
        public void NewSheet()
        {
            Run("tạo khung bản vẽ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                List<SheetItem> items = SheetService.Scan(db);
                SheetFrame? last = items.Select(i => i.Frame).LastOrDefault();
                var draft = new SheetFrame
                {
                    Group = last?.Group ?? SheetRules.Groups[0].Name,
                    Paper = last?.Paper ?? "A1",
                    Landscape = last?.Landscape ?? true,
                    Scale = last?.Scale ?? DefaultScale(),
                    Date = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                };

                var dialog = new SheetDialog(new SheetDialogViewModel(draft, true));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                SheetFrame sheet = dialog.Result;
                sheet.SortIndex = SheetRules.NextSortIndex(items.Select(i => i.Frame), sheet.Group);
                (double w, double h) = SheetRules.Size(sheet);

                Point3d start = ViewCenter(ed);
                var jig = new SheetJig(w, h, start);
                PromptResult placed = ed.Drag(jig);
                if (placed.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d origin = jig.Origin; // điểm của jig là toạ độ WCS
                long handle = 0;
                db.Run(tr =>
                {
                    handle = Renderer(tr, db).CreateSheet(sheet, new Point3d(origin.X, origin.Y, 0)).Handle.Value;
                    Rewrite(tr, db, SheetRules.Renumber);
                });

                service.CurrentHandle = handle;
                SheetFrame? created = SheetService.Scan(db).FirstOrDefault(i => i.Handle == handle)?.Frame;
                ed.WriteMessage($"\nTP-Arch: đã đặt khung \"{created?.Number} {sheet.Name}\" ({sheet.Paper}, 1:{sheet.Scale:0}). "
                    + "Bấm tên trên tab Hồ sơ để zoom tới khung.");
            });
        }

        /// <summary>Sửa khung bản vẽ: bảng như lúc tạo, điền sẵn. Gõ tay: bấm chọn khung.</summary>
        [CommandMethod(SheetsCommandNames.Edit, CommandFlags.UsePickSet)]
        public void EditSheet()
        {
            Run("sửa khung bản vẽ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                SheetItem? item = Resolve(ed, db, service.PendingEdit, "\nChọn khung bản vẽ cần sửa: ");
                service.PendingEdit = 0;
                if (item is null)
                {
                    return;
                }

                var dialog = new SheetDialog(new SheetDialogViewModel(item.Frame.Clone(), false));
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                SheetFrame edited = dialog.Result;
                bool groupChanged = !string.Equals(edited.Group, item.Frame.Group, StringComparison.OrdinalIgnoreCase);
                db.Run(tr => Rewrite(tr, db, frames =>
                {
                    SheetFrame? target = frames.FirstOrDefault(f => f.Id == item.Frame.Id);
                    if (target is null)
                    {
                        return 0;
                    }

                    if (groupChanged)
                    {
                        edited.SortIndex = SheetRules.NextSortIndex(frames, edited.Group);
                    }

                    target.Name = edited.Name;
                    target.Group = edited.Group;
                    target.Paper = edited.Paper;
                    target.Landscape = edited.Landscape;
                    target.Scale = edited.Scale;
                    target.Date = edited.Date;
                    target.SortIndex = edited.SortIndex;
                    return SheetRules.Renumber(frames);
                }));

                service.CurrentHandle = item.Handle;
                ed.WriteMessage($"\nTP-Arch: đã sửa khung \"{edited.Name}\".");
            });
        }

        /// <summary>Zoom vừa khung bản vẽ (bấm dòng trên tab). Đang ở layout → về Model trước.</summary>
        [CommandMethod(SheetsCommandNames.Goto, CommandFlags.UsePickSet)]
        public void GotoSheet()
        {
            Run("zoom tới khung bản vẽ", (doc, ed, service) =>
            {
                long pending = service.PendingGoto;
                service.PendingGoto = 0;
                if (Convert.ToInt32(AcApp.GetSystemVariable("TILEMODE"), CultureInfo.InvariantCulture) == 0)
                {
                    AcApp.SetSystemVariable("TILEMODE", 1);
                }

                SheetItem? item = Resolve(doc.Editor, doc.Database, pending, "\nChọn khung bản vẽ cần zoom: ");
                if (item is null)
                {
                    return;
                }

                ZoomTo(doc.Editor, item.Min, item.Max);
                service.CurrentHandle = item.Handle;
            });
        }

        /// <summary>Dời khung lên / xuống trong nhóm rồi đánh số lại. Gõ tay: chọn khung → [Len/Xuong].</summary>
        [CommandMethod(SheetsCommandNames.Move, CommandFlags.UsePickSet)]
        public void MoveSheet()
        {
            Run("đổi thứ tự khung bản vẽ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                (long handle, int direction) = service.PendingMove;
                service.PendingMove = (0, 0);
                SheetItem? item = Resolve(ed, db, handle, "\nChọn khung bản vẽ cần đổi thứ tự: ");
                if (item is null)
                {
                    return;
                }

                if (direction == 0)
                {
                    var options = new PromptKeywordOptions("\nDời khung") { AllowNone = false };
                    options.Keywords.AddKey("Up", "L", "Lên");
                    options.Keywords.AddKey("Down", "X", "Xuống");
                    PromptResult answer = ed.GetKeywords(options);
                    if (answer.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    direction = answer.StringResult == "Up" ? -1 : 1;
                }

                bool moved = false;
                db.Run(tr => Rewrite(tr, db, frames =>
                {
                    moved = SheetRules.Move(frames, item.Frame.Id, direction);
                    return moved ? SheetRules.Renumber(frames) : -1;
                }));

                service.CurrentHandle = item.Handle;
                if (!moved)
                {
                    ed.WriteMessage("\nTP-Arch: khung đã ở " + (direction < 0 ? "đầu" : "cuối") + " nhóm.");
                }
            });
        }

        /// <summary>Đánh số lại cả bộ: mỗi nhóm KT-01, KT-02… theo thứ tự trên tab.</summary>
        [CommandMethod(SheetsCommandNames.Renumber)]
        public void RenumberSheets()
        {
            Run("đánh số bản vẽ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                int changed = 0;
                int count = 0;
                db.Run(tr => count = Rewrite(tr, db, frames => changed = SheetRules.Renumber(frames)));
                ed.WriteMessage(count == 0
                    ? "\nTP-Arch: chưa có khung bản vẽ nào trên Model."
                    : $"\nTP-Arch: đã đánh số {count} bản vẽ ({changed} khung đổi số hiệu).");
            });
        }

        /// <summary>Bảng danh mục bản vẽ: bấm góc trái trên. Tỷ lệ = tỷ lệ khung bản vẽ chứa điểm đó. Tự cập nhật khi bộ đổi.</summary>
        [CommandMethod(SheetsCommandNames.Index)]
        public void PlaceIndex()
        {
            Run("đặt danh mục bản vẽ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                List<SheetItem> items = SheetService.Scan(db);
                if (items.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có khung bản vẽ nào — bấm \"+ Khung bản vẽ\" trước.");
                    return;
                }

                PromptPointResult picked = ed.GetPoint("\nGóc trái trên bảng danh mục (thường trong khung bìa / KT-01): ");
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                Point3d at = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                SheetItem? host = items.FirstOrDefault(i => i.Contains(new Vector2(at.X, at.Y)));
                var index = new SheetIndex { Scale = host?.Frame.Scale ?? items[0].Frame.Scale };
                db.Run(tr => Renderer(tr, db).CreateIndex(SheetRules.Ordered(items.Select(i => i.Frame)), index, new Point3d(at.X, at.Y, 0)));
                ed.WriteMessage($"\nTP-Arch: đã đặt danh mục {items.Count} bản vẽ (tỷ lệ 1:{index.Scale:0}) — thêm / sửa / đánh số là bảng tự cập nhật.");
            });
        }

        /// <summary>Vẽ lại mọi khung tên + danh mục theo thông tin dự án hiện tại (nút ⟳ ở đầu palette cũng gửi lệnh này).</summary>
        [CommandMethod(SheetsCommandNames.Update)]
        public void UpdateSheets()
        {
            Run("cập nhật khung bản vẽ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                int count = 0;
                db.Run(tr => count = Rewrite(tr, db, null));
                if (count > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã cập nhật {count} khung bản vẽ theo thông tin dự án.");
                    TPArch.UI.Feedback.Toasts.Success($"Đã cập nhật {count} khung bản vẽ", "refresh");
                }
            });
        }

        /// <summary>
        /// Tạo khung (module khác gọi qua <see cref="Services.SheetPlacer"/>): đặt tại <paramref name="origin"/>, thứ tự cuối nhóm,
        /// đánh số lại cả bộ — một transaction riêng. Trả handle khung.
        /// </summary>
        internal static long CreateDirect(Database db, SheetFrame sheet, Point3d origin)
        {
            List<SheetItem> items = SheetService.Scan(db);
            sheet.SortIndex = SheetRules.NextSortIndex(items.Select(i => i.Frame), sheet.Group);
            if (string.IsNullOrEmpty(sheet.Date))
            {
                sheet.Date = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            long handle = 0;
            db.Run(tr =>
            {
                handle = Renderer(tr, db).CreateSheet(sheet, origin).Handle.Value;
                Rewrite(tr, db, SheetRules.Renumber);
            });
            return handle;
        }

        // ---------- dùng chung ----------

        internal static SheetRenderer Renderer(Transaction tr, Database db)
        {
            ProjectSettings settings = SheetsRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            return new SheetRenderer(tr, db, settings, SheetRenderer.InfoFrom(SheetsRuntime.Project?.GetCurrent(), settings));
        }

        private static double DefaultScale()
        {
            double scale = SheetsRuntime.Settings?.GetCurrent().DrawingScale ?? 100;
            return scale > 0 ? scale : 100;
        }

        /// <summary>
        /// Đọc mọi khung + danh mục trong Model, cho <paramref name="mutate"/> sửa danh sách khung (trả về &lt; 0 = không đổi gì,
        /// bỏ vẽ lại), rồi vẽ lại mọi khung và mọi bảng danh mục. Trả về số khung.
        /// </summary>
        /// <param name="applied">Khung / bảng danh mục (handle) vừa áp sửa — khung, danh mục KHÁC còn sửa chưa quét (file đối tác mở thẳng) thì
        /// không vẽ lại (không ghi đè im lặng, ADR-0011 nguyên tắc 4).</param>
        internal static int Rewrite(Transaction tr, Database db, Func<List<SheetFrame>, int>? mutate, ICollection<long>? applied = null)
        {
            (List<(BlockReference Reference, SheetFrame Frame)> sheets, List<(BlockReference Reference, SheetIndex Index)> indexes) = Collect(tr, db);

            // Khung tên đối tác sửa chưa quét: lệnh thường (applied = null) DỪNG + báo — đánh số / sửa mà bỏ sót khung đó sẽ lệch số hiệu, danh mục;
            // đồng bộ / bộ áp (applied có giá trị) thì bỏ qua khung khác đang chờ.
            int pending = sheets.Count(s => Pending(tr, s.Reference) && (applied is null || !applied.Contains(s.Reference.Handle.Value)));
            if (pending > 0 && applied is null)
            {
                throw new ArgumentException($"có {pending} khung tên đối tác sửa chưa quét — tab Đối tác › Quét file đang mở rồi áp, sau đó làm lại.");
            }

            List<SheetFrame> frames = sheets.Select(s => s.Frame).ToList();
            if (mutate != null && mutate(frames) < 0)
            {
                return frames.Count;
            }

            SheetRenderer renderer = Renderer(tr, db);
            foreach ((BlockReference reference, SheetFrame frame) in sheets)
            {
                if (Pending(tr, reference) && (applied is null || !applied.Contains(reference.Handle.Value)))
                {
                    continue; // sửa khung tên của đối tác chưa quét (chữ, chỗ, Scale = tỷ lệ)
                }

                BlockReference writable = reference.IsWriteEnabled ? reference : (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true);
                renderer.UpdateSheet(writable, frame);
            }

            List<SheetFrame> ordered = SheetRules.Ordered(frames);
            int skipped = 0;
            foreach ((BlockReference reference, SheetIndex index) in indexes)
            {
                if (applied?.Contains(reference.Handle.Value) == true)
                {
                    continue; // danh mục đang đồng bộ: nơi gọi vẽ lại sau khi xét xong ô người dùng gõ
                }

                if (ToolTables.HasPendingEdits(tr, reference))
                {
                    skipped++; // ô danh mục sửa tay chưa quét (I7d)
                    continue;
                }

                renderer.UpdateIndex(reference, ordered, index);
            }

            ToolTables.ReportSkipped(db, skipped);
            return frames.Count;
        }

        /// <summary>Khung có sửa chưa đồng bộ: chữ / chỗ / lật, hoặc Scale (= tỷ lệ — 23/11).</summary>
        private static bool Pending(Transaction tr, BlockReference reference) =>
            ToolBlocks.HasPendingEdits(tr, reference) || SheetEditSync.HasScaleEdit(tr, reference);

        /// <summary>Mọi khung + bảng danh mục trong Model (Table, hoặc block *U của bản vẽ trước I7d).</summary>
        internal static (List<(BlockReference Reference, SheetFrame Frame)> Sheets, List<(BlockReference Reference, SheetIndex Index)> Indexes) Collect(
            Transaction tr, Database db)
        {
            var sheets = new List<(BlockReference Reference, SheetFrame Frame)>();
            var indexes = new List<(BlockReference Reference, SheetIndex Index)>();
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                if (SheetStorage.IsSheet(envelope))
                {
                    sheets.Add((reference, SheetStorage.Sheets.Unwrap(envelope!)));
                }
                else if (SheetStorage.IsIndex(envelope))
                {
                    indexes.Add((reference, SheetStorage.Indexes.Unwrap(envelope!)));
                }
            }

            return (sheets, indexes);
        }

        /// <summary>Khung theo handle tab gửi; không có → khung đang chọn sẵn; không có → bấm chọn.</summary>
        private static SheetItem? Resolve(Editor ed, Database db, long handle, string prompt)
        {
            List<SheetItem> items = SheetService.Scan(db);
            if (items.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: chưa có khung bản vẽ nào trên Model.");
                return null;
            }

            if (handle != 0)
            {
                SheetItem? byHandle = items.FirstOrDefault(i => i.Handle == handle);
                if (byHandle is null)
                {
                    ed.WriteMessage("\nTP-Arch: khung bản vẽ không còn trên Model (đã xóa?).");
                }

                return byHandle;
            }

            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null)
            {
                foreach (ObjectId id in implied.Value.GetObjectIds())
                {
                    SheetItem? hit = items.FirstOrDefault(i => i.Handle == id.Handle.Value);
                    if (hit != null)
                    {
                        ed.SetImpliedSelection(Array.Empty<ObjectId>());
                        return hit;
                    }
                }
            }

            while (true)
            {
                var options = new PromptEntityOptions(prompt);
                options.SetRejectMessage("\nChỉ chọn khung bản vẽ.");
                options.AddAllowedClass(typeof(BlockReference), true);
                PromptEntityResult result = ed.GetEntity(options);
                if (result.Status != PromptStatus.OK)
                {
                    return null;
                }

                SheetItem? hit = items.FirstOrDefault(i => i.Handle == result.ObjectId.Handle.Value);
                if (hit != null)
                {
                    return hit;
                }

                ed.WriteMessage("\nKhông phải khung bản vẽ của TP-Arch.");
            }
        }

        private static Point3d ViewCenter(Editor ed)
        {
            using (ViewTableRecord view = ed.GetCurrentView())
            {
                Matrix3d dcsToWcs = DcsToWcs(view);
                Point3d center = new Point3d(view.CenterPoint.X, view.CenterPoint.Y, 0).TransformBy(dcsToWcs);
                return new Point3d(center.X, center.Y, 0);
            }
        }

        /// <summary>Zoom vừa khung bao (toàn cục) + lề ~6%, giữ tỷ lệ khung nhìn hiện tại.</summary>
        private static void ZoomTo(Editor ed, Vector2 min, Vector2 max)
        {
            using (ViewTableRecord view = ed.GetCurrentView())
            {
                Matrix3d wcsToDcs = DcsToWcs(view).Inverse();
                var extents = new Extents3d(new Point3d(min.X, min.Y, 0), new Point3d(min.X, min.Y, 0));
                extents.AddPoint(new Point3d(max.X, min.Y, 0));
                extents.AddPoint(new Point3d(max.X, max.Y, 0));
                extents.AddPoint(new Point3d(min.X, max.Y, 0));
                extents.TransformBy(wcsToDcs);

                double width = (extents.MaxPoint.X - extents.MinPoint.X) * 1.06;
                double height = (extents.MaxPoint.Y - extents.MinPoint.Y) * 1.06;
                double ratio = view.Height > 0 ? view.Width / view.Height : 1.6;
                if (width / Math.Max(height, 1e-9) > ratio)
                {
                    height = width / ratio;
                }
                else
                {
                    width = height * ratio;
                }

                view.CenterPoint = new Point2d(
                    (extents.MinPoint.X + extents.MaxPoint.X) / 2,
                    (extents.MinPoint.Y + extents.MaxPoint.Y) / 2);
                view.Width = width;
                view.Height = height;
                ed.SetCurrentView(view);
            }
        }

        private static Matrix3d DcsToWcs(AbstractViewTableRecord view) =>
            Matrix3d.Rotation(-view.ViewTwist, view.ViewDirection, view.Target)
            * Matrix3d.Displacement(view.Target - Point3d.Origin)
            * Matrix3d.PlaneToWorld(view.ViewDirection);

        private static void Run(string action, Action<Document, Editor, SheetService> body)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SheetService? service = SheetsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                EditSync.KeepFollowUp(doc);
                body(doc, ed, service);
            }
            catch (ArgumentException ex)
            {
                ed.WriteMessage($"\nTP-Arch: chưa {action} được — {ex.Message}");
                TPArch.UI.Feedback.Toasts.Warning($"Chưa {action} được — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                SheetsRuntime.Logger?.Error($"Lỗi khi {action}.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi {action} — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error($"Lỗi khi {action} — gõ TPA_DIAG, gửi file log");
            }
        }
    }
}
