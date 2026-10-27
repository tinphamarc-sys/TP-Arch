# 2026-10-27 — Claude Code (web) — Xem trước khi tách tường, gộp tường, bo / vát góc tường

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #27 (cùng PR với I9 + G8 + tầng hầm + tách tường — chưa merge).

## Người dùng yêu cầu
- "Làm phần này: chưa có hình xem trước điểm cắt khi rê chuột, và chưa có lệnh ngược lại để gộp hai đoạn thẳng hàng cùng kiểu thành một tường".
- "Làm thêm phần tạo tường như trong hình" — ảnh hai tường chữ L: "tường fillet" (góc cong) và "tường chamfer" (góc vát).

## Đã làm
- Core:
  - `WallMerge` (gộp + `Reverse` giữ hình);
  - `WallCorner` (`Fillet` / `Chamfer` đo ở mặt trong, `NearestCorner`);
  - `WallSplit.CutPoint`.
  - Test `WallMergeCornerTests` + thêm `WallSplitTests`.
- Module Tường:
  - xem trước khi tách (`ShowSplitPreview`, `AddWallOutline`);
  - `Commands/WallCommands.Corner.cs`: `TPA_WALL_MERGE`, `TPA_WALL_FILLET` — có xem trước, góc hai tường tự gộp;
  - nút ⧉ Gộp / ◠ Bo / vát góc trên mini panel tường và tab Tường.
- Tài liệu: spec `docs/specs/walls/wall-split.md` (Xem trước, Gộp, Bo góc / vát góc), F 515–523, HANDOFF, plan (dòng WS), CLAUDE.md module Tường.

## Người dùng đã chốt (trong chat)
- Làm xem trước, gộp, bo / vát góc như ảnh.
- Mặc định khi code (ghi ở spec):
  - kích thước bo / vát đo ở mặt trong;
  - góc hai tường riêng tự gộp;
  - gộp chỉ khi cùng kiểu.

## Kiểm tra
- Test Core: xanh.
- Biên dịch thử module + UI trên Linux: xanh.
- Build PR: chờ CI.
- Người dùng thử AutoCAD: chưa (F 482–523).

## Còn dở / việc tiếp theo
- Vát chỉ một khoảng (hai phía bằng nhau); bo / vát góc có cung kề chưa làm.
