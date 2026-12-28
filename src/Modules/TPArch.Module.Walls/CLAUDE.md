# Module Tường (TPArch.Module.Walls) — tab "Tường" + tab "Cửa" (ADR-0007)

Clone đủ chức năng 2 tab Shop Tường và MB Tường của palette sxCAD + cải tiến, gộp thành MỘT tab theo thứ tự quy trình
(bố cục chốt 19/10 ở docs/specs/walls/README.md — KHÔNG tách lại tab MB Tường).
Ảnh mẫu: `docs/reference/sxcad-ui/01-shop-tuong.png`, `02-mb-tuong.png`. Specs: `docs/specs/walls/`.
Tên lệnh: `WallCommandNames.cs` (nguồn duy nhất).

## Trạng thái

- P0 (xong): module nạp được.
- P1 (đã viết code, CHƯA build thử trên AutoCAD): tab Shop Tường nhóm 1–3 chạy thật; lệnh `TPA_WALL_DRAW`,
  `_FROMCURVE`, `_EDIT`, `_UPDATE`, `_DELETE`, `_REGEN`. Nhóm 4, 5, Mặt cắt / 3D hiện nút mờ (P2–P5).
- P2a (đã viết code, chờ build): lỗ mở / cửa — `TPA_OPENING_ADD` / `_EDIT` / `_UPDATE` / `_DELETE`, nhóm 4 trên tab,
  cửa nằm trong `Wall.Openings` (station dọc đường vẽ), tường tự cắt + trừ khối lượng. Spec opening.md.
- P2a+ (đã viết code, chờ build): bảng nhỏ giữa màn hình (`OpeningDialog`) + đặt cửa kiểu Revit: `OpeningPlacementJig`
  (bóng cửa bám tường, dim tạm tới nách, hút giữa EQ, làm tròn 10 mm), `JigKeyHook` (Space / ←→ lật bản lề, ↑↓ mở vào/ra),
  từ khóa K (nhập khoảng cách) / T (thông số) / G (hút giữa); lệnh `TPA_OPENING_FLIP`. Logic tính vị trí ở Core
  `OpeningPlacementSolver` (có test) — jig chỉ vẽ.
- Sửa cửa = cùng jig (`EditMode`): cửa nhấc khỏi `Wall.Openings` rồi rê; Enter giữ vị trí; đổi bề rộng giữ khoảng cách nách gần
  (`ResizeCenter`). Mọi thay đổi bề rộng cửa đã đặt PHẢI qua quy tắc này, không đổi Width mà giữ tâm.
- Thư viện cửa (spec door-library.md + door-folder-library.md 15/12): `DoorLibraryStore` = thư mục `TP_Doors` (4 phần → nhóm → .dwg; dữ liệu trong
  XRecord `TPA_DOORLIB` của từng file — `DoorLibraryDwg` ghi / đọc bằng database phụ; quét có bộ nhớ đệm `door-library-cache.json`; API cũ Load / Save = Bộ cửa;
  block tự vẽ kiểu cũ ở `TP_Doors\_Block`). Ô chọn nhanh: `DoorLibraryQuickPick` đăng ký `DoorSamplePicker.Library` (mọi panel cửa có); bảng Mã cửa mở thẳng
  `DoorLibraryPicker`.
  `DoorBlocks` (tạo / nạp / chèn block — gọi `Ensure` NGOÀI transaction trước khi rê / vẽ lại), cửa sổ `DoorLibraryWindow`,
  lệnh `TPA_DOORLIB` / `TPA_DOORLIB_BLOCK` / `TPA_OPENING_REPLACE`. Chi tiết vẽ nằm trong `WallOpening.Style` (bản vẽ tự đủ).
- Tab nhóm 4 KHÔNG còn ô nhập cửa; mặc định bảng cửa = lần đặt trước (`WallsRuntime.CurrentOpening`). Bảng cửa không có ô
  bản lề / hướng mở (chỉnh bằng phím / chuột).
- P2b-1 (đã viết code, chờ build): trim giao L / T / X / nối thẳng — spec wall-joins.md. Core `WallJoiner` (thuần, tính lại
  toàn bộ mỗi lần), dữ liệu `Wall.Joins` / `Wall.NoJoin`, `WallLayout` (đầu / cuối từng nét sau khi nối), `WallGeometry`
  áp joins; lệnh `TPA_WALL_TRIM` + tự trim sau Vẽ / Line→Tường / Cập nhật / Xóa / Vẽ lại (`WallsRuntime.AutoJoin`).
  MIRROR gộp qua Core `WallTransform` (đảo đường vẽ, cửa + chỗ nối đổi theo). COPY trùng Id tường → Rejoin cấp Id mới.
- P2b-2 (đã viết code, chờ build): click tường tự nạp thông số (`Services/WallSelectionWatcher`, `WallEditSession.FromSelection`);
  joiner xử lý nút 3–4 đầu tường (3 lượt nối thẳng → L → T); lưới trục Core `TPArch.Core.Grids` (AxisGrid, GridSpacing, GridNames, GridGeometry, AxisSplitter)
  ; lệnh `TPA_WALL_ASSIGN` (Commands/WallCommands.Plan.cs). Lưới trục là của CÔNG TRÌNH (P2c, ADR-0006): form `TPArch.UI.Grids.GridDialog`,
  `TPArch.Cad.AutoCAD.Grids.GridRenderer` / `GridReader`, lệnh `TPA_GRID_FORM` ở module Project — Walls chỉ ĐỌC lưới (GridReader) khi áp tường.
- P2c: cao độ tường theo **tầng đang vẽ** của tab Công trình — `Services/LevelAwareSettings` bọc ISettingsService, thay `Levels`
  bằng cos tầng / tầng trên / dầm (`ProjectRules.ToLevelSettings`). Mọi công thức cũ giữ nguyên.
- P2c-3: tường gắn tầng `Wall.LevelId` (ghi lúc tạo). Cập nhật tường / Vẽ lại tính cao độ theo tầng CỦA tường:
  `WallsRuntime.SettingsFor(wall, settings, cache)` → `LevelAwareSettings.GetForLevel`. Không dùng tầng đang vẽ cho tường đã có tầng.
- R2a (đã viết code, chờ build): KIỂU TƯỜNG có tên — Core `Walls/WallTypes.cs` (WallType, WallTypeSet, WallTypeRules, WallTypeStorage
  NOD `TPA_WALLTYPES`), `Wall.TypeId`, `WallTemplate.TypeId`; `Services/WallTypeStore` (bộ kiểu của bản vẽ đang mở, mặc định Id cố định),
  lệnh `TPA_WALLTYPES` (`Commands/WallCommands.Types.cs`, bảng `Views/WallTypesDialog` + `WallTypePreview`). Tab Tường: danh sách kiểu
  thay nhóm Thông số + Trát (VM vẫn giữ các trường đó làm "bộ thông số vẽ" — chọn kiểu = nạp kiểu vào đó). Spec wall-types.md.
  Vật liệu / dày / hatch / trát là của KIỂU; Vẽ từ / lệch tim / cao / tầng là của TỪNG tường.
