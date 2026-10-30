# 2026-10-29 — Claude Code (web) — Tách rời tường (X1, như EXPLODE)

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #33 merge), PR mới.

## Người dùng yêu cầu (ảnh tường gấp khúc dọc – ngang – dọc)
- "Thêm chức năng khi vẽ giống autocad là explode, gợi ý lệnh là X1, để tách tường gấp khúc thành tường rời."

## Đã làm
- Core `WallSplit.Explode` (cắt tại mọi đỉnh qua `Split` sẵn có: cửa theo tâm, đầu thật giữ vữa / bo đặc, đoạn dài nhất giữ mã); test 2 ca. `ShortcutSet` v5 thêm X1
  (nếu trống) + test. Tổng 874 test xanh.
- Lệnh `TPA_WALL_EXPLODE` (`Commands/WallCommands.CadEdits.cs`, chọn như EXPLODE qua `TargetWalls`), icon `Tpa.Icon.Explode` trên tab Tường + mini panel, chú thích
  "Tách rời tường · X1". AGENTS.md mục 21 thêm X1; spec shortcuts.md + wall-split.md "Tách rời". Biên dịch thử sạch.

## Còn lại
- Chờ người dùng thử F 638–641.
