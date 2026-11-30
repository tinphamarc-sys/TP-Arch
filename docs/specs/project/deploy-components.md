# Tách cấu kiện + mini panel nâng cao trên hình triển khai (C1 đã code — 28/11; C2 trần nâng cao đã code — 29/11; C3 chưa hỏi)

Nguồn: người dùng 28/11 (4 ảnh mặt cắt / mặt bằng nền đối tác): "tách riêng từng cấu kiện này ra riêng hết, mỗi cấu kiện có minitab để điều chỉnh nâng cao".
Theo AGENTS.md "Đầu phiên" 3 (grill-me): hỏi từng câu, ghi lựa chọn vào đây rồi mới code. Liên quan: `partner-base.md`, `room-deploy.md`, AGENTS.md mục 29–32.

## Đã chốt

1. **Block nền đối tác tách 2 block như mô hình** (câu 1 — chọn "2 block như mô hình"): Tường + cột + cửa | Đồ đạc — giống block nhóm của mô hình (TUONG / VATDUNG,
   ADR-0022). Không tách mỗi cấu kiện một block (nặng).
2. **Mọi cấu kiện trên mặt cắt phòng có mini panel riêng** (câu 2 — người dùng trả lời nguyên văn): "Tất cả đều có minitab để sửa: Sàn trên, dầm, trần (minitab có thêm chỉnh
   sửa giúp tạo khe rèm, khe led, trần giật cấp,...), cửa thấy, phần hoàn thiện tường thấy (ốp gạch, sơn, và các loại hoàn thiện tường khác trên thị trường, phát triển thêm
   công cụ vẽ thêm cho trường hợp hoàn thiện tường có nhiều vật liệu khác nhau và cách bố trí khác nhau, ví dụ như bên dưới ốp gạch cao lên 900, ở trên sơn nước tới trần,...
   giúp người dùng linh hoạt có thể vẽ nét cad để tool nhận diện cho các trường hợp ốp/sơn hình dạng tự do chẳng hạn), lớp hoàn thiện sàn, tường cắt, cửa cắt (có thêm lựa
   chọn đà lanh tô trên dưới cửa dùng minitab để tắt mở, mặc định cửa sổ sẽ có đà lanh tô trên và dưới)".
   - Sửa ở panel = sửa DỮ LIỆU (phòng / tường / cửa / sàn của mô hình hoặc thiết lập nền đối tác) → mọi hình cùng đổi (quy tắc bất biến 5, AGENTS.md mục 32).
   - Nét sáng khi chọn: theo yêu cầu tối thượng (AGENTS.md mục 32 — nét đứt mảnh, chỉ cấu kiện được bấm).

3. **Chia 3 chặng** (câu 3 — "Theo đề xuất"): C1 tách block nền + mini panel cơ bản cho từng cấu kiện mặt cắt → C2 trần nâng cao (khe rèm, khe LED, giật cấp) → C3 hoàn thiện
   tường theo vùng (ốp 900 + sơn, vùng tự do vẽ nét CAD). Mỗi chặng xong là dùng được.
4. **Đà lanh tô dưới cửa sổ dùng chung thiết lập lanh tô** (câu 4 — "Chung với lanh tô"): cùng Cao + Gối của panel Lanh tô bản vẽ; panel cửa cắt có 2 nút bật / tắt Đà trên, Đà dưới
   cho TỪNG cửa. Mặc định: cửa sổ có cả hai, cửa đi chỉ đà trên.

## Chặng C1 (người dùng duyệt 28/11 "duyệt C1" — đã code)

**C1a — Block nền tách 2 block** (`PartnerBaseReader.EnsureBlock`): `…_NEN_TUONG` (tường, cột + hatch cột, cửa / cửa sổ) và `…_NEN_VATDUNG` (đồ đạc, nét còn lại). Mặt bằng phòng
chèn cả hai, cùng XCLIP, như block nhóm mô hình (`GroupInsert`). Bấm trong block tường: cửa → panel cửa nền đối tác (đã có), tường → panel tường (C1c).

**C1b — Mặt cắt: mỗi cấu kiện một nguồn riêng** (hiện sàn dự phòng / trần / lớp sàn cùng nguồn "room" → bấm đâu cũng ra panel Phòng): sàn dưới, sàn trên, trần, lớp sàn, tường cắt,
cửa cắt, cửa thấy, dầm — mỗi loại một nguồn (`DeploySource` kind riêng), bấm vào là panel của loại đó HIỆN NGAY (không qua thông báo "Sửa").

**C1c — Mini panel** (tận dụng panel đã có khi cấu kiện là đối tượng mô hình; nền đối tác / dữ liệu phòng thì panel mới cùng kiểu `QuickPanelWindow`):

| Cấu kiện | Mô hình (có đối tượng BIM) | Nền đối tác / dữ liệu phòng |
| --- | --- | --- |
| Sàn trên / dưới | panel Sàn (module Cấu kiện) | panel Sàn: dày sàn (mm) |
| Dầm | panel Dầm (module Cấu kiện) | (dầm ngầm — chặng N3) |
| Trần | — | panel Trần: cao trần, kiểu trần (thạch cao khung chìm / không trần), dày từng lớp, ẩn / hiện ty treo |
| Lớp hoàn thiện sàn | — | panel Lớp sàn: danh sách lớp + dày, thêm / xóa lớp |
| Tường cắt | panel Tường (module Tường) | panel Tường nền: kiểu tường (vật liệu, hatch, vữa) cho tường suy từ nền |
| Cửa cắt | panel Cửa + 2 nút Đà trên / Đà dưới | panel Cửa nền đối tác + 2 nút Đà trên / Đà dưới |
| Cửa thấy | panel Cửa | panel Cửa nền đối tác (đã có) |

