# 2026-11-27 — Claude Code — nét trục pline, block trục tại 1-A, tên block theo mã dự án

Nhánh `claude/truc-pline-ma-du-an` (từ `main` sau PR #57, bản 0.3.4).

## Người dùng yêu cầu (kèm ảnh BEDIT block `TPA_TRUC_3_…`, EATTEDIT `TPA_BONG_TRUC_…`)

"chuyển nét trục thành pline, các block đổi tên TPA thành mã kí hiệu dự án, tọa độ điểm đặt lưới là giao giữa trục 1 và A".

## Đã làm

- Core `Geometry/CurveBulges` (+ 3 test): Curve2 → đỉnh polyline có bulge (thẳng / cung / tròn trọn vòng 2 nửa cung khép kín).
- `EntityFactory.CreateCurvePolyline`; `GridRenderer.FillAxis` / `DrawPlain`: nét trục + đường gãy = Polyline (`Plinegen`).
- Block trục đặt tại `PlacedGrid.FirstNode()` (1-A, như block neo), xoay theo góc lưới (`PlaceAxis`); sửa trục vẫn đo bằng vân tay nên không ảnh hưởng đồng bộ.
- Mục thử F 1068–1070; spec grid-v2 mục "Nét trục = pline".

## Tên block theo mã dự án (người dùng chốt 2 câu: mọi block kể cả thư viện; tự đổi tên hết)

- Core `Interop/ToolBlockNames` (+ test), `ProjectInfo.PastCodes`; Cad `ToolBlocks.Code / Real / Find / Is / Normalize / RenameAll`; ~30 file chuyển sang dùng chúng (tạo, tìm,
  nhận block; bộ quét đối tác; nhận nuôi; thư viện cửa / đồ / ký hiệu cos). Đổi tên hết ở `ViewRenderer.UpdateAll` (⟳) và `ProjectService.Write` khi Mã dự án đổi. ADR-0023.
- Bộ soát cad-api-reviewer: bản đầu nhận MỌI mã → sẽ đổi tên / XÓA block người dùng (`CAY_TRUC_DAO`…) — sửa: chỉ `TPA` + mã đã biết; mã có `_` → `-`; `AlreadyMine`,
  `FurnitureAdopter`, `DoorBlocks.BlockFile` theo tên gốc; không cảnh báo lặp; không đổi tên lúc BEDIT / REFEDIT; bỏ dò cả bảng block. Tự thấy thêm: lưu dự án lần đầu →
  mã mặc định DA thành mã cũ.

## Lượt 2: trục = Polyline (người dùng chốt 3 câu, ADR-0024) + block nhóm đổi tên theo Mã dự án

- Ảnh thử: block trục tên `20_TRUC_B_…` (đổi tên theo mã chạy). Người dùng: "trục này hoàn toàn là pline không còn là block nữa".
- Câu 1 grip tool như hiện nay; câu 2 bóng giữ block; câu 3 (hỏi lại cho rõ) sửa thành hình khác → giữ hình người sửa, mang BIM, lưới theo hai đầu nét.
- Core `GridAxisPolyline` + `GridAxisSync.ApplyEnds` / `Refused` (test), `GroupBlockNames.RenameCode`; Cad `GridAxisCarrier`, `GridRenderer` (Polyline, Hand, Follow, dọn đường gãy),
  `Fingerprints` (Hình); module: `GridAxisEditSync`, `GridAxisPartnerApplier` (Straighten), grip / chọn / gói nhóm / trích đoạn / kịch bản / dựng lưới từ nét / gán tường / nhận nuôi.
- Bộ soát cad-api-reviewer: 6 lỗi (xóa nhầm nét trục khi dựng lưới từ nét CAD, đường gãy thành tường / nhận nuôi, đường gãy mồ côi, nét sửa tay không theo lưới,
  xóa nhầm Polyline sau khi dán) + rủi ro — đã sửa. Tự thấy thêm: nét sửa tay bị dời thêm một lần ngay sau khi nhận sửa (xóa mốc `Tool`).

## Lượt 3: ảnh thử triển khai phòng (sửa lỗi)

- Nét đứt bao phòng (trích đoạn WC) không cách đều tường → gốc: `WallMargin` = tường dày nhất cho mọi cạnh. Core `DeployWallFaces` (mặt ngoài hoàn thiện từng tường giáp cạnh)
  + `DeployMarkupRules.OffsetEdges`; dùng ở nét đứt mặt bằng gốc và đường bao mặt bằng phòng triển khai.
- Lần triển khai đầu mặt cắt không qua cửa mà đường cắt (qua ký hiệu) đi qua → gốc: chưa dời ký hiệu thì cắt giữa phòng + bộ dựng mặt cắt trước khi vẽ ký hiệu.
  `PlannedElev` tính chỗ ký hiệu trước; `CutKey` theo chỗ đã vẽ; ô xem trước bảng cũng cắt qua đó.
- Mặt cắt C không có nét thấy tường → mặt cắt chưa từng vẽ tường KHÔNG bị cắt trong tầm nhìn; thêm hai mép đứng nét thấy.
- Thử lại: cạnh dưới P3 vẫn dính tường → đọc file thử (Core Console, bản sao): tường bao 12 m (closed, căn trái) không vào bộ vì lọc theo ĐỈNH trong khung phòng ± 3 m.
  Core tính đúng 215 mm khi có tường (test tạm với dữ liệu thật). Sửa: `Polyline2.TouchesBox` (đoạn cắt khung) cho gom tường + dấu dầm / sàn.
- Test `DeployWallFacesTests` (5). Core 1475 đạt, build 2021 + 2025 đạt.

## Lượt 4: sắp xếp khung tên thẳng hàng (người dùng chốt 5 câu)

- Ảnh: đổi khổ một khung của bộ triển khai → các khung khác đứng yên (đúng mục 29 cũ) nên lệch đáy, khe không đều. Người dùng chốt: cả hàng của bộ xếp lại, kể cả khung
  đã dời; thẳng đáy; ô "Khoảng cách khung" (mm thật, nhớ trên máy); quét chọn nhiều khung → mini panel nút Sắp xếp; hình trong khung đi theo khung.
- Core `SheetRules.ArrangeRow` / `DefaultGap` (+ test), `ISheetContent.Row`; lệnh `TPA_SHEET_ARRANGE`, `SheetArrangeHost` / panel, tự xếp trong `TPA_SHEET_SETUP`, ô Khoảng cách trên
  mini panel khung tên. AGENTS.md mục 29 ghi ngoại lệ.

## Chưa làm / chờ người dùng

- Chưa thử trong AutoCAD: F 1068–1083.
- Block nhóm đang mở sửa (REFEDIT) khi đổi Mã dự án giữ tên cũ (đổi lần lưu Mã sau).
