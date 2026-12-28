# Thuật ngữ TP-Arch — người dùng nói ↔ tên trong code

> AI đọc file này TRƯỚC khi đặt tên lớp / lệnh / chữ giao diện hoặc viết spec. Người dùng dùng một từ mới (hoặc một từ hiểu theo nghĩa khác) → thêm / sửa dòng ở đây
> trong cùng PR. Tên trong code là tên THẬT (đã kiểm bằng grep) — đổi tên lớp thì sửa dòng tương ứng.

## Quy trình & dự án

| Người dùng nói | Tên trong code | Ở đâu |
| --- | --- | --- |
| Dự án, thông tin dự án | `ProjectModel`, `ProjectInfo` | Core `Project/`, module `Project`, spec `project/README.md` |
| File đối tác, nền đối tác (mặt bằng CAD chưa có dữ liệu BIM) | `PartnerBaseSettings`, `PartnerRooms`, `RoomDeploy.PartnerBase`, block `TPA_TK_NEN_DOI_TAC` | spec `project/partner-base.md` |
| Ô cửa tự thêm (nền đối tác, ô cửa không có block) | `PartnerManualOpening`, lệnh `TPA_PARTNER_OPENING_ADD` / từ khóa T của Triển khai phòng | spec `project/partner-base.md` "Ghi chú N2b" |
| Vẽ trước, định nghĩa sau; vẽ tự do | AGENTS mục 34, ADR-0025 | spec `ui/free-drawing.md` |
| Template dự án (lưu / nạp thiết lập chung sang dự án khác) | (V5) dùng lại `ProjectPackage` | spec `ui/free-drawing.md` câu 5 |
| Lưới đã lưu (thẻ xem trước, 2 click vẽ lại) | (V4) | spec `ui/free-drawing.md` mục 6 |
| Quét lưới (lưới CAD → chuẩn tool) | (V4) dùng lại Trục từ nét CAD; quét cả lưới cũ + nét mới = nhập chung (`GridCurves.Absorb`) | spec `ui/free-drawing.md` mục 6 |
| Cos đơn | Nút bấm 2 điểm ra một trục cos, cos tự tính theo bộ trục cos gần (`TPA_LEVEL_SINGLE`, Core `LevelSets`) | spec `ui/free-drawing.md` "Cao độ như lưới trục" |
| Tự đánh (tên trục cos) | Ô kiểm cạnh ô Tên trên mini panel trục cos Riêng: tên cả bộ tự nhảy theo cos sau COPY / xóa / dời (`LevelAxis.AutoName`, Core `LevelAutoNames`) | spec `ui/free-drawing.md` "Tự đánh tên + Bảng cao độ theo bộ" |
| Hệ / bộ trục cos | Các trục cos cùng ±0.000, cùng cột (người dùng gọi "hệ đang chọn") — Core `LevelSets` | spec `ui/free-drawing.md` "Cao độ như lưới trục" |
| Quét cao độ | Quét nét ngang (theo layer, xuyên block / xref) → trục cos Riêng (`TPA_LEVEL_SCAN`, Core `LevelScan`) | như trên |
| Cao độ đã lưu ★ | Bộ trục cos lưu trên máy, thẻ trên tab Trục & Cos (`TPA_LEVEL_SAVE` / `TPA_LEVEL_PLACE`, Core `PersonalLevelLibrary`) | như trên |
| Bộ cao độ | Các trục cos cùng phương, cùng mốc 0, nằm gần nhau — đổi tỷ lệ / lưu ★ áp cả bộ (Core `LevelSets`) | như trên |
| Chuẩn hóa (xref / block / nét CAD) | (V7) các lệnh `TPA_XREF_*` chạy ở bản vẽ bất kỳ; `NormalizeScope`, `NormalizeLayers` | spec `project/normalize.md`, `project/xref-normalize.md` |
| Hàng Sửa chung (tab Vẽ) | nhóm `draw.edit` của `CommandPlacements` (chỉ icon) | spec `ui/free-drawing.md` câu 2 |
| Tab công cụ, nút icon (kiểu F) | Core `ToolIcons`, UI `ToolButton`, `ToolIconView`, `CommandTiles` | spec `ui/icon-tabs.md`, ADR-0037 |
| Hàng ô kiểu (T110, D1, S150… trong bảng nhỏ vẽ trên mặt cắt / mặt đứng) | UI `QuickStrip`; `TypeStrips` (tường, cửa), `SectionTypeSource.Strip` (dầm, sàn, cột, trần); Core `RecentList.PickInOrder` | spec `ui/icon-tabs.md` mục 3 |
| Hình đang vẽ (mặt bằng / cắt / đứng, từ khóa M / C / D) | Core `DrawViews`, UI `DrawViewState`, Cad `DrawViewKeys` | spec `ui/draw-any-view.md` |
| Cấu kiện vẽ rời trên mặt cắt / mặt đứng (sàn, dầm, tường, cột) | Core `SectionPart`, `SectionPlacer`; Cad `SectionWriter`, `SectionSync`; XData `TPA_MC` | spec `ui/draw-any-view.md` |
| Bảng nhỏ bằng hình, số gõ trên dim | UI `DimFigure`, Core `Figure` | spec `ui/icon-tabs.md` mục 6 |
| Mẫu bấm là làm (mẫu phòng, mẫu dự án, nội dung mặt bằng) | `DeployPresetsSection`, `ProjectInfoView`, `ScenarioSection` | spec `ui/icon-tabs.md` mục 4 |
| Bảng lệnh → chỗ bấm | Core `TPArch.Core.Palette.CommandPlacements` (`Buttons` + `Elsewhere`), test `CommandPlacementsTests` / `CommandPlacementsRepoTests` | spec `ui/free-drawing.md` mục 7 |
| Tab ghép (Vẽ, Bản vẽ, Ghi chú, Thống kê) | Host `PaletteHost.ComposedTabs` + UI `TPArch.UI.Shell.CommandBar` | spec `ui/free-drawing.md` "Kết quả V2" |
| Khối (phần có danh sách trên tab ghép: Mẫu phòng, Mặt bằng theo kịch bản, Ký hiệu cos / tag) | `PaletteSectionRegistration`, `ITpaHost.AddPaletteSection` | spec `ui/free-drawing.md` "Kết quả V2" |
| Hồ sơ dự án (lưu / nạp) | `ProjectPackage` | spec `project/project-package.md` — từ V5 (07/12) là **template dự án** |
| Mẫu dự án (trước 24/12: Template dự án — lưu, nạp tick nhóm, Gốc, "Trước lần nạp") | Core `ProjectTemplates`, `TemplateGroups`; module `ProjectTemplateLibrary` | spec `ui/free-drawing.md` mục "V5" |
| Tầng | `BuildingLevel` | Core `Project/`, lệnh `TPA_LEVELS_FORM` |
| Tầng đang vẽ (ô đầu palette BỎ ở V2 — tầng gán khi cần, ADR-0025) | `CurrentLevel` (module), chip đầu palette | spec `project/working-level.md`; lệnh `TPA_LEVEL_UP` / `TPA_LEVEL_DOWN` (LT / XT) BỎ ở V4 |
| Cos, cao độ, ký hiệu cos | `LevelMark` (ký hiệu), cao độ tầng `BuildingLevel` | lệnh `TPA_LEVELMARK` |
| Quy trình 8 bước (tab Dự án) — BỎ ở V2 (ADR-0025) | `WorkflowProgress`, `WorkflowStep` | Core `Project/` |
| ⚙ Tiêu chuẩn | `ProjectSettings` — từ 16/12 MỘT bộ chung trong thư mục TP Arch (không lưu trong bản vẽ) | Core `Settings/`, module `Settings`, spec `settings/`, ADR-0031 |
| Thư mục TP Arch (thư mục tổng, bộ lưu cá nhân của người dùng với tool) | Core `TpaFolder`, cây `TpaFolderLayout` (Thư viện / Tiêu chuẩn / Mẫu / Thiết lập + `tparch.json`) | spec `settings/tp-arch-folder.md`, ADR-0031 |
| Bộ chuẩn, bộ tiêu chuẩn (nút **Bộ chuẩn**: Lưu / Gốc / các bộ / Lưu mới) | `Tiêu chuẩn\<tên>.json`, Core `StandardsSets`, `StandardsLibrary`; lệnh `TPA_SETTINGS_SAVE` / `_LOAD`; tab `StandardsSetsViewModel` | như trên (mục "Sửa 17/12") |
| Áp chuẩn (nút đầu tab ⚙ Tiêu chuẩn, ribbon) | lệnh `TPA_SETTINGS_APPLY` — áp bộ chuẩn ĐÃ LƯU lên bản vẽ đang mở; bản vẽ chỉ đổi khi bấm | như trên |
| Thiết lập (tab bánh răng ở đáy, trước 16/12 là "Trợ giúp") | Host `HomeView` (khối Thư mục TP Arch + Phiên bản), `PaletteTabIds.Help` | như trên |
| Khung tên | `TitleBlockSettings`, `TitleInfo` | Core `Settings/` |
| Vật liệu, hatch vật liệu | `MaterialDefinition`, `ConstructionMaterials` | Core `Settings/`, `Hatching/`, `standards/materials.json` |
| Mật độ hatch (khoảng nét khi in, mm) | `MaterialDefinition.HatchSpacing`, `HatchDensity` | ADR-0018 |
| Layer chuẩn | `LayerDefinition`, `LayerIds` | Core `Settings/`, `standards/layers.json` |
| Layer hệ thống (nhóm dưới Layer: tim tường ẩn, len, phào, trần) | `LayerIds.SystemIds`, `LayerGroups` — Áp chuẩn không tạo, chỉ cập nhật nếu đã có | spec `settings/system-layers.md` |
| Độ giãn nét của layer (linetype scale, ô "Độ giãn nét" chuột phải ô layer) | `LayerDefinition.LinetypeScale` (JSON `ltScale`, 0 = 1) — HỆ SỐ NHÂN vào độ giãn tool tự tính theo tỷ lệ; trong bản vẽ = XData `TPA_LTF` của layer | Core `LayerStyles.LinetypeFactor`, Cad `LayerLinetypeScales`, spec `settings/system-layers.md` mục "Độ giãn nét" |
| Ô layer (layer trùng tên gom một ô) | `LayerTileViewModel`, Core `LayerGroups.Group` | như trên |
| Layer hiện hành (bấm ô layer khi chưa chọn gì) | CLAYER, lệnh `TPA_LAYER_CURRENT` | như trên |
| Layer dim / layer hatch (chuột phải ô layer) | DIMLAYER / HPLAYER, `ProjectSettings.DimLayer` / `HatchLayer`, lệnh `TPA_LAYER_ROUTE` | như trên |
| Quy tắc đặt tên | `NamingSettings`, `NamingRule` | spec `settings/naming-rules.md` |

