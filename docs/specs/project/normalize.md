# Chuẩn hóa mở rộng — xref / block / nét CAD (chặng V7) — spec

Trạng thái: **người dùng chốt 07/12** (4 câu, hỏi từng câu); **V7a + V7b đã code 07/12** (mục "Kết quả V7a + V7b"), V7c chưa làm. Kế thừa `xref-normalize.md` (chuẩn hóa xref, chốt 30/11 → 04/12 — mọi câu ở đó VẪN ĐÚNG trừ chỗ ghi "thay" dưới đây).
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
  (`TPA_XREF_DONE`, màu nhấn — lưu, về file tổng) · **Dọn ngoài vùng** (`TPA_XREF_SCOPE`) · **✕ Hủy** (`TPA_XREF_CANCEL`); tên xref ở chú thích rê chuột. Ba lệnh này KHÔNG
  còn nút trên tab (mỗi chức năng một chỗ — bảng `CommandPlacements`: `Elsewhere`).
- **Dọn ngoài vùng chỉ chạy trong tab xref của phiên** (lệnh XÓA nét ngoài vùng; file xref đã có bản sao lưu) — gọi ở file tổng / bản vẽ thường → báo ngắn, không xóa gì (ở đó
  bước chuẩn hóa đã chỉ xét vùng quét chọn).
- **Ghi cửa vào xref** (`TPA_XREF_UPDATE`) giữ nút trên tab (chỉ sáng khi file tổng có sửa cửa chờ ghi).
- Vì sao không làm "mini panel phiên" như bản nháp đầu: mini panel của tool nhường chỗ cho nhau (bấm đối tượng → panel khác hiện, panel cũ ẩn) và Esc là đóng (mục 32) → panel
  phiên sẽ biến mất giữa chừng; thanh đầu palette thì luôn thấy và không lấy focus.

### 2. Nhịp chung của mọi bước (V7-2)

1. `Bấm <nét tường / block cửa / nét thấy / nét cột / nét trục> mẫu (đã hút: A-WALL, A-WALL-2) <Enter xong> [L Làm lại]` — mỗi lần bấm hút thêm layer của đối tượng vừa bấm;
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
   gom thành **cụm** = một ứng viên; cụm lớn hơn 4500 mm không phải cửa. Ứng viên không nằm trên tường tool (Core `XrefDoors.Locate` / `BridgeGap`) → giữ nguyên, không hỏi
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
   block / cụm nét gốc** (`DoorSamples.FromPlanFrame`), xóa block / nét gốc đã thành cửa; khe tường chỉ nối cho cửa được nhận. Sổ mẫu nhớ theo mẫu + bề rộng → kiểu (một mẫu một
   bề rộng có thể có NHIỀU kiểu, kiểu chọn sau cùng là mặc định lần sau) → chạy lại không hỏi lại; nhóm bỏ qua → mẫu nhớ "bỏ qua".
6. Sau chuẩn hóa: bấm cửa → mini panel cửa đã có (đổi kiểu, cao, bậu, mẫu mặt đứng / mặt cắt) — không làm thêm.
- Code: Core `Project/XrefDoorGroups.cs` (`XrefDoorClusters` gom cụm + tên mẫu, `XrefDoorGroups` chia nhóm / thêm bớt / mã / kiểu / sổ mẫu — test `XrefDoorGroupsTests`), lệnh
  `WallCommands.FromPartnerDoors`, mini panel `Services/DoorGroupPanelHost` + `DoorGroupQuickViewModel` + `Views/DoorGroupQuickPanel`.

### 4. Block mở tại chỗ (V7-1)

- Dùng lại hạ tầng block nhóm (ADR-0022: `GroupBlockSpaces` — định nghĩa giữ TOẠ ĐỘ THẬT, chuyển đối tượng bằng `AssumeOwnershipOf` giữ handle, bản chụp `$TAM` cho các bản
  chèn khác trong lúc mở, mọi bộ đọc mô hình đã đọc xuyên block nhóm).
