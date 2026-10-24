# Dựng tường từ lưới trục (gốc: tab MB Tường của sxCAD — gộp vào tab Shop Tường 19/10)

Trạng thái: **Nháp** (rút từ video 2 "Vẽ mặt bằng kiến trúc nhanh chỉ 3 phút" + ảnh `02-mb-tuong.png`) · Giai đoạn: P2
Lệnh: `TPA_GRID_FORM`, `TPA_WALL_ASSIGN`, `TPA_WALL_ADJUST`, `TPA_OPENING_PLACE`, `TPA_OPENING_SYNC`, `TPA_WALL_SCHEDULE`,
`TPA_DIM_OUTER`, `TPA_QTO_EXCEL`, `TPA_3D_BUILD` · Ảnh: `docs/reference/sxcad-ui/02, 06–13`

## Tiến độ

- **19/10: bỏ tab MB Tường**, mọi công cụ nằm trong tab Shop Tường (bố cục: docs/specs/walls/README.md). Áp tường dùng thông số
  nhóm 1–2 (tên, dày, cao, vật liệu, trát), LUÔN đặt giữa tim; lệch tim ở nhóm 4 (`Wall.AxisOffset`); đổi bề dày giữ tim.
- **P2b-2 (đã viết code, chờ build):**
  `TPA_GRID_FORM` (form 2 bảng trục, nhập nhanh nhịp, tên tự gợi ý A…Z bỏ I / O, xem trước; lưới = một BlockReference mang dữ liệu
  `tpa.grid`, sửa lại được, lưới dùng lần cuối lưu trong bản vẽ); `TPA_WALL_ASSIGN` (line / polyline / lưới → tách tại giao điểm →
  tường giữa tim; bỏ đoạn đã có tường; tự trim giao — nút chữ T / chữ thập theo wall-joins.md).
- Form lưới: ảnh xem trước có dim từng nhịp (hàng trong) + dim tổng (hàng ngoài) hai phương; bấm một dòng trong bảng → trục / nhịp
  đó tô vàng trên ảnh (dòng 0 = trục đầu, dòng k = nhịp k−1..k + trục k); dim cập nhật khi gõ.
- Chưa làm: tag tạm `T?-(…)` (P4 ghi chú), cột tại giao điểm (P3), Điều chỉnh, Đồng bộ cửa, Thống kê tường, Dim (bước sau).
- Lưới trục: trục chỉ dựng tường trong phạm vi giữa hai trục biên phương kia (đoạn thò ra + bóng tên không thành tường).

## Mục tiêu

Từ một lưới trục (nét tim) có sẵn, người dùng dựng xong tường + cửa + cột, có bảng thống kê, dim, Excel khối lượng và 3D
trong vài phút.

## Giao diện gốc sxCAD (ảnh 02 + 06) — chỉ để tham chiếu; TP-Arch xếp lại theo README

| Nhóm | Điều khiển |
| --- | --- |
| 1. Thông tin tường | Tên tường (T), Chiều cao tường (3600), Chiều dày tường (danh sách 100 / 200 / 220 / 300, gõ được), Chiều cao text (250); nút **Áp tường lên Mặt bằng** |
| 2. Điều chỉnh tường | Tên chọn (T), Chiều cao, Kích thước tường, Khoảng lệch + 3 nút lệch trái / tim / lệch phải; nút **Áp dụng** |
| Thống kê | **Thống kê Tường**, **Dim MB Tường**, **Xuất KL**, **Hiện form vẽ lưới trục mặt bằng** (+ ở ảnh 02: Xuất thống kê cấu kiện, nút bật / tắt tô sáng, Dim tường bao, Dim theo trục, Xuất khối lượng ra dự toán) |
| 3. Chèn cửa | Loại cửa (Cửa trượt, Loại 1 cánh, Loại 2 cánh…), BxH (1200x2100, 800, 1200…), Cao độ đáy (0 / 800…); nút **Đặt cửa**, **C**, **R**, **Đồng bộ** (ảnh 02: Đặt cửa / Giữa / Phải) |
| 4. Chèn cấu kiện khác | Loại cấu kiện, Kích thước BxH (1200x1200), Cao độ đáy; **Đặt cấu kiện khác**, **Vẽ cột**, **Chuyển đổi cột** (lệnh của module Components) |
| 5. Mặt cắt, 3D | Như các tab khác |

## Hành vi

1. **Hiện form vẽ lưới trục** (`TPA_GRID_FORM`): form có 2 bảng — trục dọc và trục ngang. Mỗi bảng nhập **số trục**,
   **khoảng cách** từng nhịp (sửa từng ô, hoặc nhập nhanh kiểu `3x3600 4500`) và **tên trục** (tự gợi ý 1, 2, 3… / A, B, C…, sửa được).
   Chọn điểm gốc → vẽ các nét tim (layer tim tường) + bóng tên trục ở đầu trục + ký hiệu cột tại giao điểm.
   Lưu cấu hình lưới vào bản vẽ để mở form lần sau thấy lại và sửa được.
