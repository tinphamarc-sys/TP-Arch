# Module Cấu kiện (TPArch.Module.Components) — tab Cấu kiện (ADR-0007, R3)

Cột, dầm, sàn, lanh tô có KIỂU tên (như Revit). Spec `docs/specs/components/columns.md` (R3a), `beams.md` (R3b), `slabs.md` (R3c), `lintels.md` (R3d). Order = 12.

## Trạng thái

- R3a (build OK 20/10): kiểu cột `TPA_COLUMNTYPES`, cột `tpa.column`, lệnh TPA_COLUMN_PLACE / GRID / TYPES / QUICKEDIT,
  TPA_COMPONENT_REGEN (nút ⟳), mini panel cột, tab Cấu kiện.
- R3b (build OK 20/10): kiểu dầm `TPA_BEAMTYPES`, dầm `tpa.beam`, lệnh TPA_BEAM_DRAW / GRID / TYPES / QUICKEDIT, trim giao
  tự động, mini panel dầm; ⟳ vẽ lại cả dầm.
- R3c (build OK 20/10): kiểu sàn `TPA_SLABTYPES`, sàn `tpa.slab`, TPA_SLAB_PICK / TYPES / QUICKEDIT, mini panel sàn.
- Dầm tự thêm cho Triển khai phòng (24/11): `Services/BeamBuilderService` (= `IBeamBuilder`, đăng ký ở Initialize) — tầng chưa có dầm → dầm kiểu 200×400 trên nhịp trục qua phòng
  (Core `BeamRules.SpansInArea`), đọc trước rồi mới `OpenWorkingLevel` (chỉ khi có dầm để thêm); layout giấy / REFEDIT / tầng khác đang đóng block → `BeamBuilderResults.NotNow`.
- R3d (đã viết code, chờ build): lanh tô tính theo cửa (`TPA_LINTELS`, TPA_LINTEL_SETTINGS), bảng thống kê cấu kiện
  `tpa.componentschedule` (TPA_COMPONENT_SCHEDULE / _UPDATE).

## Cấu trúc

- Core `TPArch.Core.Components` (`Columns.cs`, test `tests/TPArch.Core.Tests/Components`): ColumnType / ColumnTypeSet / Column,
  ColumnShape ("rect" / "round"), ColumnRules (Defaults, NextCode, Validate, ApplyTo, ApplyLevel, Corners, khối lượng, GridNodes,
  Nearest, InWindow, Occupied), ColumnStorage, ColumnTypeStorage.
- `Services/ColumnRenderer`: BlockReference ĐẶT TẠI TÂM cột, xoay theo góc; block `*U` vẽ tiết diện ở toạ độ CỤC BỘ (+ hatch, layer
  `column`). `ColumnReader` lấy tâm + góc từ BlockReference → MOVE / ROTATE / COPY của AutoCAD dùng được.
- `Services/ColumnTypeStore`: bộ kiểu của bản vẽ (NOD), đọc lại khi đổi bản vẽ / UNDO / sau TPA_COLUMN_TYPES.
- `Services/ColumnJig`: rê cột, hút giao trục trong bán kính max(600, 1,5 × cạnh lớn), từ khóa Xoay / Truc.
- `Services/ColumnQuickPanelHost` + `ComponentSelectionWatcher` (file ColumnSelectionWatcher.cs): bấm chọn cột khi không có lệnh → mini panel; đổi ô = TPA_COLUMN_QUICKEDIT.
- Core `Beams.cs` (test `BeamTests.cs`): BeamType / Beam / BeamRules (Defaults, Corners, Edges, VisibleEdges + VisibleParts + TryClip
  = trim theo đa giác lồi, ClearLength, khối lượng, GridSpans "B/1-2", MarkBetween, Exists, ColumnOutline).
