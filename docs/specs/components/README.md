# Specs — module Components (tab "Cấu kiện" + "Khối lượng CK")

Ảnh mẫu: `docs/reference/sxcad-ui/03-cau-kien.png`, `04-khoi-luong-ck.png`. Phạm vi: đối tượng kiến trúc + khối lượng dự toán;
KHÔNG bố trí thép, KHÔNG tính toán kết cấu.

| Spec | Giai đoạn | Nội dung |
| --- | --- | --- |
| columns.md | **R3a** | Kiểu cột có tên, đặt cột hút giao trục / quét cả lưới, mini panel sửa cột, cao theo tầng, khối lượng bê tông / ván khuôn cột — **làm trước theo ADR-0007** |
| beams.md | **R3b** | Kiểu dầm có tên, vẽ dầm hút giao trục / tâm cột, dầm theo nhịp lưới, nét đứt, trim giao dầm–dầm / dầm–cột tự động, mini panel sửa dầm, thông thủy + khối lượng |
| slabs.md | **R3c** | Kiểu sàn có tên, bấm trong vùng tường kín → sàn (vùng nhỏ nhất từ tim tường + trục dầm), polyline kín → sàn, nhãn S1 · S120 · cos, mini panel sửa sàn, diện tích / bê tông |
| lintels.md | **R3d** | Lanh tô tự tính theo cửa (thiết lập cao / gối / bê tông), bảng thống kê cấu kiện cột / dầm / sàn / lanh tô (BT, VK; dầm trừ cột, dầm chính, sàn) tự cập nhật |
| component-data.md | P3 | Loại: Dầm, Cột, Vách, Lanh tô, Giằng; tên, chiều cao, rộng, dày sàn, "trừ sàn khi tính bê tông dầm", căn lề (tim / mép), layer + màu |
| component-draw.md | P3 | Vẽ cấu kiện (pline có jig theo căn lề, như tường); Chuyển pline → cấu kiện |
| column-wall.md | P3 | Cột / vách: mở lỗ thủng vách, sửa / xóa lỗ vách, ghi chú cột / vách |
| beam-lintel.md | P3 | Dầm / lanh tô / giằng: đáy dầm = cao độ sàn trên − cao dầm; trim giao dầm; đồng bộ lanh tô / giằng khi sửa tường (lanh tô đi theo lỗ mở) |
| component-library.md | P3 | **Thư viện cấu kiện** người dùng tạo sẵn (lanh tô cửa, móng, đà kiềng, giằng móng, ô văng…): mỗi mẫu = hình (block) + thông tin (loại, tên, kích thước mặc định, cách tính khối lượng, layer); tạo mẫu từ đối tượng đang chọn, sửa, xóa, chia sẻ giữa các dự án; lệnh `TPA_COMPONENT_PLACE` đặt mẫu với BxH + cao độ đáy; cấu kiện đã đặt vào thống kê, Excel, 3D |
| visibility.md | P3 | Ẩn / hiện cấu kiện, tắt line nối, tìm cấu kiện |
| component-edit.md | P3 | Chọn sửa (click thân / mép / tag → nạp thông số), cập nhật, xóa, thống kê nhanh |
| quick-qto.md | P3 | Tab Khối lượng CK: loại, tên, cao; Rectangle, Vẽ Pline, Chuyển đổi, Copy đối tượng, Copy dạng Rectangle |
| quantities.md | P3–P4 | Bê tông (trừ giao dầm–dầm, trừ sàn nếu chọn); ván khuôn dầm = 2 × (cao − dày sàn) + đáy, trừ chỗ tường / cột đỡ; cột / vách |

## Giao diện tab Cấu kiện + bảng kiểu (làm lại 29/10 — người dùng: "thiết kế đẳng cấp theo quy tắc chung", mẫu tab Tường / AGENTS.md mục 11 · 19)

- Mỗi nhóm (Cột / Dầm / Sàn / Thống kê & lanh tô) MỘT nút chính cam có icon (Đặt cột / Vẽ dầm / Tạo sàn / Bảng thống kê); nút phụ xám có icon (Theo lưới,
  Kiểu cột / dầm / sàn, Lanh tô). Cách thao tác (phím X / T / L / P…) nằm trong chú thích rê chuột của nút — bỏ các đoạn chữ dài dưới danh sách.
- Danh sách kiểu: mã → **hình tiết diện thu nhỏ** (`Views/SectionSwatch`: cột chữ nhật / tròn, dầm b × h đúng tỷ lệ, sàn = dải dày theo tỷ lệ) → kích thước;
  mô tả khi rê chuột; bấm = dùng kiểu, nhấp đúp = sửa kiểu; khung viền đủ 4 cạnh; tiêu đề nhỏ KIỂU CỘT / DẦM / SÀN.
- Bảng Kiểu cột / dầm / sàn: tiêu đề "Kiểu trong bản vẽ" + icon Kiểu mới / Xóa (thay hai nút chữ ở đáy); mỗi dòng có hình tiết diện; nhãn ô mờ thẳng cột; ô
  xem trước khung viền, chú thích một dòng (giải thích dài vào chú thích rê chuột); bảng sàn có hình mặt cắt bản sàn; chân bảng Hủy + **Lưu** (nút chính có icon).
  Bảng Lanh tô cùng chân bảng.