- R2b (đã viết code, chờ build): MINI PANEL — `Services/WallQuickPanelHost` (một bảng, hai chế độ) + `ViewModels/WallQuickViewModel`
  + `Views/WallQuickPanel`, khung chung `TPArch.UI.QuickPanel.QuickPanelWindow`. Vẽ: thông số vẽ = kiểu đang chọn + `WallsRuntime.Draw`
  (`WallDrawState`: Vẽ từ, lệch, cao) — `WallsRuntime.CurrentTemplate` KHÔNG còn đọc tab; phím Tab / Space qua `Services/KeyHook`.
  Sửa: `WallSelectionWatcher` (chọn tường / sau mỗi lệnh) → `Panel.ShowEdit`; mỗi thay đổi = `WallQuickPatch` → lệnh
  `TPA_WALL_QUICKEDIT` (UsePickSet | Redraw — giữ lựa chọn), áp cho `Session.EditingHandles`, rồi tự trim + nạp lại bảng.
  `TPA_WALL_UPDATE` chỉ còn in hướng dẫn. Tab Tường: nút dựng + tự trim + danh sách kiểu (không còn Đặt tường / Sửa tường).
  ShopWallViewModel vẫn còn các trường tường cũ (Name, Thickness…) — không dùng cho lệnh nữa, dọn ở R2c.
- R2c (đã viết code, chờ build): KIỂU CỬA — Core `Walls/DoorTypes.cs` (DoorType, DoorTypeRules, DoorTypeStorage NOD `TPA_DOORTYPES`),
  `WallOpening.TypeId`, `OpeningTemplate.TypeId`; `Services/DoorTypeStore` (khuôn như WallTypeStore), lệnh `TPA_DOORTYPES`
  (`Commands/WallCommands.DoorTypes.cs`, `Views/DoorTypesDialog` — "Thông số cửa…" dùng lại OpeningDialog). Mini panel cửa
  `Services/DoorQuickPanelHost` + `DoorQuickViewModel` + `Views/DoorQuickPanel`: Chèn cửa không mở bảng lúc đầu nữa (kiểu đang chọn,
  đổi trên panel → `jig.SetTemplate`); bấm chọn cửa → `WallSelectionWatcher` (PointMonitor nhớ con trỏ, `OpeningAt`) → panel cửa,
  lệnh `TPA_OPENING_QUICKEDIT`; nút Dời → `WallsRuntime.PendingDoorMove` + TPA_OPENING_EDIT không hỏi bấm. Một lúc chỉ hiện MỘT panel
  (panel tường / cửa ẩn nhau). Spec door-types.md.
- R2d (đã viết code, chờ build): THỐNG KÊ TƯỜNG theo kiểu — Core `Walls/WallSchedule.cs` (WallSchedule "tpa.wallschedule",
  WallScheduleRules.Rows / Table), `Core/Sheets/TableDrawing` (bảng CAD dùng chung); `Services/WallScheduleRenderer` (Create / UpdateAll / Any);
  lệnh `TPA_WALL_SCHEDULE`, `TPA_WALL_SCHEDULE_UPDATE` (`Commands/WallCommands.Schedule.cs`). `AutoJoin` luôn gọi `UpdateSchedules` ở cuối
  (mọi lệnh sửa tường đã gọi AutoJoin). Module đăng ký tab Thống kê (`Views/SchedulesView`). Spec wall-schedule.md.
- R2e (đã viết code, chờ build): GRIP — Core `Walls/WallGripRules.cs` (MoveVertex giữ cửa đúng chỗ, MoveOpening kẹp trong tường);
  `Services/WallGripOverrule` (GripOverrule BlockReference: grip đỉnh + tâm cửa, MoveGripPointsAt chỉ ghi chờ + xem trước, KHÔNG sửa
  block); lệnh `TPA_WALL_GRIPAPPLY` gửi khi GRIP_* xong. Đăng ký / gỡ trong WallsModule. Spec wall-grips.md.
- R2f (đã viết code, chờ build): DIM TẠM — Core `Walls/TempDims.cs` (TempDim, TempDimRules: WallDims / DoorDims / WallMoveFor /
  DoorStationFor / MoveWall + AttachedEnds / Snap); `Services/TempDimDisplay` (nét đứt mờ, dim đang gõ tô cam, dò trúng số),
  `TempDimService` (tính cho tường / cửa đang chọn), `TempDimInput` (bấm số / Tab) + `DimInputBox` (ô gõ số đè lên số dim — KHÔNG đặt
  ô khoảng cách trên mini panel, góp ý 20/10); watcher vẽ dim sau ShowEdit, xóa khi lệnh bắt đầu, đọc lại sau MỌI lệnh.
  Patch `DimIndex/DimValue` (tường: `MoveByDim`; cửa: station). `WallsRuntime.SnapStep` (ô Bước trên panel) dùng cho grip + jig cửa.
  Grip dời tường (`WallGripOverrule.MoveGrip`). Spec temp-dims.md.

## Phụ thuộc

- Cài đặt dự án lấy qua `ISettingsService` (`host.GetService`, module Settings đăng ký — ADR-0005), bọc bởi `LevelAwareSettings`
  khi có `IProjectService` (module Project, ADR-0006). KHÔNG đọc NOD `TPA_PROJECT` trực tiếp.
  KHÔNG đọc `standards/*.json` / NOD trực tiếp, KHÔNG viết cứng layer / màu / hatch (dùng `LayerIds`).

## Cấu trúc

```
src/Core/TPArch.Core/Walls/   Wall, WallFinish, WallGeometry, WallQuantities, WallTemplate, WallValidator (thuần, có test)
WallsRuntime.cs               dịch vụ dùng chung cho lệnh (Settings, Logger, Session)
Services/WallEditSession      trạng thái "đang sửa" + thông số trên tab — KHÔNG dùng AutoCAD (handle = long)
Services/WallRenderer         Wall → block ẩn danh *U + BlockReference tại gốc; dữ liệu trên BlockReference (TPA_DATA)
Services/WallReader           đọc Wall từ BlockReference, gộp MOVE / ROTATE / MIRROR vào đường vẽ
Services/WallSelection        hỏi "Chọn tường" (WallPicker: bấm lần lượt nhiều tường chung một nét), duyệt mọi tường trong Model + Layout
Commands/WallCommands.cs      các lệnh TPA_WALL_* (mỏng: hỏi input → Core → WallRenderer, một transaction / lệnh)
Commands/WallCommands.Openings.cs  lệnh cửa TPA_OPENING_* (partial cùng lớp)
Core Walls/WallOpening, WallPathFrame (station ↔ điểm), OpeningSymbolGeometry, OpeningTemplate — có test
ViewModels/                   ShopWallViewModel, FinishRowViewModel, OptionItem
Views/                        WallsPaletteView.xaml (tab Tường), DoorsView.xaml (tab Cửa) — chung ShopWallViewModel; OpeningDialog, DoorLibraryWindow
```

Quy tắc: lệnh đọc thông số tab qua `WallsRuntime.CurrentTemplate(settings)`; tab chưa mở → mặc định theo cài đặt.

## Dữ liệu tường (docs/specs/walls/wall-data.md)

`Wall { id, name, nameLocked, materialId, hatch, thickness, justification(left|center|right), heightMode(auto|manual), height,
baseElevation, closed, path[{x,y,bulge}], finishes{left,right,top,bottom:{type,thickness,fullHeight,height}}, openings[...] }`
Lưu bằng `EnvelopeSerializer<Wall>("tpa.wall", 1)` + `EnvelopeStore`.

## Quy tắc đã chốt

