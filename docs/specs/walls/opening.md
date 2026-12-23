# Lỗ mở / Cửa trong tường

Trạng thái: **Đã duyệt** · Giai đoạn: P2 · Lệnh: `TPA_OPENING_ADD`, `TPA_OPENING_EDIT`, `TPA_OPENING_FLIP`, `TPA_OPENING_DELETE` (`TPA_OPENING_UPDATE` giữ cho tab)
Ảnh: `01-shop-tuong.png` nhóm "4. Lỗ mở – Cửa / Trim giao", `09-dat-cua.png`

## Quyết định

- Cửa **thuộc về tường** (nằm trong `Wall.Openings`), không phải đối tượng riêng: sửa / dời / xóa tường thì cửa đi theo,
  khối lượng tường tự trừ cửa. Vị trí lưu bằng **station** = khoảng cách dọc đường vẽ tường từ điểm đầu tới TÂM ô cửa.
- Loại cửa lấy từ Cài đặt (bảng loại cửa). Mỗi loại có thêm cột **Kiểu ký hiệu** quyết định cách vẽ:
  `door1` cửa 1 cánh · `door2` cửa 2 cánh · `door4` cửa 4 cánh · `sliding` cửa trượt · `window` cửa sổ · `glass` vách kính ·
  `hole` lỗ thủng. Từng cửa có thể chọn kiểu riêng ở bảng "Thông tin cửa" (`WallOpening.symbol`, rỗng = theo loại).
  Mặc định: Cửa đi / Cửa thép / Cửa gỗ = door1, Cửa sổ = window, Vách kính = glass, Ô thủng = hole.
- P2: mỗi ô cửa nằm gọn trong MỘT đoạn tường thẳng, **không vượt qua nách tường** — giới hạn mỗi đoạn là hình chiếu các
  điểm nối vát của mép tường / nét trát ở hai đầu đoạn (`WallGeometry.SegmentLimits`; góc L tim dày 200 → nách cách đỉnh 100),
  không chồng ô cửa khác.

## Dữ liệu (thêm vào `Wall.openings`, schema tường vẫn v1 — chỉ thêm trường có mặc định)

```
WallOpening { id, doorTypeId, name, station, width, height, sillHeight,
              hinge: "start" | "end",     // bản lề ở đầu ô cửa phía điểm đầu / điểm cuối tường
              swing: "left" | "right",    // cửa mở về mặt trái / phải của tường (theo chiều vẽ)
              symbol: "" | DoorSymbol }   // kiểu riêng của cửa này; rỗng = theo loại
```

## Bảng "Thông tin cửa / lỗ mở" (giữa màn hình AutoCAD)

Mở khi bấm **Chèn lỗ mở / Cửa** (và phím T khi rê / sửa). Có ô **Model** chọn từ thư viện cá nhân + Chi tiết vẽ — xem door-library.md. Không còn ô bản lề / hướng mở (phím / chuột). Trường: Loại cửa · Tên cửa (gợi ý = ký hiệu loại: D, W…) · Bề rộng lỗ ·
Cao độ bậu cửa · Chiều cao cửa · Ký hiệu cánh: **Ô thủng / Cửa sổ – vách kính / Cửa đi** (1 cánh · 2 cánh · 4 cánh · Trượt) ·
Bản lề: **Cánh trái / Cánh phải** · Hướng mở: **Mở vào / Mở ra**. Enter = OK, ESC = Hủy.
- Đổi loại cửa → điền sẵn kích thước mặc định theo kiểu: door1 900×2200 · door2 1400×2200 · door4 2400×2200 ·
  sliding 1800×2200 · window 1200×1400 bậu 900 · glass 2000×2400 · hole 800×2100.
- Giá trị ban đầu: Loại / B / H / bậu từ tab Shop Tường nhóm 4; kiểu / tên / bản lề / hướng mở nhớ từ lần trước. Bấm OK → tab cập nhật theo.
- "Cánh trái / phải" và "Mở vào / ra" nói theo người đứng **phía cửa mở** nhìn vào tường; "Mở vào" = mở về phía con trỏ khi đặt
  (`OpeningOrientation`).

## Đặt cửa kiểu Revit (`TPA_OPENING_ADD`, jig)

1. Sau bảng thông tin: rê chuột — gần tường nào (≤ 1,5 × dày hoặc 2% chiều cao màn hình) cửa **dính vào tường đó**, trượt dọc tường. Từ 23/12 không có tường TP-Arch gần
   → hai nét CAD song song (cách 40–600, cả nét trong xref) cũng là tường: đặt = block cửa tự do + cắt nét thật (spec `door-free-place.md` phần 2). Chỗ trống → cửa đứng riêng theo con trỏ, **R** xoay 90°, tường vẽ qua sau tự nhận cửa (phần 3).
2. Hiện trước: ô cửa, cánh + cung / nét cửa sổ (xanh = đặt được, đỏ = không), **2 kích thước tạm** từ mép cửa tới **nách** hai bên,
   vẽ ở phía con trỏ (`OpeningPlacementSolver`). Nách = đầu đoạn (giới hạn trên), mép cửa khác, mặt tường khác cắt qua.
3. Bắt điểm: gần giữa khoảng trống (≤ max(15% B, 100)) → **hút vào giữa**, kích thước ghi "EQ"; ngoài ra khoảng cách tới nách
   làm tròn theo **Bước kéo** (mini panel, mặc định 10 mm). Không đủ chỗ → đỏ + lý do. Từ 22/12 thêm hút **thẳng tâm cửa trên tường song song** và
   **mép cách nách** (mặc định 100) — spec `door-free-place.md`.
