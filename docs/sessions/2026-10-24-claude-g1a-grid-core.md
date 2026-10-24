# 2026-10-24 — Claude Code (web) — G1a: lõi lưới trục v2 (Core + test)

Nhánh / PR: `claude/g1a-grid-core`

## Người dùng yêu cầu
- "Đã merge, tiếp tục" sau PR #4 (spec lưới v2 bản 3) → làm G1a. G0 (thử R6b) do người dùng làm song song; G1a chỉ thêm code Core mới,
  không đụng `Annotations` → không phải chờ G0 (G1b mới phải chờ).

## Đã làm
- `Geometry/Curve2.cs`: `Curve2` (thẳng | cung), `Angles`, `CurveIntersect` (thẳng × thẳng / cung, cung × cung).
- `Grids/`: `GridSystem` (nhóm song song / quạt / cung đồng tâm, điểm gắn điểm / nút / cách trục, trục lẻ tương đối / tuyệt đối,
  `GridNodeRef`, `GridSystemStorage` v2 + migration từ v1), `GridMigration`, `GridLayout` (giải phụ thuộc + vòng lặp, độ dài tự động
  theo khối, nút, nhịp, bóng tên, khung bao, `ToShape` dạng v1), `GridSuggest`, `GridLint`, `GridEditor.RemoveAxis`, `GridTolerances`
  (+ mục `grid` trong `standards/project-defaults.json`, `ProjectSettings.Grid`).
- Spec grid-v2: thêm `side`, quy tắc "cùng khối" cho độ dài tự động, mục "Ghi chú G1a"; dòng G1b nhận thêm việc chuyển giao.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới (làm theo spec bản 3 / ADR-0009).

## Kiểm tra
- Test Core: 371 xanh (308 cũ + 63 mới), không cảnh báo biên dịch. So hình v1 ↔ v2 ≤ 0,01 mm trên 5 lưới v1.
- Chưa có chỗ nào gọi code mới → bản cài trong AutoCAD không đổi; không cần thử AutoCAD cho G1a.

## Còn dở / việc tiếp theo
- G0 (người dùng thử R6b) → G1b chuyển 26 file sang `GridLayout` (xem spec dòng G1b).
