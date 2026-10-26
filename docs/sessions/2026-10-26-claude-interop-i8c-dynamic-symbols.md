# 2026-10-26 — Claude Code (web) — Tương thích đối tác I8c: đồ nội thất / ký hiệu cos block động

Nhánh / PR: `claude/interop-i8c-dynamic-symbols` (đặt trên `claude/interop-i8b-adoption` = I8b, PR #19), PR riêng vào `main`.

## Người dùng yêu cầu
- "i8c".

## Người dùng đã chốt (trong chat)
- Không có quyết định mới. AI chia: I8c = đồ nội thất + ký hiệu cos block động (+ giữ tham số cửa); ký hiệu mặt cắt block động công ty tách sang I8d (cần chọn
  block + cách đặt hai đầu đường cắt) — ghi ở spec / plan.

## Đã làm
- Core: `InteriorSync.ResizeFromBlock` (+ test). Ghi chú tham số động ngoài ánh xạ của cửa đổi chữ.
- Cad: `DynamicBlocks.ApplyChanges`, `ToolBlocks.DynamicChanges`.
- Nội thất: đồng bộ trong phiên + bộ áp đối tác đọc tham số động của đồ → kích thước theo hình block (`FurnitureAdopter.ResizeFromBlock`).
- Công trình: `ViewRenderer.UpdateMark` giữ trạng thái block động (lỗi cũ: ⟳ gán lại định nghĩa gốc → mất tham số); `SymbolEditSync` + `SymbolPartnerApplier`
  với tham số động của ký hiệu cos.
- Tường: vẽ lại cửa block động giữ tham số ngoài bảng ánh xạ.
- Tài liệu: spec interop "Ghi chú I8c" + lộ trình I8d; plan; HANDOFF; AGENTS (quy tắc: không gán lại định nghĩa gốc của block động); F 387–390; CLAUDE.md
  module; nhật ký phiên.

## Kiểm tra
- Test Core: xanh (601). Biên dịch thử Cad + mọi module với AutoCAD.NET 25.0 trên máy chủ: không lỗi. Build thật: check `release` của PR.
- Người dùng thử AutoCAD: chưa (F 387–390).

## Còn dở / việc tiếp theo
- I8d: ký hiệu mặt cắt block động của công ty; rồi G1b.
