# Đặt cửa tự do — spec (demo + 7 câu, người dùng chốt 22/12)

Trạng thái: **Phần 1 đã code 22/12** (hút, bản lề, Tab 3 ô, W, 5 ô mã + 1–5, bỏ mũi tên — chưa thử AutoCAD, F 2040–2050) · **phần 2 đã code 23/12** (nét CAD / xref — chưa thử
AutoCAD, F 2051–2060) · **phần 3 đã code 23/12** (cửa đứng riêng — chưa thử AutoCAD, F 2061–2070) · **phần 4 đã code + thử thật 24/12** (cửa rời tường vẫn là cửa, F 2159–2166) · Lệnh: giữ `TPA_OPENING_ADD` (nút "Đặt cửa", tab Vẽ › Cửa) — nâng cấp, không thêm nút · Demo:
`docs/reference/dat-cua-tu-do/demo-dat-cua-tu-do.html` · Nền: spec `opening.md` (đặt cửa kiểu Revit), `door-codes.md`, `door-views.md`, AGENTS mục 16, 21, 29, 32, 34.

## Lời người dùng (22/12)

"lên demo nghiên cứu nâng cấp nút đặt cửa tự do hơn, dễ dùng hơn, cho tôi xem demo"

## Chỗ gò bó tìm được (code hiện tại)

- `WallCommands.AddOpening`: bản vẽ không có tường TP-Arch → "chưa có tường TP-Arch nào", dừng lệnh (trái AGENTS mục 34 "vẽ trước, định nghĩa sau").
- Đổi mã cửa lúc đặt chỉ qua ô Kiểu (danh sách thả) trên mini panel.
- Hút: EQ (G) + làm tròn 10 cố định; không thẳng hàng cửa khác, không "cách nách".
- Bản lề lúc đầu theo lần trước — thường phải F ngay.
- Phím mũi tên ←→↑↓ làm cùng việc với F / V (hai phím một việc — trái mục 16).

## Các lựa chọn đã chốt (22/12, hỏi từng câu sau demo)

| # | Câu | Chốt |
| --- | --- | --- |
| 1 | Tường chỉ là nét CAD / xref | **Cắt nét thật**: cắt hở 2 nét tường đúng ô cửa + vẽ má cửa, tool ghi bản gốc (như chỉ trần che nét thấy — `MoldingTrims`); xóa / dời cửa → nét liền lại; nét người dùng đã tự sửa thì giữ + báo. Xref (file khác) không cắt được → chỉ đặt block cửa đè lên |
| 2 | Chỗ trống (chưa có tường) | **Cửa đứng riêng**: cửa đi theo chuột (R xoay 90°), ra cửa có mã / mini panel / thống kê; vẽ tường tool đi qua sau → cửa tự gắn vào tường (thành `WallOpening`) |
| 3 | Bản lề lúc bắt đầu rê | **Sát nách gần** (cửa mở áp tường; rê sang nửa kia tự đổi), F lật; gạt "Bản lề sát nách" trên panel để tắt (nhớ trên máy) |
| 4 | Đổi mã lúc đặt | **5 ô hình gần đây + phím 1–5, GIỮ ô Kiểu (danh sách thả)** để chọn mọi mã |
| 5 | Hút "mép cách nách 100" | **Đổi được trong ▸ Nâng cao** (mặc định 100, gõ 0 = tắt), nhớ trên máy |
| 6 | Dời / đổi rộng / lật sau khi đặt | **Giữ như hiện tại** (nút Dời trên panel → lệnh rê lại; rộng gõ trên panel; Lật / Vào-ra trên panel). Không làm grip trên cửa |
| 7 | Phím mũi tên | **Bỏ** — chỉ F lật bản lề · V vào / ra (đổi được ở ⌨ Phím tắt); mũi tên trả lại AutoCAD |

Có trong demo, người dùng không phản đối (AI đề xuất, làm luôn):
- **Tab vòng 3 ô** trên dim tạm: nách gần → **rộng cửa** → nách bên kia (Enter ở ô nách = đặt luôn như K / Tab cũ; Enter ở ô rộng = đổi rộng, cửa thành Riêng, vẫn rê tiếp).
- **W hai mép**: bấm mép thứ nhất, mép thứ hai trên cùng tường → rộng = khoảng giữa (làm tròn 10), đặt luôn (Riêng).
- **Hút**: EQ (G, như cũ) · **thẳng hàng tâm cửa trên tường song song** (nét dóng xanh, ≤ 80 mm) · **mép cách nách** (câu 5) · **bước kéo 10 / 50 / 100** (ô trên panel, nhớ máy).
- Dim tạm vẽ phía KHÔNG có cánh (không đè cung cửa); cửa sổ / ô thủng theo phía con trỏ.

