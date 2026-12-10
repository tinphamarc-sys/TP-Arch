# Chuẩn hóa mặt bằng XREF → cấu kiện chuẩn của tool — spec

Trạng thái: **người dùng DUYỆT 30/11** (11 câu + câu 12; câu 13–14 nét thấy chốt 01/12). X1 + X2 (tường) + X3 (cửa) + **tường vùng tự do** + **nắn nét đối tác** + **nét thấy**
(01/12, sửa theo ảnh thử của người dùng) đã code + AI thử AutoCAD 2021 trọn vòng trên bản chép file mẫu; tiếp: X4 cột + trục.

> **Mở rộng 07/12 (chặng V7, spec `normalize.md`)**: mọi bước nay cùng nhịp **hút layer → quét chọn** (thay "cả Model theo layer" của câu 4; tab xref gõ T = tất cả); bước Cửa nhận cả
> cửa nét rời, tự chia nhóm + mini panel Nhóm cửa (thay lời nhắc loại / cao / bậu); Xong / Hủy / Phạm vi là 3 icon ở đầu palette; các bước chạy thẳng trên nét CAD của bản vẽ thường.

## Lời người dùng (30/11)

> "Tôi có 1 file mặt bằng xref, bên trong có tường, các loại cửa khác nhau, cột, trục cột, bóng trục, nhưng chưa đúng quy chuẩn của tool, nét rời rạc không có thông tin, tôi sẽ
> load xref mặt bằng đó vào file tổng triển khai (file cad làm việc), tôi muốn tool có chức năng chọn vào xref đó, người dùng sẽ pick chọn các nét quy chuẩn tường, cửa, cột,
> trục cột,... tool sẽ tự vẽ chuẩn hóa lại các cấu kiện đó đúng theo quy chuẩn của tool, để tool đọc được, tạm thời điểm đặt và tên xref giữ theo file xref được load vào, để bên
> khác nhận file xref đó không bị nhảy xref, tôi muốn tận dụng trước các chức năng tool đã có để áp dụng vào cho nhanh, sau khi chuẩn hóa được mb xref đó rồi thì chỉ cần bấm
> triển khai => chọn vùng trích đoạn (đã làm) là ra được các bản vẽ khai triển, với mặt bằng là file xref vừa được tool xử lí."

Khác "Nền đối tác" (`partner-base.md`, câu 2: mở thẳng file đối tác, không XREF, dữ liệu NGẦM): ở đây mặt bằng là XREF trong file tổng và tool vẽ CẤU KIỆN THẬT. Hai cách cùng tồn tại.

## Các lựa chọn đã chốt (từng câu, người dùng chọn 30/11)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Cấu kiện chuẩn vẽ vào đâu? | **Ghi thẳng vào FILE XREF** (giữ tên file + điểm đặt xref trong file tổng → bên khác nhận không bị nhảy xref) |
| 2 | Nét gốc rời của đối tác (tường / cửa / cột / trục) sau chuẩn hóa? | **Xóa nét gốc đã chuẩn hóa**; nét chưa nhận ra được thì giữ |
| 3 | Pick / vẽ ở đâu? | **Tool mở file xref thành TAB riêng** (người dùng hỏi REFEDIT tại chỗ → AI giải thích không tận dụng được lệnh tool: dữ liệu bản vẽ nằm lại file tổng, liên kết tường ↔ cửa đứt khi REFCLOSE, tool đang hoãn / chặn lệnh trong REFEDIT). Trên file tổng: nút Chuẩn hóa → bấm xref → tab xref (chép sẵn ⚙ Tiêu chuẩn, kiểu tường / cửa, mã dự án, tầng, lưới chung) → pick, vẽ, sửa bằng mini panel → **Xong**: lưu xref, đóng tab, về file tổng, tự tải lại xref. File xref đang bị người khác mở → báo, không ghi |
| 4 | Pick nét quy chuẩn thế nào? | **Mỗi loại pick MẪU, tool tìm hết các nét giống** (tường: cùng layer, mọi cặp nét song song; cửa: mọi block cùng tên; cột: mọi hình kín cùng layer; trục: mọi nét trục + tên trong bóng), hình tạm cam những gì tìm được, Enter là vẽ. **Được pick NHIỀU layer cho cùng một loại** (người dùng: "bản vẽ đó có 2 hoặc nhiều layer tường khác nhau do vẽ layer chưa chuẩn") |
| 5 | Kiểu tường? | **Tự tạo kiểu `T<dày>`** khi chưa có (gạch, vữa theo ⚙), có rồi thì dùng, không hỏi. Người dùng thêm: tường tool vẽ ra **BẮT BUỘC đúng chuẩn tool, kín**; tường hình đặc biệt **bám đúng nét gốc**, **số lẻ giữ nguyên** theo kích thước nét tham chiếu; triển khai / mặt cắt **không được lỗi** (vd. cắt mặt cắt làm mất tường); **hatch vật liệu tự về chuẩn tool** |
| 6 | Cửa? | **Mỗi mẫu block cửa = một KIỂU CỬA tool**, tách mã theo bề rộng (D1, D2…), cửa cắt ô trên tường chuẩn, mỗi mẫu hỏi một lần cửa đi / cửa sổ / ô trống, cao, bậu; **hình mặt bằng = chính hình block đối tác** (tự lấy làm mẫu mặt bằng — ô "Mặt bằng" trên mini panel cửa, `door-views.md`), mặt đứng / mặt cắt chọn mẫu sau. Người dùng thêm: **mã cửa nhớ ở FILE TỔNG, dùng chung mọi tầng** — thêm mặt bằng tầng khác chuẩn hóa sau vẫn **cùng mã nếu cùng loại cùng kích thước**, **không bao giờ trùng mã khác kiểu** (thống kê cửa đúng) |
| 7 | Tầng + cao độ của mỗi xref? | **Hỏi tầng khi bấm Chuẩn hóa** (danh sách tầng của file tổng hoặc thêm tầng mới với cos). Tầng, cao độ, cao trần / sàn lưu ở file tổng (chung), chép sang xref; tool nhớ xref ↔ tầng, lần sau không hỏi |
| 8 | Trục? | **Một lưới chung dự án** (file tổng): xref đầu tiên → lưới chung (lệnh "lưới từ nét CAD" đã có); xref sau trùng vị trí + tên → dùng chung; trục thêm / lệch → báo, hỏi gộp vào lưới chung hay bỏ qua. Mỗi file xref vẽ lưới chuẩn của tool (trục + bóng) đúng chỗ nét trục cũ |
| 9 | Phòng / tag phòng / ký hiệu triển khai ở đâu? | **TẤT CẢ ở file tổng**: xref chỉ có tường / cửa / cột / trục. Phòng, tag phòng, nét đứt bao phòng, hướng nhìn, bộ triển khai, mặt cắt, khung tên ở file tổng; phòng dò từ tường TRONG xref |
| 10 | Giữ bản gốc xref? | **Tự sao lưu trước khi ghi lần đầu**, vào **thư mục cá nhân trên máy** (không cạnh file xref): `Documents\TPArch\Ban goc xref\<tên file>_<ngày giờ>.dwg` |
| 12 | (hỏi khi thử file thật 30/11) Tường hình đặc biệt — mặt tiền mặt trong thẳng, mặt ngoài XIÊN (dày ~20 → ~350)? | **Tường vùng tự do**: loại tường mới, hình = ĐÚNG đường bao nét gốc (polyline kín + hatch vật liệu tool), có dữ liệu tường (vật liệu, cao, tầng) + mini panel; mặt cắt cắt đúng bề dày tại chỗ cắt, khối lượng theo diện tích thật; tường khác nối vào bình thường |
| 13 | (01/12) Nét thấy của đối tác (bệ cửa sổ, lan can, bậc…) chuẩn hóa thành gì? | **Polyline chuẩn**: nét nối liền thành polyline, layer Nét thấy theo ⚙ Tiêu chuẩn (A_Seen), đầu nét hở / lệch nhỏ bắt dính vào mặt tường đã chuẩn hóa, đóng vân tay; bấm vào có mini panel đổi loại nét (thấy / khuất / mảnh); đối tác vẫn sửa như nét thường |
| 14 | (01/12) Chọn nét thấy thế nào? | **Pick mẫu + pick thêm** (như bước Tường): bấm một nét mẫu → mọi nét cùng layer (nhiều layer được); P = quét / bấm thêm từng nét ở layer khác; hình tạm cam → Enter vẽ; lần sau nhớ layer |
| 11 | Đối tác gửi bản mới (lại nét rời)? | **Nhớ cách đã chọn, chuẩn hóa lại 1 chạm**: file tổng nhớ layer từng loại, block cửa → kiểu + loại / cao / bậu, xref ↔ tầng; chỉ hỏi cái MỚI (layer lạ, block cửa mới, bề dày mới); mã cửa giữ; trục khác lưới chung → hỏi như câu 8; bộ triển khai ở file tổng cập nhật theo |

