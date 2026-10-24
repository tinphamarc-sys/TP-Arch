# 2026-10-24 — Claude Code (web) — tag v2 T2–T4

Nhánh / PR: `claude/tags-t2-t4` (đặt trên `claude/r6b-tags-t1`), PR vào `main` (link trong chat cuối phiên)

## Người dùng yêu cầu
- "làm t2-t4 trước" (trước G1b), kèm ảnh block ký hiệu cửa của công ty: block "Ky hieu cua", tròn chia 3 tầng D1 / 1200x1500 / 900,
  thuộc tính `Kyhieucua` (mã), `Kich thuoc` (rộng x cao), `Cao do` (cao đáy cửa).

## Đã làm
- T2 — Core `Walls/WallExterior.cs` (phía ngoài nhà bằng tia từ mặt tường, cùng tầng), `WallTypeRules.ApplyTo(type, wall, exteriorSide)`
  giữ mặt ngoài; nối `WallCommands.Types.cs` (bảng Kiểu tường, tính trên bản chép trước khi sửa) + `WallCommands.cs` / `WallQuickPatch`
  (mini panel đổi kiểu).
- T3 — Core `Settings/TagSymbols.cs` (`TagShapes`, `TagKinds`, `TagSymbol`, `TagSymbolSettings`, `TagSymbolLibraryData`, `SymbolFiles`,
  `TagSymbolLayout`, `TagSymbolRules`: mẫu tool, điền `{…}`, dựng hình, ánh xạ tên thuộc tính block); `ProjectSettings.TagSymbols`
  (Order 11), `StandardsParser` đọc `standards/symbols.json` (file mới); `TagPlacement.Wall / Opening`; `AnnotationRules.Reach` +
  tham số `halfDepth` (ký hiệu to không đè tường). Module Project: `AnnotationRenderer` vẽ tag theo ký hiệu (polyline có bulge, Circle,
  Ellipse, vạch ngang, chữ) hoặc chèn block công ty + điền thuộc tính; `ViewUpdater.Prepare` nạp block ký hiệu tag từ thư viện;
  `CreateAnnotations` gọi Prepare trước khi tag. `LevelMarkLibrary.SafeFileName` dùng chung `SymbolFiles`.
- T4 — Module Settings: lệnh `TPA_TAG_SYMBOLS` (`Commands/TagSymbolCommands.cs`: mở bảng, Lấy block trong bản vẽ → Wblock ra thư viện,
  lưu cài đặt + tự `TPA_VIEW_UPDATE`), `Services/TagSymbolLibrary.cs`, `ViewModels/TagSymbolsDialogViewModel.cs`,
  `Views/TagSymbolsDialog.xaml`, `Views/TagSymbolPreview.cs`; tab Tiêu chuẩn mục "6. Ký hiệu tag".
- Tài liệu: spec `docs/specs/project/tags-v2.md` (T2–T4 chi tiết), `docs/user-guide/test-autocad-2021.md` mục F 273–282, HANDOFF, plan,
  CLAUDE.md module Settings / Project.

## Người dùng đã chốt (trong chat)
- Làm T2–T4 trước G1b (ghi HANDOFF + plan).
- Mẫu ký hiệu cửa công ty = tròn 3 tầng mã / kích thước / cao độ, block "Ky hieu cua" với 3 thuộc tính trên (ghi spec T3; có mẫu tool
  tương đương + ánh xạ tên thuộc tính).

## Quyết định kỹ thuật (trong spec, không cần ADR)
- Ký hiệu tag là một phần cài đặt bản vẽ (`tpa.settings`, thêm trường có mặc định → không tăng version); mặc định từ `standards/symbols.json`.
- Thư viện cá nhân chung thư mục `%AppData%\TPArch\Symbols` với ký hiệu cos (file `tag-symbols.json` + `<block>.dwg`).
- Thuộc tính block điền theo tên (bỏ dấu, khoảng trắng); tên lạ giữ giá trị mặc định của block.

## Kiểm tra
- Test Core: xanh (421, +31). Module chưa build được trên máy ảo Linux (thiếu WindowsDesktop SDK, tải SDK chính thức bị chặn) → chờ
  build `release` của PR. Người dùng thử AutoCAD: chưa (mục F 273–282).

## Còn dở / việc tiếp theo
- Người dùng thử F 263–282 trên nhánh `claude/tags-t2-t4` (chứa cả dim / tag T1); sửa theo ảnh.
- Thuộc tính block: đã gọi `AdjustAlignment` sau khi điền chữ — chưa kiểm chứng trong AutoCAD (F 279); đúng thì thêm vào api-cheatsheet.
- Sau đó G1b.
