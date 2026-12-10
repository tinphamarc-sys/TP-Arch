# Chuẩn hóa mở rộng — xref / block / nét CAD (chặng V7) — spec

Trạng thái: **người dùng chốt 07/12** (4 câu, hỏi từng câu); **V7a + V7b + V7c đã code 07/12** (mục "Kết quả V7a + V7b", "Kết quả V7c"). Kế thừa `xref-normalize.md` (chuẩn hóa xref, chốt 30/11 → 04/12 — mọi câu ở đó VẪN ĐÚNG trừ chỗ ghi "thay" dưới đây).
Thuộc kế hoạch "vẽ tự do" (`docs/specs/ui/free-drawing.md` mục 6 "Chuẩn hóa", mục 8 chặng V7; AGENTS mục 34: chuẩn hóa là TÙY CHỌN — đối tượng chưa chuẩn vẫn dùng được mọi công cụ).

## Lời người dùng

- free-drawing (05/12): "kế thừa chuẩn hóa xref (mở → pick nét / hatch / block mẫu → ghi dữ liệu) cho xref, block (mở bằng BEDIT / REFEDIT) và nét CAD ngay trong bản vẽ."
- 07/12, câu 2: "Tất cả các thao tác chuẩn hóa đều đồng bộ theo bước người dùng click chọn nét để hút layer, rồi quét chọn, trong vùng quét có đối tượng nào đúng layer nào vừa
  hút thì chuẩn hóa."
- 07/12, câu 3: "Chuẩn hóa cửa cần thêm trường hợp cửa đang là nét, chưa phải block, một mặt bằng chưa chuẩn hóa sẽ có nhiều trường hợp khác nhau ví dụ như có chỗ cửa đang chưa
  phải là block, cửa thì đang là block, model cửa có thể có nhiều nét khác nhau, nhiều loại cửa khác nhau dù mặt bằng model giống, nhưng mặt đứng hoặc mặt cắt có thể khác (nên
  sẽ là mã khác) tôi muốn đi theo cách xử lí đa dạng nhất, có thể sẽ hơi thủ công, nếu bạn có hướng nào giúp giảm thời gian cứ đề xuất để việc chuẩn hóa cửa có thể linh hoạt
  nhất trong mọi trường hợp."
- 07/12, câu 3b (sau khi xem đề xuất): "Hỏi bằng mini panel, nhưng thêm chức năng kiểu, khi bấm nút chuẩn hóa cửa, click vào 1 cửa trong nhóm thì toàn bộ nhóm sẽ có viền nét
  đứt cam cho từng cửa trong nhóm, có tên ảo mã cửa + kích thước, bên dưới command sẽ có lệnh thêm/bớt cửa bằng cách quét chọn cửa trong nhóm để bỏ ra khỏi nhóm và quét chọn cửa
  ngoài nhóm để tự thêm vào nhóm."

## Các lựa chọn đã chốt (07/12)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| V7-1 | Mặt bằng đối tác nằm trong một BLOCK: mở bằng gì để pick mẫu? | **Tool tự mở tại chỗ** (như "Mở block tầng", ADR-0022 B3): nét trong block hiện ra ngay tại chỗ như nét thường, vẫn thấy xung quanh; pick mẫu như xref; **Xong** = tool đóng lại đúng block cũ (giữ tên). Không dùng REFEDIT / BEDIT của AutoCAD (mã tạm làm đứt liên kết tường – cửa; nhiều lệnh tool không chạy trong Block Editor) |
| V7-2 | Nét CAD rời ngay trong bản vẽ đang làm: lấy nét ở đâu? | **MỌI bước chuẩn hóa cùng một nhịp**: bấm nét mẫu để **hút layer** (nhiều layer được) → **quét chọn** → chỉ đối tượng TRONG vùng quét và ĐÚNG layer vừa hút được chuẩn hóa; ngoài vùng quét không đụng. Áp cho cả tab xref, block đang mở và bản vẽ thường (thay "cả Model theo layer" của xref-normalize câu 4) |
| V7-3 | Bước Cửa | **Xử lý đa dạng nhất**: cửa là block VÀ cửa là nét rời (cánh, cung, khuôn); cùng hình mặt bằng vẫn có thể khác mã (mặt đứng / mặt cắt khác). Tool tự chia nhóm giống nhau để giảm thời gian — đề xuất AI, người dùng duyệt kèm V7-3b |
| V7-3b | Hỏi thông số nhóm cửa bằng gì | **Mini panel** (Loại, Cao, Bậu, Mã, Bỏ qua, Nhận) thay dòng lệnh. Thêm: **bấm một cửa → cả nhóm của nó hiện viền nét đứt cam quanh TỪNG cửa + nhãn ảo "mã · kích thước"**; dòng lệnh có **thêm / bớt cửa bằng quét chọn**: quét cửa đang trong nhóm → bỏ ra khỏi nhóm; quét cửa ngoài nhóm → thêm vào nhóm |

