# 2026-12-17 — Claude (Opus 5.5) — Tường Từ nét / Theo lưới thành tùy chọn của Vẽ tường

Nhánh / PR: `claude/ve-tuong-tuy-chon` (nền main d1f5f53)

## Người dùng yêu cầu
- Ảnh tab Vẽ, mũi tên chỉ 2 nút "Từ nét" và "Theo lưới" của nhóm Tường: "chuyển 2 nút này thành lựa chọn phụ dưới command lúc bấm vẽ tường".

## Đã làm
- Core `CommandPlacements`: bỏ 2 nút `TPA_WALL_FROMCURVE`, `TPA_WALL_ASSIGN` khỏi nhóm `draw.walls`, ghi chỗ mới vào `Elsewhere` ("Vẽ tường (phím N / L …)"). Test
  `CommandPlacementsTests`: nhóm Tường chỉ còn `TPA_WALL_DRAW`, 2 lệnh có chỗ ở Vẽ tường.
- Module Walls `WallCommands.Draw`: lượt "Điểm đầu tường" dùng `PromptPointOptions` + `AddKey` `[N Từ nét/L Theo lưới]` (N, L không trùng phím một chạm F / Tab của Vẽ tường;
  lượt sau L vẫn là Lùi). Chọn từ khóa → thoát phần vẽ (mini panel, KeyHook tự gỡ) rồi gọi thẳng `FromCurve()` / `AssignToPlan()` trong cùng lệnh.
- Tên lệnh `TPA_*`, gõ tắt, nút ribbon AutoCAD giữ nguyên.
- Spec `walls/wall-draw.md`, `ui/free-drawing.md`; F 1896–1899; CHANGELOG; plan V2.

## Kiểm tra
- Test Core 2529 xanh; build 2021 + 2025 xanh.
- Trong AutoCAD: CHƯA (F 1896–1899) — từ khóa dòng lệnh chỉ thử được trong AutoCAD.