## AI đề xuất (theo các câu trên + quy chuẩn — người dùng duyệt cùng spec)

- **Nút + lệnh**: một nút "Chuẩn hóa xref" (tab Triển khai, cạnh Triển khai phòng) + lệnh `TPA_XREF_NORMALIZE`. Trong tab xref: mini panel **Chuẩn hóa** cố định có 4 hàng Tường /
  Cửa / Cột / Trục (mỗi hàng: nút pick mẫu, danh sách layer / block đã chọn, số tìm được, nút bỏ) + **Xong** (một nút chính) + Hủy. Làm loại nào trước cũng được, bỏ qua loại nào
  cũng được, làm lại một loại được. Mỗi lần Enter = một bước UNDO.
- **Dò TƯỜNG**: dùng lại bộ dò cặp nét song song của Nền đối tác (Core `PartnerRooms`, khe cửa `OpeningGaps` / `AutoGaps`) nhưng cho CẢ mặt bằng (không theo phòng). Đoạn thẳng →
  tường tool theo tim, bề dày = khoảng cách hai nét (giữ số lẻ); góc L / T / X nối bằng bộ trim giao đã có (`WallJoiner`); cung → tường cong (G5a); hình đặc biệt không thành cặp
  rõ → vùng tường kín bám đúng nét (tường nét rời / vùng gộp, ADR-0021). Kiểm cuối: mọi tường kín, có hatch theo vật liệu của kiểu; chỗ không hiểu → hình tạm đỏ + báo, nét gốc
  ở đó GIỮ (câu 2).
- **CỬA**: block cửa (kể cả block động lồng, mọi tỷ lệ / lật) → khe trên tường → lỗ mở tool đúng vị trí, bề rộng, bản lề, hướng mở theo cung (`DoorSamples.PlanFrame` đã có); mẫu
  mặt bằng = nét block (như "Mẫu mặt bằng" đã làm). Sổ mã cửa của dự án = bộ kiểu cửa của FILE TỔNG (NOD `TPA_DOORTYPES`): mở tab → chép sang xref; Xong → kiểu mới chép ngược
  về file tổng. Khóa "cùng kiểu" = mẫu block + loại + rộng + cao (+ bậu cửa sổ).
- **CỘT**: hình kín trên layer cột → cột tool (module Cấu kiện): chữ nhật → cột b × h đúng góc xoay; hình khác → cột theo đường bao; vật liệu BTCT, cao theo tầng.
- **TRỤC**: nét trục (line / polyline, kể cả nét đứt) + chữ trong bóng gần đầu trục → `GridCurves.Import` / `Merge` (G2a, G8) → lưới chung; vẽ lưới tool (trục Polyline +
  bóng, ADR-0020 / 0024) trong xref.
- **Nhớ**: file tổng lưu (NOD `TPA_XREF_NORMALIZE`, theo đường dẫn xref): tầng, layer từng loại, block cửa → kiểu + loại / cao / bậu, layer cột / trục, lần chuẩn hóa cuối.
- **An toàn**: đơn vị xref phải là mm (khác → báo, không làm); file xref chỉ đọc / đang có người mở (.dwl) → báo; sao lưu trước lần ghi đầu (câu 10); Hủy trong tab = đóng không lưu.
- **Triển khai trên file tổng** (câu 9 + lời người dùng "bấm triển khai → chọn vùng trích đoạn là ra"): bộ đọc mô hình của triển khai phòng đọc thêm tường / cửa / cột / lưới
  TRONG xref đã chuẩn hóa (toạ độ qua biến đổi bản chèn xref — điểm đặt, xoay, tỷ lệ); mặt bằng phòng = bản chèn xref cắt theo vùng (như block nhóm B4 — xref đổi thì hình đổi);
  phòng + tag phòng + mọi ký hiệu ở file tổng. Sửa cấu kiện từ bản triển khai (mini panel, mục 32) → mở lại tab xref (vì dữ liệu nằm trong xref).

## Ghi chú X2 — Core dò tường (30/11, thử trên file thật của người dùng)

File mẫu: `Test chuan xrefABC_MB_T1_XREF.dwg` (xref) + `ABC_HOUSE.dwg` (file tổng, gắn xref tại gốc, đường dẫn tương đối). Xref: tường = 36 LINE + 27 polyline rời trên
`DPG_A_TƯỜNG`, hatch tường ANSI31 trên `ERAS-HATCH` (bao đúng hình tường, kể cả tường vát), cửa = block động (`D1_plan`, `D2b_acd`, `2C ACTION`, `Vach kinh_sec`) trên 2 layer cửa,
cột = 10 polyline kín trong block `CL-C.T4`, trục = polyline layer `…A.GRID` + bóng `DPG_KI HIEU TRUC` (thuộc tính tên). INSUNITS = mm.

- Core `Walls/WallTrace`: nét mặt tường (gộp nét trùng) → cặp nét song song gần nhất mỗi phía (cả hai phía — nét lệch vài mm có thể chuẩn hóa ngược chiều), cách 50–450 → dải
  tường (tim giữa, bề dày = khoảng cách, GIỮ số lẻ — tường sau lệch 2,8 mm ra 201); gộp dải cùng tim + dày; bỏ dải "bè" chồng lên dải khác (hình chữ nhật nhỏ sinh hai dải);
  nối qua khe có điểm block cửa; kéo đầu dải tới tim dải kia ở góc L / T / chữ thập. **Vùng hatch tường** (người dùng pick layer hatch tường cùng lúc với layer nét — câu 4) lọc dải
  không phải tường (khoảng rỗng hộp kỹ thuật cách 300 / 400) và cho ra **vùng tự do** = hatch trừ các dải (giữ lỗ của vùng gộp) — tường mặt tiền vát (câu 12). Test
  `WallTraceTests` (9, có dữ liệu thật). Nét không thuộc tường nào (vd. nét gãy zigzag) báo, GIỮ.
- Còn: Cad (pick layer nhiều lần, đọc nét + hatch + block cửa, hình tạm, vẽ tường tool + tường vùng tự do, xóa nét gốc đã nhận); loại tường vùng tự do trong mô hình / mặt cắt / khối lượng.

## Ghi chú X1 + X2 AutoCAD (01/12 — AI thử AutoCAD 2021 trọn vòng trên bản chép ABC_HOUSE + ABC_MB_T1_XREF)

- Tab Triển khai › nhóm **Mặt bằng xref**: Chuẩn hóa xref | Tường · Xong · Hủy. Lệnh (Project): `TPA_XREF_NORMALIZE` (Session): bấm xref (block xref, không phải block thường) →
  đường dẫn thật (tương đối tính từ file tổng — Core `XrefNormalize.Resolve`) → file đang bị AutoCAD khác giữ → báo, không ghi → tầng (nhớ theo tên block xref trong NOD
  `TPA_XREF_NORMALIZE` của file tổng; chưa có → danh sách tầng, Enter = tầng đang vẽ) → sao lưu lần đầu `Documents\TPArch\Ban goc xref\<tên>_<ngày giờ>.dwg` → mở xref thành tab,
  chép `XrefNormalize.CopiedKeys` (⚙, khung công trình, bộ kiểu) từ file tổng → đặt tầng đang vẽ. `TPA_XREF_DONE`: đọc `ReturnedKeys` (kiểu tường / cửa / cột) trong tab →
  `CloseAndSave` (giữ tên) → về file tổng, ghi kiểu + ngày chuẩn hóa → `ReloadXrefs`. `TPA_XREF_CANCEL`: đóng không lưu.
- `TPA_XREF_WALLS` (module Tường, chạy được ở bản vẽ bất kỳ): bấm nét / hatch tường mẫu (nhiều layer, X = xóa layer đã hút — trước 07/12 là L, đổi vì AutoCAD hiểu L là "Last", Enter = dùng layer đã nhớ trên máy `xref.walls.*`) → đọc
  Model (đường, cạnh polyline thẳng; vòng hatch; điểm chèn mọi block = điểm cửa) → `WallTrace` → hình tạm cam (vùng tự do màu đỏ) → [V Vẽ / H Hủy] → tường tim, kiểu
  `WallTypeRules.ForThickness` (kiểu có bề dày tổng đúng, ưu tiên không trát; chưa có → kiểu `T<dày>` KHÔNG trát), tự nối góc; xóa nét gốc nằm trọn trong tường mới
  (`WallTrace.Covered`), xóa hatch tường trừ hatch sinh ra vùng tự do (`WallTraceResult.RegionAreas`). Cạnh polyline có cung: chưa nhận, giữ.