- Trát 4 mặt: Trái / Phải = hai mặt đứng (diện tích = dài × cao trát, trừ lỗ mở); Trên / Dưới = đỉnh / đáy tường
  (diện tích = dài × dày). "Hết" = trát hết chiều cao tường.
- Chiều cao tường mặc định = cos tầng trên − cos tầng đang vẽ − cao dầm (tab Công trình), trừ khi nhập tay.
- Click thân / mép / tag tường → thông số tự nạp lên tab; ESC thoát trạng thái sửa.

- Dựng từ lưới (gốc là tab MB Tường của sxCAD): đầu vào là NÉT TIM, áp tường LUÔN giữa tim; lệch bằng `Wall.AxisOffset`
  (nút Lệch trái / Tim / Lệch phải). Chỉ đổi bề dày → giữ tim (WallTemplate.MergeChanges). Thông số dùng chung nhóm 1–2; form lưới trục nhập số trục / khoảng cách / tên trục; đánh số theo quy tắc người dùng thiết lập
  (tab Cài đặt, `standards/naming.json`); "Đặt cấu kiện khác" gọi Thư viện cấu kiện của module Components — spec docs/specs/walls/plan-walls.md
- Excel khối lượng: đúng mẫu video 2 — spec docs/specs/walls/qto-excel.md.
- Dùng nội bộ: không có mã bản quyền / kích hoạt.

## R6a (đã viết code, chờ build)

Thống kê cửa `TPA_DOOR_SCHEDULE` (Core `Walls/DoorSchedule.cs`), `WallScheduleRenderer` vẽ cả bảng tường + cửa (`UpdateAll` đọc
lanh tô NOD TPA_LINTELS → XÂY trừ lanh tô), `WallScheduleWatcher` gửi TPA_WALL_SCHEDULE_UPDATE sau TPA_OPENING_* / TPA_DOOR* /
TPA_LINTEL*. Spec `docs/specs/walls/door-schedule.md`. Hằng TPA_SECTION / TPA_3D_* / TPA_TAG / TPA_DIM_* / TPA_QTO_* trong
`WallCommandNames` chỉ là tên đặt chỗ cũ (không có lệnh) — TPA_3D_BUILD thật nằm ở module Công trình (R5c).

## I3 — cửa là block riêng (ADR-0011, đã viết code 25/10, chờ build)

Spec `docs/specs/interop/README.md` mục "Ghi chú I3".
- `WallRenderer.RenderOpenings / EraseOpenings / EnsureOpeningBlock`: mỗi lỗ mở = block ref `TPA_CUA_<mã>_<băm>` cạnh tường (thuộc tính
  ẩn MA_KIEU / RONG / CAO / CAO_DO, envelope `tpa.opening`, vân tay `door`); `Wall.OpeningRefs` = mã lỗ mở → handle. Block tường KHÔNG vẽ
  ký hiệu cửa nữa. Chỉ xóa block cửa có `wallHandle` = tường đang vẽ (COPY tường → hai tường cùng `OpeningRefs` cũ).
- Chọn / grip: `WallSelection.TryReadPicked` (tường hoặc block cửa → tường), `TryReadOpening`; `WallSelectionWatcher` bấm 1 cửa → panel cửa;
  `WallGripOverrule` grip trên block cửa = grip lỗ mở của tường.
- `TPA_OPENING_SYNC` (gõ tay, cả bản vẽ) / `TPA_OPENING_SYNC_AUTO` (bộ theo dõi gửi, chỉ phạm vi đã nhớ) — `Commands/WallCommands.Sync.cs`
  + `Services/OpeningRefScanner` + `Services/OpeningSyncWatcher` (từ I5: chỉ đăng ký với bộ theo dõi dùng chung `TPArch.Cad.AutoCAD.
  Interop.EditSync` — nhớ handle block có dữ liệu sửa ngoài lệnh TPA_, lúc rảnh gửi lệnh một lần; bỏ qua sau U / REDO). Logic thuần ở Core `OpeningSync`. Tường bản copy nhận ra qua `OpeningRefs` trỏ cửa tường khác.
- `Services/DoorPartnerApplier` (đăng ký `PartnerAppliers` ở `WallsModule`).

## I4 — tường là block có tên + thuộc tính (ADR-0011, đã viết code 25/10, chờ build)

- `WallRenderer`: block `TPA_TUONG_<mã>_<băm>` (Core `WallObjects.BlockName`) thay `*U`; ATTDEF ẩn MA_KIEU / DAY / CAO / CAO_DO_CHAN ở điểm
  đầu tường + AttributeReference trên block ref (`SetAttributes` xóa cũ thêm mới mỗi lần vẽ); `Fingerprints.Stamp` kind `wall`. Block dùng
  chung (COPY / khung nhìn chép) → block mới (`FreeName` thêm hậu tố nếu trùng tên block còn dùng); block cũ hết người dùng → xóa
  (`PurgeUnused`, `PurgeOrphans`). Vân tay ghi handle khác (COPY của AutoCAD) → `WallObjects.MakeCopy` (mã tường + mã cửa mới).
- Đồng bộ trong phiên: `WallCommands.Sync.cs` bước 1b (thuộc tính, bản sao) + mọi tường dời trong phạm vi được vẽ lại; `OpeningRefScanner.
  WallState / WallAttributeChanges`.
- `Services/WallPartnerApplier` (đăng ký ở `WallsModule`).

## I7d — bảng thống kê là AutoCAD Table (ADR-0011, đã viết code 26/10, chờ build)

- `WallScheduleRenderer` vẽ bảng tường / cửa qua `ToolTables` (Create / Render, bỏ qua bảng có ô sửa tay chưa quét); `WallTableSource` (đăng ký
  `ToolTables.Register` ở `WallsModule`) — mọi ô số liệu → ghi chú. Spec interop "Ghi chú I7d".

## I8a — cửa block động (ADR-0011, đã viết code 26/10, chờ build)

- `OpeningStyle.Dynamic` (`DoorBlockMap`) bật → `WallRenderer.RenderDynamicDoor`: cửa = CHÍNH block động ở cấp ngoài cùng (đặt rộng / góc, lật = 0,
  thuộc tính ánh xạ) thay cho `TPA_CUA_…`. Đọc lại qua `OpeningSync.Apply` (Core `DynamicDoors.ToAnchorChanges`). `WallGripOverrule` bỏ grip tool trên
  block động (giữ grip động). `OpeningRefScanner.RelevantChanges` gồm trường `dyn:`.
- `Commands/WallCommands.DynamicDoors.cs` (`AttachDynamicBlock`, nút "Gắn block động…" trong Thư viện cửa), `DoorBlocks.ExportDefinition` (giữ block động
  khi lưu thư viện; `Ensure` chép định nghĩa bằng `WblockCloneObjects`). Hướng dẫn người dùng `docs/user-guide/block-dong-cua.md`.

## I8b — nhận nuôi (ADR-0011, đã viết code 26/10, chờ build)

- `Services/WallAdopters.cs`: `DoorAdopter` (block cửa thư viện / `TPA_CUA_…` chưa có dữ liệu → lỗ mở trên tường gần nhất, Core `DoorAdoption`),
  `WallLineAdopter` (nét thẳng trên layer tim tường → tường theo kiểu đang chọn). Đăng ký `Adopters.Register` ở `WallsModule`. Spec interop "Ghi chú I8b".

