# Trim giao tường (L / T / X) — spec

Lệnh: `TPA_WALL_TRIM` (nút "Trim giao tường" + ô "Tự trim giao", nhóm 3 "Vẽ / Sửa" tab Shop Tường; ribbon "Tường").
Code: Core `WallJoins` (dữ liệu), `WallJoiner` (tính), `WallGeometry` (áp khi vẽ), `WallQuantities` (khối lượng) — test `WallJoinTests`.

## Nguyên tắc

- Mỗi tường vẫn là MỘT đối tượng riêng; chỗ giao được tính ra và **lưu trong dữ liệu tường** (`Wall.joins`) → mỗi tường tự vẽ đủ
  (mở bản vẽ ở đâu cũng đúng), không cần đọc tường khác lúc vẽ.
- Kết quả trên mặt bằng = **đường bao của phần hợp các tường**: không còn nét mép / nắp nào nằm bên trong chỗ giao; hatch không chồng.
- Bộ tính là hàm thuần của hình học: tính lại trên toàn bộ tường trong không gian đang mở (Model / Layout) → ra cùng kết quả,
  tường nào có `joins` đổi mới vẽ lại.
- Chỉ đoạn thẳng (tường cung chưa hỗ trợ). Tường đánh dấu "Không trim" (`noJoin`) bị bỏ qua cả hai chiều.

## Nhận dạng chỗ giao (tol = bề dày tường đang xét)

| Loại | Điều kiện | Xử lý |
| --- | --- | --- |
| **T** | đầu hở P của tường W nằm trong dải thân tường O (khoảng cách tới tim O từ −mặt xa − tol tới mặt gần + tol), chiếu rơi vào giữa một đoạn của O, W không song song O (góc ≥ 15°) | W = **thân phụ**: đầu W cắt / kéo tới **mặt gần** của O (nét trát của W tới **nét trát gần** của O, không có thì mặt O); không vẽ nắp. O: mép mặt gần **hở** đúng bề rộng W (giữa hai mép W), nét trát mặt gần hở giữa hai nét trát (hoặc mép) của W |
| **L** | như T nhưng P cách một đầu hở của O ≤ dày W + dày O, và đầu đó của O cũng quay về chỗ giao | Tường **chính** = dày hơn (bằng nhau → Id nhỏ hơn): kéo tới **mặt xa** của tường phụ, có nắp (nắp là mặt ngoài góc). Tường phụ: như thân phụ của T vào tường chính |
| **Nối thẳng** | hai đầu hở đối diện nhau, gần song song (góc < 15°), cách nhau ≤ dày lớn hơn | cắt cả hai tại đường vuông góc qua trung điểm; cùng dày + cùng mặt → không vẽ nắp (liền một tường), khác → giữ nắp |
| **X** | tim hai tường cắt nhau ở giữa đoạn của cả hai (không phải đầu đã nối L / T) | mép của mỗi tường hở trong thân tường kia; nét trát hở trong (thân + trát) tường kia; tường **phụ** (mỏng hơn / Id lớn hơn) bỏ hatch phần chồng (biên hatch theo đúng mặt tường chính, kể cả góc xiên) |

**Nút nhiều tường** (lưới trục chia đoạn — 3 hoặc 4 đầu tường chung một điểm): xét theo 3 lượt **nối thẳng → góc L → chữ T**.
Cặp thẳng hàng nối liền thành tường chính (nút chữ thập: chỉ một cặp, cặp kia thành hai thân phụ); đầu còn lại là thân phụ vào cặp đó,
khoảng hở mở trên CẢ hai tường của cặp. Không dựng góc L tại nút đã có cặp nối thẳng.
**Không nối thẳng xuyên qua thân một tường liền** (sửa 27/10, người dùng báo hatch chéo chữ X): hai đầu thẳng hàng chạm hai bên một tường thứ ba
(điểm giữa nằm trong thân, giữa đoạn của tường đó) → mỗi đầu là thân phụ chữ T vào tường liền, tường liền hở cả hai mặt.

Đầu tường đi xuyên qua hẳn tường khác (thò ra quá mặt xa + tol) → coi là X. Đầu tường cách tường khác xa hơn tol → không nối.
Hai tường nằm DỌC nhau (cùng hướng, thân chồng nhau) thì góc của tường này chạm thân tường kia không phải chữ X: không hở nét, không bỏ hatch (26/12, `WallJoiner.Alongside`).

