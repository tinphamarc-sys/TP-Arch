# Chuẩn hóa mở rộng — xref / block / nét CAD (chặng V7) — spec

Trạng thái: **người dùng chốt 07/12** (4 câu, hỏi từng câu). Kế thừa `xref-normalize.md` (chuẩn hóa xref, chốt 30/11 → 04/12 — mọi câu ở đó VẪN ĐÚNG trừ chỗ ghi "thay" dưới đây).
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

### 1. Một nút, ba loại đối tượng

- Tab Vẽ › nhóm Chuẩn hóa còn **MỘT nút "Chuẩn hóa"** (lệnh `TPA_XREF_NORMALIZE` giữ tên): `Bấm xref / block cần chuẩn hóa <Enter = nét CAD của bản vẽ này>`.
  - bấm **xref** → như cũ: mở file xref thành tab (xref-normalize câu 3), chép thiết lập dự án;
  - bấm **block** (không phải xref, không phải block của tool) → tool mở block tại chỗ (mục 4);
  - **Enter** → chuẩn hóa nét CAD ngay trong bản vẽ (không mở gì).
- Cả ba trường hợp hiện **mini panel "Chuẩn hóa"** (đứng yên, nhớ chỗ — mục 18): hàng bước **Tường · Cửa · Nét thấy · Cột · Trục** (mỗi nút = một lệnh pick mẫu, làm bước nào
  trước cũng được, bỏ bước nào cũng được, làm lại được) + chân panel: **Xong** (nút chính) · Hủy khi đang mở xref / block; **Đóng** khi là nét CAD trong bản vẽ. "▸ Nâng cao": Dọn
  ngoài vùng (`TPA_XREF_SCOPE` — chỉ khi đang ở tab xref: xóa rác ngoài mặt bằng, file xref có bản sao lưu), Ghi cửa vào xref (`TPA_XREF_UPDATE`, chỉ file tổng có sửa chờ).
- Các lệnh bước (`TPA_XREF_WALLS / _DOORS / _SEEN / _COLUMNS / _GRID`, `_SCOPE`, `_DONE`, `_CANCEL`, `_UPDATE`) giữ tên, không còn nút trên tab — chỗ bấm duy nhất là panel
  (bảng `CommandPlacements`: `Elsewhere` = "Mini panel Chuẩn hóa"). Gõ lệnh vẫn chạy ở bản vẽ bất kỳ.

### 2. Nhịp chung của mọi bước (V7-2)

1. `Bấm <nét tường / block cửa / nét thấy / nét cột / nét trục> mẫu (đã hút: A-WALL, A-WALL-2) <Enter xong> [L Làm lại]` — mỗi lần bấm hút thêm layer của đối tượng vừa bấm;
   layer nhớ trên máy theo từng bước (mục 22) → lần sau Enter ngay.
2. `Quét chọn vùng chuẩn hóa <Enter xong> [T Tất cả]` — quét chọn kiểu AutoCAD (window / crossing, quét nhiều lần, Shift bỏ bớt). **T** = mọi đối tượng đúng layer trong không
   gian hiện tại (dùng trong tab xref / block đang mở, nơi cả file là một mặt bằng). Enter khi chưa quét gì = thôi, không làm gì.
3. Tool chỉ xét đối tượng **vừa quét VÀ đúng layer đã hút** → hình tạm cam → `[V Vẽ / H Hủy]` → vẽ cấu kiện chuẩn, xóa nét gốc đã nhận (xref-normalize câu 2), nét lạ giữ.
   Một lệnh = một bước UNDO.
- Phần chung: Cad `TPArch.Cad.AutoCAD.Interop.NormalizeScope` (hỏi quét chọn, lọc layer, `Contains(id)`); Core `NormalizeLayers` (so tên layer không phân biệt hoa thường,
  nhớ / đọc danh sách). Bộ đọc của từng bước nhận `NormalizeScope` thay cho "duyệt cả Model".

### 3. Bước Cửa (V7-3, V7-3b)

