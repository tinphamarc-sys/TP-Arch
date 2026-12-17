using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Module.Settings.ViewModels;
using TPArch.Module.Settings.Views;
using TPArch.Standards;
using TPArch.UI.Hatching;

namespace TPArch.Module.Settings
{
    /// <summary>
    /// Module Cài đặt (tab "Tiêu chuẩn" ở đáy thanh icon, ADR-0007). Order = 1 để nạp TRƯỚC mọi module dùng cài đặt.
    /// </summary>
    public sealed class SettingsModule : ITpaModule
    {
        private SettingsService? _service;

        public string Id => "settings";

        public string DisplayName => "Tiêu chuẩn";

        public int Order => 1;

        public void Initialize(ITpaHost host)
        {
            ProjectSettings defaults = StandardsFiles.LoadDefaults(host.PluginDirectory, host.Logger);

            // Ảnh xem trước hatch (tab Cài đặt, bảng chọn hatch): đọc acadiso.pat / acad.pat khi cần lần đầu.
            HatchPreviewCache.Provider = () => HatchPatternCatalog.GetPatterns(HostApplicationServices.WorkingDatabase);
            var service = new SettingsService(defaults, host.Logger);
            service.StartListening();
            _service = service;

            StandardsPick.HasSelection = HasPickfirst;
            SettingsRuntime.Service = service;
            SettingsRuntime.Logger = host.Logger;
            host.RegisterService<ISettingsService>(service);

            host.AddPaletteTab(new PaletteTabRegistration(
                PaletteTabIds.Standards,
                "Tiêu chuẩn",
                string.Empty, // 15/12 lượt 4: bỏ dòng mô tả (người dùng)
                PaletteStage.Drawings, // người dùng 15/12 (lượt 2): ⚙ Tiêu chuẩn trên thanh icon dọc ngay dưới Thống kê
                95,
                () => new SettingsView(new SettingsViewModel(
                    service,
                    host.Commands,
                    new AcadColorPicker(),
                    new AcadHatchPicker(),
                    pending => service.Pending = pending,
                    service))));

            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cài đặt", "Áp chuẩn", SettingsCommandNames.Apply, "Áp bộ chuẩn đang dùng vào bản vẽ"));
        }

        /// <summary>Vùng chọn sẵn của bản vẽ đang mở (chỉ đọc, như <c>SelectionCensus</c>); lỗi → coi như có, để lệnh tự xử lý.</summary>
        private static bool HasPickfirst()
        {
            try
            {
                Autodesk.AutoCAD.EditorInput.PromptSelectionResult result =
                    Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Editor.SelectImplied()!;
                return result != null && result.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.OK && result.Value != null && result.Value.Count > 0;
            }
            catch (System.Exception)
            {
                return true;
            }
        }

        public void Terminate()
        {
            _service?.Dispose();
        }
    }
}
