using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Abstractions;
using TPArch.Core.Shortcuts;
using TPArch.Module.Walls.Services;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls
{
    /// <summary>
    /// Điểm vào module Shop Tường. Host tự tìm lớp này (cài đặt ITpaModule) trong TPArch.Module.Walls.dll.
    /// Chỉ đăng ký giao diện + dịch vụ ở đây; logic nằm trong Core / Services, lệnh nằm trong Commands.
    /// </summary>
    public sealed class WallsModule : ITpaModule
    {
        private bool _listening;
        private WallSelectionWatcher? _selectionWatcher;
        private WallTypeStore? _types;
        private WallQuickPanelHost? _panel;
        private DoorTypeStore? _doorTypes;
        private DoorQuickPanelHost? _doorPanel;
        private SeenPanelHost? _seenPanel;
        private WallGripOverrule? _grips;
        private TempDimInput? _dimInput;
        private WallScheduleWatcher? _scheduleWatcher;
        private OpeningSyncWatcher? _syncWatcher;

        public string Id => "walls";

        public string DisplayName => "Tường";

        /// <summary>Sau module Cài đặt (Order = 1) để lấy được ISettingsService.</summary>
        public int Order => 10;

        public void Initialize(ITpaHost host)
        {
            WallsRuntime.Logger = host.Logger;
            WallsRuntime.Host = host;
            ISettingsService? settings = host.GetService<ISettingsService>();
            if (settings is null)
            {
                host.Logger.Warn("Không có module Cài đặt — tường dùng cài đặt mặc định trong code.");
            }
            else
            {
                // Cao độ theo "tầng đang vẽ" của khung công trình (module Công trình, ADR-0006) nếu có.
                IProjectService? project = host.GetService<IProjectService>();
                WallsRuntime.Settings = project is null ? settings : new LevelAwareSettings(settings, project);
                if (project is null)
                {
                    host.Logger.Warn("Không có module Công trình — cao độ tường lấy theo tab Cài đặt.");
                }
            }

            // Mini panel tường (R2b): bảng nhỏ cạnh con trỏ khi vẽ / bấm chọn tường. Chọn xong một ô → phím trở lại bản vẽ.
            TPArch.UI.QuickPanel.QuickPanelWindow.ReturnFocus = Autodesk.AutoCAD.Internal.Utils.SetFocusToDwgView;
            _panel = new WallQuickPanelHost(host.Commands);
            WallsRuntime.Panel = _panel;
            _doorPanel = new DoorQuickPanelHost(host.Commands);
            WallsRuntime.DoorPanel = _doorPanel;
            _seenPanel = new SeenPanelHost(host.Commands);
            WallsRuntime.SeenPanel = _seenPanel;

            // Kiểu tường của bản vẽ (R2a): NOD TPA_WALLTYPES, chưa lưu → bộ mặc định.
            _types = new WallTypeStore(WallsRuntime.Settings, host.Logger);
            _types.StartListening();
            WallsRuntime.Types = _types;

            // Hai tab dùng chung một ViewModel (ADR-0007): Tường, Cửa.
            ShopWallViewModel? shared = null;
            WallTypeStore types = _types;

            // Kiểu cửa (R2c): NOD TPA_DOORTYPES, chưa lưu → D1, D2, DT, S1, L1.
            _doorTypes = new DoorTypeStore(WallsRuntime.Settings, host.Logger);
            _doorTypes.StartListening();
            WallsRuntime.DoorTypes = _doorTypes;
            DoorTypeStore doorTypes = _doorTypes;
            ShopWallViewModel Shared()
            {
                if (shared is null)
                {
                    shared = new ShopWallViewModel(WallsRuntime.Settings, host.Commands, WallsRuntime.Session, types, doorTypes);
                    ShopWallViewModel created = shared;
                    ApplyKeyHints(created);
                    ToolShortcuts.Changed += (sender, args) => ApplyKeyHints(created);
                }

                return shared;
            }
            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Walls, "Tường", "Kiểu tường; vẽ, áp lên lưới, sửa, trim giao.",
                PaletteStage.Model, 30, () => new WallsPaletteView(Shared())));
            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Schedules, "Thống kê", "Bảng thống kê tường theo kiểu.",
                PaletteStage.Drawings, 90, () => new SchedulesView(Shared())));
            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Doors, "Cửa", "Chèn, sửa, lật cửa kiểu Revit; thư viện cửa.",
                PaletteStage.Model, 40, () => new DoorsView(Shared())));

            host.AddRibbonButton(new RibbonButtonRegistration("Tường", "Vẽ tường", WallCommandNames.Draw, "Vẽ tường theo điểm"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Tường", "Kiểu tường", WallCommandNames.Types, "Bảng kiểu tường T110, T220…: bề dày, vật liệu, trát — sửa kiểu là mọi tường cùng kiểu đổi theo"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Tường", "Line/pline → Tường", WallCommandNames.FromCurve, "Chuyển line / polyline có sẵn thành tường"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Tường", "Tường bao phòng", WallCommandNames.Around, "Chọn polyline kín mặt trong phòng → tường kiểu đang chọn đặt phía ngoài, tự nối góc"));
            host.AddRibbonButton(new RibbonButtonRegistration("Tường", "Chọn tường sửa", WallCommandNames.Edit, "Chọn tường → bảng nhỏ để sửa (áp ngay)"));
            host.AddRibbonButton(new RibbonButtonRegistration("Tường", "Xóa tường", WallCommandNames.Delete));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cửa", "Chèn cửa", WallCommandNames.OpeningAdd, "Chọn kiểu trên bảng nhỏ → rê lên tường (kích thước tạm tới nách, Space lật) → bấm để đặt"));
            host.AddRibbonButton(new RibbonButtonRegistration("Cửa", "Sửa cửa", WallCommandNames.OpeningEdit, "Bấm lên cửa → rê để dời, Space / mũi tên lật, T thông số, Enter giữ vị trí"));
            host.AddRibbonButton(new RibbonButtonRegistration("Cửa", "Lật cửa", WallCommandNames.OpeningFlip, "Bấm lên cửa để lật bản lề / hướng mở"));
            host.AddRibbonButton(new RibbonButtonRegistration("Cửa", "Xóa cửa", WallCommandNames.OpeningDelete));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Tường", "Áp tường", WallCommandNames.AssignToPlan, "Chọn nét tim / lưới trục → tường đặt giữa tim, chia đoạn tại giao điểm"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Tường", "Thống kê tường", WallCommandNames.Schedule, "Bảng thống kê tường theo kiểu: số lượng, dài, xây, trát — tự cập nhật"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Tường", "Trim giao", WallCommandNames.Trim, "Nối chỗ giao tường L / T / X — mép liền, không chồng hatch"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cửa", "Kiểu cửa", WallCommandNames.DoorTypes, "Bảng kiểu cửa D1, S1…: loại, B × H, model — sửa kiểu là mọi cửa cùng kiểu đổi theo"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cửa", "Thư viện cửa", WallCommandNames.DoorLibrary, "Model cửa của riêng bạn: tạo / sửa / lưu / nhập / xuất, block tự vẽ"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cửa", "Thay cửa", WallCommandNames.OpeningReplace, "Thay cửa đã đặt bằng model trong thư viện"));

            // Đổi sang bản vẽ khác → bỏ trạng thái "đang sửa" (tường đang sửa thuộc bản vẽ cũ).
            AcApp.DocumentManager.DocumentActivated += OnDocumentActivated;
            _listening = true;

            // Grip kiểu Revit (R2e): kéo đầu / góc tường, trượt cửa.
            _grips = new WallGripOverrule();
            _grips.Register();

            // Dim tạm kiểu Revit (R2f): bấm số dim / Tab → gõ khoảng cách.
            _dimInput = new TempDimInput();

            // Bấm chọn tường khi không có lệnh → thông số nạp lên tab (spec wall-edit.md).
            _selectionWatcher = new WallSelectionWatcher(WallsRuntime.Session);

            // R6a: lệnh cửa / kiểu cửa / lanh tô → bảng thống kê tường + cửa khớp.
            _scheduleWatcher = new WallScheduleWatcher();

            // ADR-0011 I3: cửa là block riêng → sửa bằng lệnh AutoCAD thì đồng bộ vào tường; bộ áp file đối tác cho cửa.
            _syncWatcher = new OpeningSyncWatcher();
            PartnerAppliers.Register(new DoorPartnerApplier());
            TPArch.Cad.AutoCAD.LevelScaleFollowers.Register(new WallLevelScaleFollower()); // B6c2: tỷ lệ tầng đổi → hatch tường của tầng vẽ lại
            PartnerAppliers.Register(new WallPartnerApplier()); // I4: tường là block có tên + thuộc tính; W4b: + dòng tường từ vùng gộp bị sửa
            PartnerAppliers.Register(new WallRegionPartnerApplier()); // W4b: dòng "Vùng tường" chưa hiểu / bị xóa / bị chép
            PartnerChangeSources.Register(new WallRegionPartnerSource()); // W4b: quét vùng gộp bị sửa (không có vân tay)
            ToolTables.Register(new WallTableSource()); // I7d: bảng thống kê tường / cửa là AutoCAD Table
            Adopters.Register(new DoorAdopter()); // I8b: nhận nuôi block cửa thư viện / nét tim tường
            Adopters.Register(new WallLineAdopter());
            host.RegisterService<IWallBuilder>(new Commands.WallBuilderService()); // TK3: bảng Triển khai phòng dựng tường bao / sửa cửa
            host.RegisterService<IDoorLibraryService>(new DoorLibraryService(WallsRuntime.Library)); // mẫu cửa 3 mặt: Lưu / chọn thư viện trên mini panel cửa (30/11)
            TPArch.Cad.AutoCAD.Walls.WallModelEditors.Register(WallModelEditor.Apply); // 02/12: ghi sửa cửa từ file tổng vào file xref
            TPArch.Cad.AutoCAD.Interop.DoorSampleWriters.Register(OpeningSampleWriter.Write); // DV4: block cửa sửa bằng BEDIT → mẫu mới cho cửa tool vẽ
            host.RegisterService<ITempDimEditor>(new TempDimEditorService()); // 29/11: dim ảo + Tab dùng chung (nét trần mặt bằng triển khai)
            TPArch.Cad.AutoCAD.Grids.GridFollowers.Register(new Commands.WallGridFollower()); // G6: tường đã gắn nhịp đi theo lưới
            TPArch.Cad.AutoCAD.Interop.WallCutters.Register(new WallColumnRefresher()); // 07/11: cột đặt / dời / xóa → tường chạm cột vẽ lại (dừng ở mặt cột)
        }

        public void Terminate()
        {
            _selectionWatcher?.Dispose();
            _selectionWatcher = null;
            _scheduleWatcher?.Dispose();
            _scheduleWatcher = null;
            _syncWatcher?.Dispose();
            _syncWatcher = null;
            _grips?.Unregister();
            _grips = null;
            _dimInput?.Dispose();
            _dimInput = null;
            TempDimDisplay.Clear();
            _types?.Dispose();
            _types = null;
            _panel?.Dispose();
            _panel = null;
            WallsRuntime.Panel = null;
            _doorTypes?.Dispose();
            _doorTypes = null;
            _doorPanel?.Dispose();
            _doorPanel = null;
            _seenPanel?.Dispose();
            _seenPanel = null;
            WallsRuntime.SeenPanel = null;
            WallsRuntime.DoorPanel = null;

            if (!_listening)
            {
                return;
            }

            try
            {
                AcApp.DocumentManager.DocumentActivated -= OnDocumentActivated;
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng: bỏ qua.
            }

            _listening = false;
        }

        private static void OnDocumentActivated(object sender, DocumentCollectionEventArgs e)
        {
            if (WallsRuntime.Session.IsEditing && !ReferenceEquals(WallsRuntime.Session.Owner, e.Document))
            {
                WallsRuntime.Session.EndEdit();
                WallsRuntime.Panel?.Hide();
            }

            if (WallsRuntime.Session.IsEditingOpening && !ReferenceEquals(WallsRuntime.Session.OpeningOwner, e.Document))
            {
                WallsRuntime.Session.EndOpeningEdit();
                WallsRuntime.DoorPanel?.Hide();
            }
        }
    
        /// <summary>Dòng phím trong lúc vẽ trên tab Tường / Cửa — theo bảng Phím tắt (Space luôn = xong).</summary>
        private static void ApplyKeyHints(ShopWallViewModel vm)
        {
            vm.Tips = WallCommandTips.Build();
            vm.DrawKeys = new[]
            {
                new KeyHintItem(ToolShortcuts.KeyName(ToolActions.Distance), "khoảng cách"),
                new KeyHintItem(ToolShortcuts.KeyName(ToolActions.Cycle), "đường vẽ"),
                new KeyHintItem("Space", "xong"),
            };
            vm.DoorKeys = new[]
            {
                new KeyHintItem(ToolShortcuts.KeyName(ToolActions.Flip), "lật"),
                new KeyHintItem(ToolShortcuts.KeyName(ToolActions.Swing), "vào / ra"),
                new KeyHintItem(ToolShortcuts.KeyName(ToolActions.Distance), "khoảng cách"),
                new KeyHintItem(ToolShortcuts.KeyName(ToolActions.Center), "hút giữa"),
                new KeyHintItem("Space", "xong"),
            };
        }
    }
}
