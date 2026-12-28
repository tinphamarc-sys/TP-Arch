# Module Nội thất (TPArch.Module.Interior) — nhóm Nội thất, Sàn, Trần của tab Vẽ (ADR-0007, ADR-0037, R4)

Spec `docs/specs/interior/rooms.md` (R4a), `furniture.md` (R4b). Order = 14.

## Trạng thái

- R4a (build OK 20/10): phòng `tpa.room`, bảng `tpa.roomschedule`, lệnh TPA_ROOM_PLACE / QUICKEDIT / UPDATE / SCHEDULE, mini panel
  phòng + viền sáng, cập nhật theo tường (sau TPA_WALL_* và ⟳).
- R4b (đã viết code, chờ build): đồ nội thất `tpa.furniture` (dựng sẵn / file .dwg / block trong bản vẽ), TPA_FURNITURE_PLACE / QUICKEDIT /
  SCHEDULE, mini panel đồ, áp tường.

## Cấu trúc

- Core `TPArch.Core.Interior/Rooms.cs` (test `tests/TPArch.Core.Tests/Interior`): Room, RoomRules (FaceLines = hai mặt lõi tường, FindBoundary
  qua `Components.RegionFinder`, Create / SetBoundary, khối lượng, NextNumber, TagLines, gợi ý tên / hoàn thiện), RoomSchedule + Rules + Storage.
- `Services/RoomRenderer`: BlockReference ở gốc, block `*U` CHỈ có tag (từ 25/11 tag v2: tên đậm + diện tích, cos là thuộc tính ẩn; cờ `TagHideName` / `TagHideArea` → Invisible, đọc ngược bằng `AdoptVisibility`); cos mặt bằng dưới tag = block cos riêng (`SyncLevelMark`, dữ liệu `tpa.roomcos`, Core `RoomLevelMarkRules`, handle trong `Room.LevelMarkHandle`; tag mất → `ReleaseLevelMark`) (không vẽ biên — tránh chọn nhầm khi bấm mép tường).
  `FaceLines(tr, db, levelId)` đọc envelope `tpa.wall` (không tham chiếu module Tường) + BlockTransform. `RoomReader` gộp MOVE vào tag + biên qua `TPArch.Cad.AutoCAD.Interop.RoomPose` (dùng chung với module Triển khai; tag là bản chép / dán → cả nét len / phào / trần đi theo — Core `RoomRules.MapPose`, 09/12).
- `RoomHighlight`: biên phòng đang chọn = transient (xanh, nét 0,5).
- `RoomQuickPanelHost` (đặt: tên + hoàn thiện mặc định `InteriorRuntime.Defaults`; sửa: TPA_ROOM_QUICKEDIT), `RoomQuickPatch`.
- `RoomWatchers`: chọn tag (chỉ phòng, không lẫn đối tượng TP-Arch khác) → panel; sau ⟳ tường (`TPA_WALL_REGEN`) có phòng → gửi TPA_ROOM_UPDATE (không echo).
- Phòng theo tường, tên phòng tự do (26/12, spec rooms.md "Tên phòng sửa tự do", "Diện tích đi theo tường"): module Tường ghi chỗ mặt tường đổi vào `EditSync.Session<WallFaceChanges>` (mọi đường ghi / xóa
  tường đều qua `WallRenderer`); lúc rảnh `RoomWallFollower.Needed` hỏi (chỉ đọc) → có phòng phải viết lại mới gửi `TPA_ROOM_WALLS_AUTO` (`EditSync.RegisterLast`, chạy sau mọi lệnh đồng bộ). Phòng chỉ vừa hở →
  báo tại chỗ, KHÔNG gửi lệnh (lệnh rỗng = một bước Ctrl+Z thừa). Vùng kín của tầng dựng một lần bằng Core `RoomRegions`, đọc bản vẽ qua `RoomSurroundings`; đừng gọi `RoomRules.FindBoundary` trong vòng lặp phòng.
