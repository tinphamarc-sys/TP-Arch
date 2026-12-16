# Specs — tab Cài đặt (module Settings + hạ tầng TPArch.Standards)

Ảnh mẫu: `docs/reference/sxcad-ui/05-cai-dat.png`. Quyết định lưu trữ: ADR-0005 → từ 16/12 ADR-0031 (bộ tiêu chuẩn chung trong thư mục TP Arch, không lưu trong bản vẽ). Mặc định: `standards/*.json`.

| Spec (Đã duyệt) | Giai đoạn | Nội dung |
| --- | --- | --- |
| [settings-data.md](settings-data.md) | P1 | Kiểu ProjectSettings (tỷ lệ, cao chữ, cao độ, vật liệu, loại cửa, layer); quy tắc tính chiều cao tường / cao chữ / đáy dầm (Core + test); đọc mặc định + lưu NOD `TPA_SETTINGS` |
| [settings-tab.md](settings-tab.md) | P1 | Giao diện 4 nhóm: Tỷ lệ; bảng Vật liệu (bấm ô Ký hiệu để gõ, bấm ô Hatch → hộp chọn mẫu hatch AutoCAD) + Thêm / Xóa dòng; bảng Loại cửa + Thêm / Xóa; Chiều cao tường (tự tính / nhập tay); bảng Layer & màu (bấm ô màu → hộp chọn màu AutoCAD) |
| [naming-rules.md](naming-rules.md) | P1 | Quy tắc đặt tên do người dùng thiết lập, theo từng loại đối tượng (tường, cửa, cấu kiện): tiền tố, số bắt đầu, cách nhóm (cùng kích thước chung tên / mỗi cái một tên), thứ tự đánh số (vị trí / kích thước / thứ tự chọn), định dạng số trong nhóm (`{ten}.{n}`), giữ tên đã khóa |
| [settings-apply.md](settings-apply.md) | P1 | Tạo layer theo cài đặt; "áp dụng lại" cho đối tượng đã vẽ khi đổi layer / màu / hatch |
| [tp-arch-folder.md](tp-arch-folder.md) | 16/12 | Thư mục TP Arch (cây Thư viện / Tiêu chuẩn / Mẫu / Thiết lập, đổi ở tab Thiết lập, chép dữ liệu cũ) + bộ tiêu chuẩn CHUNG (Lưu / Nạp / Lưu thành bộ mới, bản vẽ khác tự theo) — ADR-0031 |

## Giá trị mẫu từ palette gốc

- Tỷ lệ 1:50 → cao chữ 125.
- Vật liệu (bảng hatch công ty, 07/11 — `standards/materials.json`): Tường gạch (TG, ANSI31), Tường chịu lửa (TCL, ANSI38), BTCT (BT-01), BT lót (GOST_GLASS), Đá (GRAVEL), Tấm tường / panel (TT, không hatch),
  Thảm cỏ (CROSS), Đất tự nhiên (HOUND), Lớp tôn nền (DOTS), Gỗ (WOOD7), Gỗ cắt qua (WOOD2), Tôn sóng (ANSI33), Tôn giả ngói (PLAST), Ngói (AR-RSHKE) + vữa / gạch lát / thạch cao.
  Mỗi vật liệu có **mật độ** (khoảng nét khi in, mm); tỉ lệ hatch tự tính theo tỷ lệ bản vẽ (ADR-0018).
- Loại cửa: Cửa sổ W, Vách kính VK, Ô thủng OT, Cửa thép CT, Cửa gỗ CG (+ Cửa đi D theo ghi chú D-1).
- Cao độ chân tường 0, sàn trên 3600, cao dầm 400 → chiều cao tường 3200.
- Layer theo bảng layer công ty (07/11, `standards/layers.json`; mỗi layer có màu ACI / RGB, kiểu nét, độ dày nét, độ trong suốt):
  tường → A_Wall (4, 0.35); tường BTCT + cột → A_structure wall (đỏ, 0.35); dầm + sàn → A_Structure slab (6, 0.35); trục / tim tường → A_Grid (251, ISO04W100,
  0.05); trát → A_illustrator (149, 0.05); hatch → A_Hatch (251, 0.05, 20 %); tag tường / cửa / phòng → A_Symbol (56, 0.09); cửa → A_Door and Window (5, 0.09);
  chữ → A_Text (2, 0.09); dim → A_Dim (9, 0.09); nội thất → A_Furniture (251, 0.09, 20 %); khung tên → A_Khung tên (7, 0.25); triển khai: nét thấy → A_Seen
  (7, 0.15), nét khuất → A_Hidden Line (251, ISO02W100, 0.05). Tạo sẵn để vẽ tay: A_Border (RGB 179,89,0, ISO05W100, 0.50), A_Setback Line (12, DASHED, 0.50),
  A_Elec (13), A_Green (103, 20 %), A_Water (151, DASHDOT, 0.20), A_Wood (36).
