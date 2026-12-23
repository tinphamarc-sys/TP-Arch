# Đặt phòng cả căn trong một lần quét

Người viết: Claude 2 · Trạng thái: chờ phản biện · Ưu tiên: 2

## Vì sao
Mặt bằng nhận về hầu như đã ghi tên phòng, nhưng Đặt phòng (`TPA_ROOM_PLACE`) vẫn bấm từng phòng và mọi phòng nhận chung một tên, sửa tên sau. Căn hộ 8 phòng: 8 lần bấm + 8 lần chọn tag, gõ tên, ước 30–40 thao tác
(chưa đo). Tên phòng sai thì sai tiếp ở tên hình, danh mục, bảng phòng.

## Làm gì
- Đặt phòng: lời nhắc thêm `[A Cả căn]`. Gõ A → quét khung quanh căn hộ → mỗi vùng kín có chữ tên phòng thành một phòng, tên lấy từ chữ, số P1, P2… từ trái sang phải, trên xuống dưới.
- Thông báo: "Đã đặt 8 phòng · 2 vùng chưa có tên". Vùng có diện tích phòng nhưng không có chữ: vẫn đặt, tên mặc định, để người dùng bấm tag sửa.
- Bấm từng phòng như cũ không đổi, không thêm bước nào.
- Dùng lại: `RegionFinder.Faces` (đã trả về mọi vùng kín một lần), `RoomRules.FaceLines` / `Create` / `NextNumber` / `Covers`, cách đọc chữ xuyên block / xref của Tag cửa.

Chia việc: **Claude 2** — Core `RoomNameReader` (chữ nào là tên phòng, ghép chữ nhiều dòng, bỏ diện tích / cos / kích thước) + `RoomSweep` (vùng + chữ → danh sách phòng) + test.
**Claude 1** — quét khung, đọc chữ trong bản vẽ / xref, ghi phòng trong một bước UNDO.

## Tự chốt
- Chữ nào là tên phòng → chữ nằm trong vùng, không phải số / diện tích / cos; có nhiều chữ thì ưu tiên từ quen (NGỦ, KHÁCH, BẾP, WC, LOGIA, BED, LIVING…), rồi tới chữ to nhất. Danh sách từ đặt ở `standards/`, không viết cứng.
- Viết hoa / thường → giữ nghĩa, trình bày như tên phòng tool đang dùng.
- Vùng nhỏ hơn 1 m² (hộp gen, lõi cột) → bỏ qua, đếm trong thông báo.
- Hai tên phòng trong một vùng (khách + bếp thông nhau) → **một phòng**, tên ghép "Khách + Bếp"; tool không tự bịa vách ngăn.
- Chữ font VNI / TCVN3 (mã cũ) → đợt này để tên mặc định và báo; chuyển mã làm sau nếu gặp nhiều.
- Chỗ đã có phòng → giữ nguyên, không đổi tên.
- Bản vẽ chỉ có nét CAD, chưa có tường tool → đợt này thử vùng kín quanh từng chữ như Đặt phòng đang làm; phòng hở ở cửa thì báo, không đoán.

## Kiểm thế nào
- Core: căn hộ 8 phòng, phòng chữ L, khách + bếp thông nhau, chữ "12,5 m²" / "+0.000" / "900x2200" không thành tên, vùng không có chữ, đã có sẵn 2 phòng.
- Robot `phong-ca-can`: vẽ 3 phòng + chữ → `so:` phòng = 3, tên đúng; Ctrl+Z một lần mất cả 3; MOVE một tag rồi ⟳ còn nguyên chỗ.

## Phản biện
