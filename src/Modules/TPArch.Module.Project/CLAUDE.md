# Module Công trình (TPArch.Module.Project) — tab Dự án, Trục & Cos, Khung nhìn, Chú thích (ADR-0007)

Khung xương của MỘT công trình trong MỘT file DWG (ADR-0006, spec `docs/specs/project/README.md`):
thông tin chung, tầng & cao độ, lưới trục chung, (sắp có) khung nhìn mặt bằng / mặt cắt / trích đoạn có nút Cập nhật.

## Trạng thái

- P2c-1 + P2c-2 (đã viết code, chờ build): dữ liệu `ProjectModel` (Core `TPArch.Core.Project`, NOD `TPA_PROJECT`, "tpa.project" v1),
  `IProjectService` (Abstractions), tab tầng / cao độ + gõ nhanh + hình mặt đứng, "tầng đang vẽ", lưới trục chung (`TPA_GRID_FORM`).
- P2c-3 (đã viết code, chờ build): khung mặt bằng tầng `TPA_PLAN_VIEW`, ghi cos `TPA_LEVELMARK`, cập nhật `TPA_VIEW_UPDATE`
  (tự chạy sau mọi lệnh ghi khung — `ProjectCommands.WriteAndRefresh`), ký hiệu cos tự vẽ `TPA_LEVELMARK_NEW` → thư viện cá nhân
  `%AppData%\TPArch\Symbols` (`Services/LevelMarkLibrary`, `SymbolBlocks`). Bấm khung tên → tầng đang vẽ (`PlanSelectionWatcher`).
  Spec mục "Khung mặt bằng + ký hiệu cos".
- P2c-4 (đã viết code, chờ build): trích đoạn `TPA_CALLOUT` — `Services/DetailRenderer.cs` (partial ViewRenderer): khung vùng
  trên mặt bằng + khung trích đoạn (DeepClone nét giao vùng vào block ẩn danh lồng, phóng, XCLIP; lưới cắt, dim số thật, tên).
  `ViewReader.All` trả `ViewSet` (Plans, Marks, Details, Callouts); `ViewUpdater.UpdateAll` cập nhật cả trích đoạn (sau cùng).
- P2c-5 (đã viết code, chờ build): mặt cắt `TPA_SECTION_VIEW` — `Services/SectionRenderer.cs` (partial ViewRenderer): đường cắt
  + khung mặt cắt (vạch cos tầng + ký hiệu, trục bị cắt, dim). Ký hiệu cos dùng chung `AddMarkSymbol(block, at, cos, tên)`.
  Tường / sàn / dầm bị cắt vẽ ở P5 (module Walls / Components cung cấp hình cắt qua interface — chốt ở P5).

- R5a (đã viết code, chờ build): bản vẽ theo kịch bản — spec `docs/specs/project/scenarios.md`. Core `ScenarioViews.cs`
  (ViewTemplate NOD `TPA_VIEWTEMPLATES`, ScenarioView `tpa.scenarioview`), `Sheets/SheetFit.cs`; `Services/ScenarioRenderer.cs`
  (partial ViewRenderer: chép theo hạng mục + hatch lát sàn / trần), `Services/ViewTemplateStore.cs`, `Commands/ProjectCommands.Scenarios.cs`
  (`TPA_SCENARIO_VIEW`, `TPA_VIEW_TEMPLATES`), `ViewModels/ProjectViewModel.Scenarios.cs`, `Views/ViewTemplatesDialog`. Khung bản vẽ tạo qua
  `ISheetPlacer` (module Bộ bản vẽ nạp SAU → lấy lúc chạy lệnh bằng `ProjectRuntime.Host.GetService`, gọi NGOÀI transaction).
- R5b (đã viết code, chờ build): mặt cắt / mặt đứng có cấu kiện — spec `docs/specs/project/sections.md`. Core `SectionModel.cs`
  (thuần, test `SectionModelTests`); `SectionRenderer.DrawSolids` đọc tpa.wall / column / beam / slab trực tiếp từ dữ liệu Core (không
  tham chiếu module Tường / Cấu kiện), gán cấu kiện cho lưới chứa tâm, quy về toạ độ lưới. `TPA_ELEVATION_VIEW` dùng chung
  `CreateVerticalView` với `TPA_SECTION_VIEW`. Trong file có `using Autodesk...DatabaseServices` → gọi kiểu Components bằng tên đầy đủ
  (`Column` trùng tên).
- R5c (đã viết code, chờ build): mô hình 3D — spec `docs/specs/project/model-3d.md`. Core `Model3D.cs` (Prism, Model3dRules — cắt
  tường thành khúc quanh lỗ mở, không Boolean). `Services/Model3dRenderer.cs` (Extrude = Region từ polyline kín → Solid3d.Extrude;
  `LocalSolids` dùng chung với mặt cắt), `Commands/ProjectCommands.Model3d.cs` (`TPA_3D_BUILD`, `TPA_3D_VIEW`: lưu góc nhìn 2D theo
  Document, đổi kiểu hiển thị bằng `VSCURRENT` qua SendStringToExecute). `ViewSet.Models`; ⟳ dựng lại sau cùng.
- R6b (đã viết code, chờ build): dim + tag tự động — spec `docs/specs/project/annotations.md`. Core `Annotations.cs`;
  `Services/AnnotationRenderer.cs` (RotatedDimension + kiểu dim mẫu M-Dim_1.<tỷ lệ> (trước 11/11: TPA_DIM_<tỷ lệ>); gán DimensionStyle SAU Add vì SetDatabaseDefaults
  đặt về kiểu hiện hành), `Commands/ProjectCommands.Annotations.cs` (`TPA_DIM_AUTO`, `TPA_TAG_WALL`, `TPA_TAG_DOOR`; `TPA_TAG_AUTO` cũ =
  cả hai). `ViewSet.DimSets / TagSets`; ⟳ vẽ lại trước trích đoạn + bản vẽ kịch bản. 24/10: dim kiểu VN trong bóng trục, tag v2 T1
  (spec `tags-v2.md`); khung mặt bằng đọc bộ dim của lưới (`BottomDimReserve`); bản vẽ kịch bản chép bộ dim / tag theo gridHandle. Tag v2 T3 (25/10, ADR-0010): mỗi tag
  là block có thuộc tính `TPA_TAG_<hex>` đặt RIÊNG ngoài Model (`AnnotationRenderer.InsertTag / EnsureTagBlock`), envelope `tpa.tag`; bộ tag
  giữ `tagHandles`, block neo để trống; ⟳ xóa + chèn lại; kịch bản chép tag theo gridHandle. Ký hiệu sửa ở module Settings (`TPA_TAG_SYMBOLS`).

- I7a / I7b (ADR-0011, spec interop): ký hiệu cos `TPA_KHCOS_`, tên bản vẽ `TPA_TEN_BV_`, đường cắt `TPA_DUONG_CAT_`, khung mặt cắt
  `TPA_MAT_CAT_`, vùng trích `TPA_VUNG_TD_`, khung trích đoạn `TPA_TRICH_DOAN_` là block có tên + thuộc tính + vân tay (`ToolBlocks.Create / Prepare`).
  Đồng bộ trong phiên `SymbolEditSync`, bộ áp `SymbolPartnerApplier` / `ViewFramePartnerApplier`. ⟳ bỏ qua
  đối tượng có chữ sửa chưa quét (`ViewUpdater.HasPendingText`). Mã BIM đường cắt / vùng trích = `<mã>/cut`, `<mã>/callout`.
- 27/12 — 4 loại khung (đường cắt, khung mặt cắt, vùng trích, trích đoạn): ký hiệu là tay cầm của hình (spec `sections.md`). `ViewFrameSync` ghi sổ + lệnh `TPA_VIEW_FOLLOW_AUTO`
  chạy sau mọi đồng bộ; `ViewFrameSet` = một lượt vẽ lại (⟳ cũng qua đây), `ViewFrameItem` = một đối tượng, `FrameShapes` = nét kéo được, `ViewGripOverrule` = tay nắm. Vẽ vào khối
  của 4 loại này **chỉ qua `ViewRenderer.Redraw`** (`FrameParts.cs`), mỗi nét có chỗ riêng thì bọc `using (As("vai trò"))`: nhờ vậy nét người dùng sửa trong khối còn nguyên.
- 27/12 — bảng nhỏ "Khung nhìn" cho 4 loại khung đó (spec `view-panel.md`): `ViewPanelHost` đọc lựa chọn, gửi `TPA_VIEW_EDIT` / `TPA_VIEW_GOTO` / `TPA_VIEW_DRAW`
  (`Commands/ProjectCommands.ViewPanel.cs`); sửa, xóa, vẽ nửa thiếu ở `ViewFrameSet.Edit.cs`, luật ở Core `ViewFrameEdits`, `ViewPanelInfo`, `ViewFigures`. Bảng mới mở theo lựa chọn: viết `ISelectionPanel` rồi thêm vào
  `DimRegionWatcher.Panels`.
