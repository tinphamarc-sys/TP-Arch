using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Core.Abstractions;
using TPArch.Core.Interop;
using TPArch.Module.Components.Services;
using TPArch.Module.Components.ViewModels;
using TPArch.Module.Components.Views;

namespace TPArch.Module.Components
{
    /// <summary>
    /// Module Cấu kiện (R3, ADR-0007): cột (R3a), dầm (R3b), sàn (R3c) — kiểu có tên, đặt hút giao trục, trim giao, mini panel sửa nhanh. Lanh tô sau.
    /// Order = 12: sau Cài đặt (1), Công trình (2), Tường (10) — cần ISettingsService (layer, cỡ chữ) và IProjectService (tầng).
    /// </summary>
    public sealed class ComponentsModule : ITpaModule
    {
        private ColumnTypeStore? _columnTypes;
        private ColumnQuickPanelHost? _columnPanel;
        private BeamTypeStore? _beamTypes;
        private BeamQuickPanelHost? _beamPanel;
        private SlabTypeStore? _slabTypes;
        private SlabQuickPanelHost? _slabPanel;
        private SectionPartPanelHost? _partPanel;
        private ComponentSelectionWatcher? _watcher;
        private ComponentGripOverrule? _grips;
        private ComponentScheduleWatcher? _scheduleWatcher;

        public string Id => "components";

        public string DisplayName => "Cấu kiện";

        public int Order => 12;