## Thiết kế (AI chốt theo các câu trên + "tận dụng cái đã làm"; người dùng duyệt cùng spec)

### 1. Chỗ bấm: nút bước trên tab Vẽ + thanh "Đang chuẩn hóa" ở đầu palette

- **Nét CAD ngay trong bản vẽ đang làm** không cần "mở" gì: bấm thẳng nút bước ở tab Vẽ › nhóm Chuẩn hóa — **Tường · Cửa · Nét thấy · Cột · Trục** (lệnh
  `TPA_XREF_WALLS / _DOORS / _SEEN / _COLUMNS / _GRID` giữ tên) → hút layer → quét chọn (mục 2). Làm bước nào trước cũng được, bỏ bước nào cũng được, làm lại được.
- **Mở xref** (`TPA_XREF_NORMALIZE`, giữ tên; V7c: nhận cả block → "Mở xref / block"): bấm xref → mở file xref thành tab như cũ (xref-normalize câu 3) → cũng bấm các nút bước đó.
- Đang có xref / block mở để chuẩn hóa → **thanh "Đang chuẩn hóa" ở đầu palette, mọi tab** (mục 14 — ngữ cảnh luôn thấy; mẫu thanh "Đang sửa block tầng"): **✓ Xong**
  (`TPA_XREF_DONE`, màu nhấn — lưu, về file tổng) · **Dọn ngoài vùng** (`TPA_XREF_SCOPE`) · **✕ Hủy** (`TPA_XREF_CANCEL`); tên xref ở chú thích rê chuột. Đang mở BLOCK tại chỗ
  (mục 4) thì thanh chỉ có **✓ Xong** (`TPA_BLOCK_DONE`) — bỏ phiên bằng Ctrl+Z. Ba lệnh này KHÔNG
  còn nút trên tab (mỗi chức năng một chỗ — bảng `CommandPlacements`: `Elsewhere`).
- **Dọn ngoài vùng chỉ chạy trong tab xref của phiên** (lệnh XÓA nét ngoài vùng; file xref đã có bản sao lưu) — gọi ở file tổng / bản vẽ thường → báo ngắn, không xóa gì (ở đó
  bước chuẩn hóa đã chỉ xét vùng quét chọn).
- **Ghi cửa vào xref** (`TPA_XREF_UPDATE`) giữ nút trên tab (chỉ sáng khi file tổng có sửa cửa chờ ghi).
- Vì sao không làm "mini panel phiên" như bản nháp đầu: mini panel của tool nhường chỗ cho nhau (bấm đối tượng → panel khác hiện, panel cũ ẩn) và Esc là đóng (mục 32) → panel
  phiên sẽ biến mất giữa chừng; thanh đầu palette thì luôn thấy và không lấy focus.

### 2. Nhịp chung của mọi bước (V7-2)

1. `Bấm <nét tường / block cửa / nét thấy / nét cột / nét trục> mẫu (đã hút: A-WALL, A-WALL-2) <Enter xong> [X Xóa layer]` (X = bỏ các layer đã hút, hút lại — không dùng L: AutoCAD hiểu L là "Last" ở lời nhắc chọn đối tượng, thử 07/12) — mỗi lần bấm hút thêm layer của đối tượng vừa bấm;
   layer nhớ trên máy theo từng bước (mục 22) → lần sau Enter ngay.
2. `Quét chọn vùng chuẩn hóa <Enter xong> [T Tất cả]` — quét chọn kiểu AutoCAD (window / crossing, quét nhiều lần, Shift bỏ bớt). **T** = mọi đối tượng đúng layer trong không
   gian hiện tại (dùng trong tab xref / block đang mở, nơi cả file là một mặt bằng). Enter khi chưa quét gì = thôi, không làm gì.
