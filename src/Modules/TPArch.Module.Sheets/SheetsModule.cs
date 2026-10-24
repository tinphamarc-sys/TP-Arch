using TPArch.Core.Abstractions;
using TPArch.Module.Sheets.Services;
using TPArch.Module.Sheets.ViewModels;
using TPArch.Module.Sheets.Views;

namespace TPArch.Module.Sheets
{
    /// <summary>
    /// Module Bộ bản vẽ (R1b, ADR-0007): khung bản vẽ đặt và in trên MODEL, bảng như Sheet Set Manager — bấm tên là zoom vừa khung.
    /// Order = 20: sau Cài đặt và Công trình (khung tên lấy thông tin dự án qua IProjectService).
    /// </summary>
    public sealed class SheetsModule : ITpaModule
    {
        private SheetService? _service;

        public string Id => "sheets";

        public string DisplayName => "Bộ bản vẽ";

        public int Order => 20;

        public void Initialize(ITpaHost host)
        {
            var service = new SheetService(host.Logger);
            service.StartListening();
            _service = service;

            SheetsRuntime.Service = service;
            SheetsRuntime.Settings = host.GetService<ISettingsService>();
            SheetsRuntime.Project = host.GetService<IProjectService>();
            SheetsRuntime.Logger = host.Logger;
            host.RegisterService<ISheetPlacer>(new SheetPlacer(service));

            SheetsViewModel? shared = null;
            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Publish, "Xuất bản", "Bộ bản vẽ trên Model — bấm để zoom tới khung.",
                PaletteStage.Publish, 100, () => new SheetsView(shared ??= new SheetsViewModel(service, host.Commands))));

            host.AddRibbonButton(new RibbonButtonRegistration(
                "Bộ bản vẽ", "Khung bản vẽ", SheetsCommandNames.New, "Khung giấy + khung tên trên Model, số hiệu tự đánh theo nhóm"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Bộ bản vẽ", "Danh mục", SheetsCommandNames.Index, "Bảng danh mục bản vẽ — tự cập nhật khi bộ đổi"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Bộ bản vẽ", "Đánh số lại", SheetsCommandNames.Renumber, "Đánh lại số hiệu KT-01, KT-02… theo thứ tự"));
        }

        public void Terminate()
        {
            _service?.Dispose();
            _service = null;
        }
    }
}
