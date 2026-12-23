# 23/12 — Claude — Bỏ nút gạt Đồng bộ | Riêng

Nhánh `claude/bo-nut-gat` (nền `claude/dat-do-noi-that`, PR #155 chưa gộp). Người dùng: "làm tiếp, và có bỏ nút gạt".

## Đã làm

- ADR-0033 + AGENTS mục 31, 32, 34: sửa chỉ đổi món đang chọn, lan bằng nút "Áp cho N … khác".
- Core: `LevelMarkRules.ApplyToMark / Spread`, `DeployMarkupRules.SetSymbol`, `DoorTagRules.MakeOwn`, `LevelAxis.Template`, `DeployNoteRules.ArrowOf / ShapeOf` + test.
- UI chung `SpreadOffer` / `SpreadButton`; module Dự án `SpreadControl<T>` (ghi thay đổi, khung vàng khi rê chuột).
- Đổi panel + lệnh: ký hiệu cửa, cos phòng, trục cos, ghi chú vật liệu, hướng nhìn / trích đoạn / nét đứt, bộ dim. Đồ nội thất chuyển sang nút chung.
- Lan chỉ vẽ lại bộ / ký hiệu thật sự đổi; khung tên chỉ xét bộ vừa vẽ lại (trước: mọi bộ).

## Kiểm

- 2866 test, build 2021 + 2025, dựng ảnh 8 bảng ngoài AutoCAD. CHƯA thử trong AutoCAD: F 2107–2124.

## Lưu ý cho AI sau

- Chưa đổi, chờ người dùng: panel Cửa (`DoorPanel`), Lưới trục (`GridAxisQuickPanel`), Cùng phía | Riêng.
- Trục cos: sửa cos → tách khỏi tầng. Lan kiểm `Validate` trong giao dịch trước khi gắn lại tầng.
- Bản cũ mở file có trục cos mẫu riêng sẽ vẽ theo mẫu chung (trường mới bị bỏ qua).
