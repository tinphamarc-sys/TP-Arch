# 2026-10-26 — Claude Code (web) — G3: sửa lưới trên bản vẽ (vẽ trục, mini panel trục, grip)

Nhánh / PR: `claude/jolly-feynman-2xr104` (nối tiếp G2a + G2b, cùng PR #24 vào `main`).

## Người dùng yêu cầu
- "LAM G3" (PR #24 chưa merge).

## Đã làm
- Core: `Grids/GridAxisEdits.cs` (thông số trục, đổi tên / khoảng / bóng / đầu tự động, grip thân / đầu, xóa, Chain, thêm trục song song cách / xoay
  quanh nút / vuông góc / đường / cung, tên "2a", hút trục / nút); `GridTable.MergeSuggestions` / `Merge` (gộp trục lẻ cố định). Test
  `GridAxisEditsTests` — 661 xanh.
- UI: `Behaviors/ImageClick`; bảng lưới bấm trục trên ảnh = chọn dòng, dòng gợi ý "Gộp?".
- Module Công trình: `TPA_GRID_AXIS`, `TPA_GRID_AXIS_EDIT`, `TPA_GRID_GRIPAPPLY`; mini panel trục (`GridAxisPanelHost`, VM, view); `GridSelectionWatcher`;
  `GridGripOverrule`; nút tab "+ Vẽ trục…" + ribbon "Vẽ trục".
- Tài liệu: spec grid-v2 "Ghi chú G3" + dòng G3; F 427–436; HANDOFF; plan; CLAUDE.md module Công trình.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — mặc định chốt khi code ghi ở spec grid-v2 "Ghi chú G3"; chế độ vẽ trục dùng từ khóa dòng lệnh, mini panel chế độ vẽ để G7)

## Kiểm tra
- Test Core: xanh (661). Module + UI biên dịch thử với AutoCAD.NET 25.0 (net8) trên máy chủ: được. Build PR: xem check `release`.
  Người dùng thử AutoCAD: chưa (F 406–436).

## Còn dở / việc tiếp theo
- G4 (quạt / cung: mặt cắt, trích đoạn, dim góc + bán kính). G7: mini panel chế độ vẽ trục + dim tạm, mẫu cá nhân.
- Cần thử thật: nhiều GripOverrule cùng trên BlockReference (tường + lưới) — mỗi bộ gọi base cho block không phải của mình.