- I7c: lưới trục `TPA_LUOI_` (Cad `GridRenderer`, thuộc tính `TRUC_D… / TRUC_N…`), đồng bộ `Services/GridSync`, bộ áp `GridPartnerApplier`.

## Quy tắc

- Module khác chỉ ĐỌC qua `IProjectService` (GetCurrent trả bản sao). Ghi vào bản vẽ CHỈ qua lệnh `TPA_PROJECT_SAVE` / `TPA_GRID_FORM`
  — ngoại lệ (24/10): `TPA_DIM_AUTO` đổi đoạn thò lưới chung cho bóng trục sát dim (`SetGridOverhang`, dùng chung `GridSync.UpdateBlocks`); (26/10, I7c) sửa tên trục ở bóng lưới (`TPA_SYMBOL_SYNC(_AUTO)`, bộ áp đối tác) ghi
  tên trục mới vào lưới chung (`GridSync.Rename`).
- Bản chép XCLIP (trích đoạn, kịch bản): `DetailRenderer.HideClipFrame` đặt XCLIPFRAME = 0 (người dùng chốt, cố ý không trả lại).
- Bản vẽ chưa lưu khung → khung tạm từ cao độ ở tab Cài đặt (`ProjectRules.FromLegacy`, Id tầng cố định) + lưới `TPA_GRID_LAST` cũ.
- "Tầng đang vẽ": đổi trên tab có hiệu lực ngay cho bản vẽ đang mở (`SetWorkingLevel`, nhớ theo Document), ghi vào bản vẽ ở lần Lưu sau.
- Tab GỌN (chốt 19/10): tầng & cao độ và lưới trục thiết lập bằng BẢNG GIỮA MÀN HÌNH (`Views/LevelsDialog` — lệnh `TPA_LEVELS_FORM`;
  `TPArch.UI.Grids.GridDialog` — `TPA_GRID_FORM`), OK là ghi thẳng vào bản vẽ. Tab chỉ hiện tóm tắt + ảnh nhỏ + nút ⚙.
- Thông tin chung sửa trên tab, bản nháp `ProjectService.Pending` (đẩy sang mỗi lần gõ), nút "Lưu thông tin" = `TPA_PROJECT_SAVE`.
  Bảng tầng / form lưới ghi vào khung ĐÃ LƯU và vào Pending (nếu có) → phần đang gõ không mất. Changed khi Pending ≠ null → tab
  nạp lại tầng / lưới, giữ thông tin đang gõ; Pending = null → nạp lại toàn bộ.
- Lưới chung lưu KHÔNG kèm vị trí; mỗi block lưới trong bản vẽ giữ gốc + góc riêng. TPA_GRID_FORM cập nhật MỌI block lưới
  trong không gian hiện tại; chưa có block → hỏi điểm gốc (theo UCS).
- Tính toán (cos chữ, cao tầng, cao tường, gõ nhanh, kiểm tra) ở Core `ProjectRules` — có test `ProjectRulesTests`.

## Cấu trúc

```
ProjectModule.cs            Order 2 (sau Cài đặt), tab order 5, đăng ký IProjectService, nút ribbon panel "Công trình"
ProjectRuntime.cs           dịch vụ cho lệnh
Services/ProjectService     đọc / ghi NOD, khung tạm, tầng đang vẽ theo Document, Pending, Changed
Services/IProjectDraft      phần dịch vụ tab dùng (không kiểu AutoCAD)
Commands/ProjectCommands    TPA_PROJECT_SAVE, TPA_LEVELS_FORM, TPA_GRID_FORM; ProjectCommands.Views.cs: TPA_PLAN_VIEW / _LEVELMARK(_NEW) / _VIEW_UPDATE
Services/ViewRenderer       ViewRenderer (khung tên, ký hiệu cos), ViewReader (đọc / LevelAt), ViewUpdater (cập nhật tất cả) (form TPArch.UI.Grids.GridDialog + TPArch.Cad.AutoCAD.Grids.GridRenderer)
ViewModels/                 ProjectViewModel (tab), LevelsDialogViewModel (bảng tầng), LevelRowViewModel
Views/                      ProjectInfoView (Dự án), LevelsGridView (Trục & Cos), ViewsView (Khung nhìn), AnnotateView (Chú thích) — chung ProjectViewModel; icon Lưu cạnh tên tab qua `shell:TabHeader.Actions` (không còn ProjectSaveBar); LevelsDialog; ElevationPreview
```

- I8c: ký hiệu cos block động — `ViewRenderer.UpdateMark` so `DynamicBlockTableRecord` (không gán lại định nghĩa gốc → giữ tham số động); `SymbolEditSync`
  đóng vân tay mới khi chỉ tham số động đổi; `SymbolPartnerApplier` đặt tham số đối tác (`DynamicBlocks.ApplyChanges`).
- I8d: đường cắt bằng block động công ty — `ProjectModel.SectionCutBlock` (`SectionCutBlockMap`), lệnh `TPA_SECTION_SYMBOL`
  (`Commands/ProjectCommands.SectionSymbol.cs`), vẽ / đọc `Services/SectionCutBlockRenderer.cs` (partial ViewRenderer: `CutGeometry`, `ReadCustomCut`),
  đồng bộ `ViewFrameSet.Accept`, bộ áp `ViewFramePartnerApplier` (tham số động đối tác).
- G1b: lưới chung `ProjectModel.Grid` = `GridSystem` (gốc 0); block lưới đọc ra `PlacedGrid` (`GridReader`) — vị trí / góc lấy `placed.Origin / Angle`,
  điểm thuộc lưới `ViewRules.Contains(placed, r, p)`. Phần còn theo hai phương vuông góc (bảng lưới, dim tự động, đoạn thò) gọi
  `GridMigration.ToAxisGrid` — null = lưới không vuông góc → bỏ qua + báo "chặng G2".
- G2a: bảng lưới v2 `TPArch.UI.Grids.GridDialog` sửa thẳng `GridSystem` qua Core `GridTable` (dòng chữ ↔ nhóm / trục lẻ, giữ mã trục), mẫu nhanh `GridTemplates`,
  Kiểm tra lưới (`GridLint`, tự chạy khi OK). Lệnh `TPA_GRID_FROM_CURVES` (Core `GridCurves.Import`) + `TPA_GRID_CHECK` ở `Commands/ProjectCommands.Grids.cs`;
  lưu lưới chung + cập nhật block dùng chung `ProjectCommands.SaveSharedGrid`.
- G2b: dim tự động theo nhóm — `AnnotationRules.DimChains(GridSystem…)` (lưới vuông góc = bản cũ y hệt; còn lại khung từng nhóm song song, `DimChain.FrameAngle`
  → `AnnotationRenderer.FillDims` vẽ `RotatedDimension` xoay theo khung, điểm qua `DimChain.Local`). Đoạn thò theo nhóm `GridOverhangNeeds` →
  `TPA_DIM_AUTO` gọi `ProjectCommands.SetSharedGrid` (thay `SetGridOverhangs` cũ). Hết `ToAxisGrid` trong module.
- G3: sửa lưới trên bản vẽ — `Commands/ProjectCommands.GridAxis.cs` (`TPA_GRID_AXIS` vẽ trục theo từ khóa, `TPA_GRID_AXIS_EDIT` từ mini panel trục,
  `TPA_GRID_GRIPAPPLY` sau grip); `Services/GridAxisPanelHost` + `GridSelectionWatcher` (bấm chọn một lưới → trục gần con trỏ) + `GridGripOverrule`
  (grip thân / đầu trục, giữ grip gốc của block). Logic ở Core `GridAxisEdits`. Mọi sửa qua `SaveSharedGrid`.
- G4: dim quạt / cung — `AnnotationRules.FanDims` → `AnnotationRenderer.FillDims` vẽ `Point3AngularDimension` (góc) / `AlignedDimension` (bán kính); đoạn thò
  `RequiredFanOverhangs`. Mặt cắt cắt qua cung (`SectionRules.AxisCrossings`), trích đoạn vẽ khúc cung (`DetailLayout.Arcs`) + dim nhóm xiên (`DimLine.TextRotation`).

- G6: `SaveSharedGrid` → `AskGridFollow` (đếm qua `TPArch.Cad.AutoCAD.Grids.GridFollowers`, hỏi Dời theo / Bỏ qua lần này nếu `GridSystem.FollowComponents`), ghi lưới,
  rồi `IGridFollower.Apply` của từng module — cùng lệnh, một bước UNDO. Ô bật / tắt ở `GridDialog`. Spec grid-v2 "Ghi chú G6".
