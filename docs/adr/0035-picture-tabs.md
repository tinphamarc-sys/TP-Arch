# ADR-0035 — Tab bằng hình: đi theo thứ tự làm hồ sơ, mỗi nút một hình minh hoạ, bấm kiểu là vẽ

- Ngày: 2026-12-24
- Trạng thái: đã chốt (người dùng cho phép tùy chỉnh tool tùy ý, miễn triển khai bản vẽ nhanh và dễ dùng nhất)
- **28/12: mục 2 (nút hình), mục 3 (hàng "vẽ ngay") và phần tách tab Kiến trúc / Nội thất của mục 1 thay bằng ADR-0037.** Các mục khác còn hiệu lực.
- Thay: bố trí nút kiểu D (ADR-0028 lượt sau, `docs/specs/ui/design-system.md` mục 9) và "thanh icon 7 ô" của ADR-0025

## Bối cảnh

Người dùng 24/12: "Hãy đóng vai là một người dùng tool, để phát triển tool theo hướng tạo các công cụ trên tab từ đầu đến cuối để tạo ra bộ hồ sơ, yêu cầu thiết kế các tab, minitab giao diện
trực quan, tinh tế, gọn gàng, nhiều hình, icon, ít chữ, người dùng nhìn vào là thao tác nhanh để vẽ nhanh được ngay."

Đi thử từ tab đầu tới tab cuối bằng robot (ADR-0034), chỗ vướng:

- icon nét 20 px giống nhau (cột / dầm / sàn đều là hình vuông), phải đọc chữ mới biết nút nào;
- tab Vẽ và Triển khai gom quá nhiều nhóm, phải lăn chuột; "từ nét / từ block" nằm nhóm riêng, xa công cụ vẽ cùng loại;
- thanh icon bên trái không có tên, người mới phải rê từng ô;
- muốn vẽ tường T220 phải bấm Vẽ tường, tìm kiểu trong bảng nhỏ, rồi mới bấm điểm.

## Quyết định

1. **Tab theo thứ tự làm hồ sơ**, có tên ngay dưới icon: Dự án · Trục & Cos | Kiến trúc · Nội thất | Bản vẽ · Ghi chú · Thống kê · Tiêu chuẩn | Hồ sơ · Đối tác; đáy: Đồng bộ · Ghi xref ·
   Thiết lập. Một tab không quá ba nhóm chính, xem hết không phải lăn chuột ở màn hình 1080.
2. **Nút = hình minh hoạ 64 × 40 + tên 1–3 chữ.** Hình vẽ đúng thứ sẽ có trên bản vẽ. Nguồn hình là dữ liệu nét trong Core (`ToolPictures`): một chỗ, có test, đổi màu theo giao diện, không phải file
   ảnh. Màu trung tính; cam chỉ khi rê chuột hoặc lệnh đang chạy.
3. **Hàng "vẽ ngay"** dưới nhóm Tường, Cửa, Phòng – đồ đạc: ô hình nhỏ của kiểu hay dùng. Bấm = chọn kiểu đó rồi vào lệnh vẽ; đang vẽ thì chỉ đổi kiểu. Ô đứng yên chỗ.
4. **Danh sách chữ thành thẻ hình**: mặt bằng theo nội dung, mẫu phòng, mẫu dự án, lưới / cao độ đã lưu. Bấm thẻ là làm luôn.
5. **Thông tin dự án = khung tên điền thẳng**, không phải biểu mẫu nhãn + ô.
6. Xóa thứ không nằm trong bản vẽ (mẫu trên máy) thì không hỏi lại mà kèm nút **Hoàn tác** ở thông báo nhỏ.

## Hệ quả

- Lệnh `TPA_*`, gõ tắt, dữ liệu bản vẽ, khóa nhớ tab (`ui.json`) giữ nguyên; tab cũ được dẫn về tab mới (`CommandPlacements.CurrentTab`).
- Thêm nút mới = một dòng trong `CommandPlacements` **và** một hình trong `ToolPictures` (test đỏ khi thiếu hình).
- Bảng nhỏ (mini panel) đi theo cùng hướng ở các chặng sau: hình của món đang sửa + số ngay trên hình.
