# Tab "⚙ Tiêu chuẩn" (trước: "Cài đặt")

Trạng thái: Đã duyệt · Giai đoạn: P1 · Ảnh: `docs/reference/sxcad-ui/05-cai-dat.png`

## Giao diện (làm lại 02/11 theo nguyên tắc giao diện AGENTS.md 3, 11, 12, 19)

Tab tên "⚙ Tiêu chuẩn" (mô tả: "Vật liệu, layer, ký hiệu, đặt tên — hồ sơ công ty."). Chỉ chứa thứ thuộc tiêu chuẩn bản vẽ (nguyên tắc 3).

- **Cạnh tên tab** (`TabHeader.Actions`): icon **Gốc** (`TPA_SETTINGS_RESET`, hỏi Có / Không ở dòng lệnh) + icon **Lưu** (`TPA_SETTINGS_SAVE`,
  cam khi có thay đổi chưa lưu). Không còn hàng nút ở đáy; "Bỏ thay đổi" bỏ (nguyên tắc 11); "Áp dụng lại cho tường" bỏ — ⟳ Cập nhật tất cả ở đầu khung
  đã vẽ lại tường. **Từ 02/11 (người dùng: "chỉnh hatch vật liệu xong không có chỗ nào cập nhật"):** Lưu mà tiêu chuẩn có đổi → lệnh Lưu tự xếp hàng
  "Cập nhật tất cả" (`TpaCommandNames.RefreshAll`: tường → cấu kiện → phòng → khung nhìn → khung bản vẽ) — hatch / tỷ lệ / layer mới lên bản vẽ ngay, không
  cần bấm ⟳. Không đổi gì → không vẽ lại.
- Đầu tab: lỗi kiểm tra (chữ đỏ, ẩn khi không có) + một dòng mờ: "Có thay đổi chưa lưu" / "Đang dùng tiêu chuẩn gốc của tool" (ẩn khi bản vẽ đã có
  tiêu chuẩn riêng và không có gì chưa lưu).
- Bản vẽ cũ có cao tường cố định (`WallHeight.Manual`) → thẻ "Cao tường đang cố định N" + nút **Theo tầng** (bỏ cố định). Cao tường không còn là mục của
  tab (nguyên tắc 3 — sửa ở mini panel tường, spec `docs/specs/ui/README.md` bảng chuyển chỗ).

Các nhóm (Expander, không đánh số, nhớ trạng thái thu gọn):

1. **Tỷ lệ & chữ** — `Tỷ lệ  1 : [50]`, bên phải chữ mờ "Cao chữ 125" (rê chuột: "2.5 mm giấy × tỷ lệ — tag, tên cửa, số dim").
2. **Vật liệu** — hàng trên bảng: chữ mờ "N vật liệu" + icon ＋ / thùng rác. Bảng: **Mã | Tên | Hatch | Mật độ** (thứ tự mã → hình → số, nguyên tắc 19);
   ô Hatch chỉ là ô hình (rê chuột = tên mẫu, bấm = bảng chọn mẫu có ảnh, mục "(không hatch)"); Mật độ căn phải = khoảng nét khi in (mm). **Tỉ lệ hatch tự tính**
   theo mật độ + tỷ lệ bản vẽ + cỡ gốc của mẫu (ADR-0018) — người dùng không phải nhân tay khi đổi tỷ lệ. Giải thích ở chú thích rê chuột tiêu đề cột.
   Tên dài cắt "…" (rê chuột xem đủ). Mẫu máy chưa có → ô hình viền cam + dòng cam trên bảng "Máy chưa có mẫu: … — bấm ô hatch › Thêm thư viện" (07/11).
   Ô đang sửa của MỌI bảng dùng màu theme (`DataGridBehaviors.OnPreparingCellForEdit`) — hết ô trắng của Windows.
   Từ 17/12: ô 2 cột, bấm = lệnh HATCH AutoCAD / đổi hatch đang chọn, chuột phải = Sửa · Mẫu hatch · Layer ▸ · Nhân bản · Xóa — spec `material-tiles.md`.
3. **Layer & màu** — bảng Đối tượng | Layer | Màu (ô vuông màu + số ACI, bấm → hộp chọn màu AutoCAD, Index 1–255). Từ 17/12: ô gộp theo tên layer, nhóm Layer hệ thống,
   bấm = hiện hành / gán, chuột phải = layer dim / hatch — spec `system-layers.md`.
4. **Đặt tên** — mỗi loại đối tượng: tên đậm + ô Tiền tố + ô Số bắt đầu cùng hàng; Nhóm / Thứ tự / Từng cái thẳng cột (`naming-rules.md`).
5. **Khung tên** — Đơn vị thiết kế / Người vẽ, nhãn trên ô (như tab Dự án).

**Đã chuyển khỏi tab (02/11 — người dùng: "thiết lập thuộc tab đã có thì tích hợp vào tab đó, tránh trùng lặp"; nguyên tắc giao diện 3):**
- **Loại cửa** (Mã tiền tố D-1 / W-1… · Loại · Vẽ như) → bảng giữa màn hình `TPA_DOOR_CATEGORIES` (`Views/DoorCategoriesDialog`), mở bằng nút **Loại cửa** ở tab Cửa
  (cạnh nút Kiểu cửa). Lưu ghi thẳng vào cài đặt bản vẽ (như bảng ký hiệu tag), giữ bản nháp tab Tiêu chuẩn.
- **Ký hiệu tag** → tab Chú thích, nhóm Tag: nút Tag tường / Tag cửa + 3 ô hình ký hiệu đang dùng (bấm ô / icon ⚙ = `TPA_TAG_SYMBOLS`).

## Bảng chọn mẫu hatch (02/11)

- Mẫu = acadiso.pat / acad.pat (PreDefined) + mẫu người dùng đã cài trên máy: file `<tên>.pat` một mẫu đúng tên file trong thư mục Support của AutoCAD
  (`ACADPREFIX`) và `%AppData%\TPArch\Hatch` (CustomDefined — `HatchPatternCatalog.TypeOf`, vẽ hatch tự chọn kiểu).
- File đọc đúng mã chữ như AutoCAD: BOM → theo BOM; UTF-8 hợp lệ → UTF-8; còn lại → mã chữ Windows của máy (Core `PatLibrary.Decode`). Trước đây đọc UTF-8 cứng →
  tên mẫu tiếng Việt / Trung thành ô vuông (ảnh lỗi 02/11).
- Chân bảng: **Thêm thư viện** (chọn một / nhiều .pat, mở ở thư mục lần trước, chọn sẵn file mới nhất) → mỗi mẫu tách thành `<tên>.pat` trong
  `%AppData%\TPArch\Hatch` (giữ mã chữ gốc, Core `PatLibrary.Split`), thư mục được thêm vào Support của AutoCAD → bảng hiện thêm mẫu ngay; chữ mờ "N mẫu" /
  "Đã thêm N mẫu"; Hủy + nút chính Chọn.

## Hành vi

- Sửa trên tab chỉ đổi bản nháp trong ViewModel; bấm Lưu mới ghi vào bản vẽ (qua lệnh → có UNDO).
- Số nhập sai (chữ, rỗng) → viền đỏ, không nhận giá trị.
- Đổi bản vẽ đang mở khi còn thay đổi chưa lưu → bỏ bản nháp, nạp cài đặt của bản vẽ mới (P1 không hỏi).

## Ngoài phạm vi

Màu True Color / Color Book.