## Trục, lưới

| Người dùng nói | Tên trong code | Ở đâu |
| --- | --- | --- |
| Lưới trục (cả bộ) | `GridSystem` (v2), `AxisGrid` (v1 cũ) | Core `Grids/`, spec `project/grid-v2.md` |
| Lưới đã đặt trên bản vẽ | `PlacedGrid` | Core `Grids/` |
| Lưới riêng / lưới Đồng bộ (nút gạt trên mini panel lưới) | `PlacedGrid.Own` (true = Riêng, mang hệ trục của nó); Đồng bộ = theo `ProjectModel.Grid` | ADR-0026, spec `ui/free-drawing.md` V4-1 |
| Vẽ lưới (bảng gọn) | lệnh `TPA_GRID_QUICK`, Core `GridQuick`, UI `GridQuickDialog` | spec `ui/free-drawing.md` V4-2 |
| Lưới đã lưu ★ (thẻ trên tab Trục & Cos) | `PersonalGridLibrary` (file trên máy), lệnh `TPA_GRID_SAVE` / `TPA_GRID_PLACE` | spec `ui/free-drawing.md` V4-3 |
| Cả dãy (đổi khoảng trục → các trục sau dời theo) | tham số `chain` của `GridAxisEdits.SetGap`, ô `Chain` panel trục | spec `ui/free-drawing.md` câu 6 |
| Mặt bằng đã quét (vùng mặt bằng + tầng / cos + điểm gốc, nhớ trong bản vẽ) | Core `PlanScan` / `PlanScans`, module `PlanScanStore`, NOD `TPA_PLAN_SCANS` | ADR-0027, spec `ui/free-drawing.md` V6-3 |
| Đường cắt gãy (mặt cắt bấm nhiều điểm) | `SectionView.Path`, `SectionCut.Path`, Core `SectionPaths` | ADR-0027, spec `ui/free-drawing.md` V6-2 |
| Thiết lập bộ (panel thay bảng Triển khai phòng) | `DeploySettingsPanelHost`, `DeploySettingsQuickPanel`, lệnh `TPA_ROOM_DEPLOY_SETTINGS` / `TPA_ROOM_DEPLOY_APPLY` | ADR-0027, spec `ui/free-drawing.md` V6-8 |
| Trục cos (nét cao độ mỗi tầng trên mặt cắt / mặt đứng) | Core `LevelAxis`, module `LevelAxes`, lệnh `TPA_LEVEL_AXIS` | ADR-0026, spec `ui/free-drawing.md` V4-4 |
| Ký hiệu trục cos hai đầu (bật / tắt theo phía, "Riêng" từng trục), gióng / khóa gióng đầu trục cos | Core `LevelAxisMarks` (`LevelAxisLook`), `LevelAxisAlignment`; lệnh `TPA_LEVEL_AXIS_SYNC_AUTO` | spec `ui/free-drawing.md` V4-4b |
| "Trục cote" (người dùng 07/12) = trục cos; "trục cote triển khai phòng" = vạch cos + ký hiệu cos trên mặt cắt của bộ triển khai; mẫu ký hiệu cos chung cả bản vẽ | Core `LevelMarkRules.SharedSectionTemplate…`, `LevelAxisRules.LineRole`; module `LevelMarkSharing` | spec `ui/free-drawing.md` "Trục cos đồng bộ mọi nơi" |
| Bảng cao độ (= bảng tầng & cao độ) | lệnh `TPA_LEVELS_FORM`, `LevelsDialog` | module `Project` |
| Một trục (block `TPA_TRUC_…`) | `GridAxisObjects` | ADR-0012, lệnh `TPA_GRID_AXIS` |
| Bóng trục, ký hiệu trục (vòng tròn tên trục) | `GridBubble` (Core), `GridBubbleBlocks` (block `TPA_BONG_TRUC_…`) | ADR-0020 |
| Bóng theo phía, tắt bóng cùng hướng (Cùng phía / Riêng) | `GridBubbles`, `GridSystem.BubbleSides`, bóng riêng `GridAxisDef.Bubble` | grid-v2 "Khóa gióng lại + bóng trục theo phía" |
| Khóa gióng (khóa lại = về hàng) | `GridAxisDef.StartFree / EndFree`, `GridEndAlignment.SetFree / Realign` | grid-v2 "Gióng đầu trục" |
| Bảng lưới | lệnh `TPA_GRID_FORM` | module `Project` |
| Nét CAD → trục | lệnh `TPA_GRID_FROM_CURVES` | spec `project/grid-v2.md` |

