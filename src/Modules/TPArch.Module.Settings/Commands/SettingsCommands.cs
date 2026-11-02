using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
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

                doc.Database.Run(tr =>
                {
                    DrawingSettingsStore.Write(tr, doc.Database, settings);
                    DrawingSettingsStore.ApplyLayers(tr, doc.Database, settings);
                });

                service.Pending = null;
                ed.WriteMessage("\nTP-Arch: đã lưu tiêu chuẩn. Bấm ⟳ để vẽ lại đối tượng đã có.");
                service.RaiseChanged();
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi lưu cài đặt.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi lưu cài đặt — {ex.Message}");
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
                options.Keywords.Add("Yes", "Co", "Có");
                options.Keywords.Add("No", "Khong", "Không");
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