## I8c — giữ tham số động ngoài ánh xạ của cửa (đã viết code 26/10, chờ build)

- `WallRenderer.EraseOpenings` nhớ tham số động của block cửa động (`_keptDynamic`, theo mã lỗ mở); `RenderDynamicDoor` đặt lại các tham số NGOÀI bảng
  ánh xạ trước khi đặt rộng / góc / lật.

## G2b — tường gắn lưới (đã viết code 26/10, chờ build)

- `TPA_WALL_ASSIGN` (Áp tường lên lưới): đoạn trùng một nhịp lưới → `Wall.Host` = trục + nút–nút + lệch (`GridHosts.Match`); nét tim tự vẽ → không gắn.
  Chưa ai đọc `host` (G6). I9: chọn block trục `TPA_TRUC_…` → chỉ trục đó (`GridAxisReader.AnchorOf`), nhịp của cả lưới.

## G5a — tường cong (đã code 27/10, chờ build)

- Dữ liệu: `WallVertex.Bulge` (cung thật). Core `Walls/WallPath` chia dây cung cho mọi hình học (`Wall.Points`); khối lượng / tag / giới hạn cửa / mặt đứng
  gộp dây cung theo cung. Spec grid-v2 "Ghi chú G5a".
- `TPA_WALL_FROMCURVE`: `TryGetVertices` đọc line / polyline (bulge, pháp tuyến −Z đổi dấu) / ARC / CIRCLE → `WallTemplate.CreateWall(vertices, …)`.
- `TPA_WALL_ASSIGN`: nét tim + trục lưới thành `Curve2` (`CurvesOf`), tách `AxisSplitter.SplitCurves`, mỗi khúc `WallPath.FromCurve`; trùng tường có sẵn so
  `WallPath.Curves(tường, CenterOffset)`; nhịp cung gắn lưới (`GridHosts.Match` + điểm giữa).
- G5b: `TPA_WALL_DRAW` từ khóa Cung / Qua / Thẳng (đường vẽ giữ `WallVertex` + bulge, `NextBulge` = tiếp tuyến hoặc qua điểm, xem trước theo con trỏ bằng
  PointMonitor); grip giữa cung (`WallGripOverrule.ArcGrip` = −1000 − đoạn → `WallGripRules.MoveArcMid`); `WallRenderer.AddPolyline` vẽ bằng cung thật
  (`EntityFactory.CreateArcPolyline`). Chưa: dim tạm tường cong (`TempDimRules.TryAxis` bỏ qua tường có cung).

## G6 — tường đi theo lưới (đã code 27/10, chờ build)

- `Commands/WallCommands.GridFollow.cs`: `CountGridFollow` / `ApplyGridFollow` (Core `GridFollow.Wall` → `WallRenderer.Update` + `AutoJoin`) + `WallGridFollower`
  (đăng ký `GridFollowers` ở `WallsModule`). Module Công trình gọi khi lưu lưới chung. Spec grid-v2 "Ghi chú G6".

## Tách tường (đã code 27/10, chờ build)

- `Commands/WallCommands.Split.cs` (`TPA_WALL_SPLIT`): tường đang sửa / lựa chọn sẵn / hỏi chọn → 2 điểm / 1 điểm + Enter / từ khóa Cạnh → Core `WallSplit`
  (`AtPoints`, `Edge`). Đoạn giữ mã cũ `Update` lên block cũ TRƯỚC (mang `OpeningRefs` cũ để xóa hết block cửa cũ), đoạn mới `Create` cùng không gian; `AutoJoin`;
  đoạn tách ra `SetImpliedSelection` + `Session.BeginEdit` + `Panel.ShowEdit`. Nút ✂ trên mini panel (`WallQuickViewModel.SplitRequested` → host gửi lệnh) và tab Tường.
  Spec `docs/specs/walls/wall-split.md`.
- Xem trước khi tách: `ShowSplitPreview` (PointMonitor + `TransientPreview`, `AddWallOutline` vẽ hai mép + hai đầu một tường chưa trim).
- `Commands/WallCommands.Corner.cs`: `TPA_WALL_MERGE` (Core `WallMerge`; tường thứ nhất `Update`, tường thứ hai `Erase` — `ApplyMerged`) và `TPA_WALL_FILLET`
  (Core `WallCorner.Fillet / Chamfer` đo ở mặt trong; từ 28/10 theo nhịp FILLET — xem dòng 28/10 cuối file; chế độ
  + kích thước nhớ trong phiên). Nút ⧉ Gộp / ◠ Bo / vát góc trên mini panel + tab Tường.

## Thao tác vẽ nhanh (27/10, spec `docs/specs/ui/shortcuts.md`, ADR-0013)

- Phím trong lệnh: `Services/KeyHook` (`ForWall`: Tab đường vẽ, F lật; `ForDoor`: F lật, V vào / ra, G hút giữa, Tab gõ khoảng cách, T thông số; mũi tên
  vẫn dùng) — mã phím từ `TPArch.Cad.AutoCAD.Shortcuts.ToolShortcuts` (bảng ⌨ Phím tắt). KHÔNG chặn Space / Enter (= xong). `JigKeyHook` đã bỏ.
- Vẽ tường: hình tạm nét đứt cam vẽ trong PointMonitor (`DrawTentative`, `TentativeOutline`, Core `Dashes`), chạy theo con trỏ ngay đoạn đầu; đổi thông số
  → `CursorNudge` vẽ lại ngay.
- Đặt cửa: Tab → `_Distance` → `TypedSpot` mở `DimInputBox.Ask` đè lên dim tạm phía nách gần (`OpeningPlacementJig.DimLabel`); bước kéo làm tròn theo
  nách GẦN (`OpeningPlacementSolver`). Cửa tạm màu cam.
- Tab Tường / Cửa: `Tpa.Button.Primary` (Vẽ tường / Đặt cửa), icon sửa, kiểu tường có `Views/WallTypeSwatch` (cả mini panel), dòng phím
  `ShopWallViewModel.DrawKeys / DoorKeys` (module gán, đổi theo `ToolShortcuts.Changed`).
- 28/10: Tab khi đặt cửa → `OpeningPlacementJig.Freeze` (hình cửa + dim đứng yên bằng `TransientPreview`, dim đang gõ cam) trong lúc `DimInputBox.Ask`; vẽ jig và
  hình đứng yên dùng chung `Sketch(ISketch)`. `WallTypeSwatch` vẽ hatch đúng mẫu của vật liệu (`WallTypeItem.Pattern`, `HatchPreviewCache.Find` + Core
  `HatchPreviewGeometry`), vữa ngoài / trong, lớp vữa tối thiểu 2 px; danh sách: mã (co giãn, cắt "…") → hình → bề dày.
- 28/10: vữa bọc từng đầu tường bật / tắt — `Wall.NoStartCoat / NoEndCoat`, `WallLayout.CoatAt`, mini panel hàng "Vữa đầu" (`WallQuickViewModel.LoadEndCoat`,
  patch `EndCoatLow / EndCoatHigh` → Core `WallEnds` theo hướng màn hình). Grip dời tường: `WallGripRules.MoveGripPoint` (giữa tim, tránh cửa).