## Tường, cửa

| Người dùng nói | Tên trong code | Ở đâu |
| --- | --- | --- |
| Tường | `Wall` | Core `Walls/`, module `Walls`, spec `walls/` |
| Kiểu tường (T110, T220…) | `WallType` | lệnh `TPA_WALLTYPES`, spec `walls/wall-types.md` |
| Thiết lập lúc vẽ tường (đường vẽ, lệch, cao…) | `WallTemplate` | lệnh `TPA_WALL_DRAW` |
| Đường vẽ (mép trái / tim / mép phải) | `WallTemplate` + phím F | spec `walls/wall-draw.md` |
| Nối góc tường | `WallJoins` | spec `walls/wall-joins.md` |
| Tách / gộp / bo góc tường | `WallSplit`, `WallMerge`, `WallCorner` | lệnh `TPA_WALL_SPLIT`, `TPA_WALL_MERGE`, `TPA_WALL_FILLET` |
| Cửa, cửa sổ, lỗ mở (trên tường) | `WallOpening` | lệnh `TPA_OPENING_PLACE`, spec `walls/opening.md` |
| Kiểu cửa (D1, D2, S1…) | `DoorType` | lệnh `TPA_DOORTYPES`, spec `walls/door-types.md` |
| Mã cửa, bảng Mã cửa (quản lý mã, số cửa đang dùng) | `DoorCodeRules`, `DoorCodeCensus`, `DoorTypesDialog` | lệnh `TPA_DOORTYPES` (nút "Mã cửa" tab Vẽ + ⚙ panel cửa), spec `walls/door-codes.md` |
| Đặt cửa tự do; cửa đứng riêng (cửa đặt ở chỗ chưa có tường, tự gắn vào tường vẽ sau); cửa trên nét CAD (cắt nét thật) | lệnh `TPA_OPENING_ADD` (nâng cấp) | spec `walls/door-free-place.md` (đã code 23/12; Core `StandingDoors`, `RawWalls`, `RawDoorCuts`) |
| Loại cửa (đi / sổ / vách…) | lệnh `TPA_DOOR_CATEGORIES` | tab Cửa › Loại cửa |
| Thư viện cửa, mẫu cửa | `DoorModel` | lệnh `TPA_DOORLIB`, spec `walls/door-library.md` |
| Cửa block động | `DoorBlockMap` | Core `Walls/DynamicDoors.cs` |
| Thiết lập lúc đặt cửa | `OpeningTemplate`, `OpeningStyle` | Core `Walls/` |
| Lanh tô | `Lintel` | spec `components/lintels.md` |
| Hốc tường (lõm vào một mặt tường, có bậu / đỉnh, lanh tô trên) | `DoorSymbol.Niche`, `WallOpening.NicheDepth` / `NicheSide`, block `TPA_HOC` (dự kiến) | lệnh `TPA_NICHE_ADD` (nút "Hốc tường" cạnh Vẽ tường), spec `walls/niche.md` |
| Chỉ trần (chỉ thạch cao / PU ở góc trần – tường) | `CeilingMolding`, `MoldingRules`, dữ liệu `tpa.molding`, XData `TPA_CT` / `TPA_CT_NET` | lệnh `TPA_CEILING_MOLDING` (nút "Chỉ trần" nhóm Trần), spec `interior/ceiling-molding.md` — thay "Phào" (dải chiều cao) ở triển khai phòng (CT3) |
| Biên dạng chỉ (mặt cắt của chỉ; CT1…CT4 của tool, CT5… của người dùng) | `MoldingProfile`, `MoldingProfiles.BuiltIn`, `MoldingLibraryStore` | thư mục TP Arch › Thư viện › Chỉ trần, spec `interior/ceiling-molding.md` |
| Gân chỉ (nét song song mép chỉ trên mặt bằng, mỗi bậc của biên dạng) | `MoldingRules.Ribs` / `PlanLines`; [Gân | Viền] = `CeilingMolding.OutlineOnly` | spec `interior/ceiling-molding.md` |
| Đà lanh tô trên / dưới (đà dưới bậu cửa sổ) | `WallOpening.LintelTop` / `LintelBottom`, `LintelRules.HasBottom` | spec `project/deploy-components.md` câu 4 |
| Minitab cấu kiện (trần, sàn, lớp sàn, tường nền) | `DeployParts`, `DeployPartPanelHost` | spec `project/deploy-components.md` |
| Len tường (nút Len chân tường, nhóm Sàn — 21/12) | `TPA_SKIRTING`, `MoldingPlaces.Floor` | spec `interior/skirting.md` — thay hẳn len kiểu cũ ngay dưới |
| Len chân tường / phào tùy chỉnh (cắt ngắn chỗ tủ áp tường) | `Room.SkirtingRuns` / `CorniceRuns`, `RoomRun`, `FinishRuns` | spec `project/deploy-components.md` "Len / phào tùy chỉnh" |
| Vẽ trần (nút Giật cấp / Khe rèm / Khe LED / ✓ Cập nhật) | `TPA_CEILING_*`, `CeilingDrawSession`, `Room.CurtainSlots` | spec `project/deploy-components.md` "Vẽ nét trần bằng PLINE" |
| Mẫu cửa block động / đọc lại BEDIT | `DoorSample.Dynamic`, `DoorDynamicSamples`, `DoorBlockRecords`, lệnh `TPA_DOOR_BLOCK_SYNC` | spec `walls/door-views.md` "Ghi chú DV4" |
| Kéo cửa từ ô mẫu (nhấn giữ hình Mặt bằng / Mặt đứng / Mặt cắt trên mini panel cửa kéo ra) | lệnh `TPA_DOOR_DRAG`, `FreeDoor.View`, `FreeDoorJig` | spec `walls/door-views.md` "Kéo cửa từ ô mẫu" |
| Kéo cửa từ mọi nơi / cửa trong block / nối mã hai chiều với xref | `NestedDoors`, Cad `DoorDrags`, Core `XrefDoorLinks`, `XrefTypeLinks` | spec `walls/door-views.md` "Kéo cửa từ mọi nơi" |
| Thư viện mẫu cửa (Lưu / chọn trên mini panel) | `IDoorLibraryService`, `DoorLibraryStore` (model cửa có `Style.Samples`) | spec `walls/door-views.md` |
| Thư viện cửa TP_Doors, thư mục thư viện | `DoorLibraryStore` (Root, Scan), Core `DoorFolderLibrary` | spec `walls/door-folder-library.md` |
| Mẫu rời (mặt bằng / mặt đứng / mặt cắt trong thư viện) | `DoorLibraryRecord` Kind mb / md / mc | spec `walls/door-folder-library.md` |
| Bộ cửa (3 mặt ghép, trong thư viện) | `DoorLibraryRecord` Kind bo + `DoorModel` | spec `walls/door-folder-library.md` câu 2, 6 |
| Ô chọn nhanh (thư viện cạnh panel) | `TPArch.UI.QuickPanel.DoorLibraryPicker` | spec `walls/door-folder-library.md` câu 4 |
| Ô vật liệu (bấm = hatch AutoCAD, chuột phải = sửa), layer riêng của vật liệu, "theo layer hatch" | `MaterialDefinition.LayerId`, `TPA_MATERIAL_HATCH`, `HatchLayerRestore`, `MaterialRules` | spec `settings/material-tiles.md` |
| Kính / gương (vật liệu) | `ConstructionMaterials.Glass`, `MaterialDefinition.HatchAngle` | `standards/materials.json` |
| Cửa 3 mặt / mẫu cửa (MB, MD, MC) / Chọn mẫu / dải mép (giãn kiểu STRETCH) | block `<Mã>_CUA_<mã cửa>_MB/MD/MC` (tên gốc `TPA_CUA_…`) | spec `walls/door-views.md` |
| Mép gờ (C) / phần hở khe LED (từ mép gờ tới tường) / máng | `LedCove.Opening` / `Outer`, `CeilingRules.LedCoves` | spec `project/deploy-components.md` "Khe LED = máng hắt" |
| Trần giật cấp, hắt LED (gờ hắt), khe rèm, khe LED | `Room.CeilingZones` (`CeilingZone`), `CurtainRuns`, `LedLines` (`CeilingLine`), `CeilingRules` | spec `project/deploy-components.md` "Trần nâng cao" |

