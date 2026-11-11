# Kiểu tường có tên (R2a, ADR-0007)

Trạng thái: **đã viết code, chờ build**.

## Mục tiêu

Như Revit: tường thuộc một **kiểu** có tên (T110, T220…). Sửa kiểu một lần → mọi tường cùng kiểu đổi theo. Vẽ tường không phải
gõ lại bề dày / vật liệu / trát.

## Kiểu gồm gì — và cái gì KHÔNG thuộc kiểu

| Thuộc KIỂU (`WallType`) | Thuộc TỪNG tường (`Wall`) |
| --- | --- |
| Mã (T110), mô tả, vật liệu, bề dày lõi, hatch, trát 4 mặt (loại, dày, hết / cao) | Đường vẽ, Vẽ từ (trái / tim / phải), lệch tim, cao (theo tầng / tay), tầng, tên T1..Tn, không trim, cửa |

## Dữ liệu

- `WallType { id, code, description, materialId, thickness, hatch, finishes }`, bộ kiểu `WallTypeSet { types[] }` lưu trong NOD
  `TPA_WALLTYPES`, kiểu dữ liệu `tpa.walltypes` v1 (`Core/Walls/WallTypes.cs`).
- `Wall.typeId` (Order 19, bỏ trống khi rỗng). Tường cũ chưa có kiểu vẫn đọc / vẽ bình thường.
- Bản vẽ chưa lưu bộ kiểu → bộ mặc định theo quy chuẩn tiết diện (người dùng chốt 07/11): **T100, T200** không trát (lõi 100 / 200); **T110** = 15 + 80 + 15 (lõi 80, trát trong 2 mặt), **T230** = 15 + 200 + 15 (lõi 200, trong trái / ngoài phải). Mã = bề dày TỔNG (lõi + trát); "+ Kiểu mới" đề xuất mã theo bề dày tổng. Id cố định theo mã (`wt-default-t110`… — khác Id bộ cũ `wt-default-110` để tường cũ không đổi nghĩa kiểu)
  `wt-default-<dày>` — tường vẽ trước khi lưu bộ kiểu vẫn khớp kiểu sau khi lưu.

## Thao tác

- Tab Tường › **Kiểu tường**: danh sách kiểu. **Bấm = chọn kiểu + vẽ tường NGAY** (người dùng chốt 11/11 — không phải bấm thêm nút Vẽ tường; lệnh chờ qua khoảng
  nhấp đúp của Windows để nhấp đúp không vẽ); chọn bằng phím mũi tên chỉ đổi kiểu. Line → Tường, Áp lên lưới dùng kiểu đang chọn.
  Nhấp đúp / ⚙ Kiểu tường… = bảng giữa màn hình (`TPA_WALLTYPES`).
- Bảng kiểu tường: trái danh sách (mã, mô tả, số tường đang dùng); phải mã / bề dày / mô tả / vật liệu / hatch / trát + hình xem
  trước mặt bằng (lõi + lớp trát, ghi bề dày). "+ Kiểu mới" chép kiểu đang chọn (mã chưa trùng T110-2…). Kiểu đang có tường dùng
  không xóa được.
- Lưu → ghi NOD + vẽ lại mọi tường thuộc kiểu vừa đổi trong cùng một transaction (UNDO một lần), rồi tự trim giao.
  Đổi bề dày → giữ TIM thân tường (dày ra đều hai bên), như sửa tay.
- Đổi kiểu cho tường đã vẽ: bấm chọn tường → chọn kiểu khác trên tab → ✔ Cập nhật (R2b chuyển vào mini panel).
- Kiểm tra: mã không trống, không trùng (không phân biệt hoa thường); bề dày &gt; 0; trát không âm; còn ít nhất một kiểu.

## Sau R2a

- R2b: mini panel khi vẽ (kiểu, Vẽ từ, cao) và khi bấm tường (kiểu, lệch, cao, không trim, lật).
- R2d: thống kê tường theo kiểu.
- Sau bản 1: thư viện kiểu cá nhân (%AppData%) — nhập / xuất giữa các dự án.
