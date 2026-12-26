# Tách / gộp / bo góc tường (27/10)

Người dùng gửi ảnh (27/10): một tường kín hình chữ nhật (một polyline tường) đang chọn, khoanh một đoạn cạnh trên — "cắt riêng đoạn tường như trên và đổi
qua kiểu tường khác".

## Thao tác

- Từ 28/10 (lần 4) theo **nhịp BREAK của AutoCAD** (AGENTS.md mục 21), gõ tắt **BR1**; icon Tách tường trên tab Tường + mini panel.
- Chưa chọn sẵn: `Chọn tường (chỗ bấm = điểm cắt thứ nhất) hoặc [Cả cạnh (C)]` — rê → tim tường sáng cam + vòng tròn điểm cắt; chỗ bấm là điểm cắt thứ nhất (như BREAK).
  Đã chọn sẵn (tường đang sửa / lựa chọn sẵn một tường): `Điểm cắt thứ nhất hoặc [Cả cạnh (C)]`.
- `Điểm cắt thứ hai — đoạn giữa thành tường riêng (Enter = cắt đôi) hoặc [Điểm thứ nhất (F)/Xóa đoạn giữa (X)]`:
  - **2 điểm** (bắt điểm như thường, điểm chiếu lên đường vẽ): đoạn giữa hai điểm thành tường riêng. Tường kín → lấy đoạn NGẮN giữa hai điểm.
  - **Enter**: cắt đôi tại điểm 1 (tường kín → mở vòng tại đó, vẫn là một tường).
  - **F**: chọn lại điểm thứ nhất (như First point của BREAK).
  - **X**: bật / tắt **xóa đoạn giữa** (như BREAK thật — để hở), NHỚ cho lần sau (`CommandMemory.BreakErase`, mặc định tắt = đoạn giữa thành tường riêng).
  - **C** (ở bước 1) rồi bấm vào một cạnh: cả cạnh giữa hai góc (đoạn gốc giữa hai đỉnh) thành tường riêng (hoặc bị xóa khi bật X).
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

## Tách rời (như EXPLODE — người dùng yêu cầu 29/10, ảnh tường gấp khúc)

- Lệnh `TPA_WALL_EXPLODE`, gõ tắt **X1**, icon Tách rời tường (tab Tường + mini panel). Nhịp như EXPLODE: chọn tường (quét nhiều tường một lúc; tường đang sửa
  / lựa chọn sẵn dùng luôn) → mỗi đoạn (thẳng hoặc cung) của tường gấp khúc thành một tường RIÊNG, tự trim lại thành các góc L / T.
- Core `WallSplit.Explode` (test `WallSplitTests`): cắt tại mọi đỉnh (tường kín: mọi cạnh thành tường hở); đoạn dài nhất giữ mã + block cũ; cửa về đoạn chứa tâm cửa
  (giữ vị trí thật); đầu thật giữ bọc vữa / bo đặc, đầu mới mặc định; tường chỉ một đoạn → giữ nguyên + báo. Một bước UNDO.
- Khác với lệnh EXPLODE của AutoCAD (26/12, spec wall-loose.md bảng "Sửa tự do"): EXPLODE = nét thành của người dùng, tool thôi quản; X1 = vẫn là tường, chỉ tách từng đoạn.
- Core `WallSplit.Open` (26/12): bỏ một cửa mà để nguyên ô trống — tường tách thành hai đoạn hai bên ô cửa (cửa bị EXPLODE / đóng block); đầu tường ở ô trống giữ bọc vữa như má cửa.

## Gộp (ngược với tách)

- Từ 28/10 (lần 4) theo **nhịp JOIN của AutoCAD**, gõ tắt **J1**; icon Gộp tường trên tab + mini panel. `Chọn tường gốc hoặc nhiều tường cần nối` → chọn MỘT
  thì hỏi tiếp `Chọn các tường nối vào tường gốc`; tường đang sửa / lựa chọn sẵn dùng luôn (một tường = tường gốc). Mọi tường chạm đầu chuỗi được nối, không
  cần đúng thứ tự (Core `WallMerge.MergeAll`); tường không chạm / khác kiểu giữ nguyên + báo số. Tường gốc giữ mã.
- Core `WallMerge.Merge` (test `WallMergeCornerTests`): hai tường hở, cùng kiểu + dày + tầng, hai đầu chạm nhau (≤ 5 mm), thân tường cùng phía thật
  (mép trái / tim / phải + lệch tim khớp sau khi đảo chiều). Tường thứ hai vẽ ngược → đảo (mép trái ↔ phải, lệch tim đổi dấu, trát trái ↔ phải, hướng
  mở cửa đổi). Đỉnh nối thẳng hàng giữa hai đoạn thẳng bỏ đi → một đoạn. Hai đầu còn lại chạm nhau → tường kín. Cửa giữ vị trí thật. Tường gộp giữ mã
  tường thứ nhất; tường thứ hai xóa (cùng block cửa). Cao khác → lấy cao tường thứ nhất + báo. Gắn lưới → bỏ gắn + báo.