- G7: `TPA_SECTION_VIEW` từ khóa Trục (Core `SectionRules.AlongAxis` / `AxisTitle`, đọc lưới `GridReader`); `BottomDimReserve` chừa dim quạt (`BottomReserve(chains, fans…)`).
  Mẫu lưới cá nhân ở `TPArch.UI.Grids` (`IGridTemplateStore` / `FileGridTemplateStore`, Core `PersonalGridLibrary`).
- I9 (ADR-0012): mỗi trục = block `TPA_TRUC_…` (Cad `GridRenderer`, `GridAxisReader`), block `TPA_LUOI_` = neo trống giữ `PlacedGrid.AxisRefs`. Sửa bằng lệnh AutoCAD:
  `Services/GridAxisEditSync` (gọi trong `SymbolEditSync.Sync` — Observe TRƯỚC mọi lần vẽ lại lưới) → Core `GridAxisSync`; `RunSymbolSync` cho cấu kiện đi theo
  không hỏi. Bộ áp đối tác `GridAxisPartnerApplier` (gom mục theo chỗ đặt ở `Prepare`). Chọn / grip trên block trục → neo (`GridAxisReader.AnchorOf`).
- G8: thêm hệ trục từ nét CAD vào lưới đang có — Core `GridCurves.Merge`; `ProjectCommands.ShowGridDialog` (vòng lặp bảng lưới: nút "＋ Thêm từ nét CAD…" đóng bảng
  với `GridDialog.Draft` → `PickCurves` → `MergeCurves` (chỗ đặt gần nét nhất) → mở lại), dùng cho `TPA_GRID_FORM` và `TPA_GRID_FROM_CURVES` [Thêm / Thay].
- Tầng hầm (27/10): Core `ProjectRules.Generate(…, basementHeights, keepBasementNames)`, `GroundElevation` / `IsBasement`, `TryParseCos`, `Above` bỏ qua Nền cho tầng hầm;
  `LevelsDialogViewModel.QuickBasements` / `AddBasementCommand`, `LevelRowViewModel.CosInput` / `KindText`; `Views/ElevationPreview` vẽ mặt đất + vùng ngầm.
- Tab Dự án gọn (27/10): chỉ Tên / Chủ đầu tư / Địa điểm / Ghi chú (`ProjectInfo.Note`, schema 3); đơn vị thiết kế / người vẽ ở ⚙ Tiêu chuẩn (`ProjectSettings.TitleBlock`).
  Hồ sơ dự án: `Commands/ProjectCommands.Package.cs` (`TPA_PROJECT_EXPORT / _IMPORT / _RESET`; NOD `TPA_…` + %AppData%\TPArch, tự sao lưu `Backups`), Core
  `Persistence/ProjectPackage.cs`. Spec `docs/specs/project/project-package.md`.
- Tầng đang vẽ luôn thấy (27/10, spec `docs/specs/project/working-level.md`): `Views/LevelSwitcher` + `ViewModels/LevelSwitcherViewModel` (gắn đầu khung qua
  `host.AddPaletteHeaderItem`), `Services/LevelStatusPane` (ô thanh trạng thái AutoCAD, gắn ở Idle đầu), `Services/LevelViewFollower` (tự theo khung mặt bằng
  đang xem, Core `LevelFollow`; bật / tắt `ILevelFollowOption`, nhớ `ShellPreferences.Current.ManualLevel`), lệnh `TPA_LEVEL_UP / _DOWN`
  (`Commands/ProjectCommands.WorkingLevel.cs`, Core `LevelChoices`). Tab Trục & Cos không còn thẻ tầng đang vẽ — bấm dòng tầng (`PickWorkingCommand`).
- Giao diện làm lại (29/10, spec README "Giao diện làm lại"): `Views/LevelsGridView` (nút chính có icon mỗi nhóm, tóm tắt mờ, bảng tầng có tiêu đề cột, hàng icon lưới),
  `Views/LevelsDialog` (Tạo nhanh thẳng cột, thanh icon thêm / xóa, chú giải màu trong ô xem trước, Hủy + Lưu). Bảng KHÔNG còn ô Tầng đang vẽ (`WorkingLevel` /
  `WorkingText` của VM vẫn giữ — chỉ không bind).
- Ảnh nhỏ tab (29/10): `ElevationPreview.RenderThumbnail` (vẽ theo điểm ảnh) + `TPArch.UI.Grids.GridPreview.RenderThumbnail` (không dim); ảnh là nút mở bảng
  (`PreviewButton` trong `LevelsGridView`). Bảng lưới làm lại: chân bảng Hủy + nút chính (`GridDialogViewModel.OkText / OkTip / FooterHint`), Lưu mẫu tên trống =
  `PersonalGridLibrary.SuggestName`.
  Thẻ lưới / cao độ ĐÃ LƯU (kiểu C 15/12) dùng `GridPreview.RenderCard` / `ElevationPreview.RenderCard` + tóm tắt `GridTable.CardSummary` / `PersonalLevelLibrary.CardSummary`.
- Tab Chú thích làm lại (02/11): Cao độ (nút chính Ghi cos, icon thêm / thư mục / xóa ký hiệu cos), Kích thước (nút chính Dim tự động), Tag (Tag tường / Tag cửa + ô hình
  ký hiệu tag `ViewModels/TagTilesViewModel` đọc `ISettingsService`, bấm = `TpaCommandNames.TagSymbols`). Ký hiệu tag chuyển từ tab Tiêu chuẩn.
- Triển khai phòng TK2–TK5 (02/11, ADR-0015, spec `docs/specs/project/room-deploy.md`): Core `Project/RoomDeploy.cs` (`tpa.roomdeploy`, block `TPA_TK_PHONG_`, không vân tay),
  `RoomDeployLayout.cs` (`RoomDeployRules.Build` → `RoomDeployDrawing`, dùng chung bản vẽ + xem trước), `RoomDeployPresets.cs`. `Services/RoomDeployRenderer.cs` (partial ViewRenderer:
  `ReadDeploySource` gom phòng / khối `LocalSolids` / cửa / cos tầng trên, `AddPlanCopy` chép + XCLIP + lớp phủ kịch bản, `DrawDeployView` dim thật (kiểu dim mẫu M-Dim_1.<tỷ lệ> từ 11/11);
  `_textHeightOverride` = cao chữ theo tỷ lệ của bộ). `ViewSet.RoomDeploys`, ⟳ sau kịch bản. `Commands/ProjectCommands.RoomDeploy.cs` (`TPA_ROOM_DEPLOY`): tag phòng /
  polyline (phòng nháp) / khung → (V6, ADR-0027: không bảng) `ViewModels/RoomDeployDialogViewModel` (TryBuild; panel Thiết lập bộ `Services/DeploySettingsPanelHost` +
  `Views/DeploySettingsQuickPanel`, lệnh `TPA_ROOM_DEPLOY_SETTINGS` / `_APPLY`) → dịch vụ `IWallBuilder` / `IRoomBuilder`
  (Abstractions, module Tường / Nội thất đăng ký) → khung (+ `ISheetPlacer`). Tab `Views/DeployView` + `DeployTabViewModel` (ô `PaletteTabIds.Deploy`). Mẫu:
  `Services/RoomDeployPresetStore` (%AppData%\TPArch\RoomDeploy\presets.json), hộp chọn file `Services/RoomDeployFiles`. Thiết lập nhớ `ToolState` `deploy.*`.
- Triển khai phòng TK6–TK12 (03/11, ADR-0016, spec room-deploy mục TK6–TK12): bộ = neo `TPA_TK_PHONG_` (thuộc tính tên mặt bằng) + nét RỜI có XData `TPA_REPR` (Core
  `Project/RoomDeployTags.cs`: `DeployTag`, `DeployFingerprint`, `DeployLayers`). `Services/RoomDeployRenderer` (`CreateRoomDeploy(deploy, origin)`, `UpdateRoomDeploy(…, discardEdits)`
  giữ nét vân tay khác, `NeedsDeployUpdate` so neo + `SourceHash`, `DeployRepresentation` đọc / ghi thẻ; `ViewRenderer.Add` ghi `_capture` để gắn thẻ ký hiệu nhiều nét).
  `Services/RoomDeployWatcher` (bấm nét → tô sáng + chọn cấu kiện gốc; sau lệnh đổi block → `TPA_ROOM_DEPLOY_SYNC`). Chép trích đoạn / kịch bản bỏ qua nét `TPA_REPR`.
  Hình học Core `RoomDeployLayout.cs` (mặt bằng sinh từ dữ liệu, mặt cắt diện tường, khổ / tỷ lệ tự, viền); `Geometry/PolygonClip.cs` (`PolygonClip`, `LabelPlacement`).
  Bảng chia nhóm (cấu tạo sàn / trần, mặt cắt bật tắt riêng, khổ giấy, viền), `Views/RoomDeployPreview` tương tác (phóng / dời / chọn → `SelectedSource`).