- AI thử trên bản chép: mở tab đúng, sao lưu, tầng hỏi đúng (2 tầng mặc định); 31 tường, 4 kiểu mới, xóa 67 nét / hatch gốc, giữ 8 (mặt tiền vát + nét lạ); Xong → file xref lưu,
  file tổng tải lại xref thấy tường chuẩn. CHƯA làm: tường vùng tự do (mặt tiền vát còn nét gốc), **tường vẫn chạy QUA chỗ cửa** cho tới X3 (cửa khoét ô), mini panel riêng
  cho phiên chuẩn hóa (đang dùng nhóm nút trên tab Triển khai), nhớ layer theo file tổng (đang nhớ trên máy).

## Ghi chú X3 — cửa (01/12, AI thử AutoCAD 2021 trên bản chép file mẫu, cả trong tab xref → Xong)

- Nút **Cửa** (nhóm Mặt bằng xref, cạnh Tường) → `TPA_XREF_DOORS` (module Tường, chạy được ở bản vẽ bất kỳ đã có tường tool): bấm từng block cửa mẫu — block động lấy tên
  block gốc; bấm trúng tường tool / nét đè (cửa sổ nằm trọn trong tường) → tool lấy block đối tác nhỏ nhất bao chỗ bấm. Mẫu MỚI hỏi một lần
  `[D Cửa đi / S Cửa sổ / L Ô trống / B Bỏ qua]` (đoán theo tên block / layer) → Cao ô cửa → Cao bậu (cửa sổ); bấm lại mẫu đã chọn = hỏi lại (sửa chọn nhầm — đổi loại /
  cỡ thì mẫu đó cấp kiểu MỚI, mã mới, mã cũ không đổi nghĩa). Enter khi chưa bấm gì = mọi mẫu đã nhớ (câu 11).
- Dò (Core `Project/XrefDoors`, test `XrefDoorsTests`): mọi bản chèn cùng block ở Model → tường tool có NHIỀU điểm nét cửa nằm trong bề dày nhất (nới 15 mm) → ô cửa = khoảng
  nét trong tường chiếu lên tường (kẹp trong tường, `DoorSamples.RoundWidth`: lệch ≤ 2 mm so với bội 10 → tròn 10, còn lại giữ 1 mm), bản lề / phía mở theo cung cánh lớn
  nhất (`DoorSamples.PlanFrame`), cửa sổ không cung → gốc đầu ô. Block nằm trong KHE giữa hai tường thẳng hàng (bước Tường không nối qua — vd. điểm chèn block 2C ACTION
  cách hình cửa ~2 m) → `XrefDoors.BridgeGap`: cùng kiểu / dày / tầng / tim, khe 200–3500 có nét cửa → kéo đầu tường + `WallMerge.Merge` (giữ cửa đã có), rồi đặt.
  Ô trùng cửa đã có → bỏ qua (chạy lại lệnh không đặt chồng). Hình tạm cam = ô cửa, đỏ = block không nằm trên tường (giữ, báo) → `[V Vẽ / H Hủy]`.
- Kiểu cửa (câu 6): sổ mẫu `XrefNormalizeSettings.Doors` (block → loại / cao / bậu + bề rộng → id kiểu) trong NOD `TPA_XREF_NORMALIZE`; cùng block + cùng bề rộng = cùng kiểu
  (cùng mã); mới → `XrefDoors.TypeFor`: mã = số LỚN NHẤT cùng tiền tố trong bộ kiểu + 1 (D cửa đi, S cửa sổ, L ô trống — không bao giờ trùng mã kiểu khác, kể cả mã đã
  xóa), ký hiệu theo số cung (1 = 1 cánh, ≥ 2 = 2 cánh, 0 = trượt), **mẫu mặt bằng = chính hình block** (`DoorSamples.FromPlanFrame` — khung = ô cửa đã dò, không cần bấm
  bản lề; ô trống không mẫu). Block gốc đã thành cửa → XÓA (câu 2).
- File tổng ↔ tab: Chuẩn hóa xref chép sổ mẫu cửa (chỉ phần cửa) sang tab; Xong chép sổ mẫu + bộ kiểu cửa về file tổng → xref tầng khác dùng đúng mã cũ.
- AI thử (ABC_MB_T1_XREF bản chép, sau bước Tường): 3 mẫu (D1_plan cửa đi, Vach kinh_sec cửa sổ, 2C ACTION) → 6 cửa (D3, D4, D5, S2), nối 1 khe tường (2C ACTION), 1
  vách kính nằm ngoài tường giữ lại; hình cửa trên mặt bằng = hình block đối tác, tường khoét đúng ô; chạy lại lệnh → không đặt chồng. Trong tab: Xong → file tổng có sổ mẫu
  (D1_plan 800 / 900, Vach kinh_sec 900, 2C ACTION 1900) + kiểu D3–D5, S2.
- CHƯA làm: cửa trên tường vùng tự do, mặt đứng / mặt cắt cửa (chọn mẫu sau bằng mini panel cửa như cửa tool), block cửa nằm trong block khác (chỉ đọc bản chèn ở Model),
  cửa sổ vẽ bằng nét rời không có block (vd. 3 nét đỏ giữa hai tường ở góc phải — không có block để nhận).

## Lượt sửa 01/12 — theo ảnh thử của người dùng (tường lạ, cửa sót, hatch cũ còn, bỏ nét tim)

Người dùng gửi 5 ảnh: "kiểm tra các lỗi tường khi chuẩn hóa, tường biên dạng lạ chưa chuẩn hóa được, có cửa chưa chuẩn hóa được, hatch tường cũ vẫn chưa dọn sạch" + "Từ giờ
xóa nét tim tường ra khỏi tool, tim tường chỉ hiện nét mảnh cam đứt khi chọn tường". AI dựng lại đúng lỗi trên bản chép + mô phỏng cả đường Core (dò → nối góc → vùng gộp, vẽ PNG
so hatch đối tác) rồi sửa GỐC:

- **Tường vùng tự do** (câu 12, Core `Walls/WallFree`, test `WallFreeTests`): `Wall.Outline` (đường bao kín, thêm trường có mặc định — không tăng version) là hình thật;
  `Path` = trục dài theo khung bao nhỏ nhất, `Thickness` = diện tích ÷ dài; không nối góc, không trát. Vẽ = vùng hatch đúng đường bao, gộp vùng với tường thường cùng vật
  liệu (đỉnh vùng tự do kéo về đúng cạnh dải tường ≤ 1,5 mm — `WallTrace.SnapToStrips`, nên mặt tiền + vách chạm vào thành một vùng liền). Mặt cắt: một khối đáy = đường bao
  (cắt đúng bề dày tại chỗ cắt); khối lượng theo diện tích thật (đổi kiểu trên mini panel không làm sai). Dời / xoay / lật / chép / ARRAY: đường bao đi cùng
  (`WallTransform`, `TempDimRules.Translate`). Lệnh sửa theo đường vẽ (tách, bo, vát, cắt, kéo, offset, gộp, sửa đỉnh tim, kéo cạnh vùng) → báo
  `WallFree.NotEditable`, không làm hỏng. Kiểu = kiểu không trát có sẵn gần bề dày trung bình nhất (`WallTypeRules.ForFree`, không tạo kiểu lẻ cho từng tường vát).
  Chưa đặt cửa lên tường vùng tự do (không là ứng viên đặt cửa).
- `TPA_XREF_WALLS` vẽ luôn tường vùng tự do (vùng ≥ 0,01 m², trước 0,05) → xóa HẾT hatch tường đối tác (trừ vùng không dựng được) và mọi nét gốc nằm trong HỢP các tường
  + vùng tự do (`WallTrace.Covered` mới — trước chỉ xét từng tường nên nét mặt ngoài liền cả dãy tường còn đè lên tường tool).
- Dò tường: hai nét hơi xiên (lệch 1 mm / 5 m) ra hai tường chồng nhau → gộp dải TRÙNG lệch bề dày ≤ 2,5 %; dải nửa trong nửa ngoài hatch (ghép nhầm mặt tường với nét gờ)
  → loại (cần ≥ 4 / 6 điểm thử trong hatch).
- Nối góc (`WallJoiner`, sửa cho MỌI tường của tool): tường ngắn hơn tổng bề dày (300 × 200) bị ghép góc ở đầu XA → mất một nhánh; vách chạm GIỮA tường cách đầu tường 250 bị
  ghép thành góc L → tường biên cụt 250; đầu tường đã chạy qua tim tường kia bị coi là chân chữ T. Giờ: chỉ nối đầu gần, góc L cần giao điểm hai tim cách mỗi đầu ≤ bề dày,
  chân chữ T không được vượt tim tường kia.
- Cửa: cửa sổ trong khe giữa tường 200 (dưới) và vách 100 lệch một phía (trên) → `XrefDoors.BridgeGap` kéo tường chứa cửa tới đầu vách (không gộp khác bề dày); nét khung /
  kính cửa sổ vẽ rời trên layer cửa nằm trong ô cửa vừa đặt → xóa (`XrefDoors.InsideOpening`).