4. Phím (22/12 — spec `door-free-place.md`, bỏ mũi tên): **F** lật bản lề · **V** đổi mở vào / ra · phía con trỏ quyết định cửa mở về phía nào ·
   **Tab** gõ số trên dim tạm (vòng 3 ô: nách gần → rộng cửa → nách kia) · **W** bấm hai mép ô cửa · **1–5** đổi sang mã gần đây ·
   **T** mở lại bảng thông số · **G** bật / tắt hút giữa. Bản lề mặc định sát nách gần (gạt trên mini panel).
5. Bấm = đặt (tường vẽ lại ngay, dòng lệnh báo khoảng cách tới nách); tiếp tục đặt cửa khác; Enter / ESC / chuột phải = kết thúc.

## Sửa / lật / xóa

- **Sửa cửa** (`TPA_OPENING_EDIT`) — thao tác nhanh như lúc đặt: bấm lên cửa → cửa được "nhấc" lên (vị trí cũ vẽ xám),
  rê dọc tường hoặc sang tường khác với đủ dim tạm / hút giữa / F lật bản lề / V mở vào-ra / Tab khoảng cách /
  T bảng thông số / G hút giữa. Bấm = dời tới chỗ mới; **Enter (hoặc N) = giữ vị trí**, chỉ áp lật + thông số; ESC = bỏ qua cửa này.
  Lặp sang cửa khác tới khi Enter ở bước chọn cửa.
  - Lúc mới chọn, "mở vào" được đặt sao cho đúng hướng hiện có khi con trỏ ở phía điểm bấm → Enter ngay = không đổi gì.
  - "Mở vào / ra" trên bảng (khi sửa cũng như khi đặt) luôn tính so với phía con trỏ chuột (`OpeningOrientation.OpenTowardCursor`).
- **Đổi bề rộng cửa đã đặt** (Enter giữ vị trí, hoặc Cập nhật từ tab): giữ nguyên khoảng cách tới nách GẦN hơn — mép cửa phía đó
  đứng yên, cửa nở / co về phía xa; cửa đang ở giữa (EQ, lệch ≤ 1 mm) thì giữ giữa; phía xa không đủ chỗ thì dịch vừa khít
  (`OpeningPlacementSolver.ResizeCenter`, nách = `TryGap`: đầu đoạn / cửa khác / tường cắt qua).
- **Lật cửa** (`TPA_OPENING_FLIP`): bấm lên cửa → lật bản lề; gõ H để chuyển sang đổi mở vào / ra. Lặp tới ESC.
- **Xóa cửa** (`TPA_OPENING_DELETE`): bấm lên cửa → xóa, tường liền lại. Lặp tới ESC.

## Vẽ (WallRenderer, sinh lại từ dữ liệu)

- Mép tường, nét trát, hatch bị cắt tại ô cửa; hai **má cửa** (nét ngang qua tường ở hai đầu ô) trên layer mép tường.
- Ký hiệu trên layer `door`: door1 = cánh (đường vuông góc dài = B) + cung 90°; door2 = hai cánh B/2; sliding = hai cánh
  trượt so le; window = 3 nét dọc ô (2 mặt + giữa); glass = 2 nét sát tim; hole = 2 đường chéo.
- Nét tim tường giữ liền.

## Khối lượng (Core `WallQuantities`)

Với mỗi cửa: `he` = phần cao cửa nằm trong tường = min(đáy + H, H tường) − max(đáy, 0).
- Xây: trừ `B × he × dày`.
- Trát mặt trái / phải: trừ `B × phần cao cửa nằm trong dải trát [0, Hf]` (Hf = H tường nếu "Hết").
- Cạnh cửa (má cửa, chỉ khi có trát mặt đứng): cộng `2 × (B + he) × dày` (quy tắc video 2, qto-excel.md).

## Ca kiểm thử

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Xây trừ cửa | tường 4500×200×3600, cửa 1200×2100 đáy 0 | 3.24 − 0.504 = 2.736 m³ |
| Trát trừ cửa | trát trái hết, cùng cửa | 16.2 − 2.52 m² mặt trái; cạnh cửa + 2×(1.2+2.1)×0.2 = 1.32 m² |
| Cửa sổ | 1200×1400 đáy 900, trát phải cao 2000 | mặt phải trừ 1.2 × (2000 − 900) |
| Tường bị cắt | tường 1 đoạn, 1 cửa giữa | mỗi mép thành 2 đoạn; 2 má cửa; hatch 2 vùng |
| Gần góc | góc L tim dày 200, cửa vượt quá đỉnh − 100 | báo lỗi, không đặt |
| Nách | góc L tim dày 200 | giới hạn đoạn 1 = [0, 3900], đoạn 2 = [100, 3000] |
| Hút giữa | khoảng [0, 3900], cửa 900, con trỏ 1990 | tâm 1950, hai bên bằng nhau (EQ) |
| Làm tròn | con trỏ 1013, cửa 900, bước 50 | cách nách 550 |
| Vật cản | cửa có sẵn [600, 1400], tường khác cắt tại 3000 | khoảng trống [1400, 3000] |
| Gõ khoảng cách | cách nách đầu 250, cửa 900 | tâm 700 |
| Chồng nhau | 2 cửa giao nhau | báo lỗi |
