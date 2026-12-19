# 2026-12-19 — Claude (Opus 5.5) — Số lẻ đơn vị (UNITS › Precision) trong ⚙ Tiêu chuẩn

Nhánh / PR: `claude/do-chinh-xac-don-vi` (nền main 4311623 = 0.5.6)

## Người dùng yêu cầu
- Ảnh bảng Drawing Units (Precision 0.00 → 0): thêm dòng thiết lập dưới Tỷ lệ & chữ, nút gạt bật = theo tool, tắt = không theo, luôn nhớ lần lưu trước; xem demo trước.

## Đã làm
- Demo (canvas): https://claude.ai/artifact/RqXw6duhw3nxqkhKwSxvk2 — người dùng "duyệt".
- Core `Settings/UnitsSettings.cs` (+ `UnitRulesTests`), `ProjectSettings.Units` (null = tắt, không đổi JSON bộ cũ).
- Module Settings: VM + XAML dòng Số lẻ, `Services/UnitsFollower`, `SettingsCommands.ApplyUnits`; UI `Tpa.Switch`.
- Spec `settings/drawing-units.md`, F 1952–1956, CHANGELOG, CLAUDE.md module.

## Người dùng đã chốt (trong chat)
- Chỗ + nút gạt + nhớ số khi tắt (demo duyệt). Thời điểm đặt: hỏi, người dùng chỉ "duyệt" → phương án đề xuất (ghi spec mục 3).

## Kiểm tra
- Test Core 2639 xanh; build Settings 2021 + 2025 xanh. Trong AutoCAD: CHƯA (F 1952–1956). Chưa dựng ảnh WPF của tab (máy ảo Linux).

## Còn dở / việc tiếp theo
- Chờ ảnh thử. Nếu người dùng muốn chỉ đặt khi Áp chuẩn (không tự đặt lúc mở file) → bỏ `UnitsFollower.Start`.
