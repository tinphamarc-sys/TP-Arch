# 2026-10-26 — Claude Code (web) — Tương thích đối tác I7d: bảng thống kê / danh mục là AutoCAD Table

Nhánh / PR: `claude/jolly-feynman-2xr104` (từ `main` sau PR #16), PR vào `main`.

## Người dùng yêu cầu
- "bước tiếp theo là gì" → trả lời I7d; "bat dau i7d".

## Đã làm
- Core: `Sheets/TableDrawing.cs` — `TableSpec` (nội dung bảng; mọi `…Rules.Table` và `SheetRules.IndexTable` trả về TableSpec, `TableDrawing.Build`
  vẫn ra nét + chữ). `Sheets/TableObjects.cs` — khóa ô cho vân tay (`TIEU_DE`, `DAU_COT_<n>`, `<KHÓA CỘT>_<dòng>`), `Classify`, `TableOverride`
  (tiêu đề riêng, `tpa.tableoverride` v1, khóa `TPA_TBL`), `SetTitle`, `ComputedNote`. `BimKinds.Schedule / SheetIndex` (sinh từ mô hình như tag).
  Test `TableObjectsTests` (+ sửa test bảng cũ) — 573 xanh.
- Cad: `Interop/ToolTables` (Create / Render / chuyển bảng `*U` cũ sang Table / HasPendingEdits / ApplyEdits / ReportSkipped / nguồn bảng
  `IToolTableSource`), `Interop/TablePartnerApplier`, `Fingerprints.Capture` đọc ô của Table.
- Module: 5 bộ vẽ bảng chuyển sang ToolTables (Walls: tường + cửa; Components; Interior: phòng + nội thất; Sheets: danh mục) + nguồn bảng mỗi
  module; `RoomTableSource` sửa tên / vật liệu phòng; `SheetIndexTableSource` sửa tên bản vẽ; `SheetsCommands.Rewrite` bỏ qua danh mục có ô sửa
  chưa quét. Module Đối tác: `TPA_TABLE_SYNC(_AUTO)` + đăng ký bộ áp bảng dùng chung.
- Tài liệu: spec interop "Ghi chú I7d" + bảng; AGENTS.md; plan; HANDOFF; F 360–369; api-cheatsheet (Table, pitfalls); CLAUDE.md các module.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới (I7d làm theo đề xuất ghi ở spec: bảng = AutoCAD Table, ô tên → dữ liệu, ô số liệu → ghi chú). Không cần ADR mới:
  ADR-0011 nguyên tắc 1 đã liệt kê Table.

## Kiểm tra
- Test Core: xanh (573).
- Máy chủ Linux không build được bằng SDK Windows Desktop → biên dịch thử bằng project tạm (thư viện AutoCAD.NET 25.0 trong bộ nhớ đệm NuGet,
  XAML thay bằng lớp giả) — Cad + mọi module biên dịch được, không cảnh báo mới. Build thật: check `release` của PR (2021 / 2025 / 2026).
- Người dùng thử AutoCAD: chưa (F 360–369).

## Còn dở / việc tiếp theo
- Chưa kiểm chứng trên máy: hình bảng Table (viền đậm / mảnh, gộp ô tiêu đề, cao hàng khi chữ dài), chuyển bảng cũ, sửa ô trong phiên.
- I8: block động + nhận nuôi → G1b.