- **Nét tim ẩn** (người dùng chốt 01/12, hỏi 1 câu → "Ẩn + bấm vùng"): nét tim (vật mang dữ liệu, ADR-0021) sang layer riêng `A_Wall_Center` (id `wall-center`), tạo lần
  đầu thì TẮT sẵn + chuyển mọi nét tim cũ của bản vẽ (trước dùng chung layer lưới trục A_Grid); người dùng / đối tác bật layer thì giữ. Bấm vào tường (vùng) → tim hiện nét đứt
  cam mảnh (`WallAxisGlow`, hình tạm) + mini panel. **Bấm tường rồi Delete → xóa đúng tường đó** (nét tim + cửa), vùng dựng lại; quét chọn nhiều thì như cũ (vùng vẽ lại +
  nhắc). Chép tường: CO1.
- AI thử AutoCAD 2021 (bản chép ABC_MB_T1_XREF): 29 tường + 3 tường vùng tự do (mặt tiền vát, hộp trong tường sau, gờ góc phải), xóa 74 nét / hatch gốc, còn 1 nét lạ (nét
  gãy cầu thang); 9 cửa (D3–D5, S2, S3 — gồm cửa sổ góc trên phải + 2 cửa sổ D2b_acd), xóa 3 nét khung cửa rời; layer tim tắt, 32 nét tim trên đó; bấm vùng tường + ERASE →
  "đã xóa tường", còn 31. Còn hở 2 mẩu 50 × 100 ở chỗ tường đối tác vẽ GÃY KHÚC (tường 200 lệch 100 ngay chỗ vách 100 chạm vào) — nối thẳng hai đoạn lệch tâm.

## Lượt sửa 2 — 01/12 (nắn nét đối tác, nét thấy)

Người dùng gửi 2 ảnh (mẩu răng mỏng ở cột trục 2/B; chỗ tường gãy khúc góc phải hở / có nét chia) + "nét tường / cửa / cột đối tác chưa giao nét hoặc bị hở, lệch, xê dịch
dưới 1 mm thì tool tự động tính toán làm tròn bắt nét lại … tool phải ưu tiên lấy nét tường tham chiếu làm gốc để chuẩn hóa nét tường, hatch chỉ được vẽ lại theo nét tường đã
chuẩn hóa, thêm chuẩn hóa nét thấy cho trường hợp bệ cửa sổ, hoặc các nét thấy do người dùng pick". Gốc (đo trên dữ liệu file mẫu): mặt trong tường sau xiên 2,8 mm / 6,6 m →
tường dày 201,388 lệch 1,388 với đoạn bên → răng 1,4 × 50; hai mặt tường dưới chỗ gãy khúc lệch 0,08–0,2 mm → dày 199,838, tim xiên; bộ nối góc nối thẳng hai đoạn 200
lệch tim 100 → hở hai mẩu 50 × 100 + nét chia.

- **Nắn nét** (Core `Walls/LineSnap`, chạy TRƯỚC khi dò): (1) nét gần song song một hướng chính (lệch ≤ 0,06°, đầu nét lệch ≤ 5 mm) → nắn đúng hướng (trục X / Y nếu nhóm
  có nét thẳng trục), xoay quanh đầu đang nối với nét khác, hai đầu như nhau thì đầu cách một nét thẳng song song đúng số tròn 5 mm (nét tham chiếu làm gốc); (2) nét cùng hướng
  gần nhau, lệch ngang ≤ **2 mm** → về đường có nhiều nét thẳng nhất; (3) đầu nét hở / thừa ≤ 2 mm → bắt giao điểm (góc, chữ T), thẳng hàng hở → nối liền. Dung sai 2 mm (người
  dùng nói "dưới 1 mm", file thật có chỗ lệch 1,4–1,7 mm). Bề dày lệch số tròn 5 mm ≤ 1 mm → làm tròn (199,838 → 200); số lẻ cố ý (113,5) giữ (câu 5). Hatch đối tác đổi
  đỉnh theo nét đã nắn (`LineSnapResult.Map`) — hatch chỉ là "ô nào là tường". Nét gốc xét "đã chuẩn hóa → xóa" trên nét ĐÃ NẮN.
- **Tường vùng tự do theo NÉT** (Core `Geometry/LineFaces`): chia mặt phẳng bằng nét đã nắn → ô kín nằm trong hatch tường (≥ 60 %) mà không thuộc dải tường dày đều → gộp ô
  theo cạnh chung → đường bao. Phần hatch nét không khép kín → dựng theo hatch như trước.
- Dò tường: nét mặt chạy QUA chỗ giao và dừng đúng ở mặt xa tường kia (vách chạm tường gãy khúc) → dải kéo tới tim tường đó; đầu dải có tường cùng hướng nối tiếp (tường
  200 → 100 phẳng mặt ngoài) → không kéo sang tường vuông góc. Bộ nối góc (mọi tường của tool): nối thẳng chỉ khi thẳng hàng hoặc phẳng một mặt; góc L xét theo cặp đầu
  GẦN NHẤT trên toàn bản vẽ (không theo thứ tự tường).
- **Nét thấy** (câu 13–14): nút **Nét thấy** (nhóm Mặt bằng xref, cạnh Tường / Cửa) → `TPA_XREF_SEEN` (module Tường): bấm nét mẫu (nhiều layer, L làm lại), P quét / bấm
  thêm nét layer khác, Enter → Core `SeenLineRules` (nắn như nét tường, đầu nét sát mặt tường / mặt lớp trát ≤ 2 mm bắt lên mặt đó, nối đoạn liền thành polyline, đỉnh 3 nhánh
  = điểm cắt) → hình tạm cam → [V Vẽ / H Hủy] → polyline trên layer Nét thấy (⚙, A_Seen), thẻ XData `TPA_NET_THAY` + vân tay `seenline`, xóa nét gốc; nét cung giữ hình,
  chỉ chuyển layer. Layer mẫu nhớ trên máy (`xref.seen.layers`). Bấm chọn nét thấy → mini panel **Loại nét** (Nét thấy / Nét khuất / Nét mảnh — layer theo ⚙) → `TPA_SEEN_EDIT`.
- AI thử AutoCAD 2021 (bản chép ABC_MB_T1_XREF): 28 tường + 2 tường vùng tự do, nắn 121 nét, xóa 74 nét / hatch gốc, giữ 1 (nét gãy cầu thang); hatch đối tác phủ kín 100 %
  (test Core — trước hở ~2,5 m²); chỗ gãy khúc liền, không mẩu hở / nét chia; mọi tường dày 100 / 150 / 200; nét thấy: 13 polyline từ 14 nét gốc (bệ cửa sổ trục 1 chạm đúng
  mặt tường, lan can / bậc bên phải).

## Lượt sửa 3 — 02/12 (lưới 1 mm, tường hỏng sau bước Cửa, cửa sổ thiếu nét, tim luôn ẩn)

Người dùng gửi 4 ảnh: (1) chuẩn cửa xong thì tường chỗ gãy khúc lỗi (trước bước Cửa không lỗi); (2) chuẩn cửa sổ xong thiếu nét; (3) dim tạm 2599,9 → muốn 2600;
(4) dim cửa 382,2 → muốn 382 — "tool tự động điều chỉnh nét làm tròn về hàng đơn vị, không còn phần thập phân"; + "nét tim tường luôn ẩn, tool tự lưu ngầm, chỉ khi chọn tường
nào thì tường đó mới hiện" (bật layer lên vẫn không hiện).

- **Lưới 1 mm** (Core `Geometry/UnitGrid`): bản vẽ đối tác bị dời cả khối nên toạ độ có phần lẻ chung (…,24 theo X, …,749 theo Y) — gốc lưới = phần lẻ có tổng độ dài nét lớn nhất.
  Bước Tường: nét thẳng trục X / Y làm tròn về gốc + số nguyên mm (`LineSnap` bước 2b, dời ≤ 0,5 mm) → mặt tường, bề dày, khoảng cách, dim tạm ra số nguyên. Bước Cửa: hai
  mép ô cửa về cùng lưới (`XrefDoors.GridOrigin` từ mặt tường tool + `RoundToGrid`, bề rộng làm tròn 1 mm). Nét thấy làm tròn cùng lưới của tường. Bề dày lệch bội 5 ≤ 0,75 mm
  vẫn về bội 5; số lẻ nguyên mm (113) giữ, phần thập phân (113,4) không còn.
