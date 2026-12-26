# Vẽ tường · Line/pline → Tường

Trạng thái: Đã duyệt · Giai đoạn: P1 · Lệnh: `TPA_WALL_DRAW`, `TPA_WALL_FROMCURVE`

## Thông số lấy từ tab Shop Tường (nhóm 1 + 2)

Tên tường, Vật liệu (danh sách từ Cài đặt), Bề dày, Vẽ từ (Mép trái / Tim / Mép phải), ☑ Có hatch tường theo vật liệu,
☐ Nhập trực tiếp chiều cao tường [3200] (không chọn → chiều cao tự tính từ Cài đặt), trát 4 mặt (`wall-finish.md`).

## TPA_WALL_DRAW

1. "Điểm đầu tường [N Từ nét/L Theo lưới]:" — ESC thoát êm. **N** → chạy `TPA_WALL_FROMCURVE`, **L** → chạy `TPA_WALL_ASSIGN` (tường theo lưới / nét tim) ngay trong
   lệnh (người dùng chốt 17/12: bỏ 2 nút Từ nét / Theo lưới trên tab Vẽ, thành "lựa chọn phụ dưới command lúc bấm vẽ tường"; tên lệnh và gõ tắt giữ nguyên).
2. Lặp: "Điểm tiếp theo <Enter = kết thúc> [Đóng/Lùi]:" (dây cao su từ điểm trước + xem trước hai mép tường).
   `Đóng` (gõ D, cần ≥ 3 điểm) → tường kín, kết thúc. `Lùi` (gõ L) → bỏ điểm cuối.
   Bấm lại **đúng điểm đầu** rồi Space cũng là tường kín (24/12, Core `WallPath.CloseLoop`): bốn góc liền, không còn thiếu ô vuông ở góc cuối. Hai đầu còn hở không quá
   bề dày tường (đang bật tự trim giao) và hai đoạn đầu / cuối đều thẳng → hai đoạn tự gặp nhau ở góc; bắt đầu giữa một mảng tường thẳng thì đoạn cuối chạy tiếp vào đoạn đầu. Hở rộng hơn
   thì giữ hở. Hình tạm đã hiện đúng như vậy trước khi bấm.
3. Enter với ≥ 2 điểm → tạo một tường. ESC → hủy, không tạo gì.
4. Dòng lệnh: "TP-Arch: đã vẽ tường T dày 110, cao 3200, dài 4.500 m."

## TPA_WALL_FROMCURVE

1. "Chọn line / polyline để chuyển thành tường:" (lọc LINE, LWPOLYLINE).
2. Mỗi đối tượng → một tường với thông số hiện tại; đường gốc giữ nguyên.
3. Polyline có cung → bỏ qua, báo số đối tượng bị bỏ qua.

## Vẽ ra bản vẽ (WallRenderer, sinh lại hoàn toàn từ dữ liệu)

| Phần | Layer (id cài đặt) |
| --- | --- |
| Nét tim (giữa 2 mép) | wall-axis |
| Mép trái, mép phải, nắp hai đầu (tường hở) | wall-edge |
| Nét trát mặt trái / phải (dời ra ngoài mép một khoảng = dày trát) | finish-inner / finish-outer theo kiểu trát |
| Hatch theo vật liệu (nếu bật và vật liệu có mẫu hatch) | wall-hatch |

- Tường DỪNG Ở MẶT CỘT cùng tầng (07/11): mép / trát / nắp / má cửa / hatch bỏ phần trong tiết diện cột — spec `docs/specs/components/columns.md` mục
  "Tường dừng ở mặt cột".

Thêm (khi chạy với lệnh AutoCAD có sẵn):

- MOVE / ROTATE / MIRROR tường bằng lệnh AutoCAD được: lần đọc sau gộp phép biến đổi vào đường vẽ (mirror → đảo thứ tự
  điểm để mép trái vẫn đúng phía), lần vẽ lại đặt BlockReference về gốc toạ độ.
- COPY tường: hai tường dùng chung block cho tới lần sửa đầu tiên — khi sửa, tường được tách block riêng.
  (Id trùng sau COPY sẽ xử lý ở P2 cùng đánh số.)

## Quy tắc hình học (Core: `WallGeometry`)

- Khoảng dời mép trái `oL` = 0 (vẽ từ mép trái) | t/2 (tim) | t (mép phải); mép phải `oR = t − oL`.
- Mỗi đoạn dời song song; hai đoạn liền kề nối bằng giao điểm hai đường thẳng (miter). Hai đoạn thẳng hàng → dùng điểm dời.
  Góc quá nhọn (điểm giao cách đỉnh > 10 × dày) → dùng điểm dời của đoạn sau (tránh gai nhọn).
- Tường kín: nối cả đỉnh đầu; hatch = vùng giữa hai vòng.

## Ca kiểm thử

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Mép trái | (0,0)→(4500,0), dày 110 | mép trái y = 0, mép phải y = −110, tim y = −55 |
| Tim | như trên | mép trái y = 55, mép phải y = −55 |
| Chữ L | (0,0)→(4000,0)→(4000,3000), tim, dày 200 | góc mép ngoài (4100,−100), góc mép trong (3900,100) |
| Kín | hình chữ nhật 4000×3000, tim, dày 200 | 2 vòng kín, diện tích hatch = 4200×3200 − 3800×2800 |
| Điểm trùng | (0,0),(0,0),(3000,0) | 2 điểm |