- `RoomRenderer.Update` KHÔNG đặt lại góc, cỡ, layer, màu của tag: chỗ mới chỉ bằng `TransformBy`, chữ bằng `ToolBlocks.SetTexts`. Đọc tag vừa sửa: `RoomReader.Stored` (dữ liệu lúc ghi) + `RoomPose.Carry` (phép
  người dùng vừa làm) + Core `RoomTagMoves.Apply`.
- Core `Interior/Furniture.cs` (test `FurnitureTests.cs`): danh mục + `Shape` (hình tham số, cạnh y = 0 áp tường), `Rows` / `Table`.
  `Services/FurnitureLibrary` (Choices, ImportFile ngoài transaction, EnsureBlock `TPA_NT_*`, Size), `FurnitureStore`,
  `FurnitureQuickPanelHost` + Patch, `FurnitureScheduleRenderer`. Watcher chọn (RoomWatchers) xử lý cả phòng và đồ.
- `RoomScheduleRenderer`; `Commands/RoomCommands` (+ `RunShared` cho `FurnitureCommands`) — `Run(..., updateSchedules)` vẽ lại bảng phòng cuối lệnh.
- Chỉ trần (spec `interior/ceiling-molding.md`, 21/12): Core `Interior/CeilingMoldings.cs` (`CeilingMolding`, `MoldingRules` — gân, mép từ đường tường + ngược lại, đầu vát,
  khung mặt cắt từ 3 đỉnh, `RoomCeilingElevation`; `MoldingLibraryRules`) + `MoldingLibraryStore` (JSON trong TP Arch › Thư viện › Chỉ trần). Cad `Interior/MoldingEntities` (dấu
  `TPA_CT` trên polyline mép, `TPA_CT_NET` trên nét gân). Module: `MoldingWriter` (ghi / Reshape / Resync), `MoldingJig` (hình tạm nét đứt cam + `CurvePoints`), `MoldingPanelHost`
  (vẽ / sửa / lưu biên dạng; thư viện đọc ghi ngay, việc cần bấm bản vẽ thì gửi lệnh), `Commands/MoldingCommands` (vẽ, `_EDIT`, `_BIND`, `_PICK`, `_INSERT`, `_SYNC_AUTO` qua EditSync;
  nét gân chép theo bản COPY bị xóa — `StrayPart`). `RoomWatchers` chọn polyline mép HOẶC nét gân → panel chỉ.

## Phòng nét CAD + chỉ / len chờ tag (24/12, spec rooms.md, ceiling-molding.md)

- Dò biên nét CAD: chỉ qua `RoomCommands.TraceCadBoundary(ed, settings, điểm UCS)` (tắt tạm layer không phải biên, khép ô cửa bằng Core `DoorSwings.Read`) — không gọi `ed.TraceBoundary` trực tiếp.
- Gắn chỉ / len vào phòng: chỉ qua Core `MoldingRooms` (`Attach`, `Follows`, `Waits`, `OwnerOf`) và `MoldingRoomBinder` (`Adopt` khi tạo / COPY tag, `Rebind` khi COPY chỉ). `AwaitRoom` = đang chờ tag.
- Trong lệnh vẽ chỉ / len, tường + cửa đọc một lần qua `DrawWalls`. Phòng đổi → `RoomTables.UpdateAll` (bảng phòng, đồ, chỉ, len), không gọi lẻ từng bảng.

## Len theo cửa (24/12, spec skirting.md "Len theo cửa")

- `SkirtingDoorWatcher` nhớ chỗ cửa đi theo tường (`SkirtingSpot`) trong bộ nhớ, chỉ ở bản vẽ có chỉ / len; sự kiện chỉ ghi mã. EditSync bỏ qua thay đổi do lệnh `TPA_*` tạo ra → cần bộ theo dõi riêng này.
- Tính toán ở Core `SkirtingDoors.Follow` (nối chỗ cũ, cắt chỗ mới); lệnh `TPA_SKIRTING_DOORS_AUTO` chỉ ghi kết quả. Tách khúc len: `MoldingWriter.Split` (giữ layer, màu, cos). Đổi len xong gọi `MoldingCommands.RefreshPanels`.
- Lệnh tự chạy mới phải thêm vào `ProjectShareWatcher.FollowUps` và `CommandPlacements` (`Auto`), không thì đồng bộ dữ liệu chung coi là thao tác của người dùng.

