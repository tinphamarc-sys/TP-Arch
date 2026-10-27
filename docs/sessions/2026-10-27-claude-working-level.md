# 2026-10-27 — Claude Code (web) — Tầng đang vẽ luôn thấy + thanh cuộn / ô chọn tối

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #29 (cùng PR với "Lưu thành icon" — chưa merge).

## Người dùng yêu cầu
- Ảnh tab Trục & Cos:
  - thanh cuộn xấu, không hợp tool;
  - review, thiết kế đẳng cấp.
- Tầng đang vẽ: vẽ ở bước nào cũng không biết đang chọn đúng tầng chưa, phải quay lại tab xem → giải quyết chuyên nghiệp.

## Đã làm
- Cơ chế chung `ITpaHost.AddPaletteHeaderItem` → `ShellViewModel.HeaderItems` (đầu khung cạnh logo, mọi tab).
- Module Công trình:
  - ô tầng `LevelSwitcher` (chọn tầng, Theo khung đang xem, Thiết lập tầng…);
  - ô thanh trạng thái AutoCAD `LevelStatusPane`;
  - `LevelViewFollower` tầng tự theo khung mặt bằng đang xem (Core `LevelFollow`);
  - lệnh `TPA_LEVEL_UP / _DOWN` (Core `LevelChoices`);
  - tab Trục & Cos: bỏ thẻ tầng đang vẽ, bấm dòng tầng để chọn, nút / tooltip ngắn.
- `Dark.xaml`: thanh cuộn mảnh (style ngầm `ScrollBar`), `Tpa.ComboBox` có template tối.
- `ShellPreferences.Current` (một bản dùng chung) + `manualLevel`.
- Tài liệu:
  - spec mới `docs/specs/project/working-level.md`;
  - AGENTS.md mục 14–15;
  - spec UI;
  - cheatsheet thanh trạng thái;
  - F 539–549;
  - CLAUDE.md module Công trình.

## Người dùng đã chốt (trong chat)
- Tầng đang vẽ phải luôn thấy, không quay lại tab (ghi ở spec working-level + AGENTS.md mục 14).
- Thanh cuộn hợp tông tool (AGENTS.md mục 15).

## Kiểm tra
- Test Core: xanh (801).
- Biên dịch thử trên Linux (stub XAML, có thử cả Host): sạch.
- Chờ thử F 539–549.

## Việc tiếp theo
- Nếu người dùng muốn: phím tắt mặc định cho lên / xuống tầng.
- Tiếp R6c.
