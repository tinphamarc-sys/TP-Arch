# Triển khai phòng trên NỀN ĐỐI TÁC (mặt bằng CAD chưa có dữ liệu BIM)

Trạng thái: **Đã duyệt 27/11** (7 lựa chọn + chặng + đề xuất; sửa: dầm tự thiết lập ngầm — câu 8). Đang làm N1. Lệnh: `TPA_ROOM_DEPLOY` (mở rộng).

## Mục tiêu

Nhận mặt bằng CAD của đối tác (không có dữ liệu BIM, không đúng chuẩn) → ra bản vẽ triển khai phòng (mặt bằng + mặt cắt + khung tên) nhanh, không phải vẽ lại
mặt bằng.

## Người dùng đã chốt (27/11, hỏi từng câu)

1. Mặt bằng phòng có **cả hai kiểu**, gạt trên mini panel: "Nền đối tác" (nét của đối tác cắt theo phòng, tool thêm dim / ký hiệu) và "Vẽ lại" (tool vẽ theo chuẩn từ
   phần đã khai báo).
2. **Mở thẳng file đối tác** và triển khai ngay trong đó (không XREF, không dán sang file khác).
3. Khai báo phòng = **tool tự dò**: lần đầu bấm một nét tường (nhớ theo bản vẽ), sau đó bấm một điểm trong phòng; đóng ô cửa theo block cửa; không dò được → bấm các
   góc. Đường bao hiện nét tạm cam để xem rồi mới nhận.
4. Cửa = tool nhận vị trí + bề rộng từ block cửa; **mỗi mẫu block hỏi một lần** (cửa đi / cửa sổ, cao, bậu) rồi nhớ; cửa khác thì sửa riêng trên mini panel. Không có
   block / không đọc được → bấm 2 mép.
5. Chiều cao **hỏi một lần cho cả file** (cos sàn, cao tầng, cao trần, lớp sàn — điền sẵn số); phòng khác (vệ sinh hạ sàn / trần) sửa riêng.
6. Trục = tool **tự đọc tên + vị trí trục của đối tác**, không vẽ đè lên nền; bản triển khai có dim trục + bóng trục theo chuẩn. Không đọc được → quét chọn nét trục.
7. Kiểu "Nền đối tác": **tự đổi sang layer chuẩn** theo vai trò — tường → layer tường, cửa → layer cửa, còn lại → layer nội thất nét mảnh. Kích thước, trục, chữ của
   đối tác không chép vào bản triển khai.

8. (Duyệt spec 27/11) **Dầm tự thiết lập ngầm** theo hệ lưới trục + cột như nhà phố thông thường, để mặt cắt có hệ dầm cơ bản; người dùng chỉnh dầm / sàn sau bằng
   mini panel. Như các phần khác: dữ liệu ngầm, không vẽ đè lên nền đối tác.

## AI đề xuất (người dùng duyệt 27/11)

- Tool **không vẽ tường / cửa của mình đè lên mặt bằng đối tác**; dữ liệu tường + cửa lưu ẩn trong bản vẽ. Trên mặt bằng gốc chỉ thêm: tag phòng, đường bao phòng nét
  đứt, ký hiệu hướng nhìn (như triển khai phòng hiện nay). Ngoại lệ so với quy tắc "mỗi cấu kiện một đối tượng" (ADR-0011) → ghi ADR khi làm.
- Một ô cửa khai báo **một lần cho cả file** (tường chung của hai phòng dùng chung), không lưu riêng theo phòng.
- Bề dày tường đo từ nét song song của đối tác; không đo được → hỏi một lần.
- Cột: bấm layer cột cùng lúc với layer tường.
- Nét đối tác không bị sửa / khóa / xóa (AGENTS.md mục 29). Nên lưu file thành tên khác trước khi làm.

## Giới hạn đã báo trước

