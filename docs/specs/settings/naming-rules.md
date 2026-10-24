# Quy tắc đặt tên (người dùng thiết lập)

Trạng thái: Đã duyệt · Giai đoạn: P1 (dữ liệu + giao diện), P2 (áp dụng khi thống kê tường / đánh số cửa)

## Mục tiêu

Người dùng tự quyết cách đánh số T1, T2… (tường), D-1, W-1… (cửa) cho từng dự án; mặc định giống video.

## Dữ liệu — trong `ProjectSettings.naming.rules[]` (mặc định `standards/naming.json`)

| Trường | Ý nghĩa | Mặc định tường |
| --- | --- | --- |
| objectType | `wall`, `opening`, sau này `component` | wall |
| prefix | Tiền tố; `{doorTypeCode}` = ký hiệu loại cửa | `T` |
| startNumber | Số bắt đầu | 1 |
| grouping | `same-size` (cùng dài × dày × cao chung một tên) / `each-unique` (mỗi cái một tên) | same-size |
| order | `position-left-right-top-bottom`, `position-top-bottom-left-right`, `size`, `selection-order` | position-left-right-top-bottom |
| instanceFormat | Tên từng cái trong nhóm: `{name}` hoặc `{name}.{n}` (T4.1, T4.2) | `{name}.{n}` |
| keepLockedNames | Không đổi tên mà người dùng đã sửa tay (`nameLocked`) | true |

## Quy tắc (Core: `Naming/SequenceNamer`, làm ở P2)

1. Lọc đối tượng chưa khóa tên; nhóm theo `grouping` (so kích thước làm tròn 1 mm).
2. Sắp xếp nhóm theo `order` (vị trí = điểm giữa trục của phần tử đầu tiên trong nhóm; Y giảm dần = "trên xuống").
3. Nhóm thứ k → `prefix + (startNumber + k)`; bỏ qua số đã bị tên khóa chiếm.
4. Trong nhóm có > 1 cái và `instanceFormat` có `{n}` → `{name}.{n}` với n = 1, 2, ...

## Giao diện (tab Cài đặt, nhóm 6)

Mỗi loại đối tượng một dòng: Tiền tố [T] · Bắt đầu [1] · Nhóm [Cùng kích thước ▾] · Thứ tự [Trái→phải, trên→dưới ▾] ·
Tên từng cái [{name}.{n}].

## Ca kiểm thử (P2)

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Cùng kích thước | 3 tường 4500×200×3200, 1 tường 3000×200×3200 | T1.1, T1.2, T1.3, T2 |
| Mỗi cái một tên | như trên, each-unique | T1, T2, T3, T4 |
| Tên khóa | một tường khóa tên "T1" | nhóm khác bắt đầu từ T2 |
| Cửa | 2 cửa D 900×2100, 1 cửa W | D-1.1, D-1.2, W-1 |
