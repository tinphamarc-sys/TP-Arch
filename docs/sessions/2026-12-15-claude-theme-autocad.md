# 2026-12-15 — Claude Code (web) — Theme "AutoCAD" cho palette TP-Arch

Nhánh: `claude/jolly-feynman-2xr104` (đặt lại từ `main` ee31938 = 0.4.3; PR #56 đã merge).

## Người dùng yêu cầu
- Ảnh ribbon AutoCAD (Layers / Block / Properties, nền xanh xám) + "tôi muốn thêm 1 setting theme cho tp arch với tone màu như mặc định của autocad".
- Hỏi 1 câu (màu nhấn): người dùng chọn **giữ cam TP-Arch** (không dùng xanh AutoCAD).

## Đo
- Điểm ảnh ảnh gửi: nền ribbon `#3B4453`, thanh đậm dưới ribbon / tiêu đề `#222933`, ô nhập `#4E5A6E`, viền `#2A303B`, chữ `#D9D9D9` / `#F5F5F5`.

## Đã làm
- Core `ThemeColors`: theme thứ ba `AutoCad` (nền `#3B4453`, thanh icon `#222933`, nhóm `#434D5E`, ô nhập `#4E5A6E`, gợi ý / thông báo `#2A303B`, chữ mờ `#D0D4DB`, nhấn
  `#FF9470` — cam TP-Arch sáng hơn một bậc để chữ / icon cam ≥ 4,5:1 trên nền xanh xám, màu báo + nền dịu chỉnh theo nền xanh); `ThemeIds` (dark / autocad / light, `Normalize`,
  `Next`, `Title`); `ThemeColors.For(string)`. Test `ThemeColorsTests` chạy cả ba theme + test tông AutoCAD + vòng đổi.
- UI: `TpaPalette.Apply(string themeId)` + `ThemeId`; `ShellViewModel` nút theme đổi vòng Tối → AutoCAD → Sáng, icon `theme-cad` (`ShellIcons`), chú thích
  "Giao diện: … · bấm → …"; `ShellPreferences.Theme` nhận `autocad`. Host `PaletteHost` đọc mã theme (rỗng → theo COLORTHEME như cũ).
- Spec `docs/specs/ui/design-system.md` mục 1 "Ba theme", CHANGELOG, F 1751–1753, HANDOFF.

## Kiểm tra
- `dotnet test tests/TPArch.Core.Tests`: 2299 xanh (máy chủ mới: cài .NET 8 qua apt).
- Biên dịch thử Cad + UI + Host (net48, AutoCAD.NET 24, XAML lớp giả): 0 lỗi, không cảnh báo mới.
- Chưa thử trong AutoCAD (phiên web) → F 1751–1753.

## Lượt 2 — đổi sang tông GitHub (sau khi PR #113 gộp, bản 0.4.4)
- Người dùng: "tôi thích tone của trang web github, hãy điều chỉnh bộ theme vừa rồi giống web github". Nhánh làm lại từ main 2340425.
- Core `ThemeColors.GitHub` thay `AutoCad`: bảng màu Primer dark (nền `#0D1117`, thanh `#010409`, khung `#161B22`, nút / ô `#21262D`, gợi ý `#1C2128`, viền `#30363D`, chữ
  `#E6EDF3` / `#9198A1`, màu báo GitHub, nền dịu pha theo nền); nhấn giữ đúng cam TP-Arch `#F2603D` (đủ tương phản trên nền gần đen). `ThemeIds.GitHub = "github"`,
  `LegacyAutoCad = "autocad"` → `Normalize` ra `github` (máy đã chọn AutoCAD ở 0.4.4 không bị về Tối). Icon `theme-alt`. Test cập nhật.
- `dotnet test`: 2299 xanh; biên dịch thử Cad + UI + Host: 0 lỗi. Chưa thử trong AutoCAD → F 1754–1755.