- TK13 (03/11): ký hiệu triển khai = block thuộc tính (`RoomDeployRenderer.InsertSymbol / EnsureSymbolBlock`, Core `DeploySymbol`), kiểu dim `TPA_TK_DIM_` (11/11: bỏ, dùng kiểu dim mẫu chung — dòng cuối file), cao chữ theo `RoomViewDrawing.Scale`; lệnh đặt một khung bản vẽ / hình khi `RoomDeploy.SheetPerView` (`deploy.SheetHandles`); xem trước nhiều tờ giấy (`SheetsOf`).
- Bóng trục block riêng (09/11, ADR-0020): Core `Grids/GridBubble.cs` (kích thước mm giấy, `GridBubbleRef` `tpa.gridbubble`), Cad `Grids/GridBubbleBlocks` (block `TPA_BONG_TRUC_`
  1:1 Uniform, Scale = tỷ lệ). `GridRenderer.RenderAxes` chèn / đặt lại bóng, `SweepBubbles` dọn bóng thừa; `GridAxisRef.Bubbles` giữ handle. Đồng bộ `GridAxisEditSync`
  (`Names` đọc chữ bóng, `BubblesChanged`), bộ áp `GridAxisPartnerApplier(BimKinds.GridBubble)`. Mặt cắt / trích đoạn `ViewRenderer.AddGridBubble`; bộ triển khai `DeploySymbol.GridBubble`.
- Block nhóm B1 + B2 (11/11, ADR-0022, spec room-deploy "Ghi chú B1 + B2"): lệnh `TPA_GROUP_PACK` / `TPA_GROUP_UNPACK` (`Commands/ProjectCommands.GroupBlocks.cs`,
  `Services/GroupBlockPacker`); Cad `GroupBlockSpaces` (định nghĩa giữ toạ độ thật). Bộ đọc mô hình MỚI phải duyệt `GroupBlockSpaces.ModelEntities` / `SpaceEntities` /
  `IsModelSpace`, không chỉ Model / IsLayout. Chú thích (khung, dim, tag, ký hiệu) vẫn ở Model.
- Kiểu dim mẫu (11/11, spec annotations.md "Kiểu dim mẫu"): `AnnotationRenderer.EnsureDimStyle` = `TPArch.Cad.AutoCAD.DimStyles.Ensure` (Core `DimStyleSpec`, `settings.Dim.Style`) cho MỌI dim
  (dim tự động + triển khai); kiểu có sẵn cùng tên dùng nguyên. `DimStyles.PurgeLegacy` cuối ⟳ (`UpdateAll`) + `TPA_DIM_AUTO`. Dim triển khai phía dưới lùi `RoomDeployRules.BottomDimTextRoom`.
- Block nhóm B4 (12/11, spec room-deploy "Ghi chú B4"): mặt bằng triển khai theo block nhóm — `RoomDeployRenderer.ReadGroupBlocks` (tầng phòng + lưới chứa phòng; đang sửa →
  bản chụp), `GroupInsert` (biến đổi như hình, XCLIP + `DetailRenderer.CloneClipped` — bản chèn cấp ngoài cùng PHẢI chép lại mới cắt trong phiên), Core `RoomViewDrawing.Clip / Groups`.
- Block nhóm B5 (16/11, spec room-deploy "Ghi chú B5"): mặt cắt phòng = block `viewKind = section` (`Services/SectionBlockRenderer`, Core `SectionBlocks.cs`) — `GroupBlockSpaces.Read`
  KHÔNG trả block mặt cắt (dùng `SectionDefinitions` / `ReadAny`). Lệch → `SectionMatchNotice` + `TPA_DEPLOY_MATCH`. Lệnh tự vẽ lại chú thích mới → `EditSync.DeferDuringBlockEdit`.
- B6a / B6b (16/11, spec room-deploy "Ghi chú B6a + B6b"): bộ triển khai Tự = khổ chuẩn + tỷ lệ chung (Core `CommonSheet`); khung tên đi theo hình — `RoomDeploy.SheetLayout` ghi mỗi lần vẽ,
  lệnh gọi `Services/DeploySheets.DeploySheetSync.Sync` SAU giao dịch; `DeploySheetContent` (ISheetContent) cho mini panel khung tên. Lệnh mới vẽ lại bộ → nhớ gọi Sync.
- B6c1 (17/11, spec room-deploy "Ghi chú B6c1"): mỗi tầng một tỷ lệ — Core `LevelScales`, `BuildingLevel.Scale`, `PlacedGrid.Scale`. Vẽ chú thích của một hình theo tỷ lệ riêng:
  `using (AtScale(s))` trong ViewRenderer (đổi `_settings`, `_base` = Cài đặt gốc); bán kính bóng của một lưới = `GridRenderer.BubbleRadius(settings, placed)` — KHÔNG dùng
  `BubbleRadius(settings)` cho lưới đã đặt. `GridSync.FollowLevelScales` đầu `UpdateAll`. ISheetContent đăng ký là `Services/PlanSheetContent.ProjectSheetContent` (bộ triển khai →
  mặt bằng tầng). Ghi danh sách tầng từ tab / bảng tầng → `LevelScales.KeepStored`.
- B6c2 (17/11): chỗ nào ĐỔI tỷ lệ tầng phải gọi `TPArch.Cad.AutoCAD.LevelScaleFollowers.Redraw(tr, db, settings, levelId, warnings)` trong cùng giao dịch, SAU khi ghi khung
  công trình, TRƯỚC `ViewUpdater.UpdateAll` (hatch tường / cột, nét đứt dầm, chữ sàn, tag phòng của tầng).
- B6c3a (17/11): bản chép có tỷ lệ riêng (kịch bản) — chú thích sinh từ dữ liệu VẼ LẠI "chỉ hình" (`GridRenderer.DrawPlain`, `AnnotationRenderer.AddPlainDims`), chú thích chép
  phóng / thu (`ScenarioRenderer.ScaleCopiedAnnotations`); KHÔNG sửa định nghĩa block dùng chung (block nhóm → chép nội dung vào block con). Block ẩn danh lồng nhiều tầng phải dọn
  đệ quy khi vẽ lại (`DetailRenderer.EraseAnonymous`). `PlanSheetContent` = bảng nhỏ cho khung có hình chính là mặt bằng tầng HOẶC kịch bản.
- B6c3b (23/11): mặt cắt / mặt đứng công trình vẽ chú thích trong `AtScale(SectionRules.ScaleOf(view, Cài đặt))` (`SectionRenderer.FillSection`); `PlanSheetContent` nhận cả khung mặt
  cắt (đổi → `SectionView.Scale` qua `SectionRules.OwnScale` + `UpdateSection`). Lưới đã đặt: bán kính bóng LUÔN `GridRenderer.BubbleRadius(_base, grid)`, không `(_settings)`.
- B6c3c (23/11): `DetailView.PlanScale` = tỷ lệ KHUNG; `FillDetail` trong `AtScale(DetailRules.FrameScale)`, dim trục = `AddDetailDim` (dim thật kiểu dim của khung, `Dimlfac` = 1/k),
  chú thích chép thu `DetailRules.CopyRatio` qua `ScaleCopiedAnnotations`; `CollectSources` bỏ lưới / trục / bóng. `PlanSheetContent` nhận khung trích đoạn + tính lại trích đoạn trong
  khung khi đổi tỷ lệ (`RescaleDetails`, mở ghi qua `ViewUpdater.WritableFrame` — bỏ bản COPY / sửa chưa quét). Khung bao trích đoạn: `DetailExtents` (bỏ bản chép lồng đã XCLIP).
- Viền mặt bằng phòng (24/11, spec room-deploy câu 8 mục B6c): Core `RoomDeployRules.Border` (nguồn `BorderSourceKind`, khóa `{hình}/B`; sửa tay giữ, chỉ bỏ khi `UpdateRoomDeploy(discardBorder)` — đổi nét đứt / tỷ lệ),
  đường cắt = `DeployMarkupRules.Boundary` cả khi tầng chưa đóng (nét cắt `PolygonClip.SegmentInPolygon`), hàng dim `RoomDeployRules.DimRows`. Đổi nét đứt ở mini panel →
  `UpdateRoomDeploy` sau `RedrawMarkup`. `DeploySheetContent.IsViewBorder` cho module Bộ bản vẽ mở bảng khổ / tỷ lệ khi bấm viền.
