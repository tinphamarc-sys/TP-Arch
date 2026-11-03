# 2026-11-02 — Claude Code (web) — Lưu Tiêu chuẩn tự vẽ lại bản vẽ

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #40 merge), PR mới

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn › Vật liệu: "chỉnh hatch cho vật liệu xong không có chỗ nào cập nhật lại cho bản vẽ sao".

## Đã làm
- `TpaCommandNames.RefreshAll` (thứ tự "Cập nhật tất cả") — nút ⟳ đầu khung dùng lại.
- `TPA_SETTINGS_SAVE`: so tiêu chuẩn trước / sau (JSON); có đổi → xếp hàng các lệnh vẽ lại sau lệnh Lưu (một chuỗi, không kèm ESC). Chú thích icon Lưu "Lưu + vẽ lại bản vẽ".
- Spec settings-tab, Settings CLAUDE.md, CHANGELOG, F 707, HANDOFF.

## Kiểm tra
- Test Core xanh, biên dịch thử sạch. Chưa thử AutoCAD (F 707).

## Ghi chú
- Mỗi lệnh vẽ lại là một bước UNDO (như nút ⟳ hiện nay).
