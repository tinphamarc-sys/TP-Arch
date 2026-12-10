# 10/12 — Claude — Bảng cửa: bố cục theo ảnh + Cấu tạo cửa

Nhánh `claude/bang-cua-cau-tao` (nền main cdd0ce0). Spec: `docs/specs/project/door-board.md` (B7, B8, mục "Bố cục + Cấu tạo").

## Yêu cầu
Người dùng (2 ảnh: bảng 3 ô cửa trên khung A3, nét hướng mở): bố cục như ảnh, 4 cạnh bảng cách đều khổ A3 3000, chuẩn hóa nét grid, dời ký hiệu cos ra ô ngoài, chuẩn hóa nét
hướng mở đang thưa; mini panel cửa có phần mở rộng đề xuất mẫu cấu tạo cửa thông dụng VN, lên hàng CẤU TẠO của bảng, sửa tự do.

## Chốt (hỏi từng câu)
- Cấu tạo gắn **theo mã cửa** (mọi cửa cùng mã — cửa tool vẽ, xref, nền đối tác).
- Danh sách mẫu = **có sẵn + mẫu của tôi** (nút ☆, nhớ trên máy).

## Đã làm
- Core: `DoorBoardRules` Margin 30, LabelWidth 28, LevelInset 3,5, AxisLinetypeFactor 0,5 (nét sàn mang Scale); `DoorSamples.SwingLinetypeScale` + `BlockStyleVersion`;
  `DoorBuildSet` / `DoorBuildRules` (Get / Set / ParsePresets / Merge / AddMine / RemoveMine / NameOf / Rename). Test `DoorBoardsTests` (lề 4 cạnh, cos trong cột nhãn),
  `DoorBuildsTests` (8, gồm file mẫu thật).
- Cad: `DoorBuildStore` (NOD `TPA_DOOR_BUILDS`).
- UI: `TPArch.UI.QuickPanel.DoorBuildBox` + `DoorBuildEditor` (ô mẫu + ô chữ + ☆), đặt trong `PanelMore` "Cấu tạo" ở `DoorQuickPanel` (Walls) và `PartnerOpeningQuickPanel` (Project).
- Lệnh: patch `Construction` qua lệnh sửa cửa sẵn có (`WallCommands.WriteConstruction`; lệnh cửa xref ghi trước `ApplyXrefDoors`) — một bước UNDO.
- Bảng: `DoorReader.Build` (theo mã, thiếu → kiểu cửa); `DimRegionWatcher` theo dõi thêm NOD cấu tạo; nét sàn lên layer nét trục; nét đứt hướng mở block mẫu dày hơn.

## Kiểm
- `dotnet test` 2164 xanh; build 2021 + 2025.
- AutoCAD 2021 riêng trên bản sao KIMTON (script k6): bảng xref D5793 — khung bảng lệch khung A3 3000; nét sàn A_Grid lts 50; LWPOLYLINE hướng mở trong `DA_CUA_D101_MD` lts 12,5;
  ghi NOD cấu tạo theo mã (D101…S5) rồi vẽ lại → MText hàng CẤU TẠO đúng chữ.
- Chưa kiểm (cần chuột): mini panel, ☆, U → F 1620–1627.

## Soát (ui-reviewer + cad-api-reviewer)
- UI: ô "Chọn mẫu" mờ khi không có mẫu, lề ô, tooltip hoa chữ đầu, ẩn Cấu tạo khi cửa tool chưa có mã (`HasBuild`).
- API: `DoorBoardsStale(xrefToo)` — bảng chỉ cửa xref cập nhật khi dữ liệu bản vẽ ghi; `DoorQuickPatch.Queue` gộp cấu tạo với sửa kế tiếp; `DoorBuildStore.Set` không ghi đè
  bản ghi của tool mới hơn; panel đối tác cảnh báo cửa chưa mã; đổi mã cửa xref → `DoorBuildStore.Rename`.

## Còn
- Đổi mã kiểu cửa tool vẽ (bảng kiểu cửa) chưa mang cấu tạo theo.
- BC2 mini panel bảng.

## Lượt 2 (cùng ngày)
- Ảnh Enhanced Attribute Editor: TEN của ký hiệu cos trong bảng cao 200, Width Factor 0,7 (`DoorBoardRules.FloorNameHeight / FloorNameWidthFactor`, đặt trên bản chèn — block cos chung
  giữ nguyên); ký hiệu nâng `LevelLift` 1,2 mm giấy. AI thử AutoCAD 2021 (script k7): chèn cách nét sàn 120, chân chữ cách 81; ⟳ giữ nguyên 27728 đối tượng; cos mặt cắt 1/25 vẫn 62,5 / 0,8.
