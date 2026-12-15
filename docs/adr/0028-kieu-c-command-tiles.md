# ADR-0028: Giao diện kiểu C — nút lệnh chữ nhật có ô icon màu nhóm, tên nhóm màu, logo compa

Trạng thái: Chấp nhận (2026-12-15, người dùng duyệt demo "kiểu C, mini panel, bảng mở rộng" sau ~60 lượt chỉnh demo). Bổ sung ADR-0017 (Quy chuẩn UI v2), giữ ADR-0025.
Spec: `docs/specs/ui/design-system.md` mục 9. Demo đã duyệt: artifact "Toàn bộ tool (kiểu C)" / "Mini panel" / "Bảng mở rộng" (15/12).

## Bối cảnh

Người dùng (15/12): "các nút này đang bị nhỏ, và kém nổi bật … có thể nút hình chữ nhật, ngoài icon nên có thêm tên ngắn gọn cỡ 2 chữ … nên mix màu nhấn của các nút".
Nút icon 28 × 28 trơn của V2 (hàng "TÊN | icon icon") khó đoán, mọi nhóm cùng một màu. Người dùng thử demo nhiều phương án (vuông / chữ nhật, 3–6 cột, cỡ chữ, màu
từng nhóm, logo, thứ tự tab) rồi chốt "kiểu C".

## Quyết định

1. **Nút lệnh** = chữ nhật bo 8, cao 36, 3 cột (`TileGrid` tự còn 2 cột khi palette hẹp — palette tối thiểu 300 px không đủ chỗ chữ cho 3 cột); trái là ô icon 24 × 22 tô nhạt màu nhóm (icon 17 px màu nhóm), phải là chữ ngắn ≤ 2 chữ đậm 11,5 màu chữ thường; icon
   thẳng cột. Nút ĐẦU mỗi nhóm nền + viền nhạt màu nhóm (nổi bật việc hay dùng). Rê chuột: viền màu nhóm. Hàng Sửa của tab Vẽ: nút nhỏ 4 cột (cao 30), không nút nổi bật, xuống CUỐI tab.
2. **Màu nhóm là token theo theme** (Core `PaletteTones` → `TpaPalette.Tone(tone, Main|Soft|Line)`; nền dịu = pha màu nhóm với Surface 14 % / 40 %). Tab Vẽ: Tường xanh ngọc,
   Cửa xanh dương, Kết cấu đỏ, Nội thất xanh lá, Trần tím, Chuẩn hóa vàng, Sửa xám. Tab khác: màu nhấn cam (Triển khai: Chú thích xanh ngọc, 3D tím). Test: chữ màu nhóm ≥ 4,5:1
   trên nền mọi theme. View không viết hex — XAML dùng `Tpa.TabTile` / `Tpa.TileChip` / `Tpa.TileIcon` / `Tpa.TileText` + key `Tpa.Tone.Accent.Soft/Line`.
3. **Tên nhóm** = chữ hoa đậm 11 px theo màu nhóm + vạch mảnh + mũi tên ▾ bên phải; nhóm nào cũng thu gọn được, nhớ trên máy (`Collapse.Header`; `Tpa.Section` cùng kiểu, bỏ
   khung thẻ). "Nâng cao" của mini panel cùng kiểu (màu nhấn).
4. Chữ trên nút tách khỏi tên lệnh: `CommandButton.Label` (ngắn) — tên đầy đủ vẫn ở chú thích rê chuột "Tên · gõ tắt". Test chặn nhãn > 2 chữ / > 10 ký tự.
5. **Thanh icon dọc**: ⚙ Tiêu chuẩn ngay sau Dự án (chặng Thiết lập), Trợ giúp ở đáy; icon thanh dọc giữ kiểu cũ. Tên tab có icon tab màu nhấn đứng trước.
6. **Đầu palette**: logo compa ghép T + A (gạch T + chân kim cam, chân bút trắng có ngòi, cung nét đứt) + "TP" đậm + "Arch" màu nhấn, 17 px; đầu khung cao 48.
7. **Mini panel**: nền Surface, icon trong ô cam nhạt 28 × 26, tên đậm 13; nút gạt đang bật = cam đặc chữ tối (đã là `Tpa.Segment` — người dùng duyệt sau khi thử "màu đặc").
   Ngoại lệ có chủ ý của quy tắc 19 ("cam đặc chỉ cho MỘT nút chính"): ô gạt ĐANG CHỌN được cam đặc — nút chính vẫn là nút duy nhất cam đặc trong một hàng nút lệnh.
8. Đổi DIỆN MẠO, không đổi lệnh / logic (giai đoạn 1). Các thay đổi chức năng trong demo (hút / gán layer + vật liệu, tỷ lệ tự đổi thông số, Đặt tên theo mẫu, ghim "hệ chung",
   thông tin khung tên ở tab Dự án, nút Ký hiệu / Khung tên ở Chú thích, bỏ Bảng cao độ) làm sau theo từng spec, hỏi người dùng từng câu trước.

## Hệ quả

- Module mới thêm nút: chỉ một dòng `CommandPlacements` (kèm `label` nếu tên dài, `tone` khi tạo nhóm mới) — Host tự dựng nút kiểu C.
- Thêm loại màu nhóm: một mã trong `PaletteTones` + màu theo theme (test tương phản tự chạy).
- Icon mới vẽ cho demo vào `Dark.xaml` (Wall, Door, Beam, Slab, Room, Furniture, Grid, Axis, Merge, Explode, trần, WallGrid, DoorCode, ApplyCeiling, ScanGrid, TitleBlock, Print…).
