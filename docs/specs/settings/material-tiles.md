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
- Bấm trái KHÔNG mở khung sửa (bấm là để vẽ). Khung sửa (mã, tên, mẫu, mật độ, xóa) mở bằng **chuột phải › Sửa vật liệu…**, ô ＋ (vật liệu mới) hoặc hút vật liệu.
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

## Code

| Việc | Ở đâu |
| --- | --- |
| Trường layer, tên bản sao | Core `Settings/Definitions.cs` (`MaterialDefinition.LayerId`), `Settings/MaterialRules.cs` (`CopyName`), `LayerGroups.Find` — test `MaterialRulesTests` |
| Lệnh | Module Settings `Commands/StandardsAssignCommands.cs` (`TPA_MATERIAL_HATCH`, layer trong `TPA_MATERIAL_ASSIGN`), `Services/HatchLayerRestore.cs` |
| Giao diện | `ViewModels/SettingsRows.cs` (`MaterialRowViewModel`: `LayerId`, `SubText`, `LayerChoices`), `SettingsViewModel` (bấm, menu), `Views/SettingsView.xaml` (`MaterialTile`, `MaterialMenu`) |

## Ngoài phạm vi / để sau

- Đổi màu / độ trong suốt / nền hatch theo vật liệu (HPCOLOR, HPBACKGROUNDCOLOR).
- Kéo ô để xếp lại thứ tự vật liệu.
