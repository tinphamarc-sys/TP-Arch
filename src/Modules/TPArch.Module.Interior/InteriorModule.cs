using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Abstractions;
using TPArch.Core.Interop;
using TPArch.Module.Interior.Services;
using TPArch.Module.Interior.ViewModels;
using TPArch.Module.Interior.Views;

namespace TPArch.Module.Interior
{
    /// <summary>
    /// Module Nội thất (R4, ADR-0007): phòng (R4a) — bấm trong vùng tường, tag tên / số / diện tích / cos, hoàn thiện, cập nhật theo tường,
    /// bảng thống kê phòng. Đồ nội thất (R4b): thư viện dựng sẵn + block cá nhân, đặt áp tường, bảng thống kê đồ. Order = 14: sau Cài đặt, Công trình, Tường, Cấu kiện.
    /// </summary>
    public sealed class InteriorModule : ITpaModule
    {
        private RoomQuickPanelHost? _panel;
        private FurnitureQuickPanelHost? _furniturePanel;
        private FurnitureGripOverrule? _furnitureGrips;
        private MoldingPanelHost? _moldingPanel;
        private MoldingPanelHost? _skirtingPanel;
        private MoldingPicker? _moldingPicker;
        private MoldingGripOverrule? _moldingGrips;
        private RoomWatchers? _watchers;
        private SkirtingDoorWatcher? _skirtingDoors;

        public string Id => "interior";

        public string DisplayName => "Nội thất";

        public int Order => 14;

