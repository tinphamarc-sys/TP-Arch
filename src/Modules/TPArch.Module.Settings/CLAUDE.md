# Module Cài đặt (TPArch.Module.Settings) — tab "⚙ Tiêu chuẩn"

Ảnh mẫu: `docs/reference/sxcad-ui/05-cai-dat.png`. Specs: `docs/specs/settings/`. Quyết định: ADR-0005.

## Vai trò

- Nạp ĐẦU TIÊN (`Order = 1`): đọc `standards/*.json` → tạo `SettingsService` → `host.RegisterService<ISettingsService>()`.
  Module khác lấy cài đặt bằng `host.GetService<ISettingsService>()?.GetCurrent()` — không đọc JSON / NOD trực tiếp.
- Tab "Cài đặt" (`TabOrder = 90`, cuối palette).

## Luồng lưu (rule: nút chỉ gọi lệnh)

Tab sửa bản nháp → bấm Lưu → ViewModel kiểm tra (`SettingsValidator`) → `service.Pending = bản nháp` →
gửi `TPA_SETTINGS_SAVE` → lệnh ghi NOD `TPA_SETTINGS` + tạo / cập nhật màu layer → `service.RaiseChanged()` → tab nạp lại → tiêu chuẩn có đổi (so JSON)
thì lệnh tự xếp hàng `TpaCommandNames.RefreshAll` (tường, cấu kiện, phòng, khung nhìn, khung bản vẽ — như ⟳ đầu khung; 02/11).

## Vị trí code

| Việc | Ở đâu |
| --- | --- |
| Kiểu dữ liệu, quy tắc tính, kiểm tra hợp lệ, đọc JSON | `src/Core/TPArch.Core/Settings/` (có test) |
| Đọc file standards, đọc / ghi NOD, SettingsService | `src/Infrastructure/TPArch.Standards/` |
| Lệnh | `Commands/SettingsCommands.cs` |
| Giao diện | `ViewModels/`, `Views/` |
| Hộp chọn màu / danh sách hatch của AutoCAD | `Services/` (sau interface `IColorPicker`, `IHatchPicker`; bảng chọn + ảnh xem trước hatch dùng chung ở `TPArch.UI/Hatching`) |

## Ký hiệu tag (tags-v2 T3 / T4, 24/10 — sửa 25/10)

- Dữ liệu `ProjectSettings.TagSymbols` (Core `Settings/TagSymbols.cs`), mặc định `standards/symbols.json`.
- Tab chỉ hiện tóm tắt (mục 6); sửa ở bảng giữa màn hình `TPA_TAG_SYMBOLS` (`Commands/TagSymbolCommands.cs` → `Views/TagSymbolsDialog`,
  `ViewModels/TagSymbolsDialogViewModel`, xem trước `Views/TagSymbolPreview`). Lệnh ghi THẲNG vào bản vẽ (không qua Pending / Lưu của tab;
  nếu tab có bản nháp thì chép `TagSymbols` vào bản nháp) rồi gửi `TPA_VIEW_UPDATE` vẽ lại tag.
- Bảng: 1. tạo từ mẫu (tool + ★ thư viện) → 2. chỉnh (hình, dòng + cỡ chữ từng dòng, đệm, kẻ ngang) → 3. ★ lưu thư viện cá nhân
  `Services/TagSymbolLibrary` (`%AppData%\TPArch\Symbols\tag-symbols.json`). "Block công ty" bỏ 25/10. Tag trong bản vẽ là block có thuộc tính
  (ADR-0010) — vẽ ở module Project.

## Thêm một mục cài đặt mới

1. Thêm trường vào `ProjectSettings` (+ `[DataMember]`, mặc định trong `SetDefaults`) — thêm trường có mặc định thì KHÔNG tăng version.
2. Thêm vào file `standards/*.json` tương ứng + `StandardsParser` nếu là file mới.
3. Kiểm tra hợp lệ trong `SettingsValidator` + test.
4. Hiện trên tab: property trong `SettingsViewModel` (đọc trong `Reload`, ghi trong `BuildSettings`) + XAML.

## Khung tên (27/10)

- Mục 7 trên tab: đơn vị thiết kế / người vẽ → `ProjectSettings.TitleBlock` (chuyển từ tab Dự án). Module Bộ bản vẽ đọc qua `SheetRenderer.InfoFrom(project, settings)`
  (trống → giá trị cũ của dự án). `ISettingsService.RaiseChanged` (Abstractions) để module Công trình báo sau khi nạp hồ sơ / về mặc định.

## Giao diện làm lại (02/11)

