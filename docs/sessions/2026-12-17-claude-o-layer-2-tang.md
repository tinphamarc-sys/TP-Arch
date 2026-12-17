# 2026-12-17 — Claude (Opus 5.5) — Ô layer hai tầng, bỏ khoảng trống đầu tab, màu vật liệu

Nhánh / PR: `claude/o-layer-2-tang` (nền main 5e78cd0 = 0.5.1)

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn: "thiết kế lại nút dễ nhìn hơn, hiện tại hơi nhức mắt, có thể theo phương án chữ và nét xếp trên và dưới" + (mũi tên vào menu chuột phải vật liệu)
  "thêm nút vuông chỉnh màu riêng … mặc định là màu by layer", "cho tôi xem demo trước".
- Ảnh khoảng trống dưới tên tab: "chọn 4 cột, nhưng giảm tiếp chiều cao của từng nút thêm, loại bỏ không gian trống".
- "màu cam khi chọn nút chuyển thành đặc" → "cho cam mờ lại" → **"duyet 35"**.

## Các lượt demo (ảnh dựng từ `SettingsView` thật, chương trình WPF ngoài AutoCAD)
1. Ô layer A (3 cột, tên trên / nét dưới) / B (4 cột) + menu vật liệu có dòng Màu (ByLayer / Màu 1).
2. 4 cột cao 26 + đầu tab không còn ô 22 px (chip ngữ cảnh cạnh tên).
3. Ô hiện hành cam đặc (chữ trắng, nét trên dải tối) — 3 layer hiện hành khác nhau.
4. Cam mờ 35 / 50 / 65 % → chọn 35 %.

## Đã làm
- Core: `MaterialDefinition.Color` (JSON `color`, chỉ ghi khi khác ByLayer — dấu bộ cũ không đổi), `MaterialColors` (ByLayer 256 / ByBlock 0, `Label`, `HatchVariable`,
  `SameHatchVariable` — HPCOLOR "." → xét CECOLOR), `MaterialRules.Copy` chép màu. Test `MaterialRulesTests` (+8 ca).
- Module Settings: `LayerCard` lớp `Fill` cam mờ 35 % khi `IsCurrent`; `LayerTile` hai tầng (`Strip` nét dài, dải tối khi hiện hành, tên đậm); `MaterialMenu` dòng Màu…
  (ô vuông `SwatchColor` — ByLayer = màu layer hatch truyền qua `SetLayerInfo`); chấm màu trên ô vật liệu; `IColorPicker.PickWithByLayer` (hộp màu AutoCAD
  `IncludeByBlockByLayer`); `TPA_MATERIAL_HATCH` đặt HPCOLOR tạm (nhớ trước khi đổi, `HatchLayerRestore` trả nhiều biến, trả lần chờ cũ TRƯỚC khi đọc giá trị — trước đây
  lần chờ cũ có thể đè HPLAYER vừa đặt); `TPA_MATERIAL_ASSIGN` đặt `hatch.ColorIndex`.
- UI: `TpaShell` đầu tab một hàng cao 26 (icon · tên · chip ngữ cảnh), mô tả tab → chú thích rê chuột; bỏ `ShellViewModel.HasNoContext`. `design-system.md` cập nhật dòng ngữ cảnh.

## Kiểm tra
- Test Core 2498 xanh; build 2021 + 2025 xanh; ảnh tab (ô hiện hành A_Border), menu vật liệu ByLayer / Màu 1, chấm đỏ trên ô dựng từ XAML thật đã soát.
- Đầu tab `TpaShell` chỉ kiểm qua build (ảnh demo dùng bản dựng lại phần đầu tab).
- Trong AutoCAD: CHƯA (F 1874–1880) — nhất là HPCOLOR nhận "BYLAYER" / số Index và trả lại ".".

## Còn dở / việc tiếp theo
- Nếu AutoCAD không nhận HPCOLOR như trên → đổi màu hatch mới sau khi HATCH xong (ghi nhớ hatch vừa thêm) thay vì đặt biến.