Sửa ở panel = sửa dữ liệu → mọi hình vẽ lại (một bước UNDO). Nét sáng theo yêu cầu tối thượng (AGENTS.md mục 32).

## Ghi chú C1 (code 28/11)

- **C1a**: `PartnerBaseReader.EnsureBlocks` → `TPA_TK_NEN_DOI_TAC` (tường + cột + hatch cột + cửa) và `TPA_TK_NEN_VATDUNG` (đồ đạc, nét còn lại); nhóm `GroupBlockGroups.PartnerBase` /
  `PartnerFurniture`, `GroupInsert` chèn cả hai cùng XCLIP.
- **C1b**: nguồn nét Core `DeployParts` — `part.slab` (sàn suy từ phòng khi mô hình chưa có sàn), `part.ceiling` (tấm trần, nét trần, khung xương, ty treo), `part.floor` (lớp sàn
  + nét sàn hoàn thiện); mã = mã phòng. Len / phào vẫn nguồn "room" (panel Phòng). Dấu vẽ lại `|part2811`.
- **C1c**: một mini panel "Cấu kiện" (`Services/DeployPartPanelHost`, `ViewModels/DeployPartQuickViewModel`, `Views/DeployPartQuickPanel`) đổi phần theo cấu kiện bấm:
  Sàn (dày) · Trần (Thạch cao | Không trần, cao, dày tấm, nút mắt ty treo) · Lớp sàn (tên + dày, thêm / xóa) · Tường (tường suy từ nền đối tác, mã "nen:…": kiểu tường →
  vật liệu + hatch; dày vẫn đo từ nét đối tác). Mở ngay khi bấm (`RoomDeployWatcher.ShowPartPanel`, không qua thông báo "Sửa"), nét sáng chỉ cấu kiện bấm (`GlowSource`).
  Đổi ô = lệnh `TPA_ROOM_DEPLOY_PART`: sàn / trần / lớp sàn → dữ liệu PHÒNG (`IRoomBuilder.SaveRoom`, luật Core `DeployParts.Apply`) → vẽ lại mọi bộ của phòng; ty treo →
  `RoomDeploy.HideHangers` của bộ được bấm; kiểu tường → `PartnerBaseSettings.WallTypeId` → vẽ lại mọi bộ nền đối tác. Một lệnh = một bước UNDO.
- **Đà lanh tô trên / dưới** (câu 4): `WallOpening.LintelTop` / `LintelBottom` (null = mặc định: trên có; dưới = cửa sổ có), cùng trường ở mẫu / ô riêng / ô tự thêm của nền
  đối tác. Mặt cắt (`CutWall`) vẽ đà dưới ngay dưới lớp vữa trên bậu, cùng Cao + Gối của panel Lanh tô; thống kê lanh tô (`LintelRules.ForWall`) đếm cả đà dưới. Nút
  "Đà trên" / "Đà dưới" trên panel cửa mô hình (module Tường, `TPA_OPENING_QUICKEDIT`) và panel cửa nền đối tác (`TPA_PARTNER_OPENING`, theo Đồng bộ | Riêng).
- Cấu kiện của MÔ HÌNH (sàn, dầm, tường, cửa thật) vẫn mở panel sẵn có của module đó (R6). Còn lại cho chặng sau: tường nền đối tác bấm trên MẶT BẰNG (nét trong block nền
  chưa mang nguồn), vữa theo kiểu tường cho tường nền.

## Ảnh thử C1 (28/11, 5 ảnh)

- "Đổi số chưa được" / "nút chưa khả dụng" / "kiểm tra lại toàn bộ minitab khi nhập thông số": GỐC = dịch vụ ghi phòng `IRoomBuilder.SaveRoom` (module Nội thất) chỉ chép tên,
  số, cao trần, dày hoàn thiện… — bỏ qua dày sàn, lớp sàn, lớp trần, len / phào → lệnh chạy, vẽ lại, nhưng phòng không đổi, panel nạp lại số cũ. Nay chép đủ (kể cả lớp đổi từ
  bảng Triển khai phòng — trước cũng không lưu).
