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

## Còn dở / việc tiếp theo
- Chưa kiểm trong AutoCAD: HATCH có nhận HPNAME là mẫu riêng (file trong thư mục Hatch của TP Arch) không; Ctrl+Z sau hatch (lệnh `TPA_MATERIAL_HATCH` là một bước riêng, chỉ đổi
  biến / tạo layer); HPLAYER trả lại khi Esc giữa HATCH.