- **Mặt cắt không có đồ nội thất / thiết bị của đối tác** (nét mặt bằng không có chiều cao) — chỉ có tường, cửa, cửa sổ, sàn, trần, dim, cos, ghi chú.
- Kiểu "Vẽ lại": đồ đạc vẫn lấy nét của đối tác (tool không đoán được đó là đồ gì).
- Đối tác gửi bản mới: chưa tự mang phần đã khai báo sang (làm sau).

## Chặng

| Chặng | Nội dung | Người dùng thử được |
| --- | --- | --- |
| N1 | Chỉ layer tường / cột / cửa; dò phòng xuyên block + bấm góc dự phòng; bảng chiều cao lần đầu; phòng + tag; **mặt bằng phòng kiểu "Nền đối tác"** (đổi layer, dim chi tiết + tổng, tên, khung tên); mini panel phòng | Ra mặt bằng phòng in được từ file mẫu |
| N2 | Nhận cửa theo mẫu block + bấm 2 mép; mini panel cửa; **mặt cắt** 4 phía | Ra đủ mặt cắt có cửa đúng cao / bậu |
| N3 | Đọc trục của đối tác → dim trục + bóng trục; **dầm ngầm theo trục + cột** (câu 8) | Bản vẽ đủ 3 hàng dim; mặt cắt có dầm |
| N4 | Kiểu "Vẽ lại" + nút gạt hai kiểu | Gạt qua lại một phòng |
| Sau | Mang khai báo sang bản mới của đối tác; khai báo nhiều phòng một lần; đồ nội thất trên mặt cắt | |

Rủi ro lớn nhất: **dò vùng kín từ nét rời nằm trong block** — việc đầu tiên của N1 là thử dò trên file mẫu (đọc bản sao), dò kém thì báo người dùng trước khi làm tiếp.

## File mẫu của người dùng

`File doi tac test.dwg` (thư mục `Test_TP_Arch_8888` trên Google Drive của người dùng) — đọc bản chép ngày 27/11:

- đơn vị mm, đúng cỡ thật (trục 16900 × 7280), Z = 0;
- tường + cửa + cầu thang + hatch gói trong MỘT block; layer tường `DPG_A_TƯỜNG` (line + polyline hở rời), hatch layer `ERAS-HATCH`, cửa là block động lồng bên trong
  (layer `DPG_A_Cửa đi`, `NH-CUA DI`);