- 26/12 (AGENTS 37): lệnh Gộp tường (`MergeAll`) còn nối khi hai đường vẽ **chưa chạm hẳn** mà trên bản vẽ hai thân đã liền thành góc L (hai đường vẽ cắt nhau cách mỗi đầu không quá một bề dày, lệch hướng trên
  15° — cùng luật với chỗ nối góc `WallJoiner`; bản vẽ liền góc thì gộp được, hình y nguyên): hai đường vẽ kéo tới góc; hai đầu còn lại cũng gặp nhau như thế → tường kín. Hai tường vẽ theo hai mép khác nhau (mép trái / tim / phải) → đưa về mép của tường gốc,
  thân tường đứng yên (đường vẽ có cung thì giữ như cũ). Đầu nào liền đầu nào xét một lần trên các tường lúc đầu (`WallMerge.Links`), vì gộp dần thì đường vẽ dời sang mép khác. Hở trên cùng một đường, chữ T, hai tường song song kề nhau:
  không nối. Các chỗ khác trong tool gọi `Merge` vẫn đòi hai đầu chạm nhau.
- Chọn tường để gộp (26/12): bấm lần lượt từng tường của một phòng cũng được, dù cả phòng chung một nét (spec wall-loose.md "Chọn tường"). Trước đó AutoCAD chỉ nhận cú bấm đầu lên nét nên lệnh báo
  "chưa chọn tường nào để nối vào". Đang chọn sẵn một tường rồi gõ J1 thì tường đó là tường gốc, tim nó sáng trong lúc bấm các tường nối vào. Robot: `tach-gop-tuong`, `chon-nhieu-tuong`.

## Bo góc / vát góc (người dùng gửi ảnh "tường fillet / tường chamfer" 27/10; làm lại theo nhịp FILLET của AutoCAD 28/10 — AGENTS.md mục 21)

- Hai lệnh RIÊNG (người dùng chốt 28/10, lần 2): `TPA_WALL_FILLET` gõ tắt **F1** (bo) và `TPA_WALL_CHAMFER` gõ tắt **CHA1** (vát); icon Bo tường / Vát tường trên tab
  Tường (Bo cả trên mini panel). Mỗi lệnh NHỚ RIÊNG số của nó (`CommandMemory.FilletRadius` / `ChamferDistance`, mặc định 0 như AutoCAD). Nhịp như FILLET:
  1. `Bán kính 0 · uốn tường — chọn tường thứ nhất hoặc [Bán kính (R)/Bo đặc (T)/Nhiều góc (M)]` (vát: `… [Khoảng vát (D)/Vát đặc (T)/Nhiều góc (M)]`): rê chuột lên tường → nét tim đoạn đó sáng cam; bấm.
     Gõ R (D) → nhập số → quay lại bước 1 với số mới (nhớ cả lần sau, cả khi mở lại AutoCAD). M = bật / tắt nhiều góc.
  2. `Chọn tường thứ hai`: rê → xem trước kết quả với số đang nhớ; bấm → áp NGAY, tự trim (không hỏi số nữa). Nhiều → lặp tới Enter / ESC.
- Số 0 (cả vát 0) = chỉ kéo / cắt cho hai tường gặp nhau thành góc vuông.
- **T kiểu** (nhớ riêng từng lệnh): uốn tường (mặc định, như trên) ↔ **bo / vát đặc** (hai tường giữ riêng, lấp góc trong — spec wall-joins.md "Bo góc đặc").
  Người dùng chốt 28/10 (ảnh hai kiểu): kiểu 1 = cả thân tường uốn cong theo góc (dày đều); kiểu 2 = góc L / T giữ góc ngoài vuông, góc TRONG lấp đặc theo cung
  — đổi qua lại bằng T ngay trong lệnh bo, lần sau lệnh nhớ kiểu đang dùng.
  Bo / vát đặc trên MỘT tường liền gấp góc (bấm hai cạnh kề): tự tách tường tại đỉnh góc thành hai tường nối chữ L rồi bo đặc (người dùng báo 28/10: lệnh không chạy).
- **M = Nhiều góc** (như Multiple của FILLET): bật thì sau mỗi lần bo lệnh không thoát, bấm tiếp cặp tường khác; Enter / Esc để thoát. Mặc định tắt (bo một góc rồi thoát).
- **Góc đã bo / vát** (như AutoCAD trên polyline, người dùng chốt 28/10): bấm hai cạnh hai bên góc → CHA1 bỏ cung cũ, vát lại; F1 bỏ đoạn vát cũ, bo lại;
  số 0 → góc nhọn. Đoạn giữa chỉ được bỏ khi là cung, hoặc đoạn thẳng vát đối xứng (hai góc rẽ bằng nhau) — cạnh thật của tường (bậc thang) không bị bỏ.
  Core `WallFillet` (`Sharpen`).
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
