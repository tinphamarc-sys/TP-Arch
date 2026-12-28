# ADR-0037 — Nút icon nét mảnh (kiểu F), một tab Vẽ, đổi mặt bằng / cắt / đứng ở dòng lệnh

- Ngày: 2026-12-28
- Trạng thái: Chấp nhận — người dùng duyệt demo 28/12 (`docs/reference/kieu-f/demo.html`) và chốt ba điều: "một tab Vẽ", "gom thành nhóm Chuẩn hóa như ảnh", "bỏ Hàng kiểu hay dùng"
- Thay trong ADR-0035: nút là hình minh hoạ 64 × 40, tab Vẽ tách làm Kiến trúc và Nội thất, nút "từ nét / từ block" nằm rải ở từng nhóm, hàng "vẽ ngay". Thay trong spec `ui/draw-any-view.md`: ba nút
  Bằng · Cắt · Đứng ở đầu tab.
- Giữ của ADR-0035: tab theo thứ tự làm hồ sơ, bấm mẫu là làm luôn, khung tên dự án gõ thẳng, xóa thì kèm Hoàn tác.

## Bối cảnh

Người dùng 28/12, kèm ảnh tab Vẽ kiểu D trong bản 0.6.3 đang dùng: "tôi muốn điều chỉnh để các tab không còn phân chia ra mặt bằng, mặt đứng, mặt cắt nữa vì người dùng có thể thay đổi chức năng đó
nhanh dưới thanh command, các nút icon nên điều chỉnh lại tinh tế hơn như kiểu này, cho tôi xem lại demo".

Kiểu E (ADR-0035) do AI tự chốt 24/12, chưa phát hành. Nút to nên tab phải lăn chuột, mắt phải đi xa giữa các nút. Hàng Bằng · Cắt · Đứng chiếm một dòng mà dòng lệnh đã có M / C / D.

## Quyết định

1. **Nút = icon nét mảnh 20 px + chữ mờ 10,5 px dưới icon, không nền, không viền.** Trung tính; cam chỉ khi rê chuột hoặc lệnh đang chạy (giữ luật 18/12: không nút nào nổi bật sẵn).
2. **Tên nhóm ở cột trái**, vạch mảnh giữa các nhóm, bấm tên = thu / mở. Hàng Sửa chỉ icon.
3. **Một tab Vẽ**: tường, cửa, kết cấu, nội thất, sàn, trần, chuẩn hóa, sửa — cao 660 px là thấy hết, không lăn.
4. **Nhóm Chuẩn hóa** gom mọi nút lấy từ nét CAD, từ block, xref; icon có bốn góc ngắm để phân biệt với nút vẽ.
5. **Tab không chia mặt bằng / cắt / đứng.** Đổi bằng **M / C / D** ngay ở lời nhắc của lệnh vẽ. Đầu tab và bảng nhỏ ghi hình đang vẽ ("Vẽ tường · Mặt cắt"). Lệnh sau vẽ tiếp ở hình đó; mở AutoCAD
   lần sau thì về mặt bằng, vì trên tab không còn chỗ nào báo trước.
6. **Tab chỉ có nút, không có hàng kiểu hay dùng** (T110, D1, giường…). Kiểu chọn trên bảng nhỏ lúc đang vẽ.
7. **Thanh tab chỉ icon**; nút ở góc phải đầu khung hiện / ẩn tên tab, nhớ trên máy.
8. Icon là dữ liệu nét trong Core (`ToolIcons`), có test: nút thiếu icon, icon không ai dùng, hai icon giống nhau, nét ra ngoài khung 20 × 20 đều đỏ.

## Hệ quả

- Lệnh, gõ tắt, dữ liệu bản vẽ không đổi. Tab nhớ từ bản trước ("interior", "walls"…) mở về tab Vẽ (`CommandPlacements.CurrentTab`).
- Thêm nút mới = một dòng `CommandPlacements` và một icon `ToolIcons`.
- Bỏ `ToolPictures`, `PictureButton`, `ToolPictureView`, `TileGrid`, `DrawViewSwitch`, `FurnitureStrip`; `QuickStrip` chỉ còn trong bảng nhỏ vẽ trên mặt cắt, mặt đứng. Hình minh hoạ to chỉ còn trong bảng nhỏ, nơi có số đo gõ trên hình.
