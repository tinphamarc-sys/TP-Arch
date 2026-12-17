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

## Code

| Việc | Ở đâu |
| --- | --- |
| Trường layer, tên bản sao | Core `Settings/Definitions.cs` (`MaterialDefinition.LayerId`), `Settings/MaterialRules.cs` (`CopyName`), `LayerGroups.Find` — test `MaterialRulesTests` |
| Lệnh | Module Settings `Commands/StandardsAssignCommands.cs` (`TPA_MATERIAL_HATCH`, layer trong `TPA_MATERIAL_ASSIGN`), `Services/HatchLayerRestore.cs` |
| Giao diện | `ViewModels/SettingsRows.cs` (`MaterialRowViewModel`: `LayerId`, `SubText`, `LayerChoices`), `SettingsViewModel` (bấm, menu), `Views/SettingsView.xaml` (`MaterialTile`, `MaterialMenu`) |

## Ngoài phạm vi / để sau

- Đổi màu / độ trong suốt / nền hatch theo vật liệu (HPCOLOR, HPBACKGROUNDCOLOR).
- Kéo ô để xếp lại thứ tự vật liệu.