## Cách làm (dùng lại đường đã có — AGENTS "tận dụng")

- Cửa trên tường tool: giữ nguyên `OpeningPlacementJig` / `OpeningPlacementSolver` (station, nách, EQ); thêm luật hút + bản lề vào Core solver (có test); bỏ `BindKey(VkLeft…)` trong
  `KeyHook.ForDoor`.
- Nét CAD: nhận cặp nét song song (LINE / polyline đoạn thẳng, cách 40–600 như `RawPlanSolids` của triển khai phòng nền đối tác) làm "tường tạm" cho jig; đặt = block cửa (cùng block mã cửa
  `ToolBlocks`, mẫu 3 mặt) + cắt nét theo kiểu `MoldingTrims` (ghi "t:" bản gốc trong dấu cửa). Xref / block: chỉ block cửa đè, không cắt.
- Cửa đứng riêng: block cửa có dữ liệu (như cửa kéo ra ở Model mà bảng Mã cửa đã đếm "File"); vẽ tường tool cắt qua → bước đồng bộ sau lệnh gắn cửa vào tường (giữ id, mã, Riêng).
- Mini panel: thêm hàng 5 ô hình (như Chỉ trần / Len — `MoldingTile`) trên ô Kiểu; Bước + EQ + "Bản lề sát nách" lớp ngoài; "Cách nách" vào ▸.

## Việc còn mở (hỏi khi code nếu cần)

- Cửa trên tường xiên / cong của nét CAD: lượt đầu chỉ đoạn thẳng.
- Thống kê / tag cửa đứng riêng và cửa trên nét CAD: dùng chung mã cửa; tầng gán theo AGENTS mục 34 (gán khi cần).

## Phần 1 — đã code (22/12)

- Core `OpeningPlacementSolver.Solve(…, OpeningSnapOptions)`: thứ tự hút **EQ → thẳng tâm cửa (≤ 80) → mép cách nách (bán kính 50) → bước**; `AlignStations` (cửa trên đoạn song song,
  lệch ≤ ~3°), `NearHinge` (bản lề sát nách, F đảo); `OpeningSpot.Aligned / NachSnapped / NearStart`. Test `OpeningPlacementTests`.
- Core `RecentList` (dùng chung với chỉ trần / len — `MoldingLibraryRules.Recent / Touch` gọi lại), `ToolActions.Edges` (W) + `Code1…Code5` (1–5) trong nhóm phím cửa.
- Nhớ trên máy (`WallsRuntime`): `walls.door.hingeNear` (mặc định bật), `walls.door.center`, `walls.door.nachOffset` (100), `walls.door.recent`; Bước kéo dùng chung `walls.snapStep`.
- Mini panel lúc đặt: `Views/DoorPlaceTiles` (trên ô Kiểu) + `Views/DoorPlaceOptions` (dưới) quanh `DoorPanel` chung; thứ tự ô đứng yên trong một lệnh (phím 1–5 không đổi nghĩa giữa
  chừng), kiểu chọn ở ô Kiểu chưa có trong hàng → lên ô đầu. Mã vừa đặt lên đầu danh sách cho lệnh sau.
- Dời cửa (TPA_OPENING_EDIT): giữ như cũ, không W / 1–5, bản lề theo cửa; Tab 3 ô dùng chung.
- Cửa sổ / ô thủng (ký hiệu không cung): dim tạm phía con trỏ như cũ.

## Phần 2 — đã code (23/12)

