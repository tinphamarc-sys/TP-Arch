# 2026-10-27 — Claude Code (web) — I9: mỗi trục lưới là một block riêng

Nhánh: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #26 đã merge). PR mới.

## Người dùng yêu cầu
- Gửi ảnh EATTEDIT của block `TPA_LUOI_…` (mọi bóng TRUC_D1, TRUC_D1_2… chung một hộp): "có thể tách từng block trục ra riêng nhưng vẫn đảm bảo hoạt động
  BIM của tool không".

## Người dùng đã chốt (trong chat)
- Chọn **"Tách đủ (Khuyên dùng)"**: mỗi trục một block `TPA_TRUC_<tên>`; đối tác / AutoCAD thường đổi tên, MOVE một trục (= đổi khoảng), ERASE (= xóa trục),
  COPY (= thêm trục), MOVE cả lưới; tool đọc lại vào lưới chung, cấu kiện đi theo (G6). Ghi ở ADR-0012.

## Đã làm
- ADR-0012 (`docs/adr/0012-grid-axis-blocks.md`).
- Core:
  - `Grids/GridAxisObjects.cs` (tên block, thuộc tính TEN / TEN_2, mã BIM `<lưới>/<trục>`, envelope `tpa.gridaxis`), `PlacedGrid.AxisRefs`,
    `BimKinds.GridAxis`.
  - `Grids/GridAxisSync.cs` — đọc sửa trên block trục thành sửa lưới chung (đổi tên, dời một / mọi trục, xóa, chép, không nhận xoay / lật / dời cung).
  - Test `GridAxisSyncTests` (10) + `ScenarioViewTests` — tổng 738 xanh.
- Cad: `GridRenderer` viết lại (neo trống + block trục, tự tách bản vẽ cũ), `GridAxisReader`.
- Module Công trình: `Services/GridAxisEditSync` (trong phiên, nối vào `SymbolEditSync` + `RunSymbolSync` — cấu kiện đi theo không hỏi),
  `Services/GridAxisPartnerApplier` (đăng ký ở `ProjectModule`), `GridPartnerApplier` xóa neo = xóa cả trục, `GridSync.UpdateBlocks` bỏ qua neo có chữ trục sửa
  chưa quét, `GridSelectionWatcher` / `GridGripOverrule` hiểu block trục, kịch bản chép `tpa.gridaxis`, dọn `TPA_TRUC_` mồ côi.
- Module Đối tác: `PartnerScanner` nhận `TPA_TRUC_` → `gridaxis`. Module Tường: Áp tường lên lưới nhận block trục.
- Tài liệu: spec interop "Ghi chú I9", grid-v2 (dẫn sang), hướng dẫn `luoi-truc-v2.md` mục 8, F 482–494, HANDOFF, plan, AGENTS.md, CLAUDE.md module.

## Kiểm tra
- Test Core: xanh (738). Biên dịch thử Cad + module + UI trên Linux (tham chiếu AutoCAD 2025): xanh. Build PR: chờ CI. Người dùng thử AutoCAD: chưa (F 482–494).

## Còn dở / việc tiếp theo
- Áp từng mục ở tab Đối tác chỉ áp mục đó — dời / chép cả lưới của đối tác phải bấm "Áp hết" (để bộ áp thấy mọi trục cùng lúc).
- Bản vẽ cũ chỉ tách trục ở lần vẽ lại lưới tiếp theo (OK bảng lưới / mini panel / grip / Dim tự động), chưa tự tách khi mở file.
- Tiếp R6c (khối lượng → Excel / dự toán), R7, R8.