## Cấu kiện, nội thất

| Người dùng nói | Tên trong code | Ở đâu |
| --- | --- | --- |
| Cột, kiểu cột | `Column`, `ColumnType` | Core `Components/`, spec `components/columns.md` |
| Cột và tường chồng nhau → tường dừng ở mặt cột | `WallColumnCut`, `WallCutters` | Core `Walls/WallColumnCut.cs`, spec `components/columns.md` |
| Dầm, kiểu dầm | `Beam`, `BeamType` | spec `components/beams.md` |
| Sàn, kiểu sàn | `Slab`, `SlabType` | spec `components/slabs.md` |
| Phòng | `Room` | Core `Interior/`, spec `interior/rooms.md` |
| Đồ nội thất | `Furniture` | spec `interior/furniture.md`; đặt tự do `interior/furniture-free-place.md` |
| Mẫu (đồ), Lưu vào mẫu, Về gốc | `FurnitureChoice`, `FurnitureTemplate` (`thu-vien.json`) | `interior/furniture-free-place.md` |
| Chủ đề (loại đồ), hay dùng ★ | `FurnitureChoice.Topic`, `FurnitureLibraryState.Favorites` | như trên |
| Đặt lần lượt | `FurnitureQueue` | như trên |
| Lấy mẫu từ bản vẽ (đồ), Giãn ǀ Cố định | `FurnitureModel`, `FurnitureModelRules`, `FurnitureSampler`; `Fixed` | như trên, "phần 2a đợt 2" |
| Tay nắm giữa (dời món có hút) | `FurnitureGripOverrule`, `FurnitureMoveJig`, Core `FurnitureMove`, lệnh `TPA_FURNITURE_MOVE` | như trên |
| Vùng trống trước, Tim – tường, Cách sàn | `Furniture.Clear`, `Middle`, `Elevation` | như trên |
| Áp cho N món / ký hiệu … khác (nút lan, thay nút gạt Đồng bộ ǀ Riêng) | `SpreadOffer`, `SpreadButton` (UI), `SpreadControl<T>` (module Dự án), `FurnitureQuickPanelHost.OfferSpread` | ADR-0033 |
| Bộ đồ (một món đủ mặt bằng, mặt đứng, mặt bên) — khác Cụm đồ (nhiều món lưu chung, đặt xong là rời) | chưa code | spec `interior/furniture-free-place.md` |