- Core `RawWallIndex` (lưới chỉ mục 1 m, ≤ 60 nét quanh con trỏ): cặp nét song song (lệch ≤ ~0,3°) cách 40–600, đoạn chung ≥ 100 → `RawWall` (tim, dày, hai mặt, hướng chuẩn X+ / Y+).
  Con trỏ nằm giữa cặp nào thì lấy cặp đó, rồi cặp MỎNG nhất; nét song song sát ngoài mặt ≤ 30 (lớp trát) gộp vào và cắt cùng. Nách = hai đầu đoạn chung (nét đứt ở cửa cũ / chỗ giao
  tường là nách). `RawWalls.ToWall` = tường trong bộ nhớ (căn giữa) cho jig — dùng nguyên bộ hút / Tab / W của phần 1; cửa tự do đang có trên đó thành ô cửa (không đặt chồng).
- Nguồn nét (`RawLines`): Line + đoạn THẲNG polyline của không gian đang vẽ (bỏ nét tool, layer tắt / đóng băng); nét trong xref (lồng ≤ 3) chỉ để nhận tường. Block thường BỎ QUA (đồ nội thất
  dễ ra cặp nét giả). Tường TP-Arch luôn ưu tiên khi ở gần.
- Đặt = block cửa tự do (Core `FreeDoor`, dày = khoảng hai mặt — hình y như cửa trên tường tool, mini panel / bảng cửa / Tag dùng chung) + `RawDoorCutter.Cut`: cắt hở mọi nét của tường
  tạm (Line → tách 2 nét; polyline hở → tách 2; polyline kín → mở thành một nét hở), 2 má cửa Line thường cùng layer / màu / nét mặt tường (dấu `TPA_CUA_MA` để không bị nhận nhầm là mặt
  tường). Layer khóa / xref → chỉ block (câu 1).
- Nhớ: XData `TPA_CUA_CAT` trên block cửa (Core `RawDoorMark`: handle, chỗ, góc, rộng lúc cắt, chỗ hở, má) — đọc được cả khi block đã xóa. Trả nét theo HÌNH (nét có đầu đúng chỗ hở; handle
  chỉ là gợi ý) → nhiều cửa trên một nét gỡ theo thứ tự nào cũng liền; nét người dùng đã tự sửa → giữ + báo "giữ N nét tường bạn đã sửa".
- Đồng bộ: `TPA_OPENING_SYNC(_AUTO)` — xóa → trả nét; MOVE / ROTATE / đổi rộng → trả nét rồi cắt lại chỗ mới (xoay 180° / lật không tính là dời); COPY → bản chép tự cắt; dời ra chỗ không
  có cặp nét → đứng riêng, giữ dấu (dời tiếp lên nét lại cắt). Mini panel: thùng rác trả nét trước khi xóa; đổi mã / rộng → cắt lại; bảng kiểu cửa đổi rộng → cắt lại.
- Giới hạn lượt này: chỉ đoạn thẳng (tường cong / xiên theo cung chưa); không hút thẳng hàng giữa cửa trên nét CAD và cửa khác; nét LINE trong block thường không nhận.

## Phần 3 — đã code (23/12)

- Con trỏ ở chỗ trống (không tường TP-Arch, không cặp nét) → cửa đi theo con trỏ: tâm cửa = con trỏ, hướng = trục X của UCS + số lần **R** (90°, nhớ `walls.door.standingTurn`; phím đổi được —
  `ToolActions.Rotate`), dày = kiểu tường đang chọn. F / V / 1–5 / T như thường; Tab chỉ có ô rộng cửa; W = hai điểm bất kỳ → hướng + rộng theo hai điểm. Jig dùng "tường" đúng bằng ô cửa
  (Core `StandingDoors.Carrier / Spot`) nên hình tạm cùng bộ dựng hình. Bỏ hẳn câu chặn "chưa có tường".
- Đặt = block cửa tự do (`FreeDoor`) + dấu `RawDoorMark` rỗng ("cửa đặt bằng Đặt cửa"). Mini panel, bảng cửa, tag dùng chung.
- Gắn (`WallCommands.AttachStandingDoors`, Core `StandingDoors.Attach`): sau mọi lệnh vẽ / sửa tường (trong `AutoJoin`, sau khi tính chỗ giao) và sau MOVE / COPY cửa. Điều kiện: tâm cửa trong dải
  tường (nới nửa dày cửa), lệch hướng ≤ ~3°, đủ chỗ giữa hai nách / cửa khác. Giữ mã ô cửa, kiểu / Riêng, bản lề và phía mở đúng như đang thấy (tường vẽ ngược chiều cũng vậy). Cửa đang trên nét CAD →
  trả nét. Không đủ chỗ → giữ đứng riêng, báo một lần.
