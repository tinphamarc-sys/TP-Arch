using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Services;

namespace TPArch.Module.Sheets.Commands
{
    /// <summary>
    /// Đổi khổ / hướng / tỷ lệ khung bản vẽ từ mini panel khung tên (B6b, người dùng chốt 16/11 — mọi khung). Khung có hình của module khác (bộ triển khai…) → module đó vẽ
    /// lại hình theo tỷ lệ mới và cập nhật khung (<see cref="ISheetContent"/>); khung khác → đổi khung (giữ góc trái dưới). Một lệnh = một bước UNDO.
    /// </summary>
    /// <summary>Kết quả đổi một khung (<see cref="SheetsCommands.UpdateDirect"/>).</summary>
    internal enum SheetUpdateResult
    {
        Unchanged,
        Changed,
        Missing,
        PartnerEdits,
    }

    public sealed partial class SheetsCommands
    {
        /// <summary>Lời nhắc khi khung có sửa của đối tác chưa quét (không ghi đè — ADR-0011 nguyên tắc 4).</summary>
        internal const string PartnerEditsMessage = "khung tên có sửa chưa đồng bộ — chạy TPA_SHEET_SYNC trước rồi đổi lại";

        /// <summary>Khung có chữ sửa tay chưa đồng bộ: đổi khổ / tỷ lệ vẫn làm, chữ sửa được nhận trước (người dùng chốt 23/11 — chỉ cảnh báo, không chặn).</summary>
        internal const string AdoptedEditsMessage = "đã nhận chữ sửa tay trên khung tên trước khi đổi";

