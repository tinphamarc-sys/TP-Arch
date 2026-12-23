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