- 28/10: vữa bọc má cửa — Core `WallLayout.JambCoat`, `WallGeometry` (lõi + hatch cắt lùi, `AddJambCoat` vào `FinishCaps`); tắt `WallOpening.NoJambCoat` qua mini panel
  cửa ("Vữa má cửa", `DoorQuickPatch.JambCoat`, `DoorQuickPanelHost.ShowEdit(opening, wall)` — chỉ hiện khi tường có trát).
- 28/10: tab Cửa theo bố cục tab Tường — `Views/DoorTypeSwatch` (ký hiệu cửa thu nhỏ bằng `OpeningSymbolGeometry`, cung chia 16 đoạn), `DoorTypeItem.Template / Symbol / Size`;
  mini panel cửa hàng icon (Flip / Swing / Move | Delete). Icon `Tpa.Icon.Move / Swing / Library / Replace` (Dark.xaml).
- 28/10: giữ mini panel cửa sau mỗi thao tác — block cửa vẽ lại có mã mới → `ReselectDoor` / `ReselectDoorAnywhere` (Openings.cs) sau `TPA_OPENING_QUICKEDIT`, grip
  (`GripApply`), Dời từ panel (`TPA_OPENING_EDIT`, thêm cờ Redraw). `TPA_OPENING_QUICKEDIT` tự `UpdateSchedules` (watcher bỏ qua lệnh này); `TPA_WALL_SCHEDULE_UPDATE` có
  `UsePickSet | Redraw`.
- 28/10: bo góc đặc (lệnh riêng — đã bỏ ở lần 4, xem cuối file) — `Commands/WallCommands.CornerFill.cs` (`TPA_WALL_CORNERFILL`: bấm góc trong ở đầu thân phụ, xem trước PointMonitor, Bánkính / Vát / Bo / Xóa) → `Wall.CornerFills`
  (Core `CornerFill`, `WallLayout.FillShape`, `WallGeometry` mép bo + hatch, `WallJoiner.AddFillGap` hở mặt tường kia). Nút icon `Tpa.Icon.CornerFill` (tab + mini panel), gõ tắt BD.
- 28/10: `TPA_WALL_FILLET` theo nhịp FILLET của AutoCAD (AGENTS.md mục 21, gõ tắt F1): `WallNear` + `AddAxis` (tim tường sáng cam nét đứt khi rê), chọn tường 1 → 2 (xem trước
  `WallFillet.Apply`) → gõ bán kính; Core `WallFillet` (kéo / cắt tới giao đường vẽ, giữ phần chứa chỗ bấm; R0 = hai tường gặp nhau; R &gt; 0 = gộp + `WallCorner`). Bỏ `FindCorner`.
- 28/10 (lần 3): mỗi lệnh theo nhịp AutoCAD tách riêng + thiết lập NHỚ RIÊNG (`TPArch.Cad.AutoCAD.Shortcuts.ToolCommandMemory`, khóa ở Core `CommandMemory`): F1 bán kính
  mặc định 0 (R đổi, không hỏi sau khi chọn), `TPA_WALL_CHAMFER` CHA1 (D). `Commands/WallCommands.CadEdits.cs`: `TPA_WALL_TRIMCAD` TR1 (khác `TPA_WALL_TRIM` = trim giao),
  `_EXTEND` EX1, `_OFFSET` O1, `_COPY` CO1, `_ARRAY` AR1 — Core `WallEdits`; `ApplyEdit` (Updated → `Update` mang `OpeningRefs` cũ, Added → `Create` cùng không gian).
  Từ khóa một chữ qua `AddKey` (tên hiện "Tên (chữ)", AutoCAD tự ghép `[…/…]` — lần 5). Chú thích nút "Tên · gõ tắt": `Services/WallCommandTips` → `Tips` của `ShopWallViewModel` /
  `WallQuickViewModel` (XAML `Tips[TPA_…]`).
- 28/10 (lần 4): `TPA_WALL_SPLIT` theo BREAK (BR1: chọn tường bằng điểm bấm = điểm cắt 1, F chọn lại, X xóa đoạn giữa nhớ `CommandMemory.BreakErase`, C cả cạnh);
  `TPA_WALL_MERGE` theo JOIN (J1: `JoinTargets` + Core `WallMerge.MergeAll`). `TPA_WALL_CORNERFILL` đã BỎ — bo góc đặc = phím T của F1 / CHA1 (`ApplySolidCorner`,
  `MeetWalls`, Core `WallFillet.LocateFill / Fill`); xây rỗng ở mini panel hàng "Bo đặc" (`WallQuickViewModel.LoadFill`, patch `FillHollow / FillShell` → `CornerFill.Hollow
  / Shell`). Góc đã bo / vát: Core `WallFillet.Sharpen` bỏ đoạn giữa rồi bo / vát lại.
- 29/10: `TPA_WALL_EXPLODE` (X1, như EXPLODE) trong `Commands/WallCommands.CadEdits.cs` — `TargetWalls` → Core `WallSplit.Explode` mỗi tường; đoạn giữ mã `Update` (mang
  `OpeningRefs` cũ), đoạn khác `Create` cùng không gian; `AutoJoin`. Icon `Tpa.Icon.Explode` tab + mini panel.
- 29/10: vẽ tường — phím F = đổi đường vẽ (`ToolActions.Cycle`, bộ phím v6), Tab = gõ số trên dim tạm (`ToolActions.Distance`): `WallCommands.Draw` vẽ dim của đoạn đang vẽ
  trong PointMonitor (`DrawDims` → Core `WallDrawDims.Compute`, `TempDimDisplay.Draw(ViewportDraw…)`), Tab gửi từ khóa ẩn `TempDim` → `TypeOnDim` (hình tạm + dim đứng yên,
  `DimInputBox.Ask` → `WallDrawDims.ShiftStart`; không có dim dài — Dynamic Input của AutoCAD lo). Số dim tạm là MText căn giữa, màu đặt trên entity. `CursorNudge` để con trỏ đứng ở chỗ mới + gộp lần gọi sát nhau (sửa hình tạm
  không vẽ lại). Spec temp-dims.md "Khi vẽ tường".
- 29/10 (ảnh 3 lỗi): dim tạm tường gấp khúc / kín theo từng đoạn (Core `TempDimRules.WallDims` → `TempDim.Segment`; `MoveByDim` → `MoveWall(…, segment)`), hai dim của
  một đoạn cùng một đường; `Rejoin` báo tường lỗi không nối được + số tường tắt trim giao (`WallJoinResult.Invalid / Off`).
- 02/11: thiết lập nhớ trên máy (AGENTS.md mục 22, `TPArch.UI.State.ToolState`): `WallDrawState` (walls.draw.*), `WallsRuntime.AutoJoin / SnapStep`, `WallTypeStore` /
  `DoorTypeStore.CurrentId` (walls.type / doors.type), `WallEditSession.LastOpening` (doors.last, `SavedOpening`), `ShopWallViewModel.Placement` (doors.placement).
- 02/11 (Triển khai phòng TK1): `Commands/WallCommands.Around.cs` `TPA_WALL_AROUND` — polyline kín mặt trong phòng → tường kín kiểu đang chọn phía ngoài (CCW → Left,
  CW → Right, Core `RoomGeometry.Validate / Densify`), `AutoJoin`.
