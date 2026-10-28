# Tách / gộp / bo góc tường (27/10)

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

## Xem trước khi tách (người dùng yêu cầu 27/10, lần 2)

- Trong lệnh tách, rê chuột: chưa bấm điểm 1 → vòng tròn đỏ tại điểm cắt (điểm chiếu lên đường vẽ); đã bấm điểm 1 / chế độ Cạnh → hai mép + hai đầu của
  đoạn SẼ TÁCH RA tô cam + vòng tròn ở hai điểm cắt (`ShowSplitPreview`, Core `WallSplit.CutPoint` / `AtPoints` / `Edge`). Không ghi bản vẽ, không vào UNDO.

## Gộp (ngược với tách)

- Nút **⧉ Gộp** trên mini panel tường (tường đang sửa = tường thứ nhất, bấm tường thứ hai), **⧉ Gộp tường** trên tab Tường, lệnh `TPA_WALL_MERGE`
  (hai tường đang sửa / lựa chọn sẵn hai tường / chọn lần lượt).
- Core `WallMerge.Merge` (test `WallMergeCornerTests`): hai tường hở, cùng kiểu + dày + tầng, hai đầu chạm nhau (≤ 5 mm), thân tường cùng phía thật
  (mép trái / tim / phải + lệch tim khớp sau khi đảo chiều). Tường thứ hai vẽ ngược → đảo (mép trái ↔ phải, lệch tim đổi dấu, trát trái ↔ phải, hướng
  mở cửa đổi). Đỉnh nối thẳng hàng giữa hai đoạn thẳng bỏ đi → một đoạn. Hai đầu còn lại chạm nhau → tường kín. Cửa giữ vị trí thật. Tường gộp giữ mã
  tường thứ nhất; tường thứ hai xóa (cùng block cửa). Cao khác → lấy cao tường thứ nhất + báo. Gắn lưới → bỏ gắn + báo.

## Bo góc / vát góc (người dùng gửi ảnh "tường fillet / tường chamfer" 27/10; làm lại theo nhịp FILLET của AutoCAD 28/10 — AGENTS.md mục 21)

- Hai lệnh RIÊNG (người dùng chốt 28/10, lần 2): `TPA_WALL_FILLET` gõ tắt **F1** (bo) và `TPA_WALL_CHAMFER` gõ tắt **CHA1** (vát); icon Bo tường / Vát tường trên tab
  Tường (Bo cả trên mini panel). Mỗi lệnh NHỚ RIÊNG số của nó (`CommandMemory.FilletRadius` / `ChamferDistance`, mặc định 0 như AutoCAD). Nhịp như FILLET:
  1. `Bán kính 0 — chọn tường thứ nhất [R bán kính · M nhiều]` (vát: `Vát 0 — … [D khoảng vát · M nhiều]`): rê chuột lên tường → nét tim đoạn đó sáng cam; bấm.
     Gõ R (D) → nhập số → quay lại bước 1 với số mới (nhớ cả lần sau, cả khi mở lại AutoCAD). M = bật / tắt nhiều góc.
  2. `Chọn tường thứ hai`: rê → xem trước kết quả với số đang nhớ; bấm → áp NGAY, tự trim (không hỏi số nữa). Nhiều → lặp tới Enter / ESC.
- Số 0 (cả vát 0) = chỉ kéo / cắt cho hai tường gặp nhau thành góc vuông.
- Core `WallFillet.Apply`: đoạn ĐẦU / CUỐI được bấm của mỗi tường kéo dài / cắt tới giao của hai đường vẽ, giữ phần chứa chỗ bấm (như FILLET); R = 0 → chỉ kéo / cắt
  (hai tường gặp nhau, tự trim thành góc L, khác kiểu vẫn được); R &gt; 0 / vát → gộp (`WallMerge`, cần cùng kiểu + cùng phía thân) rồi bo / vát đỉnh góc
  (`WallCorner`). Hai cạnh kề của cùng một tường → bo / vát đỉnh chung. Song song, đoạn cong, đoạn giữa tường, cắt hết tường → báo, không đổi.
- Kích thước đo trên **mặt trong** của góc (phía trong chỗ rẽ), như người vẽ đo (Core `WallCorner`):
  - bo: bán kính mặt trong R → bán kính trên đường vẽ = R + e; cung tiếp tuyến hai cạnh (bulge = tan((π − φ)/4), dấu theo chiều rẽ);
  - vát: khoảng vát d dọc mặt trong tính từ góc trong → khoảng cắt trên đường vẽ = d + 2e / sin φ;
  - e = khoảng từ đường vẽ tới mặt trong (về phía trong góc): rẽ trái = `LeftFaceOffset`, rẽ phải = dày − `LeftFaceOffset`; φ = góc trong giữa hai cạnh.
- Cắt quá dài so với cạnh → báo, không đổi. Cửa giữ vị trí thật; cửa sát góc vừa bo / vát → báo; cửa rơi vào phần bị cắt → báo, không đổi.

## Thử tay

F 508–514 (tách), F 515–523 (xem trước, gộp, bo / vát) — `docs/user-guide/test-autocad-2021.md`.