- `Services/BeamRenderer`: BlockReference TẠI ĐIỂM ĐẦU, xoay theo hướng dầm; block `*U` = cạnh nét đứt ĐÃ TRIM (toạ độ cục bộ).
  `RetrimAll(changed)` vẽ lại MỌI dầm với vật che = dầm khác + cột cùng tầng — gọi sau mọi thay đổi dầm / cột (cùng transaction).
  `BeamReader`, `BeamTypeStore`, `BeamJig`, `BeamQuickPanelHost` + `BeamQuickPatch`.
- Core `Slabs.cs` + `RegionFinder.cs` (test `SlabTests.cs`): SlabType / Slab / SlabRules; RegionFinder.Find = vùng kín nhỏ nhất quanh
  điểm từ tim tường + trục dầm. `Services/SlabRenderer` (BlockReference tại nhãn, biên + nhãn, `BoundaryLines` đọc tường từ envelope
  tpa.wall + BlockTransform), `SlabReader`, `SlabTypeStore`, `SlabQuickPanelHost` + `SlabQuickPatch`. Layer `LayerIds.Slab` (không bắt buộc).
- Core `Lintels.cs`, `ComponentSchedule.cs` (test `ComponentScheduleTests.cs`). `Services/ComponentScheduleRenderer` (Collect = số liệu
  Model, UpdateAll, Create, đọc / ghi thiết lập lanh tô), `ComponentScheduleWatcher` (sau lệnh TPA_WALL_* / TPA_OPENING_* / TPA_DOOR* →
  gửi TPA_COMPONENT_SCHEDULE_UPDATE nếu có bảng). `Run(..., updateSchedules = true)` vẽ lại bảng cuối mọi lệnh cấu kiện.
- Lệnh nằm trong lớp partial `Commands/ComponentCommands` (file ColumnCommands*.cs, BeamCommands.cs, SlabCommands.cs, ScheduleCommands.cs).
- `ComponentsRuntime`: Settings, Project, tầng đang vẽ (`CurrentLevel`), tầng theo id (`LevelById`).

## Quy tắc

- Tên lớp `Column` / `ColumnType` trùng `Autodesk.AutoCAD.DatabaseServices.Column` / `.ColumnType` → file nào có `using Autodesk.AutoCAD.DatabaseServices` thêm
  `using Column = TPArch.Core.Components.Column;` và `using ColumnType = TPArch.Core.Components.ColumnType;`.
- KHÔNG đổi tên / xóa file đã có trên máy người dùng (xóa cần quyền) — đổi tên lớp thì giữ tên file.
- Chỉ MỘT bảng nhỏ trên màn hình: `QuickPanelWindow.AnyShown` — bảng cột ẩn khi bảng tường / cửa hiện và ngược lại. Lựa chọn có tường
  TP-Arch → nhường bảng tường.
- Kiểu = tiết diện, hatch, bê tông. Vị trí, góc, tầng, cao là của từng cột. Cột chép tiết diện từ kiểu (vẫn vẽ được khi kiểu bị xóa).
- Cao "theo tầng" = cos tầng → cos sàn tầng trên (khung công trình); TPA_COMPONENT_REGEN cập nhật theo tầng đã lưu trên cột.
- Tab chỉ gửi lệnh (rule wpf-mvvm); ghi NOD chỉ trong lệnh.

## Sửa tự do bằng lệnh AutoCAD (26/12, spec columns / beams / slabs mục "Sửa tự do bằng lệnh AutoCAD")

- Nét trong khối nằm trên layer 0 + ByBlock, bản chèn mang layer + màu. Vẽ lại KHÔNG trả layer, màu, chữ người dùng đã đổi và không ghi gì khi không khác (`ComponentBlocks.UpToDate` → `Write`).
- Dầm, sàn: mỗi bản chèn một khối (`ToolBlocks.Own`). Dầm chỉ thay nét có dấu `BlockParts.App`. Sàn sửa ngay trên polyline biên + chữ nhãn đang có; biên trùng dữ liệu (`SlabReader.SameOutline`) thì để yên.
- MIRROR / SCALE: `ComponentBlocks.Straighten` chuyển phép đó vào nội dung khối. Dời, xoay bằng code: `ComponentBlocks.Carry` (`TransformBy`, thuộc tính đi theo) — đừng gán `Position`.
- `Services/ComponentGripOverrule`: tay nắm + STRETCH của cả ba (luật ở Core `ComponentStretch`). Lúc đang rê AutoCAD gọi trên BẢN SAO không có ObjectId, không có từ điển → tra hình theo khối (`Known`). Rê tự do làm tròn 10 mm,
  bắt điểm / gõ số thì không (`StepOf`). Hình xem trước xóa ở `EndDrag` (lệnh xong / hủy).
