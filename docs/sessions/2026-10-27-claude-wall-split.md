# 2026-10-27 — Claude Code (web) — Tách tường để đổi kiểu một đoạn

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #27 (cùng PR với I9 + G8 + tầng hầm — chưa merge).

## Người dùng yêu cầu
- Ảnh tường kín chữ nhật đang chọn, khoanh một đoạn cạnh trên: "Tôi muốn nâng cấp để làm sao tôi có thể cắt riêng đoạn tường như trên và đổi qua kiểu tường
  khác".

## Đã làm
- Core `Walls/WallSplit.cs`:
  - `AtPoints` (1 / 2 điểm) và `Edge` (cả cạnh); hỗ trợ tường kín (đoạn ngắn giữa hai điểm) và tường cong (cung cắt ra vẫn là cung);
  - cửa về đoạn chứa tâm (cửa vắt qua chỗ cắt thì đặt gọn + báo);
  - bỏ chỗ nối và gắn lưới;
  - đoạn dài nhất giữ mã tường cũ.
  - Test `WallSplitTests` (7).
- Module Tường:
  - lệnh `TPA_WALL_SPLIT` (`Commands/WallCommands.Split.cs`);
  - nút "✂ Tách đoạn (đổi kiểu riêng)" trên mini panel tường, nút "✂ Tách tường" trên tab Tường;
  - đoạn tách ra được chọn sẵn và mini panel hiện để đổi Kiểu.
- Tài liệu: spec mới `docs/specs/walls/wall-split.md`, F 508–514, HANDOFF, plan (dòng WS), CLAUDE.md module Tường.

## Người dùng đã chốt (trong chat)
- Cắt riêng một đoạn tường rồi đổi kiểu (ghi ở spec wall-split).
- Mặc định khi code:
  - 2 điểm / 1 điểm / Cạnh;
  - tường kín lấy đoạn ngắn;
  - đoạn tách ra được chọn sẵn.

## Kiểm tra
- Test Core: xanh.
- Biên dịch thử module + UI trên Linux: xanh.
- Build PR: chờ CI.
- Người dùng thử AutoCAD: chưa (F 482–514).

## Còn dở / việc tiếp theo
- Chưa có xem trước điểm cắt khi rê chuột; chưa gộp lại hai tường cùng kiểu thẳng hàng (ngược với tách).
