using TPArch.Cad.AutoCAD.Interop;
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
        private SheetPanelHost? _panel;
        private SheetArrangeHost? _arrange;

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
            SheetsRuntime.Host = host;
            host.RegisterService<ISheetPlacer>(new SheetPlacer(service));
            _panel = new SheetPanelHost(host, service); // B6b: bấm chọn khung → mini panel Khổ / Hướng / Tỷ lệ
            SheetsRuntime.Panel = _panel;
            _arrange = new SheetArrangeHost(host, service); // 27/11: quét chọn nhiều khung → mini panel Sắp xếp
            SheetsRuntime.Arrange = _arrange;

            // ADR-0011 I7: khung tên là block có thuộc tính → sửa bằng lệnh AutoCAD thì đồng bộ; bộ áp file đối tác.
            EditSync.Register(SheetsCommandNames.SyncAuto, (tr, db, scope) => SheetEditSync.NeedsSync(tr, db, scope),
                (message, ex) => SheetsRuntime.Logger?.Error(message, ex));
            PartnerAppliers.Register(new SheetPartnerApplier());
            ToolTables.Register(new SheetIndexTableSource()); // I7d: danh mục bản vẽ là AutoCAD Table (sửa ô tên → đổi tên khung)

            SheetsViewModel? shared = null;
            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Publish, "Hồ sơ", "Khung tên, danh sách tờ, danh mục",
                PaletteStage.Publish, 100, () => new SheetsView(shared ??= new SheetsViewModel(service, host.Commands))));
            // Danh mục, Đánh số chỉ bấm được khi bản vẽ đã có khung tên (không tô nổi — không phải việc đang chờ).
            foreach (string command in new[] { SheetsCommandNames.Index, SheetsCommandNames.Renumber })
            {
                host.AddCommandState(new PaletteCommandState(command, () => service.Items.Count > 0, handler => service.Changed += handler,
                    () => service.Items.Count > 0 ? string.Empty : "chưa có khung tên", () => false));
            }

            host.AddRibbonButton(new RibbonButtonRegistration(
                "Bộ bản vẽ", "Khung bản vẽ", SheetsCommandNames.New, "Khung giấy + khung tên trên Model, số hiệu tự đánh theo nhóm"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Bộ bản vẽ", "Danh mục", SheetsCommandNames.Index, "Bảng danh mục bản vẽ — tự cập nhật khi bộ đổi"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Bộ bản vẽ", "Đánh số lại", SheetsCommandNames.Renumber, "Đánh lại số hiệu KT-01, KT-02… theo thứ tự"));
        }

        public void Terminate()
        {
            EditSync.Unregister(SheetsCommandNames.SyncAuto);
            _panel?.Dispose();
            _arrange?.Dispose();
            _panel = null;
            _service?.Dispose();
            _service = null;
        }
    }
}
