# 23/12 — Claude — Đặt đồ nội thất tự do, phần 1

Nhánh `claude/dat-do-noi-that` (nền main 349c0de, sau PR #154). Người dùng duyệt demo rồi bảo "bắt đầu code".

## Đã làm

- Core: `Interior/FurniturePlacement.cs`, `Interior/FurnitureDims.cs` + test `FurniturePlacementTests`; tách `OpeningPlacementSolver.SnapInGap` (cửa chạy y như cũ), `RawWallIndex.Segments`; bỏ `FurnitureRules.SnapToWall`
  (đã thay). Bảng Phím tắt ghi thêm "Đồ nội thất" cho Lật, Xoay, Gõ số, 1–5.
- Chuyển xuống lớp chung: `DimInputBox` (UI), `RawLines`, `ScreenPoints`, `JigSketch` (Cad). Module Tường gọi lại đường mới.
- Module Nội thất: `FurnitureSceneReader`, `FurniturePlaceJig` (thay `FurnitureJig`), `FurnitureDimsHost`, vòng lệnh + Tab, `QuickEdit` (dời số, lật gương, xoay quanh tâm, đổi cỡ giữ chạm), panel 304 px, `FurnitureSwatch` (UI).
- Triển khai phòng: dấu nguồn thêm trạng thái lật của đồ (chỉ món đang lật — bộ cũ không phải vẽ lại).

## Kiểm

- `dotnet test tests/TPArch.Core.Tests`: 2842 xanh. Build AutoCAD 2021 + 2025 xanh.
- Lật gương + xoay quanh tâm: chạy thử `TransformBy` trong accoreconsole 2021 (file trống riêng) — sai lệch 0, chỗ chiếm giữ nguyên.
- Mini panel: dựng hình ngoài AutoCAD (đặt / sửa) — bố cục đúng.
- CHƯA thử trong AutoCAD: rê, phím, ô số, số đo ảo (F 2071–2086); chưa đo thời gian trên file lớn (log "Đọc cảnh đặt đồ").

## Lưu ý cho AI sau

- Người dùng nên thử lại nhanh Đặt cửa (Tab, W, 1–5): phần vẽ hình tạm / ô số vừa chuyển chỗ.
- Còn lại của "Quy trình gọn" (hàng chủ đề, ★, thư viện, 3 mặt, tay nắm giữa có hút, nút "Áp cho N món") nằm ở 2a trở đi — xem "Ghi chú phần 1" trong spec.
