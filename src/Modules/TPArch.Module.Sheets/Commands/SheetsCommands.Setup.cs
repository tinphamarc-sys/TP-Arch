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

                string label = patch.Auto ? "tự chọn" : $"{patch.Paper} {(patch.Landscape ? "ngang" : "dọc")} 1:{patch.Scale.ToString("0.##", CultureInfo.InvariantCulture)}";
                ISheetContent? content = SheetsRuntime.Host?.GetService<ISheetContent>();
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
                    SheetUpdateResult result = UpdateDirect(doc.Database, patch.Handle, patch.Paper, patch.Landscape, patch.Scale, null);
                    done = result == SheetUpdateResult.Changed;
                    warn = result == SheetUpdateResult.PartnerEdits || result == SheetUpdateResult.Missing;
                    message = result == SheetUpdateResult.PartnerEdits ? PartnerEditsMessage
                        : result == SheetUpdateResult.Missing ? "không còn khung này trong bản vẽ"
                        : label;
                }

                service.Refresh();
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
            });
        }

        /// <summary>
        /// Đổi khổ / hướng / tỷ lệ (và góc trái dưới nếu có) của một khung rồi vẽ lại mọi khung + danh mục; giống hệt → không làm gì. Khung có sửa của đối tác chưa quét →
        /// KHÔNG ghi đè (ADR-0011 nguyên tắc 4). Mở giao dịch riêng.
        /// </summary>
        internal static SheetUpdateResult UpdateDirect(Database db, long handle, string paper, bool landscape, double scale, Point3d? origin)
        {
            SheetUpdateResult result = SheetUpdateResult.Missing;
            db.Run(tr =>
            {
                (BlockReference Reference, SheetFrame Frame) hit = Collect(tr, db).Sheets.FirstOrDefault(s => s.Reference.Handle.Value == handle);
                if (hit.Reference is null)
                {
                    return;
                }

                result = SheetUpdateResult.Unchanged;

                SheetFrame frame = hit.Frame;
                string normalized = string.IsNullOrWhiteSpace(paper) ? frame.Paper : paper;
                double value = scale > 0 ? scale : frame.Scale;
                bool samePlace = origin is null || hit.Reference.Position.DistanceTo(origin.Value) < 0.5;
                if (string.Equals(frame.Paper, normalized, StringComparison.OrdinalIgnoreCase) && frame.Landscape == landscape && Math.Abs(frame.Scale - value) < 1e-6
                    && samePlace)
                {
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
                var reference = (BlockReference)tr.GetObject(hit.Reference.ObjectId, OpenMode.ForWrite);
                if (origin.HasValue)
                {
                    reference.Position = origin.Value;
                }

                EnvelopeStore.Write(tr, reference, SheetStorage.Sheets.Wrap(frame));
                Rewrite(tr, db, null, new List<long> { handle }); // khung khác của đối tác còn sửa chưa quét → bỏ qua khung đó, không dừng
                result = SheetUpdateResult.Changed;
            });
            return result;
        }
    }
}