- 02/11 (Triển khai phòng TK3): `Commands/WallCommands.RoomDeploy.cs` — `WallBuilderService` = `IWallBuilder` (đăng ký ở `WallsModule`): `BuildAround` (cùng quy tắc
  `TPA_WALL_AROUND`, kiểu tường chọn trên bảng), `EditOpening` (rộng → `OpeningSync.ResizedCenter` giữ nách gần, cao, bậu), danh sách kiểu tường; mỗi lần gọi `Render` + `AutoJoin`.
- 07/11: tường DỪNG Ở MẶT CỘT — `WallRenderer.Compute(wall, spaceId)` gọi Core `WallColumnCut.Apply` với cột cùng tầng (`WallCutters.Columns`); `Services/WallColumnRefresher`
  (đăng ký `WallCutters`) vẽ lại tường chạm cột khi module Cấu kiện đặt / dời / xóa cột. Spec components/columns.md.
  04/12: tường còn mã tầng tạm `legacy-level-…` (vẽ trước khi có khung tầng) vẫn bị cột mã tầng thật cắt (`WallColumnCut.SameLevel`) — tường đã vẽ cần ⟳ (TPA_WALL_REGEN).

## Tường nét rời W4 / W4b (ADR-0021, đã code 11/11 — spec walls/wall-loose.md "Ghi chú W4", "Ghi chú W4b")

- W4: `Services/WallRegionScanner` + `WallCommands.Sync.cs` `SyncRegions` (bước 0 của TPA_OPENING_SYNC): vùng gộp bị grip / STRETCH / MOVE / ROTATE → Core `WallRegionApply` +
  `WallRegionBatch.Decide`; không hiểu → `WallRenderer.Keep` (giữ hình). ERASE / COPY vùng → `TouchLevel`.
- W4b: `Services/WallRegionPartner.cs` — `WallRegionPartnerSource` (`IPartnerChangeSource`: dòng tường có `Payload` = `WallRegionPatch`, dòng `BimKinds.WallRegion`),
  `WallRegionPartnerApplier`; `WallPartnerApplier.ApplyRegionPatch` (Merge → vẽ lại → `WallCommands.JoinChanges` tự trim cùng không gian).
- Vẽ lại vùng (01/12 lượt 2, ADR-0021 bổ sung 2): `RebuildRegions` GIỮ vùng cũ trùng dữ liệu + hình + layer + hatch (`TryKeep`), chỉ xóa / vẽ vùng đổi; vùng mới
  `SendBack` xuống dưới cùng (hatch → trát → biên). Đừng thêm MoveToBottom lẻ từng hatch.
- Nét thấy chuẩn hóa (01/12): `Services/SeenLines` (XData `TPA_NET_THAY` = loại), `SeenPanelHost` (mini panel Loại nét, `TPA_SEEN_EDIT`), lệnh `TPA_XREF_SEEN`
  (`WallCommands.FromPartnerSeen`); `WallSelection.IsToolEntity` coi nét thấy là của tool. Watcher: chọn toàn nét thấy → panel.
- Vẽ tường nhớ "Vữa đầu" (`WallDrawState.StartCoat / EndCoat`, khóa `walls.draw.startCoat / endCoat`) — sửa vữa đầu một tường cũng ghi vào đây (`RememberEnds`).
  Nút Kiểu trên mini panel tường / cửa → `PendingSelect` = kiểu đang chọn (bảng mở đúng kiểu).
- Nét tim LUÔN ẩn (02/12, ADR-0021 bổ sung 02/12): `WriteCarrier` đặt `Visible = false` (bật layer cũng không hiện); `RebuildRegions` ẩn nét tim cũ của tầng.
  Chuẩn hóa xref lưới 1 mm: `XrefDoors.GridOrigin` / `RoundToGrid` (bước Cửa), nét mặt tường qua ô cửa → nét thấy (`XrefDoors.OnFace`).
- Nét tim ẩn (01/12, ADR-0021 bổ sung): carrier trên layer `LayerIds.WallCenter` (`A_Wall_Center`, `WallRenderer.CenterLayer` — tạo lần đầu thì tắt + chuyển nét tim
  cũ khỏi A_Grid). Chọn tường → `WallAxisGlow` (tim nét đứt cam, hình tạm; xóa khi bỏ chọn / bắt đầu lệnh). Bấm MỘT vùng + ERASE → `WallSelectionWatcher` nhớ tường lúc
  ERASE bắt đầu (`TakePendingErase`) → đầu `Sync` xóa nét tim đó (so Database bằng `UnmanagedObject` — ReferenceEquals trên wrapper AutoCAD KHÔNG tin được).
- Tường vùng tự do (`Wall.IsFree`, Core `WallFree`): renderer vẽ như tường thường (WallGeometry nhánh riêng); không phải ứng viên đặt cửa (`WallCandidate.Collect` bỏ qua);
  lệnh theo đường vẽ báo `WallFree.NotEditable`.
- W5a: sửa đỉnh nét tim (grip / PEDIT) → `OpeningRefScanner.AxisEdit` (Cad `WallEntities.VertexEdit`, Core `WallAxisEdits`), bước 0b của TPA_OPENING_SYNC; dòng nét tim ở
  `WallRegionPartnerSource`. W5b: lớp trát = vùng kín không hatch — `WallRenderer.RebuildRegions` vẽ `WallRegions.BuildFinishes` (Core `PolygonBoolean`) trước lõi; đọc lại
  `WallRegionApply.ApplyFinish`; đồng bộ / quét đối tác hai lượt (lõi rồi trát).

## B6c2 — tỷ lệ tầng (17/11, spec room-deploy "Ghi chú B6c2")

- Chú thích theo tỷ lệ (hatch, chữ, nét đứt) vẽ theo tầng CỦA ĐỐI TƯỢNG: `new LevelAnnotationScale(tr, db)` trong bộ vẽ → `.Scale(settings, levelId)` / `.Settings(settings, levelId)`.
  KHÔNG dùng `settings.DrawingScale` / `SettingsRules.TextHeight(settings)` cho đối tượng thuộc tầng (bảng thống kê không thuộc tầng thì vẫn được). Hình tạm lúc vẽ mới
  = tầng đang vẽ. Bộ "theo tỷ lệ tầng" của module (`ILevelScaleFollower`) đăng ký ở Initialize.
- Tường: `WallLevelScaleFollower` (dựng lại vùng gộp tầng; vùng sửa chưa đồng bộ giữ), dim tạm `TempDimDisplay.DefaultTextHeight(levelId)` (null = tầng đang vẽ).

