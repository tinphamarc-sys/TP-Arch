# 04/12 — Claude — Mặt bằng triển khai thiếu xref "InvalidInput"

Người dùng (ảnh ABC_HOUSE, phòng P2 chữ L): "Chưa chèn được xref ABC_MB_T1_XREF vào mặt bằng triển khai (InvalidInput)" — "fix hoàn toàn lỗi này".

Tìm gốc: lỗi từ `DetailRenderer.Clip` (SpatialFilterDefinition). AutoCAD người dùng đang mở ABC_HOUSE (chưa lưu bộ P2) → chép ABC_MB_T1_XREF.dwg, đọc tường / cột bằng accoreconsole (LISP),
test tạm dựng lại đường bao của mọi vùng kín (lưới điểm 250 mm) theo đúng đường của bộ triển khai (FindBoundary → Analyze → Boundary + Flatten + dọn như Clip): phòng chữ L 50 m² có cạnh
0,0014 mm (đỉnh (-2105,219 / -2105,218) sau nới cạnh + nắn) và nhiều đỉnh gần thẳng hàng; `Clip` chỉ bỏ ≤ 0,001 mm.

Sửa: Core `DeployMarkupRules.Tidy` (≤ 1 mm) cuối `BoundaryOutline` (+ 2 test với đường bao thật); `Clip` sai số 0,5 mm. Chạy lại test tạm: 47 vùng × 5 tỷ lệ × 9 kiểu viền sạch.
Test 1826, build 2021 + 2025. Chưa chạy AutoCAD — chờ F 1340 (bộ P2 cũ: xóa rồi triển khai lại).

## Lượt 2 — người dùng thử PR #74

Ảnh: "DIM LỖI" (dim mặt bằng + mặt cắt xiên), "ĐƯỜNG BAO LÀ NÉT THẲNG SẠCH ĐIỂM TỰ ĐỘNG TÍNH TOÁN SONG SONG VỚI TƯỜNG", mặt cắt thấy nét cột nằm sau tường, nét cột
đâm xuyên tới sàn. Hỏi 1 câu → người dùng: "mặt cắt tool vẽ ra phải đúng quy luật hình chiếu … nét thấy của tường cột trên mc chỉ kéo tới trần thạch cao, kiểu như trần thạch
cao che lại".

Gốc (test tạm đọc tường xref ABC): (1) `RoomGeometry.AxisAngle` lấy hướng cạnh DÀI NHẤT — phòng P2 cạnh dài nhất là tường ngoài 7250 mm xiên 1,13° → cả dim / mặt cắt xiên;
(2) `Straighten` bước đẩy bậc coi tường xiên 1,13° là song song, đẩy cạnh ngang ra rồi bước kéo xiên không cắt được cạnh kề → gãy khúc ngang + xiên; (3) mặt cắt chỉ lấy cấu kiện
kết cấu làm vật thể, tường không che; nét thấy cắt ở `topCut` (đỉnh vùng cắt, qua cả khoảng trần + sàn trên).

Sửa: (1) trục chính = phương (gom ±0,2°) có tổng chiều dài cạnh lớn nhất; (2) bậc + cạnh xiên ≤ 10° gộp thành một cạnh song song cạnh dài hơn, đặt ra ngoài cùng; (3) `SectionCutter.Build`
thêm `occluders` (che, không vẽ) — mặt cắt phòng đưa tường hoàn thiện cùng tầng vào; nét thấy cột / dầm cắt ở `seenTop` như nét thấy tường. Test mới: trục phòng L, tường xiên
giữ song song, bậc + xiên gộp một cạnh, tường che cột. Test 1829, build 2021 + 2025. Chưa chạy AutoCAD — F 1341–1343 (bộ cũ: ⟳ hoặc triển khai lại).
