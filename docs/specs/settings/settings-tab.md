# Tab "⚙ Tiêu chuẩn" (trước: "Cài đặt")

Trạng thái: Đã duyệt · Giai đoạn: P1 · Ảnh: `docs/reference/sxcad-ui/05-cai-dat.png`

## Giao diện (làm lại 02/11 theo nguyên tắc giao diện AGENTS.md 3, 11, 12, 19)

Tab tên "⚙ Tiêu chuẩn" (mô tả: "Vật liệu, layer, ký hiệu, đặt tên — hồ sơ công ty."). Chỉ chứa thứ thuộc tiêu chuẩn bản vẽ (nguyên tắc 3).

- **Cạnh tên tab** (`TabHeader.Actions`): icon **Gốc** (`TPA_SETTINGS_RESET`, hỏi Có / Không ở dòng lệnh) + icon **Lưu** (`TPA_SETTINGS_SAVE`,
  cam khi có thay đổi chưa lưu). Không còn hàng nút ở đáy; "Bỏ thay đổi" bỏ (nguyên tắc 11); "Áp dụng lại cho tường" bỏ — ⟳ Cập nhật tất cả ở đầu khung
  đã vẽ lại tường (dòng lệnh sau khi lưu nhắc bấm ⟳).
- Đầu tab: lỗi kiểm tra (chữ đỏ, ẩn khi không có) + một dòng mờ: "Có thay đổi chưa lưu" / "Đang dùng tiêu chuẩn gốc của tool" (ẩn khi bản vẽ đã có
  tiêu chuẩn riêng và không có gì chưa lưu).
- Bản vẽ cũ có cao tường cố định (`WallHeight.Manual`) → thẻ "Cao tường đang cố định N" + nút **Theo tầng** (bỏ cố định). Cao tường không còn là mục của
  tab (nguyên tắc 3 — sửa ở mini panel tường, spec `docs/specs/ui/README.md` bảng chuyển chỗ).

Các nhóm (Expander, không đánh số, nhớ trạng thái thu gọn):

1. **Tỷ lệ & chữ** — `Tỷ lệ  1 : [50]`, bên phải chữ mờ "Cao chữ 125" (rê chuột: "2.5 mm giấy × tỷ lệ — tag, tên cửa, số dim").
2. **Vật liệu** — hàng trên bảng: chữ mờ "N vật liệu" + icon ＋ / thùng rác. Bảng: **Mã | Tên | Hatch | Tỉ lệ** (thứ tự mã → hình → số, nguyên tắc 19);
   ô Hatch chỉ là ô hình (rê chuột = tên mẫu, bấm = bảng chọn mẫu có ảnh, mục "(không hatch)"); Tỉ lệ căn phải. **Tỉ lệ hatch đổi tỉ lệ thuận theo tỷ
   lệ bản vẽ** (`SettingsRules.HatchScaleFor`): 1:50 → 1:100 thì 200 → 400; gõ tay thì giá trị đó thành gốc. Giải thích ở chú thích rê chuột tiêu đề cột.
3. **Layer & màu** — bảng Đối tượng | Layer | Màu (ô vuông màu + số ACI, bấm → hộp chọn màu AutoCAD, Index 1–255).
4. **Ký hiệu cửa** — "N loại" + icon ＋ / thùng rác; bảng **Mã | Loại | Vẽ như** (Mã = tiền tố đánh số D-1, W-1…; Vẽ như = cửa 1 / 2 / 4 cánh, trượt,
   cửa sổ, vách kính, lỗ thủng — opening.md).
5. **Đặt tên** — mỗi loại đối tượng: tên đậm + ô Tiền tố + ô Số bắt đầu cùng hàng; Nhóm / Thứ tự / Từng cái thẳng cột (`naming-rules.md`).
6. **Ký hiệu tag** — nút chính "Thiết kế ký hiệu" (`TPA_TAG_SYMBOLS`) + 3 ô hình ký hiệu đang dùng (`TagKindRow.Preview`, nền bản vẽ, bấm = mở bảng).
7. **Khung tên** — Đơn vị thiết kế / Người vẽ, nhãn trên ô (như tab Dự án).

## Hành vi

- Sửa trên tab chỉ đổi bản nháp trong ViewModel; bấm Lưu mới ghi vào bản vẽ (qua lệnh → có UNDO).
- Số nhập sai (chữ, rỗng) → viền đỏ, không nhận giá trị.
- Đổi bản vẽ đang mở khi còn thay đổi chưa lưu → bỏ bản nháp, nạp cài đặt của bản vẽ mới (P1 không hỏi).

## Ngoài phạm vi

Màu True Color / Color Book. Chuyển "Ký hiệu cửa" sang tab Cửa (bảng chuyển chỗ trong `docs/specs/ui/README.md`) — để sau.