- Dim tạm dùng chung (29/11): `Services/TempDimEditorService` = `ITempDimEditor` (Abstractions) cho module khác (nét trần mặt bằng triển khai) — `TempDimDisplay.ShowExternal` / `External` (gõ số gọi hàm của module đó), panel tường / cửa ẩn gọi `ClearOwn` (không xóa dim của module khác).
- Mẫu cửa 3 mặt (30/11, spec `docs/specs/walls/door-views.md`): `OpeningStyle.Samples` / `DepthPlacement`; ký hiệu mặt bằng theo mẫu ở Core `OpeningSymbolGeometry` (`AddSample`); mini panel cửa hàng Mẫu cửa + Trong tường → `DoorSampleRequest` → lệnh `TPA_OPENING_SAMPLE` (`Commands/WallCommands.DoorSample.cs`: theo kiểu → kiểu + mọi cửa cùng kiểu; thông số riêng → chỉ cửa đó). Hỏi mẫu: Cad `DoorSamplePicker`.
- Thư viện mẫu cửa (30/11): `Services/DoorLibraryService` = `IDoorLibraryService` (đăng ký ở `WallsModule`, dùng `WallsRuntime.Library`) — mini panel cửa nền đối tác (module Công trình) dùng chung; panel cửa tool vẽ: Lưu ngay ở host (file), chọn mẫu → `DoorSampleRequest.LibraryModelId` → `TPA_OPENING_SAMPLE`; xoay / lật → `DoorSampleRequest.Transform`.
- DV4 (30/11): `Services/OpeningSampleWriter` (đăng ký `DoorSampleWriters` ở `WallsModule`) — module Công trình đọc lại block cửa sửa BEDIT, ghi mẫu cho cửa tool vẽ theo mã cửa (cùng luật `TPA_OPENING_SAMPLE`).
- Kéo cửa từ ô mẫu (14/12, spec door-views "Kéo cửa từ ô mẫu"): `Commands/WallCommands.DoorDrag.cs` `TPA_DOOR_DRAG` (`UsePickSet | Redraw` — giữ chọn cửa vừa đặt) + `Services/FreeDoorJig`;
  panel → `DoorQuickViewModel.DragRequested` → `WallsRuntime.PendingDoorDrag`. Cửa mặt đứng / mặt cắt = `FreeDoor.View` "md" / "mc" (block mẫu của Project qua Cad `DoorViewBlocks`,
  `WallRenderer.FreeDoorBlock`), KHÔNG đếm (lọc `FreeDoors.IsPlan`). Block ký hiệu mặt bằng mang `DoorBlockInfo.Frame` → BEDIT đọc lại; `OpeningSampleWriter` nhận block vừa sửa
  để tìm cửa nguồn thay khi cửa nguồn đã xóa.
  Kéo từ mọi nơi (14/12, lượt sau): cửa trong block người dùng → `Services/NestedDoors` (`At` dò bấm trong block, `Find` theo mã cửa, `WorldAngle` góc theo chuỗi bản chèn) +
  `WallSelectionWatcher.SelectedNestedDoor` + `WallEditSession.OpeningPin` (panel giữ khi vùng chọn = block đó; `SelectDoor` chọn lại block, không chọn cửa trong block); Dời tắt.
  Hình triển khai / panel cửa xref gọi qua Cad `DoorDrags` (`ShowPanel` → `NestedDoors.ShowById`; `RequestXref` / `TakeXref` → `XrefDragSource`, kéo kiểu xref vào file tổng
  bằng Core `XrefDoorLinks.Resolve`). File tổng → xref: `DoorTypeStore.Write` → `Services/XrefTypeLinks.Record` ghi chờ "cả kiểu" + thông báo nút "Cập nhật xref"
  (`linkXref: false` khi chính kiểu được lấy từ xref).
- Bảng Mã cửa (14/12, spec `docs/specs/walls/door-codes.md`): `TPA_DOORTYPES` = nút "Mã cửa" tab Vẽ (ngoại lệ mục 32 — người dùng yêu cầu) + ⚙ panel cửa. Đếm: `Services/DoorCodeCensus`
  (tường `WallSelection.All` + `NestedDoors.BlockWalls`, cửa tự do mặt bằng, xref `XrefModels.ReadShared`; Model / layout / block nhóm tầng = File, block thường × số bản chèn kể cả
  `*U` của block động) → Core `DoorCodeRules.Tally` (khớp TypeId rồi mã). VM `DoorTypesDialogViewModel` (Removals mã → mã đích / "" xóa, Dọn, lỗi ô Mã / cỡ theo FieldError);
  Lưu = `WallCommands.SaveDoorCodes` (internal — DLL thử gọi thẳng): `DoorCodeRules.Resolve` chuỗi chuyển → `ApplyRemovals` (đổi mã giữ khoảng nách / xóa ô cửa; cửa tự do + hình md / mc)
  → `ApplyTypeChanges` + `UpdateFreeDoors` → bảng thống kê → dọn block `…_CUA_…` không bản chèn (`db.Purge`). Một lệnh = một bước UNDO.
- Chuẩn hóa xref X2 (01/12): `Commands/WallCommands.FromPartnerLines.cs` `TPA_XREF_WALLS` — nét + hatch mẫu → Core `WallTrace` → tường tim, kiểu `WallTypeRules.ForThickness`; xóa nét gốc đã thành tường (`WallTrace.Covered`), giữ phần vùng tự do.
- Chuẩn hóa xref X3 (01/12): `Commands/WallCommands.FromPartnerDoors.cs` `TPA_XREF_DOORS` — block cửa mẫu (block động → tên gốc; bấm trúng tường → block nhỏ nhất bao chỗ bấm) → Core `Project/XrefDoors` (Locate / BridgeGap / TypeFor) → ô cửa trên tường, kiểu theo sổ mẫu NOD `TPA_XREF_NORMALIZE.doors`, mẫu mặt bằng `DoorSamples.FromPlanFrame`; xóa block gốc.
  Lượt 4 (02/12): mẫu nằm trọn trong tường mà cách mặt → dời sát mặt + `placement` (sát phía mở / giữa / phía kia) ghi vào kiểu (`TypeFor(…, placement)`) để nút Trong tường dời được.
  `WallTrace`: vùng tự do theo hatch phải có nét bao (`LinedBoundary`), ô nét ≥ 90 % hatch, trừ dải tường khỏi vùng theo nét, vùng có lỗ cắt qua lỗ (`SplitHoles`). Phạm vi xóa rác trước:
  lệnh `TPA_XREF_SCOPE` ở module Công trình.
- SỬA TỰ DO (02/12, spec wall-loose "Sửa tự do"): `WallCommands.Sync.cs` — vùng không đọc theo cạnh → Core `WallRegionFree.Convert`; `SyncTouched` = chép / xóa vùng (điểm bấm của lệnh xóa:
  `WallSelectionWatcher.TakeErase`, chỉ ERASE / CUTCLIP / CUTBASE mới được xóa tường); `Rehost` / `Orphan` / `Stand` = cửa rời tường (24/12: giữ dữ liệu cửa qua Core `StandingDoors.Loosen`,
  không gắn được tường nào → cửa đứng riêng có dấu, KHÔNG thành block thường — spec door-free-place phần 4). Renderer: `HandEdited` (không vẽ đè nét người dùng sửa; `OverwriteEdits` để bỏ),
  `TakeOpenings` + `KeepDoor` (không vẽ lại cửa không đổi, giữ block động); `WallRenderer.Doors.cs` = một cửa một block: không tự `Erase` block cửa trong lệnh vẽ tường, gọi `Spare` để tường khác nhận lại. Nét trát một nét liền (`WallRegions.FinishLines`, `WallRegionLoop.Open`).
- Tách, cắt hở, xóa rồi OOPS (26/12, spec wall-loose "Dùng lại nét đang có"): `RebuildRegions` sửa NGAY TRÊN polyline / hatch đang có (Core `WallRegionReuse`: `Fit`, `Align` giữ số thứ tự đỉnh để dim bám góc không
  nhảy) — không xóa rồi vẽ mới, thuộc tính người dùng đặt còn nguyên. EXPLODE / BLOCK / REGION… → `WallCommands.Release.cs` (`Release`, `Disown`: gỡ dấu, tool thôi quản). Cửa bị tách → Core `WallSplit.Open` (ô trống
  ở lại). `WallEraseLog` (sổ trong phiên) → OOPS lấy lại đúng nét tim, cửa, hatch cũ. Nét vùng hở / thiếu lỗ → `RegionState.Loose` + `FillOpened`.