## Bản vẽ, chú thích

| Người dùng nói | Tên trong code | Ở đâu |
| --- | --- | --- |
| Mặt bằng (bản vẽ theo kịch bản) | `PlanView`, `ScenarioView` | spec `project/scenarios.md`, lệnh `TPA_SCENARIO_VIEW` |
| Kịch bản bản vẽ, mẫu khung nhìn | `ViewTemplate` | lệnh `TPA_VIEW_TEMPLATES` |
| Mặt cắt, đường cắt | `SectionView`, `SectionCut` | spec `project/sections.md`, lệnh `TPA_SECTION` |
| Mặt đứng (công trình) | lệnh `TPA_ELEVATION_VIEW` | module `Project` |
| Trích đoạn, chi tiết | `DetailView` | Core `Project/DetailViews.cs` |
| Bảng nhỏ "Khung nhìn" (của đường cắt, mặt cắt, mặt đứng, vùng trích, trích đoạn) | `ViewPanelHost`, `ViewQuickPanel` | spec `project/view-panel.md`, lệnh `TPA_VIEW_EDIT` |
| Triển khai phòng (mặt bằng + mặt cắt A–D một phòng) | `RoomDeploy` | spec `project/room-deploy.md`, lệnh `TPA_ROOM_DEPLOY` |
| Mẫu triển khai, mẫu đang dùng (thẻ trên tab Bản vẽ) | `RoomDeployPreset`, `RoomDeployPresetSet.DefaultName` | spec `project/room-deploy.md` mục "Workflow v2" |
| Nét đứt bao phòng, ký hiệu hướng nhìn, ký hiệu trích đoạn (trên mặt bằng gốc) | `DeployMarkup`, `DeployMarkupRules` (block `TPA_TK_HUONG_…`, `TPA_TK_TRICH_…`) | spec `project/room-deploy.md` mục "V3" |
| Tên chi tiết (chữ "CHI TIẾT PHÒNG …" trên vai leader — đoạn ngang của leader sát ký hiệu trích đoạn), chấm leader | thuộc tính `TEN_CT`, `DeployMarkup.TitleText`, `DeployMarkupRules.ShoulderPaper`, `DeployLeader` | spec `project/room-deploy.md` mục "V4c" |
| Tường nét rời, vùng gộp (polyline kín + hatch của các tường cùng vật liệu), nét tim mang dữ liệu | `WallRegions`, envelope `tpa.wallregion`, nét tim `tpa.wall` | spec `walls/wall-loose.md`, ADR-0021 |
| Đến / về bản vẽ (chọn ký hiệu trích đoạn, Tab → zoom tới khung bản vẽ BV-13; ký hiệu hướng nhìn: rê chuột vào ô A/B/C/D, Tab → hình mặt cắt đó; Tab lần nữa → về ký hiệu + nét đứt) | lệnh `TPA_DEPLOY_SHEET_GOTO`, `ToolActions.SheetToggle`, `CalloutTabHook`, `DeployMarkupRules.SheetTarget` | spec `project/room-deploy.md` mục "Đến bản vẽ từ ký hiệu trích đoạn" |
| Ký hiệu hướng nhìn trên mặt bằng phòng có mẫu riêng (trước 23/12: nút gạt Đồng bộ ǀ Riêng; nay sửa ở đâu chỉ đổi ký hiệu đó, ADR-0033) | `DeployMarkup.DrawingElevOwn`, `DrawingElevSymbol`, `DrawingSlots`; AGENTS.md mục 31 | spec `project/room-deploy.md` câu 12 mục B6c |
| Trục cao độ (nét trục ngang ở cos sàn trong mặt cắt) | `DeployStroke.Axis` ngang trong `RoomDeployRules.Section` | spec `project/room-deploy.md` câu 14 mục B6c |
| Ký hiệu cao độ / cos — mẫu tam giác, tròn chia 4; tên dưới vạch; Đồng bộ / Riêng | `LevelMarkTemplates`, `LevelMarkRules`, `DeployLevelMarkSetting` (`RoomDeploy.LevelMarks`), `DeployLevelPanelHost`, lệnh `TPA_ROOM_DEPLOY_LEVEL` | spec `project/room-deploy.md` câu 22 mục B6c |
| Mini panel ghi chú, "kịch bản nội dung ghi chú tạo sẵn", đầu / dáng leader, Đồng bộ / Riêng | `DeployNotePanelHost`, `NotePresetLibrary` (notes.json), `DeployNoteSetting`, lệnh `TPA_ROOM_DEPLOY_NOTE` | spec `project/room-deploy.md` câu 19 mục B6c |
| Ghi chú vật liệu (leader ra ngoài viền), "giữ điểm bắt của leader" | `DeployNote`, `RoomDeployRules.MaterialNotes` / `StackNoteYs`, `DeployNoteRules.Follow`, Leader + chữ (`NoteLeader` / `NoteText`, khóa `/N/{loại}/L` + `/T`) | spec `project/room-deploy.md` câu 17, 20 mục B6c |
| Ty treo trần, khung xương trần (thạch cao) | `RoomDeployRules.HangerPattern` / `HangerPaperSpacing` / `CeilingFrameDepth` | spec `project/room-deploy.md` câu 14 mục B6c |
| Dầm tự thêm (tầng chưa có dầm → dầm theo trục lưới qua phòng) | `IBeamBuilder`, `BeamRules.SpansInArea`, `RoomDeploy.AutoBeams`, `DeployBeams` | spec `project/room-deploy.md` câu 14 mục B6c |
| Mini panel ký hiệu (hướng nhìn / nét đứt / trích đoạn), kiểu chung (cho bộ tạo sau); phạm vi "Mọi phòng / Phòng này" đã bỏ 23/12 | `DeployMarkupPanelHost`, `DeployMarkupStyle`, `DeployMarkup.Custom`, lệnh `TPA_ROOM_DEPLOY_MARKUP` | spec `project/room-deploy.md` mục "V4", "V4b" |
| Nét của nét đứt bao phòng (độ dày, kiểu nét, tỉ lệ nét, layer, màu — nút ⚙) | `DeployLineStyle` | spec `project/room-deploy.md` mục "V4b" |
| Mẫu ký hiệu tự vẽ (block của người dùng) | `DeploySymbolItem`, thư viện `DeploySymbolLibrary` (`%AppData%\TPArch\Symbols\deploy-symbols.json`) | spec `project/room-deploy.md` mục "V4" |
| Thông thủy phòng (mép trong tường hoàn thiện) | biên `Room.Boundary`, dò bằng `IRoomBuilder.FindBoundary` / `RoomRules.FindBoundary` | spec `project/room-deploy.md` |
| Khung bản vẽ, khổ giấy | `SheetFrame`, `SheetPapers` | Core `Sheets/`, lệnh `TPA_SHEET_NEW` |
| Danh mục bản vẽ | `SheetIndex` | lệnh `TPA_SHEET_INDEX` |
| Tag (tường, cửa, phòng) | `TagSymbol`, `TagSymbolSettings` | spec `project/tags-v2.md`, lệnh `TPA_TAG` |
| Dim (tên cũ: Dim tự động), **Dim quét chọn** | lệnh `TPA_DIM_AUTO` — từ V8a: quét chọn tường / cửa / nét, không cần lưới | spec `project/annotate-free.md` mục 1 (luật xếp hàng: `project/annotations.md`) |
| **Bộ dim** (các dim tool vẽ cho một lần quét; bấm một dim → mini panel Bộ dim), dim **sửa tay** (dim người dùng đã kéo / sửa — tool giữ), **Đồng bộ ǀ Riêng** của bộ dim (tự theo tường / chỉ cập nhật khi bấm) | `DimRegion`, `DimRegionRules`, `DimRegionWatcher`, lệnh `TPA_DIM_SYNC_AUTO` / `TPA_DIM_SET_EDIT` | spec `project/annotate-free.md` mục 1 |
| Block gốc, block nhóm (block tường / hệ trục / vật dụng của tầng) | tên `{DA}-{VITRI}-{NHOM}` (vd. KIMTON-MBT1-TUONG) | ADR-0022, spec `project/room-deploy.md` "Workflow v3" |
| Mã dự án | `{DA}` trong tên block nhóm; thay "TPA" trong tên mọi block tool (`ToolBlockNames`) | ADR-0022, ADR-0023 |
| Tỷ lệ tầng (mỗi tầng một tỷ lệ), hình chính trong khung | `BuildingLevel.Scale`, `LevelScales`, `PlacedGrid.Scale`, `SheetViews.Main`, `PlanSheetContent`, `LevelAnnotationScale`, `LevelScaleFollowers` | spec `project/room-deploy.md` "B6c" |
| Khổ chuẩn, tỷ lệ chung, mini panel khung tên | `RoomDeploy.DefaultPaper`, `RoomDeployRules.CommonSheet`, lệnh `TPA_SHEET_SETUP` | spec `project/room-deploy.md` "B6" |
| Block mặt cắt, cho khớp mặt bằng / mặt cắt | block `…-MCA-P1-TUONG` (`viewKind` section), lệnh `TPA_DEPLOY_MATCH` | spec `project/room-deploy.md` "B5" |
| Mở block tại chỗ, đóng block tầng | REFEDIT / `AssumeOwnershipOf` | ADR-0022 |
| Kiểu dim mẫu, M-Dim_1.100 | `DimStyleSpec` (Core), `DimStyles` (Cad), kiểu `M-Dim_1.<tỷ lệ>` | spec `project/annotations.md` "Kiểu dim mẫu" |
| Mẫu dim (hút dim làm mẫu), Kiểu dim ⚙ | `DimStyleRules`, `DimSampleLibrary` (Core), khối Kiểu dim tab ⚙ Tiêu chuẩn, thư mục TP Arch › Thư viện › Dim | spec `settings/dim-style.md` |
| Áp dim chọn (đổi ô → icon áp → quét dim) | lệnh `TPA_DIM_APPLY`, `DimStyles.ApplyOverrides`, `DimRows.Respace` | spec `settings/dim-style.md` mục 9 |
| Bảng thống kê | `ToolTables` (AutoCAD Table) | lệnh `TPA_*_SCHEDULE` |

