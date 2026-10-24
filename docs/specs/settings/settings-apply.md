# Áp dụng cài đặt vào bản vẽ

Trạng thái: Đã duyệt · Giai đoạn: P1 · Lệnh: `TPA_SETTINGS_SAVE` (layer), `TPA_WALL_REGEN` (vẽ lại tường)

1. Khi lưu cài đặt: tạo layer chưa có; layer đã có thì đặt lại màu theo cài đặt. Không xóa, không đổi tên layer cũ.
2. Tường lưu `materialId` + `heightMode`. Lệnh **Áp dụng lại cho tường** (`TPA_WALL_REGEN`, nút ở tab Cài đặt):
   - tường `heightMode = auto` → tính lại chiều cao theo cao độ mới;
   - vẽ lại toàn bộ tường trong bản vẽ: layer, màu, mẫu / tỉ lệ hatch theo cài đặt hiện tại.
   - Dòng lệnh: "TP-Arch: đã vẽ lại N tường." Có UNDO một bước.
3. Tường có `materialId` không còn trong danh sách vật liệu → vẽ không hatch, cảnh báo một dòng (không lỗi).
