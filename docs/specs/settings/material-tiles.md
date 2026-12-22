# Ô vật liệu: bấm = vẽ hatch AutoCAD, chuột phải = sửa (tab ⚙ Tiêu chuẩn)

Trạng thái: Đã code 17/12 (nhánh `claude/o-vat-lieu`, PR #123 — bản 0.4.9; ô 38 ở nhánh `claude/o-layer-icon`), chưa thử trong AutoCAD · Liên quan: `settings-tab.md`, `system-layers.md`, ADR-0018 (mật độ hatch), ADR-0028 (gán kiểu C)

## Yêu cầu (người dùng 17/12)

> "nâng cấp các nút vật liệu, khi bấm vào nút sẽ bật chức năng hatch mặc định của cad, vật liệu chưa gán layer mặc định là layer trong hplayer, các chức năng chỉnh chuyên
> sâu cho nút vật liệu sẽ dùng chuột phải vào nút, chỉnh kích thước nút lại cho demo vật liệu lớn hơn dễ nhìn hơn, cho tôi xem trước giao diện thay đổi"

## Các lựa chọn đã chốt (xem trước bằng ảnh dựng từ giao diện thật)

| # | Câu hỏi | Người dùng chọn |
| --- | --- | --- |
| 1 | Bố cục ô | **2 cột** (bản B), ô **thấp 44** để thấy nhiều ô hơn (lượt 2 cùng ngày: **38**, hình 46 rộng): hình hatch 52 rộng bên trái, dòng 1 tên vật liệu, dòng 2 chữ mờ tên mẫu hatch (· layer riêng nếu có) |
| 2 | Bấm ô khi đang chọn đối tượng | **Đổi hatch đã chọn** sang vật liệu (như cũ, `TPA_MATERIAL_ASSIGN`). Chưa chọn gì → **lệnh HATCH của AutoCAD** đặt sẵn mẫu, tỉ lệ, góc, layer của vật liệu |
| 3 | Menu chuột phải | **5 mục**: Sửa vật liệu… · Mẫu hatch… · Layer ▸ · Nhân bản · Xóa. Không lặp "Đổi hatch đang chọn" (bấm trái đã làm — một chức năng một chỗ); layer gom vào menu con |

## Hành vi

- **Bấm ô, chưa chọn gì** → `TPA_MATERIAL_HATCH`: đặt `HPNAME` = mẫu, `HPSCALE` = tỉ lệ tự tính theo mật độ + tỷ lệ bản vẽ đang thấy trên tab (ADR-0018,
  `HatchPatternCatalog.ScaleFor` — cùng số với Đổi hatch), `HPANG` = góc vật liệu, rồi chạy lệnh **HATCH** gốc (hộp / tab ngữ cảnh như người dùng quen; Enter / Esc như
  AutoCAD). Vật liệu chưa gán layer → hatch vào layer của `HPLAYER` (layer hatch của bộ chuẩn — `system-layers.md`), không đụng biến. Vật liệu có layer riêng → đặt
  `HPLAYER` = layer đó (bản vẽ chưa có thì tạo theo bộ chuẩn) và **trả lại giá trị cũ khi lệnh HATCH xong / hủy** (mục 20). `HPNAME` / `HPSCALE` / `HPANG` không trả lại:
  AutoCAD vốn nhớ mẫu lần trước, HATCH lần sau gõ tay sẽ dùng mẫu vừa dùng.
- Vật liệu chưa có mẫu hatch → không chạy lệnh, báo "chuột phải › Mẫu hatch…".
- **Bấm ô khi đang chọn đối tượng** → đổi mẫu / tỉ lệ / góc mọi hatch trong vùng chọn (như cũ); vật liệu có layer riêng → hatch cũng vào layer đó. Một bước UNDO.
- Bấm trái KHÔNG mở khung sửa (bấm là để vẽ). Khung sửa (mã, tên, mẫu, mật độ, xóa) mở bằng **chuột phải › Sửa vật liệu…**, ô ＋ (vật liệu mới) (19/12: hút vật liệu THÊM ô mới — spec `harvest.md`).
- **Chuột phải** ô vật liệu:
  - *Sửa vật liệu…* — mở khung sửa dưới bảng;
  - *Mẫu hatch…* — bảng chọn mẫu có ảnh (như ô mẫu trong khung sửa);
  - *Layer ▸* — dòng đầu "Theo layer hatch (A_Hatch)" (= `HPLAYER` của bộ chuẩn; không đặt → "theo layer hiện hành"), sau đó các ô layer THƯỜNG (layer hệ thống không
    có); dấu ✓ ở lựa chọn đang dùng;
  - *Nhân bản* — bản sao "Tên (2)" ngay sau ô gốc, mở khung sửa;
  - *Xóa* — xóa khỏi bản nháp (Lưu bộ chuẩn để giữ, như mọi sửa trên tab).
- **Lưu**: `MaterialDefinition.LayerId` (JSON `layerId`) = id dòng layer; rỗng / không ghi = theo layer hatch. Id trỏ dòng không có / layer hệ thống → theo layer hatch (Core
  `LayerGroups.Find` + `Route`). Bộ cũ không có trường → dấu bộ không đổi.
- Layer riêng của vật liệu CHỈ dùng cho hatch vẽ / đổi từ ô vật liệu. Hatch tường / mặt cắt tool tự vẽ vẫn theo layer của bảng Layer (hatch tường…).

## Sửa 17/12 lượt 4 (người dùng xem 3 lượt demo dựng từ giao diện thật rồi chốt "duyet")

Người dùng: "cân chỉnh lại kích thước của các ô layer và vật liệu tương đồng nhau hơn … thấy đủ các ô vật liệu mà không phải lăn chuột … thêm các điều chỉnh nâng cao cho layer,
ví dụ kiểu nét, độ dày". Demo 1 (bảng sửa nhỏ hiện khi chuột phải) → "chuột phải vào các nút vẫn giữ như trước đó" → demo 2 (bảng mở từ dòng Sửa…) → "bảng sửa vật liệu loại
bỏ bớt các chức năng trùng … ưu tiên giữ và đưa chỉnh nhanh vào các dòng khi chuột phải vào nút luôn" → demo 3, chốt:

- **Ô vật liệu 2 cột, cao 30** (ô layer 4 cột cao 26): hình hatch 34 × 22 + tên (11) + chữ mờ mẫu hatch NHỎ HƠN (9) — đủ ~20 ô trong một tầm nhìn palette, không lăn chuột.
- **Không bảng sửa riêng, không khung sửa dưới bảng** — chỉnh nhanh nằm NGAY trong dòng menu chuột phải (ô nhập trong dòng / danh sách con ▸, giá trị đang dùng chữ mờ bên phải):
  - ô vật liệu: Tên [ ] · Mã [ ] · Mẫu hatch… (hình + tên mẫu) · Mật độ [ mm ] · Góc [ ° ] · Layer ▸ · Nhân bản · Xóa (bỏ dòng "Sửa vật liệu…");
  - ô layer: Đổi tên… (gõ trên ô) · Màu… · **Kiểu nét ▸** (Continuous, DASHED, HIDDEN, CENTER, DASHDOT, PHANTOM, DOT, ACAD_ISO02/04/05W100 + kiểu của bảng công ty; ✓) ·
    **Độ dày ▸** (Mặc định + độ dày AutoCAD cho phép; ✓) · **Trong suốt [ % ]** (0–90) · Làm layer dim / hatch (layer thường).
- Ô nhập trong menu: Enter = ghi + đóng menu, Esc = bỏ chữ đang gõ + đóng, bấm ra ngoài = ghi. Menu là cửa sổ con AutoCAD không kích hoạt → bấm vào ô thì đặt focus Win32 cho
  menu (chỉ lúc người dùng bấm ô — quy tắc 20 / 27).
- Bấm ＋ vật liệu / hút vật liệu không mở gì thêm (đổi tên = chuột phải ô "Vật liệu mới" › Tên).
- **Áp chuẩn ghi đủ kiểu nét / độ dày / trong suốt của layer đã chỉnh ở tab** — kể cả về Continuous / Mặc định / 0 %: `LayerDefinition.StyleSet` (JSON `styleSet`, thêm trường
  có mặc định, không tăng version), Core `LayerStyles.AppliesLinetype / AppliesLineWeight / AppliesTransparency`. Layer chưa chỉnh giữ cách cũ (chỉ đặt giá trị khác mặc định,
  không đè kiểu nét người dùng tự đặt trong bản vẽ).

## Sửa 17/12 lượt 5 (người dùng xem 4 lượt demo dựng từ giao diện thật rồi chốt "duyet 35")

Người dùng: "thiết kế lại nút dễ nhìn hơn, hiện tại hơi nhức mắt, có thể theo phương án chữ và nét xếp trên và dưới" · "thêm nút vuông chỉnh màu riêng … mặc định là màu by layer" ·
"chọn 4 cột, nhưng giảm tiếp chiều cao của từng nút thêm, loại bỏ không gian trống" (khoảng trống dưới tên tab) · "màu cam khi chọn nút chuyển thành đặc" → "cho cam mờ lại" → chốt
mức **35 %**:

- **Ô layer hai tầng, 4 cột, cao 26**: tên layer ở trên (chữ D / H cam bên phải như cũ), nét mẫu DÀI hết bề ngang ô ở dưới (màu layer, nét đứt nếu kiểu nét đứt).
- **Ô layer hiện hành** = nền màu nhấn mờ 35 % (lớp `Fill` trong `LayerCard`) + viền cam, tên đậm; nét mẫu nằm trên dải nền tối nhỏ để nét cam / vàng vẫn thấy trên nền cam.
- **Bấm ô layer = màu ByLayer** (người dùng chốt 22/12: "các nút layer trong tab tiêu chuẩn … mặc định là màu by layer"): có đối tượng đang chọn → đưa vào layer VÀ đặt Màu = ByLayer;
  chưa chọn gì → layer thành hiện hành VÀ màu vẽ mới (CECOLOR) về ByLayer. Kiểu nét / nét in giữ nguyên.
  Rê chuột ô khác = chỉ viền cam (không lẫn với ô đang chọn).
- **Bỏ khoảng trống dưới tên tab** (mọi tab — khung palette `TpaShell`): bỏ ô mô tả / ngữ cảnh cao 22 px dưới tên; chip ngữ cảnh "Đang chọn …" nằm NGAY SAU tên tab trên
  cùng hàng cao cố định 26 (chọn / bỏ chọn không làm nội dung nhảy); mô tả tab (Xuất bản, Đối tác) thành chú thích rê chuột trên tên tab. Ô lọc tab Tiêu chuẩn sát lên (lề 2).
- **Màu riêng của vật liệu**: menu chuột phải ô vật liệu thêm dòng **Màu…** sau Layer ▸ — ô vuông + chữ mờ "ByLayer" / "ByBlock" / "Màu 1"…; ByLayer (mặc định) thì ô vuông
  = màu của layer hatch sẽ vào. Bấm → hộp màu AutoCAD có nút ByLayer / ByBlock (chỉ nhận màu Index như bảng layer). Lưu `MaterialDefinition.Color` (JSON `color`, chỉ ghi
  khi khác ByLayer — bộ cũ không đổi dấu, không tăng version). Ô vật liệu có màu riêng → chấm màu nhỏ bên phải (ByBlock = chấm rỗng).
  - Bấm ô khi chưa chọn gì (`TPA_MATERIAL_HATCH`): HPCOLOR = màu vật liệu trong lúc HATCH chạy, trả lại khi xong / hủy (cùng chỗ trả HPLAYER — `HatchLayerRestore`); chỉ đổi
    khi hatch mới chưa ra đúng màu đó (HPCOLOR "." → xét CECOLOR; Core `MaterialColors.SameHatchVariable`) — mặc định AutoCAD + vật liệu ByLayer thì không đụng biến.
  - Đang chọn hatch (`TPA_MATERIAL_ASSIGN`): hatch đổi sang màu vật liệu (ByLayer = 256).
  - Như layer riêng: hatch tool tự vẽ (tường, mặt cắt) không dùng màu này.

## Sửa 17/12 lượt 6 (người dùng báo lỗi, sửa không hỏi — ô gõ trên ô đã THAY bằng ô gõ trong menu ở lượt 7)

Người dùng: "kiểm tra lại chức năng nhập số trong các bảng khi chuột phải vào các nút vd như nút vật liệu đang lỗi không cho nhập số, rà soát lại các tab còn lỗi thì sửa luôn".
Gốc lỗi: ô nhập nằm TRONG menu chuột phải — menu là cửa sổ nổi riêng, trong AutoCAD phím không vào ô (chạy ra dòng lệnh); đặt focus Win32 cho menu (lượt 4) không đủ. Rà các
tab: chỉ tab ⚙ Tiêu chuẩn có ô nhập trong menu / popup (5 ô: Trong suốt của layer; Tên, Mã, Mật độ, Góc của vật liệu).

- Menu chỉ còn **dòng bấm** "Tên…", "Mã…", "Mật độ…", "Góc…" (vật liệu), "Trong suốt…" (layer); giá trị đang dùng chữ mờ bên phải ("2 mm", "0°", "30 %").
- Bấm dòng → **ô gõ hiện ngay trên ô** layer / vật liệu trong palette (như Đổi tên layer — palette nhận phím): ô vật liệu = nhãn mờ · ô gõ (chữ chọn sẵn) · đơn vị; ô layer =
  ô số + "%". Enter / bấm ra ngoài = ghi, Esc = thôi; xong trả phím về bản vẽ. Mỗi lúc một ô gõ (mở ô khác = ô trước tự ghi).
- Số nhận "2,5" như "2.5", gõ kèm đơn vị được (Core `TileFieldInput`); mật độ phải > 0, góc quy về ±360, trong suốt kẹp 0–90. Sai → giữ số cũ + thông báo "Số không hợp lệ".

## Sửa 17/12 lượt 7 (người dùng xem ảnh thử, sửa không hỏi)

Người dùng (ảnh menu chuột phải sau lượt 6): "tôi muốn nhập trực tiếp trong bảng luôn được không"; ảnh menu con Layer: "lỗi giao diện" (mũi tên › bị cắt nửa); ảnh nhóm
Layer: "sắp xếp các nút theo thứ tự từ a-z".

- **Ô gõ NGAY TRONG menu chuột phải** (thay ô gõ trên ô của lượt 6): menu là cửa sổ riêng tự lấy focus (`TPArch.UI.Controls.MenuWindow`, cùng cách ô đổi tên của mini panel —
  `Activate()` rồi gõ), không còn là ContextMenu WPF. Ô vật liệu: **Tên [ ] · Mã [ ] · Mật độ [ mm] · Góc [ °]** · Mẫu hatch… · Layer › · Màu… · Nhân bản · Xóa. Ô layer:
  **Tên [ ]** · Màu… · Kiểu nét › · Độ dày › · **Trong suốt [ %]** · Làm layer dim / hatch. Ô gõ nền tối, đơn vị trong ô, số căn phải; bấm vào ô = chọn sẵn chữ cũ.
- Enter = ghi + đóng menu + trả phím về bản vẽ; Esc = bỏ chữ đang gõ + đóng; Tab / bấm dòng khác / bấm ra ngoài menu = ghi. Chưa gõ gì mà rời ô → không đổi gì (không đánh
  dấu thay đổi). Số sai → giữ số cũ + thông báo (Core `TileFieldInput` như lượt 6).
- Dòng có › (Kiểu nét, Độ dày, Layer) = bấm → danh sách mở bên phải (cuộn khi dài); chọn một dòng → đóng cả menu. Dòng thường (Màu…, Mẫu hatch…, Nhân bản…) bấm xong đóng menu.
- Mũi tên › hiện đủ (lượt 4 vẽ hình 20 px trong ô 12 px không co → cắt nửa dưới).
- **Ô layer xếp A–Z** theo tên (không phân biệt hoa thường, số theo giá trị: A_Layer2 trước A_Layer10 — Core `LayerGroups.SortByName`, `NaturalOrder` dùng chung với bảng cửa);
  đổi tên → ô tự về đúng chỗ. Chỉ đổi thứ tự HIỆN — thứ tự dòng trong bộ tiêu chuẩn giữ nguyên. Vật liệu giữ thứ tự cũ.

## Sửa 18/12 (người dùng xem ảnh bản cũ, sửa không hỏi)

Người dùng (ảnh tab ⚙ Tiêu chuẩn bản 0.5.1): "bỏ không gian thừa này" (ô trống dưới tên tab) + "mặc định theo by layer, người dùng chỉnh màu thì theo màu".

- Khoảng trống dưới tên tab: đã bỏ ở lượt 5 (bản 0.5.2) — ảnh là bản cũ (ô layer còn một hàng). Không sửa thêm.
- **Hình hatch trên ô vật liệu vẽ đúng màu sẽ ra trên bản vẽ**: Màu = ByLayer (mặc định) → nét hatch màu của layer hatch sẽ vào (layer riêng của vật liệu, không có thì layer
  hatch của bộ chuẩn); người dùng chọn Màu… → nét theo màu đó. Cùng màu ô vuông dòng Màu (`MaterialRowViewModel.SwatchColor`). ByBlock / layer chưa biết màu → nét sáng như cũ.
  Áp cho ô vật liệu và ô Mẫu hatch trong menu chuột phải; bảng chọn hatch giữ nét sáng. Đổi màu layer → ô vật liệu theo layer đó đổi màu ngay.
- Code: `HatchPreviewRenderer.Render(pattern, ink)`, `HatchPreviewCache.GetBrush(name, ink)` (nhớ theo tên + màu), `Views/MaterialHatchConverter` ([mẫu, ACI] → brush),
  `AciBrushConverter.ToColor`; `SettingsViewModel.OnTileChanged` gọi `RefreshMaterialLayers` khi màu ô layer đổi.

## Code

| Việc | Ở đâu |
| --- | --- |
| Trường layer, màu, tên bản sao | Core `Settings/Definitions.cs` (`MaterialDefinition.LayerId` / `Color`), `Settings/MaterialRules.cs` (`CopyName`), `Settings/MaterialColors.cs`, `LayerGroups.Find` — test `MaterialRulesTests` |
| Lệnh | Module Settings `Commands/StandardsAssignCommands.cs` (`TPA_MATERIAL_HATCH`, layer trong `TPA_MATERIAL_ASSIGN`), `Services/HatchLayerRestore.cs` |
| Giao diện | `ViewModels/SettingsRows.cs` (`MaterialRowViewModel`: `LayerId`, `SubText`, `LayerChoices`), `SettingsViewModel` (bấm, menu), `Views/SettingsView.xaml` (`MaterialTile`, `MaterialMenu`) |

## Ngoài phạm vi / để sau

- Độ trong suốt / nền hatch theo vật liệu (HPTRANSPARENCY, HPBACKGROUNDCOLOR) — màu đã làm lượt 5.
- Kéo ô để xếp lại thứ tự vật liệu.
