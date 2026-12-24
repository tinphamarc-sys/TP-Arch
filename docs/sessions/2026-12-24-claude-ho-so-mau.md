# 2026-12-24 — Claude 1 — Xem hồ sơ mẫu, tìm hướng nâng cấp

Nhánh / PR: `claude1/ho-so-mau` → `thu-nghiem` (chỉ tài liệu)

## Người dùng yêu cầu
- "Xem các hồ sơ mẫu này để tìm hướng nâng cấp phát triển tool giúp triển khai nhanh hồ sơ như vậy." (4 file PDF hồ sơ nhà ở)

## Đã làm
- Xem hết 288 tờ, phân loại từng tờ, đối chiếu với lệnh và spec đang có → `docs/de-xuat/2026-12-24-ho-so-mau.md` (bảng số tờ, chỗ thiếu, thứ tự HM1–HM7).
- `docs/plan.md`: thêm chặng HM.
- File của khách chỉ xem trên máy, không đưa lên repo; tài liệu không ghi tên khách, tên công ty.

## Cách các bộ mẫu trình bày (để viết spec HM2–HM7)
- **Mặt bằng**: tờ kiến trúc / bố trí chỉ dim trục; tờ kích thước bỏ đồ, dim đủ; tờ cửa – tường xây có mã cửa (tròn), mã cửa sổ (lục giác), dim lỗ cửa, cos bậu; tờ sàn / trần / chống thấm / đèn để nền tường xám nhạt,
  chỉ tô phần của tờ đó. Một bộ ghép 2 tầng trên một tờ.
- **Bảng ký hiệu**: ở cột phải hoặc cạnh khung tên, liệt kê mẫu tô + mã + tên vật liệu, chỉ những mã có trên tờ.
- **Tag hoàn thiện**: ô mã + ô cao độ (`FFL +…` cho sàn, `H +…` cho trần). Tờ trần có thêm các mặt cắt trần nhỏ T1, T2… dưới mặt bằng.
- **WC**: mặt bằng thiết bị, sàn, tường (nét màu theo vật liệu), trần, 4 mặt cắt có gạch ốp và thiết bị, bảng ký hiệu; 2–3 tờ một phòng.
- **Cầu thang**: mặt bằng từng tầng ghi "rộng bậc × số bậc = tổng", số thứ tự bậc, chi tiết cấu tạo bậc, ô chữ cao tầng / số bậc / cao bậc; hoặc một tờ gồm 2 mặt bằng + 2 mặt cắt + chi tiết bậc, lan can.
- **Mặt cắt nhà**: kèm bảng cấu tạo từng loại sàn. **Mặt đứng**: tô vật liệu có mã, bảng ký hiệu, khung trích đoạn ghi số tờ; tờ dựng đứng.
- **Khung tên**: dải đáy hoặc cột phải; ô REV + ngày + nội dung sửa, giai đoạn, sơ đồ vị trí nhỏ, ghi chú chung ngắn.

## Người dùng đã chốt (trong chat)
- Chưa. Thứ tự HM1–HM7 là đề xuất, báo người dùng trong chat, đổi được.

## Kiểm tra
- Chỉ tài liệu, không có code.

## Còn dở / việc tiếp theo
- HM1: xong nốt khung tên bộ triển khai (`claude1/khung-trien-khai`) rồi in PDF (`claude1/in-pdf`).
- HM2: viết đề xuất riêng + spec trước khi code.