- Tự do dời (24/11): dim triển khai gốc gióng = `DimLine.Foot`; ATTDEF hiện của `ViewRenderer.AddAttribute` KHÔNG khóa vị trí; vẽ lại block có thuộc tính người dùng có thể dời → đọc
  `ToolBlocks.MovedAttributes` TRƯỚC khi đổi block / Scale rồi truyền vào `SetAttributes`. `DeploySheetSync.Matches` so với `SheetFrame.Placed` (chỗ tool đặt), không với chỗ khung đang nằm.
- Bố cục bộ triển khai (24/11, spec room-deploy câu 10 mục B6c): gốc từng hình = `RoomDeploy.ViewOrigin` (ghim / theo neo / bù chung) — MỌI chỗ tính toạ độ thật của một hình phải
  dùng nó (không `origin + view.Offset`). `Put` ghi `DeployTag.Ref`; `UpdateRoomDeploy` → `ViewMoves` → Core `DeployViewShifts.Apply` → `RemoveLoose(movedViews)` (`MovedOnly` dịch
  ngược tạm NGAY trên nét — Clone ngoài bản vẽ cho vân tay sai: thuộc tính block / khung bao hatch).
- Dim tới mặt lớp vữa (24/11, AGENTS.md mục 30): dim tự động lấy khối `SectionSolids.FromWallFinished` (`AnnotationRenderer`); biên phòng là mặt lõi → mặt bằng phòng lùi điểm
  trong `RoomDeployRules.FinishInset`. Ký hiệu đồng bộ (mục 31): `RoomDeployInput.ElevItem` = `DrawingElevItemOrShared` (mẫu chung hoặc mẫu "Riêng").
- Ký hiệu hướng nhìn trên trích đoạn (S1, 24/11): thẻ nguồn markup / elev nhưng hình = "plan" → `OpenMarkup` (chỗ / chữ ký hiệu mặt bằng gốc) LỌC `View == ViewKey`; ký hiệu
  trích đoạn đọc riêng (`DrawingElevSymbols`, `ReadDrawingElevNames` theo `DrawingSlots`), bị dời tay: trên MẶT BẰNG triển khai = tay cầm đường cắt (26/11, `AdoptDrawingElevMove` — ghim chung, vẽ lại; mặt bằng không nét nào khác đo được thì giữ như cũ), hình khác giữ + `RefreshKeptDrawingElev`. Chỗ mới duyệt `deploy.Handles`
  tìm ký hiệu markup PHẢI xét `tag.View`. Mini panel: `DeployMarkupInfo.InDrawing`, patch `InDrawing` / `DrawingOnly`.
- Mặt cắt phòng theo quy chuẩn chung (24/11, spec room-deploy câu 13): viền (`view.Frame`) bao phần hình TRƯỚC dim; dim qua `DimRows`; bóng = `DeploySymbol.GridBubble` (không còn
  `view.Circles` / `Texts` cho bóng); ghi chú lớp `DeployText.LeftAligned` → DBText Middle Left (`RoomDeployRenderer.Text(…, left)`). Đổi cách vẽ bộ → thêm dấu vào `SourceHash`.
- Mặt cắt lượt 2 (24/11, spec room-deploy câu 14): layer theo cấu kiện = `DeployLine.Role` / `LayerRole` → `Stroke(…, role)` (cả `SectionBlockRenderer`); viền mặt cắt = `RoomDeployRules.Border`
  (không còn `view.Frame` — `FrameEntity` / nhóm "Viền bao" bảng Triển khai không dùng); hatch có góc (`DeployHatch.Angle` → `AppendHatch(…, angle)`). Dầm tự thêm: `Services/DeployBeams`
  (`EnsureAll` ở ⟳ — TPA_VIEW_UPDATE, `Ensure` trong TPA_ROOM_DEPLOY sau WriteModel) gọi `IBeamBuilder` (module Cấu kiện), cờ `RoomDeploy.AutoBeams`.
- Mặt cắt lượt 3 (25/11, spec room-deploy câu 15): hatch có góc → `EntityFactory.FillHatch` đặt `PatternAngle` SAU `SetHatchPattern` (đặt trước = mất mọi hatch); ô cửa bị cắt vẽ
  khung / kính / cánh (`RoomDeployRules.CutOpeningShapes`, loại cửa qua `SolidOpening.Id`); dầm nhìn thấy = nét thấy. Dấu `SourceHash` `|matcat2511`.
- Ghi chú vật liệu (25/11, spec room-deploy câu 17, 20): `RoomViewDrawing.Notes` → Leader (`NoteLeader`, kiểu dim `EnsureLeaderStyle`, `_F` = mũi tên đặc) + DBText (`NoteText`), khóa `{hình}/N/{id}/L` + `/T`;
  ghi chú đã sửa tay → `FollowNoteText` / `FollowNoteLeader` (Core `DeployNoteRules.Follow`, thẻ `DeployTag.Note`); chữ bị dời → `NotesDisconnected` (cờ "chỉ ghi chú" ở
  `RoomDeployWatcher`) → đồng bộ nối lại leader. Vân tay DBText canh trái + chân dòng đọc `Position`. Ghi chú không dự phần `ViewMoves`. Dấu `|matcat2511e`.
- Mini panel ghi chú (25/11, spec room-deploy câu 19): `Services/DeployNotePanelHost` (mở từ `RoomDeployWatcher.ShowNotePanel`; `SelectSource` bỏ qua khóa "/N/"), lệnh `TPA_ROOM_DEPLOY_NOTE`
  (`Commands/ProjectCommands.DeployNote.cs`: sửa → `RoomDeploy.Notes` + `ApplyNoteEdit` chỉ ghi chú đang chọn; nút lan chữ → `IRoomBuilder.SaveRoom` ngoài giao dịch), mẫu `Services/NotePresetStore`.
  Vân tay MLeader = mọi đỉnh + chỗ chữ + chữ + đầu mũi tên; `LegacyNoteFingerprint` nhận ghi chú vẽ trước đó.
- Ký hiệu cos C1 (25/11, spec room-deploy câu 22): mẫu Core `LevelMarkTemplates` (thẻ nguồn "level"/<loại>), thiết lập `RoomDeploy.LevelMarks` (luật `LevelMarkRules.Resolve / ApplyToMark / Spread`),
  panel `Services/DeployLevelPanelHost` (mở từ `RoomDeployWatcher.ShowLevelPanel` — đọc nhẹ phòng + tầng), lệnh `TPA_ROOM_DEPLOY_LEVEL` (`Commands/ProjectCommands.DeployLevel.cs`: đọc ngược
  EATTEDIT, `ReleaseLevelMark`; nút lan vẽ lại bộ có đổi). Dấu `|matcat2511f`.
- R3 / R3b / R4 / R5 (25/11, spec room-deploy câu 23): ẩn tag / cos riêng hình `RoomDeploy.HiddenParts` + nút mắt bảng khung (`ISheetContent.Toggle`); tỷ lệ hình `RoomDeploy.DetailScales`
  → Core `DeployMagnify` (hình phóng: `RoomViewDrawing.Magnify` → dim `Dimlfac`, `GroupInsert` × k — chỗ MỚI tính toạ độ / cỡ của mặt bằng phải nhớ hệ số này); đường cắt qua ký hiệu hướng
  nhìn đã ghim `RoomDeployRules.CutDepth` + `CutKey` trong dấu nguồn; bấm cấu kiện trong block nhóm / mặt cắt → `RoomDeployWatcher.PickedSource / NestedPick` (PointMonitor theo bản vẽ) →
  thông báo nút Sửa → `TPA_ROOM_DEPLOY_PICK`; lanh tô nguồn `RoomDeployRules.LintelSourceKind` → `Services/DeployLintelPanelHost` + `TPA_ROOM_DEPLOY_LINTEL`.
- Chỗ cắt (26/11): `markup.Elev` là toạ độ THẬT, bộ dựng hình theo toạ độ LƯỚI → luôn qua `RoomDeployInput.CutPoint` (`BuildDeploy` đổi bằng `source.ToModel`). Ký hiệu hướng nhìn trên mặt
  bằng triển khai dời riêng → `AdoptDrawingElevMove` (ghim chung, xóa để vẽ lại). Tìm cấu kiện để CHỌN (SetImpliedSelection) chỉ duyệt Model thật, không `ModelEntities`.
- Panel viền (26/11): `ISheetContent.BorderView` (mã hình của viền = `tag.View`) + `DescribeView` / `Toggle(…, view, …)` / `SetViewScale(…, view, …)` — phần riêng hình đi theo HÌNH, không theo
  khung (bộ chung một khung vẫn đúng hình). Phần ẩn được: `RoomDeployRules.TagPart / LevelPart / NotePart`; nét đã dời tay theo nút mắt ở `RefreshKeptRoomTags`. Tỷ lệ hình chỉ mặt bằng.
