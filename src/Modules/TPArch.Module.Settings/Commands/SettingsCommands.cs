using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Standards;
using TPArch.UI.Feedback;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.SettingsCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>
    /// Lệnh bộ tiêu chuẩn chung (spec docs/specs/settings/tp-arch-folder.md, ADR-0031): Lưu (ghi bộ + áp lên bản vẽ đang mở), Nạp (đổi bộ đang dùng + áp), Đồng bộ (tự chạy:
    /// bản vẽ chưa theo bộ chung → áp layer + chữ dim). Áp = một giao dịch = một bước UNDO.
    /// </summary>
    public sealed class SettingsCommands
    {
        private const string ToastGroup = "settings";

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
                // Không có bản nháp (gõ lệnh tay) → lưu tiêu chuẩn đang dùng.
                ProjectSettings settings = service.Pending ?? service.GetCurrent();
                IReadOnlyList<string> errors = SettingsValidator.Validate(settings);
                if (errors.Count > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa lưu được tiêu chuẩn:");
                    foreach (string error in errors)
                    {
                        ed.WriteMessage("\n  - " + error);
                    }

                    return;
                }

                ProjectSettings before = service.GetCurrent();
                string name = service.Save(settings, service.PendingSaveAs);
                service.Pending = null;
                service.PendingSaveAs = null;
                ApplyAndRedraw(doc, service, before, settings, "Đã lưu bộ \"" + name + "\"");
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is System.UnauthorizedAccessException || ex is System.ArgumentException)
            {
                service.PendingSaveAs = null;
                SettingsRuntime.Logger?.Warn("Không ghi được bộ tiêu chuẩn: " + ex.Message);
                Toasts.Error("Không ghi được vào thư mục TP Arch — " + ex.Message, ToastGroup);
                ed.WriteMessage($"\nTP-Arch: không ghi được bộ tiêu chuẩn — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                service.PendingSaveAs = null;
                SettingsRuntime.Logger?.Error("Lỗi khi lưu tiêu chuẩn.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi lưu tiêu chuẩn — {ex.Message}");
            }
        }

        /// <summary>Dùng bộ khác: bấm một bộ trong danh sách Nạp (tên chờ ở <see cref="SettingsService.PendingLoad"/>); gõ lệnh tay → hỏi tên.</summary>
        [CommandMethod(SettingsCommandNames.Load)]
        public void Load()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            string? name = service.PendingLoad;
            service.PendingLoad = null;
            try
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    IReadOnlyList<string> names = service.SetNames();
                    if (names.Count == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: thư mục TP Arch chưa có bộ tiêu chuẩn nào — bấm Lưu trên tab Tiêu chuẩn để tạo.");
                        return;
                    }

                    ed.WriteMessage("\nTP-Arch: các bộ tiêu chuẩn: " + string.Join(" · ", names));
                    PromptResult typed = ed.GetString(new PromptStringOptions("\nTên bộ tiêu chuẩn: ") { AllowSpaces = true });
                    if (typed.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(typed.StringResult))
                    {
                        return;
                    }

                    name = typed.StringResult.Trim();
                }

                ProjectSettings before = service.GetCurrent();
                ProjectSettings settings = service.Use(name!);
                service.Pending = null;
                ApplyAndRedraw(doc, service, before, settings, "Đang dùng bộ \"" + (service.ActiveName ?? name) + "\"");
            }
            catch (System.Exception ex) when (ex is System.IO.InvalidDataException || ex is System.ArgumentException || ex is System.IO.IOException
                || ex is System.UnauthorizedAccessException)
            {
                Toasts.Error(ex.Message, ToastGroup);
                ed.WriteMessage($"\nTP-Arch: không nạp được bộ tiêu chuẩn — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi nạp bộ tiêu chuẩn.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi nạp bộ tiêu chuẩn — {ex.Message}");
            }
        }

        /// <summary>
        /// Tự chạy (<see cref="StandardsSyncWatcher"/>, theo sau lệnh TP-Arch vừa xong — Ctrl+Z lùi chung): bản vẽ chưa theo bộ chung → áp layer + chữ dim + ghi dấu. Không vẽ lại
        /// đối tượng (mục 33 — người dùng bấm ⟳ khi cần).
        /// </summary>
        [CommandMethod(SettingsCommandNames.Sync, CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void Sync()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            try
            {
                string? stamp = service.CurrentStamp;
                if (stamp is null)
                {
                    return;
                }

                ProjectSettings settings = service.GetCurrent();
                bool applied = doc.Database.Run(tr =>
                {
                    if (DrawingSettingsStore.ReadStamp(tr, doc.Database) == stamp)
                    {
                        return false;
                    }

                    DrawingSettingsStore.Apply(tr, doc.Database, settings, stamp);
                    return true;
                });
                StandardsSyncWatcher.MarkApplied(doc.Database, stamp);
                if (applied)
                {
                    Toasts.Info("Bản vẽ đã theo bộ \"" + service.ActiveName + "\" (layer, chữ dim)", ToastGroup);
                }
            }
            catch (System.Exception ex)
            {
                StandardsSyncWatcher.MarkApplied(doc.Database, service.CurrentStamp); // không gửi lại mỗi lệnh — lỗi ghi log một lần cho bộ này
                SettingsRuntime.Logger?.Error("Lỗi khi đồng bộ tiêu chuẩn vào bản vẽ.", ex);
            }
        }

        /// <summary>Áp <paramref name="settings"/> lên bản vẽ đang mở; đổi thật (vật liệu / hatch / tỷ lệ / layer…) → vẽ lại đối tượng đã có (người dùng 02/11).</summary>
        private static void ApplyAndRedraw(Document doc, SettingsService service, ProjectSettings before, ProjectSettings settings, string done)
        {
            Editor ed = doc.Editor;
            string? stamp = service.CurrentStamp;
            bool changed = !string.Equals(JsonCodec.Serialize(before), JsonCodec.Serialize(settings), System.StringComparison.Ordinal);
            doc.Database.Run(tr => DrawingSettingsStore.Apply(tr, doc.Database, settings, stamp));
            if (stamp != null)
            {
                StandardsSyncWatcher.MarkApplied(doc.Database, stamp);
            }

            service.RaiseChanged();
            if (!changed)
            {
                Toasts.Success(done, ToastGroup);
                ed.WriteMessage("\nTP-Arch: " + done + ".");
                return;
            }

            Toasts.Success(done + " — đang vẽ lại theo tiêu chuẩn mới", ToastGroup);
            ed.WriteMessage("\nTP-Arch: " + done + " — đang vẽ lại tường, cấu kiện, phòng, khung nhìn theo tiêu chuẩn mới.");
            // Xếp hàng sau lệnh (không kèm ESC như CommandInvoker khi đang có lệnh — ESC sẽ hủy lệnh vẽ lại trước đó).
            doc.SendStringToExecute(string.Concat(TpaCommandNames.RefreshAll.Select(c => "_" + c + " ")), true, false, false);
        }
    }
}
