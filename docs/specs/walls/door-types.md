# Kiểu cửa có tên (R2c, ADR-0007)

Trạng thái: **đã viết code, chờ build**.

> 14/12: bảng Kiểu cửa nâng cấp thành bảng **Mã cửa** (đếm cửa theo nguồn, xóa / chuyển / dọn mã) — xem `door-codes.md`.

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

## Mini panel cửa dùng chung (người dùng chốt 11/12)

Người dùng (2 ảnh: panel cửa D4 trong file KIMTON_T3_MB và panel cửa xref D305 ở file tổng): "đồng bộ chức năng và giao diện minitab … giống hệt minitab cửa trên file tổng,
nhưng phần điền kích thước rong cao bau dinh đang thừa nhiều ô nhập, sắp xếp gọn lại, 2 minitab này từ giờ giống nhau, sửa hoặc nâng cấp thì tự đồng bộ". Hỏi 2 câu:
- **Gộp chức năng**: giữ cả hai bộ chức năng, gộp thành MỘT bảng gọn, không trùng; thiết lập = icon bánh răng; icon thao tác xếp cạnh nhau trên MỘT hàng (không để một nút chiếm
  cả dòng — nút Loại cửa cũng vậy); icon xoay / lật của ô mẫu xếp dọc dưới thùng rác, hình mẫu thu vào để không đè icon.
- **Kích thước**: 2 ô một hàng — `Kích thước [R] × [C]`, `Bậu / Đỉnh [B] / [Đ]` (đỉnh = bậu + cao; gõ đỉnh thì cao tự tính lại).

Làm: MỘT view `TPArch.UI.QuickPanel.DoorPanel` + ViewModel gốc `DoorPanelModel` (TPArch.UI) cho cửa tool vẽ trong file (module Tường), cửa xref ở file tổng và ô cửa nền đối tác
(module Dự án) — module chỉ nối thao tác vào lệnh của mình. Bố cục: Loại [Cửa đi | Cửa sổ | Ô trống] · Kiểu ⚙ (cửa trong file) · Kích thước · Bậu / Đỉnh · Lanh tô ☑ Đà trên
☐ Đà dưới ⚙ · hàng [Đồng bộ | Riêng] + lật bản lề, mở vào / ra, dời, loại cửa, sửa trong xref … 🗑 · Mẫu cửa 💾 ⇄ · 3 ô mẫu · Trong tường · ▸ Cấu tạo · ▸ Nâng cao (bước kéo,
vữa má). Nâng cấp panel = sửa một chỗ, cả hai nơi đổi theo.

Cửa trong file sửa Loại / Rộng / Cao / Bậu bằng ĐÚNG luật của cửa xref (Core `DoorPanelEdits` → `XrefDoorEdits`): **Đồng bộ** = sửa kiểu cửa của bản vẽ → mọi cửa cùng kiểu
đổi theo (như bảng kiểu cửa; đổi rộng giữ khoảng tới nách gần; đổi cửa đi → cửa sổ thì mã D… → S…); **Riêng** = cửa rời kiểu (giữ mã của kiểu làm mã cửa), chỉ cửa này đổi;
bấm lại Đồng bộ = về kiểu cùng mã (chưa có kiểu mã đó → báo, giữ Riêng). Một lần sửa = lệnh `TPA_OPENING_QUICKEDIT`, một bước UNDO.
