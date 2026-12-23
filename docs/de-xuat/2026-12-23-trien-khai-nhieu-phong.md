# Triển khai nhiều phòng một lượt

Người viết: Claude 2 · Trạng thái: chờ phản biện · Ưu tiên: 3 (sau "Đặt phòng cả căn", dùng chung cách quét)

## Vì sao
`TPA_ROOM_DEPLOY` làm một phòng một lần: gọi lệnh → bấm phòng → bấm chỗ đặt. Căn hộ 8 phòng là 24 thao tác, cộng phóng ra / vào giữa mặt bằng và chỗ trống, rồi tự canh các hàng khung cho thẳng. Mẫu triển khai của cả căn thường
giống nhau, nên phần lớn là lặp lại.

## Làm gì
- Triển khai phòng: lời nhắc thêm `[A Cả căn/C Chọn]`. Gõ A → quét các tag phòng → bấm MỘT chỗ đặt → mỗi phòng một hàng khung, xếp xuống dưới theo số phòng, cách đều.
- Thanh tiến độ hiện "3/8 Phòng ngủ 1"; Esc = dừng, giữ những phòng đã xong. Xong → "Đã triển khai 7 phòng · 1 bỏ qua", bấm vào thông báo để phóng tới phòng bị bỏ.
- Bấm một phòng như cũ không đổi.
- Dùng lại nguyên đường của một phòng: `FromPoint` → `DeployModel` → `WriteModel` → `CreateDeploy` (tách phần hỏi chỗ đặt ra ngoài), khoảng cách khung `sheets.arrange.gap`, `CadProgress`.

Chia việc: **Claude 2** — Core `DeployStack` (thứ tự phòng, chỗ đặt từng hàng theo cỡ thật, né khung đã có) + test. **Claude 1** — tách `CreateDeploy`, vòng lặp, đo thời gian, kịch bản robot.

## Tự chốt
- Mỗi phòng dùng mẫu nào → **mẫu đang chọn** cho cả lượt; đổi riêng từng phòng sau ở Thiết lập bộ như hiện nay.
- Phòng đã có bộ → **bỏ qua** và báo; không vẽ lại, không tạo bộ thứ hai.
- Một phòng lỗi → bỏ phòng đó, làm tiếp phòng sau, nêu tên trong thông báo.
- UNDO → **một bước** cho cả lượt, như lệnh một phòng.
- Số hiệu bản vẽ → đánh **một lần** ở cuối, không đánh lại sau từng phòng.
- Xếp hàng chỉ lúc tạo; sau đó người dùng dời tự do (AGENTS 29).

## Rủi ro
Tốc độ: mỗi phòng đang đọc lại mô hình. Cần đọc một lần cho cả lượt (như chặng P1) và đo trước khi gộp; mục tiêu mỗi phòng dưới 1 giây.

## Kiểm thế nào
- Core: 8 phòng khác cỡ không chồng nhau, thứ tự P2 trước P10, vùng đã có khung thì đặt bên dưới, một phòng, không phòng nào.
- Robot `trien-khai-ca-can`: 3 phòng → 3 bộ, khung không chồng; chạy lại → 0 bộ mới; Ctrl+Z một lần mất cả 3; dời một khung rồi ⟳ còn nguyên chỗ.

## Phản biện