- Xóa, OOPS, EXPLODE: `ComponentEditSync` đọc dữ liệu từ bản chèn đã xóa (`ReadErased`). Cột đã EXPLODE: `ColumnRemains` nhớ nét biên, `ColumnCutterSource` + `BeamRenderer.RetrimAll` vẫn coi là vật che.
- `BeamRenderer.RetrimAll(around: …)` chỉ xét dầm chạm chỗ cũ + mới. BEDIT / REFEDIT xong: `EditSync.AfterBlockEdit(ComponentEditSync.Handles)`.

## I5 — cột / dầm / sàn là block có tên + thuộc tính (ADR-0011, đã viết code 25/10, chờ build)

Spec `docs/specs/interop/README.md` mục "Ghi chú I5".
- `Services/ComponentBlocks`: tạo / đặt tên / dọn block (`FreeName`, `Prepare`, `PurgeUnused`), ATTDEF, AttributeReference, `IsCopy` (vân tay
  ghi handle khác + bản gốc còn sống).
- `ColumnRenderer`: block `TPA_COT_…` dùng chung theo tiết diện (`EnsureBlock`); `BeamRenderer` / `SlabRenderer`: block riêng `TPA_DAM_…` /
  `TPA_SAN_…` (`ComponentBlocks.Prepare`). Mọi Create / Update đặt thuộc tính + `Fingerprints.Stamp`; Create có bản nhận `spaceId`.
- `Services/ComponentEditSync` + `Commands/SyncCommands.cs` (`TPA_COMPONENT_SYNC`, `TPA_COMPONENT_SYNC_AUTO`, đăng ký `EditSync` ở module).
- `Services/ComponentPartnerApplier` (đăng ký 3 lần: column / beam / slab).

## I7d — bảng thống kê là AutoCAD Table (ADR-0011, đã viết code 26/10, chờ build)

- `ComponentScheduleRenderer` vẽ qua `ToolTables`; `ComponentTableSource` (đăng ký ở `ComponentsModule`). Spec interop "Ghi chú I7d".

## G2b — gắn lưới (đã viết code 26/10, chờ build)

- Cột xoay theo trục tại nút (`ColumnRules.GridNodes`: trục U của nút — ngang v1 / cung / nhóm xếp trái); `GridNode` mang mã trục U / V + phương.
- Lưu `host` (Core `Grids/GridHosts.cs`): cột hút giao trục / T mọi giao trục → `ColumnRules.Attach` (`ColumnJig.Build`, `PlaceInWindow`); dầm T mọi nhịp →
  `BeamRules.Attach(beam, span)`, vẽ dầm nút → nút → `BeamRules.AttachBetween`. Chưa ai đọc `host` (đi theo lưới ở G6).

## G5b — dầm cong, sàn cung thật (đã code 27/10, chờ build)

- `Beam.Bulge`; `BeamRules.Outline / Pieces / Edges / AxisPoints / AxisLength / ClearLength / Middle` theo cung (spec grid-v2 "Ghi chú G5b"). `BeamRenderer`:
  vật che = `Pieces` (đa giác lồi), dầm cong vẽ bằng polyline có cung (`Polyline2.Chains` + `EntityFactory.CreateArcPolyline`); `BeamReader` MIRROR đổi dấu
  bulge. `GridSpan.Bulge` → `TPA_BEAM_GRID` tạo dầm cong; `BeamJig` từ khóa Cung (`ArcNext`, rê điểm trên cung = `FixedEnd`).
