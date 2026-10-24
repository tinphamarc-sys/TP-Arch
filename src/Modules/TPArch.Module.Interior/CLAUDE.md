# Module Nội thất (TPArch.Module.Interior) — tab Nội thất (ADR-0007, R4)

Spec `docs/specs/interior/rooms.md` (R4a), `furniture.md` (R4b). Order = 14.

## Trạng thái

- R4a (build OK 20/10): phòng `tpa.room`, bảng `tpa.roomschedule`, lệnh TPA_ROOM_PLACE / QUICKEDIT / UPDATE / SCHEDULE, mini panel
  phòng + viền sáng, cập nhật theo tường (sau TPA_WALL_* và ⟳).
- R4b (đã viết code, chờ build): đồ nội thất `tpa.furniture` (dựng sẵn / file .dwg / block trong bản vẽ), TPA_FURNITURE_PLACE / QUICKEDIT /
  SCHEDULE, mini panel đồ, áp tường.

## Cấu trúc

- Core `TPArch.Core.Interior/Rooms.cs` (test `tests/TPArch.Core.Tests/Interior`): Room, RoomRules (FaceLines = hai mặt lõi tường, FindBoundary
  qua `Components.RegionFinder`, Create / SetBoundary, khối lượng, NextNumber, TagLines, gợi ý tên / hoàn thiện), RoomSchedule + Rules + Storage.
- `Services/RoomRenderer`: BlockReference ở gốc, block `*U` CHỈ có tag 3 dòng (không vẽ biên — tránh chọn nhầm khi bấm mép tường).
  `FaceLines(tr, db, levelId)` đọc envelope `tpa.wall` (không tham chiếu module Tường) + BlockTransform. `RoomReader` gộp MOVE vào tag + biên.
- `RoomHighlight`: biên phòng đang chọn = transient (xanh, nét 0,5).
- `RoomQuickPanelHost` (đặt: tên + hoàn thiện mặc định `InteriorRuntime.Defaults`; sửa: TPA_ROOM_QUICKEDIT), `RoomQuickPatch`.
- `RoomWatchers`: chọn tag (chỉ phòng, không lẫn đối tượng TP-Arch khác) → panel; sau TPA_WALL_* có phòng → gửi TPA_ROOM_UPDATE (không echo).
- Core `Interior/Furniture.cs` (test `FurnitureTests.cs`): danh mục + `Shape` (hình tham số, cạnh y = 0 áp tường), `SnapToWall`, `Rows` / `Table`.
  `Services/FurnitureLibrary` (Choices, ImportFile ngoài transaction, EnsureBlock `TPA_NT_*`, Size), `FurnitureStore`, `FurnitureJig`
  (EntityJig), `FurnitureQuickPanelHost` + Patch, `FurnitureScheduleRenderer`. Watcher chọn (RoomWatchers) xử lý cả phòng và đồ.
- `RoomScheduleRenderer`; `Commands/RoomCommands` (+ `RunShared` cho `FurnitureCommands`) — `Run(..., updateSchedules)` vẽ lại bảng phòng cuối lệnh.

## Quy tắc

- Biên phòng KHÔNG lưu cố định: tính lại từ điểm tag mỗi lần TPA_ROOM_UPDATE. Mất vùng kín → giữ biên cũ + báo.
- Layer `LayerIds.Room` (TPA_PHONG) ngoài `LayerIds.All`, fallback `RoomFallback`.
- Ô chữ trên mini panel dùng UpdateSourceTrigger=Explicit + code-behind (SelectionChanged / Enter / LostKeyboardFocus) — bảng nhỏ không lấy
  focus nên LostFocus của WPF không đáng tin.
