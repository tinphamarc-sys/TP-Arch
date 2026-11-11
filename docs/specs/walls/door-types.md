# Kiểu cửa có tên (R2c, ADR-0007)

Trạng thái: **đã viết code, chờ build**.

## Mục tiêu

Như Revit: cửa thuộc một **kiểu** có mã (D1, D2, S1…). Đặt cửa chỉ cần chọn kiểu; sửa kiểu một lần → mọi cửa cùng kiểu đổi theo.
Mã kiểu = số hiệu ghi trên cửa (`WallOpening.Name`) → thống kê cửa theo kiểu (R6).

| Thuộc KIỂU (`DoorType`) | Thuộc TỪNG cửa (`WallOpening`) |
| --- | --- |
| Mã, mô tả, loại (Cài đặt), kiểu ký hiệu, B × H, cao đáy, chi tiết vẽ / model thư viện (`OpeningStyle`) | Tường chứa, vị trí (station), bản lề, hướng mở |

## Dữ liệu

- `DoorType { id, code, description, doorTypeId, symbol, width, height, sillHeight, style }`, bộ `DoorTypeSet { types[] }` trong NOD
  `TPA_DOORTYPES`, `tpa.doortypes` v1 (`Core/Walls/DoorTypes.cs`).
- `WallOpening.typeId` (Order 12, bỏ trống khi rỗng); `OpeningTemplate.TypeId`. Rỗng = cửa cũ hoặc "thông số riêng".
- Bộ mặc định (bản vẽ chưa lưu): D1 cửa đi 1 cánh 900, D2 2 cánh 1400, DT cửa trượt 1800, S1 cửa sổ 1200×1400 đáy 900, L1 lỗ thủng 800;
  Id cố định `dt-default-<mã>`; loại lấy theo Cài đặt (`DoorTypeRules.CategoryFor`).

## Thao tác

- Tab Cửa › **Kiểu cửa**: **bấm = chọn kiểu + đặt cửa NGAY** (người dùng chốt 11/11, lệnh chờ qua khoảng nhấp đúp); nhấp đúp / ⚙ Kiểu cửa… = bảng `TPA_DOORTYPES` (danh sách + mã / mô tả + tóm tắt;
  "Thông số cửa…" mở lại bảng Thông tin cửa có sẵn). Kiểu đang có cửa dùng không xóa được. Lưu → mọi cửa cùng kiểu cập nhật trong một
  transaction; đổi bề rộng giữ khoảng cách tới nách gần (`ResizedCenter`); tường không còn hợp lệ → bỏ qua tường đó, báo trên dòng lệnh.
- **Chèn cửa**: KHÔNG còn bảng Thông tin cửa lúc đầu — mini panel cạnh con trỏ (ô kiểu + dòng B × H, phím Space / ↑↓ / K / G / T / Enter);
  đổi kiểu = cửa đang rê đổi ngay. Gõ T = bảng Thông tin cửa → nếu thông số khác kiểu thì cửa đó là "thông số riêng".
- **Bấm chọn cửa** (không lệnh): watcher nhớ vị trí con trỏ (PointMonitor); chọn 1 tường mà con trỏ đang trên ô cửa / vùng cánh → mini
  panel cửa: đổi kiểu, ⇆ lật bản lề, ⇅ mở vào / ra, ✥ dời (TPA_OPENING_EDIT cho đúng cửa đó), xóa. Mỗi thay đổi = lệnh
  `TPA_OPENING_QUICKEDIT` (một bước UNDO, giữ lựa chọn).
