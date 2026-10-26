# 2026-10-26 — Claude Code (web) — G2a: bảng lưới v2, mẫu nhanh, Nét CAD → trục, Kiểm tra lưới

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #23), PR vào `main`.

## Người dùng yêu cầu
- "tôi đã merge 23 rồi bạn hãy làm G2 đi".

## Đã làm
- G2 (ước 2–3 lượt) tách: **G2a** (giao diện lưới — phiên này) / **G2b** (dim tự động + đoạn thò theo nhóm, cột xoay theo trục, `host` + migration).
- Core `Grids/`: `GridTable` (bảng lưới = dòng chữ ↔ nhóm / trục lẻ: đọc, áp, thêm song song / quạt / cung / trục phụ / trục lẻ, xóa, tóm tắt),
  `GridNameSequence` (đánh tên tiếp), `GridTemplates` (7 mẫu nhanh), `GridCurves` (polyline → đoạn / cung, nhập nét CAD → `PlacedGrid` đúng chỗ),
  `GridDims` (chuỗi dim theo nhóm song song — dim xiên), `PlacedGrid.FromWorld`. Test: `GridTableTests`, `GridTemplatesTests`, `GridDimsTests` — 638 xanh.
- UI: `GridDialog` / `GridDialogViewModel` viết lại (3 cột: dòng, thông số, xem trước + Kiểm tra lưới), `GridPreview` vẽ từ `GridLayout` (line + cung,
  dim xiên, tô sáng, khoanh lỗi). Tab Trục & Cos: tóm tắt + ảnh lưới đọc `GridSystem`, thêm nút Nét CAD → trục… / Kiểm tra lưới.
- Module Công trình: `TPA_GRID_FORM` lưu `GridSystem` của bảng; lệnh mới `TPA_GRID_FROM_CURVES`, `TPA_GRID_CHECK` (`ProjectCommands.Grids.cs`), nút ribbon.
- Tài liệu: spec grid-v2 "Ghi chú G2a" + dòng G2; F 406–418; HANDOFF; plan; CLAUDE.md module Công trình.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — mặc định chốt khi code ghi ở spec grid-v2 "Ghi chú G2a": dấu khoảng "cách trục", nhóm thêm mặc định, OK hai lần khi còn cảnh báo)

## Kiểm tra
- Test Core: xanh (638). Module + UI biên dịch thử với AutoCAD.NET 25.0 (net8) trên máy chủ: được. Build PR: xem check `release`.
  Người dùng thử AutoCAD: chưa (F 406–418).

## Còn dở / việc tiếp theo
- G2b: `AnnotationRules.DimChains / RequiredOverhangs` + `SetGridOverhangs` theo nhóm (`GridDims.Chains`), bỏ `GridMigration.ToAxisGrid`; cột xoay theo trục
  tại nút; cột / dầm / tường lưu `host` (+ tăng schemaVersion + migration).
- G3: bấm trục trên ảnh xem trước = chọn dòng; gợi ý "Gộp?" cho trục lẻ trong bảng; sửa trục trên bản vẽ.