## Đặt đồ tự do — phần 1 (23/12, spec `interior/furniture-free-place.md`)

- Core `FurniturePlacement.cs` (`FurnitureFace(s)` mặt hoàn thiện, `FurnitureBox` khung theo toạ độ khối, `FurniturePose` lật = tỷ lệ X −1, `FurnitureScene`, `Solve` / `AtClearance` — hút trong khoảng trống dùng
  CHUNG `OpeningPlacementSolver.SnapInGap` với cửa) và `FurnitureDims.cs` (`Around` số đo 4 phía, `Clearance`, `ResizeShift`). Góc theo thứ tự 0 lưng-trái · 1 lưng-phải · 2 trước-phải · 3 trước-trái; cạnh i = góc i → i+1.
- `FurnitureSurroundings` (file `FurnitureSceneReader.cs`): đọc tường / cột / xref / đồ / nét CAD một lượt; `Scene(except)`. `FurniturePlaceJig` (DrawJig, vẽ qua `IJigSketch` + `JigDims` của lớp Cad `Placement`),
  `FurnitureCommands.TypeOnDim` (Tab), phím qua `OneTouchKeys`. Lựa chọn nhớ: `InteriorRuntime.Furniture*` (ToolState `interior.furniture.*`).
- `FurnitureDimsHost`: số đo ảo của món đang chọn — chỉ ghi nhớ trong sự kiện, tính ở Idle, cảnh giữ tới lệnh kế (`CommandDone`); hiện qua `ITempDimEditor` (module Tường), gõ số → `FurnitureQuickPatch.MoveX / MoveY`.
- Sửa món (`QuickEdit`): dời / xoay / lật bằng `TransformBy` (thuộc tính đi theo); đổi cỡ / đổi món giữ cạnh đang chạm. Lật bằng `Matrix3d.Mirroring` trong mặt bằng: Normal vẫn +Z, tỷ lệ X đổi dấu (kiểm bằng accoreconsole 2021).

## Đặt đồ — phần 2a đợt 1 (23/12)

- Core: `FurnitureCatalog.cs` (món dựng sẵn — thêm món = một dòng + hình ở `FurnitureFigures`), `FurnitureFigures.Of(kind, view, w, d, h)` ba mặt, `FurnitureLibraryRules.cs` (lựa chọn, ★, mẫu, tìm, danh sách lần lượt).
- `FurnitureDisk` = phần trên đĩa (nhớ 30 giây, `Refresh()` khi vào lệnh); `FurnitureLibrary` = phần gọi AutoCAD. Danh sách `choices` là MẪU: muốn đổi số lúc đặt phải `Clone()` (đừng sửa thẳng phần tử).
- Panel: `FurnitureQuickViewModel` (không gọi AutoCAD) → `FurnitureQuickPatch` (mọi số để trống = không đổi) → lệnh. Ô số có `Tag` W / D / H / E / C / M, xử lý chung ở code-behind; đang gõ dở thì `Load` không đè ô đó.
- Sửa chỉ đổi món đang chọn; sau lệnh gọi `panel.OfferSpread` → nút phạm vi → patch có `Targets`. Không thêm đồng bộ ngầm.
- Độ cao: `FurnitureSurroundings.Placed(reference, box, item)` kèm đáy / đỉnh; cao = 0 nghĩa là chưa biết → coi như chiếm mọi độ cao.

## Đặt đồ — phần 2a đợt 2 (23/12)

- `FurnitureModel` (Core) = ba mặt + số đo + `Fixed` của món không dựng sẵn. Nằm ở HAI chỗ: NOD `TPA_FURNLIB` của file thư viện (`FurnitureModelDwg`) và extension dictionary của ĐỊNH NGHĨA block trên bản vẽ
  (`FurnitureLibrary.ModelOf / HasModel`) → đổi cỡ không cần file. `Loose` = file .dwg / block thường, chỉ để xem hình.