- cột = block hatch đặc (layer `Start Net Cot`); lưới = một block (bóng có thuộc tính + polyline); kích thước = một block;
- đồ nội thất nét rời layer `DPG_A_Nội thất`; không có tên phòng;
- tường dưới xiên (trục A' / A: cạnh trái 7280, cạnh phải 6950) → phòng không vuông; khu giữa thông nhau → phải bấm góc.

## Ghi chú N1 (đã code 27/11, build 2021 + 2025; AI đã tự thử trong AutoCAD 2021 trên bản chép file mẫu — F 1088–1094, riêng bảng chiều cao chưa thử)

- **Thử dò trước khi code** (đọc bản chép file mẫu bằng accoreconsole): nét tường lấy trong block, bắc cầu ô cửa → tìm đúng phòng ngủ trái (24,5 m², chữ L gồm cả lối vào),
  WC trái (7 m²), WC phải (9,6 m² — vách kính không nằm layer tường), buồng thang; khu giữa + phòng ngủ phải thông nhau → bấm góc.
- Core `Project/PartnerBase.cs` (test `PartnerRoomsTests`): `PartnerBaseSettings` (NOD `TPA_PARTNERBASE`, `tpa.partnerbase` v1: layer tường / cột / cửa, chiều cao đã hỏi, cao
  trần, lớp sàn, bề dày dự phòng); `PartnerRooms.Bridges` (hai đầu nét thẳng hàng trong khung ô cửa nới 250 mm, khe 300–6000, khe nằm giữa hai đầu) → `FindRoom`
  (`RegionFinder`); `PartnerRooms.Walls` = tường NGẦM mỗi cạnh biên phòng (mã `nen:<phòng>:<cạnh>`, đường vẽ = mặt trong, thân phía ngoài, dày = nét song song gần nhất
  50–600 mm phía ngoài, không có → 200); `PartnerHeights.Apply` (cos sàn → tầng đang vẽ, cao tầng → tầng trên / thêm "Mái"; vượt tầng kế → lỗi, không sửa).
- Dữ liệu: `RoomDeploy.PartnerBase` (thêm trường, không tăng phiên bản); `RoomDeployInput.PartnerBase` → mặt bằng như block nhóm (B4) với nhóm `GroupBlockGroups.PartnerBase`
  ("NEN"): bản chèn block nền `TPA_TK_NEN_DOI_TAC` (mang mã dự án) cắt theo đường bao. Tường ngầm vào `Input.Walls` → dim, nét đứt bao phòng, mặt cắt dùng như tường tool.
- Cad (module Công trình): `Services/PartnerBaseReader` — duyệt Model + block lồng, layer hiệu dụng + ẩn / hiện như AutoCAD (nét layer "0" theo bản chèn), bỏ đối tượng
  tool ở mọi cấp, chữ / dim / bảng, layer trục / dim (trừ layer đã chỉ); gom mặt tường / cột / khung ô cửa; dấu nội dung từng nét, dấu của bộ = nét chạm khung phòng ± 3 m;
  chép block nền (Clone + biến đổi, layer theo vai trò: cửa / hatch → hatch tường / tường / cột / còn lại → nội thất; nét ByLayer), chỉ chép lại khi dấu cả nền đổi (dấu ghi
  sau khi chép xong). Quét một lần mỗi giao dịch.
- Lệnh `TPA_ROOM_DEPLOY` (`Commands/ProjectCommands.PartnerBase.cs`): bấm điểm không ra phòng theo tường tool + (đã chỉ layer HOẶC tầng chưa có tường tool) → dò trên nét
  đối tác; từ khóa **N** = chỉ lại layer; xem trước nét tạm cam, Enter nhận / G bấm góc; bảng `Views/PartnerHeightsDialog` lần đầu (số gõ trước nhớ trên máy
  `deploy.partner.*`); phòng biên cố định + bộ cờ nền đối tác; không dựng tường bao tool.
- Chưa: cửa trên mặt cắt (N2), trục + dầm ngầm (N3), kiểu "Vẽ lại" (N4). Đã biết: Polyline2d / 3d cũ không chép vào nền; bảng chiều cao ghi cos tầng ngay khi Lưu (bấm
  Hủy ở bước sau vẫn giữ cos).

- **AI tự thử trong AutoCAD (27/11 tối, người dùng yêu cầu)** — AutoCAD thử riêng, thu nhỏ / nửa phải màn hình, script + in PNG: phòng ngủ trái dò đúng (chữ L 24,48 m²), mặt bằng
  có nét đối tác + dim 4 phía + tag + khung tên, mặt cắt có tường / sàn / trần / ghi chú; khu giữa bấm góc G chạy. Sửa sau khi thử:
  - phòng dò có cạnh 50 mm (gờ cột) bị từ chối → biên dò trên nét đối tác chỉ loại cạnh < 10 mm (`PartnerRooms.MinEdge`, `RoomGeometry.Validate(…, minEdge)`);
  - XCLIP block nền eInvalidInput vì đường bao tự cắt ở gờ cột → `Polyline2.RemoveLoops` trong `OffsetEdges` (cũng giúp phòng thường có trụ tường);
  - chữ tool ra "?" do kiểu chữ hiện hành của file đối tác gắn font VNI → kiểu chữ đọc được (`EntityFactory.ReadableText`, Core `TextFonts`); file dùng font Unicode giữ nguyên;
  - cạnh bấm góc qua chỗ thông bị bịa tường 200 → cạnh không có nét tường dọc theo thì không có tường (`PartnerRooms.OnEdge`, xét cả cạnh cột).
  Đã biết: mặt bằng lát sàn / trần (kịch bản) vẫn hiện đồ đạc của đối tác (block nền gộp chung); bảng chiều cao (cửa sổ WPF) chưa tự thử được.

## Người dùng thử 27/11 (tối) — chốt thêm, kèm 2 ảnh

9. Lúc chọn phòng: vùng phòng là **nét ĐỨT sáng lên** (đậm, màu cam — tự chia nét, không theo linetype của layer hiện hành).
10. Lúc chỉ layer: nét được bấm **sáng lên** để biết đã bắt đúng — làm sáng MỌI nét của layer đó (tường vàng, cột tím, khung ô cửa xanh lá), dòng lệnh báo số nét.
11. **Đường bao (nét đứt bao phòng / viền / đường cắt) bao trọn tường ngoài, không gấp khúc** — như ảnh mẫu 2: mỗi cạnh nới tới mặt ngoài CÙNG của tường + cột
    (bề dày đo theo chuỗi nét song song: nét đầu ≤ 600, nét kế cách ≤ 150 — `PartnerRooms.Thickness`; mặt cột nhô chỉ vào đường bao `RoomDeployInput.OutlineWalls`, không vào
    dim / mặt cắt), rồi nắn: bậc &lt; 500 mm đẩy ra ngang đoạn ngoài, cạnh xiên ≤ 10° (tường xiên thật) GIỮ song song tường; bậc + cạnh xiên gộp thành MỘT cạnh song song tường, ra ngoài cùng (người dùng 04/12: "đường bao là nét thẳng sạch điểm
    tự động tính toán song song với tường" — thay luật kéo về phương chính 27/11; `DeployMarkupRules.Straighten` — áp cho MỌI phòng, kể cả phòng của tool). Khe hẹp
    (≤ 600 mm sau khi nới) thọc vào phòng quanh cột / đầu tường nhô vào → lấp, đường bao đi thẳng qua miệng khe (04/12, KIMTON: "ngón" viền vào cột 900 × 300). Bậc lớn (khối WC, buồng thang) giữ.

AI thử bằng chuột / phím thật trên AutoCAD thử nửa phải màn hình (người dùng cho phép): nút palette → bấm phòng → nét đứt sáng → Enter → bấm chỗ đặt → lăn chuột phóng — đạt.
Lỗi tìm ra khi thử: nắn cạnh xiên cắt với cạnh kề gần song song → viền văng hàng chục km, khung trống + báo "lớn hơn khổ A0" — đã chặn (cạnh kề phải lệch ≥ 30°, kết quả không
vượt khung bao ban đầu quá 1,5 m).

## Ghi chú N2a (28/11 — cửa theo mẫu block + mặt cắt có cửa; AI thử trong AutoCAD)

- Ô cửa = KHE tường đã bắc cầu ở bước dò phòng (chính xác hơn khung bao block — khung gồm cả cung cánh mở): tâm = giữa khe, rộng = dài khe. Mỗi khe vào ĐÚNG một tường ngầm
  (cạnh phòng chứa phần dài nhất của khe — cạnh thẳng hàng bị gờ chia đôi không nhận hai lần). Core `PartnerRooms.OpeningGaps` / `PlaceOpenings`, test `PartnerRoomsTests`.
- Mẫu = tên block (block động → tên block gốc, vd. `D1_plan`), lưu `PartnerBaseSettings.OpeningTypes` (`PartnerOpeningType`: loại cửa đi / cửa sổ / không phải cửa, cao, bậu,
  mã D1, D2… / S1, S2…). Lệnh: sau khi nhận vùng phòng, mỗi mẫu CHƯA hỏi → ô cửa của mẫu sáng xanh lá + dòng lệnh `[D Cửa đi/S Cửa sổ/Không phải cửa (K)]` (đoán theo tên
  block / layer), Cao, Bậu (số sẵn: cửa đi 2200 / 0, cửa sổ 1400 / 900; Enter = nhận). Sửa mẫu → dấu nguồn đổi → bộ vẽ lại.
- Thử file mẫu: phòng ngủ trái hỏi 2 mẫu (D1_plan = cửa đi, D2b_acd = cửa sổ) → mặt cắt có cửa đi + cửa sổ (bậu / đỉnh trên dim), mã trên mặt bằng.
- Lỗi tìm ra khi thử (không riêng nền đối tác): khung bản vẽ đặt theo bản XEM TRƯỚC (phòng nháp) còn hình vẽ theo bản THẬT (phòng đã ghi) — lệch vài chục mm đổi khổ giấy một
  hình (A2 ↔ A1) → hình lệch khỏi khung. Sửa: lúc đặt bộ dựng lại từ phòng đã ghi rồi mới tính khung (`ProjectCommands.CreateDeploy`).
- Chưa (N2b): sửa riêng từng cửa trên mini panel; bấm 2 mép cho ô không có block; đổi mẫu đã hỏi (hiện: chỉ lại layer bằng N không xóa mẫu).

## Ghi chú N2b (28/11 — mini panel cửa + ô cửa tự thêm; AI thử bằng chuột trong AutoCAD 2021)

- Bấm cửa trên hình triển khai nền đối tác (mặt cắt, mã cửa mặt bằng; kể cả trong block mặt cắt) → mini panel "Cửa": Loại Cửa đi | Cửa sổ | Bỏ, Cao, Bậu, **Đồng bộ | Riêng**
  (AGENTS.md mục 31–32). Đồng bộ = sửa MẪU block (mọi ô cùng mẫu — cũng là cách đổi mẫu đã hỏi); Riêng = chỉ ô này (`PartnerBaseSettings.OpeningOverrides`, khóa = giữa khe
  làm tròn 10 mm `PartnerRooms.OpeningKey`). Đổi ô = lệnh `TPA_PARTNER_OPENING` (một bước UNDO), vẽ lại mọi bộ nền đối tác; đổi loại → mã D… ↔ S… = số lớn nhất đang dùng + 1
  (`PartnerOpeningType.NextCode(settings, …)` xét cả mẫu lẫn ô tự thêm). Core `PartnerOpeningEdits`, test `PartnerRoomsTests`.
- Mã ô cửa trên hình = `nen:o:<x;y>;<mẫu block>` (tên block AutoCAD không chứa ";") — bấm cửa đọc lại khóa + mẫu (`PartnerRooms.TryParseOpeningId`).
- **Ô cửa tự thêm** (không có block): Triển khai phòng → từ khóa **T "Thêm cửa"** (hoặc lệnh `TPA_PARTNER_OPENING_ADD`) → bấm 2 mép (phải nằm trên nét tường đối tác, ≤ 50 mm)
  → Cửa đi / Cửa sổ → Cao → Bậu. Ô này vừa khép phòng khi dò (như khe bắc cầu), vừa thành cửa (`PartnerBaseSettings.ManualOpenings`). Mini panel của ô tự thêm: không có Bỏ /
  Đồng bộ / Riêng, xóa = nút thùng rác (quy tắc 19).
- Ctrl+Z / U / REDO → panel cửa đóng (số trên panel không còn khớp bản vẽ đã lùi). Đang REFEDIT / BEDIT → chỉ ghi thiết lập, báo bấm ⟳ sau.
- AI thử (bản chép file mẫu, chuột thật): thêm cửa sổ tự thêm trên tường phải → mặt cắt B có S2 (800 × 1400, bậu 900); panel đổi cao 1600 / đổi sang cửa đi (mã S2 → D2) /
  thùng rác (dim gộp lại); cửa D1 theo mẫu: Riêng + cao 2400 chỉ cửa đó đổi (lộ ra hai cửa D1 chồng nhau là hai ô thật trong file mẫu), Đồng bộ về lại 2200; Ctrl+Z một lần
  lùi đúng một bước + panel đóng. Chưa thử: AutoCAD 2025, bấm cửa trong block mặt cắt đã đóng, mã cửa trên mặt bằng phòng.
- **Đỉnh cửa + đổi tên mã (09/12)** — người dùng (ảnh panel cửa xref D7): "Thêm thông số đỉnh cửa, khi đó tool tự tính toán lại cao cửa, bỏ chữ mã cửa bên dưới đi, chọn vào
  mã cửa góc trên bên phải có thể tự do đổi tên." Panel có ô **Đỉnh** = bậu + cao (gõ đỉnh → cao = đỉnh − bậu, bậu giữ — như ô "Cao độ đỉnh cửa" của bảng cửa 26/11; đổi bậu →
  cao giữ, đỉnh dời; đỉnh ≤ bậu → báo, giữ số cũ — Core `PartnerOpeningEdits.HeightFromTop`). Bỏ dòng mờ "Mã …". Bấm mã cam trên đầu panel (`QuickPanelWindow.SubtitleEditable`)
  → ô gõ: Enter / rời ô = đổi, Esc = thôi → patch `Code`: ô tự thêm = mã của ô; Đồng bộ = mã của mẫu (đã tách mã theo cỡ → mã của cỡ ô đang chọn; cỡ mang mã mẫu đổi cả mã
  mẫu); Riêng = mã riêng của ô (`PartnerOpeningOverride.Code`, mới, tùy chọn — dữ liệu cũ đọc như cũ). Cửa xref: xem `xref-normalize.md` "Sửa cửa xref từ hình triển khai".

## Khe tự khép (28/11 — người dùng thử + 2 ảnh: "đã khai báo layer nhưng vẫn báo không thấy vùng kín, tool nên tự động đóng kín")

- Gốc lỗi (đọc bản chép file mẫu): cửa đi ở layer `DPG_A_Cửa đi`, 2 cửa sổ tường trái phòng ngủ ở layer KHÁC (`NH-CUA DI`); người dùng chỉ một layer cửa → khe cửa sổ
  không được bắc cầu → phòng hở ra ngoài.
- Sửa (Core `PartnerRooms.AutoGaps` / `FindRoom`, test `PartnerRoomsTests`): **khe tự khép** = hai đầu nét tường thẳng hàng quay mặt vào nhau, cách 300…4000 mm, đoạn nối
  không cắt / không chạy dọc nét tường hay cạnh cột, chưa là khe ô cửa.
  - Khe có **block phủ kín** (mọi layer, trừ layer cột / dim / chữ…; nhiều block nối nhau cũng được — 2 cửa sổ liền phủ khe 2800) → luôn khép + thành ô cửa theo mẫu block đó
    (hỏi một lần như cửa thường). Bộ đọc gom block ứng viên `PartnerOutline.Blocks` (cỡ ≤ 4500 mm).
  - Khe **xuyên tường hai mặt** (mặt bên kia cũng hở đúng chỗ, cách 50…600) → luôn khép.
  - Khe trống chỉ một nét → CHỈ dùng khi vùng còn hở, rồi bỏ bớt từng khe nếu bỏ đi vùng vẫn kín (giữ khe thật cần). Lần thử đầu khép cả lối 1100 vào tủ áo → mất nửa phòng
    chữ L (20,29 thay vì 24,48 m²) → đổi thành cách này.
- AI thử (AutoCAD 2021 riêng, bản chép, chỉ layer `DPG_A_Cửa đi`): dò ra phòng chữ L 24,48 m² như trước, cửa sổ D2b_acd (layer NH-CUA DI) vào mặt cắt. F 1109–1111.
- Khe trống được khép (lối đi không block) KHÔNG thành ô cửa — mặt cắt vẽ tường kín ở đó; cần cửa thì gõ T thêm ô cửa.

## Từ khóa bấm được ở menu (28/11 — ảnh thử: "đang không chọn vào bước này được")

- Bấm "Cửa sổ (S)" trong menu cạnh con trỏ → AutoCAD gửi "C" → "Invalid option keyword", hỏi lại (đo bằng nhật ký dòng lệnh trong AutoCAD thử). Sửa CHUNG cho mọi lời nhắc
  của tool: tên hiện "chữ tắt + tên" (`[D Cửa đi/S Cửa sổ/K Không phải cửa]`) qua `PromptKeywords.AddKey` (AGENTS.md mục 21) — 95 từ khóa / 25 file; từ khóa nhiều chữ cũ
  (Tang, Moi, Banle…) thành một chữ (T, M, B…), gõ chữ đầu như trước vẫn được. AI thử: bấm "S Cửa sổ" → hỏi "Cao ô cửa <1400>", rồi hỏi tiếp mẫu cửa sổ tường trái D2b_acd.

## Ảnh thử 28/11 — mặt cắt D (sửa lỗi, không hỏi)

- "mất hatch": tường suy từ phòng (`nen:…`) nay `Hatch = true`, vật liệu `ConstructionMaterials.Brick` ("brick-fired" — tường gạch ANSI31; bản vẽ có vật liệu cùng mã ở ⚙ Tiêu
  chuẩn thì theo bản vẽ). Mặt bằng vẫn là bản chèn nền đối tác (hatch tường chỉ xem trước).
- "cửa sổ không cần nét này": bỏ bậu cửa sổ trên tường nhìn thấy (mọi bộ triển khai, không riêng nền đối tác).
- "các nét cửa yêu cầu là pline liền mạch / kín": ô cửa, khung / khuôn cắt = polyline kín; khuôn cửa đi trên tường thấy = polyline hở đáy; cánh mở = polyline gãy (nét khuất).
  Ô cửa vẫn đọc ngược được khi grip (`DeployPolyline.Measures` — mỗi cạnh một khóa, `SectionMeasures.PolylineReadings`).
- "nét này đúng không": KHÔNG đúng — nét kéo từ mép cửa D1 lên trần là mặt sau tường ngang (tường ngầm dày 200 ra ngoài phòng) bị tường gần hơn che. Nét thấy chỉ vẽ ở mép mà mặt
  nhìn thấy hai bên khác chiều sâu (`RoomDeployRules.SeenEdge`); nét góc thụt của phòng chữ L (cách mép cửa 200) giữ. AI thử trên bản chép file đối tác: hết nét thừa, còn nét góc.
- Đối tượng đang sửa bằng mini panel sáng nổi (AGENTS.md mục 32): bấm cửa nền đối tác trên mặt cắt → ô cửa + cánh + mã cửa ở mọi hình sáng cam (`GlowSource`).

## Ảnh thử 28/11 lượt 2 — 8 ảnh (sửa lỗi, không hỏi)

- "cửa trùng nhau + chưa khớp mặt bằng" (mặt cắt B "D1 D1"): khe tự khép 1150 vắt qua đoạn tường 250 thẳng hàng ở đầu ô cửa 900 (`Blocked` chỉ xét 3 điểm) → nay mọi nét
  thẳng hàng phủ một đoạn trong lòng khe đều chặn; `PlaceOpenings` một chỗ trên tường một ô cửa (khe ô cửa trước, ô bấm 2 mép, rồi khe tự khép). AI thử: mặt cắt B còn một D1 900
  đúng mặt bằng.
- "nghiêm cấm tool tạo ra các nét trùng nhau": nét thấy mép tường bị 3–4 tường ngầm (các cạnh quanh tường lửng tủ áo) cùng vẽ chồng → `RemoveDuplicateLines`. Hai nét đứng cách
  100 còn lại là hai mặt tường lửng 100 (tủ áo, có trên mặt bằng) nhìn từ đầu tường — đúng hình.
- "đối tượng vẽ ra phải là polyline kín" / "thứ tự các lớp nét, hatch như đã thống nhất": mọi khối cắt là polyline kín, vữa → gạch → bê tông; tường ngầm lấy vật liệu + hatch theo KIỂU
  TƯỜNG của bảng triển khai (`deploy.wallType`, như phòng nháp dựng tường thật), không tự đặt hatch riêng — bộ vẽ ra giống bộ của mô hình.
- "lấy layer trong bảng thiết lập làm mặc định nét đứt bao phòng": layer mặc định = layer viền của ⚙ Tiêu chuẩn, không còn báo "không có layer TPA_TK_VIEN" (tên cũ = mặc định).
- "dời kí hiệu cote qua trái chút để chữ căn giữa": `LevelMarkTemplates.UnderTag` căn CHỮ số cos giữa dưới tag (cả mặt bằng gốc lẫn mặt bằng triển khai); bề ngang chữ Arial
  ước theo cao chữ hoa (`TextWidth`). AI thử: tâm chữ lệch tâm tag ≈ 1 điểm ảnh.
- "nét sáng lên quá dày => xấu": nét sáng 2 điểm ảnh.

## Ảnh thử 28/11 lượt 3 — 6 ảnh + yêu cầu tối thượng (sửa lỗi, không hỏi)

- "phần bị thừa so với trích đoạn mb" (mặt cắt B / D chạy xuyên tường sang phòng bên, trần vắt qua tường giữa, thấy cửa D1 phòng bên — ảnh "lỗi"): bề ngang mặt cắt = đoạn đường
  cắt nằm TRONG phòng chứa điểm cắt (`RoomDeployRules.SectionSpan`), không còn cả bề ngang phòng (phòng chữ L). Chung cho mọi bộ triển khai.
- "mất hatch cột": cột đối tác (layer cột đã chỉ) = khối cột như cột mô hình (`PartnerWalls` → `SectionSolid` "nen:col:i") → mặt bằng phòng hatch bê tông THẬT (tô SOLID màu 251 của
  nền không hiện sau XCLIP / trên nền tối), mặt cắt cắt / thấy cột. Cột ngoài đường bao phòng không vẽ.
- "điều chỉnh đối tượng xong, esc không thoát lệnh": Esc trong bản vẽ đóng mini panel (Host `PanelEscWatcher`).
- "nét demo đổi thành nét đứt mảnh" + yêu cầu tối thượng nét sáng nhẹ nhất (AGENTS.md mục 32): nét đứt cam mảnh, khung bao / nét chính, chỉ đối tượng vừa bấm.

## Ảnh thử 28/11 lượt 4 — 4 ảnh (sửa lỗi; phần "tách từng cấu kiện" đang hỏi người dùng)

- "nét này lỗi" (mặt cắt: nét đứng cách mặt tường 50 chạy từ sàn lên đáy sàn trên, xuyên vùng ty treo): nét THẤY của cột nền đối tác (lượt 3 thêm cột thành khối cột, gờ cột 50
  nhô khỏi mặt tường) → cột nền đối tác chỉ vẽ phần CẮT (`RoomDeployRules.IsPartnerColumn`).
- "sai layer cửa": cửa sổ trên layer chưa chỉ mà khe tự khép đã nhận làm ô cửa → chép vào block nền lên layer CỬA (`PartnerBaseReader.IsAutoOpening`); khe do NHIỀU block cùng
  phủ (hai cửa sổ liền) → mọi block đó (`PartnerAutoGap.Covering`).
- "hatch cột lại nằm ngoài block": hatch cột vẽ TRONG block nền `TPA_TK_NEN_DOI_TAC` (`FillColumns` — vật liệu bê tông của ⚙ Tiêu chuẩn, mật độ theo tỷ lệ bản vẽ); tô cột của đối
  tác bỏ khi chép (chép vào block nhưng không hiện sau XCLIP — đo 28/11); hatch cột của tool trên mặt bằng phòng chỉ còn xem trước. Dấu chép nền `|v2` → block nền chép lại.
- Bấm sàn / trần trên mặt cắt sáng cả loạt nét cùng nguồn (sàn, trần, lớp sàn, ghi chú) → bỏ tô sáng hàng loạt (`SelectSource`), chỉ còn nét đứt mảnh của Host (yêu cầu tối thượng).

## Dữ liệu / Quy tắc / Ca kiểm thử

Chốt khi bắt đầu từng chặng (dữ liệu mới → `schemaVersion`, logic dò / nhận cửa ở Core có test). Ca thử trên file mẫu: phòng ngủ trái, hai phòng vệ sinh, phòng ngủ
phải (thông với khu giữa → bấm góc), phòng có tường xiên.

## Ngoài phạm vi

Biến toàn bộ file đối tác thành mô hình BIM tự động; khối lượng / thống kê từ file đối tác.
