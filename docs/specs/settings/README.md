# Specs — tab Cài đặt (module Settings + hạ tầng TPArch.Standards)

Ảnh mẫu: `docs/reference/sxcad-ui/05-cai-dat.png`. Quyết định lưu trữ: ADR-0005. Mặc định: `standards/*.json`.

| Spec (Đã duyệt) | Giai đoạn | Nội dung |
| --- | --- | --- |
| [settings-data.md](settings-data.md) | P1 | Kiểu ProjectSettings (tỷ lệ, cao chữ, cao độ, vật liệu, loại cửa, layer); quy tắc tính chiều cao tường / cao chữ / đáy dầm (Core + test); đọc mặc định + lưu NOD `TPA_SETTINGS` |
| [settings-tab.md](settings-tab.md) | P1 | Giao diện 4 nhóm: Tỷ lệ; bảng Vật liệu (bấm ô Ký hiệu để gõ, bấm ô Hatch → hộp chọn mẫu hatch AutoCAD) + Thêm / Xóa dòng; bảng Loại cửa + Thêm / Xóa; Chiều cao tường (tự tính / nhập tay); bảng Layer & màu (bấm ô màu → hộp chọn màu AutoCAD) |
| [naming-rules.md](naming-rules.md) | P1 | Quy tắc đặt tên do người dùng thiết lập, theo từng loại đối tượng (tường, cửa, cấu kiện): tiền tố, số bắt đầu, cách nhóm (cùng kích thước chung tên / mỗi cái một tên), thứ tự đánh số (vị trí / kích thước / thứ tự chọn), định dạng số trong nhóm (`{ten}.{n}`), giữ tên đã khóa |
| [settings-apply.md](settings-apply.md) | P1 | Tạo layer theo cài đặt; "áp dụng lại" cho đối tượng đã vẽ khi đổi layer / màu / hatch |

## Giá trị mẫu từ palette gốc

- Tỷ lệ 1:50 → cao chữ 125.
- Vật liệu (bảng hatch công ty, 07/11 — `standards/materials.json`): Tường gạch (TG, ANSI31), Tường chịu lửa (TCL, ANSI38), BTCT (BT-01), BT lót (GOST_GLASS), Đá (GRAVEL), Tấm tường / panel (TT, không hatch),
  Thảm cỏ (CROSS), Đất tự nhiên (HOUND), Lớp tôn nền (DOTS), Gỗ (WOOD7), Gỗ cắt qua (WOOD2), Tôn sóng (ANSI33), Tôn giả ngói (PLAST), Ngói (AR-RSHKE) + vữa / gạch lát / thạch cao.
  Mỗi vật liệu có **mật độ** (khoảng nét khi in, mm); tỉ lệ hatch tự tính theo tỷ lệ bản vẽ (ADR-0018).
- Loại cửa: Cửa sổ W, Vách kính VK, Ô thủng OT, Cửa thép CT, Cửa gỗ CG (+ Cửa đi D theo ghi chú D-1).
- Cao độ chân tường 0, sàn trên 3600, cao dầm 400 → chiều cao tường 3200.
- 11 layer: tim tường 8, mép tường 32, trát trong 4, trát ngoài 6, hatch nền 8, ghi chú 3, cửa 2, ghi chú cửa 2, cột 1, text 7, dim 8.
