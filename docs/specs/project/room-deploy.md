# Triển khai phòng (Room BIM Generator) — tab "Triển khai"

Trạng thái: TK1 đã code (02/11) · TK2–TK5 chưa làm. ADR-0015. Kế hoạch gốc: người dùng gửi 02/11 ("PHÁT TRIỂN 1 tab mới… TRIỂN KHAI PHÒNG NHANH").

## Người dùng chốt (02/11)

1. **Dùng mô hình BIM chung** của TP-Arch (tường + cửa / cửa sổ / lỗ mở, dầm, sàn, cột, phòng, tầng) — KHÔNG làm bộ dữ liệu riêng mỗi phòng. Triển khai phòng
   = tạo bản vẽ (mặt bằng phòng + 4 mặt đứng nội thất) từ mô hình đó → mọi hình một nguồn; sửa cửa ở đâu cũng là MỘT cửa, ⟳ là mọi hình cập nhật.
2. **Polyline chưa có tường quanh** → dựng tường bao (kiểu tường chọn), thân tường PHÍA NGOÀI polyline (polyline = mặt trong thông thủy), tự nối góc.
3. **Mặt bằng điện / đèn – công tắc / máy lạnh để chặng sau** (chưa có đối tượng điện — cần thư viện ký hiệu điện riêng).

## Quy trình người dùng (đích cuối TK3)

Tab Triển khai → **Triển khai phòng** → chọn phòng có sẵn HOẶC polyline → bảng giữa màn hình (thông số + xem trước mặt bằng + 4 mặt đứng, vẽ từ đúng kết
quả sẽ tạo) → chỉnh → **Triển khai** → mặt bằng phòng + 4 mặt đứng + ký hiệu mặt đứng ở tâm phòng; ⟳ cập nhật khi mô hình đổi.

## Chặng

| Chặng | Nội dung |
| --- | --- |
| TK1 | Phòng từ polyline + phân tích hình học + tường bao — **đã code 02/11** |
| TK2 | Mặt đứng nội thất (SectionCutter giới hạn sâu, lọc theo phòng) + mặt bằng phòng (cắt theo đa giác) + ký hiệu mặt đứng + ⟳ |
| TK3 | Tab Triển khai + bảng Triển khai phòng có xem trước trực tiếp |
| TK4 | Mặt bằng theo kịch bản (tường xây / lát sàn / trần / nội thất) cắt theo phòng + đặt vào khung bản vẽ |
| TK5 | Mẫu triển khai phòng (lưu / nhân bản / nhập / xuất, mặc định) |
| Sau | Mặt bằng điện + thư viện ký hiệu điện; bấm cửa trên mặt đứng → mini panel cửa; mặt đứng trải phẳng tường cong; hốc / tủ âm / hộp gen |

## TK1 (đã code 02/11)

- **Core `Interior/RoomGeometry`** (test `RoomGeometryTests`):
  - `Validate(points, closed, bulges)` — lỗi tiếng Việt: chưa khép kín (polyline mở có điểm cuối trùng đầu coi như kín), < 3 đỉnh, cạnh < 50 mm, tự cắt (vị trí),
    diện tích < 0,1 m². Không tạo phòng / tường khi có lỗi.
  - `Densify(points, bulges)` — cạnh cung chia dây cung võng ≤ 0,5 mm (như tường cong); `Analyze` gộp lại thành cung thật (`ArcFit`).
  - `Analyze(boundary)` → `RoomAnalysis`: điểm ngược chiều kim đồng hồ, diện tích / chu vi (cung thật), tâm (`Polyline2.Centroid`, chung với sàn), cạnh
    (`RoomEdge`: dài thật, hướng, pháp tuyến ra ngoài, cung), dạng (`Rectangle` / `Orthogonal` / `Polygon` / `Curved`), trục chính (phương cạnh dài nhất,
    về [−45°, 45°)).
  - **4 mặt đứng gợi ý** (`PickElevations`): A trên, B phải, C dưới, D trái theo trục chính — mỗi phía cạnh DÀI NHẤT có pháp tuyến ra ngoài lệch ≤ 45°; phía
    không có cạnh → bỏ. Không coi phòng nào cũng chữ nhật: phòng xoay, chữ L, đa giác, có cung đều chạy. `PickEdge` cho người dùng chọn cạnh bất kỳ.
  - `LabelPoint` — điểm đặt tag nằm TRONG phòng (chữ U / L: tâm rơi ngoài → giữa đoạn trong dài nhất qua tâm).
- **Phòng** (`tpa.room`, không tăng phiên bản — thêm trường có mặc định): `FixedBoundary` (⟳ / `TPA_ROOM_UPDATE` không tìm lại biên theo tường, chỉ cập nhật
  cos), `FloorFinishThickness` (mặc định 50), `CeilingThickness` (0 = không vẽ dày); `StructuralFloorElevation`, `CeilingElevation`.
- **`TPA_ROOM_FROM_PLINE`** (module Nội thất, ribbon "Phòng từ polyline"): chọn polyline kín → kiểm tra → phòng biên cố định tại tầng đang vẽ (tên / hoàn thiện
  mặc định như Đặt phòng, cao trần theo tầng); chỗ đã có phòng → bỏ qua + báo. Polyline giữ nguyên.
- **`TPA_WALL_AROUND`** (module Tường, ribbon "Tường bao phòng"): chọn polyline kín → kiểm tra → MỘT tường kín theo kiểu đang chọn, ngược chiều kim đồng hồ →
  vẽ từ mép trái, thuận chiều → mép phải (thân tường luôn phía ngoài), giữ cung, tự nối. Polyline giữ nguyên.
