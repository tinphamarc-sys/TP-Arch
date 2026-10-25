# 2026-10-25 — Claude Code (web) — Tương thích đối tác I5: cột / dầm / sàn thành block có tên + thuộc tính

Nhánh / PR: `claude/interop-i5-components` (đặt trên `claude/interop-i4-walls`, PR #10), PR vào `main`.

## Người dùng yêu cầu
- "bước tiếp theo" sau I4 → I5 theo lộ trình spec interop.

## Đã làm
- Core `Components/ComponentObjects.cs` (`ComponentAttributeTags`, `ComponentObjects`, `ComponentSync`) + test `ComponentObjectsTests` (524 xanh).
- Cad `Interop/EditSync`: bộ theo dõi sửa bằng lệnh AutoCAD dùng chung (đăng ký theo lệnh `*_AUTO`, phạm vi theo bản vẽ, không gửi trùng,
  bỏ qua sau U / REDO). `OpeningSyncWatcher` (module Tường) chỉ còn đăng ký với nó.
- Module Cấu kiện: `ComponentBlocks`; `ColumnRenderer` (block dùng chung theo tiết diện), `BeamRenderer`, `SlabRenderer` (block riêng) có
  thuộc tính + vân tay; `ComponentEditSync` + `TPA_COMPONENT_SYNC(_AUTO)`; `ComponentPartnerApplier` (3 loại).
- Module Đối tác: nhận block `TPA_COT_ / TPA_DAM_ / TPA_SAN_` không vân tay.
- Tài liệu: spec interop "Ghi chú I5" + bảng mức hỗ trợ; AGENTS.md; CLAUDE.md module Cấu kiện / Tường; F 323–330; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới.

## Kiểm tra
- Test Core: xanh (524). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 323–330).

## Còn dở / việc tiếp theo
- Lanh tô (tính theo cửa) chưa là block riêng — sinh từ cửa, theo cửa.
- I6: phòng / nội thất / thư viện.
