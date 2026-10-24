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
                ed.WriteMessage("\nTP-Arch: đã lưu cài đặt vào bản vẽ.");
                ed.WriteMessage("\n(Tường đã vẽ chưa đổi — bấm \"Áp dụng lại cho tường\" nếu muốn vẽ lại theo cài đặt mới.)");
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
                var options = new PromptKeywordOptions("\nXóa cài đặt riêng của bản vẽ, dùng lại mặc định?")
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
                    ? "\nTP-Arch: đã xóa cài đặt riêng — bản vẽ dùng mặc định."
                    : "\nTP-Arch: bản vẽ chưa có cài đặt riêng — đang dùng mặc định.");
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