- Biết người dùng đang chỉ tường NÀO trên một nét chung (26/12, spec wall-loose "Chọn tường"): lệnh có tường chọn sẵn → `WallSelectionWatcher.Selected`, hỏi thêm → `WallSelection.Prompt`. Đừng tự đọc
  `SelectImplied()` / `GetSelection` rồi đoán theo con trỏ. Chỗ bấm, khung quét nằm trong `WallPickLog` (Core, một sổ mỗi bản vẽ); sự kiện `SelectionAdded` cờ 1024 = chuột mới rê qua, phải bỏ qua (`IsHover`).
  AutoCAD thôi kể chỗ bấm (`NonGraphical`: Select Similar, QSELECT, `SetImpliedSelection`) hoặc bấm trúng một nhóm GROUP → cả nét (`Forget`). Tool tự chọn lại NÉT BIÊN thì phải `Hold` trước, không thì "2 tường" thành cả nhà.
  Hatch bị xóa: `WallEraseSelection.MeansWall` (bấm trúng = chỉ vào tường; chọn bằng cách khác = riêng hatch).
- Kéo bằng STRETCH: vùng đọc qua Core `WallRegionStretch` (đỉnh nào dời, dời bao nhiêu → tường nào dài ra / dày lên / cửa nào đi theo) TRƯỚC khi coi là tường tự do.
- Mọi chỗ ghi / bỏ tường phải qua `WallRenderer` (`Update`, `Remove`): ở đó ghi `Faces` cho phòng cạnh tường tính lại diện tích.
- **Lệnh mới có vẽ thêm / xóa / đổi hình tường** (26/12, spec wall-loose "Vách chung"): gọi `WallCommands.Shared.cs` `DrawNew` (vẽ thêm) hoặc chụp `Snapshot` TRƯỚC khi sửa rồi `Settle(…, before)`; đừng gọi thẳng
  `renderer.Create`. Ở đó bỏ đoạn trùng (Core `WallDuplicates`), trả vách cho phòng bên (Core `WallShares`, dữ liệu `Wall.Shared`), tính chỗ nối trước (`JoinFirst`) rồi mới vẽ MỘT lần. Vẽ hai lần thì lượt sau không
  còn biết nét nào người dùng vừa kéo. Chép tường có sẵn: `Detached`. Tắt trim giao (`WallsRuntime.AutoJoin`) → `WallShape.KeepApart`: mỗi tường một vùng riêng.
- Nét sửa tay giữ khi vẽ lại: `WallRenderer.Regions.cs` `Read` / `HandWork` (Core `WallHandEdits`); nét trát kéo tay cùng lõi: `Dragged`. Nét trát tách riêng: `WallCommands.Release.cs` `Unplaster`.
  Cửa rời tường vì hình bị kéo: `WallRegionApplyResult.Loosened` → `Stand(…, stay: true)`.
- Lời nhắc hút layer của các bước chuẩn hóa: từ khóa đặt lại = `X Xóa layer` (07/12 — chữ L ở lời nhắc chọn đối tượng là "Last" của AutoCAD, từ khóa tool không tới). Các bước
  này chạy được trong block đối tác đang mở tại chỗ (V7c — module Công trình `TPA_BLOCK_OPEN`): tường / cửa / nét thấy vừa vẽ về block khi ✓ Xong.
- Chuẩn hóa mở rộng V7 (07/12, spec `docs/specs/project/normalize.md`): `TPA_XREF_WALLS / _SEEN / _DOORS` = hút layer (Core `NormalizeLayers`, khóa `xref.*.layers`) → `NormalizeScope.Ask` → chỉ
  đối tượng trong vùng quét. Bước Cửa V7b (`WallCommands.FromPartnerDoors`): ứng viên = bản chèn block + cụm nét rời (Core `XrefDoorClusters`), `PlanDoors` (dò ô, không ghi — gọi
  lại lúc vẽ cho đúng tập cửa được nhận), nhóm Core `XrefDoorGroups`, duyệt `ReviewDoorGroups` (GetPoint: bấm cửa / bấm chỗ trống rồi quét) + mini panel `Services/DoorGroupPanelHost`
  (sống trong một lần chạy lệnh; hàm đổi nhóm chạy từ sự kiện WPF lúc lệnh đứng ở lời nhắc → CHỈ đổi dữ liệu + hình tạm, bọc try / catch; nút Nhận gửi từ khóa `_Accept` qua
  `KeyHook.SendKeyword`). Kiểu cửa của nhóm: `XrefDoorGroups.Resolve` (không gọi `XrefDoors.TypeFor` ở bước này nữa).

## Hốc bám mặt hoàn thiện (19/12, spec `docs/specs/walls/niche.md` "lượt 7")

- Tường TP-Arch có trát: hốc rê theo Core `NicheRules.FinishedFaces` (`NicheJig.Collect`), gắn theo `FaceOffset` (mặt vữa), xuyên theo `FinishedThickness`. Hốc cũ miệng ở mặt lõi →
  `WallNicheHost.Realigned` → `WallRenderer.RealignNiches` → `NicheWriter.Realign` (ghi lại polyline + dữ liệu + dấu, một lần; thay trong danh sách đã đọc).

## Phần dùng chung đã chuyển ra ngoài module (23/12, để Đặt đồ nội thất dùng lại)

- `DimInputBox` → `TPArch.UI.QuickPanel` (module gán `ShowModal` lúc nạp); `RawLines` / `RawLineSource` → `TPArch.Cad.AutoCAD.Walls`; đổi điểm bản vẽ → màn hình → `TPArch.Cad.AutoCAD.Placement.ScreenPoints`; nơi vẽ hình
  tạm + dim tạm của jig → `Placement/JigSketch.cs` (`IJigSketch`, `WorldJigSketch`, `FrozenJigSketch`, `JigBlock`, `JigDims`). Jig mới dùng lại, đừng chép.

## Vẽ theo hình đang chọn (24/12, spec `docs/specs/ui/draw-any-view.md`)

- `TPA_WALL_DRAW` là vòng lặp theo `DrawViewState`: mặt cắt / mặt đứng → `ISectionDrawer.Draw(SolidKinds.Wall)` (module Cấu kiện vẽ), mặt bằng → như cũ; từ khóa M / C / D đổi hình ngay trong lệnh.
- `Services/WallTypeCatalog` cho module Cấu kiện mượn bộ kiểu tường (kiểu đang chọn, đổi kiểu, mở bảng kiểu). `TypeStrips` = ô hình kiểu tường, mã cửa cho bảng nhỏ vẽ trên mặt cắt; tab không có hàng kiểu (người dùng 28/12).
- Đặt cửa, Hốc tường cũng vậy (25/12): `WallCommands.ByView(loại, vẽ mặt bằng)` bọc cả ba lệnh. `Services/OpeningCatalog` (`IOpeningCatalog`, `TPArch.UI.Shell`) cho module Cấu kiện mượn mã cửa, ô hình, bộ số
  hốc (`NicheTemplate`) — mặt bằng và mặt cắt dùng chung kiểu đang chọn, chung danh sách hay dùng.
