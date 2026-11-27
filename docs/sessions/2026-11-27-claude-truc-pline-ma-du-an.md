# 2026-11-27 — Claude Code — nét trục pline, block trục tại 1-A, tên block theo mã dự án

Nhánh `claude/truc-pline-ma-du-an` (từ `main` sau PR #57, bản 0.3.4).

## Người dùng yêu cầu (kèm ảnh BEDIT block `TPA_TRUC_3_…`, EATTEDIT `TPA_BONG_TRUC_…`)

"chuyển nét trục thành pline, các block đổi tên TPA thành mã kí hiệu dự án, tọa độ điểm đặt lưới là giao giữa trục 1 và A".

## Đã làm

- Core `Geometry/CurveBulges` (+ 3 test): Curve2 → đỉnh polyline có bulge (thẳng / cung / tròn trọn vòng 2 nửa cung khép kín).
- `EntityFactory.CreateCurvePolyline`; `GridRenderer.FillAxis` / `DrawPlain`: nét trục + đường gãy = Polyline (`Plinegen`).
- Block trục đặt tại `PlacedGrid.FirstNode()` (1-A, như block neo), xoay theo góc lưới (`PlaceAxis`); sửa trục vẫn đo bằng vân tay nên không ảnh hưởng đồng bộ.
- Mục thử F 1068–1070; spec grid-v2 mục "Nét trục = pline".

## Chưa làm / chờ người dùng

- Đổi tiền tố `TPA_` của tên block → mã ký hiệu dự án: ~80 chỗ trong code nhận block theo tiền tố tên (bộ quét đối tác, dọn block, đồng bộ…) → chức năng mới, hỏi
  người dùng từng câu (AGENTS.md) trước khi làm.
- Chưa thử trong AutoCAD.
