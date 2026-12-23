# 23/12 — Claude — Đặt cửa tự do, phần 3 (cửa đứng riêng ở chỗ trống)

Nhánh `claude/dat-cua-tu-do` (PR #154). Người dùng: "tiếp" (sau phần 2).

## Đã làm

- Core `Walls/StandingDoors.cs`: `Carrier` / `Spot` (tường tạm đúng bằng ô cửa cho jig), `Attach` (tường nào nhận cửa, giữ mã / bản lề / phía mở, tường ngược chiều đổi đầu–cuối và trái–phải).
  `OpeningSync.Fits` thành internal để dùng lại. `ToolActions.Rotate` (R). Test `StandingDoorsTests` (12 ca), `ShortcutTests`.
- Module Tường: `WallCandidate.FromStanding`, jig `StandingThickness / StandingBase / StandingAngle / RotateStanding`, `KeyHook` R, `WallsRuntime.DoorStandingTurn`, `PlaceStanding`, W hai điểm ở chỗ
  trống (`PlaceWithWidth`), Tab chỉ ô rộng; `WallCommands.StandingDoors.cs` (`AttachStandingDoors`) gọi trong `AutoJoin` và `RunSync`.
- Sửa kèm phần 2: nét CAD đã bị xóa hẳn (vd. chuẩn hóa nét thành tường tool) → không còn báo nhầm "giữ N nét tường bạn đã sửa"; cửa trên nét CAD chỉ đặt ở Model.
- Tài liệu: spec, opening.md, glossary, CHANGELOG, plan CTD, HANDOFF, F 2061–2070.

## Kiểm

- `dotnet test tests/TPArch.Core.Tests`: 2822 xanh. Build AutoCAD 2025 + 2021 xanh.
- CHƯA thử trong AutoCAD (F 2061–2070, cùng F 2040–2060). Chưa đo thời gian lệnh trên bản vẽ lớn.

## Lưu ý cho AI sau

- `AttachStandingDoors` chạy sau MỌI lệnh sửa tường: bản vẽ chưa có tên ứng dụng `TPA_CUA_CAT` thì thoát ngay; có thì đọc cửa tự do một lượt — bản vẽ lớn thấy chậm thì đo chỗ này trước.
- Chỉ cửa có dấu `RawDoorMark` mới tự gắn (cửa kéo từ ô mẫu / chuẩn hóa đối tác đứng riêng là cố ý).