3. Tool chỉ xét đối tượng **vừa quét VÀ đúng layer đã hút** → hình tạm cam → `[V Vẽ / H Hủy]` → vẽ cấu kiện chuẩn, xóa nét gốc đã nhận (xref-normalize câu 2), nét lạ giữ.
   Một lệnh = một bước UNDO.
- Phần chung: Cad `TPArch.Cad.AutoCAD.Interop.NormalizeScope` (hỏi quét chọn, `Contains(id)`); Core `NormalizeLayers` (so tên layer không phân biệt hoa thường, nhớ / đọc danh
  sách, chữ "đã hút: …"). Bộ đọc của từng bước nhận `NormalizeScope` thay cho "duyệt cả Model". T ở bước quét chọn: gõ T rồi Enter.

### 3. Bước Cửa (V7-3, V7-3b)

1. **Hút layer**: bấm block cửa hoặc nét cửa rời mẫu (mỗi lần bấm thêm layer của nó; bấm trúng tường tool — cửa sổ nằm trọn trong tường — thì lấy block đối tác nhỏ nhất bao
   chỗ bấm). Layer nhớ trên máy (`xref.doors.layers`). **Quét chọn** vùng.
2. **Ứng viên cửa** trong vùng quét, đúng layer: mỗi **bản chèn block** = một ứng viên; **nét rời** (line, polyline, arc, circle…) chạm / sát nhau (≤ 50 mm, đo theo nét thật)
   gom thành **cụm** = một ứng viên; cụm lớn hơn 4500 mm không phải cửa. Ứng viên không nằm trong thân tường tool → **cửa tự do** (mục 3b, 10/12 — trước đây giữ nguyên, không hỏi)
   (bàn ghế, thiết bị cùng layer); block không nằm trên tường hiện khung đỏ như cũ.
3. **Tự chia nhóm**: cùng mẫu (tên block gốc; cụm nét → `*NET <layer> <số nét thẳng>L<số cung>A`, không phụ thuộc xoay / lật / cỡ) + cùng bề rộng ô + cùng bề sâu hình = một
   nhóm. Mỗi nhóm có sẵn Loại / Cao / Bậu / Mã: lấy từ sổ mẫu đã nhớ (NOD `TPA_XREF_NORMALIZE.doors`, xref-normalize câu 6, 11 — cỡ đã có kiểu thì dùng lại kiểu + mã đó);
   mẫu mới → đoán loại theo tên block / layer, cao / bậu mặc định, mã kế tiếp (D1, S1, L1… — không trùng bộ kiểu cửa lẫn nhóm đang chờ); mẫu đã đánh dấu bỏ qua → nhóm bỏ qua sẵn.
4. **Xem + sửa nhóm** — lời nhắc `Bấm cửa để chọn nhóm, bấm chỗ trống rồi quét để thêm / bớt cửa của nhóm, Enter nhận [N Nhận/B Bỏ qua nhóm]`:
   - nhóm ĐANG CHỌN: viền nét đứt cam quanh TỪNG cửa + nhãn ảo cam `D1 · 900×2200` (bề rộng của chính cửa đó); nhóm khác: ô cửa nét mảnh xám + nhãn xám; nhóm bỏ qua ghi
     "Bỏ qua". Hình tạm nhẹ: nét đứt theo điểm ảnh có trần, nhãn tối đa 400;
   - **bấm một cửa** (trong khung bao của nó) → nhóm của nó thành nhóm đang chọn, mini panel **Nhóm cửa** nạp theo: Loại (Cửa đi / Cửa sổ / Ô trống / **Bỏ qua** = nhóm không
     phải cửa, giữ nét) · Cao · Bậu (chỉ cửa sổ) · Mã · **Nhận** (= Enter). Đổi ô → nhãn ảo đổi ngay;
   - **Mã**: gõ mã của một NHÓM khác đang chờ → hai nhóm gộp làm một; mã của kiểu cửa đã có CÙNG bề rộng → dùng kiểu đó (loại / cao / bậu theo kiểu); mã của kiểu đã có khác bề
     rộng → dòng lỗi, giữ mã cũ; mã chưa ai dùng → kiểu mới mang mã đó. Đổi loại / cao / bậu của nhóm đang dùng lại kiểu cũ → thành kiểu mới, mã mới (không đổi nghĩa mã đã thống kê);
   - **bấm chỗ trống rồi quét** (như chọn của AutoCAD: trái → phải = nằm trọn, phải → trái = chạm): cửa ĐANG trong nhóm đang chọn → ra khỏi nhóm, thành MỘT nhóm mới cùng thông
     số, mã kế tiếp (ca "mặt bằng giống, mặt đứng khác"); cửa NGOÀI nhóm → vào nhóm đang chọn (nhận Loại / Cao / Bậu / Mã của nhóm; bề rộng ô giữ theo hình từng cửa). Quét
     trúng cả nhóm mà không thêm cửa nào → không đổi;
   - **B** = bỏ qua / nhận lại nhóm đang chọn; đóng mini panel không hủy lệnh (bấm một cửa là hiện lại); Esc = hủy lệnh, bản vẽ không đổi.