- Tab theo nguyên tắc giao diện 3 / 11 / 12 / 19 (spec `settings-tab.md`): Gốc + Lưu là icon cạnh tên tab (`shell:TabHeader.Actions` trong `SettingsView`);
  bảng có hàng icon ＋ / thùng rác + chữ mờ đếm (`MaterialsSummary`, `DoorTypesSummary`); giải thích ở chú thích rê chuột tiêu đề cột.
- Bỏ `ReloadCommand` ("Bỏ thay đổi") và `ReapplyWallsCommand` (⟳ đầu khung đã vẽ lại tường). Nhóm Chiều cao tường bỏ khỏi tab — chỉ còn thẻ nhắc khi bản vẽ
  cũ có `WallHeight.Manual` (`ManualHeightNote`, `UseLevelHeightCommand`). Dữ liệu `WallHeight` / `Levels` giữ nguyên (BuildSettings chép từ bản đã nạp).
- Ký hiệu tag hiện bằng hình: `TagKindRow.Preview` (vẽ bằng `TagSymbolPreview.Render`).

## Gộp vào tab dùng nó + hatch (02/11)

- Loại cửa: bảng `TPA_DOOR_CATEGORIES` (`Commands/DoorCategoryCommands`, `Views/DoorCategoriesDialog`, `ViewModels/DoorCategoriesViewModel`), nút ở tab Cửa; ghi thẳng
  bản vẽ + chép vào `Pending` nếu có. Ký hiệu tag: ô hình ở tab Chú thích (module Project `TagTilesViewModel`), ảnh vẽ bằng `TPArch.UI.Symbols.TagSymbolPreview`
  (chuyển từ `Views/`). Tab Tiêu chuẩn chỉ còn Tỷ lệ & chữ, Vật liệu, Layer & màu, Đặt tên, Khung tên.
- Bảng chọn hatch: `Services/AcadHatchPicker` truyền hàm Thêm thư viện (OpenFileDialog → `HatchPatternCatalog.ImportLibrary` → `HatchPreviewCache.Reset`).
- Hatch theo mật độ (07/11, ADR-0018): bảng Vật liệu cột "Mật độ" = `MaterialDefinition.HatchSpacing` (mm khi in); tỉ lệ hatch tự tính lúc vẽ (Core `HatchDensity`, Cad
  `HatchPatternCatalog.ScaleFor`) — không còn nhân tay theo tỷ lệ. `standards/materials.json` = bảng hatch công ty.
- Triển khai phòng TK7 (03/11): `ProjectSettings.Construction` (Core `Settings/Construction.cs`, `standards/project-defaults.json` mục `construction`: sàn kết cấu, lớp sàn, lớp trần, len) — chưa có ô trên tab (sửa trong bảng Triển khai, ghi vào phòng); `standards/materials.json` thêm BTCT, vữa lót, vữa trát, gạch lát, thạch cao.

## Kiểu C giai đoạn 2 (15/12, ADR-0028)

- Khung tên CHUYỂN về tab Dự án (`ProjectInfo.Company / Author / Lead / Checker / Phase / Date`); `SheetRenderer.InfoFrom` lấy thông tin dự án trước, trống → `ProjectSettings.TitleBlock`
  (dữ liệu cũ vẫn đọc). Tab ⚙ không còn mục Khung tên; template mang các ô qua `TitleBlockSettings` (Core `ProjectTemplates.Create / Apply`).
- Tab: chip tỷ lệ (`ScaleChoice`), chữ dim mm giấy (`Dim.Style.TextHeight` — Lưu đổi Dimtxt mọi kiểu dim cùng tên gốc, `SettingsCommands.UpdateDimText`), ô lọc chung (`Filter` → `LayersView`
  / `MaterialsView`), ô layer / vật liệu 2 cột + khung sửa dòng chọn, ô chèn {DA} {VITRI} {NHOM}.
- Gán / hút: `Commands/StandardsAssignCommands.cs` (`TPA_LAYER_ASSIGN`, `TPA_LAYER_PICK`, `TPA_MATERIAL_ASSIGN`, `TPA_MATERIAL_PICK`); VM đặt dòng vào `Services/StandardsPick` rồi gửi lệnh,
  lệnh hút báo lại qua sự kiện `LayerPicked / MaterialPicked`. Gán chỉ dùng vùng chọn sẵn (không hỏi), đối tượng trên layer khóa bỏ qua.

## Layer hệ thống · ô gộp · layer dim / hatch (17/12, spec `docs/specs/settings/system-layers.md`)