## Đối tác, dữ liệu

| Người dùng nói | Tên trong code | Ở đâu |
| --- | --- | --- |
| Tương thích đối tác | ADR-0011 | spec `interop/README.md` |
| Vân tay (dấu tool ghi) | `BimFingerprint`, `Fingerprints.Stamp` | Core `Interop/`, Cad `Interop/` |
| Áp thay đổi file đối tác | `PartnerAppliers`, `ChangeScanner` | lệnh `TPA_PARTNER_SCAN`, tab Đối tác |
| Đồng bộ sau khi sửa bằng lệnh AutoCAD | `EditSync` | Cad `Interop/` |
| Nhận nuôi block thư viện | `Adopters` | lệnh `TPA_ADOPT` |
| Block có tên + thuộc tính của tool | `ToolBlocks` | Cad `Interop/` |

## Giao diện

| Người dùng nói | Tên trong code | Ở đâu |
| --- | --- | --- |
| Palette, thanh icon | `TpaShell`, `PaletteTabIds` | UI `Shell/`, spec `ui/README.md` |
| Mini panel (bảng nhỏ giữa màn hình) | `QuickPanelWindow` | UI `QuickPanel/` |
| "▸ Nâng cao" (lớp hai của mini panel) | `TPArch.UI.QuickPanel.PanelMore` (nhớ `panel.<loại>.more`) | spec `ui/free-drawing.md` "Kết quả V3" |
| Mở bảng kiểu lúc đang vẽ rồi vẽ tiếp | `TPArch.Cad.AutoCAD.CommandResume` | spec `ui/free-drawing.md` "Kết quả V3" |
| Bảng giữa màn hình | cửa sổ WPF, chân bảng `Tpa.Dialog.Footer` | spec `ui/design-system.md` |
| Thông báo nhỏ | `Toasts` | UI `Feedback/` |
| Dòng gợi ý | `HintBar` | UI `Controls/` |
| Tab trống | `EmptyState` | UI `Controls/` |
| Chế độ sáng / tối, màu | `TpaPalette`, `ThemeColors` | UI `Themes/`, Core `Feedback/` |
| Theme, giao diện Tối / GitHub / Sáng ("tone như web GitHub"; bản 0.4.4 là tông AutoCAD) | `ThemeIds`, `ThemeColors.GitHub`, `TpaPalette.Apply(themeId)` | spec `ui/design-system.md` mục 1 "Ba theme" |
| Hình tạm (nét đứt cam) | `TransientPreview` | Cad |
| Phím tắt, gõ tắt (F1, TR1…) | `ShortcutRules`, `KeyHook` | spec `ui/shortcuts.md` |
| Thiết lập nhớ trên máy | `ToolState` (Core `UserState`), `CommandMemory` | AGENTS.md quy tắc 22 |

