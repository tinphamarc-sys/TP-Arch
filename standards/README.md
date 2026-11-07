# Thư viện tiêu chuẩn (JSON)

Giá trị MẶC ĐỊNH của tab Cài đặt (ảnh mẫu: `docs/reference/sxcad-ui/05-cai-dat.png`). Đổi được mà không cần build lại.
Khi người dùng sửa trong tab Cài đặt, bản sửa được lưu VÀO BẢN VẼ (ADR-0005), nên mỗi bản vẽ mang theo cài đặt của nó.

| File | Nội dung |
| --- | --- |
| `project-defaults.json` | Tỷ lệ bản vẽ, cao chữ trên giấy, cao độ sàn / chân tường / cao dầm, chiều cao tường nhập tay |
| `materials.json` | Vật liệu theo bảng hatch công ty: tên, ký hiệu (TG, BTCT, TCL...), mẫu hatch, mật độ `hatchSpacing` (mm khi in — tỉ lệ tự tính, ADR-0018) |
| `door-types.json` | Loại cửa + ký hiệu đánh số (D, W, VK, OT, CT, CG) + kiểu vẽ (cửa 1 / 2 cánh, trượt, cửa sổ, vách kính, lỗ thủng) |
| `layers.json` | Bảng layer công ty (07/11): layer `A_*` cho từng loại đối tượng + màu ACI / RGB, kiểu nét, độ dày nét, độ trong suốt |
| `naming.json` | Quy tắc đặt tên mặc định (tường T1, T2… / T4.1; cửa theo ký hiệu loại) — người dùng sửa ở tab Cài đặt |

Ký hiệu và hatch của vật liệu do người dùng chọn trong tab Cài đặt (bấm vào ô). "Tấm tường / panel" để trống hatch cho người dùng tự chọn.
Mẫu riêng công ty (BT-01, WOOD7, WOOD2) phải có file .pat trên máy — thiếu thì cài ở bảng chọn hatch › Thêm thư viện.
