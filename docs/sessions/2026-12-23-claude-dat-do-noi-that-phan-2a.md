# 23/12 — Claude — Đặt đồ nội thất, phần 2a đợt 1

Nhánh `claude/dat-do-noi-that` (PR #155, chung với phần 1). Người dùng: "làm tiếp".

## Đã làm

- Core: `FurnitureCatalog`, `FurnitureFigures`, `FurnitureLibraryRules` (mới); `tpa.furniture` v2 + migration; hút theo độ cao, tim cách tường bên, khoảng trống trước (`FurniturePlacement.FrontRoom`); thuộc tính ẩn MA / CAO / CACH_SAN;
  phím `ToolActions.Library` (T), `Skip` (N).
- Module Nội thất: `FurnitureDisk`, `FurnitureTiles`, viết lại `FurnitureQuickViewModel` + `FurnitureQuickPanel` + `FurnitureQuickPanelHost`; lệnh Đặt có danh sách lần lượt, tự đổi mục theo phòng; lệnh sửa nhận từng số riêng + nút phạm vi.
- UI chung: `FurnitureViewsPreview` (ba mặt), `PanelMore.Group / SetOpen / OpenChanged`, `Collapse.SetOpen`, `QuickPanelWindow.EscapePressed` (panel khác không đổi cách chạy).

## Kiểm

- `dotnet test`: 2862 xanh. Build 2021 + 2025 không lỗi.
- accoreconsole 2021 (file trống riêng): tạo đủ 40 block, chèn, ghi / đọc lại dữ liệu, 6 thuộc tính ẩn — khung bao đúng rộng × sâu (bàn ăn, bàn làm việc rộng hơn vì tính cả ghế, như cũ).
- Panel dựng ngoài AutoCAD: đặt, Nâng cao, Thư viện + lần lượt, đang sửa — bố cục đúng.
- CHƯA thử trong AutoCAD: F 2087–2106. Chưa đo thời gian rê với vùng trống trên file lớn.

## Lưu ý cho AI sau

- Bộ dựng ảnh / chạy thử ngoài AutoCAD PHẢI trỏ `TpaFolder` sang thư mục giả (`_localOverride`, `_documentsOverride`) — không thì ghi vào thư mục TP Arch thật của người dùng.
- Việc để đợt 2: spec, mục "Ghi chú phần 2a đợt 1".
