# 2026-10-25 — Claude Code (web) — Tương thích đối tác I6: phòng / nội thất có thuộc tính + vân tay

Nhánh / PR: `claude/interop-i6-interior` (đặt trên `claude/interop-i5-components`, PR #11), PR vào `main`.

## Người dùng yêu cầu
- "tiep tuc" sau I5 → I6 theo lộ trình spec interop.

## Đã làm
- Core `Interior/InteriorObjects.cs` (thuộc tính phòng / đồ, tên block tag phòng, bố cục 3 dòng, `InteriorSync`), `BimPose.Apply`; test
  `InteriorObjectsTests` (533 xanh).
- Cad `Interop/ToolBlocks` (chuyển phần chung từ module Cấu kiện; `ComponentBlocks` chỉ còn gọi lại) + `RelevantChanges`, `HasPendingEdits`.
- Module Nội thất: `RoomRenderer` (tag = block dùng chung `TPA_PHONG_…` tại điểm tag, 3 thuộc tính hiện + ẩn, vân tay), `RoomReader` (tag mới),
  `FurnitureStore.Save` + ATTDEF đồ dựng sẵn, `InteriorEditSync`, `InteriorSyncCommands` (`TPA_INTERIOR_SYNC(_AUTO)`), `InteriorPartnerApplier`;
  `TPA_ROOM_UPDATE` bỏ qua phòng có sửa chưa quét.
- Module Đối tác: nhận block `TPA_PHONG_` / `TPA_NT…` không vân tay.
- Tài liệu: spec interop "Ghi chú I6" + bảng mức hỗ trợ; AGENTS.md; CLAUDE.md module Nội thất; F 331–337; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới.

## Kiểm tra
- Test Core: xanh (533). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 331–337).

## Còn dở / việc tiếp theo
- Block động cho đồ thư viện, đổi mẫu đồ do đối tác → I8.
- I7: ký hiệu (cos, mặt cắt, trích đoạn, bóng trục, tên bản vẽ, khung tên, bảng thống kê).