- Người dùng: "bổ sung thêm thư viện mẫu cấu tạo cửa … hệ slim, gỗ cánh phẳng … đa dạng đủ loại" → `standards/door-builds.json` 65 mẫu, tên "Nhóm · tên".

## Lượt 3 (3 ảnh: mẫu cos, nút vị trí cửa, MOVE cửa bị cấm)

- Người dùng: "ý tôi là chỉnh model ký hiệu tương tự hình 1 chứ không phải là move hở lên như hình 2" → bỏ `DoorBoardRules.LevelLift`; đo ảnh mẫu block COS / TEN
  (tam giác cao 1,634 làm thước): vạch cos ≈ 3,96 → 4,0, gạch đứng ≈ 7,25, cos y 5,0, tên y 0,55. Sửa MẪU dùng chung `LevelMarkTemplates` (mục 31 — mọi nơi cùng đổi).
- "Cửa không thể chỉnh vị trí các nút phía mở – giữa – phía kia, cũng không dời tay được": gốc 1 — `PlanShapes` lấy `sample.Depth` (cả khoảng trống từ mặt tường tới khuôn)
  → spare = 0 → nút không đổi; cánh / cung giữ ở mặt tường nên tách khỏi khuôn. Sửa: `PlanBody` (thân trong tường), `PlanShift`, dời CẢ hình; `FromBlock` dời trả cả hình.
  Gốc 2 — `OpeningSync.Apply` chỉ lấy station khi dời, bỏ phần dời ngang (ngưỡng bề dày/2 + rộng cửa) → kéo về. Sửa: `OpeningDepth.TryMove` → `WallOpening.Depth`
  (trường mới, có mặc định → không tăng version); ra xa hơn nửa bề dày → `Detached` → `WallCommands.Sync` dựng cửa tự do (`FreeDoor.CreateNew` + `RenderFreeDoor`, tâm =
  neo cũ + véc-tơ dời). Ký hiệu tham số / block tự vẽ: cả ký hiệu lệch theo `Depth`; hàng nút ẩn khi không có mẫu mặt bằng (`ShowPlacement`).
- Test 2171 (thêm `OpeningDepthTests` 7 ca; sửa 2 test cũ theo luật "cánh theo khuôn"). Build 2021 + 2025.
- AI thử AutoCAD 2021 (k9: LINE → TPA_WALL_FROMCURVE → TPA_OPENING_ADD → MOVE → TPA_OPENING_SYNC; k8: bảng cửa trên bản sao KIMTON): đúng như HANDOFF.
- Chưa làm: cảnh báo "chỗ giao cắt vào cửa" ở ảnh 4 (luật nối tường, cần file để tìm gốc).

## Lượt 4 (3 ảnh: bảng cửa "Vùng quét không có cửa", D301 Giữa "chưa khả dụng", ⇕ làm cửa văng khỏi tường; cung mở nét đứt)

- Ảnh 1: cùng lỗi PR #99 (`DoorsIn` bỏ cửa xref khi quét Window / quét qua ký hiệu) — PR #99 chưa vào nhánh này → merge `origin/claude/bang-cua-quet-xref` (xung đột chỉ
  docs, giữ cả hai).
- Ảnh 2: mẫu chuẩn hóa từ block đối tác giữ khoảng trống tới mặt tường; luật lượt 3 kéo "Phía mở" sát mặt → cửa đối tác tự xê dịch, nút đang sáng bấm lại không có tác dụng.
  Sửa: `DoorSamples.PlanTop` — Phía mở = như mẫu; `DoorSamples.Place` (lệnh + patch nền đối tác + panel) bỏ khoảng trống khi bấm nút; panel `AtButton` không sáng nút khi
  mẫu còn khoảng trống. `OpeningDepth.Current` theo cùng luật.
- Ảnh 3: `Transformed` FlipY mặt bằng lật quanh y = 0 → khuôn ra ngoài tường, cánh vào trong. Sửa `FlipPlan` (lật thân quanh giữa chính nó; chỉ thân → quanh giữa thân;
  cung trong tường / không thân → quanh mặt tường để trả lại).
- Cung nét đứt: `AddSample` bỏ cờ `Hidden` của nét mẫu → block cửa nét liền (bảng cửa thì giữ). Sửa: `OpeningSymbol` / `OpeningLocalSymbol.HiddenLines / HiddenArcs`,
  `DashScale` vào tên block; `WallRenderer.EnsureOpeningBlock` nét khuất ⚙ + lts `SwingLinetypeScale` (cửa trên tường theo tỷ lệ tầng, cửa tự do tỷ lệ mặc định).