- Lưới dời tự do + gióng đầu trục (26/11, spec grid-v2 "Gióng đầu trục"): neo `TPA_LUOI_` đặt tại `PlacedGrid.FirstNode()` (1-A), tư thế ở `AnchorPose` — `GridReader.TryRead` gộp độ dời
  của neo, đồng bộ trục so với `TryReadStored` (không cộng hai lần). Block nhóm Hệ trục bị MOVE → `GroupGridMoveSync` (chỉ lưới dời). Grip đầu trục = Core `GridEndAlignment.MoveEnd`;
  grip trục cả trên bản chèn gốc block Hệ trục (`GridGripOverrule.ReadGroupGrids`, cần dictionary đánh dấu `GroupBlockSpaces.MarkSource`); nét đứt gióng ở `GridSelectionWatcher`.
- Lưới chồng (23/11, spec grid-v2 "Ghi chú lưới chồng"): KHÔNG tạo chỗ đặt lưới đè lên chỗ đặt có sẵn (Core `GridStacking.AnyAt`); ⟳ gộp chỗ đặt chồng (`GridSync.RemoveStacked`
  đầu `ViewUpdater.UpdateAll`, trỏ khung / bộ dim / bộ tag / block nhóm sang chỗ giữ lại). Bản chép trục đè đúng chỗ bị bỏ (Core `GridAxisSync.StackedCopiesRemoved`).
- Trục = Polyline (27/11, ADR-0024, spec grid-v2 "Trục = Polyline"): mọi chỗ đọc trục PHẢI nhận cả Polyline (`GridAxisReader.TryRead` / `AnchorOf(Entity)`, lọc lớp bằng `GridAxisCarrier.Is`
  trước khi mở dictionary); đường gãy `GridAxisCarrier.IsLeader` không phải nét CAD / nét tim. Nét `GridAxisRef.Hand` giữ hình người sửa — vẽ lại không vẽ thẳng; lệnh tool
  sửa lưới qua grip → `GridAxisEditSync.ReleaseHand`. Đổi Mã dự án → `ProjectService.Write` đổi tên block tool (`ToolBlocks.RenameAll`) + block nhóm (`GroupBlockSpaces.RenameCode`).
- Ảnh thử 27/11 (spec room-deploy "Ghi chú ảnh thử 27/11"): đường bao / nét đứt bao phòng = `DeployMarkupRules.Boundary(…, DeployWallFaces)` — chỗ MỚI cần đường bao phòng phải truyền mặt tường,
  không dùng `WallMargin` đều — từ 06/12 lấy mặt tường bằng `RoomDeployRules.WallFaces(input, toWalls)` (tường + CỘT giáp phòng; `BoundaryOutline` tự `Cover` để cột nằm trọn
  trong viền), không tự `new DeployWallFaces(…)`; mặt cắt cắt qua `PlannedElev` (chỗ ký hiệu hướng nhìn sẽ đặt / đã dời), không còn "giữa phòng khi chưa dời".
- Nền đối tác N1 (27/11, spec `docs/specs/project/partner-base.md`): mặt bằng CAD đối tác không BIM. `Services/PartnerBaseReader` (quét Model + block lồng, layer hiệu dụng; một lần
  mỗi giao dịch; `EnsureBlock` chép nét vào block `TPA_TK_NEN_DOI_TAC` đổi layer chuẩn — CHỈ gọi khi đang vẽ, không trong đường đọc), `PartnerBaseStore` (NOD), lệnh
  `Commands/ProjectCommands.PartnerBase.cs` (trong `TPA_ROOM_DEPLOY`: từ khóa N, dò + xem trước, bấm góc, bảng chiều cao). Bộ cờ `RoomDeploy.PartnerBase` → `ReadDeploySource`
  thêm tường NGẦM (`PartnerRooms.Walls`, mã `nen:…` — không có trong bản vẽ, đừng tìm theo handle) + nhóm "NEN" cho `GroupInsert`. Không sửa / khóa nét đối tác.
- Nền đối tác N2b (28/11): cửa nền đối tác mã `nen:o:<x;y>;<mẫu>` (`PartnerRooms.OpeningId / TryParseOpeningId`) — `RoomDeployWatcher.ShowPartnerOpeningPanel` → `Services/PartnerOpeningPanelHost`
  → lệnh `TPA_PARTNER_OPENING` (`Commands/ProjectCommands.PartnerOpening.cs`, patch mang khóa ô cửa lúc sửa); ô tự thêm `TPA_PARTNER_OPENING_ADD` / từ khóa T của `TPA_ROOM_DEPLOY`.
  `SelectSource` bỏ qua cửa `nen:o:` (không có cấu kiện trong bản vẽ). Ghi thiết lập + vẽ lại mọi bộ nền đối tác: `SavePartnerAndRedraw`.
- Khe tự khép (28/11): `PartnerBaseReader` gom block mọi layer (trừ cột / layer bỏ qua, cỡ ≤ 4500) vào `PartnerOutline.Blocks`; Core `PartnerRooms.AutoGaps` (block phủ khe → ô cửa,
  xuyên hai mặt → khép, khe trống chỉ khi vùng còn hở — `FindRoom`). Khung block đo một lần mỗi định nghĩa (`_boxes`).
