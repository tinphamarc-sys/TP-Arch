# 2026-12-24 — Claude 1 — Xem hồ sơ mẫu, tìm hướng nâng cấp

Nhánh / PR: `claude1/ho-so-mau` → `thu-nghiem` (chỉ tài liệu)

## Người dùng yêu cầu
- "Xem các hồ sơ mẫu này để tìm hướng nâng cấp phát triển tool giúp triển khai nhanh hồ sơ như vậy." (4 file PDF hồ sơ nhà ở)
- Gửi thêm 2 file, không kèm chữ: một bộ kiến trúc nhà phố 52 tờ (bộ thứ năm) và một file trùng hệt một trong 4 bộ đầu (không tính lại).

## Đã làm
- Xem hết 340 tờ, phân loại từng tờ, đối chiếu với lệnh và spec đang có → `docs/de-xuat/2026-12-24-ho-so-mau.md` (bảng số tờ, bảng nội dung × công cụ, thứ tự HM1–HM9).
- Viết lại đề xuất sau khi người dùng chốt "chỉ là tham khảo": đo bằng **từng nội dung trên tờ có công cụ nhanh hay chưa**, không phải bằng loại tờ. Thêm HM8 (ghi chú, ký hiệu, bảng ký hiệu tự do), HM9 (rải theo đường, chia ô gạch); HM3 (khung của công ty mình) lên trước HM2.
- `AGENTS.md` mục 35; `docs/plan.md`: thêm chặng HM.
- File của khách chỉ xem trên máy, không đưa lên repo; tài liệu không ghi tên khách, tên công ty.

## Cách các bộ mẫu trình bày (tham khảo khi viết spec, không phải khuôn để chép)
- **Mặt bằng**: tờ kiến trúc / bố trí chỉ dim trục; tờ kích thước bỏ đồ, dim đủ; tờ cửa – tường xây có mã cửa (tròn), mã cửa sổ (lục giác), dim lỗ cửa, cos bậu; tờ sàn / trần / chống thấm / đèn để nền tường xám nhạt,
  chỉ tô phần của tờ đó. Một bộ ghép 2 tầng trên một tờ.
- **Bảng ký hiệu**: ở cột phải hoặc cạnh khung tên, liệt kê mẫu tô + mã + tên vật liệu, chỉ những mã có trên tờ.
- **Tag hoàn thiện**: ô mã + ô cao độ (`FFL +…` cho sàn, `H +…` cho trần). Tờ trần có thêm các mặt cắt trần nhỏ T1, T2… dưới mặt bằng.
- **WC**: mặt bằng thiết bị, sàn, tường (nét màu theo vật liệu), trần, 4 mặt cắt có gạch ốp và thiết bị, bảng ký hiệu; 2–3 tờ một phòng.
- **Cầu thang**: mặt bằng từng tầng ghi "rộng bậc × số bậc = tổng", số thứ tự bậc, chi tiết cấu tạo bậc, ô chữ cao tầng / số bậc / cao bậc; hoặc một tờ gồm 2 mặt bằng + 2 mặt cắt + chi tiết bậc, lan can.
- **Mặt cắt nhà**: kèm bảng cấu tạo từng loại sàn. **Mặt đứng**: tô vật liệu có mã, bảng ký hiệu, khung trích đoạn ghi số tờ; tờ dựng đứng.
- **Khung tên**: dải đáy hoặc cột phải; ô REV + ngày + nội dung sửa, giai đoạn, sơ đồ vị trí nhỏ, ghi chú chung ngắn.
- **Bộ thứ năm**, thêm vào các điều trên:
  - Tờ bố trí chỉ dim trục; tờ kích thước bỏ đồ rời, dim trong + ngoài + bán kính; tờ cửa bỏ đồ, tag tròn có mã + `W=` + `H=`.
  - Mặt cắt, mặt đứng ra hai lần: tờ vật liệu (tag `TS1`, `TH1`… + bảng Ký hiệu | mẫu tô | Diễn giải) và tờ kích thước.
  - Tờ cửa: lưới 3 × 2 ô, mỗi ô hình cửa có dim trên nét FFL + bảng Mã / Vị trí / Mô tả / Vật liệu / Số lượng.
  - Cầu thang: mỗi tầng một tờ, dim `230 X 15 BẬC = 3450`, chi tiết bậc trong vòng tròn, ô ghi cao tầng / số bậc / cao bậc; không có mặt cắt thang riêng (thang nằm trên mặt cắt nhà).
  - Trích đoạn: mặt bằng + mặt cắt + mặt đứng + phối cảnh của một món trên một tờ; vòng ký hiệu `TĐ-1 / KT-29` trỏ tới tờ đó ở mọi mặt bằng, mặt cắt.
  - Số hiệu trong vòng tròn, tử là số tờ, mẫu là tổng số tờ.

## Người dùng đã chốt (trong chat)
- 24/12: "các hồ sơ trên chỉ là tham khảo, giúp tạo ra tool giúp người dùng tool có đủ mọi công cụ để tạo ra các bản vẽ trên nhanh nhất, tiện nhất, linh hoạt nhất, tool giúp tạo nhanh các nội dung trên bản vẽ với sự tự do linh hoạt nhất, chứ không phải coppy y chang vậy, công cụ giúp nhiều người, nhiều công ty, khác nhau sử dụng để vẽ nhanh mọi thứ" → AGENTS mục 35.
- Thứ tự HM là đề xuất của AI, người dùng đổi lúc nào cũng được.

## Kiểm tra
- Chỉ tài liệu, không có code.

## Còn dở / việc tiếp theo
- HM1: xong nốt khung tên bộ triển khai (`claude1/khung-trien-khai`) rồi in PDF (`claude1/in-pdf`).
- Tiếp: HM3, rồi HM8 — viết đề xuất riêng + spec trước khi code.