- **Lớp sàn: vữa lót bù** (người dùng: "khi đổi độ dày gạch lát thì vữa lót giảm lại để bù, vd gạch 20 thì vữa lót 30; khi nào điều chỉnh vữa lót thì mới tự động hạ sàn kết
  cấu"): lớp DƯỚI CÙNG bù để tổng dày hoàn thiện giữ nguyên khi sửa / thêm / xóa lớp phía trên; sửa chính lớp dưới cùng → tổng đổi, mặt sàn hoàn thiện đứng yên, sàn kết cấu hạ /
  nâng. Thêm lớp = chèn TRÊN lớp dưới cùng. Bù không đủ (còn < 1 mm) → giữ số người dùng (Core `DeployParts.FloorLayersFrom`).
- **"Không trần"** = cờ phòng `Room.NoCeiling` (lớp trần giữ, bật lại là có như cũ); mặt cắt không vẽ trần / ty treo / ghi chú trần.
- **Len chân tường** (người dùng: "thuộc vào phần hoàn thiện tường thấy, có thể hiệu chỉnh / ẩn hiện"): len + phào = nguồn `part.wallfinish` → panel "Hoàn thiện tường": Len (mm),
  Phào (mm) — sửa phòng; nút mắt ẩn / hiện RIÊNG HÌNH được bấm (`RoomDeploy.HiddenParts`: `RoomDeployRules.SkirtingPart` / `CornicePart`, ty treo `HangerPart`). C3 thêm vùng
  ốp / sơn vào cùng panel.
- Ảnh thử lượt 2 ("Không trần" còn 2 nét đứng lơ lửng; "bỏ trần, len, phào … làm cách nào để mở lại"): phòng không trần → nét thấy tường / cửa + dim chi tiết lên tới ĐÁY SÀN
  TRÊN (`seenTop`), không dim cao trần, không phào. Bật lại: panel VIỀN của mặt cắt (bấm nét đứt bao mặt cắt) có nút mắt Trần (của phòng — `Room.NoCeiling`, mọi hình) ·
  Ty treo · Len · Phào (riêng hình) — bấm được cả khi phần đó đang ẩn.

## Len / phào tùy chỉnh theo polyline (chặng C1d — người dùng chốt 5 câu 28/11)

Gợi ý người dùng: "len / phào bị cắt ngắn một cách tùy chỉnh vì thực tế vị trí có tủ áp tường … khi chọn vào viền mặt bằng sẽ có thể mở hiện nét phào / len khớp với mặt cắt,
người dùng có thể thao tác mặc định của CAD với polyline này để tùy chỉnh, sau đó mặt cắt sẽ điều chỉnh khớp theo mặt bằng của polyline đại diện cho phào / len".

1. **Sửa trên mặt bằng phòng triển khai, lưu vào PHÒNG** (câu 1): đoạn len / phào theo từng mặt tường thành dữ liệu phòng → mọi mặt cắt, mọi bộ của phòng cùng khớp.
2. **Polyline liền** (câu 2): len chạy liền quanh phòng, TỰ CẮT ở cửa đi; cửa sổ không cắt. Mỗi đoạn liền = một polyline mở, nằm sát mặt tường hoàn thiện, lệch vào trong
   phòng một khoảng nhỏ (len 10 mm, phào 20 mm — để nhìn thấy, bắt điểm được).
3. **Ẩn mặc định; bật / tắt ở panel viền của BẤT KỲ hình nào** (câu 3 + sửa câu 4): mắt "Nét len" / "Nét phào" trên panel viền của mặt bằng phòng / mặt bằng kịch bản (mặt bằng
   trần…) — người dùng muốn bật ở hình nào cũng được; bật mãi thì in ra.
4. **Tool đọc lại** (câu 4 — chọn cách 3): mỗi nét (polyline / line) trên layer len / phào nằm trong hình mặt bằng được CHIẾU lên mặt tường gần (≤ 50 mm): đoạn nào có nét phủ
   thì có len. BREAK / TRIM / kéo grip để cắt ngắn, xóa nét = bỏ đoạn đó; nét người dùng TỰ VẼ trên layer đó cũng được nhận (thêm đoạn); kéo dài qua cửa đi vẫn tự cắt ở cửa.
   Panel Hoàn thiện tường có nút "Đủ quanh phòng" (về mặc định chạy đủ).
5. **Layer** (câu 5): 2 dòng mới trong bảng layer ⚙ Tiêu chuẩn — "Len chân tường" (A_Len, màu 30) và "Phào" (A_Phao, màu 40), sửa được như layer khác.
- Mặt cắt: nét len / phào chỉ ở phần mặt tường THẤY có đoạn len / phào phủ (chiếu lên phương đường cắt).

### Ghi chú C1d (code 28–29/11)

- Dữ liệu: `Room.SkirtingRuns` / `CorniceRuns` (`RoomRun` — đoạn trên cạnh phòng, toạ độ như biên phòng; null = đủ quanh phòng). Luật Core `FinishRuns`: `Covered` (đoạn phủ − cửa đi),
  `Polylines` (polyline liền, nối góc, lệch vào trong vữa + 10 / 20 mm), `FromLines` (chiếu nét lên cạnh gần, đầu nét gần góc bám về góc), `SeenStations` (mặt cắt), `SameCover`.
- Mặt bằng: `RoomDeployRules.AddFinishRunLines` khi `deploy.PartShown(hình, SkirtingLinePart / CorniceLinePart)` (`HiddenParts` có khóa = ĐANG HIỆN); panel viền mặt bằng
  chính + mặt bằng kịch bản có mắt "Nét len" / "Nét phào"; mini panel Hoàn thiện tường bấm trên mặt bằng: mắt = nét sửa được, nút "Đủ quanh phòng" (`DeployPartPatch.ResetRuns`).
- Đọc lại: `ViewRenderer.AdoptFinishRuns` (`Services/FinishRunReader.cs`) đầu `UpdateRoomDeploy` + dò trong `NeedsDeployUpdate`: hình đã từng vẽ nét tool (kể cả nét đã xóa —
  `HadFinishLines`; vừa bật thì chưa đọc) → mọi LINE / LWPOLYLINE trên layer len / phào trong khung hình (gốc giấy + gốc mô hình + hệ số phóng lưu ở `DeployViewShift`
  ModelX / ModelY / Magnify; cả hình bị dời → `ViewDrift`) → khác dữ liệu → `IRoomBuilder.SaveRoom` + xóa các nét đã nhận → vẽ lại. Bộ theo dõi đánh dấu sau lệnh khi nét trên
  layer len / phào đổi / bị xóa. `RemoveLoose` không giữ nét len / phào sửa tay (đã thành dữ liệu).
- AI thử AutoCAD 2021 (file đối tác): bật Nét len → 2 polyline (phòng chữ L, cắt ở cửa đi); BREAK bỏ 1 m cạnh dưới → tool vẽ lại hở đúng 1 m, mặt cắt C hở theo; PLINE tự vẽ
  600 mm trên layer A_Len vào chỗ hở → nhận thành len, mặt cắt có thêm đoạn đó.

## Trần nâng cao (chặng C2 — người dùng chốt 5 câu 29/11, đã code)

1. **Panel tạo mặc định + sửa polyline** (câu 1 — chọn đề xuất): mini panel Trần có nút tạo Giật cấp / Khe rèm / Khe LED → tool vẽ sẵn polyline trên mặt bằng (vd. giật cấp
   cách tường 600, khe rèm dọc tường có cửa sổ); muốn hình khác thì sửa polyline bằng lệnh CAD như len / phào (C1d) → mọi mặt cắt khớp theo.
2. **Giữa cao, rìa thấp; nhiều cấp** (câu 2 — chọn đề xuất): rìa sát tường giữ cao trần đang có, vùng trong polyline cao thêm (mặc định 100); panel có nút đảo (giữa thấp hơn rìa);
   vẽ thêm polyline lồng bên trong → giật 2–3 cấp, mỗi polyline một độ cao riêng.
3. **Khe LED cả hai loại** (câu 3 — chọn đề xuất): (1) hắt sáng ở mép giật cấp — tạo giật cấp là có gờ hắt (rộng 150, gờ cao 60), panel tắt / sửa số; (2) khe LED âm trần —
   polyline tự do trên mặt bằng (rộng 50, sâu 50), mặt cắt cắt qua thì hiện khe. **THAY 30/11** — xem "Khe LED = máng hắt".
4. **Khe rèm dọc tường có cửa sổ, 200 × 150** (câu 4 — chọn đề xuất): bấm "Khe rèm" → khe sát mọi mặt tường có cửa sổ / cửa kính, chạy hết mặt tường đó; rộng 200 (từ mặt
   tường ra), sâu 150 lên trên trần; phòng không có cửa sổ → hỏi bấm mặt tường; sửa dài / ngắn bằng lệnh CAD như len.
5. **Mặt bằng trần luôn hiện + ghi cao độ vùng** (câu 5 — chọn đề xuất): mặt bằng trần của bộ triển khai luôn hiện các polyline (LED nét đứt) + chữ cao trần giữa từng vùng
   (vd. "+2.900", dời tự do — AGENTS.md mục 29); mặt bằng khác ẩn, bật bằng mắt ở panel viền như len / phào; layer mới trong ⚙ Tiêu chuẩn (giật cấp, khe rèm, LED).

Suy ra từ các câu trên + quy chuẩn đã có (không hỏi lại):
- Bấm polyline giật cấp / khe trên mặt bằng (hoặc phần trần đó trên mặt cắt) → mini panel của nó (AGENTS.md mục 32): cao thêm, đảo, hắt LED bật / tắt + rộng / gờ, khe rộng / sâu,
  thùng rác xóa. Dữ liệu lưu ở PHÒNG (mọi bộ triển khai của phòng cùng đổi) — nền đối tác đi cùng đường (quy tắc tận dụng).
- Mặt cắt: mép giật cấp = tấm thạch cao đứng nối hai cao độ (mỗi khối trần một polyline kín, AGENTS.md mục 30); ty treo theo từng vùng; dim chi tiết thêm cao trần từng vùng
  cắt qua.

### Ghi chú C2 (code 29/11)

- Dữ liệu phòng: `Room.CeilingZones` (`CeilingZone`: đa giác + `Raise` so với cao trần phòng, `NoCove`), `CurtainRuns` (`RoomRun` như len, null / rỗng = không khe), `LedLines`
  (`CeilingLine`), cỡ `CoveWidth / CoveLip / CurtainWidth / CurtainDepth / LedWidth / LedDepth` (0 = mặc định 150 / 60 / 200 / 150 / 50 / 50). Dịch vụ phòng `SaveRoom` chép đủ.
- Luật Core `CeilingRules`: `NewZone` (lùi mặt hoàn thiện + 600 → 400 / 300 / 200; đã có vùng → lồng trong vùng LÁ lớn nhất, +100), `WindowRuns` / `EdgeRun`, `Pockets`
  (dải khe rèm + khe LED), `Profile` (mặt dưới trần dọc đường cắt), `Shelves` (gờ hắt), `SeenEdges` (mép thấy sau đường cắt), `FromPolygons` (đọc lại: giữ cao / hắt
  vùng cũ gần nhất), `SameZones` / `SameLines`. Panel: `DeployParts.Apply(room, patch, insets, openings)`.
- Mặt bằng: `RoomDeployRules.AddCeilingLines` — nguồn riêng `DeployParts.CeilingPlan` (bấm → panel Trần; `RemoveLoose` không giữ NÉT sửa tay — đã thành dữ liệu — nhưng
  giữ CHỮ cao trần dời tay); hiện theo `CeilingLinesShown` (mặt bằng trần = kịch bản lớp phủ trần `RoomDeployInput.CeilingPlanIds`: mặc định hiện; mặt bằng khác mặc định
  ẩn; khóa `CeilingLinePart`); panel viền mặt bằng có mắt "Nét trần". Gờ hắt trên mặt bằng = nét khuất lùi ½ rộng hắt (không đọc lại).
- Đọc lại: `AdoptCeilingLines` (`FinishRunReader.cs`) trong `AdoptFinishRuns` — polyline KÍN layer giật cấp → vùng; layer khe rèm → `FinishRuns.FromLines`; layer LED →
  khe (chỉ nét có đoạn trong phòng). Hình chưa từng vẽ nét layer đó mà phòng đã có dữ liệu → bỏ qua. Bộ theo dõi đánh dấu sau lệnh khi nét 3 layer này đổi.
- Lệnh `TPA_ROOM_DEPLOY_PART`: "Khe LED" (+) hỏi điểm trên một mặt bằng của bộ như PLINE (Enter xong, Esc hủy); "Khe rèm" khi phòng không có cửa sổ → hỏi bấm mặt tường
  (`ViewRenderer.PlanMappings`: khung phòng trên giấy → toạ độ thật).
- AI thử AutoCAD 2021 (file đối tác, phòng chữ L): bấm trần mặt cắt B → panel Trần có Giật cấp / Hắt LED / Khe rèm / Khe LED; "+ Giật cấp" → mặt cắt có tấm cao + tấm đứng +
  gờ hắt + ty treo từng cấp + nét thấy mép xa, dim chi tiết; mắt "Nét trần" ở viền mặt bằng → polyline giật cấp + nét hắt + chữ +2.800 / +2.900; bấm polyline → panel; GÕ 250 vào
  ô Cấp 1 (UI Automation) → +250 (chữ +3.050, dim 250); dời cạnh trái polyline 300 (LISP như grip) → đọc lại, vẫn +250; "Khe rèm" → khe dọc tường cửa sổ (mặt cắt A / C có hốc);
  "Khe LED" → hỏi điểm, gõ 3 điểm → polyline LED; lưu + mở lại → dữ liệu còn. Sửa sau thử: chữ "Cấp 1" bị bẻ dọc, dòng "Chưa có" đè hàng Khe LED, nét LED chưa đứt.
  CHƯA thử: nút xóa cấp / đảo / tắt hắt / bỏ khe rèm / xóa khe LED, khe rèm khi phòng không cửa sổ, mặt bằng trần (bộ thử không có kịch bản mặt bằng trần), AutoCAD 2025.

### Ghi chú ảnh thử C2 (29/11, 5 ảnh)

- "Thay đổi thông số khe rèm đang bị lỗi" — gốc: mỗi lần vẽ lại, nét trần / len / phào trên mặt bằng được ĐỌC LẠI trước (`AdoptFinishRuns`), kể cả khi người dùng chưa đụng
  tới → nét cũ (rộng cũ) đè số vừa đổi ở panel (rộng nhỏ hơn → nét cũ ngoài tầm đọc → mất khe). Sửa một lần cho mọi loại (len, phào, giật cấp, khe rèm, khe LED):
  `ToolLinesTouched` — chỉ đọc lại khi nét tool bị xóa / sửa (vân tay khác) hoặc có nét người dùng vẽ thêm; còn nguyên → dữ liệu phòng là nguồn chuẩn.
- Màu layer khe rèm mặc định 130 → 161 (cùng tông xanh giật cấp 150, khác lục lam tường). Bản vẽ đã có dòng khe rèm giữ màu cũ — đổi ở ⚙ Tiêu chuẩn.
- Mặt cắt: khung xương = MỘT polyline chạy theo cả profile trần (hốc khe rèm, tấm đứng giật cấp — đi sau tấm đứng, lệch 30 về phía thấp; Core
  `RoomDeployRules.CeilingFrameSegments`); ty treo phía trên từng đoạn (cả hốc hẹp). Nét thấy mép xa không vẽ trùng tấm máng hắt. Dây LED trong máng hắt (20 × 10, sát gờ) trên
  layer thiết bị điện (`DeployLayers.Elec` → A_Elec ⚙ Tiêu chuẩn).
- Panel Trần: chức năng ĐANG DÙNG nổi lên — nhãn Giật cấp / Hắt LED / Khe rèm / Khe LED màu nhấn đậm khi có, ô số của chức năng chưa dùng mờ.
- Dim ảo + Tab trên nét trần: người dùng chốt 4 câu → mục "Sửa nét trần bằng dim ảo" ngay dưới.

## Sửa nét trần bằng dim ảo (người dùng chốt 4 câu 29/11, đã code)

Ảnh thử 29/11: "khi chọn vào nét trần, thì có thêm chức năng sửa tool sẽ phá polyline ra + ẩn nét đứt demo và nét đứt khe đi. Tất cả các nét đại diện chính cho trần phải có
dim ảo khoảng cách so với tường và nét trần khác, có thể tab vào sửa số giống như chức năng vẽ tường đã có".

1. **Bấm nét giật cấp → tách thành từng cạnh rời** (người dùng chọn thay cho phương án đề xuất "giữ polyline"): mỗi cạnh một LINE cùng layer + thẻ nguồn (bấm cạnh vẫn mở panel
   Trần), các cạnh được chọn sẵn (grip từng cạnh), ẩn nét sáng cam + nét đứt hắt LED trong lúc sửa.
2. **Dim ảo mỗi cạnh tới nét SONG SONG gần nhất** (đề xuất): mặt hoàn thiện tường, cạnh cấp khác, nét khe rèm / LED; vùng giật cấp đo RA NGOÀI vùng, khe LED đo phía gần hơn. Tab
   / bấm số → ô gõ số (CÙNG bộ dim tạm của tường); Enter → cạnh dời song song, hai cạnh kề kéo dài / cắt ngắn tới giao điểm (vẫn kín góc).
3. **Ghép lại CHỈ KHI BỎ CHỌN** (người dùng chọn thay cho "sau mỗi lần sửa"): trong lúc sửa (gõ số, MOVE, grip từng cạnh) mặt cắt đứng yên; Esc / bấm ra ngoài → ghép cạnh thành
   polyline kín (cạnh bị MOVE lệch vẫn nối tới giao điểm), nét đứt hắt hiện lại, mặt cắt cập nhật một lần.
4. **Cả 3 loại nét trần** (đề xuất): giật cấp (như trên); khe LED tách thành đoạn rời như giật cấp, dim từ tim khe tới nét song song gần nhất; khe rèm KHÔNG tách — dim từ nét khe
   tới mặt tường (= rộng khe), gõ số = đổi rộng khe (như ô Khe rèm trên panel).

### Lượt 2 — bỏ tách cạnh vì gây lag (người dùng 29/11, tự do đề xuất)

"Khi tôi click vào các đối tượng thuộc trần để sửa, tôi không sửa gì mà esc ra, tool vẫn tự động vẽ lại gây quá lag … giải quyết triệt để … có thể bỏ các nét hiện demo thừa".
Gốc: bấm chọn chạy lệnh TÁCH (ghi bản vẽ) → Esc thấy cạnh rời → buộc ghép + VẼ LẠI CẢ BỘ (mặt bằng + mọi mặt cắt). Thay câu 1 bằng:

- **Bấm chọn KHÔNG ghi gì vào bản vẽ**: polyline giữ nguyên (grip giữa cạnh của AutoCAD vẫn kéo từng cạnh), nét đứt hắt giữ nguyên; chỉ hiện dim ảo (hình tạm) + tắt nét
  sáng cam.
- **Gõ số trên dim = dời đỉnh của CHÍNH polyline** (lệnh nhẹ, không vẽ lại bộ); hai cạnh kề vẫn kéo dài / cắt ngắn giữ kín góc.
- **Esc / bỏ chọn: chưa sửa gì → không làm gì**; đã sửa (gõ số, grip, MOVE…) → đồng bộ MỘT lần (mặt cắt theo) — câu 3 giữ.
- Khung đo: mặt tường đọc nguồn bộ (nặng) MỘT lần rồi lưu theo bộ | hình (đọc lại khi dấu nguồn bộ / chỗ hình đổi); nét trần khác lấy từ danh sách nét của bộ (không quét Model).
- Chọn bằng LISP (`sssetfirst`, công cụ chọn nhanh) cũng mở mini panel (bộ theo dõi xét lại vùng chọn khi LISP xong).

### Ghi chú code (29/11)

- Lượt 2: `CeilingEditSession` giữ MỘT handle polyline + cờ `Edited`; bỏ lệnh tách (`TPA_ROOM_DEPLOY_CEILING_EDIT`); `TPA_ROOM_DEPLOY_CEILING_EDGE` sửa đỉnh polyline;
  `ViewRenderer.CeilingEditWalls` (mặt tường, lưu `WallCache`) + `CeilingEditLines` (nét trần từ `deploy.Handles`); `RoomDeployWatcher.OnLispEnded`. AI thử AutoCAD 2021:
  chọn → Esc không vẽ lại (handle polyline giữ nguyên); Tab gõ 300 → cạnh dời ngay, không vẽ lại; Esc → vẽ lại đúng một lần. Các dòng dưới là bản lượt 1 (tách cạnh — đã bỏ).
- Core `CeilingEditRules` (`Project/CeilingEdit.cs`): `Explode`, `Join` (ghép đoạn rời thành chuỗi kín / mở, đỉnh = giao hai đường kề, bỏ đỉnh thẳng hàng; khe hở ≤
  `ZoneJoinGap` 1000 / `LedJoinGap` 50 mm thật), `ChainPoints`, `ShiftEdge`, `EdgeDims` (dim tới nét song song gần nhất, số = mm thật), `MoveFor`.
- Dim ảo dùng chung: Abstractions `ITempDimEditor` (module Tường đăng ký `TempDimEditorService` → `TempDimDisplay.ShowExternal`, `TempDimInput` gọi hàm của module khác khi
  `TempDimDisplay.External`); panel tường / cửa ẩn chỉ xóa dim CỦA NÓ (`ClearOwn`).
- Module Công trình: `Services/CeilingEditSession` (phiên: handle cạnh theo thứ tự, dim, `HoldAfterCommand`), lệnh `TPA_ROOM_DEPLOY_CEILING_EDIT` (tách — bộ theo dõi tự gửi
  khi bấm MỘT polyline giật cấp / LED) và `TPA_ROOM_DEPLOY_CEILING_EDGE` (dời cạnh); `RoomDeployWatcher.KeepCeilingEdit` (vùng chọn = cạnh của phiên → giữ panel + làm mới dim;
  rỗng ngay sau lệnh khác → chọn lại; khác → kết thúc + đồng bộ). Đọc lại `AdoptCeilingLines` ghép LINE rời (`JoinLoose`) → luôn nhận khi có cạnh rời (xóa cạnh, vẽ lại
  polyline). Khung dim: `ViewRenderer.CeilingEditFrame` (toạ độ giấy, đơn vị = hệ số phóng hình).
- AI thử AutoCAD 2021 (chọn polyline bằng LISP rồi gọi lệnh tách — bấm chuột giả lập không ăn trong phiên thử): vùng chữ L tách 14 cạnh + 14 dim; Tab → ô số 600, gõ 400 → cạnh
  dời 200 về phía tường, cạnh kề kéo theo; ZOOM giữa chừng → vẫn giữ cạnh + dim; Esc → ghép 1 polyline kín ở chỗ mới, nét đứt hắt hiện lại, bộ vẽ lại. Khe LED: tách 2 đoạn,
  gõ 500 → đoạn dời, Esc → 1 polyline 3 đỉnh. CHƯA thử: bấm chuột thật vào nét (bộ theo dõi tự gửi lệnh tách), dim khe rèm, MOVE / grip một cạnh rồi bỏ chọn, AutoCAD 2025.

## Vẽ nét trần bằng PLINE của AutoCAD (người dùng chốt 5 câu 29/11)

"đưa ra giải pháp công cụ giúp người dùng vẽ được các nét kiểu trần trên mặt bằng với các nút tinh gọn … bằng các công cụ mặc định của cad với polyline, và tool tự chọn đúng vào
layer của từng kiểu trần, sau khi vẽ xong người dùng lưu lại thì tool tự cập nhật vào các mặt cắt."

1. Nút nằm trên **tab Triển khai** (nhóm "Vẽ trần") + ribbon: Giật cấp · Khe rèm · Khe LED · ✓ Cập nhật. Bấm nút đầu → tool hỏi bấm vào mặt bằng phòng (bản vẽ chỉ có một bộ
   thì không hỏi); các nút sau dùng lại phòng đó tới khi ✓ Cập nhật.
2. "Lưu lại" = nút **✓ Cập nhật**: trong lúc vẽ tool không vẽ lại gì (không lag); ✓ đọc hết nét một lần, mặt cắt cập nhật, một bước UNDO. Ctrl+S chỉ là lưu file.
3. Khe rèm **vẽ tự do như giật cấp**.
4. Nét khe rèm = **khung kín quanh vùng khe** (hình rộng bao nhiêu thì khe rộng bấy nhiêu, đặt đâu cũng được); sâu khe lấy từ ô Khe rèm của panel. Khe rèm "+" của panel (dọc tường
   cửa sổ, nét mở) giữ như cũ.
5. Giật cấp: **hỏi cao ngay lúc bấm** ("Cao giật cấp <+100>:", Enter = số cũ, số âm = hạ), nhớ số cho lần sau; vẫn sửa được ở panel Trần.

Cách làm: mỗi nút bật hiện nét trần của mặt bằng đó (nếu đang ẩn), đặt layer hiện hành đúng kiểu, gọi PLINE gốc của AutoCAD, xong thì trả layer cũ. Giật cấp / khe rèm chưa khép
kín → nhắc ngay (gõ C để khép).

### Ghi chú code (29/11)

- Lệnh `TPA_CEILING_STEP / _CURTAIN / _LED` (`Commands/ProjectCommands.CeilingDraw.cs`): phiên `CeilingDrawSession` (bộ + mặt bằng + cao theo handle), bật `CeilingLinePart`
  (phòng đã có phần trần thì vẽ lại một lần để thấy nét cũ), đặt `CLAYER`, `SendStringToExecute("_.PLINE ")`, PLINE xong / hủy trả `CLAYER`. `TPA_CEILING_APPLY` vẽ lại bộ đang
  vẽ trước rồi mọi bộ của phòng, báo số nét chưa nhận (`UnreadCeilingLines`).
- Trong phiên `RoomDeployWatcher` bỏ qua thay đổi nét 3 layer trần (`CeilingDrawSession.Holds` — so `Database` bằng `==`, không `ReferenceEquals`).
- Dữ liệu: `Room.CurtainSlots` (khung kín). Đọc lại layer khe rèm: kín (nhỏ hơn 60% diện tích phòng) → khung; mở → đoạn theo cạnh (`CurtainRuns`). Chỉ xóa nét đã nhận.

### Lượt 2 (người dùng 29/11 tối, 4 ảnh — THAY cách làm PLINE ở trên)

- "Khi bấm các nút vẽ trần … người vẽ có thể dùng các lệnh vẽ mặc định của cad để vẽ cho nhiều trường hợp hình học khác nhau … ví dụ vẽ rec" → nút chỉ ĐẶT LAYER hiện hành
  (không gọi PLINE); vẽ bằng REC / PLINE / LINE / ARC / CIRCLE / ELLIPSE / SPLINE; bấm lại nút đang vẽ = thôi (trả layer cũ); ✓ trả layer cũ. Cung / tròn đọc thành dây cung
  (võng 0,5) rồi vẽ lại thành cung thật (`ArcFit`).
- "Khi mặt bằng trần chưa có sự thay đổi thì nút cập nhật tối" + lag → KHÔNG còn tự vẽ lại khi nét trần đổi (cả sửa tay, grip, gõ số dim ảo): nút ✓ sáng, bấm mới cập nhật
  (thay câu 3 mục "Sửa nét trần bằng dim ảo": bỏ chọn không tự đồng bộ).
- ~~Khe LED hiện trên mặt bằng đúng bề rộng (hai mép + tim)~~ — thay 30/11, xem "Khe LED = máng hắt".
- Ô Khe rèm "không chỉnh được": khung vẽ tay hình chữ nhật đổi rộng theo ô (cạnh gần tường đứng yên), ô hiện rộng thật của khung. Khung không phải chữ nhật: sửa bằng lệnh CAD.

**Lag** (đo AutoCAD 2021, bộ mặt bằng + 4 mặt cắt): ~100 dim chiếm ~635 / 800 ms mỗi lần vẽ → giữ dim không đổi (`Services/DeployDimReuse.cs`): còn ~0,2–0,4 s / bộ
(98 / 98 dim giữ).

### Lượt 3 (người dùng 30/11, 4 ảnh)

- **Tốc độ = quy chuẩn** (AGENTS.md mục 33). Gốc lag: bộ theo dõi đọc cả bảng thiết lập 2 lần cho MỖI nét trong sự kiện → ✓ mất 14,5 s (13,7 s nằm ở Commit). Sửa: sự kiện
  chỉ ghi layer, phân loại một lần sau lệnh. Thêm: chỉ vẽ lại chỗ đổi (`Services/DeployReuse`, chữ ký `DeployItemSignature` trong thẻ `TPA_REPR`; chữ ký gồm bản build nên
  bản tool mới vẽ lại một lần). Đo AutoCAD 2021: ✓ 0,75 s, giữ nguyên ~310 / 327 đối tượng mỗi bộ; log ghi thời gian từng bước.
- Mép giật cấp phía sau đường cắt chỉ vẽ ở chỗ trần đang cắt CAO hơn mép ("lỗi nét" chạy ngang trong trần).
- Dim phía trên mặt cắt = tường + các mép đổi cao của trần ("dim chuẩn theo trần"); phía dưới giữ theo cửa. Chưa dim bề rộng máng hắt.
- Cửa trên mặt đứng (chưa gán model): chỉ biên dạng ô cửa; mã cửa mặc định tắt (bật ở bảng Triển khai).
- Layer trần cùng màu giật cấp (ACI 150), vẫn tách layer; màu mặc định cũ 161 / 2 tự đổi.
- Hình Khe LED: đã chốt, xem mục dưới.
- Chọn mẫu cửa trên bản vẽ: grill-me xong 30/11 → spec `walls/door-views.md` (chờ duyệt). Ghi cũ: **Chọn block cửa trên bản vẽ để gán
  cho ô cửa + thư viện cửa JSON** — chức năng mới, hỏi từng câu (grill-me) trước.

### Khe LED = máng hắt (người dùng 30/11: "đường vẽ là tự do, giống các công cụ kia, ví dụ trên mb sẽ là rectange từ C tới tường"; C = mép gờ)

- Nét vẽ (lệnh CAD bất kỳ, layer khe LED): **hình kín = phần hở** nhìn thấy từ dưới; **nét hở = mép gờ**, phần hở là dải từ nét tới tường gần (hai đầu nối vào tường,
  đi men tường phía cho diện tích nhỏ). Mép cách mặt hoàn thiện ≤ 30 hoặc lấn vào / qua tường = sát tường (đặt đúng lên mặt vữa).
- Máng nằm NGOÀI phần hở, dọc mọi mép không sát tường: rộng 150 (mép gờ → tấm đứng sau), trần trong khe cao hơn trần thấp 200, gờ cao 60 (chung với gờ hắt), dây LED
  trên máng sát gờ — cùng hình với gờ hắt của giật cấp. Panel Trần: ô "Rộng máng LED" / "Cao khe LED".
- Mặt bằng: nét người dùng vẽ giữ nguyên + dải LED nét khuất cách mép gờ 75 phía trong máng (không đọc lại).
- Nét nằm ngay trên mặt tường (phần hở < 30) → không có khe. Trường cỡ đổi tên (`ledCoveWidth` / `ledCoveDepth`) nên số 50 × 50 / số gõ cũ bỏ qua; nét khe LED cũ
  (đường tim) được đọc theo nghĩa mới → vẽ lại.
- Code: Core `CeilingRules.LedCoves / LedStrips` (`CeilingLedCoves.cs`), `Shelves` dùng chung cho gờ hắt và khe LED. Bỏ `LedOutline`, `LedStations`.
- Chưa dim mép gờ trên mặt cắt (hàng dim trên tới tấm đứng sau máng).

## Chưa hỏi (ghi lại để hỏi ở chặng sau)
- Trần nâng cao sau C2: khe rèm / LED / hắt cỡ riêng từng đoạn (nay cỡ chung của phòng); chữ cao trần dời tay không tự cập nhật số khi đổi cao (giữ như mọi chữ sửa tay).
- Hoàn thiện tường: theo từng mặt tường (cạnh phòng) hay cả phòng; vùng ốp / sơn theo cao độ (vd. ốp 900 + sơn tới trần) và vùng tự do vẽ bằng nét CAD (tool nhận diện); thư viện vật
  liệu hoàn thiện (⚙ Tiêu chuẩn).