5. Enter / N / nút Nhận → vẽ (một bước UNDO): ô cửa trên tường (bề rộng giữ số lẻ, bản lề / phía mở theo cung cánh), **mỗi nhóm MỘT kiểu cửa**, **mẫu mặt bằng = chính hình
   block / cụm nét gốc** (`DoorSamples.FromPlanFrame`), xóa block / nét gốc đã thành cửa; KHÔNG nối / đổi tường nào (mục 3b — trước 10/12 khe tường được nối, làm mất tường). Sổ mẫu nhớ theo mẫu + bề rộng → kiểu (một mẫu một
   bề rộng có thể có NHIỀU kiểu, kiểu chọn sau cùng là mặc định lần sau) → chạy lại không hỏi lại; nhóm bỏ qua → mẫu nhớ "bỏ qua".
6. Sau chuẩn hóa: bấm cửa → mini panel cửa đã có (đổi kiểu, cao, bậu, mẫu mặt đứng / mặt cắt) — không làm thêm.
- Code: Core `Project/XrefDoorGroups.cs` (`XrefDoorClusters` gom cụm + tên mẫu, `XrefDoorGroups` chia nhóm / thêm bớt / mã / kiểu / sổ mẫu — test `XrefDoorGroupsTests`), lệnh
  `WallCommands.FromPartnerDoors`, mini panel `Services/DoorGroupPanelHost` + `DoorGroupQuickViewModel` + `Views/DoorGroupQuickPanel`.

### 3b. Cửa tự do (FD1 — người dùng chốt 10/12)

Lời người dùng: "nâng cấp phần chuẩn hóa cửa có thể nhận tự do, độc lập các nét, layer, block khi người dùng chọn và quét qua cửa kể cả cửa đó không nhất thiết phải nằm trên
tường mới nhận chuẩn hóa, có thể coi nó là cửa tự do". Ảnh 10/12: cửa trượt trong khe giữa hai đoạn tường — chuẩn hóa xong **mất một đoạn tường**; cửa "CỬA TRƯỢT + XẾP" dài
trong khe — dòng lệnh "không cửa nào nằm trên tường tool (8 ngoài tường…)".

| Câu | Đã chốt |
| --- | --- |
| FD1-1 Cách nhận | Giữ nguyên nhịp bước Cửa (hút layer → quét → nhóm → Nhận). **NGHIÊM CẤM** chuẩn hóa cửa làm đổi / mất tường người dùng vẽ ("không được làm hỏng tường người dùng vẽ"). |
| FD1-2 Cửa không nằm trong tường thành gì | **Block cửa tool đứng riêng** (cửa tự do): mang dữ liệu kiểu / mã / rộng / cao / bậu, mẫu mặt bằng = chính nét gốc; bấm → mini panel Cửa; Tag cửa + bảng thống kê cửa đếm được; KHÔNG vào mặt cắt / triển khai phòng; tường xung quanh giữ nguyên. |
| FD1-3 Cửa nào lên tường, cửa nào tự do | (người dùng trả lời bằng ảnh cửa trượt dài trong khe — AI chọn phương án đề xuất) Cửa nằm DỌC và TRỌN trong thân MỘT đoạn tường → khoét ô cửa như cũ; cửa trong khe giữa hai đoạn tường, chìa ra ngoài đầu tường, đứng riêng, hay nằm ngang qua tường → cửa tự do. Không bao giờ nối khe / gộp / xóa tường. |

