# 22/12 — Claude — Đặt cửa tự do, phần 1 (code)

Nhánh `claude/dat-cua-tu-do` (PR #154). Người dùng: "code" (sau spec `walls/door-free-place.md`, 7 câu chốt).

## Đã làm

- Chia spec 3 phần, báo người dùng: (1) hút / bản lề / Tab 3 ô / W / bỏ mũi tên + 5 ô mã; (2) nét CAD / xref; (3) cửa đứng riêng. Lượt này làm phần 1.
- Core: `OpeningPlacementSolver.Solve(…, OpeningSnapOptions)` (thứ tự EQ → thẳng tâm → cách nách → bước), `AlignStations(frame, segment, doors, sources)`, `NearHinge`;
  `OpeningSpot.Aligned / NachSnapped / NearStart`. `Settings/RecentList` (Touch / Pick / Parse / Format) — `MoldingLibraryRules.Recent / Touch` gọi lại (không chép).
  `ToolActions.Edges` W, `Code1…Code5` 1–5 (bộ phím cũ tự có mặc định, không đổi `CurrentVersion`).
- Module Tường: jig `HingeNear / NearFlipped / NachOffset / ToggleCenter / NearestWall`, `DimCell` + dim tạm 3 ô phía không có cánh, nét dóng xanh nét đứt (`Dashes`);
  lệnh `TypedSpot(…, out width, keys)`, `ResizeTemplate`, `PlaceByEdges`, `PickRecent`; `KeyHook.ForDoor(jig, pickRecent)` bỏ mũi tên; `OneTouchKeys.Paused`.
  `WallsRuntime.DoorHingeNear / DoorCenterSnap / DoorNachOffset / DoorRecent / TouchDoorType / RecentDoorTypes`.
- Panel: `ViewModels/DoorPlaceViewModel`, `Views/DoorPlaceTiles`, `Views/DoorPlaceOptions`; `DoorQuickPanelHost.ShowPlace(…, optionsChanged)` ghép StackPanel; `QuickPanelWindow.SetBody`
  tìm `PanelHeader.Actions` trong khối con của Panel (nút lật / xóa của DoorPanel vẫn lên đầu bảng).
- Tài liệu: spec door-free-place (phần 1), opening.md (phím), CHANGELOG, plan CTD, HANDOFF, F 2040–2050 (+ sửa F 557).

## Kiểm

- `dotnet test tests/TPArch.Core.Tests`: 2793 xanh. Build AutoCAD 2025 + 2021 xanh.
- CHƯA thử trong AutoCAD (F 2040–2050).

## Lưu ý cho AI sau

- Thứ tự ô mã đứng yên trong một lệnh (phím 1–5 giữ nghĩa); danh sách gần đây chỉ cập nhật khi đặt xong.
- Hút thẳng hàng xét mọi cửa của mọi tường trong không gian (trừ chính đoạn đang rê) — chưa giới hạn khoảng cách vuông góc.
- Phần 2: cặp nét CAD song song 40–600 như `RawPlanSolids`; cắt nét + ghi bản gốc như `MoldingTrims`. Phần 3: xem `FreeDoors` / `WallCommands.FreeDoors.cs` đã có (cửa kéo ra Model).
