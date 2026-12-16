using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Standards;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.SettingsCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>Lệnh ghi / xóa cài đặt trong bản vẽ. Spec: docs/specs/settings/settings-data.md</summary>
    public sealed class SettingsCommands
    {
        [CommandMethod(SettingsCommandNames.Save)]
        public void Save()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                // Không có bản nháp (gõ lệnh tay) → lưu cài đặt đang dùng (mặc định) vào bản vẽ.
                ProjectSettings settings = service.Pending ?? service.GetCurrent();
                IReadOnlyList<string> errors = SettingsValidator.Validate(settings);
                if (errors.Count > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa lưu được cài đặt:");
                    foreach (string error in errors)
                    {
                        ed.WriteMessage("\n  - " + error);
                    }

                    return;
                }

                // Đổi gì thật (vật liệu / hatch / tỷ lệ / layer…) → vẽ lại đối tượng đã có ngay (người dùng 02/11: "chỉnh hatch xong không có chỗ nào cập nhật").
                bool changed = !string.Equals(JsonCodec.Serialize(service.GetCurrent()), JsonCodec.Serialize(settings), System.StringComparison.Ordinal);
                double oldDimText = service.GetCurrent().Dim.Style.TextHeight;
                doc.Database.Run(tr =>
                {
                    DrawingSettingsStore.Write(tr, doc.Database, settings);
                    DrawingSettingsStore.ApplyLayers(tr, doc.Database, settings);
                    if (System.Math.Abs(oldDimText - settings.Dim.Style.TextHeight) > 1e-9 && settings.Dim.Style.TextHeight > 0)
                    {
                        UpdateDimText(tr, doc.Database, settings.Dim.Style);
                    }
                });

                service.Pending = null;
                service.RaiseChanged();
                if (!changed)
                {
                    ed.WriteMessage("\nTP-Arch: đã lưu tiêu chuẩn.");
                    return;
                }

                ed.WriteMessage("\nTP-Arch: đã lưu tiêu chuẩn — đang vẽ lại tường, cấu kiện, phòng, khung nhìn theo tiêu chuẩn mới.");
                // Xếp hàng sau lệnh Lưu (không kèm ESC như CommandInvoker khi đang có lệnh — ESC sẽ hủy lệnh vẽ lại trước đó).
                doc.SendStringToExecute(string.Concat(TpaCommandNames.RefreshAll.Select(c => "_" + c + " ")), true, false, false);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi lưu cài đặt.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi lưu cài đặt — {ex.Message}");
            }
        }

        /// <summary>
        /// Đổi "Chữ dim" trên tab (kiểu C 15/12) → cỡ chữ của mọi kiểu dim mẫu đã có trong bản vẽ (tên theo mẫu, vd. M-Dim_1.100) đổi theo; kiểu dim khác giữ nguyên.
        /// </summary>
        private static void UpdateDimText(Autodesk.AutoCAD.DatabaseServices.Transaction tr, Autodesk.AutoCAD.DatabaseServices.Database db, DimStyleSpec spec)
        {
            int brace = (spec.Name ?? string.Empty).IndexOf('{');
            string prefix = brace > 0 ? spec.Name!.Substring(0, brace) : spec.Name ?? string.Empty;
            if (prefix.Length == 0)
            {
                return;
            }

            var table = (Autodesk.AutoCAD.DatabaseServices.DimStyleTable)tr.GetObject(db.DimStyleTableId, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead);
            foreach (Autodesk.AutoCAD.DatabaseServices.ObjectId id in table)
            {
                var style = (Autodesk.AutoCAD.DatabaseServices.DimStyleTableRecord)tr.GetObject(id, Autodesk.AutoCAD.DatabaseServices.OpenMode.ForRead);
                if (style.Name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase) && System.Math.Abs(style.Dimtxt - spec.TextHeight) > 1e-9)
                {
                    style.UpgradeOpen();
                    style.Dimtxt = spec.TextHeight;
                }
            }
        }

        [CommandMethod(SettingsCommandNames.Reset)]
        public void Reset()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                // Từ khóa: tên toàn cục (code dùng) ASCII, tên gõ ASCII, tên hiển thị tiếng Việt có dấu.
                var options = new PromptKeywordOptions("\nVề tiêu chuẩn gốc (bỏ tiêu chuẩn riêng của bản vẽ)?")
                {
                    AllowNone = true,
                    AppendKeywordsToMessage = true,
                };
                options.Keywords.AddKey("Yes", "C", "Có");
                options.Keywords.AddKey("No", "K", "Không");
                options.Keywords.Default = "No";
                PromptResult answer = ed.GetKeywords(options);
                if (answer.Status != PromptStatus.OK || answer.StringResult != "Yes")
                {
                    return;
                }

                bool removed = doc.Database.Run(tr => DrawingSettingsStore.Remove(tr, doc.Database));
                service.Pending = null;
                ed.WriteMessage(removed
                    ? "\nTP-Arch: bản vẽ dùng tiêu chuẩn gốc."
                    : "\nTP-Arch: bản vẽ đang dùng tiêu chuẩn gốc.");
                service.RaiseChanged();
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi xóa cài đặt.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi xóa cài đặt — {ex.Message}");
            }
        }
    }
}
