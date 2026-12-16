using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;
using TPArch.Module.Settings.ViewModels;
using TPArch.Module.Settings.Views;
using TPArch.Standards;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.DoorCategoryCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>
    /// TPA_DOOR_CATEGORIES — bảng Loại cửa (mã tiền tố D / W / VK…, cách vẽ), mở từ tab Cửa (chuyển khỏi tab Tiêu chuẩn 02/11 — thiết lập gắn công cụ đặt cạnh công cụ,
    /// nguyên tắc giao diện 3). Lưu → ghi <c>doorTypes</c> vào bộ tiêu chuẩn chung (thư mục TP Arch, ADR-0031) + áp lên bản vẽ (một bước UNDO), giữ phần đang sửa trên tab Tiêu chuẩn.
    /// </summary>
    public sealed class DoorCategoryCommands
    {
        [CommandMethod(SettingsCommandNames.DoorCategories)]
        public void DoorCategories()
        {
            try
            {
                DoorCategoriesBody();
            }
            finally
            {
                TPArch.Cad.AutoCAD.CommandResume.Run(SettingsCommandNames.DoorCategories); // V3: mở từ mini panel cửa lúc đặt cửa → đóng bảng là đặt tiếp
            }
        }

        private void DoorCategoriesBody()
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
                var viewModel = new DoorCategoriesViewModel(settings);
                if (AcApp.ShowModalWindow(new DoorCategoriesDialog(viewModel)) != true)
                {
                    return;
                }

                settings.DoorTypes = viewModel.Build();
                service.Save(settings, null);
                db.Run(tr => DrawingSettingsStore.Apply(tr, db, settings, service.CurrentStamp));
                TPArch.Module.Settings.Services.StandardsSyncWatcher.MarkApplied(db, service.CurrentStamp);
                if (service.Pending != null)
                {
                    service.Pending.DoorTypes = viewModel.Build();
                }

                service.RaiseChanged();
                ed.WriteMessage("\nTP-Arch: đã lưu loại cửa. Bấm ⟳ để vẽ lại cửa đã có.");
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi bảng loại cửa.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi bảng loại cửa — {ex.Message}");
            }
        }
    }
}
