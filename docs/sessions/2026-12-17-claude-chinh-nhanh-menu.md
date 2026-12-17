# 2026-12-17 — Claude (Opus 5.5) — Ô vật liệu 2 cột + chỉnh nhanh trong menu chuột phải (layer: kiểu nét, độ dày, trong suốt)

Nhánh / PR: `claude/chinh-nhanh-menu` (nền main ec16f24 = 0.5.0)

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn: "cân chỉnh lại kích thước của các ô layer và vật liệu tương đồng nhau hơn, … thấy đủ các ô vật liệu mà không phải lăn chuột xuống, tích hợp dòng chỉnh
  nâng cao … vào bước chuột phải vào ô vật liệu … có bảng nhỏ hiện lên luôn, thêm các điều chỉnh nâng cao cho layer, ví dụ kiểu nét, độ dày,… cho tôi xem trước demo".

## Các lượt demo (ảnh dựng từ `SettingsView` thật, chương trình WPF ngoài AutoCAD)
1. Ô vật liệu cùng cao ô layer (A 3 cột / B 2 cột) + bảng sửa nhỏ (Popup) hiện khi chuột phải → "Chọn A nhưng vẫn giữ tên hatch nhỏ nằm dưới tên, chuột phải vào các nút vẫn
   giữ như trước đó, bảng chỉnh nâng cao chỉ xuất hiện khi bấm vào dòng sửa vật liệu và sửa layer".
2. 3 cột 2 dòng + menu cũ + bảng mở từ "Sửa vật liệu… / Sửa layer…" → "cho chữ của loại hatch nhỏ hơn tên vật liệu, để giảm chiều cao nút, … mỗi dòng 2 nút vật liệu, nhưng vẫn
   đủ nhìn hết không cần lăn chuột, bảng sửa vật liệu loại bỏ bớt các chức năng trùng … ưu tiên giữ và đưa chỉnh nhanh vào các dòng khi chuột phải vào nút luôn".
3. 2 cột cao 30 + chỉnh nhanh ngay trong dòng menu (không bảng riêng) → **"duyet"**. Ghi ở spec `settings/system-layers.md` + `material-tiles.md` mục "Sửa 17/12 lượt 4".

## Đã làm
- Core: `LayerStyles.CommonLinetypes`, `LineWeightText`, `ClampTransparency`, `AppliesLinetype / AppliesLineWeight / AppliesTransparency`; `LayerDefinition.StyleSet`
  (JSON `styleSet`, thêm trường có mặc định — không tăng version). Test `LayerStylesTests` (+5).
- Cad `SymbolTables.EnsureLayer` dùng `Applies*` — trước đây Áp chuẩn bỏ qua Continuous / Mặc định / 0 % trên layer đã có (người dùng đổi về mặc định ở tab thì bản vẽ không đổi).
- Module Settings: `LayerRowViewModel` Linetype / LineWeight / Transparency sửa được (đặt `StyleSet`); `LayerTileViewModel` LinetypeChoices / LineWeightChoices / LineWeightText,
  `MenuChoice`; `MaterialRowViewModel.HatchAngle` sửa được, `LayerShort`. XAML: `LayerMenu` / `MaterialMenu` mới (ô nhập trong dòng `MenuField`), ô vật liệu 2 cột cao 30
  (hình 34 × 22, tên 11, mẫu 9), bỏ khung sửa vật liệu dưới bảng + style `SelectedEditor`.
- Ảnh demo bắt được lỗi: `Separator` trong `Tpa.ContextMenu` làm sập khi mở menu (ItemContainerStyle là MenuItem) → bỏ.

## Kiểm tra
- Test Core 2490 xanh; build 2021 + 2025 xanh; ảnh tab + 2 menu dựng từ giao diện thật đã soát.
- Trong AutoCAD: CHƯA (F 1861–1866) — nhất là gõ phím vào ô trong menu (SetFocus Win32) và Áp chuẩn kiểu nét / độ dày / trong suốt.

## Còn dở / việc tiếp theo
- Nếu ô trong menu không nhận phím trong AutoCAD → chuyển Tên / Mã / số sang ô gõ ngay trên ô (như Đổi tên layer).