- Ô layer = `ViewModels/LayerTiles.cs` (`LayerTileViewModel` gom các `LayerRowViewModel` cùng tên layer qua Core `LayerGroups.Group`; `LayerRouteViewModel` = 2 ô Dim / Hatch cuối nhóm).
  Dữ liệu vẫn là `Layers` (một dòng một loại đối tượng); `NormalLayers` / `SystemLayers` dựng lại bằng `RebuildTiles` (sau nạp, thêm, đổi tên làm đổi cách gom).
- Bấm ô: đang chọn đối tượng → `TPA_LAYER_ASSIGN`, không → `TPA_LAYER_CURRENT`. Chuột phải (layer thường) → `TPA_LAYER_ROUTE` (DIMLAYER / HPLAYER) + ghi `ProjectSettings.DimLayer` / `HatchLayer` vào nháp.
- Lượt 2 (17/12): ô 4 cột, KHÔNG còn ô Dim / Hatch cuối nhóm (`DimRoute` / `HatchRoute` chỉ còn giữ trạng thái — chữ cam `LayerTileViewModel.RouteLetter`) và KHÔNG còn khung sửa; menu `LayerMenu` = Đổi tên (`IsRenaming` / `EditName`, phím ở `SettingsView.OnLayerRenameKeyDown`) · Màu · Làm layer dim / hatch (bấm lại = bỏ, `MakeRoute`).
- Áp chuẩn: `DrawingSettingsStore.ApplyLayers` bỏ layer hệ thống chưa có (`LayerGroups.ShouldApply`), rồi `StandardsAssignCommands.ApplyRoutes`. Tab tô ô hiện hành theo `StandardsPick.CurrentLayer` (module nghe CLAYER).

## Ô vật liệu (17/12, spec `docs/specs/settings/material-tiles.md`)

- Bấm ô (`AssignMaterial`): đang chọn → `TPA_MATERIAL_ASSIGN` (đổi hatch đã chọn, layer riêng nếu có), không → `TPA_MATERIAL_HATCH` (HPNAME / HPSCALE / HPANG rồi `_.HATCH`; layer riêng → HPLAYER tạm, `Services/HatchLayerRestore` trả lại khi HATCH xong / hủy). Bấm KHÔNG mở khung sửa.
- Chuột phải = `MaterialMenu` (Sửa / Mẫu hatch / Layer ▸ / Nhân bản / Xóa); menu con Layer = `MaterialRowViewModel.LayerChoices`, dựng lại ở `RefreshMaterialLayers` (gọi trong `UpdateRoutes` + đổi tên layer). Layer riêng lưu `MaterialDefinition.LayerId` (id dòng layer thường, rỗng = theo layer hatch).
- Lượt 4 (17/12): KHÔNG bảng sửa / khung sửa — chỉnh nhanh trong dòng menu: `MaterialMenu` = Tên / Mã / Mật độ / Góc (ô nhập trong dòng — BỎ ở lượt 6, xem dưới; xử lý cũ
  `OnMenuFieldMouseDown` (SetFocus Win32 cho menu) / `OnMenuFieldKeyDown`) · Mẫu hatch… · Layer ▸ (`LayerShort`) · Nhân bản · Xóa; `LayerMenu` thêm Kiểu nét ▸ / Độ dày ▸
  (`LayerTileViewModel.LinetypeChoices` / `LineWeightChoices`, `MenuChoice`) + Trong suốt. Sửa ở tab → `LayerDefinition.StyleSet` = Áp chuẩn đặt cả giá trị mặc định.
  `Tpa.ContextMenu` KHÔNG nhận `Separator` (ItemContainerStyle MenuItem → sập khi mở menu). Ô vật liệu 2 cột cao 30.
- Lượt 5 (17/12): ô layer HAI TẦNG (`LayerTile`: tên trên, `Strip` nét mẫu dưới); ô hiện hành = lớp `Fill` (Tpa.Accent, Opacity 0.35) trong `LayerCard` + dải tối dưới nét.
  Màu vật liệu `MaterialRowViewModel.Color` / `ColorLabel` / `SwatchColor` (ByLayer → màu layer hatch, truyền qua `SetLayerInfo`) — cũng là màu nét hình hatch trên ô (`Views/MaterialHatchConverter`, 18/12) / `PickColorCommand` (`IColorPicker.PickWithByLayer`);
  lệnh: HPCOLOR tạm trong `TPA_MATERIAL_HATCH` (`HatchLayerRestore` trả NHIỀU biến), `hatch.ColorIndex` trong `TPA_MATERIAL_ASSIGN`. Spec material-tiles "lượt 5".