- **Mở**: nội dung block đổi sang toạ độ thật theo bản chèn vừa bấm rồi chuyển về Model; điểm gốc định nghĩa (`BlockTableRecord.Origin`) = điểm chèn → bản chèn vừa bấm và mọi bản
  chèn khác của block nhìn y như cũ sau khi đóng. Block được đánh dấu là block nhóm loại "đối tác" (không tầng, không lưới) — tên block GIỮ NGUYÊN.
- **Xong**: mọi đối tượng đã lấy ra còn sống + đối tượng tool vừa vẽ trong vùng của block → đóng lại vào định nghĩa (giữ handle). **Hủy**: đóng lại như lúc mở (hoàn tác các
  bước đã vẽ trong phiên bằng dấu UNDO của lệnh mở).
- Giới hạn báo trước: bản chèn đang xoay / phóng tỷ lệ / lật → tool báo "xoay về 0°, tỷ lệ 1 hoặc EXPLODE rồi chuẩn hóa như nét CAD"; block động, block có thuộc tính, block lồng
  trong block khác → chưa làm (chuẩn hóa nét CAD sau khi EXPLODE vẫn được).

## Chặng

| Chặng | Nội dung | Người dùng thử được |
| --- | --- | --- |
| V7a | Nhịp chung hút layer → quét chọn cho 5 bước (mục 2); nút bước trên tab + thanh "Đang chuẩn hóa" (mục 1) cho xref và nét CAD trong bản vẽ | Mặt bằng nét rời trong bản vẽ đang làm: Vẽ › Chuẩn hóa › Tường → hút → quét → ra tường tool; vùng ngoài quét nguyên vẹn; chuẩn hóa xref cũ chạy như trước (thêm bước quét / T), Xong / Hủy ở đầu palette |
| V7b | Bước Cửa mới (mục 3): cửa nét rời, tự chia nhóm, viền + nhãn ảo, mini panel nhóm, thêm / bớt bằng quét | Mặt bằng có cửa block lẫn cửa nét rời: một lượt ra đủ cửa, tách mã cho cửa cùng hình |
| V7c | Block mở tại chỗ (mục 4) | Bấm block mặt bằng đối tác → pick mẫu → Xong → block giữ tên, có tường / cửa tool bên trong, triển khai phòng đọc được |

## Kết quả V7a + V7b (07/12)

- **V7a**: 5 bước (Tường, Cửa, Nét thấy, Cột, Trục) cùng nhịp hút layer → quét chọn → xem trước → Vẽ, chạy ở bản vẽ bất kỳ; nhóm Chuẩn hóa trên tab Vẽ còn 7 icon (Tường · Cửa ·
  Nét thấy · Cột · Trục · Mở xref · Ghi cửa vào xref); thanh "Đang chuẩn hóa" ở đầu palette (✓ Xong · Dọn ngoài vùng · ✕ Hủy — `Views/NormalizeBar`, `NormalizeBarViewModel`,
  `Services/NormalizeUiState`, style dùng chung `Tpa.HeaderChip`); `TPA_XREF_SCOPE` chỉ chạy trong tab xref của phiên.
- **V7b**: bước Cửa mới theo mục 3.
- Khác bản cũ (người dùng cần biết): bước Cửa KHÔNG còn hỏi loại / cao / bậu trên dòng lệnh và không còn "Enter = mọi mẫu đã nhớ" — thay bằng hút layer + nhóm tự chia từ sổ mẫu;
  mọi bước thêm lượt quét chọn (tab xref: gõ T Enter để lấy cả file).
- **Chưa kiểm trong AutoCAD** (AutoCAD của người dùng đang mở suốt phiên — không chạy bản thử song song): toàn bộ phần lời nhắc, mini panel trong lúc lệnh chạy, hình tạm, thanh đầu
  palette → F 1463–1488 (`docs/user-guide/test-autocad-2021.md`). Đã kiểm: test Core (gom cụm, chia nhóm, thêm bớt, mã, kiểu, sổ mẫu), build 2021 + 2025.
- Để sau: V7c block mở tại chỗ; cụm nét có HAI cửa dính nhau thành một ứng viên (người dùng tách nét rồi chạy lại); nhãn ảo không tự đổi cỡ khi zoom giữa chừng (vẽ lại ở lần bấm kế).
