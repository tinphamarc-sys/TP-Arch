# 2026-12-19 — Claude (Opus 5.5) — Palette giữ cỡ khi vào / ra BEDIT, REFEDIT

Nhánh / PR: `claude/giu-co-palette` (nền main d8f3a50 = 0.5.5)

## Người dùng yêu cầu
- 3 ảnh: palette TP-Arch dock phải đã kéo hẹp; vào vùng làm việc block / xref → palette bị đẩy xuống dưới bảng Block Authoring Palettes và nới rộng; thoát ra palette vẫn to.
  "hãy sửa cho tôi tool luôn giữ đúng kích thước và vị trí mà người dùng đã chỉnh trước đó".

## Đã làm
- Gốc lỗi: `PaletteHost.OnSizeChanged` (17/12) ghi mọi đổi cỡ vào ui.json → bề rộng AutoCAD nới lúc BEDIT bị nhớ như cỡ người dùng; không có gì đặt lại khi thoát.
- Core `Palette/PaletteResizeGuard` (+ 14 test): phân biệt người dùng kéo (giữ chuột) với AutoCAD đổi (không giữ chuột + đang có lệnh, hoặc trong 2,5 s sau khi đổi
  BLOCKEDITOR / REFEDITNAME / WSCURRENT); đợt có phần AutoCAD → không ghi; đặt lại tối đa 3 lần mỗi đợt (không giằng co với AutoCAD).
- Host `PaletteHost`: nghe `SystemVariableChanged` (chỉ ghi nhớ + hẹn 300 ms), đổi cỡ của AutoCAD → hẹn `RestoreSize` về cỡ đã nhớ (dock: bề rộng; nổi: rộng × cao);
  `GetAsyncKeyState` đọc nút chuột vật lý trái / phải.
- Spec `ui/shortcuts.md` mục 4, F 1948–1951, CHANGELOG.

## Kiểm tra
- Test Core 2628 xanh; build Host 2021 + 2025 xanh (máy ảo cài SDK Microsoft từ packages.microsoft.com — SDK của Ubuntu thiếu WindowsDesktop). Trong AutoCAD: CHƯA (F 1948–1951).

## Còn dở / lưu ý cho AI sau
- Lúc BEDIT AutoCAD xếp palette chung cột với Block Authoring; đặt lại bề rộng khi dock phải thả nổi rồi dock lại (cách cũ của `RestoreSize`) → có thể tách thành cột riêng. Chờ ảnh thử.
- Máy người dùng có thể đã lỡ ghi bề rộng to vào ui.json → kéo lại một lần là nhớ đúng.
