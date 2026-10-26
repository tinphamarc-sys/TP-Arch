# 2026-10-26 — Claude Code (web) — G1b: mọi chỗ dùng lưới chuyển sang lưới v2 (GridSystem + GridLayout)

Nhánh / PR: `claude/g1b-grid-layout` (đặt trên `claude/interop-i8d-section-symbols` PR #22), PR vào `main` — merge PR #22 trước.

## Người dùng yêu cầu
- "LÀM G1B".

## Đã làm
- Core:
  - `Grids/PlacedGrid.cs` (mới): chỗ đặt lưới = `GridSystem` cục bộ + gốc + góc; `World`, `Layout`, `Transform`, `ToAxisGrid`, `FromAxisGrid`;
    `PlacedGridStorage` (`tpa.grid` v2, migration v1 → v2).
  - `ProjectModel.Grid` = `GridSystem`, `tpa.project` v2 + migration (trường `grid` cũ → `gridSystem`).
  - `GridMigration.ToAxisGrid` (lưới đúng dạng v1 → AxisGrid, không thì null).
  - `ViewRules`, `ScenarioRules`, `SectionRules.AxisCrossings`, `DetailRules.ClipAxes`, `ColumnRules.GridNodes`, `BeamRules.GridSpans` đọc lưới v2
    (`GridLayout`); hàm cũ nhận `AxisGrid` thành lớp vỏ → test cũ chứng minh kết quả y hệt.
  - `GridObjects` viết lại trên `GridSystem` (họ bóng D / N / G<k>_ / L, đổi tên trục).
  - Test: `PlacedGridTests` (mới), sửa `GridObjectsTests`, `GridSystemTests`, `ProjectRulesTests`, `ProjectViewTests` — 616 xanh.
- Cad: `GridRenderer` vẽ từ `GridLayout` (line / arc, bóng, báo lỗi dựng lưới), ghi `PlacedGrid`; `GridReader` trả `PlacedGrid`.
- Module Công trình: bảng lưới, đoạn thò, đồng bộ lưới, bộ áp đối tác, mặt bằng tầng, trích đoạn, mặt cắt / mặt đứng, kịch bản, 3D, dim / tag tự
  động, tab (tóm tắt + ảnh lưới) dùng `PlacedGrid` / `GridSystem`. Module Tường: Áp tường lấy trục thẳng từ `GridLayout`. Cấu kiện: không phải sửa.
- Tài liệu: spec grid-v2 "Ghi chú G1b" + dòng G1b; F 398–405; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — làm theo dòng G1b đã chốt ở spec grid-v2)

## Kiểm tra
- Test Core: xanh (616). Module biên dịch thử với AutoCAD.NET 25.0 (net8) trên máy chủ: được. Build PR: xem check `release`.
  Người dùng thử AutoCAD: chưa (F 398–405).

## Còn dở / việc tiếp theo
- Bảng lưới, ảnh lưới trên tab, dim tự động, tự chỉnh đoạn thò còn đi qua `GridMigration.ToAxisGrid` (chỉ lưới vuông góc) → G2 làm theo nhóm.
- `AxisGrid` / `GridGeometry` / `GridStorage` còn trong Core để đọc bản vẽ cũ + phần vuông góc ở trên; bỏ hẳn khi G2 xong.
