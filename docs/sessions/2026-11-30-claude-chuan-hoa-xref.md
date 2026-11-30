# 30/11 — Claude — chuẩn hóa mặt bằng xref (grill-me)

Người dùng: chọn xref trong file tổng → pick nét mẫu tường / cửa / cột / trục → tool vẽ cấu kiện chuẩn → triển khai ra bản vẽ. Grill-me 11 câu (spec
`docs/specs/project/xref-normalize.md`): ghi thẳng vào file xref, xóa nét gốc đã chuẩn hóa, mở xref thành tab (người dùng hỏi REFEDIT — AI giải thích 3 lý do không tận dụng
được), pick 1 mẫu + nhiều layer, tự tạo kiểu T<dày> (tường kín, bám nét, số lẻ, hatch chuẩn, mặt cắt không mất tường), cửa = kiểu + hình block, mã cửa chung ở file tổng,
hỏi tầng khi chuẩn hóa, một lưới chung, phòng + triển khai ở file tổng, sao lưu bản gốc vào thư mục cá nhân, chuẩn hóa lại 1 chạm. Chờ duyệt + file mẫu. Chưa code.

## Duyệt + X2 Core

Người dùng duyệt, gửi file mẫu (đọc bằng accoreconsole trên bản chép). Viết Core `WallTrace`; thử 4 lượt trên toạ độ thật (vẽ SVG so nét gốc): sửa bỏ sót tường lệch 2,8 mm
(chuẩn hóa hướng ngược chiều → tìm hai phía), dải "bè" ở hình chữ nhật nhỏ, rỗng hộp kỹ thuật thành tường 300 / 400 (lọc bằng hatch tường), lòng chữ U thành vùng (giữ lỗ).
Câu 12 hỏi khi thử: tường vát → tường vùng tự do. Test 9 bài.

## X1 + X2 AutoCAD (01/12)

Lệnh TPA_XREF_NORMALIZE / _DONE / _CANCEL (Session, Project) + TPA_XREF_WALLS (Walls), nhóm nút trên tab Triển khai. AI thử AutoCAD 2021 trọn vòng trên bản chép:
mở tab, sao lưu, hỏi tầng, 31 tường + 4 kiểu, xóa 67 nét gốc, Xong → lưu + tải lại xref (ảnh: tường chuẩn trong file tổng). Bản sao lưu thử đã xóa khỏi Documents.
Test 1682, build Release 3 bản. Chưa: vùng tự do, X3 cửa (tường còn chạy qua cửa).
