# Triển khai phòng trên NỀN ĐỐI TÁC (mặt bằng CAD chưa có dữ liệu BIM)

Trạng thái: **Đã duyệt 27/11** (7 lựa chọn + chặng + đề xuất; sửa: dầm tự thiết lập ngầm — câu 8). Đang làm N1. Lệnh: `TPA_ROOM_DEPLOY` (mở rộng).

## Mục tiêu

Nhận mặt bằng CAD của đối tác (không có dữ liệu BIM, không đúng chuẩn) → ra bản vẽ triển khai phòng (mặt bằng + mặt cắt + khung tên) nhanh, không phải vẽ lại
mặt bằng.

## Người dùng đã chốt (27/11, hỏi từng câu)

1. Mặt bằng phòng có **cả hai kiểu**, gạt trên mini panel: "Nền đối tác" (nét của đối tác cắt theo phòng, tool thêm dim / ký hiệu) và "Vẽ lại" (tool vẽ theo chuẩn từ
   phần đã khai báo).
2. **Mở thẳng file đối tác** và triển khai ngay trong đó (không XREF, không dán sang file khác).
3. Khai báo phòng = **tool tự dò**: lần đầu bấm một nét tường (nhớ theo bản vẽ), sau đó bấm một điểm trong phòng; đóng ô cửa theo block cửa; không dò được → bấm các
   góc. Đường bao hiện nét tạm cam để xem rồi mới nhận.
4. Cửa = tool nhận vị trí + bề rộng từ block cửa; **mỗi mẫu block hỏi một lần** (cửa đi / cửa sổ, cao, bậu) rồi nhớ; cửa khác thì sửa riêng trên mini panel. Không có
   block / không đọc được → bấm 2 mép.
5. Chiều cao **hỏi một lần cho cả file** (cos sàn, cao tầng, cao trần, lớp sàn — điền sẵn số); phòng khác (vệ sinh hạ sàn / trần) sửa riêng.
6. Trục = tool **tự đọc tên + vị trí trục của đối tác**, không vẽ đè lên nền; bản triển khai có dim trục + bóng trục theo chuẩn. Không đọc được → quét chọn nét trục.
7. Kiểu "Nền đối tác": **tự đổi sang layer chuẩn** theo vai trò — tường → layer tường, cửa → layer cửa, còn lại → layer nội thất nét mảnh. Kích thước, trục, chữ của
   đối tác không chép vào bản triển khai.

8. (Duyệt spec 27/11) **Dầm tự thiết lập ngầm** theo hệ lưới trục + cột như nhà phố thông thường, để mặt cắt có hệ dầm cơ bản; người dùng chỉnh dầm / sàn sau bằng
   mini panel. Như các phần khác: dữ liệu ngầm, không vẽ đè lên nền đối tác.

## AI đề xuất (người dùng duyệt 27/11)

- Tool **không vẽ tường / cửa của mình đè lên mặt bằng đối tác**; dữ liệu tường + cửa lưu ẩn trong bản vẽ. Trên mặt bằng gốc chỉ thêm: tag phòng, đường bao phòng nét
  đứt, ký hiệu hướng nhìn (như triển khai phòng hiện nay). Ngoại lệ so với quy tắc "mỗi cấu kiện một đối tượng" (ADR-0011) → ghi ADR khi làm.
- Một ô cửa khai báo **một lần cho cả file** (tường chung của hai phòng dùng chung), không lưu riêng theo phòng.
- Bề dày tường đo từ nét song song của đối tác; không đo được → hỏi một lần.
- Cột: bấm layer cột cùng lúc với layer tường.
- Nét đối tác không bị sửa / khóa / xóa (AGENTS.md mục 29). Nên lưu file thành tên khác trước khi làm.

## Giới hạn đã báo trước

- **Mặt cắt không có đồ nội thất / thiết bị của đối tác** (nét mặt bằng không có chiều cao) — chỉ có tường, cửa, cửa sổ, sàn, trần, dim, cos, ghi chú.
- Kiểu "Vẽ lại": đồ đạc vẫn lấy nét của đối tác (tool không đoán được đó là đồ gì).
- Đối tác gửi bản mới: chưa tự mang phần đã khai báo sang (làm sau).

## Chặng

| Chặng | Nội dung | Người dùng thử được |
| --- | --- | --- |
| N1 | Chỉ layer tường / cột / cửa; dò phòng xuyên block + bấm góc dự phòng; bảng chiều cao lần đầu; phòng + tag; **mặt bằng phòng kiểu "Nền đối tác"** (đổi layer, dim chi tiết + tổng, tên, khung tên); mini panel phòng | Ra mặt bằng phòng in được từ file mẫu |
| N2 | Nhận cửa theo mẫu block + bấm 2 mép; mini panel cửa; **mặt cắt** 4 phía | Ra đủ mặt cắt có cửa đúng cao / bậu |
| N3 | Đọc trục của đối tác → dim trục + bóng trục; **dầm ngầm theo trục + cột** (câu 8) | Bản vẽ đủ 3 hàng dim; mặt cắt có dầm |
| N4 | Kiểu "Vẽ lại" + nút gạt hai kiểu | Gạt qua lại một phòng |
| Sau | Mang khai báo sang bản mới của đối tác; khai báo nhiều phòng một lần; đồ nội thất trên mặt cắt | |

Rủi ro lớn nhất: **dò vùng kín từ nét rời nằm trong block** — việc đầu tiên của N1 là thử dò trên file mẫu (đọc bản sao), dò kém thì báo người dùng trước khi làm tiếp.

## File mẫu của người dùng

`File doi tac test.dwg` (thư mục `Test_TP_Arch_8888` trên Google Drive của người dùng) — đọc bản chép ngày 27/11:

- đơn vị mm, đúng cỡ thật (trục 16900 × 7280), Z = 0;
- tường + cửa + cầu thang + hatch gói trong MỘT block; layer tường `DPG_A_TƯỜNG` (line + polyline hở rời), hatch layer `ERAS-HATCH`, cửa là block động lồng bên trong
  (layer `DPG_A_Cửa đi`, `NH-CUA DI`);
- cột = block hatch đặc (layer `Start Net Cot`); lưới = một block (bóng có thuộc tính + polyline); kích thước = một block;
- đồ nội thất nét rời layer `DPG_A_Nội thất`; không có tên phòng;
- tường dưới xiên (trục A' / A: cạnh trái 7280, cạnh phải 6950) → phòng không vuông; khu giữa thông nhau → phải bấm góc.

## Dữ liệu / Quy tắc / Ca kiểm thử

Chốt khi bắt đầu từng chặng (dữ liệu mới → `schemaVersion`, logic dò / nhận cửa ở Core có test). Ca thử trên file mẫu: phòng ngủ trái, hai phòng vệ sinh, phòng ngủ
phải (thông với khu giữa → bấm góc), phòng có tường xiên.

## Ngoài phạm vi

Biến toàn bộ file đối tác thành mô hình BIM tự động; khối lượng / thống kê từ file đối tác.