- Sàn: `SlabRules.Area / Perimeter` theo `ArcFit`; `SlabRenderer` biên polyline có cung, dầm cong góp dây cung vào `RegionFinder`.

## G6 — cột / dầm đi theo lưới (đã code 27/10, chờ build)

- `Services/ComponentGridFollower.cs` (đăng ký `GridFollowers` ở `ComponentsModule`): Core `GridFollow.Column / Beam` → `ColumnRenderer.Update`, `BeamRenderer.RetrimAll(changed)`.
  Spec grid-v2 "Ghi chú G6".
- G7: bảng nhỏ dầm — ô Dài = `BeamRules.AxisLength` (dầm cong = dài cung), patch gọi `BeamRules.SetAxisLength`.

## Giao diện (làm lại 29/10, spec README "Giao diện tab Cấu kiện")

- `Views/ComponentsView.xaml`: nút chính có icon mỗi nhóm, danh sách kiểu dùng chung `TypeRow` (ListBox `Tag` = lệnh sửa kiểu khi nhấp đúp) + `Views/SectionSwatch`
  (hình tiết diện thu nhỏ: Kind rect / round / slab, SectionA / SectionB). Item `ColumnTypeItem` / `BeamTypeItem` / `SlabTypeItem` có Shape / SectionA / SectionB / Size.
- Bảng kiểu cột / dầm / sàn + Lanh tô: icon thêm / xóa ở tiêu đề danh sách, hình trong dòng, chân bảng Hủy + Lưu (`Tpa.Button.Primary`).

## Cột theo bảng công ty + tường dừng ở mặt cột (07/11, PR #48)

- Hatch cột theo VẬT LIỆU (`Column.MaterialId`, mặc định concrete) — mẫu + mật độ của vật liệu (ADR-0018), hatch layer `wall-hatch`; nét biên layer `column`
  (A_Structure slab). Bảng Kiểu cột: ô Vật liệu.
- `Services/ColumnCutterSource` (đăng ký `WallCutters`) cho module Tường cắt tường theo cột; `ColumnRenderer.Create / Update / Erase` gọi `WallCutters.Refresh` cho
  chỗ cũ + mới (cùng transaction). Spec columns.md mục "Tường dừng ở mặt cột".

## B6c2 — tỷ lệ tầng (17/11, spec room-deploy "Ghi chú B6c2")

- Chú thích theo tỷ lệ (hatch, chữ, nét đứt) vẽ theo tầng CỦA ĐỐI TƯỢNG: `new LevelAnnotationScale(tr, db)` trong bộ vẽ → `.Scale(settings, levelId)` / `.Settings(settings, levelId)`.
  KHÔNG dùng `settings.DrawingScale` / `SettingsRules.TextHeight(settings)` cho đối tượng thuộc tầng (bảng thống kê không thuộc tầng thì vẫn được). Hình tạm lúc vẽ mới
  = tầng đang vẽ. Bộ "theo tỷ lệ tầng" của module (`ILevelScaleFollower`) đăng ký ở Initialize.
- Cấu kiện: `ComponentLevelScaleFollower` (cột / dầm `RetrimAll(null, level)` / sàn; cột dời chưa đồng bộ `HasUnsyncedMove` → bỏ qua), chữ jig `ComponentsRuntime.Working(settings)`.
- Sửa tự do (02/12): `Services/ComponentShapes` đọc hình thật trong block (block động, BEDIT, SCALE) → `ColumnReader` nhận kích thước, bỏ kiểu; `ColumnRenderer.TakeType` tự tìm / tạo kiểu; `IsUserBlock` → giữ block
  người dùng. Dầm / sàn block động: dữ liệu ghi theo toạ độ block (bộ đọc nhân lại biến đổi — đừng ghi số đã nhân).
- Chuẩn hóa mở rộng V7a (07/12, spec `docs/specs/project/normalize.md`): `ColumnCommands.Xref` (`TPA_XREF_COLUMNS`) = hút layer (Core `NormalizeLayers`) → `NormalizeScope.Ask` → chỉ nét trong vùng quét
  đúng layer; chạy được trên nét CAD của bản vẽ thường, không cần phiên xref. Từ khóa đặt lại layer = `X Xóa layer` (không dùng L — "Last" của AutoCAD, 07/12).

