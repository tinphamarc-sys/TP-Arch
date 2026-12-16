using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Module.Settings.ViewModels;
using TPArch.Module.Settings.Views;
using TPArch.Standards;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.TagSymbolCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>
    /// TPA_TAG_SYMBOLS — bảng Ký hiệu tag (spec docs/specs/project/tags-v2.md T3 + T4). Lưu → ghi <c>tagSymbols</c> vào cài đặt bản vẽ
    /// (một bước UNDO) rồi chạy ⟳ Cập nhật để vẽ lại mọi bộ tag (block có thuộc tính, ADR-0010).
    /// </summary>
    public sealed class TagSymbolCommands
    {
        [CommandMethod(SettingsCommandNames.TagSymbols)]
        public void TagSymbols()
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
                Database db = doc.Database;
                ProjectSettings settings = service.GetCurrent();
                var library = new TagSymbolLibrary();
                var viewModel = new TagSymbolsDialogViewModel(settings.TagSymbols, library);
                if (AcApp.ShowModalWindow(new TagSymbolsDialog(viewModel)) != true)
                {
                    return;
                }

                settings.TagSymbols = viewModel.Build();
                service.Save(settings, null);
                db.Run(tr => DrawingSettingsStore.Apply(tr, db, settings, service.CurrentStamp));
                TPArch.Module.Settings.Services.StandardsSyncWatcher.MarkApplied(db, service.CurrentStamp);
                if (service.Pending != null)
                {
                    service.Pending.TagSymbols = settings.TagSymbols.Clone(); // giữ phần đang sửa trên tab Tiêu chuẩn
                }

                service.RaiseChanged();
                ed.WriteMessage("\nTP-Arch: đã lưu ký hiệu tag vào bộ tiêu chuẩn — vẽ lại các bộ tag…");
                EditSync.SendFollowUp(doc, TpaCommandNames.ViewUpdate); // cùng thao tác với bảng ký hiệu (Ctrl+Z một lần)
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi bảng ký hiệu tag.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi bảng ký hiệu tag — {ex.Message}");
            }
        }
    }
}
