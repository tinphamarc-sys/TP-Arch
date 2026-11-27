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

## Chưa làm / chờ người dùng

- Block nhóm `{DA}-{VITRI}-{NHOM}` chưa tự đổi tên khi đổi Mã dự án.
- Chưa thử trong AutoCAD: F 1068–1074.