- **Tường hỏng sau bước Cửa** (ảnh 1): cửa 2C ACTION trong khe giữa tường dưới và đoạn tường gãy khúc — `XrefDoors.BridgeGap` lấy tường ĐẦU TIÊN duyệt tới (tường trên lệch
  tim 100, khe 2700) thay vì đoạn ngay sau khe (khe 1900) → kéo dài tường dưới chồng đoạn gãy khúc (hai nét tim chồng, vùng thủng). Giờ: lấy tường GẦN NHẤT bên kia khe, cùng
  khe thì ưu tiên tường cùng tim (gộp).
- **Cửa sổ thiếu nét** (ảnh 2): cửa sổ 100 ở nửa ngoài tường 200, đối tác kẻ nét mặt trong qua ô cửa — trước bị coi là nét khung cửa và xóa. Giờ: nét rời trong ô cửa nằm ĐÚNG
  một mặt tường (`XrefDoors.OnFace`, ≤ 2 mm) → giữ, thành nét thấy (layer Nét thấy, mini panel Loại nét); nét khung / kính giữa tường vẫn xóa.
- **Nét tim luôn ẩn** (ADR-0021 bổ sung 3): nét tim là đối tượng KHÔNG HIỂN THỊ (`Visible = false`) — bật layer `A_Wall_Center` cũng không hiện; bấm tường → tim nét đứt
  cam của đúng tường đó. Bản vẽ cũ: tầng nào dựng lại vùng thì nét tim tầng đó ẩn luôn.
- AI thử AutoCAD 2021 (bản chép ABC_MB_T1_XREF, Tường → Cửa): chỗ gãy khúc liền sau bước Cửa (gộp đúng đoạn sau khe, không nét tim chồng); 9 cửa, tâm cửa đúng lưới
  (…,24 / …,749 + số nguyên); 3 nét mặt tường qua ô cửa giữ thành nét thấy (gồm nét mặt trong cửa sổ góc phải); 29 / 29 nét tim ẩn, bật layer vẫn ẩn.

## Ghi chú X4 — cột + trục (02/12, AI thử AutoCAD 2021 trên bản chép file mẫu)

- Nhóm **Mặt bằng xref** thêm hàng nút **Cột · Trục** (dưới Tường · Cửa · Nét thấy).
- **Cột** → `TPA_XREF_COLUMNS` (module Cấu kiện): bấm nét cột mẫu — được bấm vào nét NẰM TRONG block (file mẫu để 10 cột + 10 hatch trong block `CL-C.T4`); nhiều layer,
  X xóa layer đã hút, Enter = layer đã nhớ (`xref.columns.layers`). Đọc polyline kín / hình tròn trên các layer đó ở Model và trong block đặt ở Model (toạ độ thật) → Core
  `Components/XrefColumns`: chữ nhật (4 góc vuông, bỏ đỉnh thẳng hàng) → cột b × h đúng góc (cạnh gần trục X làm "rộng"; lệch ≤ 0,06° coi như thẳng trục), tròn → cột tròn;
  cạnh 100–2000 mm; tiết diện số nguyên mm (lệch bội 5 ≤ 0,75 → bội 5); mặt cột đúng lưới 1 mm của tường (`XrefDoors.GridOrigin`). Hình khác → giữ nét gốc, báo. Kiểu cột:
  kiểu có sẵn cùng tiết diện (xoay 90° cũng nhận — cột xoay thêm 90°), chưa có → kiểu mới `C<b>x<h>` / `D<d>` chép hatch / bê tông của kiểu cùng dạng. Cột ở tầng đang
  vẽ, cao theo tầng; tường tự dừng ở mặt cột (như đặt cột thường). Xóa nét gốc đã thành cột + hatch nằm trong cột; block chỉ chứa cột / hatch cột → xóa cả block, còn thứ khác
  → giữ, báo. Chỗ đã có cột → bỏ (chạy lại không đặt chồng).
- **Trục** → `TPA_XREF_GRID` (module Công trình): bấm nét trục mẫu (→ layer) và bóng trục mẫu (block → tên trục = chữ thuộc tính trong bóng); L làm lại, Enter = đã nhớ
  (`xref.grid.layers` / `.bubbles`). Bản vẽ đã có lưới tool → báo, dùng bảng lưới. Nét trục thẳng trục về lưới 1 mm của tường (Core `Grids/XrefGrid.Snap` — trục 4 lệch
  3599,9 → 3600), gợi ý nhóm như "Nét CAD → trục" (`GridCurves.Import`), nhóm trục kéo tới trục lẻ (trục A xiên, B một mình — `XrefGrid.ReachLoneAxes`: mã trục lẻ trong
  `GridGroup.Crosses`; `GridLayout` nhận mã trục trong Crosses), tên theo bóng nằm trên đường kéo dài của trục gần đầu trục (`XrefGrid.ApplyNames`, tên trùng / thiếu → giữ
  tên tool tự đặt) → hình tạm cam → [V Vẽ / H Hủy] → lưới chung của bản vẽ + lưới tool đúng chỗ (`SaveSharedGrid`), xóa nét trục + bóng cũ.
- **Xong** trong tab xref: file tổng chưa có lưới thật (rỗng hoặc lưới mặc định 3 × 3) → lưới của xref thành lưới chung dự án (`XrefGrid.SharedAfter`, câu 8); giống hệt →
  giữ; khác → giữ lưới chung, báo (gộp hai lưới — X6).
- AI thử (Tường → Cột → Trục): 10 cột (2 kiểu mới), xóa 20 nét / hatch cột cũ, block `CL-C.T4` xóa; 7 trục đủ tên 1–5, A, B lấy từ bóng, trục A xiên đúng chỗ, bóng 1–5
  ngoài nhà; xóa 16 nét / bóng trục cũ. CHƯA: cột hình khác chữ nhật / tròn (giữ nét gốc), gộp lưới khi file tổng đã có lưới khác (X6), trục cung.

## Lượt sửa 4 — 02/12 (phạm vi chuẩn hóa + 5 ảnh thử X4)

Người dùng: "xử lí trường hợp file xref trước khi đồng bộ nếu có layer rác không thuộc mặt bằng … tool chỉ chuẩn hóa trong phạm vi người dùng quét qua, ngoài phạm vi sẽ bị
xóa". Hỏi 1 câu → chọn **nút riêng "Phạm vi"** (không bắt buộc, đứng trước Tường).

- **Phạm vi** → `TPA_XREF_SCOPE` (module Công trình): kéo khung hai góc quanh mặt bằng (D = khoanh đa giác, U lùi đỉnh, Enter khép; K về khung; nhớ cách lần trước
  `xref.scope.mode`) → đối tượng Model có khung bao nằm TRỌN ngoài vùng (Core `Project/XrefScope.Outside`) → hình tạm cam (khung phạm vi + khung bao vật sẽ xóa, tối đa 400) →
  [V Xóa / H Hủy], dòng nhắc kể số + layer nhiều nhất → xóa một lần (một bước UNDO; layer khóa vẫn xóa — bản gốc đã sao lưu, câu 10). Vắt qua ranh → giữ; đối tượng tool (dữ liệu /
  vân tay / XData TPA*) → giữ. Hàng nút: Phạm vi · Tường · Cửa / Nét thấy · Cột · Trục.
- Ảnh "tường lỗi do tool tạo" (hộp lồi dưới tường sau, cạnh hộp gen): đối tác có **hatch đặc màu đen che nét** cùng layer hatch tường, chồng ra ngoài tường 288 mm, không nét
  nào bao → trước thành tường vùng tự do. Sửa (`WallTrace.FreeRegions`): vùng dựng theo hatch phải có nét tường đối tác bao — phần biên không nằm trên cạnh dải tường / vùng đã dựng
  thì ≥ 40 % nằm trên nét mặt tường (≤ 2 mm) (`LinedBoundary`).
- Ảnh "gốc / lỗi do tool" (gờ chữ L cạnh cột góc phải): hốc 100 × 100 giữa gờ và cột bị lấp. Gốc: ô nét chỉ khép nhờ nét CỘT (nằm trong block, không phải nét tường) → ô "gờ + hốc
  + đỉnh cột" 63 % có hatch bị nhận cả. Sửa: ô nét nhận làm vùng tự do khi ≥ **90 %** có hatch (trước 60 %); ô nửa vời → dựng theo đúng hình hatch. Vùng có lỗ → cắt thẳng qua giữa
  lỗ thành các mảnh không lỗ (`WallTrace.SplitHoles`) — vùng gộp ghép lại, lỗ vẫn trống (trước chỉ lấy biên ngoài).
- Ảnh "nét tường không hợp khối" (vách 100 + gờ, chân vách) và "trước / sau khi dời cửa": ô nét của vách 100 hở đáy thông vào ô mặt tiền → vùng tự do mặt tiền ôm luôn đoạn dưới
  vách, CHỒNG lên tường thường → vách không hợp khối, dời cửa trên vách còn hatch vùng tự do đè cửa. Sửa (`LineRegions`): trừ các dải tường dày đều khỏi vùng dựng theo nét. AI thử:
  vách liền một khối với gờ + mặt tiền; MOVE cửa 250 + đồng bộ → ô cửa đi theo, không còn hatch đè.