## Từ dễ nhầm

- **Cos** = cao độ (±0.000, +3.300), KHÔNG phải mặt đứng. Mặt đứng = elevation view; trong code `LevelMark` là ký hiệu cos.
- **Trục** = một đường trục (A, B, 1, 2…); **lưới** = cả bộ trục. Đừng gọi một trục là "lưới".
- **Kiểu** = type có tên như Revit (T110, D1, C1…), thông số chung; thông số riêng từng đối tượng chỉ sửa ở mini panel.
- **Chuẩn hóa xref** = biến nét rời của mặt bằng XREF (tường / cửa / cột / trục) thành cấu kiện chuẩn của tool, GHI VÀO file xref (spec `project/xref-normalize.md`); **file tổng** = file
  làm việc chứa xref + bộ triển khai. Khác **Nền đối tác** (mở thẳng file đối tác, dữ liệu ngầm — `project/partner-base.md`).
- **Tường vùng tự do** (câu 12 chuẩn hóa xref, 01/12) = tường có hình = đường bao nét gốc (tường vát, hộp, gờ) — `Wall.Outline`, Core `WallFree`; khối lượng theo diện
  tích thật, mặt cắt cắt đúng bề dày; chưa đặt cửa, chưa sửa được bằng lệnh theo đường vẽ.
