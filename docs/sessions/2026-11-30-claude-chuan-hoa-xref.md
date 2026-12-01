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

## X3 cửa (01/12)

Đầu phiên: THU-NHANH.bat lỗi "branch already used by worktree" — bản làm việc tạm của AI giữ nhánh → nhả (worktree AI luôn detached từ nay).
Core `Project/XrefDoors` (dò ô cửa từ nét block trên tường tool, nối khe giữa hai tường thẳng hàng, kiểu cửa theo mẫu + bề rộng, mã max + 1) + `DoorSamples.FromPlanFrame`
(mẫu mặt bằng từ hình block). Lệnh `TPA_XREF_DOORS` (Walls) + nút Cửa; sổ mẫu cửa chép file tổng ↔ tab xref. AI thử AutoCAD 2021: 6 cửa (D3–D5, S2), nối 1 khe,
chạy lại không đặt chồng, Xong → file tổng nhận sổ mẫu + kiểu. Bấm cửa sổ nằm trong tường trúng tường tool → tìm block bao chỗ bấm (sửa sau lần thử đầu).
Test 1693, build Release 3 bản. Chưa: cửa trên tường vùng tự do, block cửa lồng trong block.