- Đỉnh vùng tự do có cạnh thẳng trục → đúng lưới 1 mm (`OnGrid`, đỉnh 108299,91 lẻ do hatch lệch 0,16 mm).
- Ảnh "cửa không đổi" (cửa sổ S2 bấm Phía mở / Giữa / Phía kia không đổi): mẫu mặt bằng lấy từ block đối tác tính cả khoảng trống mặt tường → khung vào bề sâu mẫu (sâu = dày
  tường, không còn chỗ dời). Sửa (`DoorSamples.FromPlanFrame(…, out placement)`): mẫu nằm trọn trong tường mà cách mặt tường → dời sát mặt, bề sâu = thân mẫu, vị trí = gần nhất
  (sát phía mở / giữa / phía kia) ghi vào kiểu (`XrefDoors.TypeFor(…, placement)`) — hình y như block gốc, nút dời được. Cửa sổ đã chuẩn hóa trước bản này: chạy lại trên file gốc.

## Lượt sửa 5 — 02/12 (7 ảnh thử trên file mặt bằng có tường xiên)

Người dùng: "Xem và sửa hoàn toàn hết các lỗi chuẩn hóa trên ảnh" (file đối tác mới: mặt bằng tầng 3, mặt tiền xiên có cửa sổ). Tìm gốc bằng dữ liệu nét / hatch thật
(test `WallTraceSlantTests.Real_Partner_Plan_With_A_Slanted_Facade…`, dữ liệu `tests/…/Walls/Data/partner-slanted-plan.txt`):

- Ảnh 1–2 / 3–4 (góc hở dưới tường + cửa lệch ra ngoài tường): (a) tường 200 phía trên đổi thành 100 phía dưới (phẳng mặt ngoài) ĐÚNG chỗ tường ngang chạm vào → hai tường dọc
  nối nhau ở giữa, tường ngang dừng ở mặt tường 200 → hở góc 100 × 25. Sửa (`WallTrace.ThroughJunction`): bên kia tường ngang có tường cùng hướng bắt đầu đúng ở mặt xa → tường
  DÀY kéo qua chỗ giao tới đầu tường mỏng, tường mỏng đứng yên, tường ngang đâm vào tường dày. (b) Cửa đối tác có khuôn sát mặt KIA, bản lề giữa bề dày tường → khung đặt mẫu
  chọn khe "gần tâm cung" bị hòa → nhầm mặt tường, cả cửa lệch một bề dày. Sửa (`DoorSamples.OpenFace`): mặt phía mở = khe nằm xa nhất về phía cung. (c) Cùng block + cùng rộng mà
  bề sâu mẫu khác (khuôn sát mặt kia tường 200 / khuôn đầy tường 100) → kiểu cửa riêng (`XrefDoors.TypeFor` so bề sâu ±5 mm) — trước chung kiểu, cửa sau lấy mẫu cửa trước.
