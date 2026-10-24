# Xuất khối lượng ra Excel — "BẢNG TỔNG HỢP KHỐI LƯỢNG"

Trạng thái: **Nháp** (rút từ video 2, ảnh `12-excel-xay-tuong.png`, `13-excel-trat-tuong.png`) · Giai đoạn: P4
Lệnh: `TPA_QTO_EXCEL` (nút "Xuất KL" / "Xuất khối lượng → Excel" / "Xuất khối lượng ra dự toán")

## Bố cục sheet "Khoi luong"

| Cột | Tiêu đề | Ghi chú |
| --- | --- | --- |
| A | STT | 1, 2… theo nhóm công việc |
| B | Mã hiệu | `XAY`, `TRA`… (cấu hình được — mã định mức dự toán) |
| C | Nội dung công việc | Dòng nhóm: "Xây tường"; dòng con: diễn giải công thức, vd. `1*4.5*0.2*3.6 = 3.24`; tiêu đề đoạn in nghiêng "Trục T1:", "Trục T4.1 (tiếp):" |
| D | Đơn vị | m3, m2 |
| E–J | Khối lượng: Cấu kiện, Số lượng, Dài, Rộng, Cao, Cộng | "Cấu kiện" = Tường / Cột / Cửa / Cạnh cửa; số lượng âm = phần trừ; Cộng = SL × D × R × C (công thức Excel, không ghi số chết) |
| K | Tổng | Tổng của nhóm công việc (dòng nhóm) |
| L, M | Đơn giá, Thành tiền | Để trống / công thức `=K*L` |

Tiêu đề "BẢNG TỔNG HỢP KHỐI LƯỢNG" gộp ô, chữ đậm; khung kẻ toàn bảng; số mét (m) với 3 chữ số thập phân.
Cao cửa hiển thị màu khác (đỏ / xanh) để dễ soát.

## Quy tắc khối lượng (Core + test)

Đơn vị trong Excel: mét. Mỗi tường liệt kê theo từng **đoạn giữa hai cột** ("Trục Tk.i", "(tiếp)").

**XAY — Xây tường (m³)**, cho mỗi đoạn:
- `+ 1 × dài × dày × cao` (Tường)
- `− 1 × (Σ bề rộng cột chồng lên đoạn) × dày × cao` (Cột)
- `− 1 × rộng cửa × cao cửa × dày` cho mỗi cửa trong đoạn (Cửa)

**TRA — Trát tường (m²)**, cho mỗi đoạn:
- `+ 2 × dài × cao` (Tường — 2 mặt; theo cài đặt trát từng mặt khi có, xem wall-finish.md)
- `− 2 × rộng cửa × cao cửa` (Cửa)
- `+ 2 × (rộng cửa + cao cửa) × dày tường` (Cạnh cửa)
- Trát Trên / Dưới (đỉnh / đáy) khi bật: `+ dài × dày`

Ví dụ trong video: tổng xây 50,061 m³; tổng trát 657,906 m².

## Ca kiểm thử

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Đoạn không cửa | 4500 × 200 × 3600, 2 cột 200 hai đầu | xây = 3.24 − 2×0.2×0.2×3.6 |
| Đoạn có cửa | + cửa 1200 × 2100 | trừ 0.504 m³; trát trừ 5.04 m², cạnh cửa + 1.32 m² |
| Tường 100 | 4500 × 100 × 3600 | xây 1.62 m³ |

## Câu hỏi còn mở

- ~~Mẫu Excel riêng?~~ **Đã chốt:** dùng đúng mẫu trong video 2 (cột, tiêu đề, cách trình bày như ảnh 12, 13).
  Vẫn tách bố cục ra cấu hình để sau này đổi mẫu không phải sửa code.
- Trát có trừ phần cột không (video: không trừ)?
