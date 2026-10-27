# 2026-10-27 — Claude Code (web) — G6: cấu kiện đi theo lưới

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #26 (cùng PR với G5a + G5b — chưa merge).

## Người dùng yêu cầu
- "G6" (sau G5b).

## Đã làm
- Core `Grids/GridFollow.cs` (mới): `GridFollowAction`, `GridFollowContext` (block lưới cũ → lưới chung mới, cùng gốc / góc), `GridFollow.Column / Beam / Wall`
  (kiểm vị trí theo `host` trên lưới cũ, dời giữ độ lệch, gắn lại khi dời tay còn sát nút / nhịp, bỏ gắn khi mất trục), `Summary`. `GridSystem.FollowComponents`
  (JSON `follow`, mặc định bật). Test `GridFollowTests` (11) — tổng 723 xanh.
- Cad `Grids/GridFollowers.cs` (mới): `IGridFollower`, `GridFollowCount`, danh bạ `GridFollowers`.
- Module Tường: `Commands/WallCommands.GridFollow.cs` (`WallGridFollower`); Cấu kiện: `Services/ComponentGridFollower.cs`; đăng ký ở `Initialize`.
- Module Công trình: `ProjectCommands.SaveSharedGrid` + `AskGridFollow` (hỏi Dời theo / Bỏ qua lần này, dời sau khi ghi lưới, cùng lệnh). UI: ô bật / tắt ở `GridDialog`.
- Tài liệu: spec grid-v2 "Ghi chú G6" + dòng G6; F 466–475; HANDOFF; plan; CLAUDE.md module Tường / Cấu kiện / Công trình.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — theo spec grid-v2 mục "G6 — đi theo lưới, bật mặc định: bảo vệ"; mặc định khi code ghi ở "Ghi chú G6")

## Kiểm tra
- Test Core: xanh (723). Biên dịch thử module trên Linux (tham chiếu AutoCAD 2025): xanh. Build PR: chờ CI. Người dùng thử AutoCAD: chưa (F 444–475).

## Còn dở / việc tiếp theo
- G7: sàn / phòng đi theo lưới, dim tạm tường / dầm cong, grip uốn đoạn thẳng thành cung, mini panel vẽ trục, mẫu lưới cá nhân.
