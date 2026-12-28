using System.Linq;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Abstractions;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;

namespace TPArch.Module.Project
{
    /// <summary>
    /// Module Công trình (ADR-0006): khung xương của cả công trình — tầng / cao độ, lưới trục chung, (sắp có) khung nhìn.
    /// Order = 2: sau Cài đặt (cần ISettingsService để tạo khung tạm cho bản vẽ cũ), trước mọi module vẽ (Tường dùng IProjectService).
    /// Đăng ký 4 tab trên thanh icon (ADR-0007): Dự án, Trục &amp; Cos, Khung nhìn, Chú thích.
    /// </summary>
    public sealed class ProjectModule : ITpaModule
    {
        private ProjectService? _service;
        private PlanSelectionWatcher? _planWatcher;
        private RoomDeployWatcher? _deployWatcher;
        private GroupBlockEditService? _groupEdit;
        private GridSelectionWatcher? _gridWatcher;
        private DimRegionWatcher? _dimWatcher;
        private GridGripOverrule? _gridGrips;
        private LevelGripOverrule? _levelGrips;
        private ViewGripOverrule? _viewGrips;
        private LevelViewFollower? _levelFollower;
        private ProjectShareWatcher? _shareWatcher;

        public string Id => "project";

        public string DisplayName => "Công trình";

        public int Order => 2;

