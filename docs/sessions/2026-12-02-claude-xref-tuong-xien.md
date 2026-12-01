# 02/12 — Claude — chuẩn hóa xref lượt 5: 7 ảnh thử file có tường xiên

Người dùng gửi 7 ảnh (file đối tác mới KIMTON tầng 3) + "Xem và sửa hoàn toàn hết các lỗi chuẩn hóa trên ảnh". Sửa lỗi theo ảnh → không hỏi.

Tìm gốc: chép bản gốc (Tài liệu\TPArch\Ban goc xref) + bản đã chuẩn hóa vào scratchpad, đọc bằng accoreconsole (LISP dump nét / hatch / block), chạy cả đường dò tường trong một
test tạm (dữ liệu thật → vẽ PNG từng chỗ):
- góc hở = tường 200 → 100 đổi dày đúng chỗ tường ngang chạm, hai tường dọc bị nối ở giữa;
- cửa lệch = khuôn sát mặt kia, bản lề giữa bề dày → chọn nhầm mặt tường; thêm: hai cửa cùng block cùng rộng khác bề sâu dùng chung kiểu;
- tường xiên cắt ngang = sai số chỗ giao tính như vuông góc;
- cửa sổ xiên không chuẩn hóa = đoạn tường hai mặt lệch 0,3–0,6° thành vùng tự do + khe giữa các đoạn lệch hướng không nối.

Làm: `WallTrace` (ThroughJunction, Slant, Skewed), `DoorSamples.OpenFace`, `XrefDoors` (BridgeGap lệch hướng + khe trống + kéo tới vùng tự do, FitsSegment, dịch ô vào trong
đầu tường, kiểu theo bề sâu), lệnh Cửa bỏ ô không vừa đoạn tường thay vì hỏng cả lệnh. Test 1755 (+11: WallTraceSlantTests 4 — có dữ liệu file thật nhúng, DoorSamples 1,
XrefDoors 5) + 1 (cửa lệch hướng); 11 test mới đều đỏ trên code cũ.

AI thử AutoCAD 2021 (bản chép file gốc, 4 lượt): lượt 1 lộ lỗi ô cửa trên tường gãy khúc vừa gộp → "vượt qua nách tường" chặn cả lệnh Cửa (bỏ cách gộp gãy khúc, thêm
FitsSegment); lượt 2 lộ ô cửa sổ nhô quá đầu tường 0,x mm (dịch vào); lượt 3 lộ kiểu D5 dùng chung (tách theo bề sâu); lượt 4: 21 / 21 block thành cửa tool, đo số từng khối cửa → cửa sổ xiên nhô 8 mm (nắn hướng); lượt 5 kiểm lại. Chưa kiểm: kéo grip cửa
sổ trên tường xiên (F 1282), U từng lệnh (F 1283).
