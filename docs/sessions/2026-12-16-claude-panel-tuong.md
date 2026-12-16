# 2026-12-16 — Claude Code (Opus 5.5) — soát mini panel tường

Nhánh / PR: `claude/panel-tuong`

## Người dùng yêu cầu
- Gửi ảnh mini panel "Tường T200": "review và điều chỉnh giao diện".

## Đã làm
- Soát ảnh với demo kiểu C đã duyệt (`docs/reference/kieu-c/mini-panel.pdf`, trang Tường). Lỗi thấy: "Mép phải" bị cắt, ô Kiểu cắt bề dày ("20("),
  "Bỏ ở tường này" cắt, số cao "320" bị cắt mép, số căn trái xa "mm", tên panel "Tường T200" lặp ô Kiểu.
- `WallQuickPanelHost`: `PanelWidth` 268 → 292 (như panel cửa); đầu panel "Tường" + dòng phụ `EditSubtitle` = mã kiểu · dài (một tường, nghìn cách khoảng trắng)
  hoặc mã · N tường, + tên tường nếu có.
- `WallQuickPanel.xaml`: cột nhãn 84 → 72 (ô 194 px, vẫn đủ "Đường vẽ" + ô phím F lúc vẽ); ô Cao / Lệch tim / Vỏ căn phải; giữ nguyên chữ "Mép trái · Tim · Mép phải"
  (F 736 người dùng từng yêu cầu thấy đủ chữ này).
- `Dark.xaml` `Tpa.Panel.Num`: đệm dọc 0. Gốc: ô cao 26 − viền 2 − đệm 3 × 2 = 18 px < chiều cao một dòng chữ 12 px → ScrollViewer bị cắt mép dưới. Sửa chung mọi panel.

## Kiểm tra
- Dựng panel ngoài AutoCAD (chương trình WPF nhỏ trong scratchpad, RenderTargetBitmap ra PNG, chế độ sửa + vẽ, Nâng cao mở): đủ chữ, số đủ nét.
- Test Core 2373 xanh; build Walls acad2021 xanh. Chưa thử trong AutoCAD: F 1823–1825.

## Còn dở / việc tiếp theo
- Số chưa có khoảng trắng nghìn trong ô nhập ("3200", demo "3 600") — để nguyên vì ô nhập phải đọc lại được số người dùng gõ.
