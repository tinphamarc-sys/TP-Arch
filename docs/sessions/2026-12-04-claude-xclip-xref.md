# 04/12 — Claude — Mặt bằng triển khai thiếu xref "InvalidInput"

Người dùng (ảnh ABC_HOUSE, phòng P2 chữ L): "Chưa chèn được xref ABC_MB_T1_XREF vào mặt bằng triển khai (InvalidInput)" — "fix hoàn toàn lỗi này".

Tìm gốc: lỗi từ `DetailRenderer.Clip` (SpatialFilterDefinition). AutoCAD người dùng đang mở ABC_HOUSE (chưa lưu bộ P2) → chép ABC_MB_T1_XREF.dwg, đọc tường / cột bằng accoreconsole (LISP),
test tạm dựng lại đường bao của mọi vùng kín (lưới điểm 250 mm) theo đúng đường của bộ triển khai (FindBoundary → Analyze → Boundary + Flatten + dọn như Clip): phòng chữ L 50 m² có cạnh
0,0014 mm (đỉnh (-2105,219 / -2105,218) sau nới cạnh + nắn) và nhiều đỉnh gần thẳng hàng; `Clip` chỉ bỏ ≤ 0,001 mm.

Sửa: Core `DeployMarkupRules.Tidy` (≤ 1 mm) cuối `BoundaryOutline` (+ 2 test với đường bao thật); `Clip` sai số 0,5 mm. Chạy lại test tạm: 47 vùng × 5 tỷ lệ × 9 kiểu viền sạch.
Test 1826, build 2021 + 2025. Chưa chạy AutoCAD — chờ F 1340 (bộ P2 cũ: xóa rồi triển khai lại).
