# ADR-0015: Triển khai phòng dùng mô hình BIM chung, bản vẽ triển khai là khung nhìn sinh lại

Trạng thái: Đã chốt (2026-11-02, người dùng chọn trong chat). Spec `docs/specs/project/room-deploy.md`.

## Bối cảnh

Kế hoạch "Room BIM Generator" người dùng gửi đề xuất mỗi phòng một bộ dữ liệu riêng (ROOM / WALL / FLOOR / BEAM / DOOR / WINDOW / OPENING có ID riêng). TP-Arch
đã có mô hình chung cho cả công trình: `tpa.wall` (cửa / cửa sổ / lỗ mở là `WallOpening`), `tpa.beam`, `tpa.slab`, `tpa.column`, `tpa.room` (biên, cao trần,
hoàn thiện), tầng & cos; khung nhìn (mặt cắt / mặt đứng / trích đoạn / kịch bản) sinh lại từ mô hình khi ⟳; sửa bằng lệnh AutoCAD đồng bộ qua EditSync; đối tác
qua ADR-0011. Một bộ dữ liệu phòng riêng sẽ thành nguồn thứ hai, lệch với mặt bằng chung, phải làm lại đồng bộ, đối tác, thống kê.

## Quyết định

- Triển khai phòng KHÔNG tạo đối tượng BIM riêng. Đầu vào: phòng `tpa.room` có sẵn hoặc polyline (→ phòng biên cố định `Room.FixedBoundary`; chưa có tường → dựng
  tường bao bằng tường thường của tool).
- Bản vẽ triển khai (mặt bằng phòng, 4 mặt đứng nội thất, ký hiệu mặt đứng) là KHUNG NHÌN sinh lại từ mô hình — envelope `tpa.roomdeploy` (TK2) trên block khung
  có tên + vân tay, lưu mã phòng + cạnh / hướng nhìn từng mặt đứng + tùy chọn hiện / bố trí; không lưu hình. ⟳ vẽ lại theo mô hình.
- Mặt đứng dùng bộ cắt sẵn có (`SectionCutter` + `SectionSolids`), thêm giới hạn chiều sâu + lọc theo phòng; mặt bằng phòng dùng cắt theo đa giác của trích đoạn.
- Code ở module Công trình (đã có `ViewRenderer` / `ViewUpdater`) + Core; tab Triển khai do module Công trình đăng ký.

## Hệ quả

- Sửa cửa / dầm / cao trần ở bất kỳ đâu (mini panel, lệnh AutoCAD, đối tác) → ⟳ → mặt bằng + mặt đứng đúng; không có xung đột hai nguồn.
- Thông số cửa / dầm / sàn KHÔNG nhập trong bảng triển khai (đã có công cụ riêng); bảng chỉ liệt kê và sửa nhanh qua lệnh có sẵn.
- Cần thêm trường cho phòng (dày hoàn thiện sàn, dày trần, biên cố định) — có mặc định, không tăng phiên bản.