- Test 2174 (+3: `Placement_Button_Drops_The_Sample_Gap…`, `Plan_Flip_Keeps_The_Door_In_The_Wall`, `Dashed_Swing_Arc…`; sửa 3 ca theo luật mới). Build 2021 + 2025.
- AI thử AutoCAD 2021 (k10): tường 8000 + block đối tác (khuôn y −40…40, cung HIDDEN) → TPA_XREF_DOORS → block `DA_CUA_D3_…`: khuôn giữ y −40…40, cung `ACAD_ISO02W100`
  lts 6,25. Nút vị trí / lật cần chuột → F 1635–1638.

## Lượt 5 (11/12, ảnh: "khi move bảng xong ⇒ chọn cấu tạo chữ vẫn nằm chỗ ban đầu")

- Dựng lại (k11 / k13 trên bản sao KIMTON): MOVE cả bảng → `FollowMove` đúng; MOVE riêng một khung → khung đầu (`s0/frame`) đứng yên → không theo → chữ cấu tạo mới của khung đã
  dời vẽ theo gốc cũ (đúng ảnh). Thêm: dời 2 / 3 khung kể cả khung đầu → "đa số mục" đạt → cả bảng ghim gốc mới, kéo theo khung không dời.
- Sửa: Core `DoorBoardPart.Sheet` / `Translate`, `DoorBoard.SheetShifts` (+ `ShiftOf` / `AddShift`, khóa JSON chỉ ghi khi có), `DoorBoardRules.ApplySheetShifts`; Cad
  `DoorBoardService.FollowSheets` (từng khung: khung lệch + đa số mục khung lệch cùng vectơ → độ dời riêng); `FollowMove` chỉ khi mọi khung cùng dời. Dấu nội dung tính ở gốc 0,
  không cộng độ dời → dời không làm "đổi nội dung" (mục 33).
- Test 2175 (+1). Build 2021 + 2025. AI thử k13: dời khung 2 −300000 → chữ D104–D106 ở y −368215, khung 1 / 3 giữ −68215; dời cả bảng +100000 → mọi chữ v2 theo.

## Lượt 6 (11/12, ảnh: "đổi cửa trong minitab rồi nhưng trong bảng không thay đổi" — mẫu mặt đứng D102 xref)

- Đọc code: mini panel cửa xref → `ApplyXrefDoors` → `SyncDoorBoards` → `Render`; bảng đọc cửa xref đã áp sửa chờ ghi (`XrefModels.Read` + `XrefDoorEdits.Apply`) → có mẫu. Mục "md"
  của D102 đổi nội dung nhưng hình hiện tại lệch vân tay (khung đã dời mà bảng không theo — lỗi lượt 5) → coi là sửa tay, giữ hình chữ nhật cũ. Cùng gốc lượt 5.
- Thêm: chữ / hình bản cũ vẽ ở gốc cũ sau khi người dùng đã dời (lạc chỗ) → khi ghim khung / bảng, mục còn đúng chỗ tool vẽ ở gốc cũ được dời theo (`DoorBoardService.Pin`).
- AI thử k14: dời khung 1 nhưng chừa chữ cấu tạo → đổi cấu tạo → ⟳: D101–D103 về khung mới với nội dung mới, khung khác giữ.

## Lượt 7 (10/12 khuya, nhánh `claude/mau-cua-chu-hatch`): mẫu cửa giữ chữ / ký hiệu, khoét hatch theo đố, ô Cấu tạo đè chữ

- Ảnh 1–2 (cửa lùa: chữ "FIT", mũi tên ↔ xám, hatch kính phủ qua đố vẽ bằng nét đơn): "quét chọn cửa thì giữ lại chữ và ký hiệu của người dùng"; "tự tính toán xóa hatch
  nằm chồng lên đố cửa khi chọn cửa từ bản vẽ trong minitab". Gốc: `DoorSampleReader` bỏ mọi chữ / leader, không đọc solid / bề rộng PLINE; hatch giữ nguyên biên.
- Core: `DoorSampleShape.Text / TextHeight / Note / IsText / IsSolidFill` (khóa JSON mới, chỉ ghi khi có — mẫu cũ không đổi); `Normalize` / `FromBlock` giữ chữ (MD / MC),
  `Bounds` bỏ chữ, `Transformed` lật giữ góc chữ; `ClipHatches` + `FrameStrips` (cặp đoạn song song ≤ `MaxBand`, ô góc dải đứng × dải ngang) — chỉ lúc quét;
  `UnknownPatterns` bỏ SOLID; `MirrorAboutY`; `DeployDoorBlock.Texts / MirroredContent` (+ `_L`), `DoorContentHash` thêm chữ (chỉ khi có — block cũ không dựng lại);
  `DoorBlockInfo.Mirror`.