**Tường chỉ chạm tới mặt xa của cặp thẳng hàng** (sửa 29/10, ảnh "tường không nối vào nhau"): luật "không nối thẳng xuyên qua thân một tường liền" chỉ áp khi
tường thứ ba đi QUA hẳn cặp (đầu hở cách chỗ nối quá nửa bề dày lớn nhất); tường vẽ tới đúng góc ngoài (mặt xa) của cặp là thân phụ chữ T, cặp vẫn nối thẳng.

**Báo vì sao không nối** (lệnh Trim giao tường): tường thông số lỗi → "Tường … không nối được với tường khác: <lỗi>" (`WallJoinResult.Invalid`); số tường đang
tắt trim giao (`WallJoinResult.Off`) kèm cách bật lại.

**Thân phụ chạm đúng góc gấp của tường gấp khúc** (sửa 29/10, ảnh người dùng: mép ngoài nhánh kia mất một khúc ngay dưới chỗ chữ T): khoảng hở của mỗi đoạn
chỉ nằm trong phần của đoạn đó — tới đỉnh gấp thì dừng; nét sau khoảng hở bắt đầu đúng góc vát của nét dời (`WallPathFrame.Extract` dùng đỉnh nét dời khi đầu /
cuối rơi đúng đỉnh gấp). Thân phụ phủ qua đỉnh (đoạn kế thẳng hàng) → đoạn kế hở tiếp phần của nó. Test `Stem_Into_Bend_Corner_…`, `Stem_Across_Collinear_Vertex_…`.

## Dữ liệu (`Wall.joins`, `Wall.noJoin`)

```
joins: {
  start / end: { kind: "stem" | "extend" | "butt", otherId,
                 cut: {x, y, dx, dy}, finishCut: {x, y, dx, dy} },  // đường thẳng (điểm + hướng) — mép / nét trát kéo hoặc cắt tới đây
  gaps: [ { line: "left" | "right" | "leftFinish" | "rightFinish", from, to, otherId } ],   // station dọc đường vẽ
  hatchGaps: [ { leftFrom, leftTo, rightFrom, rightTo, otherId } ]                           // vùng bỏ hatch (X, tường phụ)
}
```

- Đầu nét ở khoảng dời d tới đường cắt: t = ((C − S − n·d) × v) / (u × v) trên đoạn đầu / cuối (âm = kéo dài ra ngoài).
- `stem` / `butt` không vẽ nắp; `extend` vẽ nắp kết cấu + nắp trát (nếu một trong hai mặt có trát) trên `finishCut`.
- Đầu **không nối** (tường hở) có trát: lớp trát bọc đầu (sửa 27/10, người dùng báo "phải có lớp vữa kết thúc") — nét trát kéo qua đầu lõi
  `EndCoat` = lớp trát dày nhất hai mặt, nắp trát nối nét trát trái ↔ phải; mặt không trát kéo mép ra nối vào nắp (`WallLayout.EndCoat`).
- Bật / tắt bọc từng đầu (người dùng yêu cầu 28/10 — đầu tường áp khung cửa, cột): `Wall.NoStartCoat / NoEndCoat` (mặc định bọc, không tăng version);
  tắt → nét trát dừng bằng đầu lõi, dải trát khép bằng nét ngang (`WallLayout.CoatAt`). Mini panel sửa tường hàng "Vữa đầu": hai ô theo hướng tường trên màn hình
  (Trái / Phải, tường đứng Dưới / Trên — Core `WallEnds`), áp cho mọi tường đang chọn (mỗi tường tự tính đầu trái / dưới). Đảo chiều / tách / gộp giữ cài
  đặt đúng đầu thật (chỗ cắt mới mặc định bọc).
- Vữa bọc má cửa (người dùng yêu cầu 28/10, ảnh: "phần cửa đặt vào tường thì tường phải có lớp vữa, có thể tùy chọn on / off"): bề rộng cửa = lỗ đã trát
  (mép cửa không đổi); lõi tường (mép + hatch + nét má lõi) lùi thêm `JambCoat` = lớp trát dày nhất hai mặt; nét trát dừng đúng mép cửa và nối trái ↔ phải
  bằng nét ngang ở mép cửa (mặt không trát: mép lõi kéo từ chỗ lùi ra tới mép cửa). Mặc định bọc; tắt từng cửa `WallOpening.NoJambCoat` (mini panel cửa
  "Vữa má cửa", chỉ hiện khi tường có trát). Chưa: khối lượng xây / trát chưa tính phần lõi lùi + diện tích trát má (sai số nhỏ — chặng khối lượng).