- Đổi cỡ được hay không: hỏi `choice.CanResize` / model, KHÔNG hỏi `Source == Builtin`. Tạo block: luôn đưa `model` vào `FurnitureLibrary.EnsureBlock`.
- `FurnitureDisk.Change(nhãn, sửa state, file, model)` = một bước Hoàn tác; ★ đi đường `Update` (không hoàn tác). `FurnitureDisk` không gọi AutoCAD: đọc / ghi .dwg qua `Reader` / `Writer` gán ở `InteriorModule`.
- Lấy mẫu / quét mặt chạy trong lệnh Đặt đồ: panel gửi từ khóa `FurniturePlaceJig.KeySample` để rời lượt rê, `OneTouchKeys.Paused` trong lúc chọn hình.
- Tay nắm giữa: `FurnitureGripOverrule` chỉ THÊM grip kiểu bấm (`TriggerGrip`), hàm lấy grip chạy mỗi lần chọn → block không có extension dictionary thì thoát ngay, khung block nhớ tới lệnh kế (`Forget`).
- Kéo ô trong panel tự viết bằng `Mouse.Capture` (code-behind), không dùng `DragDrop` của Windows.

## Đồ trên mặt cắt / mặt đứng (25/12, spec `ui/draw-any-view.md` mục 11)

- `Furniture.View` ≠ Plan = hình trên mặt cắt / mặt đứng, dữ liệu `tpa.furnitureface` (KHÁC `tpa.furniture`) → mọi chỗ đếm đồ không thấy. Đọc cả hai: `FurnitureStore.TryReadAny`, `All(tr, db, faces: true)`. Chỗ nào chỉ muốn
  món thật thì giữ `TryRead`.
- Đứng ở đâu: Core `FurnitureStanding` (dùng `SectionBays`), KHÔNG tính riêng trong jig. Cảnh đọc một lần bằng `FurnitureFaceScene`; phòng của món đang sửa: `RoomOf`, có thể null (không thấy sàn).
- Hình một mặt: chỉ qua `FurnitureFaceRules` (mặt đứng nhìn từ trong phòng nên trái ↔ phải ngược với khối mặt bằng). Tạo block vẫn là `FurnitureLibrary.EnsureBlock` theo `item.View`.
- Sửa xong gọi `FurnitureFaceEdit.Settle` để ghi cách sàn thật. Người dùng MOVE bằng AutoCAD thì KHÔNG kéo về sàn; bảng nhỏ đo lại lúc chọn.
- Tay nắm giữa: hút sàn rộng hơn hút mép, chỉ qua `FurnitureStanding.KeepLevel`.

## Quy tắc

- Biên phòng KHÔNG lưu cố định: tính lại theo tường (Core `RoomRegions.Follow`; điểm dò `RoomRules.Seed`, không phải chỗ đặt chữ) khi tường cạnh nó đổi và mỗi lần TPA_ROOM_UPDATE. Mất vùng kín → giữ biên cũ + báo.
- Layer `LayerIds.Room` (TPA_PHONG) ngoài `LayerIds.All`, fallback `RoomFallback`.
- Ô chữ trên mini panel dùng UpdateSourceTrigger=Explicit + code-behind (SelectionChanged / Enter / LostKeyboardFocus) — bảng nhỏ không lấy
  focus nên LostFocus của WPF không đáng tin.

## I6 — tag phòng / đồ nội thất có thuộc tính + vân tay (ADR-0011, đã viết code 25/10, chờ build)

Spec `docs/specs/interop/README.md` mục "Ghi chú I6".
- `RoomRenderer`: block tag dùng chung `TPA_PHONG_…` (`EnsureBlock`: 3 ATTDEF hiện căn giữa + ẩn) đặt TẠI ĐIỂM TAG; `RoomReader` tính biến đổi
  từ tư thế lúc vẽ cho tag mới. Create / Update đặt thuộc tính + vân tay; bản COPY → phòng mới.
- `FurnitureStore.Save` (dữ liệu + thuộc tính + vân tay) — gọi sau mọi lần sửa đồ; đồ dựng sẵn có ATTDEF TEN / RONG / SAU.
- `Services/InteriorEditSync` + `Commands/InteriorSyncCommands` (`TPA_INTERIOR_SYNC(_AUTO)`, đăng ký `EditSync`); `Services/InteriorPartnerApplier`.
- `TPA_ROOM_UPDATE` bỏ qua phòng có sửa chưa quét (`ToolBlocks.HasPendingEdits`).