        [CommandMethod(SheetsCommandNames.Setup, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SetupSheet()
        {
            Run("đổi khổ / tỷ lệ khung bản vẽ", (doc, ed, service) =>
            {
                SheetSetupPatch? patch = SheetsRuntime.Panel?.TakePending();
                if (patch is null)
                {
                    ed.WriteMessage("\nTP-Arch: chọn một khung bản vẽ rồi đổi khổ / tỷ lệ ở bảng nhỏ.");
                    return;
                }

                if (!ReferenceEquals(patch.Document, doc))
                {
                    return; // panel của bản vẽ khác (đã chuyển bản vẽ) — không đổi nhầm khung trùng handle
                }

                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi đổi lại", "sheet.setup");
                    return; // nét vẽ lại lúc REFEDIT / BEDIT lọt vào block đang sửa (16/11)
                }

                AdoptPendingEdits = true; // chỉ trong lệnh này: khung có chữ sửa tay → nhận rồi đổi (23/11)
                try
                {
                    SetupPatch(doc, ed, service, patch);
                }
                finally
                {
                    AdoptPendingEdits = false;
                }
            });
        }

        private static bool AdoptPendingEdits
        {
            get => SheetsRuntime.AdoptPendingEdits;
            set => SheetsRuntime.AdoptPendingEdits = value;
        }

        /// <summary>
        /// Panel mở từ viền hình: lệnh vừa vẽ lại viền (đối tượng mới) → chọn VIỀN mới (26/11 — chọn khung thì người dùng dễ Delete / MOVE nhầm khung); không tìm thấy → chọn
        /// khung và giữ chế độ panel viền cho đúng khung đó.
        /// </summary>
        private static void ReselectBorder(Autodesk.AutoCAD.ApplicationServices.Document doc, Autodesk.AutoCAD.EditorInput.Editor ed, SheetService service, long frame, string view, ObjectId frameId)
        {
            ObjectId border = service.BorderIn(doc, frame, view);
            if (!border.IsNull)
            {
                ed.SetImpliedSelection(new[] { border });
                return;
            }

            if (frameId.IsNull)
            {
                return; // viền ngoài mọi khung
            }

            service.HoldBorder(frame);
            ed.SetImpliedSelection(new[] { frameId });
        }

        private static void SetupPatch(Autodesk.AutoCAD.ApplicationServices.Document doc, Autodesk.AutoCAD.EditorInput.Editor ed, SheetService service, SheetSetupPatch patch)
        {
            {
                if (patch.Toggles.Count > 0 || patch.ViewScale.HasValue)
                {
                    // Nút mắt (R3): phần của hình ẩn / hiện — module sở hữu hình vẽ lại; khung giữ nguyên. Đổi khổ cùng lúc → làm tiếp bên dưới.
                    SheetContentResult? toggled = null;
                    ISheetContent? owner = SheetsRuntime.Host?.GetService<ISheetContent>();
                    foreach (KeyValuePair<string, bool> toggle in patch.Toggles)
                    {
                        toggled = owner?.Toggle(patch.Handle, patch.View, toggle.Key, toggle.Value) ?? toggled;
                    }

                    if (patch.ViewScale is double viewScale)
                    {
                        toggled = owner?.SetViewScale(patch.Handle, patch.View, viewScale) ?? toggled; // tỷ lệ hình (R3b)
                    }

                    service.Refresh();
                    if (patch.Handle == SheetService.NoFrame)
                    {
                        ReselectBorder(doc, ed, service, patch.Handle, patch.View, ObjectId.Null);
                    }
                    else if (service.PickedBorder && doc.Database.TryGetObjectId(new Autodesk.AutoCAD.DatabaseServices.Handle(patch.Handle), out ObjectId toggledFrame) && !toggledFrame.IsErased)
                    {
                        ReselectBorder(doc, ed, service, patch.Handle, patch.View, toggledFrame); // viền mới vẽ (không có → khung, vẫn panel VIỀN)
                    }

                    SheetsRuntime.Panel?.Reload();
                    if (toggled != null && toggled.Message.Length > 0)
                    {
                        if (toggled.Warning)
                        {
                            TPArch.UI.Feedback.Toasts.Warning(toggled.Message, "sheet.setup");
                        }
                        else
                        {
                            TPArch.UI.Feedback.Toasts.Success(toggled.Message, "sheet.setup");
                        }
                    }

                    if (!patch.SizeChanged || patch.Handle == SheetService.NoFrame)
                    {
                        return;
                    }
                }

                string label = patch.Auto ? "tự chọn" : $"{patch.Paper} {(patch.Landscape ? "ngang" : "dọc")} 1:{patch.Scale.ToString("0.##", CultureInfo.InvariantCulture)}";
                ISheetContent? content = SheetsRuntime.Host?.GetService<ISheetContent>();
                SheetItem? before = service.Items.FirstOrDefault(i => i.Handle == patch.Handle);
                string? sizeBefore = before is null ? null : SizeKey(before.Frame);
                SheetContentResult? owned = content?.Apply(patch.Handle, patch.Paper, patch.Landscape, patch.Scale, patch.Auto);
                string message;
                bool warn;
                bool done;
                if (owned != null)
                {
                    // module sở hữu hình đã vẽ lại + đổi khung (Message có khổ / tỷ lệ thật)
                    message = owned.Message;
                    warn = owned.Warning;
                    done = true;
                }
                else
                {
                    SheetUpdateResult result = UpdateDirect(doc.Database, patch.Handle, patch.Paper, patch.Landscape, patch.Scale, null, out List<string>? adopted);
                    done = result == SheetUpdateResult.Changed;
                    warn = result == SheetUpdateResult.PartnerEdits || result == SheetUpdateResult.Missing || adopted != null;
                    message = result == SheetUpdateResult.PartnerEdits ? PartnerEditsMessage
                        : result == SheetUpdateResult.Missing ? "không còn khung này trong bản vẽ"
                        : label + (adopted != null ? " — " + AdoptedEditsMessage + (adopted.Count > 0 ? " (" + string.Join("; ", adopted) + ")" : string.Empty) : string.Empty);
                }

                // Đổi khổ / tỷ lệ một khung của bộ triển khai → cả hàng khung của bộ xếp lại thẳng đáy, cách đều, kể cả khung đã dời (người dùng chốt 27/11). Chỉ khi cỡ khung
                // THẬT SỰ đổi (vẽ lại bộ lỗi / khung đã đúng cỡ → không dời gì).
                service.Refresh();
                SheetItem? after = service.Items.FirstOrDefault(i => i.Handle == patch.Handle);
                bool resized = after != null && sizeBefore != null && sizeBefore != SizeKey(after.Frame);
                if (resized && (content?.Row(patch.Handle) ?? Array.Empty<long>()) is IReadOnlyList<long> row && row.Count >= 2)
                {
                    ArrangeOutcome arranged = Arrange(doc.Database, row.ToList(), Gap());
                    if (arranged.Moved > 0)
                    {
                        message += $" — xếp lại {arranged.Moved} khung thẳng hàng";
                    }

                    if (arranged.Kept.Count > 0)
                    {
                        message += " — giữ nguyên chỗ: " + string.Join("; ", arranged.Kept);
                        warn = true;
                    }

                    service.Refresh();
                }

                if (service.PickedBorder && doc.Database.TryGetObjectId(new Autodesk.AutoCAD.DatabaseServices.Handle(patch.Handle), out ObjectId frameId) && !frameId.IsErased)
                {
                    ReselectBorder(doc, ed, service, patch.Handle, patch.View, frameId); // mở từ viền hình: viền vừa vẽ lại (đối tượng mới) → chọn lại để panel không đóng (24/11)
                }

                SheetsRuntime.Panel?.Reload();
                if (!done && !warn)
                {
                    return; // khung đã đúng như vậy — không báo gì
                }

                ed.WriteMessage("\nTP-Arch: khung bản vẽ — " + message + ".");
                if (warn)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Khung bản vẽ: " + message, "sheet.setup");
                }
                else
                {
                    TPArch.UI.Feedback.Toasts.Success("Khung bản vẽ " + message, "sheet.setup");
                }
            }
        }

