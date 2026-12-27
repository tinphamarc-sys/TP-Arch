# Đặc tả tính năng (specs)

Mỗi tính năng có một spec TRƯỚC khi code (`docs/specs/<module>/<tinh-nang>.md`, theo [_template.md](_template.md)).
Claude đọc spec + interface liên quan thay vì đọc toàn bộ code cũ — tiết kiệm token và tránh đoán sai yêu cầu.

Quy trình: viết spec (Plan mode) → chủ dự án duyệt → code + test → đánh dấu spec "Đã làm" + ghi lệnh/file liên quan.

## Mục lục theo module

- `ui/` — **Giao diện theo quy trình** (thanh icon, bố trí chức năng, mini panel) — [ui/README.md](ui/README.md), ADR-0007.

- `project/` — **Khung công trình** (tab Công trình): tầng / cao độ, lưới trục chung, khung nhìn — [project/README.md](project/README.md), ADR-0006; bản vẽ theo kịch bản (R5a) — [project/scenarios.md](project/scenarios.md); mặt cắt / mặt đứng có cấu kiện (R5b) — [project/sections.md](project/sections.md); bảng nhỏ "Khung nhìn" của đường cắt, mặt cắt, mặt đứng, trích đoạn — [project/view-panel.md](project/view-panel.md); mô hình 3D (R5c) — [project/model-3d.md](project/model-3d.md); dim + tag tự động (R6b) — [project/annotations.md](project/annotations.md); lưới trục v2 (G1–G7) — [project/grid-v2.md](project/grid-v2.md); tag v2 + ký hiệu theo công ty (T1–T4) — [project/tags-v2.md](project/tags-v2.md).
- `settings/` — tab Cài đặt.
- `walls/` — tab Shop Tường (gồm dựng tường từ lưới trục, cửa, trim giao).
- `components/` — cấu kiện, khối lượng CK.
- `interior/` — phòng, hoàn thiện, đồ nội thất (R4).
