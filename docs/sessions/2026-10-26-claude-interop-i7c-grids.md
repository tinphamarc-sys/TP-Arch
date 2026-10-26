# 2026-10-26 — Claude Code (web) — Tương thích đối tác I7c: lưới trục là block có tên + thuộc tính bóng trục

Nhánh / PR: `claude/interop-i7c-grids-tables` (từ `main` sau PR #15), PR vào `main`.

## Người dùng yêu cầu
- "lam tiep" sau I7b → I7c (bóng trục, bảng thống kê / danh mục).

## Đã làm
- Chia lại: I7c = lưới trục; bảng thống kê / danh mục → **I7d** (đổi sang AutoCAD Table, đụng 5 bộ vẽ bảng — làm PR riêng).
- Core: `Grids/GridObjects.cs` (tên thuộc tính bóng `TRUC_D<n> / TRUC_N<n>` + `_2`, tên block `TPA_LUOI_`, mã `grid:<guid>`, `ApplyBubbleNames`,
  `Transform`), `GridShape.BubbleTags`, `BimKinds.Grid`. Test `GridObjectsTests` (558 xanh).
- Cad `Grids/GridRenderer`: block có tên + thuộc tính (thay chữ DBText) + vân tay; `BimIdOf` (bản COPY → mã mới).
- Module Công trình: `Services/GridSync` (UpdateBlocks dời từ ProjectCommands, Rename, Sync trong phiên), `GridPartnerApplier`, `SymbolEditSync`
  nhận lưới (trả `projectChanged` → tab nạp lại), `TPA_SYMBOL_SYNC` chạy `ViewUpdater.Prepare` trước; ⟳ dọn block `TPA_LUOI_` thừa.
- Module Đối tác: block `TPA_LUOI_` không vân tay → "Lưới trục".
- Tài liệu: spec interop "Ghi chú I7c" + bảng; AGENTS.md; Project CLAUDE.md (ngoại lệ ghi lưới chung khi đổi tên ở bóng); F 354–359; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới. (Đề xuất I7d dùng AutoCAD Table — ghi ở spec, chờ người dùng.)

## Kiểm tra
- Test Core: xanh (558). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 354–359).

## Còn dở / việc tiếp theo
- I7d: bảng thống kê + danh mục bản vẽ → AutoCAD Table có vân tay; sửa ô tên (phòng, bản vẽ…) → đổi dữ liệu; ô số liệu tool tự tính → ghi chú.
- Đổi tên trục chưa đổi theo ở chỗ khác có lưu tên trục dạng chữ (nếu có — chưa thấy).
