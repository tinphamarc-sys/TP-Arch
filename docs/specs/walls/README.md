# Specs — module Tường (MỘT tab "Shop Tường", đã gộp chức năng MB Tường của sxCAD — chốt 19/10)

Ảnh mẫu: `docs/reference/sxcad-ui/01-shop-tuong.png`, `02-mb-tuong.png`.

## Bố cục tab Shop Tường (chốt 19/10)

Thứ tự theo quy trình làm việc; mỗi thông số nhập MỘT chỗ (nhóm 1–2) dùng cho mọi cách dựng tường.

| Nhóm | Nội dung |
| --- | --- |
| Hàng nút nhanh (luôn hiện) | Lưới trục · Áp tường · Vẽ tường · Chèn cửa · Trim giao · ✔ Cập nhật |
| 1. Thông số tường | Tên, Vật liệu, Bề dày (chọn nhanh 100 / 110 / 200 / 220 / 300 hoặc gõ), Vẽ từ (trái / tim / phải), hatch, chiều cao |
| 2. Trát tường | 4 mặt (mặc định thu gọn) |
| 3. Dựng tường | Lưới trục… · Áp tường lên lưới / tim (LUÔN giữa tim) · Vẽ tường · Line/pline → Tường |
| 4. Sửa tường | Chọn tường sửa · Xóa · lệch tim (Khoảng lệch + Lệch trái / Tim / Lệch phải) · ✔ Cập nhật · Trim giao + tự trim (mặc định thu gọn) |
| 5. Lỗ mở – Cửa | Chèn, Sửa, Lật, Xóa, Thư viện cửa, Thay / Đồng bộ cửa |
| 6. Thống kê / Ghi chú | Thống kê tường T1..Tn, ghi chú, dim tường / tường bao / theo trục, xuất KL (bước sau / P4) |
| 7. Mặt cắt / 3D | P5 |

"Chèn cấu kiện khác" (sxCAD MB Tường) chuyển sang tab Cấu kiện (P3). Ribbon: panel "Tường" có thêm Lưới trục, Áp tường.

| Spec | Giai đoạn | Trạng thái |
| --- | --- | --- |
| [wall-data.md](wall-data.md) — mô hình dữ liệu Wall, lưu XRecord | P1 | **Đã duyệt** |
| [wall-draw.md](wall-draw.md) — `TPA_WALL_DRAW`, `TPA_WALL_FROMCURVE`, mép trái / tim / mép phải, hatch theo vật liệu | P1 | **Đã duyệt** |
| [wall-finish.md](wall-finish.md) — trát 4 mặt: Trái / Phải (2 mặt đứng), Trên / Dưới (đỉnh / đáy tường, diện tích = dài × dày) | P1 | **Đã duyệt** |
| [wall-edit.md](wall-edit.md) — chọn sửa, cập nhật, xóa, preset; click đối tượng tự nạp thông số | P1 | **Đã duyệt** |
| [wall-types.md](wall-types.md) — kiểu tường có tên T110 / T220: bảng kiểu, tường cùng kiểu đổi theo (R2a) | R2 | Đã viết code, chờ build |
| [door-types.md](door-types.md) — kiểu cửa có tên D1 / S1, mini panel đặt / sửa cửa (R2c) | R2 | Đã viết code, chờ build |
| [wall-schedule.md](wall-schedule.md) — bảng thống kê tường theo kiểu, tự cập nhật; tab Thống kê (R2d) | R2 | Đã viết code, chờ build |
| [wall-grips.md](wall-grips.md) — grip kéo đầu / góc tường, trượt cửa (R2e) | R2 | Đã viết code, chờ build |
| [temp-dims.md](temp-dims.md) — dim tạm khi chọn tường / cửa, gõ số để dời, bước nhảy khi kéo (R2f) | R2 | Đã viết code, chờ build |
| [wall-joins.md](wall-joins.md) — trim giao L/T/X, nối thẳng, nút nhiều tường (giao cột ở P3) | P2 | Build OK 19/10 (nút nhiều tường chờ build) |
| [opening.md](opening.md) — chèn / sửa / xóa lỗ mở, cửa; kiểu ký hiệu; trừ khối lượng | P2 | **Đã duyệt** |
| [niche.md](niche.md) — hốc tường: đặt như cửa + phím V vẽ khung, mini panel rộng / sâu / bậu / cao / đỉnh, lanh tô trên, tường tool + nét CAD | HT | **Đã chốt 7 câu 18/12**, chưa code |
| [plan-walls.md](plan-walls.md) — dựng tường từ lưới trục (nhóm 3 + 4 + 6 của tab Shop Tường): lưới trục, áp tường lên nét tim, lệch tim, thống kê tường, dim | P2 | Lưới + áp tường đã viết, chờ build |
| tag-dim.md — ghi chú, xoay, dim tường, dim tường bao, dim theo trục | P4 | Chưa viết |
| [qto-excel.md](qto-excel.md) — "Bảng tổng hợp khối lượng": XAY, TRA, quy tắc trừ cột / cửa, cạnh cửa | P4 | **Nháp** (từ video 2) |
| model-3d.md — 3D, mặt cắt, ghép tầng | P5 | Chưa viết |

- R6a: [door-schedule.md](door-schedule.md) — thống kê cửa, bảng tự cập nhật sau lệnh cửa, XÂY trừ lanh tô, tường phòng trừ cửa.
- 22/12: [door-free-place.md](door-free-place.md) — Đặt cửa tự do: nét CAD / xref / chỗ trống, 5 ô mã + phím 1–5, hút thẳng hàng / cách nách, Tab 3 ô, W hai mép, bỏ phím mũi tên (spec chốt, chưa code).
