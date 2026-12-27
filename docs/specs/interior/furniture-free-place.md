# Đặt đồ nội thất tự do, thư viện 3 mặt theo phòng, tự chỉnh — spec (12 câu, người dùng chốt 23/12)

Trạng thái: **Phần 1 (F 2071–2086), phần 2a đợt 1 (F 2087–2106) và đợt 2 (F 2125–2146) đã code 23/12, chưa thử AutoCAD**; 2b, 3, 4, 5 chưa code · Lệnh: nâng cấp `TPA_FURNITURE_PLACE` (nút "Đặt đồ", tab Vẽ), không thêm nút · Demo:
`docs/reference/dat-do-noi-that/demo-day-du.html` (**BẢN MỚI NHẤT của giao diện, lượt 4**), `demo-dat-do-noi-that.html` (cách hút, 3 mặt), `demo-thu-vien-phong.html` (danh sách món; bảng lớn trong đó đã BỎ) · Nền: `furniture.md` (R4b), mẫu theo cửa: `walls/door-free-place.md`, `door-folder-library.md`, `door-views.md`, `door-codes.md`.

## Lời người dùng (23/12)

"Dựa vào việc nâng cấp các tool trước, hãy lên kế hoach nâng cấp nút đặt đồ nội thất toàn diện, tự do, tham khảo nút cửa, vì đồ nội thất cũng có 3 thư viện mặt bằng, mặt đứng, mặt bên"

Lượt 2 (sau demo 1): "bổ sung thêm thư viện nhà vệ sinh, phần thư viện nên thiết kế khoa học dễ dàng chọn và xếp nôi thất cho các phòng"

Lượt 3: "Thiết kế thêm phần tự do custum bộ thư viện"

Lượt 4: "Thiết kế lại quy trình từ pick nút đặt thư viện, chọn đồ nội thất, đặt lên bảng vẽ,lấy mẫu đưa vào thư viện, sắp xếp thư viện... nhanh gọn nhất, hợp lí nhất, có chính có phụ, phần nào ít điều
chỉnh thì có nút mở ra, yêu cầu là các bảng thao tác không chiếm nhiều màn hình làm việc"

## Quy trình gọn (lượt 4 — thay mọi mô tả bảng lớn trước đó; demo chờ người dùng duyệt)

**MỘT mini panel rộng 304 px làm hết**: không bảng giữa màn hình, không cột bên, không menu chuột phải. Cùng bố cục lúc đặt và lúc bấm chọn món đã đặt; theo kiểu mini panel Chỉ trần đã duyệt.

| Việc | Thao tác |
| --- | --- |
| Đặt lại món vừa dùng | Bấm Đặt đồ (món đã trên con trỏ) → bấm chỗ đặt |
| Đặt món theo chủ đề | Bấm chủ đề (Bồn cầu, Lavabo…) = món đứng đầu lên con trỏ → bấm chỗ đặt; muốn mẫu khác: phím 1–5 hoặc bấm ô |
| Đổi mẫu món đã đặt | Bấm món trên bản vẽ (panel tự sang đúng chủ đề) → phím 1–5 hoặc bấm ô |
| Dời món tự do | Bấm vào món rồi kéo, thả đâu nằm đó; hoặc bấm tay nắm giữa món → bấm chỗ mới |
| Dời món bằng số | Bấm món → Tab (hoặc bấm thẳng vào số đo) → gõ → Enter |
| Đổi nhiều món cùng mã | Bấm món → sửa → bấm "Áp cho N món … khác" |
| Đặt món khác | Mở Thư viện (T) → bấm ô = dùng ngay, thư viện tự gập → bấm chỗ đặt |
| Đặt cả phòng | Mở Thư viện → tích góc ô (nhớ theo phòng) → Đặt lần lượt |
| Lấy mẫu | S hoặc ô "+ Từ bản vẽ" → bấm một hình / kéo khung 1–3 hình → tự lưu, món mới trên con trỏ |
| Sắp xếp | Kéo ô ngay trong lưới; thả lên tên loại = chuyển loại, thả lên tên phòng = hiện thêm ở phòng đó |

- **Lớp chính (luôn thấy)**: hình + mã · tên + chủ đề + cỡ, icon Xoay / Lật / Xong (đang chọn thì thêm Xóa); **hàng chủ đề**; 5 ô mẫu của chủ đề; Rộng, Sâu, Cao; hàng nút phạm vi (chỉ hiện khi có gì để áp).
- **Phạm vi sửa: KHÔNG CÒN gạt Đồng bộ | Riêng** (thay câu 1; người dùng 23/12: "rất dễ khiến người dùng mất kiểm soát, tool dễ thay đổi đối tượng khác khi vô tình bị dính đồng bộ"). Quy tắc: **sửa gì cũng chỉ đổi
  món đang chọn**; món khác chỉ đổi khi người dùng BẤM NÚT nói rõ số món.
  - `Áp cho N món <mã> khác`: chỉ áp đúng thông số vừa đổi (rộng, sâu, hình…), không chép đè thông số riêng khác của các món kia. Đổi sang mẫu khác thì nút thành `Đổi luôn N món <mã cũ> khác`.
  - Rê lên nút → các món sắp đổi sáng vàng trên bản vẽ TRƯỚC khi bấm (hình tạm nhẹ, chỉ lúc rê nút). Bấm xong báo số món đã đổi + Hoàn tác; một nút = một bước Ctrl+Z.
  - `Lưu vào mẫu`: ghi thông số món này vào thư viện (lần sau đặt ra như vậy); đồ đã đặt giữ nguyên. Icon ↺ = món này về đúng mẫu.
  - Lúc đang đặt: đổi Rộng / Sâu / Cao chỉ áp cho món trên con trỏ (nhớ tới khi đổi món), không đổi thư viện, không đổi món đã đặt.
  - Mã vẫn giữ để gọi tên và thống kê; cùng mã khác cỡ → bảng thống kê tách dòng theo cỡ.
  - Đổi cỡ: cạnh đang chạm tường / đồ thì giữ chạm.
