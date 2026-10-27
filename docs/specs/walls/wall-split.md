# Tách tường — đổi kiểu MỘT đoạn tường (27/10)

Người dùng gửi ảnh (27/10): một tường kín hình chữ nhật (một polyline tường) đang chọn, khoanh một đoạn cạnh trên — "cắt riêng đoạn tường như trên và đổi
qua kiểu tường khác".

## Thao tác

- Mở bằng: nút **✂ Tách đoạn (đổi kiểu riêng)** trên mini panel tường (tường đang sửa), nút **✂ Tách tường** trên tab Tường, hoặc lệnh `TPA_WALL_SPLIT`.
- Tường cần tách: tường đang sửa trên mini panel (đúng một) → lựa chọn sẵn (một tường / block cửa của tường) → hỏi chọn.
- Dòng lệnh: `Điểm cắt thứ nhất trên tường hoặc [Cạnh]`.
  - **2 điểm** (bắt điểm như thường, điểm chiếu lên đường vẽ): đoạn giữa hai điểm thành tường riêng. Tường kín → lấy đoạn NGẮN giữa hai điểm.
  - **1 điểm + Enter**: cắt đôi tại điểm đó (tường kín → mở vòng tại đó, vẫn là một tường).
  - **C (Cạnh)** rồi bấm vào một cạnh: cả cạnh giữa hai góc (đoạn gốc giữa hai đỉnh) thành tường riêng — đúng ca trong ảnh.
- Xong: đoạn tách ra **được chọn sẵn + mini panel hiện** → đổi **Kiểu** (hoặc cao, lệch…) là áp ngay cho riêng đoạn đó. Tự trim lại chỗ nối. Một lần U
  hoàn tác cả lệnh tách.

## Quy tắc (Core `Walls/WallSplit.cs`, test `WallSplitTests`)

- Vị trí trên đường vẽ = chỉ số đoạn gốc + tỷ lệ (thẳng: theo chiều dài; cung: theo góc quét) → cung cắt ra vẫn là CUNG thật (bulge mới).
- Điểm cắt sát đầu tường hở / sát điểm cắt khác (< 10 mm) bị bỏ; không còn điểm cắt → báo, không đổi gì.
- Mọi đoạn giữ thông số tường gốc (kiểu, dày, cao, tầng, trát, đường vẽ trái / tim / phải, lệch). Đoạn dài nhất (không phải đoạn được chọn) giữ **mã tường
  cũ** (vẽ lại lên block cũ); các đoạn khác là tường mới.
- Cửa về đoạn chứa tâm cửa, giữ vị trí thật; cửa vắt qua chỗ cắt → đặt gọn trong đoạn đó + báo.
- Chỗ nối (`joins`) bỏ để tự trim tính lại; tường gắn lưới (`host`) → các đoạn bỏ gắn + báo.

## Thử tay

F 508–514 (`docs/user-guide/test-autocad-2021.md`).