- Lượt 6 (17/12): ô nhập TRONG menu chuột phải không gõ được trong AutoCAD → bỏ `MenuField` / `OnMenuField*`; menu chỉ còn dòng bấm (Tên… / Mã… / Mật độ… / Góc… /
  Trong suốt…, giá trị chữ mờ), ô gõ hiện TRÊN ô (`MaterialRowViewModel.BeginEdit` / `CommitEdit`, `LayerTileViewModel.StartTransparencyEdit`; style `TileField`, phím ở
  `SettingsView.OnTileFieldKeyDown` / `OnTileFieldLostFocus`; số đọc bằng Core `TileFieldInput`). KHÔNG đặt ô nhập trong ContextMenu / Popup (api-cheatsheet pitfalls).
- Lượt 7 (17/12): ô gõ NGAY TRONG menu chuột phải — menu = `TPArch.UI.Controls.MenuWindow` (cửa sổ tự `Activate()`, KHÔNG phải ContextMenu); nội dung = DataTemplate `LayerMenu` /
  `MaterialMenu` (DataContext = ô, `Tag` của cửa sổ = `SettingsViewModel`), mở ở `SettingsView.OnTileMenu` (EventSetter PreviewMouseRightButtonUp trong `LayerCard`). Dòng =
  `Tpa.MenuRow` (Tag=True → ✓; có ContextMenu → menu con ›), ô gõ = style `MenuField` (Tag = tên ô) → `OnMenuFieldKeyDown` / `OnMenuFieldLostFocus` → `MaterialRowViewModel.ApplyField`,
  `LayerTileViewModel.ApplyName` / `ApplyTransparency`. Bỏ ô gõ trên ô của lượt 6 (`BeginEdit` / `TileField`…); đổi tên trên ô chỉ còn cho layer mới thêm (＋). Ô layer xếp A–Z
  (`LayerGroups.SortByName` ở `RebuildTiles` + `OnTileChanged` — hai chỗ phải cùng thứ tự).
- Lượt 8 (17/12): ô **Độ giãn nét** trong `LayerMenu` (Tag `LinetypeScale`, đơn vị ×) → `LayerTileViewModel.ApplyLinetypeScale` → `LayerRowViewModel.LinetypeFactor`
  (`LayerDefinition.LinetypeScale`, 0 = 1). Hệ số vào bản vẽ = XData `TPA_LTF` của layer (Cad `LayerLinetypeScales`, ghi ở `SymbolTables.EnsureLayer`); nét tool mới nhân hệ số
  trong `AppendTo` / `AppendToCurrentSpace`, chỗ tự đặt độ giãn dùng `LayerLinetypeScales.Set` (KHÔNG gán `LinetypeScale =` trần — mất hệ số); Áp chuẩn đổi nét tool đã vẽ
  (`RescaleTool`). Spec `system-layers.md` mục "Độ giãn nét".
- Kiểu D (18/12, spec design-system mục 9): ô layer 3 cột; `LayerCard` = các lớp nền `Bd` (rê chuột / hiện hành `Tpa.Tone.Accent.Soft`) → chữ → vạch cam `Bar` (hiện hành).
  Thay lớp `Fill` của lượt 5. Gán layer / vật liệu xong KHÔNG có hiệu ứng trên ô (người dùng 18/12 bỏ nền xanh "vừa gán" — đừng thêm lại), chỉ thông báo nhỏ. Ô vật liệu: tên + `SubText` (tên mẫu hatch mờ, "Không hatch", "· chưa cài" màu Warn) — KHÔNG hiện mã, không hiện số đối tượng đang chọn (người dùng chốt).
  `MaterialRowViewModel.IsCurrent` luôn false (dùng chung `LayerCard`).
- Số ô một hàng (18/12 lượt 2, spec design-system mục 9): số lượng trên đầu khối = nút `CountButton` (Tag Layer / Material) → `SettingsView.OnColumnsClick` →
  `MenuWindow.Show(…, vm.ColumnsChoice(materials), ColumnsMenu)`; `SettingsViewModel.LayerColumns` / `MaterialColumns` đọc / ghi `ToolState` (`settings.layers.columns` /
  `settings.materials.columns`, Core `TileColumns.Normalize`), `UniformGrid Columns` bind thẳng. Ô vật liệu: Style của ItemsControl đổi `ItemTemplate` theo `MaterialColumns`
  (`MaterialTile` / `MaterialTile3` / `4` / `5`, hình chung `MaterialSwatch` — ContentPresenter chứa nó PHẢI có Height vì `LayerCard` căn giữa dọc).

## Số lẻ đơn vị (19/12, spec `docs/specs/settings/drawing-units.md`)

