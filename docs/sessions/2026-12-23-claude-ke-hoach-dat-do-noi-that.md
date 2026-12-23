# 23/12 — Claude — Kế hoạch đặt đồ nội thất tự do, thư viện 3 mặt

Nhánh `claude/dat-do-noi-that` (nền `claude/dat-cua-tu-do`, PR #154). Chỉ tài liệu + demo, KHÔNG có code.

## Đã làm

- Đọc code đồ nội thất hiện có, thư viện cửa, hình triển khai phòng; hỏi 6 câu, người dùng chọn phương án đề xuất ở cả 6.
- Spec `docs/specs/interior/furniture-free-place.md`, demo `docs/reference/dat-do-noi-that/`, hàng NT trong plan, glossary (Bộ đồ / Cụm đồ), HANDOFF.
- PR #154: bỏ dạng nháp theo yêu cầu "fix pr" (kiểm tra 2/2 xanh), chưa gộp.

## Kiểm

- Demo chạy thử bằng sự kiện chuột / phím giả lập: rê, đặt, Tab gõ số, R, 1–5, đổi rộng Đồng bộ / Riêng, đặt mặt đứng. Không có gì để thử trong AutoCAD.

## Lưu ý cho AI sau

- Mã đồ nằm ở phần 2 (mẫu 3 mặt lưu theo mã). Trước phần 2 phải chuyển phần chung của thư viện cửa ra khỏi module Tường.
- PR của nhánh này mở sau khi PR #154 gộp vào main.

## Lượt 2 — thư viện theo phòng, thiết bị vệ sinh

- Người dùng: "bổ sung thêm thư viện nhà vệ sinh, phần thư viện nên thiết kế khoa học dễ dàng chọn và xếp nôi thất cho các phòng". Hỏi thêm 3 câu (7–9), sửa spec, thêm
  demo `demo-thu-vien-phong.html` (thử bằng sự kiện giả lập: đặt lần lượt 4 món WC, hút tim 400, gương thẳng tim lavabo, vùng trống, tìm không dấu).
- Thư viện nội thất KHÁC thư viện cửa: chia theo phòng → loại, một file đủ 3 mặt.

## Lượt 3 — tự chỉnh thư viện

- Người dùng: "Thiết kế thêm phần tự do custum bộ thư viện". Hỏi 3 câu (10–12): một thư viện; tạo món = quét nét + ghép; món tool sửa thẳng, có Gốc.
- Demo `demo-thu-vien-phong.html` thêm chế độ Sửa thư viện, thử bằng sự kiện giả lập: sửa / Gốc / Hoàn tác, kéo xếp ô, kéo vào phòng, thêm / xóa phòng, quét nét, ghép mặt, nhân bản, xóa.

## Lượt 4 — quy trình gọn, một mini panel

- Người dùng: "Thiết kế lại quy trình ... nhanh gọn nhất, hợp lí nhất, có chính có phụ, phần nào ít điều chỉnh thì có nút mở ra, yêu cầu là các bảng thao tác không chiếm nhiều màn hình làm việc".
- Bỏ bảng thư viện lớn và chế độ Sửa thư viện; mọi việc trong mini panel 304 px, ba khối gập, mỗi lúc mở một khối. Spec mục "Quy trình gọn", demo `demo-day-du.html`.
- Demo thử bằng sự kiện giả lập: đặt, phím 1–5, bấm ô thư viện, đặt lần lượt + bỏ qua, quét 3 hình tự nhận mặt, chọn món đổi rộng, kéo sang phòng / loại, Hoàn tác. Không hỏi thêm câu nào; AI tự chọn
  thư viện tự gập sau khi chọn (có ghim).
- Người dùng: "cho tôi xem lại demo đầy đủ trước". Gộp mọi phần đã chốt vào MỘT demo `demo-day-du.html` (thêm mặt đứng tự vẽ, đặt thẳng mặt đứng / mặt bên, Tab gõ số, kéo dời món). Chưa code, chờ duyệt.
- Người dùng: "Bỏ mục lấy từ món khác đi, thay bằng ... 1 bảng thư viện tổng hợp của TP Arch ... thay thế nhanh". Spec mục "Bảng Thư viện TP Arch", demo cập nhật và thử lại (thay mặt, Đồng bộ / Riêng, Hoàn tác, tìm, Cả 3 mặt, Esc). Khi code: phải đọc được mẫu của module Tường / Chỉ / Len từ module Nội thất, nên bộ đọc hình mẫu cần nằm ở lớp chung.
- Người dùng: hàng chủ đề đầu panel + Tất cả, bấm món đã đặt thì panel tự sang đúng chủ đề, dấu hay dùng đưa lên trước. Spec mục "Hàng chủ đề", demo cập nhật và thử lại (thêm 4 mẫu bồn cầu / lavabo minh họa). Chủ đề = loại đồ đã có.
- Người dùng chụp lỗi danh sách phòng (khung trắng mặc định, chữ mờ) và yêu cầu ngôi sao tinh tế hơn: demo đổi sang danh sách tối tự vẽ, sao nhỏ ở dòng mã, mũi tên khối, Nâng cao thẳng cột, hình mẫu nét hơn. Soát bằng ảnh phóng to 2,2 lần.
- Người dùng: đồng bộ làm mất kiểm soát + thêm dời món bằng Tab với dim ảo. Bỏ gạt Đồng bộ | Riêng của đồ nội thất (spec "Phạm vi sửa", "Số đo ảo"), demo cập nhật và thử lại mọi kịch bản cũ. ĐANG CHỜ người dùng: có đổi luôn các ký hiệu / cos / dim / tag cửa đang dùng Đồng bộ trong tool thật không.
- Người dùng: lật như MIRROR, sao màu cam, gộp Hình món này vào Nâng cao có hình đo trực quan, Thư viện xuống cuối. Spec + demo cập nhật, thêm mẫu LV5 chậu lệch để thấy lật; chạy lại kịch bản cũ, giao diện sáng và khổ 390 px. Lúc đang đặt, thay hình giờ chỉ đổi món trên con trỏ; thư viện chỉ đổi khi bấm "Lưu vào mẫu".
- Người dùng: xem 3 mặt cùng lúc trong Nâng cao + kéo món đã đặt để dời tự do. Spec "Ba mặt hiện cùng lúc", "Dời tự do món đang chọn"; demo cập nhật (kéo, tay nắm giữa, kéo trên mặt đứng, Shift / Ctrl / Esc / Ctrl+Z), chạy lại kịch bản cũ.
- Người dùng không thích viền cam quanh mặt đang chọn: đổi sang nét sáng / nét lùi + vạch cam mảnh trên đường sàn, nền và số đo mảnh hơn, nút góc thành dòng icon + chữ. Spec + demo cập nhật.
