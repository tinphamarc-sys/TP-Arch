# 2026-10-25 — Claude Code (web) — Tương thích đối tác I7a: ký hiệu cos, tên bản vẽ, khung tên có thuộc tính

Nhánh / PR: `claude/interop-i7-symbols` (đặt trên `claude/interop-i6-interior`, PR #12), PR vào `main`.

## Người dùng yêu cầu
- "tiep theo" sau I6 → I7 (ký hiệu). I7 rộng → chia I7a (cos, tên bản vẽ, khung tên — chữ đối tác hay sửa nhất) / I7b (đường cắt, trích đoạn,
  bóng trục, bảng thống kê / danh mục).

## Đã làm
- Core: `Project/SymbolObjects.cs` (thuộc tính, tên block, áp COS / tên bản vẽ / tỷ lệ), `Sheets/SheetObjects.cs` (thuộc tính khung tên, block
  dùng chung theo khổ, áp tên / ngày, ghi chú số hiệu / tỷ lệ / thông tin dự án), `SheetText.Key`, `LevelMark.Id`, `BimKinds` mới; test
  `SymbolObjectsTests` (544 xanh).
- Module Công trình: `ViewRenderer` (tên bản vẽ `TPA_TEN_BV_…`, ký hiệu cos `TPA_KHCOS_…` / block cos tự vẽ ở cấp ngoài cùng), `ViewUpdater.UpdateAll`
  bỏ qua sửa chưa quét, `SymbolEditSync`, `ProjectCommands.Symbols.cs` (`TPA_SYMBOL_SYNC(_AUTO)`), `SymbolPartnerApplier`.
- Module Bộ bản vẽ: `SheetRenderer` (block dùng chung `TPA_KHUNG_…` + thuộc tính), `Rewrite` bỏ qua khung có sửa chưa quét, `SheetEditSync`,
  `SheetsCommands.Sync.cs` (`TPA_SHEET_SYNC(_AUTO)`), `SheetPartnerApplier`.
- Module Đối tác: nhận block `TPA_KHCOS_ / TPA_TEN_BV_ / TPA_KHUNG_` không vân tay.
- Tài liệu: spec interop "Ghi chú I7a" + bảng mức hỗ trợ; AGENTS.md; F 338–344; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới.

## Kiểm tra
- Test Core: xanh (544). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 338–344).

## Còn dở / việc tiếp theo
- I7b: đường cắt / khung mặt cắt, trích đoạn, bóng trục, bảng thống kê / danh mục.
- Thông tin dự án sửa trên khung tên chỉ ghi chú (chưa tự áp vào tab Dự án).
