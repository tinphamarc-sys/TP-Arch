# ADR-0007: TP-Arch = bộ tool theo QUY TRÌNH (thiết lập → dựng hình → bản vẽ → xuất bản), chuẩn BIM

Trạng thái: Đã chốt (2026-10-19 — người dùng duyệt bố trí tab; thanh tên mở rộng ĐÈ lên nội dung; màu nhấn giữ xanh; có nút sáng / tối) — thay phần "Bản 1.0 = 5 tab sxCAD" của docs/plan.md

## Bối cảnh

Người dùng (19/10) đổi mục tiêu: không còn clone palette sxCAD, mà làm MỘT bộ tool khép kín cho bản vẽ kiến trúc / nội thất:
thiết lập công trình → trục, cos → dựng tường, cửa, cấu kiện → tạo nhanh bản vẽ theo kịch bản (kiến trúc, nội thất…) →
chú thích, thống kê → sắp xếp bản vẽ, danh mục, in. Nhanh, mượt, ít thao tác, tư duy như Revit.

## Quyết định

1. **Thanh icon dọc bên trái** thay thanh tab ngang (spec `docs/specs/ui/README.md`). Thứ tự icon từ trên xuống = thứ tự quy trình,
   chia 4 chặng: THIẾT LẬP · DỰNG HÌNH · BẢN VẼ · XUẤT BẢN; đáy: Tiêu chuẩn (⚙), Trợ giúp. Nút gạt mở rộng hiện tên ngắn;
   nút sáng / tối; nút ⟳ Cập nhật tất cả luôn ở đầu khung.
2. **Nguyên tắc giao diện** (bất biến, ghi trong CLAUDE.md gốc):
   - Palette chỉ chứa thông tin LỚN, thiết lập ít sửa (thông tin dự án, tầng, kiểu tường, thư viện, kịch bản bản vẽ…).
   - Vẽ / sửa / điều chỉnh = chuột + phím + **bảng nhỏ giữa màn hình** (mini panel) hiện đúng lúc, không bắt người dùng
     quay ra palette. Click đối tượng → mini panel sửa nhanh; ESC thoát.
   - Thiết lập thuộc **tiêu chuẩn (ISO)** (layer, nét, màu, vật liệu + hatch, kiểu chữ / dim, ký hiệu, quy tắc đặt tên, khung tên)
     nằm ở ⚙ Tiêu chuẩn — hồ sơ cá nhân / công ty, áp cho dự án. Thiết lập gắn với MỘT công cụ đặt ngay cạnh công cụ đó.
3. **Kiểu đối tượng (Type) như Revit**: tường, cửa, cột… chọn theo KIỂU có tên (T110 gạch, T220 gạch, D1 cửa đi 1 cánh…);
   tab giữ thư viện kiểu, mini panel chọn kiểu khi vẽ. Thông số lẻ chỉ sửa ở mini panel.
4. **Bản vẽ đặt và in trên MODEL trước** (người dùng chốt 19/10; layout + viewport để sau bản 1):
   - **Khung bản vẽ** = khung tên (khổ A0–A4 × tỷ lệ) đặt trong Model, mang dữ liệu: số hiệu (KT-01…), tên bản vẽ, nhóm
     (Kiến trúc / Nội thất / Kết cấu…), tỷ lệ, khổ giấy; ô khung tên tự điền từ Dự án.
   - **Bảng quản lý bộ bản vẽ** (kiểu Sheet Set Manager nhưng cho khung trên Model) ở tab Xuất bản: cây theo nhóm; **bấm một bản vẽ →
     màn hình Model tự zoom vừa khung đó**; bấm khung trên bản vẽ → dòng tương ứng sáng lên; kéo thả sắp xếp → đánh số lại;
     danh mục bản vẽ tự sinh; in hàng loạt (mỗi khung = một trang, cửa sổ in = khung, tỷ lệ + khổ theo khung).
   - Kịch bản bản vẽ (kiến trúc, nội thất, lát sàn…) trên Model = bản chép tự cập nhật của mô hình (như trích đoạn P2c-4: chép
     nét theo bộ layer của kịch bản, cắt theo vùng, ⟳ Cập nhật tất cả để đồng bộ). Đổi lại: file nặng hơn, phải bấm ⟳.
   - Layout + viewport + VP freeze: làm sau bản 1 (ADR riêng), dùng lại dữ liệu khung bản vẽ.
5. **Đổi tên ngắn**: Shop Tường → Tường; Cài đặt → Tiêu chuẩn; Công trình → tách Dự án + Trục & Cos; Khối lượng CK → Thống kê;
   Tổng quan → Trợ giúp.

## Hệ quả

- Module giữ nguyên ranh giới code (Project, Walls, Settings, Components…); một module có thể đóng góp nhiều icon
  (vd. Walls → Tường + Cửa) — `PaletteTabRegistration` thêm Icon, ShortName, Subtitle, Stage.
- Lộ trình P3–P6 cũ sắp lại thành R1–R8 (docs/plan.md). Bảng quản lý bộ bản vẽ (khung trên Model + zoom) đưa lên sớm ở R1b
  vì giúp làm việc hằng ngày ngay cả khi các chặng dựng hình chưa xong.
- Theme: mọi màu dùng `DynamicResource` để đổi sáng / tối lúc chạy.