        public void Initialize(ITpaHost host)
        {
            ISettingsService? settings = host.GetService<ISettingsService>();
            if (settings is null)
            {
                host.Logger.Warn("Không có module Cài đặt — tab Công trình không nạp.");
                return;
            }

            TPArch.UI.QuickPanel.DoorBuildEditor.LoadBuiltIn(host.PluginDirectory);
            var service = new ProjectService(settings, host.Logger);
            service.StartListening();
            _service = service;

            ProjectRuntime.Service = service;
            ProjectRuntime.Settings = settings;
            ProjectRuntime.Logger = host.Logger;
            ProjectRuntime.Host = host;
            host.RegisterService<IProjectService>(service);

            // Bộ áp thay đổi của đối tác cho tag (module Đối tác gọi — ADR-0011, I2).
            PartnerAppliers.Register(new TagPartnerApplier());

            // ADR-0011 I7: ký hiệu cos / tên bản vẽ là block có thuộc tính → sửa bằng lệnh AutoCAD thì đồng bộ; bộ áp file đối tác.
            PartnerAppliers.Register(new SymbolPartnerApplier(BimKinds.LevelMark));
            PartnerAppliers.Register(new SymbolPartnerApplier(BimKinds.PlanTitle));
            foreach (string kind in new[] { BimKinds.SectionCut, BimKinds.Section, BimKinds.Callout, BimKinds.Detail })
            {
                PartnerAppliers.Register(new ViewFramePartnerApplier(kind)); // I7b: đường cắt, khung mặt cắt, vùng trích, trích đoạn
            }

            PartnerAppliers.Register(new GridPartnerApplier()); // I7c: chỗ đặt lưới (block neo)
            PartnerAppliers.Register(new GridAxisPartnerApplier()); // I9 (ADR-0012): mỗi trục một block
            PartnerAppliers.Register(new GridAxisPartnerApplier(BimKinds.GridBubble)); // ADR-0020: mỗi bóng trục một block (sửa chữ = đổi tên trục)

            EditSync.Register(ProjectCommandNames.SymbolSyncAuto, (tr, db, scope) => SymbolEditSync.NeedsSync(tr, db, scope),
                (message, ex) => ProjectRuntime.Logger?.Error(message, ex));

            // Khối Tường / Vật dụng đang đóng bị dời, xoay cả khối: nội dung về đúng chỗ trước, rồi tường, cột, phòng, đồ mới đọc.
            EditSync.RegisterFirst(ProjectCommandNames.GroupMoveAuto, GroupBlockMoveSync.NeedsSync, (message, ex) => ProjectRuntime.Logger?.Error(message, ex));

            // Nét trục (27/11), đường gãy OOPS đưa lại → trục về lại lưới, bóng của nó về theo; đường gãy lại là của trục.
            EditSync.TrackCurves(GridAxisCarrier.App, restorable: true);
            EditSync.TrackCurves(GridAxisCarrier.LeaderApp, restorable: true);

            // Trục cos (06/12, spec free-drawing V4-4b): grip / MOVE / STRETCH / COPY / ERASE / OOPS nét → đầu thẳng hàng + ký hiệu đi theo.
            EditSync.TrackCurves(LevelAxes.CarrierApp, restorable: true);
            EditSync.Register(ProjectCommandNames.LevelAxisSyncAuto, (tr, db, scope) => LevelAxisSync.NeedsSync(tr, db, scope),
                (message, ex) => ProjectRuntime.Logger?.Error(message, ex));

            // Đường cắt, vùng trích là tay cầm của hình (AGENTS mục 32): dời, xoay, lật, chép, gõ chữ → hình vẽ lại ngay, sau khi tường, cửa, cấu kiện đã xong phần của chúng.
            EditSync.Register(ProjectCommandNames.ViewFollowAuto, ViewFrameSync.Note, (message, ex) => ProjectRuntime.Logger?.Error(message, ex));
            EditSync.RegisterLast(ProjectCommandNames.ViewFollowAuto, db => ViewFrameSync.Notes(db).Any, ViewFrameSync.Needed, (message, ex) => ProjectRuntime.Logger?.Error(message, ex));
            EditSync.DeferDuringBlockEdit(ProjectCommandNames.ViewFollowAuto);
            EditSync.AfterBlockEdit(ViewFrameSync.Reshaped); // sửa nét đường cắt, khung vùng trích trong khối → nhận ngay khi đóng khối

            // Bấm chọn khung tên mặt bằng → tầng đang vẽ đổi theo (P2c-3).
            _planWatcher = new PlanSelectionWatcher(service);

            // Triển khai phòng TK6: bấm nét của bộ → cấu kiện gốc; sửa mô hình → bộ tự vẽ lại.
            _deployWatcher = new RoomDeployWatcher(service);

            // Tầng đang vẽ tự theo khung mặt bằng đang xem (27/10, spec working-level.md). Ô tầng đầu palette + thanh trạng thái BỎ ở V2 (06/12, spec free-drawing
            // câu 4 "gán tầng khi cần"); lệnh lên / xuống tầng (LT / XT) bỏ ở V4.
            _levelFollower = new LevelViewFollower(service);

            // Bộ dữ liệu chung file tổng + xref (spec project-share): so bộ lúc rảnh. Nút Bộ dữ liệu dự án + Ghi xref trên THANH ICON DỌC dưới Đối tác (người dùng 15/12 —
            // trước là icon đầu palette / nút Ghi xref của khối Chuẩn hóa tab Vẽ); Ghi xref sáng cam khi có cửa chờ ghi.
            _shareWatcher = new ProjectShareWatcher();
            host.AddRailItem(() => new ShareChip(new ShareChipViewModel(host.Commands)));
            host.AddRailItem(() => new XrefRailButton(new XrefRailViewModel(host.Commands)));

            // Block tầng (ADR-0022, B3): thanh "Đang sửa · Lưu" ở đầu palette, gợi ý mở khi chọn block tầng, lệnh vẽ của module khác tự mở tầng đang vẽ.
            var groupEdit = new GroupBlockEditService(service);
            _groupEdit = groupEdit;
            ProjectRuntime.GroupEdit = groupEdit;
            host.RegisterService<IGroupBlockEditor>(groupEdit);
            host.AddPaletteHeaderItem(() => new GroupEditBar(new GroupEditBarViewModel(
                () => GroupEditBarViewModel.Describe(groupEdit.Editing().Select(e => e.Location)), handler => groupEdit.Changed += handler, host.Commands)));

            // V7: thanh "Đang chuẩn hóa · Xong · Hủy" ở đầu palette khi có tab xref đang mở để chuẩn hóa (đổi tab bản vẽ cũng đọc lại — tab xref có thể bị đóng tay).
            // V7c: block đối tác mở tại chỗ — trạng thái nằm trong bản vẽ → đọc lại cả sau U / REDO / đổi bản vẽ (groupEdit.Changed).
            host.AddPaletteHeaderItem(() => new NormalizeBar(new NormalizeBarViewModel(Commands.ProjectCommands.NormalizeSessionName,
                () => Commands.ProjectCommands.NormalizeBlockSession().Length > 0, handler =>
            {
                NormalizeUiState.Changed += handler;
                service.Changed += handler;
                groupEdit.Changed += handler;
            }, host.Commands)));

            // G3: bấm chọn lưới → mini panel trục; grip thân / đầu trục.
            ProjectRuntime.AxisPanel = new GridAxisPanelHost(host.Commands);
            ProjectRuntime.MarkupPanel = new DeployMarkupPanelHost(host.Commands);
            ProjectRuntime.SettingsPanel = new DeploySettingsPanelHost(host.Commands);
            ProjectRuntime.NotePanel = new DeployNotePanelHost(host.Commands);
            ProjectRuntime.LevelPanel = new DeployLevelPanelHost(host.Commands);
            ProjectRuntime.LevelAxisPanel = new LevelAxisPanelHost(host.Commands);
            ProjectRuntime.LintelPanel = new DeployLintelPanelHost(host.Commands);
            ProjectRuntime.PartnerOpeningPanel = new PartnerOpeningPanelHost(host.Commands);
            ProjectRuntime.DoorTagPanel = new DoorTagPanelHost(host.Commands);
            ProjectRuntime.ViewPanel = new ViewPanelHost(host.Commands);
            ProjectRuntime.PartPanel = new DeployPartPanelHost(host.Commands);
            ProjectRuntime.DimPanel = new DimRegionPanelHost(host.Commands); // V8a: bấm dim của bộ dim quét chọn → mini panel Bộ dim
            _dimWatcher = new DimRegionWatcher();
            _gridWatcher = new GridSelectionWatcher();
            _gridGrips = new GridGripOverrule();
            _gridGrips.Register();
            _levelGrips = new LevelGripOverrule(); // điểm kéo đầu trục cos ở mép ngoài ký hiệu (14/12)
            _levelGrips.Register();
            _viewGrips = new ViewGripOverrule(); // kéo đầu, chỗ gãy đường cắt; góc, cạnh vùng trích (AGENTS mục 32, 37)
            _viewGrips.Register();

            // Một ViewModel dùng chung (ADR-0007): tab Dự án, Trục & Cos + khối kịch bản của tab ghép Bản vẽ, khối ký hiệu cos của tab ghép Ghi chú.
            ProjectViewModel? shared = null;
            ProjectViewModel Shared() => shared ??= new ProjectViewModel(service, host.Commands, ProjectRuntime.MarkLibrary)
            {
                TagTiles = new TagTilesViewModel(ProjectRuntime.Settings, host.Commands),
            };
            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Project, "Dự án", "Thông tin dự án, khung tên, mẫu dự án",
                PaletteStage.Setup, 10, () => new ProjectInfoView(Shared())));
            host.AddPaletteTab(new PaletteTabRegistration(PaletteTabIds.Levels, "Trục & Cos", "Lưới trục, cao độ",
                PaletteStage.Setup, 20, () => new LevelsGridView(Shared())));

