# 2026-11-11 — Claude Code (Opus 5.5) — Bấm kiểu là vẽ + sửa chuột khựng sau nút palette

Nhánh / PR: `claude/ve-tu-kieu` (tách từ `claude/tuong-net-roi-w5` c9bd6a0), https://github.com/tinphamarc-sys/TP-Arch/compare/main...claude/ve-tu-kieu

## Người dùng yêu cầu
- "khi chọn nút đặt cửa / vẽ tường trên tab thì chuột bị khựng lại không cho vẽ" + "kích chọn vào các kiểu tường, cửa thì sẽ vẽ được luôn không cần click thêm vào
  nút vẽ tường / cửa".

## Đã làm
- Gốc lỗi khựng (đo bằng UI Automation trên AutoCAD thử): bấm nút xong tiêu điểm vẫn ở NÚT trên palette (`PaletteSet.KeepFocus = true` — cố ý từ 7b59fc6 để ô nhập
  không mất chữ) → lần bấm đầu vào bản vẽ chỉ để lấy tiêu điểm. Sửa `CommandInvoker.Send`: gửi lệnh xong `doc.Window.Focus()` (API công khai) → tiêu điểm về vùng vẽ
  (đo lại: class Afx… của AutoCAD), lệnh vẽ nhận chuột ngay. Áp cho MỌI nút palette.
- Bấm kiểu = vẽ: `ShopWallViewModel.DrawTypeCommand` / `PlaceDoorTypeCommand` (chọn kiểu + gửi `TPA_WALL_DRAW` / `TPA_OPENING_ADD`), XAML `MouseBinding LeftClick`
  trên dòng kiểu (tab Tường, Cửa); `LeftDoubleClick` vẫn mở bảng sửa kiểu. Chọn bằng phím mũi tên không vẽ.

- ui-reviewer — đã sửa: nhấp đúp gửi cả lệnh vẽ lẫn sửa kiểu (tên lệnh có thể bị gõ vào lời nhắc vẽ) → lệnh vẽ chờ qua khoảng nhấp đúp Windows, nhấp đúp hủy;
  bấm mép dòng chỉ chọn → bắt click cả dòng (`Views/TypeListClick`, bỏ qua nút trong dòng); chữ nhắc / spec cũ (`TypeHint`, wall-types.md, door-types.md); thêm
  `HintBar` "Bấm kiểu để vẽ ngay · nhấp đúp để sửa kiểu". Ghi nhận (chưa làm): muốn chọn kiểu cho "Theo lưới" / "Từ nét CAD" mà không vẽ → chọn bằng phím mũi tên
  hoặc ESC sau khi bấm.

## Kiểm tra
- Test Core 1222 xanh; build 2021 + 2025 xanh.
- AutoCAD 2021: nút Vẽ tường — trước sửa tiêu điểm ở nút palette, sau sửa ở vùng vẽ, lệnh vẽ đang chạy (ảnh: đầu tab "Vẽ tường · Tầng 1", chân tab phím vẽ).
- CHƯA kiểm: bấm kiểu bằng chuột thật (click giả lập bằng thông điệp không vào được WPF; không di chuyển chuột thật trên máy người dùng). Người dùng thử F 853–855.
