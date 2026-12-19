# Layer thường · Layer hệ thống · layer dim / hatch (tab ⚙ Tiêu chuẩn)

Trạng thái: Đã code 17/12 (nhánh `claude/layer-he-thong`), chưa thử trong AutoCAD (F 1839–1848) · Liên quan: `settings-tab.md`, `tp-arch-folder.md`, ADR-0031

## Yêu cầu (người dùng 17/12)

> "trong mục layer cần tách riêng 1 hệ để thiết lập layer các nét chuyên biệt do tool tạo ra để tool hiểu và hđ bình thường, gọi là layer hệ thống, thu gọn/mở ra được
> nhớ lần chỉnh trước đó, mục nằm dưới layer bình thường, khi bấm áp chuẩn chỉ đưa hệ layer thường vào bản vẽ, khi chỉ bấm vào các nút layer, thì nó sẽ thành layer hiện
> hành, còn chọn đối tượng trước mới bấm nút thì gán layer vào đối tượng, tất cả đều có thể lưu vào bộ chuẩn"

## Các lựa chọn đã chốt

| # | Câu hỏi | Người dùng chọn |
| --- | --- | --- |
| 1 | Layer nào là hệ thống? | **6 layer tool đọc nét trên đó**: Tim tường ẩn (`A_Wall_Center`), Len (`A_Len`), Phào (`A_Phao`), Trần giật cấp, Khe rèm, Khe LED (Core `LayerIds.SystemIds`). Wall, Door, Dim, Text… ở nhóm thường. Nhóm hệ thống không thêm / xóa, vẫn sửa tên / màu và lưu vào bộ chuẩn |
| 1b | (thêm) Layer dim / hatch | Có 2 ô cuối nhóm layer thường hiện **layer dim** (DIMLAYER) và **layer hatch** (HPLAYER) đang dùng; **chuột phải MỌI ô layer thường** → menu "Làm layer dim" / "Làm layer hatch" (cách B). Chuột phải ô Dim / Hatch cuối → "Theo layer hiện hành" |
| 1c | (thêm) Xếp gọn bộ mặc định | Layer trùng tên **gom một ô** (vd. `A_Structure slab` = tường BTCT · cột · dầm · sàn); ô hiện **đúng tên layer** (`A_Dim`, không bỏ "A_"); mặc định xếp theo nhóm việc |
| 1d | (thêm) Tên `A_illustrator` | Chữ i thường. Bộ đã lưu có tên cũ `A_Illustrator` (giá trị mặc định cũ của 3 dòng tool) tự đổi khi đọc; Áp chuẩn đổi chữ layer trong bản vẽ |
| 2 | Áp chuẩn với layer hệ thống bản vẽ đã có | **Cập nhật** màu / nét / độ dày theo bộ chuẩn; chưa có thì **không tạo** (tool tự tạo khi vẽ đối tượng cần) |

## Hành vi

- **Bấm ô layer** (thường hoặc hệ thống): luôn chọn ô (khung sửa bên dưới nhóm của ô). Đang chọn đối tượng trên bản vẽ → đưa vào layer (`TPA_LAYER_ASSIGN`, như cũ).
  Chưa chọn gì → **layer hiện hành** (`TPA_LAYER_CURRENT`): bản vẽ chưa có layer thì tạo theo bộ chuẩn (kể cả layer hệ thống — người dùng chủ động bấm); layer đóng
  băng → báo, không đặt (như lệnh LAYER của AutoCAD); layer tắt → vẫn đặt, nhắc "(đang tắt)"; đã là hiện hành → chỉ báo (không thêm bước UNDO).
- Ô layer **hiện hành** (CLAYER) nền cam nhạt viền cam — tab nghe biến CLAYER + đổi bản vẽ (sự kiện chỉ đọc một chuỗi, mục 33).
- **Chuột phải** ô layer thường › Làm layer dim / hatch (dấu ✓ ở mục đang dùng): ghi vào bản nháp bộ chuẩn (icon Bộ chuẩn sáng — Lưu để giữ) + đặt NGAY DIMLAYER / HPLAYER của
  bản vẽ đang mở (`TPA_LAYER_ROUTE`; tạo layer nếu chưa có). Dim / hatch người dùng vẽ bằng lệnh AutoCAD tự vào layer đó; đối tượng tool vẽ không đổi (tool đặt layer riêng).
- **Áp chuẩn** (`TPA_SETTINGS_APPLY`, cả lệnh dùng chung `DrawingSettingsStore.Apply`): layer thường tạo / cập nhật; layer hệ thống chỉ cập nhật nếu đã có (Core
  `LayerGroups.ShouldApply`); sau đó đặt DIMLAYER / HPLAYER theo bộ chuẩn (khác giá trị hiện có mới đặt). Layer chỉ khác hoa / thường → đổi đúng chữ bộ chuẩn.
- **Lưu**: `ProjectSettings.DimLayerId` / `HatchLayerId` (JSON `dimLayer` / `hatchLayer`) = id dòng layer; null (không ghi) = mặc định `dim` / `wall-hatch` (dấu bộ cũ
  không đổi); rỗng = theo layer hiện hành. Id trỏ dòng không có / layer hệ thống → theo hiện hành (`LayerGroups.RouteValue`).