        public void Initialize(ITpaHost host)
        {
            ComponentsRuntime.Logger = host.Logger;
            ComponentsRuntime.Host = host;
            ComponentsRuntime.Settings = host.GetService<ISettingsService>();
            ComponentsRuntime.Project = host.GetService<IProjectService>();
            if (ComponentsRuntime.Settings is null)
            {
                host.Logger.Warn("Không có module Cài đặt — cấu kiện dùng layer / cỡ chữ mặc định trong code.");
            }

            // Mini panel cột: dùng chung khung TPArch.UI.QuickPanel (ReturnFocus đã gán ở module Tường; gán lại nếu chạy riêng).
            if (TPArch.UI.QuickPanel.QuickPanelWindow.ReturnFocus is null)
            {
                TPArch.UI.QuickPanel.QuickPanelWindow.ReturnFocus = Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView;
            }

            _columnTypes = new ColumnTypeStore(host.Logger);
            _columnTypes.StartListening();
            ComponentsRuntime.ColumnTypes = _columnTypes;

            _columnPanel = new ColumnQuickPanelHost(host.Commands);
            ComponentsRuntime.ColumnPanel = _columnPanel;

            _beamTypes = new BeamTypeStore(host.Logger);
            _beamTypes.StartListening();
            ComponentsRuntime.BeamTypes = _beamTypes;
            _beamPanel = new BeamQuickPanelHost(host.Commands);
            ComponentsRuntime.BeamPanel = _beamPanel;

            _slabTypes = new SlabTypeStore(host.Logger);
            _slabTypes.StartListening();
            ComponentsRuntime.SlabTypes = _slabTypes;
            _slabPanel = new SlabQuickPanelHost(host.Commands);
            ComponentsRuntime.SlabPanel = _slabPanel;
            _partPanel = new SectionPartPanelHost(host.Commands);
            ComponentsRuntime.PartPanel = _partPanel;
            _watcher = new ComponentSelectionWatcher();
            _grips = ComponentGripOverrule.Create(); // tay nắm + STRETCH của dầm, sàn (AGENTS mục 37)
            _scheduleWatcher = new ComponentScheduleWatcher(); // R3d: lanh tô theo cửa → bảng thống kê khớp sau lệnh tường / cửa

            // ADR-0011 I5: cột / dầm / sàn là block có tên + thuộc tính → sửa bằng lệnh AutoCAD thì đồng bộ; bộ áp file đối tác.
            EditSync.Register(ComponentCommandNames.SyncAuto, (tr, db, scope) => ComponentEditSync.NeedsSync(tr, db, scope),
                (message, ex) => ComponentsRuntime.Logger?.Error(message, ex));

            EditSync.AfterBlockEdit(ComponentEditSync.Handles); // sửa cột, sàn bằng BEDIT / REFEDIT → nhận hình mới ngay khi đóng khối

            // 24/12: dầm, sàn, cột, tường vẽ rời trên mặt cắt / mặt đứng — polyline thường, sửa bằng lệnh AutoCAD thì nhận lại (spec docs/specs/ui/draw-any-view.md).
            EditSync.TrackCurves(SectionEntities.CarrierApp, restorable: true);
            EditSync.TrackCurves(SectionEntities.FollowerApp);
            EditSync.Register(ComponentCommandNames.PartSyncAuto, SectionSync.Needed, (message, ex) => ComponentsRuntime.Logger?.Error(message, ex));
            host.RegisterService<ISectionDrawer>(new SectionDrawer());
            PartnerAppliers.Register(new ComponentPartnerApplier(BimKinds.Column));
            TPArch.Cad.AutoCAD.LevelScaleFollowers.Register(new ComponentLevelScaleFollower()); // B6c2: tỷ lệ tầng đổi → hatch cột / nét đứt dầm / chữ sàn
            PartnerAppliers.Register(new ComponentPartnerApplier(BimKinds.Beam));
            PartnerAppliers.Register(new ComponentPartnerApplier(BimKinds.Slab));
            ToolTables.Register(new ComponentTableSource()); // I7d: bảng thống kê cấu kiện là AutoCAD Table
            TPArch.Cad.AutoCAD.Grids.GridFollowers.Register(new ComponentGridFollower()); // G6: cột / dầm đã gắn lưới đi theo lưới
            WallCutters.Register(new ColumnCutterSource()); // 07/11: tường dừng ở mặt cột
            host.RegisterService<TPArch.Core.Abstractions.IBeamBuilder>(new BeamBuilderService()); // 24/11: triển khai phòng — tầng chưa có dầm → dầm theo trục lưới

            // Nút cột / dầm / sàn / kiểu / lanh tô / thống kê: tab ghép Vẽ / Thống kê (V2 06/12, bảng Core CommandPlacements).

            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Đặt cột", ComponentCommandNames.ColumnPlace, "Rê cột hút giao trục → bấm đặt; X xoay 90°, T quét khung"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Cột theo lưới", ComponentCommandNames.ColumnGrid, "Quét khung → cột tại mọi giao trục trong khung"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Kiểu cột", ComponentCommandNames.ColumnTypes, "Bảng kiểu cột C220, C220x300, D300… — sửa kiểu là mọi cột cùng kiểu đổi theo"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Vẽ dầm", ComponentCommandNames.BeamDraw, "Bấm điểm đầu → các điểm kế (hút giao trục / tâm cột), mỗi đoạn một dầm; L lệch tim"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Dầm theo lưới", ComponentCommandNames.BeamGrid, "Quét khung → dầm trên mọi nhịp trục trong khung, tự trim giao"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Kiểu dầm", ComponentCommandNames.BeamTypes, "Bảng kiểu dầm DM200x400… — sửa kiểu là mọi dầm cùng kiểu đổi theo"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Tạo sàn", ComponentCommandNames.SlabPick, "Bấm vào trong vùng tường kín → sàn theo tim tường / trục dầm; P chọn polyline kín"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Kiểu sàn", ComponentCommandNames.SlabTypes, "Bảng kiểu sàn S100, S120, S150… — sửa kiểu là mọi sàn cùng kiểu đổi theo"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Thống kê cấu kiện", ComponentCommandNames.Schedule, "Bảng CAD cột / dầm / sàn / lanh tô: SL, kích thước, dài–DT, bê tông, ván khuôn — tự cập nhật"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cấu kiện", "Lanh tô", ComponentCommandNames.LintelSettings, "Thiết lập lanh tô theo cửa: cao, gối, bê tông"));
        }

        public void Terminate()
        {
            EditSync.Unregister(ComponentCommandNames.SyncAuto);
            EditSync.StopAfterBlockEdit(ComponentEditSync.Handles);
            EditSync.Unregister(ComponentCommandNames.PartSyncAuto);
            _partPanel?.Dispose();
            _partPanel = null;
            ComponentsRuntime.PartPanel = null;
            _scheduleWatcher?.Dispose();
            _scheduleWatcher = null;
            _slabPanel?.Dispose();
            _slabPanel = null;
            ComponentsRuntime.SlabPanel = null;
            _slabTypes?.Dispose();
            _slabTypes = null;
            ComponentsRuntime.SlabTypes = null;
            _beamPanel?.Dispose();
            _beamPanel = null;
            ComponentsRuntime.BeamPanel = null;
            _beamTypes?.Dispose();
            _beamTypes = null;
            ComponentsRuntime.BeamTypes = null;
            _watcher?.Dispose();
            _watcher = null;
            _grips?.Remove();
            _grips = null;
            _columnPanel?.Dispose();
            _columnPanel = null;
            ComponentsRuntime.ColumnPanel = null;
            _columnTypes?.Dispose();
            _columnTypes = null;
            ComponentsRuntime.ColumnTypes = null;
        }
    }
}
