# 2026-12-17 — Claude (Opus 5.5) — Ô vật liệu: bấm = HATCH AutoCAD, chuột phải = sửa

Nhánh / PR: `claude/o-vat-lieu` (nền main 967b1b3 = 0.4.8)

## Người dùng yêu cầu
- "nâng cấp các nút vật liệu, khi bấm vào nút sẽ bật chức năng hatch mặc định của cad, vật liệu chưa gán layer mặc định là layer trong hplayer, các chức năng chỉnh chuyên sâu
  cho nút vật liệu sẽ dùng chuột phải vào nút, chỉnh kích thước nút lại cho demo vật liệu lớn hơn dễ nhìn hơn, cho tôi xem trước giao diện thay đổi"

## Đã làm
- Xem trước bằng ảnh dựng từ `SettingsView` thật (chương trình WPF ngoài AutoCAD, nạp DLL acad2021 + mẫu .pat của máy): A (3 cột hình trên), B (2 cột cao 58), B2 (cao 44, tên + mẫu),
  B3 (cao 36, chỉ tên), menu chuột phải.
- Core: `MaterialDefinition.LayerId` (JSON `layerId`, rỗng không ghi); `MaterialRules.CopyName` / `Copy`; `LayerGroups.Find` (Route dùng lại). Test `MaterialRulesTests`.
- Lệnh `TPA_MATERIAL_HATCH` (`StandardsAssignCommands`): HPNAME (lỗi → báo, không chạy HATCH với mẫu cũ), HPSCALE = `HatchPatternCatalog.ScaleFor` theo tỷ lệ tab, HPANG; layer riêng →
  tạo layer nếu thiếu, HPLAYER tạm + `Services/HatchLayerRestore` (nghe CommandWillStart / Ended / Cancelled / Failed của một bản vẽ, bỏ qua lệnh trong suốt khi HATCH đang chạy,
  gỡ ngay sau khi trả); rồi `SendStringToExecute("_.HATCH ")`. `TPA_MATERIAL_ASSIGN` đưa hatch vào layer riêng (chỉ tạo layer khi vùng chọn có hatch).
- Giao diện: `MaterialTile` 2 cột cao 44 (hình 52 rộng, viền cam khi thiếu mẫu, `SubText` = mẫu · layer riêng), `MaterialMenu`; `MaterialRowViewModel.LayerId / LayerText /
  LayerChoices / SubText`; `SettingsViewModel` `EditMaterialCommand`, `DuplicateMaterialCommand`, `RemoveMaterialCommand(row)`, `RefreshMaterialLayers`. `Tpa.MenuItem` (Dark.xaml) thêm
  menu con (PART_Popup, mũi tên, cuộn khi dài). `CommandPlacements.Elsewhere` thêm lệnh mới.

## Người dùng đã chốt (trong chat)
- Bố cục B rút gọn, chọn **B2** (2 cột, cao 44, tên + mẫu hatch) — spec `settings/material-tiles.md` câu 1.
- Bấm ô khi đang chọn → **đổi hatch đã chọn**; chưa chọn → HATCH AutoCAD — câu 2.
- Menu **5 mục** (bỏ "Đổi hatch đang chọn" vì bấm trái đã làm; layer gom menu con) — câu 3.

## Kiểm tra
- Test Core: xanh (2477). Build 2021 + 2025: xanh. Ảnh tab + menu con dựng từ giao diện thật đã soát (ô layer riêng hiện "· A_Text", ✓ đúng dòng, Nhân bản ra "Tên (2)").
- Người dùng thử AutoCAD: CHƯA (AutoCAD của người dùng đang mở) — F 1849–1854.

## Lượt 2 (nhánh `claude/o-layer-icon` — PR #123 đã gộp và phát hành 0.4.9 trước khi đẩy lượt này)
- Người dùng gửi ảnh chụp tab có ghi chú: đổi icon Áp chuẩn / Bộ chuẩn / Hút "tinh tế hơn", layer 4 nút một hàng, "tích hợp điều chỉnh nâng cao vào từng nút giống ô vật
  liệu", bỏ 2 ô Dim / Hatch ("nút layer nào được chọn thì bên mép ngoài hiện nét cam đánh dấu"), bỏ khung sửa, ô vật liệu thấp thêm. "Cho xem demo trước".
- Dựng ảnh từ giao diện thật + bảng mẫu icon (3 mẫu mỗi nút). Người dùng chọn: Áp chuẩn **A3** (mũi tên xuống khay), Bộ chuẩn **giữ hiện tại**, Hút **E1** (ống hút
  thanh), đánh dấu **bỏ nét cam, giữ chữ D / H** — ghi ở spec `system-layers.md` mục "Sửa 17/12 lượt 2".
- Làm: `LayerTileViewModel` (`RouteLetter`, `IsNormal`, `IsRenaming` / `EditName` / `StartRename` / `CommitRename` / `CancelRename`), bỏ `SelectedLayer` / `ClearRouteCommand`,
  `MakeRoute` bấm lại = bỏ; XAML `LayerMenu` mới, bỏ `RouteTile` / `RouteMenu` / `LayerEditor` / `TileEditorHost`, lưới 4 cột; `GridCard` nhận Padding (ô vật liệu 38, lề 3 —
  ảnh đầu bị cắt chân chữ dòng 2, đã sửa); icon `Tpa.Icon.Stamp` / `Tpa.Icon.Eyedropper` mới. F 1855–1858, viết lại F 1844–1846. Test 2477, build 2021 + 2025.
- Người dùng thêm: "khi chỉnh kích thước tab của tool thì phải nhớ lại, đưa vào PR 124". GUID của PaletteSet không giữ bề rộng ổn định → tool tự nhớ trong
  ui.json: dock chỉ nhớ bề rộng (`paletteDockedWidth`, bề cao theo cửa sổ AutoCAD), nổi nhớ rộng × cao; Core `PaletteSizeMemory` (kẹp trong [cỡ tối thiểu, màn hình],
  4 test), Host đặt lại ngay sau lần hiện đầu (dock bỏ qua Size → thả nổi, đặt, dock lại), `SizeChanged` chỉ ghi nhớ, 400 ms sau mới ghi file. F 1859–1860. Test 2481.

## Còn dở / việc tiếp theo
- Chưa kiểm trong AutoCAD: HATCH có nhận HPNAME là mẫu riêng (file trong thư mục Hatch của TP Arch) không; Ctrl+Z sau hatch (lệnh `TPA_MATERIAL_HATCH` là một bước riêng, chỉ đổi
  biến / tạo layer); HPLAYER trả lại khi Esc giữa HATCH.