- Đổi tên ở khung sửa = đổi mọi loại đối tượng của ô; tên trùng ô khác → hai ô gộp (khung sửa giữ ô vừa sửa).
- Nhóm **LAYER HỆ THỐNG** (`b:ExpanderMemory.Key="settings.layers.system"`, mặc định thu gọn, nhớ lần chỉnh) nằm ngay dưới nhóm Layer; đếm số ô; ô lọc chung lọc cả hai nhóm.

## Sửa 17/12 lượt 2 (người dùng ghi chú trên ảnh chụp tab, xem trước rồi chốt)

- Ô layer **4 cột một hàng** (tiết kiệm chỗ). **Bỏ 2 ô Dim / Hatch** cuối nhóm: ô layer đang làm layer dim / hatch có **chữ cam D / H** bên phải (người dùng xem bản
  nét cam mép trái + chữ, chốt "bỏ nét cam giữ chữ"). **Bỏ khung sửa** dưới nhóm Layer / Layer hệ thống: chỉnh nâng cao vào **chuột phải từng ô** như ô vật liệu —
  Đổi tên… (gõ ngay trên ô: Enter = đổi, Esc / bấm ra ngoài = thôi) · Màu… (ô màu + số ACI) · Làm layer dim · Làm layer hatch (layer hệ thống chỉ Đổi tên · Màu). Bấm lại
  mục đang ✓ = bỏ (theo layer hiện hành) — thay menu "Theo layer hiện hành" của ô Dim / Hatch cũ. ＋ thêm layer → ô mới mở ô gõ tên. Hút layer → thêm ô layer chưa có (19/12, spec `harvest.md`).
- Icon mới (người dùng chọn trên bảng mẫu): **Áp chuẩn** = mũi tên xuống khay (`Tpa.Icon.Stamp`), **Hút** = ống hút thanh (`Tpa.Icon.Eyedropper`); Bộ chuẩn giữ icon đĩa lưu.

## Độ giãn nét (17/12 lượt 8)

Người dùng (ảnh menu chuột phải ô A_Hidden Line): "thêm phần điền độ giãn nét — linetype scale". Layer AutoCAD KHÔNG có độ giãn nét riêng (LTSCALE là của cả bản vẽ,
CELTSCALE / LinetypeScale là của từng nét). Hỏi 1 câu, người dùng chọn **Hệ số nhân**:

