using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Services;
using TPArch.UI.State;

namespace TPArch.Module.Sheets.Commands
{
    /// <summary>Kết quả sắp xếp: số khung đã dời + khung giữ nguyên (tên / số hiệu) kèm lý do.</summary>
    internal sealed class ArrangeOutcome
    {
        public int Moved { get; set; }

        public List<string> Kept { get; } = new List<string>();
    }

    /// <summary>
    /// Sắp xếp khung bản vẽ thành một hàng thẳng đáy, cách đều (người dùng chốt 27/11, spec room-deploy "Sắp xếp khung tên thẳng hàng"): quét chọn nhiều khung → mini panel nút
    /// Sắp xếp; đổi khổ / tỷ lệ một khung của bộ triển khai → tự xếp lại cả hàng của bộ. Hình trong khung đi theo khung. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class SheetsCommands
    {
        /// <summary>Khoảng cách giữa hai khung (mm thật) — nhớ trên máy; 0 = mặc định 20 mm giấy × tỷ lệ lớn nhất của hàng.</summary>
        internal const string GapKey = "sheets.arrange.gap";

        [CommandMethod(SheetsCommandNames.Arrange, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ArrangeSheets()
        {
            Run("sắp xếp khung bản vẽ", (doc, ed, service) =>
            {
                List<long> handles = SheetsRuntime.Arrange?.TakePending() ?? new List<long>();
                if (handles.Count == 0)
                {
                    PromptSelectionResult implied = ed.SelectImplied();
                    var known = new HashSet<long>(service.Items.Select(i => i.Handle));
                    if (implied.Status == PromptStatus.OK && implied.Value != null)
                    {
                        handles = implied.Value.GetObjectIds().Select(id => id.Handle.Value).Where(known.Contains).Distinct().ToList();
                    }
                }

                if (handles.Count < 2)
                {
                    ed.WriteMessage("\nTP-Arch: quét chọn từ hai khung bản vẽ trở lên rồi bấm Sắp xếp.");
                    return;
                }

                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi sắp xếp lại", "sheet.arrange");
                    return;
                }

                ArrangeOutcome outcome = Arrange(doc.Database, handles, Gap());
                service.Refresh();
                Report(ed, outcome);
            });
        }

        /// <summary>Báo kết quả ra dòng lệnh + thông báo nhỏ.</summary>
        internal static void Report(Editor ed, ArrangeOutcome outcome)
        {
            string text = outcome.Moved > 0 ? $"Đã xếp {outcome.Moved} khung thẳng đáy, cách đều" : "Các khung đã thẳng hàng, cách đều";
            if (outcome.Kept.Count > 0)
            {
                string kept = "Giữ nguyên chỗ: " + string.Join("; ", outcome.Kept);
                ed.WriteMessage("\nTP-Arch: " + text + ". " + kept + ".");
                TPArch.UI.Feedback.Toasts.Warning(text + " — " + kept, "sheet.arrange");
                return;
            }

            ed.WriteMessage("\nTP-Arch: " + text + ".");
            if (outcome.Moved > 0)
            {
                TPArch.UI.Feedback.Toasts.Success(text, "sheet.arrange");
            }
            else
            {
                TPArch.UI.Feedback.Toasts.Info(text, "sheet.arrange");
            }
        }

        /// <summary>Khoảng cách khung đang đặt (mm thật); ≤ 0 → null (dùng mặc định theo tỷ lệ hàng).</summary>
        internal static double? Gap()
        {
            double gap = ToolState.GetNumber(GapKey, 0);
            return gap > 0 ? gap : (double?)null;
        }

        /// <summary>
        /// Xếp các khung <paramref name="handles"/> thành một hàng (Core <see cref="SheetRules.ArrangeRow"/>). Hình trong khung đi theo khung (bộ báo đánh giá 27/11):
        /// <list type="bullet">
        /// <item>khung của bộ triển khai → module sở hữu dời ĐÚNG nét của hình và ghim chỗ mới (<see cref="ISheetContent.MoveContent"/>); nét vẽ tay thường trong khung dời theo;</item>
        /// <item>khung khác → chỉ dời khi bên trong toàn nét thường (không dữ liệu / dấu của tool, không xref); có đối tượng của tool (mặt bằng tầng, mặt cắt, trích đoạn… — toạ độ
        /// nằm trong dữ liệu) → khung GIỮ NGUYÊN chỗ, báo;</item>
        /// <item>khung xoay / lật → giữ nguyên.</item>
        /// </list>
        /// Khung đã dời được đóng vân tay lại (không thành "sửa chưa quét"); <see cref="SheetFrame.PlacedX"/> dời theo. Mở giao dịch riêng — gọi trong lệnh, ngoài transaction.
        /// </summary>
        internal static ArrangeOutcome Arrange(Database db, IReadOnlyCollection<long> handles, double? gap)
        {
            var outcome = new ArrangeOutcome();
            ISheetContent? content = SheetsRuntime.Host?.GetService<ISheetContent>();
            var owned = new HashSet<long>(handles.Where(h => content?.CanMoveContent(h) == true)); // hỏi TRƯỚC khi mở giao dịch (module đọc bằng giao dịch riêng)
            var ownerMoves = new List<(long Sheet, double Dx, double Dy)>();
            db.Run(tr =>
            {
                var wanted = new HashSet<long>(handles);
                List<(BlockReference Reference, SheetFrame Frame)> all = Collect(tr, db).Sheets;
                var row = new List<(BlockReference Reference, SheetFrame Frame)>();
                foreach ((BlockReference reference, SheetFrame frame) in all.Where(s => wanted.Contains(s.Reference.Handle.Value)))
                {
                    if (Math.Abs(reference.Rotation) > 1e-9 || reference.ScaleFactors.X < 0 || reference.ScaleFactors.Y < 0)
                    {
                        outcome.Kept.Add(Label(frame) + " (khung xoay / lật)");
                        continue;
                    }

                    row.Add((reference, frame));
                }

                if (row.Count < 2)
                {
                    return;
                }

                var boxes = new Dictionary<long, (Vector2 Min, Vector2 Max)>();
                foreach ((BlockReference reference, SheetFrame frame) in row)
                {
                    (double w, double h) = SheetRules.Size(frame);
                    var min = new Vector2(reference.Position.X, reference.Position.Y);
                    boxes[reference.Handle.Value] = (min, min + new Vector2(w, h));
                }

                double space = gap ?? SheetRules.DefaultGap(row.Select(s => s.Frame.Scale));
                Dictionary<long, Vector2> shifts = SheetRules.ArrangeRow(
                        boxes.Select(b => new SheetBox(b.Key, b.Value.Min, b.Value.Max.X - b.Value.Min.X, b.Value.Max.Y - b.Value.Min.Y)), space)
                    .ToDictionary(s => s.Handle, s => s.Shift);
                if (shifts.Count == 0)
                {
                    return;
                }

                // Nội dung từng khung dời (tính TRƯỚC khi dời): đối tượng cấp ngoài cùng của Model có tâm khung bao trong khung (khung đầu tiên chứa tâm).
                var frameHandles = new HashSet<long>(all.Select(s => s.Reference.Handle.Value));
                var plain = new Dictionary<long, List<ObjectId>>();
                var blocked = new HashSet<long>();
                var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in model)
                {
                    if (id.IsErased || frameHandles.Contains(id.Handle.Value) || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !(Center(entity) is Vector2 c))
                    {
                        continue;
                    }

                    long? box = boxes.Where(b => c.X >= b.Value.Min.X && c.X <= b.Value.Max.X && c.Y >= b.Value.Min.Y && c.Y <= b.Value.Max.Y)
                        .Select(b => (long?)b.Key).FirstOrDefault();
                    if (!(box is long frame) || !shifts.ContainsKey(frame))
                    {
                        continue;
                    }

                    if (IsPlain(tr, entity))
                    {
                        if (!plain.TryGetValue(frame, out List<ObjectId>? list))
                        {
                            plain[frame] = list = new List<ObjectId>();
                        }

                        list.Add(id);
                    }
                    else if (!owned.Contains(frame))
                    {
                        blocked.Add(frame); // đối tượng của tool mà không module nào dời hộ → giữ khung nguyên chỗ
                    }
                }

                foreach ((BlockReference reference, SheetFrame frame) in row)
                {
                    long handle = reference.Handle.Value;
                    if (!shifts.TryGetValue(handle, out Vector2 shift))
                    {
                        continue;
                    }

                    if (blocked.Contains(handle))
                    {
                        outcome.Kept.Add(Label(frame) + " (có mặt bằng / mặt cắt / trích đoạn — dời tay)");
                        continue;
                    }

                    Matrix3d move = Matrix3d.Displacement(new Vector3d(shift.X, shift.Y, 0));
                    foreach (ObjectId id in plain.TryGetValue(handle, out List<ObjectId>? list) ? list : new List<ObjectId>())
                    {
                        ((Entity)tr.GetObject(id, OpenMode.ForWrite, false, true)).TransformBy(move); // layer khóa vẫn dời được
                    }

                    bool pending = ToolBlocks.HasPendingEdits(tr, reference); // đọc TRƯỚC khi dời (dời làm lệch vân tay)
                    var writable = (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true);
                    writable.TransformBy(move); // phép dời (không gán Position): thuộc tính đi theo
                    if (frame.Placed)
                    {
                        frame.PlacedX += shift.X; // chỗ module đặt dời theo — lần vẽ lại bộ sau không tính là "người dùng dời khung"
                        frame.PlacedY += shift.Y;
                        EnvelopeStore.Write(tr, writable, SheetStorage.Sheets.Wrap(frame));
                    }

                    if (!pending && Fingerprints.Read(tr, writable) is BimFingerprint stamped && stamped.Handle == handle)
                    {
                        Fingerprints.Stamp(tr, writable, stamped.BimId, stamped.Kind); // tool dời → vân tay mới (không thành "đối tác dời khung" chặn lệnh khung tên sau)
                    }

                    if (owned.Contains(handle))
                    {
                        ownerMoves.Add((handle, shift.X, shift.Y));
                    }

                    outcome.Moved++;
                }
            });

            if (ownerMoves.Count > 0 && content != null)
            {
                content.MoveContent(ownerMoves); // hình bộ triển khai: dời đúng nét của hình + ghim + đặt lại khung (giao dịch riêng, cùng lệnh)
            }

            return outcome;
        }

        /// <summary>Nét vẽ tay thường: không dictionary dữ liệu, không XData (dấu của tool), không phải xref.</summary>
        private static bool IsPlain(Transaction tr, Entity entity)
        {
            if (!entity.ExtensionDictionary.IsNull)
            {
                return false;
            }

            if (entity is BlockReference reference && tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord block
                && (block.IsFromExternalReference || block.IsDependent))
            {
                return false;
            }

            using (ResultBuffer? data = entity.XData)
            {
                return data is null;
            }
        }

        private static string Label(SheetFrame frame) => string.IsNullOrWhiteSpace(frame.Number) ? frame.Name : frame.Number;

        private static Vector2? Center(Entity entity)
        {
            try
            {
                Extents3d? bounds = entity.Bounds;
                if (!bounds.HasValue)
                {
                    return null;
                }

                Point3d a = bounds.Value.MinPoint, b = bounds.Value.MaxPoint;
                return new Vector2((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
        }
    }
}
