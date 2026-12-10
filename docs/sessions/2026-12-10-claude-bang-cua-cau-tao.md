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
