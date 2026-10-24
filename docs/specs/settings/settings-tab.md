# Tab "Cài đặt"

Trạng thái: Đã duyệt · Giai đoạn: P1 · Ảnh: `docs/reference/sxcad-ui/05-cai-dat.png`

## Giao diện (từ trên xuống, giống ảnh mẫu)

1. **Tỷ lệ bản vẽ** — `Tỷ lệ 1: [50]  → Cao chữ: 125` (cao chữ tự cập nhật khi gõ).
   Ghi chú mờ: "(cao chữ giấy 2.5mm × tỷ lệ — dùng cho ghi chú tường, tên cửa, chữ dim)".
2. **Danh sách vật liệu** — bảng: Tên vật liệu | Ký hiệu | Hatch | Tỉ lệ. Bấm 1 lần vào ô là gõ được; ô Hatch mở bảng chọn
   có ảnh xem trước. **Tỉ lệ hatch đổi tỉ lệ thuận theo tỷ lệ bản vẽ** (`SettingsRules.HatchScaleFor`): đổi 1:50 → 1:100 thì
   200 → 400; gõ tay tỉ lệ hatch thì giá trị đó thành gốc cho các lần đổi sau.
   - Bấm ô Ký hiệu → gõ trực tiếp.
   - Bấm ô Hatch → danh sách mẫu hatch (đọc từ `acad.pat` của AutoCAD; không tìm thấy → danh sách mẫu thông dụng)
     + mục "(không hatch)".
   - Nút **+ Thêm vật liệu** / **− Xóa dòng chọn**.
3. **Danh sách loại cửa** — bảng: Tên loại cửa | Ký hiệu | Kiểu (cách vẽ: cửa 1 / 2 / 4 cánh, trượt, cửa sổ, vách kính, lỗ thủng — opening.md); **+ Thêm loại cửa** / **− Xóa dòng chọn**.
   Ghi chú: "(Ký hiệu = tiền tố đánh số cửa khi Ghi chú: D-1, W-1, VK-1...)".
4. **Chiều cao tường** — Cao độ sàn – chân tường; Cao độ sàn trên; Chiều cao dầm; → Chiều cao tường: **3200**;
   ☐ Nhập trực tiếp chiều cao tường; Chiều cao tường (nhập tay) — chỉ bật khi ô trên được chọn.
5. **Layer & màu** — bảng: Đối tượng | Tên layer | Màu (ô màu + số ACI). Bấm ô màu → hộp chọn màu của AutoCAD
   (chỉ màu Index 1–255). Ghi chú: "(Click ô màu để mở bảng chọn màu AutoCAD — dùng Index Color 1-255)".
6. **Quy tắc đặt tên** — xem `naming-rules.md` (P1 hiển thị và lưu; áp dụng khi đánh số ở P2).
7. Hàng nút cuối: **Lưu vào bản vẽ** (`TPA_SETTINGS_SAVE`) · **Về mặc định** (`TPA_SETTINGS_RESET`).
   Dòng trạng thái: "Đang dùng: cài đặt của bản vẽ" / "Đang dùng: mặc định (chưa lưu vào bản vẽ)" / "Có thay đổi chưa lưu".

## Hành vi

- Sửa trên tab chỉ đổi bản nháp trong ViewModel; bấm Lưu mới ghi vào bản vẽ (qua lệnh → có UNDO).
- Số nhập sai (chữ, rỗng) → viền đỏ, không nhận giá trị.
- Đổi bản vẽ đang mở khi còn thay đổi chưa lưu → bỏ bản nháp, nạp cài đặt của bản vẽ mới (P1 không hỏi).

## Ngoài phạm vi

Xem trước hình hatch trong ô (P6, làm đẹp); màu True Color / Color Book.