- Station ngoài [0, L] được phép ở hai đầu tường hở (đoạn kéo dài).

## Vẽ (WallGeometry)

- Mỗi nét (mép trái / phải, trát trái / phải) có khoảng [đầu, cuối] riêng theo `cut` / `finishCut`; trừ ô cửa và `gaps` của nét đó → các đoạn vẽ.
- Hatch: trừ ô cửa (cắt vuông góc) và `hatchGaps` (biên riêng từng mặt) → vòng hatch nối đoạn mép trái với đoạn mép phải đi ngược.
- `WallShape.LeftEdge` / `RightEdge` liền đã kéo / cắt theo đầu nối (dùng cho bắt điểm khi đặt cửa).
- Nách cho cửa (`SegmentLimits`): đoạn đầu / cuối tính theo đầu nét sau khi cắt; cửa không được đè lên khoảng hở (giao T / X) — báo lỗi.

## Khối lượng (WallQuantities)

- Chiều dài tim L = theo tim đã kéo / cắt ở hai đầu − Σ phần hatch bỏ (X, tường phụ, trung bình hai mặt).
  → L nối góc: chính dài tới mặt ngoài, phụ tới mặt trong (tổng = phần hợp); T: thân phụ tới mặt tường chính; X: không tính chồng 2 lần.
- Trát mặt trái / phải giữ quy tắc video 2: = L × cao trát − cửa (L đã nối như trên; không trừ chỗ tường khác chạm vào mặt).
- Xây = L × dày × cao − cửa; trát đỉnh / đáy = L × dày.

## Lệnh `TPA_WALL_TRIM`

`Chọn tường cần trim giao <Enter = tất cả> [Bỏ trim / Tự động]`
- Chọn tường → bỏ đánh dấu "Không trim" của chúng → tính lại toàn bộ → vẽ lại tường có thay đổi; báo số chỗ L / T / X / nối thẳng.
- **Bỏ trim**: chọn tường → đánh dấu "Không trim" (trở về đầu vuông, nét liền) → tính lại.
- **Tự động** Bật / Tắt (mặc định Bật, nhớ trên máy; cũng là ô "Trim giao: Tự động" trên bảng nhỏ của tường): sau mọi lệnh vẽ, sửa tường, kể cả MOVE / STRETCH của AutoCAD, thì tự tính lại chỗ giao.
  Đang tắt: mỗi tường giữ nguyên nét và hatch của nó kể cả khi chồng lên nhau, không dùng chung vách (26/12, spec wall-loose "Vách chung").

## Ca kiểm thử (Core, `WallJoinTests`)

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| L | A (0,0)→(5000,0) dày 200 tim, B (5000,0)→(5000,4000) dày 200 | A: mép tới x = 5100, có nắp; B: mép từ y = 100, không nắp; mép trên A hở [4900, 5100]; L tim A + B = 5100 + 3900 |
| T | O (0,0)→(6000,0) dày 200, W (3000,0)→(3000,3000) dày 100 | W bắt đầu ở y = 100, không nắp; O mép trái hở [2950, 3050]; L(W) = 2900 |
| X | A (0,0)→(6000,0) dày 200, B (3000,−2000)→(3000,2000) dày 100 | mép A hở [2950, 3050] hai mặt; mép B hở station [1900, 2100]; B bỏ hatch phần chồng; L(B) = 3800 |
| Nối thẳng | A (0,0)→(3000,0), B (3000,0)→(6000,0) cùng dày | cắt tại x = 3000, không nắp |
| Xa | đầu tường cách tường khác > dày | không nối |
| Không trim | B có `noJoin` | không nối, A không hở |
| Trát T | O trát trái 15, W trát hai mặt 15 | nét trát W tới y = 115; nét trát trái O hở [2935, 3065] |
| Cửa đè chỗ hở | cửa trên O tại station 3000 | báo lỗi |
| Nút T 3 đầu | W1 (0,0)→(3000,0), W3 (3000,0)→(6000,0) dày 200, W2 (3000,0)→(3000,3000) dày 100 | W1–W3 nối thẳng; W2 thân phụ từ y = 100; W1 hở [2950, 3000], W3 hở [0, 50] |
| Nút chữ thập | 4 đoạn dày 200 gặp tại (3000, 0) | 1 cặp nối thẳng + 2 thân phụ dài 2900; tổng diện tích = phần hợp |