        public void Initialize(ITpaHost host)
        {
            InteriorRuntime.Logger = host.Logger;
            InteriorRuntime.Host = host;
            InteriorRuntime.Settings = host.GetService<ISettingsService>();
            InteriorRuntime.Project = host.GetService<IProjectService>();
            if (TPArch.UI.QuickPanel.QuickPanelWindow.ReturnFocus is null)
            {
                TPArch.UI.QuickPanel.QuickPanelWindow.ReturnFocus = Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView;
            }

            TPArch.UI.QuickPanel.DimInputBox.ShowModal = window => Autodesk.AutoCAD.ApplicationServices.Application.ShowModalWindow(
                Autodesk.AutoCAD.ApplicationServices.Application.MainWindow.Handle, window, false); // ô gõ số trên dim tạm: AutoCAD không nhớ chỗ của hộp

            host.AddPaletteSection(new PaletteSectionRegistration(PaletteTabIds.Interior, "interior.rooms.furniture", string.Empty, 11, () => FurnitureStrip.Create(host.Commands)));
            _panel = new RoomQuickPanelHost(host.Commands);
            InteriorRuntime.Panel = _panel;
            _furniturePanel = new FurnitureQuickPanelHost(host.Commands);
            InteriorRuntime.FurniturePanel = _furniturePanel;
            _moldingPanel = new MoldingPanelHost(host.Commands, MoldingTool.Ceiling);
            InteriorRuntime.MoldingPanel = _moldingPanel;
            _skirtingPanel = new MoldingPanelHost(host.Commands, MoldingTool.Floor); // len chân tường (21/12): cùng panel, chỗ = sàn
            InteriorRuntime.SkirtingPanel = _skirtingPanel;
            InteriorRuntime.FurnitureDims = new FurnitureDimsHost(host.Commands);
            InteriorRuntime.BlockPicture = FurnitureLibrary.BlockPicture;
            FurnitureDisk.Reader = FurnitureModelDwg.Read;
            FurnitureDisk.Writer = FurnitureModelDwg.Write;
            _furnitureGrips = FurnitureGripOverrule.Create();
            _moldingPicker = new MoldingPicker(); // trước RoomWatchers: bảng nhỏ hiện khi vùng chọn đã đủ cả dải
            _moldingGrips = MoldingGripOverrule.Create(_moldingPicker);
            _watchers = new RoomWatchers();
            _skirtingDoors = new SkirtingDoorWatcher(); // len đi theo cửa đi (24/12)

            // ADR-0011 I6: tag phòng / đồ nội thất là block có tên + thuộc tính → sửa bằng lệnh AutoCAD thì đồng bộ; bộ áp file đối tác.
            EditSync.Register(InteriorCommandNames.SyncAuto, (tr, db, scope) => InteriorEditSync.NeedsSync(tr, db, scope),
                (message, ex) => InteriorRuntime.Logger?.Error(message, ex));
            // Tường vừa đổi (tool hay lệnh AutoCAD) → phòng cạnh đó tính lại; chạy sau cùng, khi mọi lệnh đồng bộ đã xong.
            EditSync.RegisterLast(InteriorCommandNames.RoomWallsAuto, db => RoomWallFollower.Notes(db).Any, RoomWallFollower.Needed, (message, ex) => InteriorRuntime.Logger?.Error(message, ex));
            EditSync.DeferDuringBlockEdit(InteriorCommandNames.RoomWallsAuto);
            PartnerAppliers.Register(new InteriorPartnerApplier(BimKinds.Room));
            TPArch.Cad.AutoCAD.LevelScaleFollowers.Register(new RoomLevelScaleFollower()); // B6c2: tỷ lệ tầng đổi → tag phòng của tầng
            PartnerAppliers.Register(new InteriorPartnerApplier(BimKinds.Furniture));
            ToolTables.Register(new RoomTableSource()); // I7d: bảng thống kê phòng / nội thất là AutoCAD Table
            ToolTables.Register(new FurnitureTableSource());
            ToolTables.Register(new MoldingTableSource()); // CT4: bảng thống kê chỉ trần
            Adopters.Register(new FurnitureAdopter()); // I8b: nhận nuôi block đồ nội thất thư viện
            // Chỉ trần (20/12): polyline thường mang dữ liệu — sửa mép bằng lệnh AutoCAD → số liệu theo hình, nét gân nắn theo; sửa riêng một gân → gân đó là của người dùng (26/12).
            EditSync.TrackCurves(TPArch.Cad.AutoCAD.Interior.MoldingEntities.CarrierApp, restorable: true);
            EditSync.TrackCurves(TPArch.Cad.AutoCAD.Interior.MoldingEntities.PartApp, restorable: true);
            EditSync.Register(InteriorCommandNames.MoldingSyncAuto, (tr, db, scope) => scope != null && MoldingEditSync.NeedsSync(tr, db, scope),
                (message, ex) => InteriorRuntime.Logger?.Error(message, ex));
            host.RegisterService<IRoomBuilder>(new RoomBuilderService()); // TK3: bảng Triển khai phòng (module Công trình) tạo / ghi phòng

            // Nút phòng / đồ / thống kê: tab ghép Vẽ / Thống kê (V2 06/12, bảng Core CommandPlacements); thư mục thư viện đồ: mini panel đồ.

            host.AddRibbonButton(new RibbonButtonRegistration(
                "Nội thất", "Đặt phòng", InteriorCommandNames.RoomPlace, "Bấm vào trong phòng → tag tên / số / diện tích (thông thủy theo mặt trong tường)"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Nội thất", "Phòng từ polyline", InteriorCommandNames.RoomFromPolyline, "Chọn polyline kín (mặt trong tường) → phòng có biên cố định"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Nội thất", "Thống kê phòng", InteriorCommandNames.RoomSchedule, "Bảng CAD phòng: số, tên, DT, chu vi, hoàn thiện, cos — tự cập nhật"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Nội thất", "Cập nhật phòng", InteriorCommandNames.RoomUpdate, "Tính lại biên / diện tích mọi phòng theo tường hiện tại"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Nội thất", "Đặt đồ", InteriorCommandNames.FurniturePlace, "Đồ dính con trỏ: gần tường tự áp sát, chỗ trống đặt tự do; R xoay, F lật, Tab gõ số, 1–5 đổi món, S lấy mẫu"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Nội thất", "Thống kê đồ", InteriorCommandNames.FurnitureSchedule, "Bảng CAD đồ nội thất: tên, kích thước, SL, phòng — tự cập nhật"));
        }

        public void Terminate()
        {
            EditSync.Unregister(InteriorCommandNames.SyncAuto);
            EditSync.Unregister(InteriorCommandNames.MoldingSyncAuto);
            EditSync.UnregisterLast(InteriorCommandNames.RoomWallsAuto);
            _moldingGrips?.Remove();
            _moldingGrips = null;
            _moldingPicker?.Dispose();
            _moldingPicker = null;
            _watchers?.Dispose();
            _watchers = null;
            _skirtingDoors?.Dispose();
            _skirtingDoors = null;
            _furnitureGrips?.Remove();
            _furnitureGrips = null;
            InteriorRuntime.FurnitureDims?.Dispose();
            InteriorRuntime.FurnitureDims = null;
            _panel?.Dispose();
            _panel = null;
            InteriorRuntime.Panel = null;
            _furniturePanel?.Dispose();
            _furniturePanel = null;
            InteriorRuntime.FurniturePanel = null;
            _moldingPanel?.Dispose();
            _moldingPanel = null;
            InteriorRuntime.MoldingPanel = null;
            _skirtingPanel?.Dispose();
            _skirtingPanel = null;
            InteriorRuntime.SkirtingPanel = null;
        }
    }
}