2. **Áp tường lên mặt bằng** (`TPA_WALL_ASSIGN`): dòng lệnh "Chọn nét tim" → quét chọn line / pline (Enter = kết thúc).
   - Mỗi nét tim → tường **đặt giữa tim**, dày = Chiều dày tường, cao = Chiều cao tường; nét tim giữ nguyên.
   - Tường chia đoạn tại giao điểm với nét tim khác; tag tạm `T?-(200x3600)` giữa mỗi đoạn, cao chữ = Chiều cao text, xoay theo tường.
   - Tại giao điểm tim: cột vuông (kích thước = dày tường) nếu chưa có cột.
   - Nét tim đã áp tường rồi → hỏi cập nhật hay bỏ qua (không tạo trùng).
3. **Điều chỉnh** (`TPA_WALL_ADJUST`): chọn tường (hoặc lọc theo "Tên chọn") → đặt Kích thước, Chiều cao, Khoảng lệch +
   hướng lệch → Áp dụng. Lệch đo từ tim tới tim tường mới; vd. dày 100, lệch 50 về một phía = một mép trùng tim.
4. **Đặt cửa** (`TPA_OPENING_PLACE`): "Xác định điểm đầu [Center/Left/Right]:" — click trên tường; C / L / R quyết định
   điểm click là giữa / mép trái / mép phải của ô cửa → "Xác định hướng cửa:" — click về phía cửa mở (cánh vẽ cung về phía đó).
   Lặp đến khi ESC. Nút **C**, **R** = vào lệnh với sẵn chế độ Center / Right. Cửa cắt tường (tường tự vẽ lại).
5. **Đồng bộ** (`TPA_OPENING_SYNC`): chọn cửa đã đặt → gán Loại / BxH / Cao độ đáy đang chọn trên tab.
6. **Thống kê tường** (`TPA_WALL_SCHEDULE`): quét chọn (Enter = tất cả) →
   - Gộp các đoạn thẳng hàng cùng một trục, cùng dày, cùng cao thành **một tường** (vd. T4 dài 11500 qua nhiều nhịp).
   - Đặt tên theo **Quy tắc đặt tên do người dùng thiết lập** ở tab Cài đặt (docs/specs/settings/README.md): tiền tố (T),
     số bắt đầu, cách nhóm (cùng dài × dày × cao chung tên — mặc định như video / mỗi tường một tên), thứ tự đánh số
     (theo vị trí trái → phải, trên → dưới / theo kích thước / theo thứ tự chọn), định dạng số thứ tự trong nhóm (T4.1, T4.2).
     Tag đổi từ `T?-(…)` thành tên mới. Tên đã sửa tay (khóa tên) giữ nguyên.
   - Hỏi điểm đặt → chèn **BẢNG THỐNG KÊ CẤU KIỆN**: STT, Tên cấu kiện, Số lượng, L (mm), B (mm), H (mm).
7. **Dim MB tường** (`TPA_DIM_OUTER`): chọn vùng → chuỗi dim 4 phía: lớp trong theo cửa / tường, lớp ngoài theo trục.
8. **Xuất KL** → spec `qto-excel.md`. **Tạo mô hình 3D** → spec `model-3d.md`.

## Quy tắc tính toán (Core + test)

- Đoạn tường từ nét tim: tách tại mọi giao điểm với nét tim khác trong tập chọn (sai số `Tolerance.Length`).
- Gộp thẳng hàng: hai đoạn cùng phương (|cross| ≤ Tolerance.Unit), nối tiếp đầu–cuối, cùng dày / cao / lệch.
- Nhóm tên: khóa nhóm = (L làm tròn mm, B, H); sắp xếp nhóm để đánh số theo quy tắc chốt ở trên.

## Ca kiểm thử

| Ca | Đầu vào | Kết quả mong đợi |
| --- | --- | --- |
| Lưới 2×2 | 3 trục dọc × 3 trục ngang, dài 7000 / 4500 | 12 đoạn tường, 9 cột tại giao điểm |
| Gộp thẳng hàng | 3 đoạn 5000 + 2000 + 4500 cùng trục | 1 tường dài 11500, Excel liệt kê 3 đoạn "(tiếp)" |
| Nhóm tên | 2 tường 11500×200×3600 ở 2 trục khác nhau | cùng tên T4, số lượng 2, T4.1 / T4.2 |
| Lệch | dày 100, lệch 50 về trái | mép phải tường trùng tim |
| Cửa Center | click giữa đoạn, BxH 1200 | ô cửa đối xứng qua điểm click |

## Ngoài phạm vi

Nhận dạng tường từ cặp nét song song (bản vẽ không có tim) — để sau 1.0.

## Đã chốt (2026-10-18)

- Form lưới trục: số trục, khoảng cách, tên trục.
- Đánh số T1, T2…: tùy trường hợp → người dùng thiết lập quy tắc trong tab Cài đặt.
- "Đặt cấu kiện khác": chèn mẫu cấu kiện người dùng tạo sẵn (lanh tô cửa, móng, đà kiềng, giằng móng, ô văng…) từ
  Thư viện cấu kiện — spec `docs/specs/components/component-library.md` (module Components, P3). Ở tab MB Tường chỉ là
  nút gọi lệnh `TPA_COMPONENT_PLACE`; BxH và cao độ đáy trên tab ghi đè kích thước mặc định của mẫu.
