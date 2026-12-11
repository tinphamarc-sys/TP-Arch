# 2026-12-11 — Claude Opus 5.5 — Mini panel trục: ô "Giảm dần"

Nhánh / PR: `claude/truc-giam-dan`

## Người dùng yêu cầu
- (Ảnh mini panel Trục A, lưới A–E / 1–4) "bên cạnh tên trục thêm nút kiểm vào sẽ có chức năng đánh lại chữ và số giảm dần, A-Z => Z-A (tương tự số), lưu ý: chỉ đổi
  nội dung bên trong bóng, không ảnh hưởng kích thước lưới trục".

## Đã làm
- Core `GridAxisEdits.IsDescending(system, axisId)` (tên trục đầu > tên trục cuối của nhóm: cùng đuôi số → theo số, chữ trục → theo bảng chữ bỏ I / O, còn lại theo chữ;
  null = trục lẻ / nhóm < 2 trục / không so được) và `SetDescending(source, axisId, descending)` (đảo danh sách tên của nhóm khi thứ tự khác ô; trục phụ gắn trục trong
  nhóm có tên bắt đầu bằng tên một trục của nhóm — "2a", kể cả gắn trục 3 — đổi phần đầu theo tên mới; kiểm trùng; `GridTable.Commit`). Id trục giữ nguyên → cấu kiện gắn
  lưới, bóng riêng, khoảng, đầu trục không đổi. `GridAxisInfo.Descending`.
- Module Project: `GridAxisPatch.Descending`, `GridAxisQuickViewModel.Descending` / `CanReverse`, lệnh `TPA_GRID_AXIS_EDIT` thêm nhánh; XAML ô "Giảm dần" cạnh ô Tên,
  "Đánh lại sau" xuống dòng dưới (panel 268 không đủ chỗ ba ô một hàng).
- Test: `Descending_Reverses_Only_Names_And_Keeps_Positions`, `Descending_Numbers_Compare_By_Value_And_Sub_Axes_Follow_Their_Axis`.
- Docs: spec grid-v2 mục Giao diện 7, free-drawing bảng mini panel, CHANGELOG, test-autocad F 1390 + F 1650.

## Người dùng đã chốt (trong chat)
- Giảm dần chỉ đổi chữ trong bóng, không đổi kích thước lưới (ghi vào spec grid-v2).

## Kiểm tra
- Test Core 2188 xanh. Build 2021 + 2025 xanh. Người dùng thử AutoCAD: chưa (F 1650).

## Còn dở / việc tiếp theo
- Chờ người dùng thử F 1650.

## Lượt 2 (cùng ngày)
- Người dùng (ảnh panel): "cân chỉnh lại tên và nút kiểm 1 hàng tiết kiệm không gian tab, ô tên k cần dài vậy". Làm: ô Tên rộng 32, "Giảm dần" + "Đánh tiếp" (đổi
  chữ từ "Đánh lại sau" cho vừa) cùng hàng; cột nhãn 84 → 66 (cả ▸ Nâng cao, "Khóa gióng" vẫn vừa); panel 268 → 274. Đo bằng cách dựng XAML ngoài AutoCAD
  (XamlReader + RenderTargetBitmap, PowerShell STA): hàng tên dài 249 / 252 px, không cắt chữ.

## Lượt 3 (cùng ngày)
- Người dùng (ảnh chọn trục phụ Aa — chỉ có nét gióng, không có dim): "Thêm trục phụ khi có dim ảo hình 1" (hình 1 = trục A có dim ảo 3000 tới B). Gốc: `GridAxisDims.For`
  chỉ dim trục trong nhóm song song, trục phụ (Ref) trả rỗng. Làm: trục phụ → dim tới trục thẳng song song gần nhất MỖI BÊN (thường trục gốc + trục kế, kể cả trục phụ khác),
  `Segment = GridAxisDims.Neighbor`, `Target` = tên trục kia; gõ số → `GridAxisPatch.DistanceTo / Distance` → `GridAxisEdits.SetDistance` (MoveBody không cả dãy: chỉ trục phụ
  dời, giữ bên). Test `Sub_Axis_Has_Temp_Dims_To_Nearest_Parallel_Axes_And_Typing_Moves_Only_It`; 2189 xanh. Chưa kiểm AutoCAD → F 1651.