- Ảnh 5–6 (tường xiên bị cắt ngang): vách 100 chạm mặt trong tường xiên 3,8° — sai số chỗ giao tính như vuông góc → hụt 2–7 mm, hai đoạn tường xiên không nối, khe thành vùng tự
  do chéo qua tường. Sửa (`WallTrace.ExtendToJunctions`, `Slant`): tầm với / độ nới theo góc giao ((T/2 + T'/2·cos)/sin) + 10 % bề dày cho mặt xiên vẽ côn.
- Ảnh 7 (3 cửa sổ trên tường xiên không chuẩn hóa): đối tác vẽ tường xiên TỪNG ĐOẠN, hai mặt mỗi đoạn lệch nhau 0,3–0,6° (dày 190 → 200 dọc đoạn), các đoạn lệch hướng nhau
  ~0,3° → (a) đoạn có hai mặt không song song thành vùng tự do (cửa sổ không đặt được trên vùng tự do). Sửa (`WallTrace.Skewed`): hai mặt lệch ≤ ~0,7° (sin 0,012) và chênh dày ≤
  12 mm dọc đoạn chung → MỘT tường thẳng theo phân giác, dày đo ở giữa. (b) Khe cửa sổ giữa hai đoạn lệch hướng không nối (bước Cửa đòi thẳng hàng tuyệt đối). Sửa
  (`XrefDoors.BridgeGap`): cho lệch hướng ≤ ~1,1°, khe phải TRỐNG (không tường nào khác nằm trong khe — trước có lúc kéo tường qua cả mấy đoạn tới tường thẳng hàng cách 3,4 m);
  không có tường bên kia mà đầu kia cửa chạm vùng tự do → kéo tường tới hết cửa. Ô cửa không vừa một đoạn tường (vượt nách) → giữ block, báo đỏ, không làm hỏng cả lệnh
  (`XrefDoors.FitsSegment`); ô rộng làm tròn nhô quá đầu tường → dịch vào trong. (c) Block cửa sổ lệch hướng tường tool 0,5° (tường xiên vẽ côn) → khung nhô 8 mm khỏi
  mặt tường. Sửa (`DoorSamples.Skew`): nét thẳng dài nhất của block lệch ô cửa ≤ 2° → xoay hình về đúng hướng tường; cửa sổ còn nhô ≤ 3 mm → đặt sát mặt tường.
- AI thử AutoCAD 2021 trên bản chép file gốc: Tường 68 + 3 vùng tự do, Cửa đặt đủ 21 / 21 block (trước 17, có 4 cửa sổ xiên bỏ sót), góc tường kín, tường xiên liền một dải qua chỗ
  vách cửa D4 chạm. Cửa đã chuẩn hóa trước bản này: chạy lại trên file gốc (sổ mẫu cũ giữ mẫu lệch).

## Ghi chú X5 — triển khai trên file tổng đọc xuyên xref (02/12, người dùng: "làm tiếp kế hoạch")

Theo đúng "AI đề xuất" mục Triển khai trên file tổng (đã duyệt cùng spec) — không hỏi thêm. Đi qua ĐƯỜNG CŨ của triển khai phòng, chỉ thêm phần đọc xref:

- **Đọc cấu kiện trong xref** (Cad `Interop/XrefModels`, Core `XrefModelRules`): mọi bản chèn xref đã tải ở Model của file tổng → mở database xref CHỈ ĐỌC, lấy tường (nét tim + block
  cũ + block nhóm), cột / dầm / sàn → đổi toạ độ theo bản chèn (điểm đặt, xoay, lật; tỷ lệ phải = 1 — khác thì bỏ qua), tầng = tầng đã nhớ của xref (NOD `TPA_XREF_NORMALIZE`,
  câu 7; chưa nhớ → giữ tầng ghi trong xref). Cùng một xref chèn hai lần → mã cấu kiện bản sau thêm hậu tố. **Đếm bản chèn theo FILE, không theo tên block** (10/12 — ảnh mẫu cửa D3
  vẽ lệch chỗ: file tổng có `MB_KT_T1_v2` và `KIMTON_T1_MB` cùng trỏ `KIMTON_T1_MB.dwg` → hai cửa D3 cùng mã, tool lấy nhầm cửa của bản chèn kia): mọi bản chèn cùng một file
  có mã riêng; sửa cửa xref chờ ghi (mẫu, kiểu…) ghi dưới tên block nào cũng áp cho mọi block cùng file (Core `XrefModelRules.FileKey` / `DoorEdits`). **Xref đã gỡ khỏi file tổng** (10/12 — ảnh "xref không còn tồn tại trong file cad nhưng tool vẫn báo"): sửa chờ ghi dưới tên block đã gỡ cùng file với một block còn → vẫn hiện, Cập nhật xref chuyển sang block đó rồi ghi; không còn block nào của file đó → không đếm (nút không sáng), không ghi, không báo — dữ liệu giữ lại, gắn lại xref thì sửa về (`XrefModelRules.AdoptOrphanEdits` / `Pending`). Đọc một lần mỗi giao dịch. Mọi bộ đọc mô hình dùng chung:
  dò phòng (Đặt phòng / Triển khai phòng bấm điểm), triển khai phòng (tường quanh phòng, ô cửa, khối cắt), mặt cắt / mặt đứng công trình, mô hình 3D.
- **Mặt bằng phòng = bản chèn xref cắt theo đường bao** (nhóm `XREF:<tên>`, như block nhóm B4 / nền đối tác): nét tường / cửa / cột của tool chỉ để xem trước, hình thật là
  xref (xref đổi → hình đổi). Đồ nội thất của FILE TỔNG vẫn chèn như phòng thường (không nằm trong xref — câu 9). Bản chèn xref được bọc trong block tool `<mã>_TK_XREF_<tên xref>`
  (gốc 0,0, bên trong là bản chèn xref đúng chỗ) rồi XCLIP như block nhóm. **Thay 02/12 lượt 2: chèn thẳng xref — mục "Mặt bằng trích đoạn là chính xref".** (Đính chính 02/12: lỗi InvalidInput lúc thử là do HAI ĐỈNH TRÙNG liền kề của đường bao — đã bỏ đỉnh trùng; chưa thử XCLIP thẳng lên bản chèn xref không bọc.)
- **Mặt cắt phòng** dựng từ dữ liệu tường / cửa / cột trong xref (vẽ nét như phòng thường): tường cắt có hatch, cửa, sàn, trần, dim, cos, ghi chú.
- **Dò phòng**: tường chuẩn hóa từ nét đối tác DỪNG ở mặt cột (cột còn là nét đối tác, hoặc cột tool X4) → (a) mặt cột tool trong xref là biên phòng; (b) khe ≤ 1200 giữa hai mặt
  tường THẲNG HÀNG quay đầu vào nhau, đoạn nối không cắt ngang mặt tường khác → tự khép (Core `RoomRules.CloseGaps`, như "khe tự khép" của nền đối tác — áp cho mọi lần dò
  phòng; cửa của tool nằm trong tường nên không ảnh hưởng). Phòng có biên là hộp kỹ thuật / cột đối tác CHƯA chuẩn hóa → vẫn báo "không thấy vùng kín" (chạy Chuẩn hóa → Cột,
  hoặc gõ C chọn polyline kín).
- **Bấm bản chèn xref trên hình triển khai** → chỗ trống: chọn như block thường; trúng cửa / tường / cột: mục "Sửa cửa xref từ hình triển khai" (02/12).
- Sửa kèm (gặp khi thử): đường bao cắt có hai đỉnh trùng liền kề (góc bo gặp góc lõm — phòng có hốc cột) → `SpatialFilter.Definition` báo InvalidInput, mặt bằng mất bản chèn
  (cả block nhóm B4) → bỏ đỉnh trùng trước khi cắt.
- AI thử AutoCAD 2021 (bản chép ABC_HOUSE + bản KIMTON đã chuẩn hóa tường / cửa / cột, gắn xref lệch (100000, 50000) xoay 30°): bấm vào phòng trong xref → dò được phòng, bộ
  P1 = mặt bằng (xref cắt theo đường bao, dim, tag) + 4 mặt cắt (tường cắt hatch, cửa, sàn, trần) + 1 mặt bằng kịch bản, 6 khung, 1:25; ⟳ (đồng bộ) giữ nguyên 251 đối tượng.
  CHƯA: phòng có biên là phần đối tác chưa chuẩn hóa (hộp kỹ thuật), mặt bằng phòng xoay theo bản chèn xref khi phòng nằm ngoài lưới của file tổng (như phòng tool ngoài lưới),
  mini panel cấu kiện trên hình triển khai mở tab xref.

## Mặt bằng trích đoạn là chính xref (02/12, lượt 2)

Người dùng: "Khi bấm vào triển khai phòng từ mặt bằng xref, mặt bằng trích đoạn phải chính là xref đó luôn." Thay cho block bọc `TK_XREF_` ở ghi chú X5:

- Bản chèn trên hình = bản chèn XREF thật (cùng định nghĩa với xref ở file tổng), đặt bằng phép dời / xoay / phóng của hình nhân phép chèn gốc, XCLIP theo đường bao. REFEDIT, XOPEN, XCLIP, layer xref dùng
  như xref thường. Không đổi thì lần vẽ lại giữ nguyên bản chèn (kể cả XCLIP người dùng sửa).
- Bản chèn này mang thẻ `TPA_REPR` → bộ đọc mô hình (`XrefModels`) bỏ qua, không thành tường / cột thứ hai. Bấm cửa / tường / cột trên nó: đổi ngược về toạ độ xref rồi dò như cũ.
- Bộ vẽ bằng bản cũ: ⟳ / sau lệnh kế tiếp tự chuyển sang bản chèn thẳng, block bọc hết dùng thì xóa.
- Biết trước: xref chèn HAI lần ở Model → bấm trên hình dò theo bản chèn đầu; xref lật (MIRROR) chưa thử.

## Xref chưa nhớ tầng (03/12, sửa lỗi)

Người dùng: file tổng mới, bấm Triển khai phòng thì tool chưa nhận xref; phải mở tab xref (hỏi tầng) rồi đóng mới nhận. Gốc: tầng của xref chỉ có sau khi mở tab (câu 7); trước đó tường xref mang
mã tầng của dự án TRONG xref, khác mã tầng file tổng → mọi bộ đọc lọc theo tầng bỏ qua. Nay xref chưa nhớ tầng → tầng tự suy (Core `XrefModelRules.LevelMap`): cùng mã → cùng tên tầng → cùng cao độ
(±1 mm) → file tổng chỉ một tầng thì tầng đó; không khớp → cấu kiện xref coi như mọi tầng. File tổng chưa lưu tầng nào, hoặc tường mang mã tầng không có trong dự án của xref (xref chuẩn hóa từ một file tổng khác — gặp ở file KIMTON_T3 03/12, lần sửa đầu chưa đủ) → cũng coi như mọi tầng. Chỉ đọc, không ghi nhớ — mở tab xref chọn tầng vẫn là cách đặt chắc chắn.

Lượt 3 (người dùng: bộ P1 trên KIMTON_T3 tự dựng tường bao 6420 × 2100 thay mặt bằng xref — "khắc phục triệt để"; thử trên nhánh chưa có bản sửa trên): chuỗi lỗi = tường xref bị lọc theo
tầng → `HasWallsAround` sai → lệnh hỏi dựng tường bao → tường tool đè lên xref. Sửa cả hai mắt xích: (1) tầng đã nhớ của xref chỉ dùng khi file tổng CÒN tầng đó (Core
`XrefModelRules.RememberedLevel` — file tổng chưa lưu tầng, tầng đã xóa / thay khi nhận bộ dữ liệu chung → tự suy như chưa nhớ); (2) phòng nằm trên xref có tường tool (bất kể tầng)
→ KHÔNG bao giờ hỏi / dựng tường tool (`ViewRenderer.OnXref`). Bộ đã lỡ dựng tường: người dùng xóa bộ + tường đó rồi triển khai lại (tool không tự xóa tường người dùng đã OK).

## Mặt bằng triển khai thiếu xref "InvalidInput" (04/12, sửa lỗi)

Người dùng (ảnh ABC_HOUSE, phòng P2 chữ L ~50 m²: mặt bằng phòng chỉ có nét bao, dòng lệnh "Chưa chèn được xref ABC_MB_T1_XREF vào mặt bằng triển khai (InvalidInput)" — "fix hoàn
toàn lỗi này"). Gốc (đọc tường xref bằng accoreconsole, dựng lại đường bao mọi phòng của xref trong test tạm): tường đo lệch vài phần nghìn mm → sau nới từng cạnh + nắn, đường bao còn
cạnh 0,0014 mm và đỉnh gần thẳng hàng; `Clip` chỉ bỏ đỉnh trùng ≤ 0,001 mm → `SpatialFilterDefinition` từ chối. Sửa: Core `DeployMarkupRules.Tidy` (bỏ đỉnh cách đỉnh trước / lệch đường
thẳng ≤ 1 mm) cuối `BoundaryOutline` — dùng chung nét đứt bao phòng + đường cắt mọi block nhóm / nền đối tác / xref; `Clip` coi đỉnh gần hơn 0,5 mm là trùng. Thử lại cả 47 vùng của xref ABC ×
tỷ lệ 1/20–1/100 × cách / bo 4–6 mm: không còn cạnh < 0,5 mm (trừ vùng 0,02 m² không phải phòng, `Clip` vẫn bỏ được).

Lượt 2 (người dùng thử, 04/12): "DIM LỖI" (dim xiên theo một tường lệch 1,13°), đường bao gãy khúc ngang + xiên, mặt cắt thấy nét cột nằm sau tường và nét cột đâm tới sàn trên.
Sửa: trục chính phòng (`RoomGeometry.AxisAngle`) = phương có TỔNG chiều dài cạnh lớn nhất (gom ±0,2°), không theo cạnh dài nhất; đường bao: bậc + tường xiên gộp thành một cạnh song
song tường (spec partner-base mục 11); mặt cắt theo quy luật hình chiếu: tường cùng tầng che cột / dầm phía sau (`SectionCutter.Build(occluders:)`), nét thấy dừng ở đáy trần (trần thạch
cao che), không trần → đáy sàn trên (room-deploy "Nét thấy").

## Sửa cửa xref từ hình triển khai (02/12)

Người dùng (kèm ảnh cửa trên mặt cắt phòng xref, bấm vào không ra gì): "tận dụng hết các chức năng triển khai phòng đã làm trước đó vào đối với mặt bằng chuẩn hóa". Hỏi 1 câu "sửa cửa ghi vào đâu" (file tổng
rồi ghi xref sau / ghi thẳng xref / chỉ mở tab) → **"Theo 1 nhưng thêm nút sáng nếu xref cần cập nhật, người dùng muốn cập nhật lúc nào thì click"**.

- **Bấm cửa** trên mặt cắt, mặt đứng, mặt bằng triển khai (bản chèn xref — tìm theo dữ liệu, kể cả phần cánh mở) hoặc trên xref gốc ở file tổng → **mini panel cửa nền đối tác dùng lại nguyên** (loại Cửa đi /
  Cửa sổ / Ô trống, cao, bậu, lanh tô, Đồng bộ | Riêng, 3 mẫu, thư viện, Trong tường) + nút **Sửa trong xref**. `TPA_DOOR_SAMPLE` gõ tay và BEDIT block cửa mẫu cũng nhận cửa xref.
- **Đồng bộ** = mọi cửa cùng kiểu ở MỌI xref của file tổng (+ cửa cùng kiểu vẽ thẳng ở file tổng) và kiểu trong bộ kiểu của file tổng. **Riêng** = chỉ cửa này (cửa rời kiểu, giữ mã); về Đồng bộ = về số của kiểu.
- **Nhớ ở file tổng** (`XrefNormalizeEntry.DoorEdits`, trường thêm, chỉ ghi trường đã đổi): bộ đọc xref áp khi đọc → mặt cắt / mặt đứng đổi ngay, một bước U. Cửa cao hơn tường… → báo, không đổi.
- **Nút Cập nhật xref** (tab Triển khai, sáng + số sửa khi có; `TPA_XREF_UPDATE`): lấy đường dẫn thật từ database xref đang được bản vẽ tổng nạp (`GetXrefDatabase().Filename`), rồi mở đúng DWG thành tab bản vẽ để chép bộ kiểu, vẽ lại đúng tường đổi, lưu / đóng và tải lại xref. Không ghép đường dẫn từ tên tương đối cũ trong bản vẽ tổng (có thể trỏ thư mục Temp), cũng không khóa ghi trực tiếp database xref đang nạp (AutoCAD có thể báo `eLockViolation`). File xref chưa nạp, đang mở ở tab / máy khác, hoặc không truy cập được → báo, sửa vẫn chờ. Sao lưu lần đầu như câu 10. Mở tab Chuẩn hóa / Sửa trong xref: sửa đang chờ vào tab trước; Xong → hết chờ, Hủy → vẫn chờ.
- **Tường, cột, dầm, sàn** (và rộng / vị trí cửa): thông báo "Sửa trong xref" / nút trên panel → `TPA_XREF_PICK` mở tab, zoom, chọn sẵn cấu kiện với mini panel gốc; Xong → về file tổng, bộ triển khai tự vẽ lại.
- **Hình không có đồ (trần, lát sàn)**: vẽ nét từ dữ liệu tường / cửa / cột như phòng tool vẽ (xref kéo theo đồ, chữ, dim của đối tác, không tắt riêng được); mặt bằng chính vẫn là xref cắt.
- Mẫu MẶT BẰNG đổi trên panel chỉ thấy trên mặt bằng sau khi Cập nhật xref (mặt bằng là xref).
- AI thử AutoCAD 2021 (02/12, bản chép KIMTON): bấm cửa mặt cắt + mặt bằng ra panel; đổi sang cửa sổ → vẽ lại 175 ms, nút sáng (1); Cập nhật xref → file xref đổi, hết chờ; Sửa trong xref (cửa, tường) → tab mở,
  chọn sẵn + panel + dim; Xong → về file tổng. Lỗi gặp khi thử: đóng tab lúc còn hình tạm (dim ảo) → AutoCAD thoát đột ngột → xóa hình tạm khi bản vẽ sắp hủy (`WallSelectionWatcher`).
  CHƯA thử: quét mẫu, thư viện, BEDIT block cửa xref, cột, bấm thẳng xref gốc, file nhiều xref, xref lật.
- **Đỉnh cửa + đổi tên mã (09/12)**: panel cửa có ô Đỉnh (= bậu + cao, gõ đỉnh → tính lại cao) và bấm mã cam trên đầu panel để đổi tên (spec partner-base "Đỉnh cửa + đổi tên
  mã"). Cửa xref: Đồng bộ = đổi `DoorType.Code` + sửa chờ `XrefDoorEdit.Code` của kiểu (mọi cửa cùng kiểu, mọi xref) — mã đã thuộc KIỂU khác → chặn, báo chọn Riêng
  (`XrefDoorEdits.CodeTaken`, hai kiểu trùng mã là lỗi của bộ kiểu cửa); Riêng = chỉ cửa này (`opening.Name`), trùng mã được. Ghi vào file xref khi bấm Cập nhật xref như mọi sửa khác.
- **Bấm trúng cửa theo NÉT ký hiệu (09/12, ảnh cửa sổ bục W303)**: trước chỉ xét dải trong tường + ô cánh mở của cửa đi → bấm phần mẫu mặt bằng nhô ra ngoài tường (cửa sổ bục)
  ở file tổng không ra panel (trong file xref thì được vì chọn thẳng block cửa). Nay `XrefDoorEdits.Hit`: dải trong tường → tường dưới con trỏ → nét ký hiệu cửa như tường vẽ
  (`WallGeometry.Compute` → `OpeningSymbol` Lines / Arcs, gồm mẫu mặt bằng; sai số = 1/200 khung nhìn, chỉ tính tường có cửa ở gần) → ô cánh mở cũ.

## Giới hạn báo trước

- Đồ đạc, chữ, dim, hatch trang trí của đối tác giữ nguyên trong xref (không chuẩn hóa).
- Sửa tường / cột, đổi rộng / vị trí cửa qua tab xref (dữ liệu nằm trong file xref — câu 1); cửa: loại, cao, bậu, lanh tô, mẫu 3 mặt sửa ngay trên hình triển khai (02/12).
- Xref lồng xref (xref bên trong xref) chưa làm.
- Hai người cùng chuẩn hóa một file xref cùng lúc: người thứ hai bị báo file đang mở.

## Chặng

| Chặng | Nội dung | Người dùng thử được |
| --- | --- | --- |
| X1 | Nút Chuẩn hóa → bấm xref → hỏi tầng → sao lưu bản gốc → mở tab xref, chép thiết lập dự án → mini panel Chuẩn hóa (khung) → Xong / Hủy (lưu, đóng, tải lại xref, chép kiểu về file tổng) | Mở / đóng tab, bản sao lưu, xref tải lại đúng chỗ |
| X2 | **Tường**: pick nhiều layer → dò cặp nét → hình tạm → tường tool kín (kiểu `T<dày>` tự tạo, hatch chuẩn, hình đặc biệt bám nét, số lẻ giữ) → xóa nét gốc đã nhận | Mặt bằng xref có tường chuẩn, bấm tường ra mini panel |
| X3 ✅ code | **Cửa**: pick block mẫu → kiểu cửa theo sổ mã file tổng (D1, D2… theo cỡ), hỏi loại / cao / bậu mỗi mẫu → lỗ mở trên tường + mẫu mặt bằng từ block | Cửa đúng chỗ / bản lề / mã, thống kê không trùng mã |
| X4 ✅ code | **Cột + trục**: cột tool từ hình kín; trục + bóng → lưới chung dự án + lưới tool trong xref | Cột có hatch, lưới đúng tên trục |
| X5 ✅ code | **Triển khai trên file tổng đọc xuyên xref**: dò phòng từ tường trong xref, mặt bằng phòng = xref cắt vùng, mặt cắt có tường / cửa / cột / dầm theo trục | Bấm triển khai → ra bộ bản vẽ (mặt bằng + mặt cắt) không mất tường |
| X5b ✅ code | **Mini panel cấu kiện xref trên hình triển khai + nút Cập nhật xref** (02/12) | Bấm cửa trên mặt cắt ra panel, sửa, bấm nút sáng |
| X6 | **Chuẩn hóa lại 1 chạm** bản mới của đối tác (nhớ cách chọn, chỉ hỏi cái mới); xref tầng thứ hai dùng chung mã cửa + lưới | Thay xref bằng bản mới → bấm một lần |

Rủi ro lớn nhất (làm thử TRƯỚC khi code nhiều): **X2 — dò tường kín từ nét rời** trên file mẫu thật của người dùng (cặp nét không song song, tường gặp cột, tường cong, đoạn hở
ở cửa), và **X5 — bộ triển khai đọc cấu kiện trong xref** (hiện chỉ đọc Model + block nhóm). Cần: một file mặt bằng xref mẫu + một file tổng mẫu của người dùng.