## Bo góc đặc (người dùng yêu cầu 28/10, ảnh: góc trong chỗ hai tường gặp nhau lấp đặc, mép là cung bo)

- Từ 28/10 (lần 4) KHÔNG còn lệnh riêng (`TPA_WALL_CORNERFILL` / BD đã bỏ): là **tùy chọn T của Bo tường F1 / Vát tường CHA1** (nhớ riêng từng lệnh) —
  "uốn tường" (gộp, bo đường vẽ) ↔ "bo đặc" (hai tường giữ RIÊNG, lấp góc trong). Bấm tường thứ nhất → tường thứ hai: góc trong phía chỗ bấm được bo đặc
  (Core `WallFillet.LocateFill` / `Fill`). Hai tường chưa nối → nối trước (kéo đầu một tường tới tường kia thành chữ T, không cắt tường kia; không được thì như
  bán kính 0), rồi bo. Số 0 = bỏ bo đặc ở góc đó. CHA1 trên góc bo đặc → thành vát đặc (và ngược lại).
- **Xây rỗng** (ảnh 28/10): bấm chọn tường thân phụ → mini panel hàng "Bo đặc": ô **Xây rỗng** + ô **Vỏ** (dày vỏ, mm; mặc định = bề dày lõi tường). Chỉ vỏ
  dày đó chạy theo mép bo là đặc (hatch); phần trong giữa vỏ và hai mặt tường để TRỐNG, hai mặt tường vẫn vẽ từ góc tới mép trong của vỏ (bao phần rỗng), không
  trát trong phần rỗng. Bo: mép trong là cung ĐỒNG TÂM bán kính R + vỏ (cắt hai mặt ở khoảng D − √((R+vỏ)² − R²) từ góc); vát: đoạn song song lùi vào góc
  một khoảng = vỏ. Vỏ dày hết góc → đặc. Dữ liệu `CornerFill.Hollow` / `Shell` (không tăng version).
- Dữ liệu: `Wall.CornerFills` trên tường THÂN PHỤ (đầu + mặt + bán kính đo ở mặt lõi + vát), null khi không có (không tăng version). Hình học Core:
  `CornerFillGeometry.Compute` (cung tiếp xúc hai mặt / đoạn vát), `WallLayout.FillShape` (từ đường cắt của chỗ nối), `WallGeometry` (mặt dừng ở điểm tiếp xúc
  + mép bo; hatch vùng lấp; nét trát bán kính trừ lớp trát), `WallJoiner.Stem` hở mặt (+ nét trát) tường kia từ góc tới điểm tiếp xúc.
- Đảo chiều / tách / gộp giữ bo ở đúng đầu (tách: chỉ đầu thật; gộp: đầu ngoài cùng). Chỉ đầu nối kiểu thân phụ (T / L); chữ thập, nối thẳng: chưa.
- Chưa: khối lượng chưa cộng phần lấp; nét trát bo chỉ khi thân phụ có trát mặt đó; khi vai trò chính / phụ của góc L đổi (sửa tường), bo nằm ở đầu tường không
  còn là thân phụ sẽ không vẽ — bo lại.

| Ca | Dữ liệu | Kết quả |
| --- | --- | --- |
| T bo R300 | Chủ (0,0)→(6000,0) dày 200 giữa tim; thân phụ (3000,−3000)→(3000,0) dày 100, bo đầu cuối mặt trái | Mặt trái thân phụ dừng ở (2950, −400), cung tới (2650, −100); hatch vùng lấp; chủ hở mặt dưới [2650, 2950] |
| T bo R1000 xây rỗng vỏ 200 | như trên, R1000, rỗng, vỏ 200 | d = 1000 − √(1200² − 1000²) ≈ 336,7: mặt trái thân phụ vẽ (2950,−100)→(2950,−100−d), mép trong cung R1200 tới (2950−d, −100); chủ chỉ hở mặt dưới [1950, 2950−d] |