1. Hút layer: bấm block cửa hoặc nét cửa rời mẫu. Quét chọn vùng.
2. **Ứng viên cửa** trong vùng quét, đúng layer: mỗi **bản chèn block** = một ứng viên; **nét rời** (line, polyline, arc, circle) chạm / sát nhau (≤ 50 mm) gom thành **cụm** =
   một ứng viên. Ứng viên nào không nằm trên tường tool (Core `XrefDoors.Locate` / `BridgeGap` — khe tường, ô trên tường) → bỏ qua, giữ nguyên, không hỏi (bàn ghế, thiết bị
   cùng layer).
3. **Tự chia nhóm**: cùng mẫu (tên block gốc; cụm nét → "dấu hình": số nét thẳng / cung + kích thước khung, không phụ thuộc xoay / lật) + cùng bề rộng ô cửa = một nhóm. Mỗi
   nhóm có sẵn Loại / Cao / Bậu / Mã: lấy từ sổ mẫu đã nhớ (NOD `TPA_XREF_NORMALIZE.doors`, xref-normalize câu 6, 11); mẫu mới → đoán loại theo tên block / layer, cao / bậu mặc
   định, mã kế tiếp (D1, S1, L1…).
4. **Xem + sửa nhóm**: mọi cửa hiện viền nét đứt cam + nhãn ảo `D1 · 900×2200` (nhóm đang chọn đậm hơn). `Bấm một cửa để chọn nhóm của nó, quét chọn để thêm / bớt cửa của nhóm
   đang chọn <Enter = Nhận tất cả>`:
   - bấm một cửa → nhóm của nó thành nhóm đang chọn, mini panel **Nhóm cửa** hiện Loại (Cửa đi / Cửa sổ / Ô trống) · Cao · Bậu · Mã (gõ mã bất kỳ; trùng mã kiểu cửa đã có cùng
     cỡ → dùng kiểu đó; khác → tạo kiểu mới) · **Bỏ qua** (nhóm không phải cửa — giữ nét) · **Nhận** (= Enter);
   - quét chọn: cửa ĐANG trong nhóm đang chọn → ra khỏi nhóm (thành nhóm mới cùng thông số, mã kế tiếp — ca "mặt bằng giống, mặt đứng khác"); cửa NGOÀI nhóm → vào nhóm đang
     chọn (nhận Loại / Cao / Bậu / Mã của nhóm; bề rộng ô giữ theo hình từng cửa);
   - đổi ô trên panel → nhãn ảo đổi ngay (mục 16).
5. Enter / Nhận → vẽ: ô cửa trên tường (bề rộng giữ số lẻ, bản lề / phía mở theo cung cánh), kiểu cửa theo mã, **mẫu mặt bằng = chính hình block / cụm nét gốc**
   (`DoorSamples.FromPlanFrame`), xóa block / nét gốc đã thành cửa. Sổ mẫu nhớ theo mẫu + mã (một mẫu nhiều mã được) → chạy lại không hỏi lại.
6. Sau chuẩn hóa: bấm cửa → mini panel cửa đã có (đổi kiểu, cao, bậu, mẫu mặt đứng / mặt cắt) — không làm thêm.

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
| V7a | Nhịp chung hút layer → quét chọn cho 5 bước (mục 2); một nút Chuẩn hóa + mini panel phiên (mục 1) cho xref và nét CAD trong bản vẽ | Mặt bằng nét rời trong bản vẽ đang làm: Chuẩn hóa → Enter → Tường → hút → quét → ra tường tool; vùng ngoài quét nguyên vẹn; chuẩn hóa xref cũ chạy như trước (thêm bước quét / T) |
| V7b | Bước Cửa mới (mục 3): cửa nét rời, tự chia nhóm, viền + nhãn ảo, mini panel nhóm, thêm / bớt bằng quét | Mặt bằng có cửa block lẫn cửa nét rời: một lượt ra đủ cửa, tách mã cho cửa cùng hình |
| V7c | Block mở tại chỗ (mục 4) | Bấm block mặt bằng đối tác → pick mẫu → Xong → block giữ tên, có tường / cửa tool bên trong, triển khai phòng đọc được |
