# Tách cấu kiện + mini panel nâng cao trên hình triển khai (C1 đã code — 28/11; C2, C3 chưa hỏi)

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
- ĐANG HỎI (chức năng mới, người dùng gợi ý 28/11): len / phào tùy chỉnh theo polyline trên mặt bằng phòng (bấm viền mặt bằng → hiện nét len / phào khớp mặt cắt, sửa bằng lệnh
  CAD — vd. cắt ngắn chỗ tủ áp tường — mặt cắt khớp theo).

## Chưa hỏi (ghi lại để hỏi ở chặng sau)
- Trần nâng cao: khe rèm / khe LED / giật cấp — kích thước mặc định, vẽ ở đâu (mặt cắt + mặt bằng trần?), mỗi phòng một bộ hay từng cạnh.
- Hoàn thiện tường: theo từng mặt tường (cạnh phòng) hay cả phòng; vùng ốp / sơn theo cao độ (vd. ốp 900 + sơn tới trần) và vùng tự do vẽ bằng nét CAD (tool nhận diện); thư viện vật
  liệu hoàn thiện (⚙ Tiêu chuẩn).