- Mặt cắt 28/11: nét cửa = `DeployPolyline` (Role + `Measures` từng cạnh → `ReadSectionBack` đọc Polyline qua `SectionMeasures.PolylineReadings`); nét thấy lọc `RoomDeployRules.SeenEdge`. Sáng nổi đối tượng mini panel (AGENTS.md mục 32): Host `PanelGlowWatcher` tự sáng vùng chọn; thứ nằm trong block → `SelectionGlow.Focus` (mẫu `RoomDeployWatcher.GlowSource`, gỡ bằng `ClearFocus` khi panel ẩn).
- Lượt 12 (28/11): khối cắt mặt cắt = polyline kín (`AddRect` → `AddShape`, `ClipToBorder` cắt polyline), `RemoveDuplicateLines` cuối mọi hình triển khai, `RoomViewDrawing.Strokes()` để đo nét + cạnh polyline. Tường ngầm nền đối tác lấy vật liệu / hatch theo kiểu tường `deploy.wallType` (`PartnerWalls` → `ReadWallTypes`). Nét đứt bao phòng: layer cũ "TPA_TK_VIEN" = mặc định (layer viền ⚙ Tiêu chuẩn), không báo.
- Lượt 13 (28/11): bề ngang mặt cắt = `RoomDeployRules.SectionSpan` (đoạn đường cắt trong phòng chứa điểm cắt); cột nền đối tác = `SectionSolid` Column "nen:col:i" (`PartnerWalls(…, columns)`), mặt bằng hatch bê tông thật; nét sáng = đường bao + `GlowRules.Dash`, `GlowSource` chỉ đối tượng vừa bấm; Esc trong bản vẽ đóng panel (Host `PanelEscWatcher`).
- C1 tách cấu kiện (28/11, spec `deploy-components.md`): block nền 2 block (`PartnerBaseReader.EnsureBlocks`); nguồn mặt cắt Core `DeployParts` (part.slab / ceiling / floor, mã = phòng) + tường nền "nen:…" → `RoomDeployWatcher.ShowPartPanel` → `Services/DeployPartPanelHost` (đọc số `DeployPartReader`) → lệnh `TPA_ROOM_DEPLOY_PART` (`Commands/ProjectCommands.DeployPart.cs`: phòng qua `IRoomBuilder.SaveRoom` NGOÀI giao dịch, rồi `HideHangers` / `WallTypeId` + vẽ lại). `SelectSource` bỏ qua part.* và mã "nen:". Đà lanh tô dưới: `LintelRules.HasBottom`.
- Len / phào tùy chỉnh (C1d, 29/11): Core `FinishRuns` + `Room.SkirtingRuns / CorniceRuns`; mặt bằng `AddFinishRunLines` khi `deploy.PartShown(hình, SkirtingLinePart)`; đọc lại `Services/FinishRunReader.cs` (`AdoptFinishRuns` đầu `UpdateRoomDeploy` — CHỈ hình đã từng vẽ nét tool, `HadFinishLines`; đổi giấy → mô hình bằng `DeployViewShift.ModelX/ModelY/Magnify`); `RoomDeployWatcher.IsFinishLayer` đánh dấu sau lệnh. Dịch vụ phòng `SaveRoom` (Nội thất) phải chép đủ trường phòng mà panel / bảng sửa (28/11: thiếu → "đổi số chưa được").
- Trần nâng cao (C2, 29/11): Core `CeilingRules` + `Room.CeilingZones / CurtainRuns / LedLines`; mặt bằng `AddCeilingLines` (nguồn `DeployParts.CeilingPlan` → panel Trần qua `DeployParts.PanelKind`; mặt bằng trần = `RoomDeployInput.CeilingPlanIds` từ kịch bản lớp phủ trần, hiện sẵn); mặt cắt profile trong `Section`; đọc lại `AdoptCeilingLines` (cùng `FinishRunReader.cs`); lệnh panel hỏi điểm trên mặt bằng qua `ViewRenderer.PlanMappings`. Mới thêm trường phòng → nhớ chép trong `RoomBuilderService.SaveRoom` + map `ToModel` ở `ReadDeploySource`. Đọc lại nét mặt bằng (len / phào / trần) CHỈ khi `ToolLinesTouched` (nét tool bị xóa / sửa / có nét lạ) — không thì panel đổi số bị nét cũ đè (29/11). Sửa nét trần bằng dim ảo (29/11, lượt 2 hết lag): `Services/CeilingEditSession` (MỘT polyline, mặt tường lưu `WallCache`) + lệnh `TPA_ROOM_DEPLOY_CEILING_EDGE` (`Commands/ProjectCommands.CeilingEdit.cs`, sửa đỉnh polyline), `RoomDeployWatcher.KeepCeilingEdit` (chọn = CHỈ ĐỌC; bỏ chọn KHÔNG tự đồng bộ — nút ✓ sáng), dim qua `ITempDimEditor` (module Tường). Chọn đối tượng trần KHÔNG được ghi bản vẽ (người dùng 29/11: chọn rồi Esc mà vẽ lại = lag).
- Vẽ trần (29/11): đang chọn hình Cắt / Đứng thì nút gọi `ISectionDrawer` (module Cấu kiện, 25/12, spec `ui/draw-any-view.md` mục 12); ở mặt bằng thì nút chỉ đặt `CLAYER` (`Commands/ProjectCommands.CeilingDraw.cs`, `Services/CeilingDrawSession`), người dùng vẽ bằng lệnh CAD bất kỳ (`CurvePoints`). Nét trần đổi KHÔNG BAO GIỜ tự đồng bộ — `RoomDeployWatcher.CeilingAfterCommand` đặt cờ → `CeilingUiState` làm sáng nút ✓ (`TPA_CEILING_APPLY`). Khe rèm vẽ tay = `Room.CurtainSlots`. Tốc độ (30/11, AGENTS.md mục 33): vẽ lại GIỮ mọi đối tượng chưa đổi (`Services/DeployReuse`, Core `DeployItemSignature` → `DeployTag.Sig`) — hàm `make` trong `Put` chỉ được phụ thuộc đầu vào đưa vào chữ ký (+ phần chung `ViewStamp`); tool tự sửa đối tượng rồi đóng vân tay lại thì `WithSig("")`. Sự kiện bản vẽ chỉ ghi layer (`NoteCurve` / `ClassifyCurveLayers`), không đọc thiết lập trong sự kiện.
- Khe LED = máng hắt (30/11): `Room.LedLines` là nét người dùng vẽ (kín = phần hở, hở = mép gờ); hình lấy qua Core `CeilingRules.LedCoves` (cần `insets` mặt hoàn thiện) — KHÔNG đọc `LedLines` như đường tim. Nét nằm trên mặt tường → không có khe (không lấy phía lớn).
- Cửa theo mẫu (30/11, spec `docs/specs/walls/door-views.md`): `RoomViewDrawing.DoorBlocks` → `Services/DoorSampleBlocks` (block `<Mã>_CUA_<mã>_MD/MC`, dấu nội dung ở Comments, tên phụ `_2` khi cùng lần vẽ khác nội dung) — vẽ ở `DrawView` (khóa `/DB/`) và `FillSection`. Mẫu cửa nền đối tác ở `PartnerOpeningType/Override/Manual.Style`; lệnh `TPA_DOOR_SAMPLE` (`ProjectCommands.DoorSample.cs`), đọc nét Cad `Interop/DoorSampleReader`.
- Mẫu mặt bằng cửa nền đối tác (30/11): `PartnerBaseReader.EnsureBlocks` → `PlanDoor` thay bản chèn cửa đối tác bằng block `<Mã>_CUA_<mã>_MB` trong BẢN CHÉP block nền (`_planGaps` theo khóa bản chèn, dấu `|mb:`); định nghĩa block cửa dùng chung `Services/DoorBlockDefinitions`; hỏi mẫu qua Cad `DoorSamplePicker`.
- Ảnh thử mẫu cửa (30/11): nét cửa trong bản chép block nền mang thẻ "opening" (`PartnerBaseReader.TagDoor`, khóa chung `PartnerRooms.CanonicalKey`, mã có bề rộng `…|<rộng>`) → bấm cửa trên mặt bằng phòng = panel cửa; mã theo cỡ `PartnerOpeningType.Sizes` (`PartnerOpeningCodes.Assign` ở `PartnerWalls` + `PartnerBaseStore.Write`); panel giữ `Width`. Nét sáng cam BỎ (`SelectionGlow.Enabled = false`) — `GlowSource` / `Focus` gọi vẫn an toàn nhưng không làm gì.
- DV4 (30/11): block cửa theo mẫu ghi `DoorBlockInfo` (Cad `Interop/DoorBlockRecords`) trong `DoorBlockDefinitions.Ensure` — tham số `info` BẮT BUỘC ở chỗ gọi mới; lệnh `TPA_DOOR_BLOCK_SYNC` (`Commands/ProjectCommands.DoorBlockSync.cs`, tự gửi sau BCLOSE / REFCLOSE qua `EditSync.AfterBlockEdit`) đọc lại block bị sửa; mẫu block động chèn ở `DoorSampleBlocks` (`DoorDynamicSamples.Insert`).
- Chuẩn hóa xref X1 (01/12, spec `docs/specs/project/xref-normalize.md`): `Commands/ProjectCommands.XrefNormalize.cs` — lệnh Session (mở / đóng bản vẽ), phiên `_xrefTab` (file tổng + tab xref); dữ liệu chép qua lại theo Core `XrefNormalize.CopiedKeys / ReturnedKeys`; mục nhớ NOD `TPA_XREF_NORMALIZE` (theo tên block xref).
- Chuẩn hóa xref X3: mở tab chép sổ mẫu cửa (`XrefNormalizeSettings.Doors`, chỉ phần cửa) sang xref; Xong chép sổ mẫu về file tổng cùng bộ kiểu cửa (mã chung dự án).
- Cửa xref trên hình triển khai (02/12, spec xref-normalize "Sửa cửa xref từ hình triển khai"): khóa panel `xref:<mã cửa>` (Core `XrefDoorEdits`), `PartnerOpeningPanelHost` dùng chung; `Commands/ProjectCommands.XrefDoors.cs` (áp, `TPA_XREF_UPDATE`, `TPA_XREF_PICK`), `XrefModels` áp `DoorEdits` khi đọc; nút sáng `Services/XrefUiState`. Cập nhật xref lấy đường dẫn thực từ database đang nạp (`GetXrefDatabase().Filename`), rồi mở và lưu file qua document, không ghép `PathName` cũ từ file tổng; tránh `XrefFileLock` trực tiếp trên xref đang nạp (`eLockViolation`). Sửa trong tab xref vẫn dùng `WallModelEditors`. Sửa tab xref: `OpenXrefTab`.
- Mặt bằng trên xref (02/12 lượt 2) = bản chèn xref thật + XCLIP (`GroupInsert`), có thẻ `TPA_REPR` → `XrefModels` bỏ qua. COPY cụm hình (spec room-deploy "COPY cụm hình"): `RoomDeployWatcher.OnObjectAppended` chỉ nhớ mã →
- Bộ dữ liệu chung (03/12, spec project-share): `Services/ProjectShareStore` (đọc tab / xref / ổ đĩa chỉ đọc, giờ theo dõi `ReadTracked`, ghi CHỈ thông số trong lệnh), `ProjectShareWatcher`
  (so lúc rảnh, chỉ báo — không tự gửi lệnh), icon `Views/ShareChip` (`ShareUiState`), `Commands/ProjectCommands.Share`. Đồng bộ KHÔNG vẽ lại (người dùng 03/12). Bản ghi chung =
  `ProjectShareRules.RecordKeys` — thêm loại thiết lập dùng chung mới thì thêm vào đó (kèm `Valid`); giờ sửa tự ghi qua `EnvelopeStore.WriteNamed`.
  lúc rảnh `ViewRenderer.FindDeployCopies` → `TPA_ROOM_DEPLOY_SYNC` → `AdoptDeployCopies` (`Services/DeployCopyReader`). `ViewReader.All().RoomDeploys` không có hai bộ trùng mã (neo chép ở `CopiedAnchors`).