Thiết kế:
1. **Tường không bị đụng**: bỏ hẳn bước nối khe tường (`BridgeGap` chỉ còn dùng để ĐỌC hướng / bề dày khe làm khung đặt cửa); lệnh chuẩn hóa cửa không ghi tường nào ngoài
   tường được khoét ô cửa (cửa dọc, trọn trong thân tường). Không tự nối tường (`AutoJoin`) sau chuẩn hóa cửa.
2. **Ứng viên nào thành cửa tự do**: `XrefDoors.Locate` không ra chỗ trên tường, hoặc ra chỗ mà hình cửa không nằm dọc tường (`XrefDoors.AlongWall`: chiều sâu hình theo pháp
   tuyến tường ≤ 1,3 × rộng + dày + 100), hoặc ô cửa vượt đầu đoạn tường (`FitsSegment`) → cửa tự do. Khung đặt (`XrefDoors.FreeFrame`): khe giữa hai đoạn tường thẳng hàng →
   theo khe (hướng + bề dày tường); không có khe → đoán từ chính nét (`FreeDoors.Guess`: hướng = khung bao nhỏ nhất theo nét thẳng; có cung cánh → bản lề = tâm cung, ô cửa dọc
   cánh khi đóng, phía mở theo cung; không cung — cửa lùa / vách kính → dọc cạnh dài). Ô < 200 mm hoặc không đủ nét → giữ nguyên (đếm "không đủ nét").
   Vật cùng layer không phải cửa (bàn ghế…) giờ cũng thành ứng viên → hiện trong nhóm để xem, chọn Loại **Bỏ qua** cho nhóm đó.
3. **Block cửa tự do** = block cửa tool `…_CUA_<mã>_…` như cửa trên tường (cùng 4 thuộc tính ẩn, vân tay `Door`), dữ liệu `tpa.freedoor` (Core `FreeDoor`: thông số ô cửa + bề
   dày khung) trên chính bản chèn. Hình dựng bằng ĐÚNG bộ dựng cửa trên tường qua "tường mang ảo" trong bộ nhớ (`FreeDoors.Carrier` — không vẽ, không lưu) → mẫu mặt bằng = nét
   gốc, vẽ lại đúng chỗ cũ. Chỗ đặt = chính bản chèn: MOVE / ROTATE / MIRROR tự do (mục 29), vẽ lại chỉ thay định nghĩa block + thuộc tính, không dời bản chèn.
4. **Mini panel Cửa** (bấm block): đổi kiểu, mẫu (Đồng bộ đổi mọi cửa cùng kiểu, cả trên tường lẫn tự do), lật bản lề / phía mở, khuôn / lanh tô, Xóa. Không có: kéo grip dọc
   tường, dời theo tường, dim tạm Tab (dời bằng MOVE).
5. **Tag cửa / Bảng thống kê cửa (hình) / Bảng thống kê cửa (bảng)** đếm cửa tự do như cửa trên tường (dày tường = bề dày khung). Bảng lọc theo tầng bỏ qua cửa tự do (không
   thuộc tầng — mục 34 "gán khi cần").