- Ô **Độ giãn nét** [số ×] ngay dưới Kiểu nét trong menu chuột phải ô layer (gõ như Trong suốt: Enter / rời ô = ghi, Esc = thôi; nhận "0,5", "x2"; ≤ 0 / chữ → báo "Số không
  hợp lệ — giữ số cũ"; kẹp 0,01–100). Mặc định 1. Chú thích rê chuột ô layer thêm "giãn ×0.5" khi khác 1.
- Nét **tool vẽ** lên layer có độ giãn = độ giãn tool tự tính theo tỷ lệ bản vẽ (lưới trục, trục cos, nét khuất / nét đứt triển khai, dầm khuất, nét hướng mở cửa…) × hệ số.
  Ví dụ A_Hidden Line hệ số 0,5 → gạch dày gấp đôi ở mọi tỷ lệ 1:50 / 1:100. Nét liền không đổi hình (hệ số chỉ có tác dụng với kiểu nét đứt).
- Hệ số vào bản vẽ khi layer được TẠO hoặc khi bấm **Áp chuẩn** (như màu / kiểu nét — bản vẽ chỉ theo bộ chung khi bấm Áp chuẩn). Áp chuẩn đổi hệ số → **nét tool đã vẽ**
  trên layer đổi theo (giữ phần tool tự tính / người dùng tự đặt cho nét, chỉ đổi phần hệ số). **Nét người dùng tự vẽ** (LINE, PLINE…) giữ nguyên — dùng CELTSCALE / Properties
  như AutoCAD.
- Chữ, hatch, dim, block reference không nhận hệ số (chỉ nét — `Curve`). Nét cửa trong block tường (layer 0, kiểu nét của layer nét khuất) lấy hệ số của layer nét khuất lúc vẽ;
  cửa đã vẽ đổi theo khi tường vẽ lại (⟳), Áp chuẩn không quét nét layer 0.

Code: Core `LayerDefinition.LinetypeScale` (JSON `ltScale`, chỉ ghi khi khác 1 — thêm trường có mặc định, không tăng version), `LayerStyles.LinetypeFactor` /
`StoredLinetypeFactor` / `RescaleLinetype`, `TileFieldInput.TryLinetypeFactor`; Cad `LayerLinetypeScales` (XData `TPA_LTF` (1040) trên layer, `ApplyNew` trong `AppendTo` /
`AppendToCurrentSpace`, `Set` ở chỗ tool tự đặt độ giãn, `RescaleTool` gọi từ `DrawingSettingsStore.ApplyLayers`; nét tool = có XData RegApp `TPA…` hoặc nằm trong block tên
tool); module Settings `LayerTileViewModel.ApplyLinetypeScale`, ô `LinetypeScale` trong `LayerMenu`. Test `LayerStylesTests`, `TileFieldInputTests`, `SettingsStorageTests`.

### Độ giãn nét — theo ô (18/12)

Người dùng (ảnh: ô A_Hidden Line ×5, Properties vẫn Linetype scale 1): "yêu cầu đồng bộ thông số trên nút đúng với thực tế"; hỏi 1 câu, người dùng trả lời "chọn vào nét,
hoặc chọn nút layer đó vẽ mới thì thông số phải theo nút". Dùng ĐÚNG số đang hiện trên ô (kể cả chưa Lưu / chưa Áp chuẩn):

- **Chọn nét rồi bấm ô layer** (`TPA_LAYER_ASSIGN`): nét người dùng vẽ → Linetype scale = hệ số ô (cả khi nét đã nằm sẵn trên layer đó — trường hợp trong ảnh). Đi giữa hai
  layer đều hệ số 1 → giữ độ giãn người dùng tự đặt (tool chỉ thêm). Nét tool vẽ → giữ phần tool tự tính, đổi phần hệ số theo layer bản vẽ (như lượt 8). Chỉ nét (`Curve`).
- **Bấm ô layer để vẽ mới** (`TPA_LAYER_CURRENT`) và mọi lần layer hiện hành đổi (hộp layer AutoCAD, lệnh…): CELTSCALE = hệ số ô khi ô ≠ 1; sang layer hệ số 1 → trả CELTSCALE về
  số người dùng tự đặt trước đó; tool chưa từng đổi CELTSCALE thì không đụng. Người dùng tự gõ CELTSCALE khác → số đó thành số của người dùng (Core `LinetypeFollow.Next`).
- Gõ độ giãn mới trên ô đang hiện hành → gửi `TPA_LAYER_CURRENT` đặt lại CELTSCALE ngay (đang có lệnh khác thì lệnh đó bị hủy như mọi nút palette).
- Thông báo gán / đặt hiện hành thêm " · giãn nét ×5" khi ô khác 1.

Code: Core `LinetypeFollow` (`Next`, `Assigned`, test `LinetypeFollowTests`); module Settings `Services/LinetypeFollower.Sync` (nhớ theo bản vẽ; gọi trong sự kiện CLAYER của
`SettingsModule` + lệnh `TPA_LAYER_CURRENT`), `StandardsPick.LayerFactor` (ViewModel gắn — số trên ô), `LayerTileViewModel.FactorEdited`; Cad `LayerLinetypeScales.HasToolData` (public).

## Sửa 17/12 lượt 7

Ô layer (thường và hệ thống) xếp A–Z theo tên (người dùng: "sắp xếp các nút theo thứ tự từ a-z"); chuột phải ô layer: Tên / Trong suốt gõ ngay trong menu — chi tiết spec
`material-tiles.md` mục "lượt 7".

## Sửa 17/12 lượt 5

Ô layer hai tầng (tên trên, nét mẫu dài dưới), ô hiện hành nền cam mờ 35 % + viền cam; bỏ khoảng trống dưới tên tab — chi tiết spec `material-tiles.md` mục "lượt 5".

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

## Code

| Việc | Ở đâu |
| --- | --- |
| Danh sách hệ thống, gom ô, luật Áp chuẩn, giá trị DIMLAYER / HPLAYER | Core `Settings/LayerIds.cs` (`SystemIds`, `IsSystem`), `Settings/LayerGroups.cs` — test `LayerGroupsTests` |
| Lưu lựa chọn dim / hatch, sửa tên `A_Illustrator` cũ | Core `Settings/ProjectSettings.cs` (`DimLayer`, `HatchLayer`, `FixOldDefaultLayerNames`) |
| Áp chuẩn bỏ layer hệ thống chưa có | `TPArch.Standards/DrawingSettingsStore.ApplyLayers`; đổi chữ hoa / thường `SymbolTables.EnsureLayer` |
| Lệnh | Module Settings `Commands/StandardsAssignCommands.cs` (`TPA_LAYER_CURRENT`, `TPA_LAYER_ROUTE`, `ApplyRoutes`) |
| Theo dõi CLAYER | `SettingsModule.TrackCurrentLayer` → `Services/StandardsPick.CurrentLayer` |
| Giao diện | `ViewModels/LayerTiles.cs` (`LayerTileViewModel`, `LayerRouteViewModel`), `SettingsViewModel` (ô, menu), `Views/SettingsView.xaml`; menu chuột phải `Tpa.ContextMenu` / `Tpa.MenuItem` (Dark.xaml) |

## Ngoài phạm vi / để sau

- Tách một loại đối tượng sang layer riêng khỏi ô gộp (hiện đổi tên ô = đổi cả nhóm).
- Ô màu ACI 7 (trắng) trên nền sáng chưa đổi thành đen như AutoCAD (có từ trước).
