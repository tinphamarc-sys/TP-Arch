# 2026-12-18 — Claude (Opus 5.5) — Bỏ sáng xanh khi gán layer / vật liệu

Nhánh / PR: `claude/bo-sang-xanh-gan` (nền main 7cd5f8a)

## Người dùng yêu cầu
- Ảnh ⚙ Tiêu chuẩn: ô A_Seen viền + nền xanh sau khi gán 1 đối tượng → "bỏ cái hiệu ứng xanh khi gán đi".

## Đã làm
- `SettingsView.xaml` `LayerCard`: bỏ lớp `Flash` (viền `Tpa.Good` + nền `Tpa.GoodSoft`).
- `LayerTileViewModel` / `MaterialRowViewModel`: bỏ `Flash`, `Blink()`; `SettingsViewModel` bỏ nghe sự kiện.
- `StandardsPick`: bỏ `LayerAssigned` / `MaterialAssigned`; `StandardsAssignCommands` bỏ gọi Raise.
- `TPArch.UI.Controls.Motion`: bỏ `FlashWhen` / `Flash` (không còn ai dùng).
- Spec design-system mục 9 ("Vừa gán" = chỉ thông báo nhỏ), CLAUDE.md module Settings, F 1914–1916, plan UI6b, CHANGELOG.

## Kiểm tra
- Build 2021 + 2025 xanh; test Core 2614 xanh. Trong AutoCAD: CHƯA (F 1914–1915).

## Lưu ý cho AI sau
- Người dùng không muốn hiệu ứng nổi trên ô sau khi gán — đừng thêm lại (cùng tinh thần AGENTS.md mục 32 "không làm sáng").
