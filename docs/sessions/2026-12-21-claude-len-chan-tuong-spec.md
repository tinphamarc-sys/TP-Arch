# 21/12 — Claude — Len chân tường (spec + demo)

**Yêu cầu**: "tận dụng lại công cụ vẽ chỉ trần để làm nút vẽ len chân tường, nằm trong mục Sàn trong tab công cụ vẽ, cho xem demo trước".

**Đã làm**: demo `docs/reference/len-chan-tuong/demo-len-chan-tuong.html` (dựng lại từ demo thư viện chỉ trần: tab Vẽ có nhóm Sàn, mặt bằng phòng có cửa đi / cửa sổ + ô phóng to má cửa,
mặt cắt nhiều điểm ở chân tường, mini panel 304 px). Hỏi 7 câu từng câu một (grill-me), ghi vào spec `docs/specs/interior/skirting.md`:
1 nhóm Sàn mới (Tạo sàn giữ ở Kết cấu) · 2 tự cắt ở cửa đi mọi cách vẽ + gạt Liền · 3 mặt bằng = MỘT polyline trùng nét mặt tường (người dùng tự trả lời, khác đề xuất "viền") ·
4 thư viện riêng · 5 thay hẳn len cũ của triển khai phòng (khác đề xuất) · 6 Bảng len riêng · 7 cos theo sàn như chỉ trần.

**Chưa code** — chờ người dùng duyệt demo. Nhánh nền `claude/chi-tran-4` (dùng `MoldingModeKeys` nhớ cách vẽ).
