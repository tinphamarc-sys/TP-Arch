# 2026-10-29 — Claude Code (web) — Ảnh nhỏ Trục & Cos + bảng lưới có nút Lưu

Nhánh / PR: `claude/jolly-feynman-2xr104`, cùng PR #34 (tách rời tường X1).

## Người dùng góp ý (ảnh tab Trục & Cos + bảng "Sửa lưới trục", ghi chú đỏ)
- Hai ảnh nhỏ trên tab (mặt đứng tầng, lưới trục) "khó nhìn quá".
- Bảng lưới "không có nút lưu nên không thể lưu lưới trục đã thiết lập vào tool".

## Đã làm
- Ảnh nhỏ vẽ riêng cho cỡ palette: `ElevationPreview.RenderThumbnail` (theo điểm ảnh: rộng 250, chữ 11, nét 1, cao theo số tầng, chữ không chồng),
  `GridPreview.RenderThumbnail` (bóng to, chữ đậm, nét dày, bỏ dim li ti). Ảnh là nút mở bảng (viền cam khi rê chuột).
- Bảng lưới làm lại theo mẫu "bảng giữa màn hình": chân bảng Hủy + nút cam có icon Lưu ("Lưu" / "Đặt lưới" / "Vẽ lưới"), dòng nhắc (thông báo / lỗi thay chỗ);
  thẻ Mẫu lưới: chọn + icon Dùng / Xóa, ô tên + Lưu mẫu luôn bấm được (tên trống → Core `PersonalGridLibrary.SuggestName` "Lưới 5 × 4 trục", trùng → "(2)");
  thanh icon thêm nhóm song song / quạt / cung, trục phụ, trục lẻ, từ nét CAD, xóa (5 icon mới trong Dark.xaml); nhãn ngắn thẳng cột + đơn vị, ví dụ vào chú
  thích; thẻ Chung (đoạn thò, bóng hai đầu, đi theo lưới); icon Kiểm tra lưới + chú giải màu trong ô xem trước.
- 1 test mới (875 xanh), biên dịch thử sạch. Spec README "Giao diện làm lại", grid-v2 ghi chú cuối, F 642–647.

## Còn lại
- Chờ người dùng thử F 642–647 (và F 638–641 của X1).
- Việc tiếp UI4: các tab còn lại theo cùng mẫu.