        private static string SizeKey(SheetFrame frame) =>
            (frame.Paper ?? string.Empty).ToUpperInvariant() + "|" + frame.Landscape + "|" + frame.Scale.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>
        /// Đổi khổ / hướng / tỷ lệ (và góc trái dưới nếu có) của một khung rồi vẽ lại mọi khung + danh mục; giống hệt → không làm gì. Khung có sửa của đối tác chưa quét →
        /// KHÔNG ghi đè (ADR-0011 nguyên tắc 4). Mở giao dịch riêng.
        /// </summary>
        internal static SheetUpdateResult UpdateDirect(Database db, long handle, string paper, bool landscape, double scale, Point3d? origin) =>
            UpdateDirect(db, handle, paper, landscape, scale, origin, out _);

        /// <param name="adopted">Đang trong <c>TPA_SHEET_SETUP</c> mà khung có chữ sửa tay chưa đồng bộ → đã nhận vào dữ liệu khung (như TPA_SHEET_SYNC cho riêng khung này) rồi mới
        /// đổi; danh sách = thông báo của bước nhận (chữ không nhận được → trả về như cũ). null = không phải nhận gì.</param>
        internal static SheetUpdateResult UpdateDirect(Database db, long handle, string paper, bool landscape, double scale, Point3d? origin, out List<string>? adopted)
        {
            SheetUpdateResult result = SheetUpdateResult.Missing;
            List<string>? took = null;
            db.Run(tr =>
            {
                (BlockReference Reference, SheetFrame Frame) hit = Collect(tr, db).Sheets.FirstOrDefault(s => s.Reference.Handle.Value == handle);
                if (hit.Reference is null)
                {
                    return;
                }

                if (AdoptPendingEdits && ToolBlocks.HasPendingEdits(tr, hit.Reference))
                {
                    // Người dùng chốt 23/11: đổi khổ / tỷ lệ không bị chặn — nhận chữ sửa tay của khung này trước (không ghi đè im lặng, ADR-0011), rồi đổi như thường.
                    (Dictionary<string, List<FieldChange>> edits, HashSet<long> handles) = SheetEditSync.Collect(tr, db, new[] { handle });
                    var notes = new List<string>();
                    Rewrite(tr, db, frames =>
                    {
                        notes.AddRange(SheetEditSync.Apply(frames, edits).Where(m => !m.StartsWith("cập nhật khung", StringComparison.Ordinal)));
                        return SheetRules.Renumber(frames) + 1;
                    }, handles);
                    took = notes;
                    hit = Collect(tr, db).Sheets.FirstOrDefault(s => s.Reference.Handle.Value == handle);
                    if (hit.Reference is null)
                    {
                        return;
                    }
                }

                result = SheetUpdateResult.Unchanged;

                SheetFrame frame = hit.Frame;
                string normalized = string.IsNullOrWhiteSpace(paper) ? frame.Paper : paper;
                double value = scale > 0 ? scale : frame.Scale;
                bool hadPlace = frame.Placed && origin.HasValue && Math.Abs(frame.PlacedX - origin.Value.X) < 0.5 && Math.Abs(frame.PlacedY - origin.Value.Y) < 0.5;
                bool sameSize = string.Equals(frame.Paper, normalized, StringComparison.OrdinalIgnoreCase) && frame.Landscape == landscape && Math.Abs(frame.Scale - value) < 1e-6;
                if (origin.HasValue)
                {
                    // Module đặt khung theo hình (24/11): khung không đổi cỡ → đứng yên (người dùng dời hình / dời khung đều không kéo khung); đổi cỡ → theo hình + giữ độ lệch đã dời.
                    Vector2 at = SheetRules.PlaceKeepingUserOffset(frame, new Vector2(hit.Reference.Position.X, hit.Reference.Position.Y), new Vector2(origin.Value.X, origin.Value.Y),
                        resized: !sameSize);
                    origin = new Point3d(at.X, at.Y, hit.Reference.Position.Z);
                }

                bool samePlace = origin is null || hit.Reference.Position.DistanceTo(origin.Value) < 0.5;
                if (string.Equals(frame.Paper, normalized, StringComparison.OrdinalIgnoreCase) && frame.Landscape == landscape && Math.Abs(frame.Scale - value) < 1e-6
                    && samePlace)
                {
                    if (origin.HasValue && !hadPlace)
                    {
                        // Chỗ module đặt chưa ghi / đã khác → ghi lại (chỉ dữ liệu, hình không đổi) để lần người dùng dời sau tool biết mà giữ.
                        EnvelopeStore.Write(tr, tr.GetObject(hit.Reference.ObjectId, OpenMode.ForWrite, false, true), SheetStorage.Sheets.Wrap(frame));
                    }

                    return;
                }

                if (ToolBlocks.HasPendingEdits(tr, hit.Reference))
                {
                    result = SheetUpdateResult.PartnerEdits;
                    return;
                }

                frame.Paper = normalized;
                frame.Landscape = landscape;
                frame.Scale = value;
                var reference = (BlockReference)tr.GetObject(hit.Reference.ObjectId, OpenMode.ForWrite, false, true); // layer khóa vẫn đổi được
                if (origin.HasValue)
                {
                    // Dời bằng phép dời (không gán Position): thuộc tính đi theo bản chèn — chữ người dùng đã dời giữ đúng chỗ tương đối khi vẽ lại (24/11).
                    reference.TransformBy(Matrix3d.Displacement(origin.Value - reference.Position));
                }

                EnvelopeStore.Write(tr, reference, SheetStorage.Sheets.Wrap(frame));
                Rewrite(tr, db, null, new List<long> { handle }); // khung khác của đối tác còn sửa chưa quét → bỏ qua khung đó, không dừng
                result = SheetUpdateResult.Changed;
            });
            adopted = took;
            return result;
        }
    }
}