            // Tab ghép Bản vẽ, Ghi chú: nút từ bảng Core CommandPlacements; khối có danh sách góp ở đây (Order xen giữa các nhóm nút).
            DeployTabViewModel? deploy = null;
            DeployTabViewModel Deploy() => deploy ??= new DeployTabViewModel(FileRoomDeployPresetStore.Default, host.Commands, new RoomDeployFiles());
            host.AddPaletteSection(new PaletteSectionRegistration(PaletteTabIds.Deploy, "deploy.presets", "Mẫu phòng", 30,
                () => new DeployPresetsSection(Deploy())));
            host.AddPaletteSection(new PaletteSectionRegistration(PaletteTabIds.Deploy, "deploy.plans", "Mặt bằng", 0,
                () => new ScenarioSection(Shared()), isRow: true));
            host.AddPaletteSection(new PaletteSectionRegistration(PaletteTabIds.Notes, "deploy.symbols", "Ký hiệu cos", 10,
                () => new SymbolsSection(Shared()), startOpen: false));

            // Nút chỉ sáng khi có việc chờ (như nút cũ trên tab Triển khai).
            host.AddCommandState(new PaletteCommandState(ProjectCommandNames.CeilingApply, () => CeilingUiState.Pending,
                handler => CeilingUiState.Changed += handler));
            // Nút vẽ trần: nút đang ở chế độ vẽ sáng màu nhấn, rê chuột thấy "Đang vẽ …" (bấm lại = thôi) — như dòng chữ dưới nhóm Vẽ trần cũ.
            foreach ((string command, string mode) in new[]
            {
                (ProjectCommandNames.CeilingStep, "Giật cấp"),
                (ProjectCommandNames.CeilingCurtain, "Khe rèm"),
                (ProjectCommandNames.CeilingLed, "Khe LED"),
            })
            {
                string prefix = mode;
                host.AddCommandState(new PaletteCommandState(command, () => true, handler => CeilingUiState.Changed += handler,
                    () => CeilingUiState.Mode.StartsWith(prefix, System.StringComparison.Ordinal) ? "đang vẽ " + CeilingUiState.Mode + ", bấm lại để thôi" : string.Empty,
                    () => CeilingUiState.Mode.StartsWith(prefix, System.StringComparison.Ordinal)));
            }

            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Tầng & cao độ", ProjectCommandNames.LevelsForm,
                "Bảng thiết lập cos các tầng + hình xem trước giữa màn hình"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Vẽ lưới", ProjectCommandNames.GridQuick,
                "Khoảng trục dọc / ngang → bấm điểm gốc — mỗi lần vẽ là một lưới riêng"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Trục đơn", ProjectCommandNames.GridSingle,
                "Bấm điểm đầu → điểm cuối = một trục tự do; gần lưới thì vào lưới đó"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Vẽ cao độ", ProjectCommandNames.LevelAxis,
                "Cao tầng (hoặc Bảng cao độ / cao độ đã lưu) → bấm ±0.000 rồi đầu phải → mỗi tầng một nét + ký hiệu cos"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Cos đơn", ProjectCommandNames.LevelSingle,
                "Bấm điểm đầu → điểm cuối = một nét cos; gần trục cos có sẵn thì cos tự tính"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Quét cao độ", ProjectCommandNames.LevelScan,
                "Bấm nét để chọn layer (kể cả trong block / xref) → quét nét ngang → bấm nét ±0.000 → trục cos"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Ghi cos", ProjectCommandNames.LevelMark, "Ký hiệu cos gắn tầng — đổi cos tầng là chữ đổi theo"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Trích đoạn", ProjectCommandNames.Callout,
                "Kéo khung vùng trên mặt bằng → bản phóng to tỷ lệ lớn: nét cắt theo khung, lưới + dim trục, tên"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Mặt cắt", ProjectCommandNames.SectionView,
                "Đường cắt A-A trên mặt bằng → khung mặt cắt: tường / cột / dầm / sàn mọi tầng bị cắt + phía sau, vạch cos, trục, dim"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Mặt đứng", ProjectCommandNames.ElevationView,
                "Đường nhìn ngoài công trình → mặt đứng: hình chiếu tường, cửa, cột, dầm, sàn đã che khuất, đường mặt đất"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Dim", ProjectCommandNames.DimAuto,
                "Quét chọn tường, cửa, nét → dim 4 phía (chi tiết / trục / tổng), tự theo khi sửa"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Tag tường", ProjectCommandNames.TagWall,
                "Bấm vào mặt bằng → mã kiểu tường, mỗi mặt tường liền một tag phía trong nhà, tự vẽ lại khi ⟳"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Tag cửa", ProjectCommandNames.TagDoor,
                "Bấm vào mặt bằng → mã kiểu cửa phía không mở cánh, tự vẽ lại khi ⟳"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Dựng 3D", ProjectCommandNames.Model3dBuild,
                "Dựng / dựng lại mô hình 3D: tường (có lỗ cửa), cột, dầm, sàn của mọi tầng ghép theo lưới + cos"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Xem 3D", ProjectCommandNames.Model3dView,
                "Đổi góc nhìn: mặt bằng ↔ 3D ISO Tây Nam quanh mô hình"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Triển khai phòng", ProjectCommandNames.RoomDeploy,
                "Chọn tag phòng / polyline kín → bảng có xem trước: mặt bằng phòng + 4 mặt đứng nội thất (+ mặt bằng kịch bản, khung bản vẽ), ⟳ vẽ lại"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Giật cấp", ProjectCommandNames.CeilingStep, "Vẽ vùng giật cấp bằng PLINE trên mặt bằng phòng"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Khe rèm", ProjectCommandNames.CeilingCurtain, "Vẽ khung khe rèm bằng PLINE"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Khe LED", ProjectCommandNames.CeilingLed, "Vẽ khe LED: từ mép gờ tới tường"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Cập nhật trần", ProjectCommandNames.CeilingApply, "Đưa nét trần vừa vẽ vào mặt cắt"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Đóng block tầng", ProjectCommandNames.GroupPack,
                "Bấm vào mặt bằng → tường / trục / vật dụng thành 3 block có tên"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Mở block tầng", ProjectCommandNames.GroupEdit,
                "Mở block tầng để sửa bằng tool — xong bấm Lưu"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Lưu block tầng", ProjectCommandNames.GroupSave,
                "Gom tầng đang sửa lại vào block, trích đoạn cập nhật"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Trả block tầng", ProjectCommandNames.GroupUnpack,
                "Chọn block tầng → tách tường / trục / vật dụng ra như trước"));
            // Vẽ lại chú thích tự chạy: hoãn khi đang REFEDIT / BEDIT (nét mới lọt vào block đang sửa — thấy 16/11).
            host.RegisterService<ISheetContent>(new ProjectSheetContent()); // B6b / B6c: mini panel khung tên — bộ triển khai, mặt bằng tầng
            TPArch.Cad.AutoCAD.Interop.EditSync.DeferDuringBlockEdit(ProjectCommandNames.RoomDeploySync);
            TPArch.Cad.AutoCAD.Interop.EditSync.DeferDuringBlockEdit(ProjectCommandNames.ViewUpdate);
            TPArch.Cad.AutoCAD.Interop.EditSync.DeferDuringBlockEdit(ProjectCommandNames.DimSyncAuto); // dim mới không lọt vào block đang sửa
            TPArch.Cad.AutoCAD.Interop.EditSync.AfterBlockEdit(ProjectCommandNames.DoorBlockSync); // DV4: đóng BEDIT block cửa theo mẫu → đọc lại thành mẫu
            TPArch.Cad.AutoCAD.Interop.DoorViewBlocks.Register((tr, db, request) => new ViewRenderer(tr, db, ProjectRuntime.Settings?.GetCurrent() ?? new TPArch.Core.Settings.ProjectSettings(),
                ProjectRuntime.Service?.GetCurrent() ?? new TPArch.Core.Project.ProjectModel()).ViewDoorBlock(request)); // cửa mặt đứng / mặt cắt kéo ra từ ô mẫu (14/12) — cùng block triển khai
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Cho khớp mặt cắt", ProjectCommandNames.DeployMatch,
                "Mặt cắt phòng đã sửa tay lệch mặt bằng → sửa theo một bên"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Mặt bằng", ProjectCommandNames.ScenarioView,
                "Chọn / quét mặt bằng → tick kịch bản (kiến trúc / kích thước / nội thất / lát sàn / trần / kết cấu) → bấm chỗ đặt"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Cập nhật khung", ProjectCommandNames.ViewUpdate, "Vẽ lại tên mặt bằng + ký hiệu cos theo khung công trình"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Lưới trục", ProjectCommandNames.GridForm,
                "Bảng lưới trục chung của công trình — sửa một lần, mọi lưới trong bản vẽ cập nhật"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Vẽ trục", ProjectCommandNames.GridAxis,
                "Thêm một trục ngay trên bản vẽ: song song cách trục có sẵn (2a), vuông góc, xoay quanh nút, đường, cung — hút nút thì trục đi theo lưới"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Nét CAD → trục", ProjectCommandNames.GridFromCurves,
                "Chọn line / arc / polyline có sẵn (file kiến trúc, quy hoạch) → tool gợi ý nhóm trục + tên → bảng lưới → OK"));
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Công trình", "Kiểm tra lưới", ProjectCommandNames.GridCheck,
                "Tìm trục trùng tên, gần song song / gần trùng, nút quá sát, trục chưa tên, điểm gắn hỏng — zoom tới từng chỗ"));
        }

        public void Terminate()
        {
            _levelFollower?.Dispose();
            _levelFollower = null;
            _shareWatcher?.Dispose();
            _shareWatcher = null;
            EditSync.Unregister(ProjectCommandNames.SymbolSyncAuto);
            EditSync.UnregisterFirst(ProjectCommandNames.GroupMoveAuto);
            EditSync.Unregister(ProjectCommandNames.LevelAxisSyncAuto);
            EditSync.Unregister(ProjectCommandNames.ViewFollowAuto);
            EditSync.UnregisterLast(ProjectCommandNames.ViewFollowAuto);
            EditSync.StopAfterBlockEdit(ViewFrameSync.Reshaped);
            _planWatcher?.Dispose();
            _deployWatcher?.Dispose();
            _groupEdit?.Dispose();
            _groupEdit = null;
            ProjectRuntime.GroupEdit = null;
            _planWatcher = null;
            _gridGrips?.Unregister();
            _gridGrips = null;
            _levelGrips?.Unregister();
            _levelGrips = null;
            _viewGrips?.Unregister();
            _viewGrips = null;
            _dimWatcher?.Dispose();
            _dimWatcher = null;
            ProjectRuntime.DimPanel?.Dispose();
            ProjectRuntime.DimPanel = null;
            _gridWatcher?.Dispose();
            _gridWatcher = null;
            ProjectRuntime.AxisPanel?.Dispose();
            ProjectRuntime.AxisPanel = null;
            ProjectRuntime.MarkupPanel?.Dispose();
            ProjectRuntime.MarkupPanel = null;
            ProjectRuntime.SettingsPanel?.Dispose();
            ProjectRuntime.SettingsPanel = null;
            ProjectRuntime.NotePanel?.Dispose();
            ProjectRuntime.NotePanel = null;
            ProjectRuntime.LevelPanel?.Dispose();
            ProjectRuntime.LevelPanel = null;
            ProjectRuntime.LevelAxisPanel?.Dispose();
            ProjectRuntime.LevelAxisPanel = null;
            ProjectRuntime.LintelPanel?.Dispose();
            ProjectRuntime.LintelPanel = null;
            ProjectRuntime.PartnerOpeningPanel?.Dispose();
            ProjectRuntime.PartnerOpeningPanel = null;
            ProjectRuntime.DoorTagPanel?.Dispose();
            ProjectRuntime.DoorTagPanel = null;
            ProjectRuntime.ViewPanel?.Dispose();
            ProjectRuntime.ViewPanel = null;
            ProjectRuntime.PartPanel?.Dispose();
            ProjectRuntime.PartPanel = null;
            _service?.Dispose();
        }
    }
}