## I7d — bảng thống kê là AutoCAD Table (ADR-0011, đã viết code 26/10, chờ build)

- `RoomScheduleRenderer` / `FurnitureScheduleRenderer` vẽ qua `ToolTables`; `RoomTableSource` (ô TÊN PHÒNG / SÀN / TƯỜNG / TRẦN → phòng có số + tên
  cùng dòng, `InteriorSync.ApplyRoom`), `FurnitureTableSource` (mọi ô → ghi chú). Đăng ký ở `InteriorModule`. Spec interop "Ghi chú I7d".

## I8b — nhận nuôi (ADR-0011, đã viết code 26/10, chờ build)

- `Services/FurnitureAdopter`: block đồ `TPA_NT_…` / `TPA_NTF_…` / block đã dùng làm đồ chưa có dữ liệu → đồ nội thất (Core `FurnitureAdoption`;
  trong file → gắn dữ liệu vào chính block). `FurnitureLibrary.FileForBlock`. Đăng ký `Adopters.Register` ở `InteriorModule`.

## I8c — đồ nội thất block động (ADR-0011, đã viết code 26/10, chờ build)

- Kéo tham số đồ block động → `FurnitureAdopter.ResizeFromBlock` (khung bao hình block hiện tại, Core `InteriorSync.ResizeFromBlock`) trong `InteriorEditSync`
  (trường `dyn:` của đồ) và `InteriorPartnerApplier` (đặt tham số đối tác bằng `DynamicBlocks.ApplyChanges`). KHÔNG gán lại `BlockTableRecord` cho đồ
  block động (mất tham số).

## Triển khai phòng TK1 (02/11, ADR-0015)

- `Commands/RoomFromPolylineCommands` (`TPA_ROOM_FROM_PLINE`): polyline kín → Core `RoomGeometry.Validate / Densify / LabelPoint` → `Room.FixedBoundary = true`.
  `TPA_ROOM_UPDATE` bỏ qua tìm lại biên cho phòng biên cố định (chỉ cập nhật cos). Quy tắc "biên phòng không lưu cố định" ở trên chỉ áp cho phòng đặt bằng bấm.
- TK3 (02/11): `Services/RoomBuilderService` = `IRoomBuilder` (đăng ký ở `InteriorModule`) — bảng Triển khai phòng (module Công trình) tạo phòng biên cố định / ghi lại số,
  tên, cao trần, hạ cos, lớp sàn, dày trần; vẽ lại tag + bảng phòng. Mỗi lần gọi một transaction (trong lệnh `TPA_ROOM_DEPLOY`).
- Triển khai phòng TK7 (03/11): `Room.FloorLayers / CeilingLayers / SlabThickness / SkirtingHeight / CorniceHeight` (Core, mặc định, không tăng phiên bản); `FloorFinishThickness` / `CeilingThickness` = tổng lớp (`RoomRules.SyncLayers`) — module này đọc như cũ. Thiếu → `RoomRules.FillConstruction` từ ⚙ Tiêu chuẩn (bảng Triển khai ghi vào phòng).

## B6c2 — tỷ lệ tầng (17/11, spec room-deploy "Ghi chú B6c2")

- Chú thích theo tỷ lệ (hatch, chữ, nét đứt) vẽ theo tầng CỦA ĐỐI TƯỢNG: `new LevelAnnotationScale(tr, db)` trong bộ vẽ → `.Scale(settings, levelId)` / `.Settings(settings, levelId)`.
  KHÔNG dùng `settings.DrawingScale` / `SettingsRules.TextHeight(settings)` cho đối tượng thuộc tầng (bảng thống kê không thuộc tầng thì vẫn được). Hình tạm lúc vẽ mới
  = tầng đang vẽ. Bộ "theo tỷ lệ tầng" của module (`ILevelScaleFollower`) đăng ký ở Initialize.
- Nội thất: `RoomLevelScaleFollower` (tag phòng — block `TPA_PHONG_<cỡ chữ>` theo tỷ lệ tầng của phòng).
