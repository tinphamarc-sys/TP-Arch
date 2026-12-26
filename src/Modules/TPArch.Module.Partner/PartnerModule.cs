using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Interop;
using TPArch.Module.Partner.Services;
using TPArch.Module.Partner.ViewModels;
using TPArch.Module.Partner.Views;

namespace TPArch.Module.Partner
{
    /// <summary>
    /// Module Đối tác (chặng I — ADR-0011, spec docs/specs/interop/README.md): ghi mục lục đối tượng mỗi lần lưu file
    /// (<see cref="IndexWriter"/>), quét file đối tác gửi lại + bảng thay đổi + áp an toàn (<c>TPA_PARTNER_SCAN</c> / <c>_CHANGES</c>),
    /// tab "Đối tác" (tóm tắt + nhật ký). Order = 30: sau mọi module vẽ (các module đó đăng ký bộ áp ở Initialize của mình).
    /// </summary>
    public sealed class PartnerModule : ITpaModule
    {
        private IndexWriter? _indexWriter;
        private PartnerState? _state;
        private TableSelectionWatcher? _tableWatcher;

        public string Id => "partner";

        public string DisplayName => "Đối tác";

        public int Order => 30;

        public void Initialize(ITpaHost host)
        {
            PartnerRuntime.Logger = host.Logger;
            _indexWriter = new IndexWriter(host.Logger);

            // ADR-0011 I7d: bảng thống kê / danh mục là AutoCAD Table — bộ áp đối tác + đồng bộ trong phiên dùng chung (nguồn bảng do module vẽ
            // bảng đăng ký: ToolTables.Register).
            PartnerAppliers.Register(new TablePartnerApplier(BimKinds.Schedule));
            PartnerAppliers.Register(new TablePartnerApplier(BimKinds.SheetIndex));
            EditSync.Register(PartnerCommandNames.TableSyncAuto, (tr, db, scope) => ToolTables.NeedsSync(tr, db, scope),
                (message, ex) => PartnerRuntime.Logger?.Error(message, ex));
            PartnerRuntime.TablePanel = new TablePanelHost(host.Commands);
            _tableWatcher = new TableSelectionWatcher(PartnerRuntime.TablePanel);
            var state = new PartnerState();
            _state = state;
            PartnerRuntime.State = state;

            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Partner, "Đối tác",
                "Quét file đối tác, bảng thay đổi", PaletteStage.Publish, 110,
                () => new PartnerView(new PartnerViewModel(state, host.Commands))));
            host.AddCommandState(new PaletteCommandState(PartnerCommandNames.Changes, () => state.HasScan, handler => state.Changed += handler,
                () => state.HasScan ? string.Empty : "chưa quét file nào", () => false));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Đối tác", "Quét file đối tác", PartnerCommandNames.Scan,
                "Chọn file đối tác gửi lại → so với file đang mở → bảng thay đổi để áp từng mục / áp hết"));
        }

        public void Terminate()
        {
            EditSync.Unregister(PartnerCommandNames.TableSyncAuto);
            _tableWatcher?.Dispose();
            _tableWatcher = null;
            PartnerRuntime.TablePanel?.Dispose();
            PartnerRuntime.TablePanel = null;
            _indexWriter?.Dispose();
            _indexWriter = null;
            _state?.Dispose();
            _state = null;
            PartnerRuntime.State = null;
        }
    }
}
