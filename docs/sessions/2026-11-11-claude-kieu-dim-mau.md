# 2026-11-11 — Claude Code (Opus 5.5) — Kiểu dim mẫu M-Dim_1.<tỷ lệ>

Nhánh / PR: `claude/kieu-dim-mau` (từ `main` 0.3.1), https://github.com/tinphamarc-sys/TP-Arch/compare/main...claude/kieu-dim-mau

## Người dùng yêu cầu
- "Lấy kiểu dim M-Dim_1.100 trong file Test_TP_Arch làm mẫu chuẩn cho dim tỉ lệ 1/100 cho tool" (kèm ảnh thanh công cụ AutoCAD đang chọn M-Dim_1.100).

## Người dùng chốt (hỏi từng câu, đều chọn phương án đề xuất)
1. Áp cho CẢ dim tự động mặt bằng và dim triển khai phòng (bỏ kiểu riêng TPA_TK_DIM_ chữ 2 mm xám).
2. Tên `M-Dim_1.<tỷ lệ>`; bản vẽ có sẵn kiểu cùng tên → dùng nguyên, không ghi đè.
3. Tỷ lệ khác cùng mẫu, chỉ đổi DIMSCALE.
4. Bản vẽ cũ đổi khi ⟳ / Dim tự động; kiểu cũ TPA_DIM_ / TPA_TK_DIM_ hết dùng → tự xóa.
- Tự quyết (theo mẫu): kiểu chữ Arial (arial.ttf, rộng 0,8) tạo nếu thiếu; màu chữ vàng, đường xám 253 viết trên kiểu dim như mẫu.

## Đã làm
- Đọc thông số kiểu mẫu trong AutoCAD THỬ (LISP `entget` + `-DIMSTYLE R` + getvar, không lưu file): chữ 2,5, ArchTick 0,9, DIMDLE 1, DIMDLI 7, DIMEXO 1, DIMEXE 1,
  DIMFXLON 7, DIMGAP 1, DIMCEN 1,5, DIMTAD 1, DIMTIX / DIMTOFL, DIMATFIT 3, DIMTMOVE 2, DIMZIN 12, màu 253 / 253 / 2, kiểu chữ Arial rộng 0,8.
- Core: `Settings/DimStyleSpec` (thông số mẫu, `NameFor(scale)`, `IsLegacyToolStyle`), `DimSettings.Style` (đọc `standards/project-defaults.json` `dim.style`, bản vẽ lưu
  trước đó tự nhận mặc định); `RoomDeployRules.BottomDimTextRoom` — dim phía dưới hình lùi thêm 0,5 × chữ (số nằm giữa đường dim và hình, chữ to hơn chạm mép sàn — đo trên
  ảnh chụp AutoCAD thử).
- Cad: `DimStyles.Ensure` (kiểu chữ + `_ARCHTICK` qua `ArrowBlocks.Get`, không tạo được → gạch chéo DIMTSZ), `DimStyles.PurgeLegacy` (`db.Purge`, bỏ qua kiểu hiện hành);
  `SymbolTables.EnsureTextStyle` thêm hệ số rộng.
- Module Công trình: `AnnotationRenderer.EnsureDimStyle` + dim triển khai dùng chung; xóa kiểu cũ cuối `ViewUpdater.UpdateAll` và `TPA_DIM_AUTO`.

## Kiểm tra
- Test Core 1241 xanh (thêm `DimStyleSpecTests` 15, `Bottom_Dims_Leave_Room_For_Text_Between_Line_And_Drawing`); build 2021 + 2025 xanh.
- AutoCAD 2021 thử (file Test_TP_Arch, không lưu): ⟳ → 53 dim triển khai sang M-Dim_1.25 / M-Dim_1.50 (tạo mới, thông số trùng mẫu, kiểu chữ Arial 0,8), TPA_TK_DIM_50 / _25
  bị xóa, TPA_TK_LEADER_50 giữ, M-Dim_1.100 / 1.150 có sẵn không đổi; `TPA_DIM_AUTO` M → 28 dim M-Dim_1.50. Ảnh chụp: dim dưới mặt cắt không còn chạm mép sàn sau sửa.
- AutoCAD 2021 thử, bản sao đã PURGE hết M-Dim + block `_ArchTick` (lưu thành file nháp trong scratchpad): ⟳ tạo M-Dim_1.25 / 1.50 với `_ArchTick` (AutoCAD tạo block
  qua DIMBLK tạm ngay trong giao dịch ⟳), DIMBLK hiện hành trả về "" (không override); ⟳ lần 2 không đổi gì.
- CHƯA kiểm: file có kiểu M-Dim tự chỉnh, Triển khai phòng trên file mới → F 856–859.

## Soát code
- cad-api-reviewer: không lỗi chắc chắn. Đã sửa: kiểu tạo lúc chưa có block mũi tên (gạch chéo tạm) đánh dấu XData `TPA_DIM_NOARROW` → lần sau tạo được thì gắn
  mũi tên mẫu (`DimStyles.RetryArrow`); vị trí số dim tự động tính theo cỡ chữ THẬT của kiểu (`DimStyles.TextHeight` — kiểu có sẵn trong bản vẽ có thể khác mẫu);
  chú thích nút Dim tự động + CLAUDE.md module còn tên TPA_DIM_. Ghi nhận (chưa làm): bản vẽ có sẵn kiểu chữ "Arial" khác mẫu (rộng 1 / cao cố định) → dùng nguyên;
  chỗ chừa dim triển khai theo cao chữ giấy của tool, không theo kiểu có sẵn. XAML chỉ đổi chữ chú thích → không chạy ui-reviewer.