- Cad: `DoorSampleReader.Read(…, notes)` — TEXT / MTEXT (tâm khung bao, cao × hệ phóng, góc đọc xuôi khi block lật), ATTDEF bỏ, thuộc tính hiện của bản chèn, Leader / MLeader
  bung (`Explode`, giải phóng), Solid → SOLID, đoạn PLINE có bề rộng → hình thang / tam giác SOLID. Picker + `DoorBlockRecords.Edited` dùng notes; ký hiệu cửa đối tác giữ cũ.
  Project `ViewRenderer.DoorText` (DBText canh giữa / MText nhiều dòng, layer chữ ⚙); `DoorBlockSync` lật trả block `_L`.
- Ảnh 3 (ô Cấu tạo "lỗi hiển thị"): chữ nhắc "Chọn mẫu" luôn hiện đè tên mẫu còn chọn (đặt lại SelectedItem trong setter không về trống). Sửa `DoorBuildBox`: chữ nhắc chỉ hiện
  khi ô trống (DataTrigger), chọn xong ô tự trống (Dispatcher Background).
- Test 2184 (+9 `DoorSampleNotesTests`). Build 2021 + 2025. AI thử AutoCAD 2021 riêng: plugin thử `TPTEST_DSR` (scratchpad, không vào repo) vẽ khung 2000 × 2400 + đố 2 nét
  + hatch ANSI31 + TEXT / MTEXT / solid / PLINE mũi tên / leader / dim / block có thuộc tính → không notes 6 hình (như cũ), notes 13 hình, dim bỏ; mẫu W 2000 H 2400, hatch
  2 ô 4 560 000, chữ đúng chỗ. Chưa kiểm bằng chuột → F 1641–1645.

## Lượt 8 (10/12 khuya, cùng nhánh): chọn mẫu cửa có hatch chạy quá lâu

- Người dùng: "phần quét chọn cửa trong minitab cửa, đối với những cửa có hatch … tool xử lý quá nặng, load quá lâu". Đo (test tạm): khung vẽ 6 / 10 nét song song → `Normalize`
  6,8 s / 78 s. Gốc: `FrameStrips` sinh một dải cho mọi CẶP nét song song ≤ 150 + ô góc mọi cặp dải đứng × ngang → hàng nghìn chữ nhật chồng nhau; `PolygonBoolean` (ô lưới
  1000 mm) xét cặp cạnh O(E²) trong vài ô.
- Sửa Core `DoorSamples`: bỏ cặp nét có nét ở giữa chạy suốt phần chồng (hợp không đổi); `MergedRects` gộp mọi dải thành ít chữ nhật rời nhau (nén toạ độ, cộng dồn 2 chiều);
  hatch hẹp ≤ `MaxBand` (hatch nhôm tiết diện khung) không khoét — trước bị xóa nếu nằm trọn trong dải. Đo lại: 10 nét 2 ms, 20 nét 15 ms, 40 nét 26 ms; còn 5 chữ nhật cắt.
- Test 2185 (+1 khung 20 nét + đố 10 nét, kiểm diện tích + hatch nhôm còn, dưới 3 s). Chưa kiểm trong AutoCAD → F 1646.

## Lượt 9 (11/12, cùng nhánh): bấm cửa khựng + cửa trên mặt cắt khác mẫu

- Người dùng (ảnh D402 trên MẶT CẮT A): "bấm vào cửa bị khựng lag mới load được minitab … model cửa trên bản vẽ không giống cửa trên minitab". Thử trên bản sao file KIMTON T4
  (từ .bak, xref chép theo đường dẫn tương đối) bằng AutoCAD thử riêng + plugin đo (bấm bằng SetImpliedSelection, lấy mẫu ngăn xếp).
- Khựng: `XrefModels.Read` mỗi lần bấm (2 lần) đặt tường cho 38 bản chèn, chép JSON cả mẫu cửa (~0,5 s). Sửa: `CopyKeepingSamples` + `ReadShared` (nhớ theo
  `db.UnmanagedObject`, sự kiện chỉ đếm; `doc.Database` trả wrapper mới mỗi lần → khóa theo đối tượng không bao giờ trúng). Bấm: 1,1–1,8 s → ~15 ms code tool.
- Cửa khác mẫu: log tạm cho thấy cả hình A–D "giữ nét sửa tay" — mọi nét lệch (59865, −99179) trừ 2 chữ tên hình lệch thêm ~14 mm → `Uniform` trả null → không nhận dời nguyên.
  Sửa: đa số ≥ 3/4 (gom ô lưới O(n)), dấu `|door1112` để bộ có cửa theo mẫu vẽ lại một lần. Sau đồng bộ: `DA_CUA_D402_MD` 13 nét trên mặt cắt + bảng cửa.
- Đọc xref trong `ReadDeploySource` cũng qua `ReadShared` (bộ trên xref: 190 → ~35 ms mỗi lần xét).
- Test 2187 (+2: Uniform đa số / hai nhóm / xoay / mép ô; Place giữ mẫu không chép). Build 2021 + 2025. Chờ thử F 1647–1649.