- **Dời tự do món đang chọn** (người dùng 23/12: "chọn vào đối tượng trên màn làm việc có thể move di dời tự do được"): kéo thẳng món, hoặc bấm tay nắm vuông xanh giữa món (như grip AutoCAD: món dính con trỏ, bấm chỗ mới).
  - Giữ điểm nắm và hướng xoay; KHÔNG tự quay lưng vào tường, KHÔNG chặn chồng đồ khác hay ra ngoài phòng. Chỉ hút nhẹ (khoảng 6 px màn hình) khi mép gần tường / đồ bên cạnh, hoặc thẳng mép / thẳng tim với đồ khác (có đường gióng xanh).
  - Trong lúc dời: số đo ảo chạy theo; **R** xoay, **F** lật; giữ **Shift** = chỉ đi ngang / dọc (như Shift của AutoCAD), giữ **Ctrl** = không hút; **Esc** = trả về chỗ cũ. Một lần dời = một bước Ctrl+Z.
  - Kéo trên **mặt đứng** cũng được: ngang = dọc tường, lên xuống = Cách sàn (hiện số từ sàn; gần sàn hoặc gần cao độ cũ thì hút). Mặt bằng đổi theo vì cùng một món; món khác không đổi.
  - Khi code: kéo thẳng món là cách sẵn có của AutoCAD (chọn rồi kéo), MOVE / COPY / ROTATE / grip vẫn dùng như thường, tool chỉ đọc lại chỗ mới (mục 29). Tool thêm tay nắm giữa có hút + số đo ảo; không chặn chuột khi có lệnh khác đang chạy. Hình mặt đứng là hình chép: đọc độ dời của nó rồi sửa món gốc (mục 32).
- **Số đo ảo của món đang chọn** (người dùng 23/12: "điều chỉnh nhanh vị trí của đối tượng bằng tab nhập số với dim ảo"): bấm món → hiện số đo từ 4 cạnh tới tường / đồ gần nhất mỗi phía (nét cam mảnh, hình tạm;
  bỏ qua đồ khác độ cao; phía đang chạm thì không hiện). **Tab** mở ô số: trái → phải → trên → dưới (Shift+Tab ngược lại); Enter = dời và đóng, Tab = dời rồi sang số kế, Esc = thôi. Bấm thẳng vào số cũng mở. Chỉ
  dời món đang chọn, không kéo món khác. Khe hẹp → số nằm ra ngoài, không đè hình. Hình mặt đứng đặt thẳng cũng có (hai mép tường, sàn, trần). Tab chỉ bắt khi đang chọn MỘT món đồ của tool và không có lệnh chạy.