## Vẽ trên mặt cắt / mặt đứng (24/12, spec `docs/specs/ui/draw-any-view.md`)

- Lệnh cũ `TPA_BEAM_DRAW` / `TPA_SLAB_PICK` / `TPA_COLUMN_PLACE` bọc trong `ComponentCommands.ByView`: hình đang chọn (`DrawViewState`) khác mặt bằng → `DrawSection` (`SectionDrawSession` + `SectionPartJig`).
  Tường: module Tường gọi `ISectionDrawer` (đăng ký ở `ComponentsModule`), lấy kiểu tường qua `IWallTypeCatalog` — hai module không tham chiếu nhau.
- Món vẽ ra KHÔNG phải cột / dầm / sàn của mặt bằng (`tpa.column`…): là polyline mang XData `TPA_MC` (Core `SectionPart`), hatch + lớp trát mang `TPA_MC_NET`. Hình là nguồn chuẩn, số đo đọc lại từ hình
  (`SectionShapes.Measure`). Tạo / sửa / xóa chỉ qua Cad `SectionWriter`; nhận lại sửa tay qua `SectionSync` (lệnh `TPA_PART_SYNC_AUTO`).
- Bảng nhỏ `SectionPartPanelHost` (vẽ + chọn), mỗi thay đổi là một `SectionPartPatch` vào hàng đợi `ComponentsRuntime.PendingPartPatches` rồi `TPA_PART_EDIT` — nhiều thay đổi liên tiếp không mất cái nào.
- Hình rê: phép tính ở Core `SectionPlacer`, nắn con trỏ ở `SectionSteering`. Điểm OSNAP (`SnapWatch.IsHeld`) và số gõ (`OneTouchKeys.Typed`) KHÔNG được nắn.
- Cửa, cửa sổ, hốc (25/12, spec mục 9) là `SectionPart` có `Hole` (`SectionHoleKinds`): nét bao = ô hoàn thiện; khung, kính, lanh tô, vữa bọc là nét đi theo, tính lại từ `SectionHoles.Bits`. Khoét / liền tường CHỈ qua Core
  `SectionWallSet` (bên Cad: `SectionWriter` lúc vẽ và sửa bảng nhỏ, `SectionSync.Reseat` sau lệnh AutoCAD) — sửa nhiều ô thì gom một lượt `Move`, làm từng ô một là hai cửa cùng tường xé tường của nhau.
- Bảng nhỏ sửa nhiều món: `SectionPartEditor` (cửa và tường đang có cửa đi chung một lượt).
- Trần (25/12, spec mục 12) là `SectionPart` có `Ceiling`: cả tấm là MỘT polyline kín, thứ tự đỉnh cố định (mặt dưới trái → phải, mặt trên phải → trái) nên `SectionCeilings.Read` đọc lại được mọi số đo sau khi dời, xoay, lật. Người dùng
  sửa thành hình khác → `IsFree`: không số, khung xương và ty treo theo mặt trên của hình, bấm ô hình thì `SectionCeilingPlacer.Remake`. Dung sai góc đầu tấm phải chặt (`Square`): tấm dày 10, nới 0,5 mm là trần dốc nhẹ bị đọc thành trần xoay.
- Ty treo là hatch đứng riêng (không liên kết nét nào): đổi chỗ thì `EntityFactory.SetLoop` + `SetOrigin` (điểm gốc ở giữa mảng, không thì mảng hẹp không có nét nào chạy qua và AutoCAD tô xám đặc). AutoCAD không báo hatch vừa chép →
  `SectionSync.AdoptAreas` tự tìm.
- Nút ở module Dự án: `ProjectCommands.CeilingDraw` gọi `ISectionDrawer.Draw(kind, shape)` trước, đang ở mặt bằng thì chạy cách cũ.