- **Tim tường (ẩn)** = nét tim mang dữ liệu tường, layer `A_Wall_Center` TẮT sẵn (01/12); chọn tường mới hiện tim nét đứt cam.
- **Phạm vi chuẩn hóa** (người dùng: "chỉ chuẩn hóa trong phạm vi người dùng quét qua, ngoài phạm vi sẽ bị xóa") = nút Phạm vi trong nhóm Mặt bằng xref, `TPA_XREF_SCOPE`, Core `XrefScope` (02/12).
- **Lưới 1 mm** (người dùng: "làm tròn về hàng đơn vị, không còn phần thập phân") = nét / tường / cửa chuẩn hóa nằm trên gốc lẻ chung của bản vẽ đối tác + số nguyên mm (Core `UnitGrid`, 02/12).
- **Nắn nét** (người dùng: "làm tròn bắt nét lại") = trước khi chuẩn hóa, nét đối tác hở / lệch / xiên ≤ 2 mm được kéo về đúng nét tham chiếu (Core `LineSnap`, 01/12).
- **Nét thấy (chuẩn hóa)** = polyline nét thấy / khuất / mảnh tool vẽ từ nét đối tác (bệ cửa sổ, lan can…), layer theo ⚙; mini panel Loại nét (`TPA_XREF_SEEN`, 01/12).
- **Sổ mẫu cửa** (chuẩn hóa xref X3) = block cửa đối tác → loại / cao / bậu + kiểu theo bề rộng (`XrefNormalizeSettings.Doors`), nhớ ở file tổng, dùng chung mọi tầng.
- **Cập nhật xref** (người dùng 02/12: "thêm nút sáng nếu xref cần cập nhật") = ghi các sửa cửa làm trên hình triển khai (đang nhớ ở file tổng) vào file xref — `TPA_XREF_UPDATE`, Core `XrefDoorEdits`.
- **Bộ dữ liệu chung / icon Đồng bộ** (người dùng 03/12: "file tổng và các file xref luôn có 1 bộ dữ liệu chung") = tầng, lưới, ⚙, kiểu… giống nhau trong mọi DWG của dự án, mỗi file mang đủ một bản (`TPA_SHARE`) — spec `project/project-share.md`.
- **Cụm chép** (người dùng 02/12: "copy nguyên mặt bằng trích đoạn ra và làm việc tự do") = cụm hình triển khai người dùng COPY → bộ riêng cùng phòng (`RoomDeploy.Views`, Core `DeployCopies`) — spec room-deploy "COPY cụm hình".
- **Loại cửa** (nhóm: cửa đi / cửa sổ / vách) ≠ **kiểu cửa** (D1, D2…).
- **Triển khai** = bộ bản vẽ chi tiết MỘT phòng (tab Bản vẽ), không phải "triển khai" phần mềm. Phát hành phần mềm = "phát hành".
- **Tiêu chuẩn** (⚙) = hồ sơ theo ISO lưu trong bản vẽ (layer, vật liệu, chữ…); thiết lập của một công cụ đặt cạnh công cụ đó, không vào Tiêu chuẩn.
- **Cập nhật** (tool) = tải bản mới; **⟳ vẽ lại** = sinh lại hình từ dữ liệu trong bản vẽ.
- **Mật độ hatch** (người dùng chỉnh) ≠ **tỉ lệ hatch** (số AutoCAD dùng, tool tự tính từ mật độ + tỷ lệ bản vẽ).
- **Tường tự do** (`Wall.Outline`, `WallFree`) = tường có hình bất kỳ (người dùng kéo xiên, thêm đỉnh / nét đối tác vát), không gắn kiểu; ≠ tường chuẩn (hai mặt song song, có kiểu T…).
- **Hút layer** (người dùng 07/12: "click chọn nét để hút layer") = bấm nét / block mẫu, tool lấy LAYER của nó làm layer cần chuẩn hóa (nhiều layer được, nhớ trên máy — Core `NormalizeLayers`). **Quét chọn** = quét vùng kiểu AutoCAD; chỉ đối tượng trong vùng quét VÀ đúng layer đã hút mới được chuẩn hóa (`NormalizeScope`).
- **Nhóm cửa** (chuẩn hóa, V7b) = các cửa đối tác sẽ thành cùng MỘT kiểu cửa (một mã) — tool tự chia theo mẫu + bề rộng, người dùng thêm / bớt bằng quét (Core `XrefDoorGroups`). **Cụm nét** = các nét rời sát nhau (≤ 50 mm) tool coi là một cửa (`XrefDoorClusters`). **Nhãn ảo** = chữ "mã · rộng×cao" hình tạm cạnh từng cửa lúc duyệt nhóm.
- **Block đối tác mở tại chỗ** (V7c, người dùng 07/12: "tool tự mở tại chỗ") = block mặt bằng của đối tác được tool lấy nội dung ra Model để chuẩn hóa rồi đóng lại, GIỮ TÊN — trong code là block nhóm loại "đối tác" (`GroupBlockGroups.Partner`, Cad `PartnerBlockSpaces`, lệnh `TPA_BLOCK_OPEN / _DONE`); khác **block tầng** (tool tự đặt tên, gắn tầng + lưới). Spec `project/normalize.md` mục 4.
- **Thanh Đang chuẩn hóa** = 3 icon ở đầu palette khi có tab xref mở để chuẩn hóa: ✓ Xong · Dọn ngoài vùng (tên cũ: Phạm vi) · ✕ Hủy.