- Dòng **Số lẻ** cuối lưới Tỷ lệ & chữ: `SettingsViewModel.UnitsFollow` / `UnitsPrecision` ↔ `ProjectSettings.Units` (Core `UnitsSettings`, `UnitRules.ToSettings` — tắt + 0 = null).
- Đặt LUPREC: `Services/UnitsFollower` (mở / tạo bản vẽ → Idle, một lần mỗi Database, chỉ khi nút gạt bật) + `SettingsCommands.ApplyUnits` trong Lưu / Áp chuẩn. Nút gạt = style `Tpa.Switch`.

## Hút để thêm ô (19/12, spec `docs/specs/settings/harvest.md`)

- Icon hút cạnh LAYER / VẬT LIỆU THÊM ô mới (không còn chỉ báo ô khớp): `TPA_LAYER_PICK` / `TPA_MATERIAL_PICK` lặp GetEntity (AllowNone, Enter = xong), đọc bằng `doc.ReadOnly`, báo
  `StandardsPick.LayerPicked(PickedLayer)` / `MaterialPicked(PickedHatch)` → `SettingsViewModel.OnLayerPicked` / `OnMaterialPicked` dựng ô qua Core `StandardsHarvest` (bản nháp, chờ Lưu).
- Máy chưa có mẫu → Cad `HatchPatternCatalog.FromHatch` (mọi kiểu trừ U; Core `PatWriter.FromDrawnLines` bỏ tỉ lệ / góc) → `StandardsPick.AddPendingPattern` (chờ, `SettingsModule.WithPendingPatterns`
  cho ảnh xem trước, `HasChanges` sáng icon Lưu). Lưu (`SettingsCommands.CopyHatchPatterns`, 19/12 lượt 2): mẫu vật liệu không phải AutoCAD gốc (Core `StockHatchPatterns`) chưa có
  .pat trong thư viện TP Arch → ghi `<TÊN>.pat` (nguồn: chờ → máy → `FindInDrawing`), không ghi đè. Hatch User-defined bỏ qua.

## Icon Lưu (19/12)

- `IsDirty` = bản nháp KHÁC bộ đã lưu: `Reload` ghi `_savedSnapshot` (Core `SettingsStorage.Snapshot(BuildSettings())`), `MarkDirty` so lại — thêm rồi xóa ô / đổi rồi trả lại → icon mờ.
  Mọi chỗ đổi dữ liệu gọi `MarkDirty()` SAU khi đã đổi.

## Kiểu dim (19/12, spec `docs/specs/settings/dim-style.md`)

- Khối "Kiểu dim" dưới Tỷ lệ & chữ = `ViewModels/DimStyleViewModel` (`SettingsViewModel.DimStyle`, Expander `DataContext="{Binding DimStyle}"`); ô Chữ dim chuyển vào đây.
  `Load(saved)` trong `SettingsViewModel.Load`, `Write(settings)` trong `BuildSettings` (Khoảng lớp đổi → `Dim.SpacingPaper`). Nhãn ô khác bộ đã lưu = cam (`Edited[<DimField>]`, style `DimLabel`).
- Hút mẫu `TPA_DIM_SAMPLE_PICK` → `StandardsPick.DimPicked` → Core `DimStyleRules.FromDimension`; mẫu chờ ở `StandardsPick.PendingDimSamples`, Lưu ghi `TP Arch\Thư viện\Dim` (Core `DimSampleLibrary`).
- Áp dim chọn `TPA_DIM_APPLY` (đọc `StandardsPick.PendingDimApply` = bản nháp + `DimStyleRules.Changes`) → override từng dim (`DimStyles.ApplyOverrides`) + `DimRows.Respace` → `DimApplied` → ô về như chuẩn.
- Bố cục (19/12 lượt 2, làm gọn theo demo): style cục bộ `DimField` / `DimHint` / `DimSysvar` / `DimArrowList` (mũi tên một hàng) / `DimSwatch` / `DimChipButton` / `DimChipBox`;
  chip "Tạo cho" và ô thêm "1: [ ] ＋" cùng MỘT ItemsControl (phần tử cuối `DimScaleChip.Adder()`, `IsAdd`) để ô thêm không xuống dòng riêng — đếm tỷ lệ bỏ phần tử này.
- Áp chuẩn: `DrawingSettingsStore.ApplyDimStyles` tạo / GHI ĐÈ `<tên>_1.<tỷ lệ>` (`DimStyles.Write`) cho `DimStyleRules.ScalesToApply`, đặt hiện hành, tính lại dim kiểu bị ghi đè.