- Template dự án (V5 07/12, spec free-drawing "V5"; thay Hồ sơ dự án): luật ở Core `Project/ProjectTemplates` (nhóm, gộp theo mã, chỉ thêm thư viện); `Services/ProjectTemplateLibrary`
  (file `%AppData%\TPArch\Templates`, `Backups` — không gọi AutoCAD), `ViewModels/TemplateLibraryViewModel` (thẻ trên `ProjectInfoView`; bấm dòng đặt
  `ProjectCommands.PendingTemplateRequest` rồi gửi lệnh), `Views/TemplateGroupsDialog` + `TemplateGroupsViewModel` (bảng tick, nhớ `project.template.off`),
  `Commands/ProjectCommands.Package.cs` (`LoadGroups` = đường DUY NHẤT ghi template / Gốc / khôi phục: sao lưu → ghi bản ghi đổi trong một giao dịch → thư viện chỉ thêm, KHÔNG vẽ
  lại). Thêm bản ghi thiết lập dùng lại được → thêm vào `ProjectTemplates.RecordKeys` + một nhóm ở `Apply` / `Describe` (kèm test); bản ghi riêng từng file thì KHÔNG thêm.
- Trục cos đồng bộ mọi nơi (07/12, spec free-drawing "Trục cos đồng bộ mọi nơi"): một mẫu CHUNG ký hiệu cos mặt cắt cho cả bản vẽ, trục / ký hiệu đã sửa có mẫu riêng (`LevelAxis.Template`, `DeployLevelMarkSetting.Own` — 23/12) — nút lan đi qua `Services/LevelMarkSharing` (`ToDrawings` từ `TPA_LEVEL_AXIS_EDIT`,
  `ToAxes` từ `TPA_ROOM_DEPLOY_LEVEL`, `Seed` ở `NewDeploy`, `LookForNewAxes` ở `TPA_LEVEL_AXIS`); chỗ MỚI đổi mẫu cos phải đi qua đây. Nét trục cos mọi nơi = `LevelAxes.LineLayer` (Core
  `LevelAxisRules.LineRole`); ký hiệu cos mặt cắt công trình = block mẫu chung lồng trong khung (`ViewRenderer.AddMarkSymbol(…, template)`). Duyệt `AttributeCollection` chỉ qua
  `ToolBlocks.LiveAttributes` / kiểm `IsErased` (thuộc tính đã xóa còn trong danh sách — `eWasErased`, test `AttributeLoopRepoTests`).
- **Sửa chỉ đổi món đang chọn + nút "Áp cho N … khác"** (23/12, ADR-0033 — bỏ nút gạt): panel host giữ `Services/SpreadControl<T>` (`Follow` khi panel nạp món, `Clear` khi ẩn, `Dispose`); lệnh sửa
  xong gọi `Remember(doc, khóa, nhóm, patch)` → đếm món khác sẽ đổi → `Offer(nhãn, handle)`; bấm nút → patch `Spread = true` vào đúng lệnh đó. Khóa KHÔNG dùng handle của nét (vẽ lại đổi handle).
  Trục cos: sửa tên / cos → `Detach` khỏi tầng; lan → ghi tầng (kiểm `ProjectRules.Validate` TRƯỚC khi gắn lại).
- Chuẩn hóa mở rộng V7a (07/12, spec `docs/specs/project/normalize.md`): phiên tab xref = thuộc tính `ProjectCommands.XrefSession` (đổi → `Services/NormalizeUiState.Raise`), tên phiên
  `NormalizeSessionName()` cho thanh đầu palette `Views/NormalizeBar` (✓ Xong · Dọn ngoài vùng · ✕ Hủy — ba lệnh này KHÔNG có nút trên tab). `TPA_XREF_SCOPE` chỉ chạy khi bản vẽ
  hiện hành là tab xref của phiên. Bước chuẩn hóa mới phải hỏi `NormalizeScope.Ask` sau khi hút layer và chỉ xét `scope.Contains(id)` (mẫu `XrefGridCommand`).
- Block đối tác mở tại chỗ V7c (07/12, spec normalize mục 4): block nhóm loại `GroupBlockGroups.Partner` (không tầng / lưới, giữ tên) — Cad `PartnerBlockSpaces` (Open / Reopen /
  Editing / Close), luật Core `PartnerBlockRules` (Problem = lý do không mở, Joins = thứ gì về block khi Xong). Lệnh ghi bản vẽ: `TPA_BLOCK_OPEN` / `TPA_BLOCK_DONE`
  (`Commands/ProjectCommands.PartnerBlocks.cs`, lệnh THƯỜNG — một bước UNDO); `TPA_XREF_NORMALIZE` / `TPA_XREF_DONE` (Session) chỉ chuyển việc bằng `EditSync.SendFollowUp`,
  KHÔNG ghi bản vẽ ở đó (hai bước UNDO). Bỏ phiên = Ctrl+Z, tool không tự hoàn tác. MỌI đường của block tầng lấy danh sách qua `GroupBlockPacker.Levels` (đã trừ block đối tác) —
  code mới duyệt `GroupBlockSpaces.Definitions` cho việc theo tầng phải dùng hàm này. Thanh đầu palette: `NormalizeBlockSession()` (đọc `doc.ReadOnly`) → chỉ hiện ✓.
  Lời nhắc hút layer: từ khóa đặt lại là `X Xóa layer` (không dùng L — "Last" của AutoCAD).
- Dim quét chọn V8a (08/12, spec `docs/specs/project/annotate-free.md` mục 1 + "Kết quả V8a"): `TPA_DIM_AUTO` = quét chọn (không còn bấm lưới). Bộ dim = dim RỜI có XData
  `TPA_DIMSET`, sổ ở NOD `TPA_DIM_REGIONS` (`Services/DimRegionStore` — không đọc được thì KHÔNG ghi đè). Vẽ / cập nhật CHỈ qua `ViewRenderer.SyncDimRegion`
  (`Services/DimRegionRenderer.cs`; luật Core `DimRegionRules.Reconcile` — giữ dim chưa đổi, dim sửa tay, dim đã xóa; `ChangedDims` / `CommonTurn` / `Rebase` nhận lại khi cả
  hình bị xoay, MIRROR / SCALE → giữ nguyên + chuyển Riêng). Tự theo: `Services/DimRegionWatcher` (sự kiện chỉ ghi handle; lúc rảnh chạy thử chỉ đọc → `EditSync.SendFollowUp`
  `TPA_DIM_SYNC_AUTO`; lệnh của chính bộ dim + U / REDO bị bỏ qua) — `EditSync.Mark` KHÔNG thấy lệnh `TPA_*` nên phải có bộ theo dõi riêng. ⟳ gọi `SyncFollowingDimRegions`.
  Mini panel `Services/DimRegionPanelHost` + `Views/DimSetQuickPanel` → `TPA_DIM_SET_EDIT`. Thành viên của bộ = handle nét TIM tường (không phải nét bao — nét bao bị vẽ lại),
  cột, nét CAD, bản chèn block nhóm + tường / cột bên trong (Mở / Trả block không mất dim). Loại đối tượng tool MỚI đo được → thêm vào `DimMembers` + `AddDimSource`; vân tay dim
  (`DimState`) đổi cách tính = mọi dim cũ thành "sửa tay" → đừng đổi khi không cần. Nhánh `dims: true` của `CreateAnnotations` (bộ dim theo lưới) hết được gọi — dọn ở V8b.
- **Tốc độ bộ triển khai phòng (16/12, ADR-0029)**: cần danh sách bộ → `ViewReader.RoomDeploys(tr, db)` (qua block neo), KHÔNG `ViewReader.All(tr, db).RoomDeploys` (quét cả
  Model). Vòng xét / vẽ lại NHIỀU bộ → `renderer.CacheModel()` (phòng / tường / lưới / đồ / khối / xref đọc một lần — `Services/ModelCache.cs`); ghi phòng giữa chừng →
  `ForgetModel()`. Hàm đọc mô hình mới trong renderer: thêm trường vào `ModelSnapshot` (chỉ dữ liệu, không giữ Entity). Đo: `TPA_PERF` + `Stats?.Add(...)` (`PerfStats`).
- **Panel Thiết lập bộ + đổi tên mặt cắt (24/12, spec room-deploy "Panel Thiết lập bộ")**: `TPA_ROOM_DEPLOY_APPLY` đọc lại bộ + phòng từ bản vẽ (`ReadTarget`) rồi chỉ ghi ô vừa đổi
  so với `SettingsSession.Applied` (Core `DeployPanelEdits`) — KHÔNG ghi bản sao lúc mở panel; ô mới trên panel → thêm vào `MergeDeploy` / `MergeRoom` + test. Tên mặt cắt là
  KHÓA HÌNH: trường mới trong `RoomDeploy` có khóa theo hình → thêm vào Core `DeployRenames.Apply`; thẻ nét + block: `Services/DeployRenameAdopter.cs` (gọi MỘT lần mỗi lần vẽ).