6. **Cửa tự do trong XREF, ở file tổng** (10/12 — ảnh người dùng: cửa tự do chuẩn hóa trong xref bấm được ở file xref nhưng ở file tổng "k pick được lên minitab, gắn tag cũng
   k nhận"): bộ đọc xref (`XrefModels`) đọc cả block cửa tự do trong xref (Model + block nhóm) thành tường mang ảo đặt theo bản chèn xref — để RIÊNG (`XrefModel.FreeDoors`),
   KHÔNG lẫn vào tường (mặt cắt / dò phòng / triển khai không thấy tường ảo). Mọi việc về CỬA xref dùng cả hai (`DoorWalls`): bấm → mini panel cửa xref (cùng panel cửa trên tường
   của xref; phần thừa hai đầu tường mang ảo không tính là "tường" — Core `XrefDoorEdits.Hit(walls, freeDoors, …)`), Tag cửa (quét / bấm), bảng thống kê cửa, sửa chờ ghi;
   **Cập nhật xref** ghi sửa vào block cửa tự do trong file xref (giữ chỗ / xoay / lật của bản chèn). Mã cửa = mã ô cửa + handle trong xref (+ hậu tố bản chèn xref) — tab xref
   tìm lại block theo handle (`FreeDoors.HandleOf`).
7. Chưa làm (ghi plan): cửa tự do trong mặt cắt / triển khai phòng; nhận cửa tự do vào tường về sau (vẽ tường qua cửa).
- Code: Core `Walls/FreeDoors.cs` (`FreeDoor`, `FreeDoorStorage`, `FreeDoors.Carrier` / `Placed` / `LocalSymbol` / `Place` / `Guess` — test `FreeDoorsTests`), `XrefDoors.AlongWall` /
  `FreeFrame`; Cad `Walls/FreeDoorEntities`; Tường `WallRenderer.RenderFreeDoor`, `WallCommands.FreeDoors` (panel), `WallCommands.FromPartnerDoors` (`DoorPlan.Free`).

### 4. Block mở tại chỗ (V7-1) — đã code 07/12 (V7c)

- Dùng lại hạ tầng block nhóm (ADR-0022: `GroupBlockSpaces` — định nghĩa giữ TOẠ ĐỘ THẬT, chuyển đối tượng bằng `AssumeOwnershipOf` giữ handle, bản chụp `$TAM` cho các bản
  chèn khác trong lúc mở, mọi bộ đọc mô hình đã đọc xuyên block nhóm). Block đối tác đã mở = block nhóm loại **"đối tác"** (`GroupBlockGroups.Partner = "DOITAC"`): không tầng,
  không lưới, tên block GIỮ NGUYÊN, đứng ngoài mọi việc của block tầng (đóng / mở tầng, đổi mã dự án, gom tầng — `GroupBlockPacker.Levels`).
- **Mở** — nút **Mở xref / block** (`TPA_XREF_NORMALIZE`): chọn sẵn hoặc bấm một bản chèn; là xref → mở tab như cũ; là block thường → lệnh `TPA_BLOCK_OPEN` chạy ngay sau
  (cũng gọi được thẳng): nội dung block đổi sang toạ độ thật theo bản chèn vừa bấm rồi chuyển về Model như nét thường; điểm gốc định nghĩa (`BlockTableRecord.Origin`) = điểm
  chèn → bản chèn vừa bấm và mọi bản chèn khác (kể cả bản đang xoay) nhìn y như cũ; trong lúc mở các bản chèn khác hiện bản chụp `<tên>$TAM`. Thanh "Đang chuẩn hóa" hiện
  tên block; bấm các nút bước Tường / Cửa / Nét thấy / Cột / Trục như trên nét CAD (mục 2, 3).
- **Xong** — ✓ ở đầu palette (`TPA_BLOCK_DONE`; `TPA_XREF_DONE` cũng gọi nó khi bản vẽ có block đang mở): về lại định nghĩa block (giữ handle, giữ thứ tự trên / dưới)
  = mọi đối tượng đã lấy ra còn sống + đối tượng SINH RA TRONG PHIÊN nằm trong vùng của block (khung bao lúc mở nới 1000 mm): tường (cả miền tường tự do), cửa, cột / dầm / sàn,
  đồ nội thất, nét thấy và **nét / block CAD thường người dùng vẽ thêm**. KHÔNG vào block: chú thích, phòng, lưới trục (trục chuẩn hóa nằm ở Model như lưới của tool), hình triển
  khai, đối tượng ngoài vùng. Bản chèn nguồn bị xóa trong phiên → tool chèn lại ở chỗ cũ. Luật ở Core `PartnerBlockRules.Joins`.
- **Bỏ phiên = Ctrl+Z** (đổi so với bản nháp "Hủy = tool hoàn tác tới dấu UNDO của lệnh mở"): tool KHÔNG tự hoàn tác (AGENTS mục 29 — người dùng chốt 02/12 "tool không được
  … tự động undo"). `TPA_XREF_CANCEL` lúc đang mở block chỉ nhắc "muốn bỏ thì bấm Ctrl+Z". Mở và Xong mỗi việc đúng MỘT bước UNDO: hai lệnh ghi bản vẽ là lệnh thường của bản vẽ
  (không Session); nút Mở xref / block (lệnh Session vì phải mở được file) chỉ chuyển việc bằng `EditSync.SendFollowUp`.
- **Sửa tiếp block đã chuẩn hóa**: bấm chọn block → gợi ý "Block … đã chuẩn hóa · Mở" (`TPA_BLOCK_OPEN`); bấm một cấu kiện trong block ở chế độ chọn xuyên block (triển khai
  phòng, `ProjectCommands.DeployPick`) → tool tự mở block đó. Mini panel của tường / cửa chỉ sửa được khi block đang mở (như block tầng).
- **Giới hạn — báo một dòng, bản vẽ không đổi** (Core `PartnerBlockRules.Problem`): bản chèn đang xoay / phóng tỷ lệ / lật ("xoay về 0°, tỷ lệ 1 hoặc EXPLODE rồi chuẩn hóa
  như nét CAD"); block động / block vô danh; block có thuộc tính; bản chèn nằm trong block khác hoặc ngoài Model; block rỗng; đối tượng của tool; block tầng / mặt cắt; block đang
  mở; block ĐÃ có tường / cửa tool mà bản chèn vừa bấm không nằm đúng chỗ lúc chuẩn hóa (dữ liệu tool giữ toạ độ thật — dời nội dung sẽ lệch dữ liệu: bấm bản chèn ở chỗ cũ).
- Triển khai phòng trên block đã chuẩn hóa: đọc tường / cửa tool trong block như đọc xuyên block tầng; nét đối tác CHƯA chuẩn hóa trong block không lên hình triển khai (để sau).
- Code: Core `Project/PartnerBlocks.cs` (`PartnerBlockEdit`, `PartnerBlockInsert`, `PartnerBlockRules` — test `PartnerBlocksTests`), Cad `PartnerBlockSpaces`
  (`Describe` / `Open` / `Reopen` / `Editing` / `Close`) + `GroupBlockSpaces.Return`, lệnh `Commands/ProjectCommands.PartnerBlocks.cs`.

## Chặng

| Chặng | Nội dung | Người dùng thử được |
| --- | --- | --- |
| V7a | Nhịp chung hút layer → quét chọn cho 5 bước (mục 2); nút bước trên tab + thanh "Đang chuẩn hóa" (mục 1) cho xref và nét CAD trong bản vẽ | Mặt bằng nét rời trong bản vẽ đang làm: Vẽ › Chuẩn hóa › Tường → hút → quét → ra tường tool; vùng ngoài quét nguyên vẹn; chuẩn hóa xref cũ chạy như trước (thêm bước quét / T), Xong / Hủy ở đầu palette |
| V7b | Bước Cửa mới (mục 3): cửa nét rời, tự chia nhóm, viền + nhãn ảo, mini panel nhóm, thêm / bớt bằng quét | Mặt bằng có cửa block lẫn cửa nét rời: một lượt ra đủ cửa, tách mã cho cửa cùng hình |
| V7c | Block mở tại chỗ (mục 4) — xong 07/12 | Bấm block mặt bằng đối tác → pick mẫu → Xong → block giữ tên, có tường / cửa tool bên trong, triển khai phòng đọc được |

## Kết quả V7a + V7b (07/12)

- **V7a**: 5 bước (Tường, Cửa, Nét thấy, Cột, Trục) cùng nhịp hút layer → quét chọn → xem trước → Vẽ, chạy ở bản vẽ bất kỳ; nhóm Chuẩn hóa trên tab Vẽ còn 7 icon (Tường · Cửa ·
  Nét thấy · Cột · Trục · Mở xref · Ghi cửa vào xref); thanh "Đang chuẩn hóa" ở đầu palette (✓ Xong · Dọn ngoài vùng · ✕ Hủy — `Views/NormalizeBar`, `NormalizeBarViewModel`,
  `Services/NormalizeUiState`, style dùng chung `Tpa.HeaderChip`); `TPA_XREF_SCOPE` chỉ chạy trong tab xref của phiên.
- **V7b**: bước Cửa mới theo mục 3.
- Khác bản cũ (người dùng cần biết): bước Cửa KHÔNG còn hỏi loại / cao / bậu trên dòng lệnh và không còn "Enter = mọi mẫu đã nhớ" — thay bằng hút layer + nhóm tự chia từ sổ mẫu;
  mọi bước thêm lượt quét chọn (tab xref: gõ T Enter để lấy cả file).
- **Kiểm trong AutoCAD**: lúc viết V7a + V7b chưa chạy được (AutoCAD của người dùng đang mở); ở phiên V7c AI đã chạy bằng script trong AutoCAD 2021 thử riêng: bước Tường (Enter
  với layer đã nhớ → T → V) và bước Cửa (một cửa block + một cửa nét rời → 2 nhóm, bấm một cửa, B bỏ qua / nhận lại, bấm chỗ trống rồi quét thêm cửa, Enter → đủ cửa, block không
  phải cửa giữ nguyên, khe tường nối). CHƯA kiểm: mini panel Nhóm cửa (bấm ô, nút Nhận), hình tạm / nhãn ảo nhìn bằng mắt, thanh đầu palette, bấm chuột thật, bước Nét thấy / Cột /
  Trục → F 1463–1488 (`docs/user-guide/test-autocad-2021.md`). Test Core + build 2021 + 2025 xanh.
- **Sửa 07/12 (lỗi có từ X2, thấy khi chạy thử)**: từ khóa đặt lại layer ở lời nhắc hút layer của cả 5 bước là `L Làm lại` — AutoCAD hiểu chữ L ở lời nhắc chọn đối tượng là
  "Last" (lấy đối tượng vẽ sau cùng) nên gõ L KHÔNG đặt lại mà hút thêm layer của đối tượng cuối. Đổi thành **`X Xóa layer`**.
- Để sau: cụm nét có HAI cửa dính nhau thành một ứng viên (người dùng tách nét rồi chạy lại); nhãn ảo không tự đổi cỡ khi zoom giữa chừng (vẽ lại ở lần bấm kế).

## Kết quả V7c (07/12)

- Nút **Mở xref / block** nhận cả block thường → mở tại chỗ; thanh "Đang chuẩn hóa" hiện tên block + ✓ Xong; Xong → block giữ tên, tường / cửa tool nằm trong block; bỏ = Ctrl+Z
  (mục 4). Hai lệnh mới không có nút riêng: `TPA_BLOCK_OPEN`, `TPA_BLOCK_DONE` (bảng `CommandPlacements.Elsewhere`).
- Sửa kèm: `GroupBlockSpaces` giữ đúng thứ tự trên / dưới khi chuyển đối tượng vào / ra block (`DrawOrderTable.SetRelativeDrawOrder` — trước đó hatch có thể nổi lên trên nét
  sau một lần mở → đóng, cả block tầng).
- **AI đã chạy trong AutoCAD 2021 thử riêng** (script + LISP đọc lại bản vẽ, bản vẽ trắng): mở block (toạ độ thật, các bản chèn khác hiện bản chụp) → Tường → Cửa → Xong (block
  giữ tên, tường / cửa + nét vẽ thêm nằm trong block, Model sạch, handle giữ); block có điểm gốc khác 0; bản chèn xoay bị từ chối; mở lại + Xong; "đang mở"; bản chèn khác / đã dời
  của block có tường tool bị từ chối; Hủy chỉ nhắc Ctrl+Z; xóa bản chèn nguồn rồi Xong → chèn lại; `TPA_GROUP_SAVE` / `TPA_GROUP_EDIT` bỏ qua block đối tác; **một U lùi đúng
  việc Mở, một U lùi đúng việc Xong** — cả khi đi qua nút Mở xref / block và `TPA_XREF_DONE` (lệnh theo sau).
- **CHƯA kiểm trong AutoCAD**: thanh đầu palette và gợi ý "Mở" khi chọn block (giao diện WPF, bấm chuột); mở block qua bấm chuột thật; chọn xuyên block khi triển khai phòng tự mở
  block; triển khai phòng trên block đã chuẩn hóa; bước Nét thấy / Cột / Trục trong block đang mở; Ctrl+Y → F 1489–1506.
- Để sau: nét đối tác chưa chuẩn hóa trong block lên hình triển khai; block xoay / tỷ lệ / lật, block động, block có thuộc tính, block lồng (hiện: EXPLODE rồi chuẩn hóa nét CAD).