- KHÔNG tự gắn: cửa kéo từ ô mẫu, cửa tự do từ chuẩn hóa đối tác (không có dấu). Cửa tường dời ra khỏi tường: từ 24/12 có dấu, xem phần 4.
- Cửa trên nét CAD + đứng riêng chỉ ở Model (nơi tool đếm / đồng bộ); layout chỉ đặt trên tường TP-Arch.

## Phần 4 — cửa rời tường vẫn là cửa (24/12, Claude 1)

Robot dò thấy hai lỗi: dời cửa sang tường song song thì bản lề nhảy sang đầu kia và mất mã ô cửa; dời đè lên cửa khác / quá đầu tường / xoay lệch / chép ra chỗ trống thì cửa thành block thường, dời ra lại cũng
không gắn. Luật mới (AGENTS mục 29: không trả về, không làm mất cửa):

| Người dùng làm | Tool |
| --- | --- |
| Dời sang tường khác cùng hướng | Cửa của tường đó, giữ mã ô cửa, bản lề, phía mở y như đang thấy (tường vẽ ngược chiều cũng vậy) |
| Dời sang tường vuông góc / xiên | Như trên, cửa quay theo tường: xiên thì quay góc nhỏ hơn; vuông góc thì tường ngang → đứng quay ngược chiều kim đồng hồ, đứng → ngang quay thuận, nên kéo sang rồi kéo về ra y như cũ |
| Đè lên cửa khác, quá đầu tường, xoay lệch, chép đè / chép ra chỗ trống | Cửa đứng riêng ngay chỗ đó (bấm vẫn ra bảng Cửa, vẫn đếm); tường khép ô cũ; đưa tới chỗ trống trên tường hoặc vẽ tường qua là tự gắn |
| Kéo hẳn ra khỏi tường (10/12) | Như trên, nhưng đứng sát tường là cố ý: chỉ gắn lại khi THÂN cửa vào trong bề dày tường |

- Core `StandingDoors.Loosen`: neo cũ của cửa + phép biến đổi của block (vân tay lúc tool vẽ → hiện trạng) = `LooseDoor` (chỗ, góc, lật, tường mang ảo). Thông số người dùng vừa đổi mà tường không
  chứa được (SCALE, MA_KIEU, RONG…) ở `OpeningSyncResult.Wanted`.
- `StandingDoors.Attach(…, turn, inside)`: `turn` = nhận tường lệch hướng (chỉ cho cửa vừa DỜI / chép, không xoay — vẽ tường ngang qua cửa đứng yên thì không quay cửa); `inside` = cửa đã bị kéo ra.
  Tường dày khác → bỏ `Depth` cũ.
- `WallCommands.Sync`: `Rehost` → `Stand` (`MakeStanding`: dùng lại chính block, còn được chọn sau khi dời) → block thường chỉ khi không dựng được. Dấu `RawDoorMark.Pulled` ("k:1" trong XData).
- Cửa bị xóa / cắt vẫn nhớ trong phiên AutoCAD (`WallRenderer.RememberDoor` / `WithGoneDoor`). Ctrl+X rồi Ctrl+V: cửa mới cùng kiểu, bản lề, phía mở, vào tường hoặc đứng riêng. OOPS: đúng cửa cũ về lại tường,
  tường hở lại; cửa trên nét CAD thì nét được cắt lại (`EditSync.WasRestored`: sau OOPS chỉ block được đồng bộ tiếp).
- Kéo bằng **tay nắm** của cửa: cũng rời tường, sang tường khác, đứng riêng như MOVE (`wall-grips.md`, F 2167–2171).
- OOPS cả bức tường: tường, hatch, cửa trở lại như trước lúc xóa (26/12, `WallEraseLog`).
- EXPLODE / đóng block cửa trên tường: ô trống trên tường để nguyên (Core `WallSplit.Open`); cửa trên nét CAD: chỗ cắt để nguyên. Tường bị EXPLODE: cửa thành cửa đứng riêng đúng chỗ (26/12).

## Thử (F)

`docs/user-guide/test-autocad-2021.md` F 2040–2050 (phần 1), F 2051–2060 (phần 2), F 2061–2070 (phần 3), F 2159–2166 (phần 4).