- **Thứ tự khối trong bảng** (người dùng 23/12: "tích hợp phần chỉnh nâng cao trực quan với mục hình món này luôn … Lấy tên là nâng cao, đưa mục thư viện xuống dưới cùng"): lớp chính → **NÂNG CAO** → **THƯ VIỆN** (cuối bảng). Chỉ hai khối gập, MỖI LÚC CHỈ MỞ MỘT. Mở Thư viện thì 5 ô gần đây và hàng kích thước tạm ẩn cho bảng khỏi dài. Icon ghim = giữ thư viện mở khi đặt (nhớ).
- **Lật = lật gương** (người dùng 23/12: "chức năng lật nên lật như mirro"): F hoặc icon Lật đổi trái ↔ phải của món (như MIRROR qua trục giữa món), KHÔNG xoay 180°, chỗ chiếm và mặt áp tường giữ nguyên. Lúc đặt lẫn món đang chọn đều vậy; hình mặt đứng / mặt sau lật theo, mặt bên thì đổi bên nhìn. Trạng thái lật nhớ cho lần đặt sau. Món thử trong demo: LV5 (chậu lệch trái).
- **Hàng chủ đề** (người dùng 23/12: "1 chỗ ở đầu tab lựa chọn nhanh các thiết bị cùng chủ đề, hoặc nút tất cả trên cùng … khi chọn vào bồn cầu đó trên cad thì trên minitab sẽ tự động ưu tiên chuyển qua đúng
  các thư viện cùng chủ đề … nút đánh giấu hay dùng đưa lên trước"): ô phòng · **Tất cả** · từng chủ đề của phòng (chủ đề = LOẠI đồ đã có, không thêm khái niệm mới). Lọc cả 5 ô lẫn khối THƯ VIỆN; khối đó không
  còn ô chọn phòng và chip loại riêng.
  - Đang đặt: bấm chủ đề khác → món đứng đầu chủ đề lên con trỏ ngay. Chủ đề nhớ riêng từng phòng.
  - Bấm một món đã đặt → panel tự sang chủ đề của món (và phòng có món đó); bấm ô = đổi mẫu món đang chọn. Bỏ chọn → về chủ đề đang đặt dở.
  - **Hay dùng**: ngôi sao nhỏ 10 px ở DÒNG MÃ bên phải (không đè lên hình): đã đánh dấu → sao đặc CAM màu nhấn của tool (`Tpa.*` nhấn, không thêm màu vàng riêng — người dùng 23/12); chưa → sao nét mảnh xám, chỉ hiện khi rê ô. Dòng mã 5 ô nhanh: số phím mờ bên trái · mã ở giữa · sao bên phải. Thứ tự: ★ trước → gần đây → thứ tự thư viện. Món đang dùng luôn có trong 5 ô. Dấu ★ lưu trong `thu-vien.json`, áp cả bảng Thư viện TP Arch.
  - Bảng Thư viện TP Arch mở sẵn nhóm cùng chủ đề với món đang sửa.
- **Danh sách xổ xuống** (phòng, nhóm): dùng `Tpa.ComboBox`, KHÔNG control mặc định Windows (người dùng 23/12 chụp lỗi nền trắng chữ mờ); mỗi dòng tên + số món, mục đang chọn chữ cam, "+ Phòng mới" cách bằng vạch.
- **NÂNG CAO** = hình của món + thông số, sửa tới đâu hình đổi tới đó:
  - **Ba mặt hiện cùng lúc** (người dùng 23/12: "xem cùng lúc 3 diện mặt trong tab nâng cao"), bỏ gạt chuyển mặt: xếp như hình chiếu, CÙNG tỷ lệ trong một ô cao 204 px. Mặt đứng trên trái, mặt bên cạnh phải (chung đường sàn), mặt bằng ngay dưới mặt đứng (chung bề rộng, lưng tường ở trên). Mỗi số đo ghi một lần: rộng, sâu, cao, **cách sàn**, **vùng trống trước**, **tim đến tường**.
  - Bấm vào ô nào thì số đo của ô đó sáng cam trên hình. Đang gõ là các mặt đổi ngay; Enter / Tab mới ghi vào món, Esc trả số cũ. Bấm thẳng vào số trên hình = nhảy vào ô đó.
  - Bấm vào một mặt = chọn mặt đó. **KHÔNG viền bao quanh hình** (người dùng 23/12: "không thích viền cam bao quanh vật thể khi bấm vào"): mặt đang chọn nét trắng sáng, hai mặt kia lùi xuống nét xám, rê chuột thì sáng lên một nấc; thêm vạch cam mảnh 2 px trên đường sàn (mặt bằng: trên đường tường) đúng bề rộng món.
  - Nền hình lùi sau món: đường sàn / tường và gạch chéo mảnh, tan dần hai đầu; số đo nét mảnh, chữ xám; vùng trống trước là mảng xanh nhạt dần, chỉ mép ngoài có nét chấm. Màu cam chỉ dành cho mặt đang chọn và số đang sửa.
  - Góc trống dưới phải là nút của mặt đang chọn: tên mặt · Lật riêng, rồi hai dòng icon + chữ không nền: **Thư viện TP Arch** (icon cam) · Quét lại; rê chuột mới hiện nền. Dưới hình là hai cột ô số thẳng hàng: Cách sàn, Trống trước, Tim đến tường, Giãn | Cố định; đang đặt thì thêm Áp tường | Tự do.
  - Lúc đang đặt, mọi sửa ở đây chỉ áp cho món trên con trỏ; muốn đổi thư viện thì bấm `Lưu vào mẫu`.
- **THƯ VIỆN** (cuối bảng): ô Tìm (mọi phòng, không dấu) · lưới 5 cột cao tối đa 2 hàng, cuộn. Hàng tên phòng chỉ hiện TRONG LÚC kéo ô. Icon ⋯ mở phần quản lý: đổi tên / xóa phòng, đổi tên loại, và của mẫu đang dùng: mã, tên, loại, Nhân bản · Về gốc · Ẩn / Xóa (gõ xong là lưu). Đang chọn một món trên bản vẽ thì phần quản lý mẫu ẩn, khỏi nhầm sửa thư viện với sửa món.
- **Bảng Thư viện TP Arch** (người dùng 23/12: "Bỏ mục lấy từ món khác đi, thay bằng … khi chọn vào các mặt của mẫu thì sẽ có nút bấm vào để mở 1 bảng thư viện tổng hợp của TP Arch, người dùng pick chọn vào các
  thư viện đó sẽ thay thế nhanh"): gom Nội thất · Cửa · Chỉ trần · Len chân tường · Ký hiệu (đọc thẳng các nhánh `TpaFolderLayout`, không chép file; bỏ Hatch, Dim vì không phải hình vẽ). Đè đúng chỗ
  mini panel, cùng bề rộng, không lấn thêm bản vẽ; ‹ / Esc quay lại, bấm vào bản vẽ thì tự đóng.
  - Trên: 3 mặt của mẫu (bấm để chuyển mặt đang thay) · ô Tìm mọi thư viện · chip thư viện · ô chọn nhóm (phòng / Cửa đi, Cửa sổ). Dưới: lưới hình ĐÚNG MẶT đang thay; bấm = thay ngay, bảng vẫn mở để thử hình
    khác hoặc thay tiếp mặt khác. Gạt **Mặt này | Cả 3 mặt**; Cả 3 mặt chỉ hiện món có đủ 3 mặt. Món chỉ có một hình (chỉ, len, ký hiệu) dùng được cho mặt nào cũng được.
  - Giữ cỡ của mẫu, hình giãn theo. Chép hình vào mẫu, KHÔNG nối với món nguồn: sau này sửa / xóa món nguồn thì mẫu không đổi.
  - Phạm vi: đang đặt → chỉ món trên con trỏ (muốn đổi thư viện thì bấm `Lưu vào mẫu`; đồ đã đặt giữ nguyên). Đang chọn một món → chỉ món đó; muốn lan thì bấm nút phạm vi. Có Hoàn tác.
- **Đổi phòng tự động**: con trỏ đứng yên trong phòng khoảng 0,35 giây mới đổi 5 ô; lướt qua không đổi (khỏi bấm nhầm số). Đang đặt lần lượt thì không đổi.
- **Lấy mẫu tự nhận mặt**: hai hình cùng bề rộng = mặt bằng + mặt đứng, hình thứ ba khớp sâu × cao = mặt bên. Không khớp → theo thứ tự trái sang phải, sửa ở NÂNG CAO. Mặt thiếu → khung bao. Mã tự đặt, vào phòng đang mở, loại = chip đang chọn hoặc "Mới lấy" (tool không đoán loại).
- Mọi việc sửa thư viện hiện thông báo nhỏ có **Hoàn tác**, không hỏi lại.
- Đo trên demo (có hàng chủ đề hai dòng): gập khoảng 260 px; mở Thư viện 368 px (thêm phần quản lý ⋯: 502 px); mở Nâng cao 538 px khi đang chọn món, 570 px khi đang đặt.
- Đặt thẳng mặt đứng / mặt bên (câu 6): phím E hoặc bấm hình ở đầu panel để đổi mặt; trên mặt đứng thì đứng sàn (hoặc đúng cách sàn), hút mép tường; chỗ trống thì đặt tự do.
- Bấm món trên mặt đứng = chọn đúng món đó, cùng panel. Ô số Tab đi theo thứ tự nhìn thấy: trái → rộng → phải (tường dọc: trên → dưới).

## Chỗ gò bó tìm được (code hiện tại)

- `Furniture` chỉ có rộng × sâu + hình mặt bằng; không có cao, không có mặt đứng / mặt bên → mặt đứng, mặt cắt phòng không hiện đồ (`DeployFurniture` chỉ dùng ở mặt bằng).
- Chọn đồ = ComboBox chữ; thư viện = một thư mục phẳng `Thư viện\Nội thất\*.dwg`, không nhóm, không hình.
- `FurnitureJig` chỉ áp mặt tường đọc được dữ liệu (`RoomRenderer.FaceLines` — MẶT LÕI, chưa phải mặt hoàn thiện); nét CAD / xref chưa chuẩn không áp được.
- Không hút góc / giữa / đồ bên cạnh, không dim tạm; phím X, L khác cửa (R, F); gạt Áp tường không nhớ.
- Mỗi món độc lập, không có mã: đổi mẫu cả công trình phải chọn hết.

## Các lựa chọn đã chốt (hỏi từng câu)

| # | Câu | Chốt |
| --- | --- | --- |
| 1 | Sửa một món → món cùng loại | **Có mã như cửa** (G1, SF1, TA1…): thống kê gom theo mã. ~~Mọi món cùng mã đổi theo; gạt Đồng bộ \| Riêng~~ → **đã bỏ 23/12 (lượt sau)**: chỉ đổi món đang chọn, lan bằng nút "Áp cho N món" |
| 2 | Mặt đứng / mặt cắt lấy hình nào | **Tự chọn theo hướng nhìn**: nhìn thẳng → Mặt đứng; bên hông → Mặt bên (bên kia lật gương); sau lưng → khung bao; đồ xiên → mặt gần nhất. Panel đổi tay được cho từng hình |
| 3 | Đổi kích thước → hình giãn | **Tùy từng mẫu**: "Giãn như cửa" (giữ dày ván / khung) hoặc "Cố định" (không đổi cỡ); tool đoán theo nhóm, người dùng đổi được |
| 4 | Block đồ của đối tác | **Bấm một block là nhận cả loạt** cùng tên: gán mã + bộ đồ; hình mặt bằng đối tác giữ nguyên tới khi bấm Thay hình. Đồ trong xref: chỉ ghi thông tin ở file tổng |
| 5 | Cụm đồ | **Lưu cụm, đặt một lần, đặt xong là rời** (mỗi món vẫn là đồ riêng) |
| 6 | Đặt thẳng mặt đứng / mặt bên lên bản vẽ CAD | **Có, đổi mặt trong lệnh** (phím hoặc 3 ô hình); đứng trên nét sàn, hút mép tường; chỉ mặt bằng được đếm; nhớ mặt đang dùng. **Đã code 25/12**: `ui/draw-any-view.md` mục 11 |
| 7 | Thư viện xếp theo gì | **Theo phòng**: Phòng → loại đồ → mẫu; mỗi món MỘT ô đủ 3 mặt; con trỏ trong phòng nào thì mở sẵn mục phòng đó; một món hiện được ở nhiều phòng |
| 8 | Xếp cả một phòng | **Cả hai, làm cách 1 trước**: tích món → **Đặt lần lượt** (xong món này tự sang món kế, nhớ danh sách tích theo loại phòng). Tool gợi ý cách xếp = phần cuối, chỉ WC trước |
| 9 | Vùng trống để sử dụng | **Hiện lúc đặt, không chặn**: vùng nét đứt trước thiết bị, đặt xong thì mất; thiếu chỗ → số màu vàng, vẫn đặt được; hút thêm tim bồn cầu cách tường 400; số sửa theo từng mẫu |
| 10 | Nhiều bộ thư viện? | **Chỉ một thư viện** (không chia bộ có tên) — tự thêm, sửa, xếp phòng / loại / món |
| 11 | Tạo món mới | **Quét nét trên bản vẽ** + **ghép từ món có sẵn** (sau đó đổi cách ghép: chọn từng mặt trong bảng Thư viện TP Arch). KHÔNG làm nạp cả thư mục .dwg, KHÔNG làm tách bản vẽ thư viện (người dùng không chọn) |
| 12 | Sửa / xóa món có sẵn của tool | **Sửa thẳng, có nút Gốc**; cập nhật tool không ghi đè phần đã sửa; đồ đã đặt trong bản vẽ giữ nguyên |

## Thư viện theo phòng (câu 7, 8)

- Phòng có sẵn: Khách · Ngủ · Bếp + ăn · Vệ sinh · Làm việc · Trang trí; thêm / đổi tên / xóa được, loại đồ trong phòng cũng vậy.
- Trên đĩa: `Thư viện\Nội thất\<Phòng>\<Loại>\<Tên>.dwg` — MỘT file một món, chứa cả 3 mặt (khác thư viện cửa: cửa chia 4 thư mục theo mặt). Món thuộc nhiều phòng: file nằm ở phòng đầu,
  danh sách phòng nằm trong dữ liệu của file.
- Giao diện: khối THƯ VIỆN trong mini panel (mục "Quy trình gọn"). Bấm ô = dùng ngay; tích ở GÓC ô = thêm vào danh sách Đặt lần lượt, số trên ô = thứ tự.
- Phòng đang đứng: đọc tag phòng (`Room.Name`) chứa con trỏ; không có tag → mục dùng lần trước.
- Khi đặt lần lượt: dải tên món trên mini panel, bấm tên = nhảy tới món đó, **N** bỏ qua, Esc xong (món đã đặt giữ).
- Bản vẽ trống / phòng chưa có tag vẫn dùng được hết (mục 34).

## Tự chỉnh thư viện (câu 10–12)

Không có chế độ sửa riêng (lượt 4 bỏ nút "Sửa thư viện" + khung bên phải): kéo xếp ngay trong lưới, sửa hình và số đo món ở khối NÂNG CAO, mã / tên / loại ở icon ⋯ của THƯ VIỆN, sửa phòng / loại ở icon ⋯.

- **Xếp**: kéo ô đổi thứ tự / sang loại khác; kéo ô thả vào tên phòng = hiện THÊM ở phòng đó (phòng cũ giữ).
- **Phòng**: + Phòng mới (cuối ô chọn phòng), đổi tên, xóa (icon ⋯). Xóa phòng KHÔNG xóa món: món chỉ có ở phòng đó vào mục "Chưa xếp" (mục này tự hiện khi có, tự mất khi hết).
- **Loại đồ**: đổi tên ở icon ⋯; gõ tên mới ở món = loại mới; loại hết món thì tự mất.
- **Món**: mã, tên, 3 hình, rộng / sâu / cao / cách sàn, trống trước, tim cách tường, Giãn như cửa | Cố định, loại, hiện ở phòng nào.
- **Từng mặt**: Quét nét (bấm block hoặc quét khung, như lấy mẫu cửa) · chọn trong bảng Thư viện TP Arch · Lật · Khung bao. Món MỚI lấy cỡ theo nét quét; món đã có cỡ → giữ cỡ, hình giãn theo. Mặt chưa có → khung bao.
- **Nhân bản** (mã kế tiếp), **Xóa** (món tự tạo, xóa ngay + Hoàn tác), món của tool thì **Ẩn** / Hiện lại và **Gốc**.
- **Lưu ngay** từng thay đổi + **Hoàn tác** từng bước trong lần chạy lệnh. Không dính Ctrl+Z của bản vẽ (file thư viện nằm ngoài bản vẽ).
- Trên đĩa: thứ tự phòng / loại / món + món ẩn + dấu hay dùng ở `Thư viện\Nội thất\thu-vien.json`; món tool đã sửa = file .dwg ghi đè theo khóa gốc (`Gốc` = bỏ file đó) → cập nhật tool chỉ thêm món mới. Hai
  máy cùng sửa qua Google Drive: mỗi món một file nên không giẫm nhau; file thứ tự thì bản lưu sau thắng, món lạ xếp cuối loại, không mất món.
- Sửa thư viện lúc đang đặt KHÔNG đụng bản vẽ . Muốn đồ đã đặt theo mẫu mới → bấm món, icon ↺ "Về đúng mẫu", rồi nút phạm vi nếu muốn cả loạt.

## Thiết bị vệ sinh có sẵn (tool vẽ đủ 3 mặt, đổi được cỡ)

| Loại | Món |
| --- | --- |
| Bồn cầu | Bồn cầu 1 khối · 2 khối · treo tường · xổm · bồn tiểu nam |
| Lavabo | Lavabo treo · đặt bàn · tủ lavabo · tủ lavabo đôi |
| Tắm | Cabin tắm kính vuông · chữ nhật · vách kính đơn · sen cây · bồn tắm nằm · bồn tắm góc |
| Gương, phụ kiện | Gương · tủ gương · móc giấy · giá khăn · kệ · vòi xịt · phễu thu sàn · máy nước nóng |
| Khác | Máy giặt · máy sấy (cũng hiện ở Bếp) · vách ngăn vệ sinh công cộng |

- Cỡ mặc định, vùng trống trước (600), tim cách tường (400) là số AI đề xuất theo cỡ thông dụng, KHÔNG trích từ tiêu chuẩn; sửa được theo từng mẫu. Thiết bị hãng thật: quét mẫu của người dùng.
- 4 món cũ (`toilet`, `basin`, `tub`, `shower`) giữ khóa cũ để đồ đã đặt không mất nguồn.

## Hệ quả (AI tự quyết — người dùng chưa phản đối)

- Phím: **R** xoay 90° (chỗ trống), **F** lật gương trái ↔ phải (giữ chỗ chiếm), **Tab** vòng 3 ô khoảng trái · rộng · khoảng phải, **1–5** món gần đây; giữ ô danh sách để chọn mọi món. X, L cũ bỏ.
- Đồ rộng gần góc / gần đồ khác → tự dừng sát, không chui vào tường (muốn chồng thì tắt Áp tường). Đồ ở độ cao khác nhau hút thẳng tim nhau (gương trên lavabo).
- Hút theo thứ tự: thẳng tim đồ khác độ cao → tim cách tường (bồn cầu) → sát góc / sát đồ bên cạnh → giữa (EQ) → thẳng tâm đồ đối diện → bước kéo. Không chặn đồ chồng nhau, không chặn đồ che cửa (mục 29, 34).
- Áp MẶT HOÀN THIỆN của tường tool (mục 30); nét CAD / xref dùng lại cặp nét của Đặt cửa (`RawLines` / `RawWallIndex`), không cắt nét nào.
- Đồ treo (cách sàn > 0) và đồ thấp ở cùng chỗ không coi là "bên cạnh nhau" (tủ bếp trên nằm trên tủ bếp dưới).
- Mặt cắt đi qua đồ: vẽ NGUYÊN hình nhìn thấy, không cắt, không hatch. Đồ sau đường nhìn không hiện. Đồ gần che đồ xa và che nét tường phía sau (đi qua khối che đã có của `SectionCutter`).
- Bộ đồ = một món đủ 3 mặt (như Bộ cửa). Cụm đồ = nhiều món; hai từ khác nhau, giữ đúng trong giao diện.
- File .dwg cũ ở gốc `Thư viện\Nội thất` GIỮ NGUYÊN chỗ, vẫn chọn được (chỉ có mặt bằng), hiện ở nhóm "Chưa phân nhóm"; mặt thiếu → khung bao theo rộng × sâu × cao.
- Dữ liệu `tpa.furniture` v1 → v2 (mã kiểu, cao, cách sàn, Riêng) có migration + test; đồ cũ nhận mã theo tên + cỡ, hình trên bản vẽ không đổi.

## Các phần

| Phần | Nội dung | Kiểm |
| --- | --- | --- |
| 1 | Đặt tự do: hút, dim tạm + Tab, R / F / 1–5, mặt hoàn thiện, nét CAD / xref, ô hình gần đây, nhớ lựa chọn | xUnit + F |
| 2a | Mã đồ + dữ liệu v2 (cao, cách sàn, vùng trống); thư viện theo phòng + ô Tìm; đồ dựng sẵn đủ 3 mặt gồm bộ thiết bị vệ sinh; tích → Đặt lần lượt; vùng trống khi rê | xUnit + F |
| 2b | Tự chỉnh thư viện (sửa / xếp / phòng / loại / Gốc / Hoàn tác), bảng Thư viện TP Arch thay từng mặt; đặt thẳng mặt đứng / mặt bên (**xong 25/12**, `ui/draw-any-view.md` mục 11). Lấy mẫu bằng S và kéo xếp ô làm luôn ở 2a (thuộc quy trình chính) | xUnit + F |
| 3 | Đồ trên mặt đứng / mặt cắt của Triển khai phòng: chọn mặt, che khuất, bấm đồ → cùng mini panel | xUnit + F, đo thời gian vẽ lại |
| 4 | Bảng Mã đồ, kéo từ ô mẫu, đọc lại BEDIT, nhận block đối tác cả loạt, cụm đồ, bảng thống kê theo mã có hình | xUnit + F |
| 5 | Gợi ý 2–3 cách xếp cho phòng vệ sinh theo tường + cửa (hỏi thêm trước khi code) | xUnit + F |

So với bản nháp gửi trong chat: mã đồ chuyển từ phần 4 lên phần 2, vì mẫu 3 mặt được lưu theo mã.

## Ghi chú phần 1 (đã code 23/12)

- **Có**: áp mặt hoàn thiện (tường tool, cột, xref đã chuẩn hóa, cặp nét CAD / xref), sát góc / đồ bên cạnh ≤ 60, giữa ≤ 80 (EQ), thẳng tâm đồ đối diện ≤ 60, bước kéo; chỗ trống theo con trỏ; R, F, Tab 3 ô,
  1–5; panel 304 px (5 ô gần đây, danh sách, Rộng × sâu, Áp tường | Tự do, ▸ Bước kéo); mọi lựa chọn nhớ trên máy; số đo ảo + Tab của món đang chọn; lật gương; đổi cỡ / đổi món giữ cạnh đang chạm.
- **R khi đang áp tường** (AI thêm, spec chỉ nói chỗ trống): quay mặt kế tiếp của món vào tường; chỉ trong lần chạy lệnh, đổi món thì lại quay lưng vào tường.
- **Khoảng trống hẹp hơn món**: vẫn đặt được, dim đổi thành MỘT số đỏ = chỗ trống thật. Con trỏ đứng trên món khác: đứng cạnh nó phía gần con trỏ, không đủ chỗ thì sang phía kia, vẫn không thì chồng lên.
- **Tab ở số đo ảo món đang chọn**: theo ô chung với tường (Enter = dời; Tab = sang số kế, CHƯA dời) — khác câu "Tab = dời rồi sang số kế", Shift+Tab cũng chưa có; đổi thì đổi chung cho tường.
- **Dời sau (chưa làm)**: tay nắm giữa có hút (kéo món / MOVE / grip của AutoCAD vẫn dùng được, số đo ảo hiện lại sau khi thả) → làm cùng 2a; ô hình của block (thư viện / bản vẽ) mới là khung chung → hình thật ở 2a
  (thư viện 3 mặt); hàng chủ đề, ★, mã, Cao / cách sàn, vùng trống → 2a.
- Số đo ảo chỉ hiện khi chọn MỘT món; đọc cảnh lúc AutoCAD rảnh, giữ tới lệnh kế (log "Đọc cảnh đặt đồ" ghi thời gian).

## Ghi chú phần 2a đợt 1 (đã code 23/12)

- **Có**: 40 món dựng sẵn có mã, đủ ba mặt (26 món Vệ sinh); dữ liệu đồ v2 (mã, cao, cách sàn, vùng trống, tim đến tường); ô phòng + hàng chủ đề; ★ hay dùng; 5 ô = ★ → gần đây → thứ tự thư viện; khối THƯ VIỆN (tìm mọi
  phòng không dấu, tích góc ô → Đặt lần lượt, ghim, phím **T**); **N** bỏ qua món; tự đổi mục theo phòng con trỏ đứng (0,35 giây); NÂNG CAO ba mặt + Cách sàn / Trống trước / Tim – tường; hút theo ĐỘ CAO (gương nằm trên
  lavabo được, món chạm độ cao mới cản nhau); tim bồn cầu cách tường bên 400 tự hút; vùng trống trước hiện khi rê, thiếu thì ghi số vàng, không chặn; nút `Áp cho N món <mã> khác` / `Đổi luôn N món…`; `Lưu vào mẫu`, ↺, `Mẫu về gốc`.
- **thu-vien.json** (`TP Arch › Thư viện › Nội thất`): ★ + số đo đã lưu vào mẫu. Ghi = đọc bản mới nhất → sửa → thay file; file hỏng được giữ lại đuôi `.hong`.
- **Thư mục** `Nội thất\<Phòng>\<Loại>\Tên.dwg` = phòng + chủ đề; file cũ ở gốc → "Chưa xếp". Block nạp từ thư mục con mang cả đường dẫn trong tên block để hai phòng trùng tên file không đè nhau.
- **Dữ liệu v2**: máy còn bản TP-Arch cũ KHÔNG đọc được đồ đặt / sửa bằng bản mới (thấy như block thường) → cập nhật mọi máy cùng lúc. Đồ cũ mở bằng bản mới tự nhận mã, cao… theo loại; hình không đổi.
- **AI tự chọn** (nói với người dùng nếu cần): đang đặt lần lượt mà bấm món khác → món đó thế lượt này, đặt xong vẫn sang món kế; hết danh sách → giữ món cuối trên con trỏ; "Vách ngăn" thành chủ đề riêng; các loại phụ kiện
  WC gom vào "Gương, phụ kiện" cho hàng chủ đề khỏi dài; Esc trong ô số = trả số cũ, bảng vẫn mở.
- **Để đợt 2 (đã làm, trừ mục cuối — xem ghi chú đợt 2)**: phím **S** lấy mẫu từ bản vẽ thành .dwg đủ ba mặt; kéo xếp ô; hình thật cho block (nay là khung chung); tay nắm giữa có hút; Giãn | Cố định; nút Hoàn tác trong thông báo thư viện (nay bấm lại ★ / Mẫu về gốc);
  phím 1–5 khi đang chọn món; chọn từng mặt để thay (2b); cột MÃ trong bảng thống kê (phần 4).

## Ghi chú phần 2a đợt 2 (đã code 23/12)

- **Lấy mẫu từ bản vẽ** (phím **S**, icon ống hút cạnh ô Tìm, chữ `S` ở dòng lệnh; đang Đặt đồ): bấm MỘT hình là xong, hoặc kéo khung quanh 1–3 hình. Tool gom nét thành cụm và tự nhận mặt: một hình = mặt bằng; hai hình
  cùng bề rộng = mặt bằng + mặt đứng; hình còn lại = mặt bên. Lưu ngay vào phòng + chủ đề đang mở (`Nội thất\<Phòng>\<Chủ đề>\<Tên>.dwg`), mã kế tiếp, món lên con trỏ luôn. Nét giữ trên bản vẽ, không đổi gì. Số chưa đo được
  (cao, cách sàn, trống trước) mượn món cùng chủ đề. Trượt → hỏi lại; Enter / Space / Esc = thôi, rê tiếp món cũ.
- **File mẫu** mở bằng AutoCAD thường được: ba hình là ba block có tên + dữ liệu trong NOD `TPA_FURNLIB` (nguồn chuẩn). Dùng chung `SampleDwg` với thư viện cửa. File .dwg thường (không có dữ liệu) vẫn đặt được như cũ, giờ có
  hình thật trên ô.
- **Giãn | Cố định** (▸ Nâng cao, chỉ món lấy từ bản vẽ): Giãn = đổi Rộng / Sâu thì hình theo, giữ dày ván / khung như mẫu cửa; Cố định = giữ cỡ mẫu. Món mới tự đoán theo tên / chủ đề: tủ, kệ, bàn, bếp, giường, gương, vách, rèm, thảm… = Giãn; còn lại (sofa, thiết bị…) = Cố định.
- **Sửa từng mặt** (▸ Nâng cao, lúc đặt): bấm vào một trong ba hình để chọn mặt → Quét lại · Lật · Xoay (chỉ mặt bằng, khi lưng món chưa quay lên). Chỉ đổi món trên con trỏ; "Lưu vào mẫu" mới ghi file.
- **Kéo xếp ô** trong Thư viện: thả lên ô khác = xếp lại (vạch cam chỉ chỗ), lên chủ đề = chuyển loại, lên hàng "Hiện thêm ở" (chỉ hiện lúc kéo) = hiện cả ở phòng đó. Món ★ chỉ xếp trong nhóm ★. Đang tìm thì không kéo.
- **Hoàn tác** ở đáy panel: từng bước (thêm mẫu, xếp, chuyển loại, hiện thêm, lưu mẫu, về gốc), tới khi đóng panel. Không đụng bản vẽ, không đụng ★. Ctrl+Z của AutoCAD vẫn chỉ lo bản vẽ.
- **Tay nắm giữa** món đang chọn: bấm → món dính con trỏ, số đo ảo chạy theo, hút nhẹ (6 điểm ảnh) mép tường / đồ, thẳng mép, thẳng tim; KHÔNG tự xoay, không chặn chồng đồ. Shift = đi ngang / dọc, Ctrl = không hút, gõ số =
  đúng số đó, R xoay, F lật; Esc = trả chỗ cũ; một bước Ctrl+Z. Grip điểm chèn của AutoCAD giữ nguyên.
- **Block đặt ra** tên `…_NTF_<đường dẫn>_<R>x<S>_<dấu nội dung>`, dữ liệu ba mặt đi kèm định nghĩa block: máy không có file thư viện vẫn đổi cỡ được. Sửa mẫu rồi lưu → đồ đã đặt giữ hình cũ, món đặt sau theo hình mới.
- **KHÔNG làm**: phím 1–5 khi đang chọn món mà chưa vào lệnh — sẽ nuốt chữ đầu của lệnh AutoCAD người dùng gõ (AGENTS mục 20). Đổi món bằng cách bấm ô trên panel.
- **AI tự chọn** (nói với người dùng nếu cần): file .dwg mới đọc tối đa 0,4 giây mỗi lượt rồi nhớ trên máy, thư viện lớn thì hình hiện dần ở các lần mở sau; chưa chọn chủ đề → loại "Mới lấy".

## Cách làm (dùng lại đường đã có)

- Core dùng lại nguyên: `DoorSampleShape`, `DoorSamples` (chuẩn hóa, giãn nhiều lát, xoay / lật, khoét hatch), luật tên file / bộ nhớ đệm của `DoorFolderLibrary` (cây thư mục riêng theo phòng), luật hút của
  `OpeningPlacementSolver` (tách phần chung, không chép).
- Module Nội thất KHÔNG tham chiếu module Tường: phần thư viện cửa đang nằm trong module Tường (`DoorLibraryDwg`, `DoorLibraryStore`, cửa sổ Thư viện) và bộ đọc nét CAD (`RawLines`) phải
  chuyển phần dùng chung xuống `TPArch.Cad.AutoCAD` / `TPArch.UI` trước. Cửa chạy y như cũ (test cửa hiện có phải xanh).
- Mặt đứng / mặt cắt: chèn block mẫu theo đường `DeployDoorBlock` / `DoorSampleBlocks`, qua `DeployReuse` để chỉ vẽ lại món đổi.

## Còn mở

- (Đã chốt 23/12: bỏ nút gạt ở ký hiệu / cos / ghi chú / dim / tag cửa — ADR-0033, AGENTS mục 31. Còn hỏi: panel Cửa, Lưới trục.)
- Phím đổi mặt trong lệnh (đề xuất **E**) chốt khi người dùng thử phần 2.
