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

## Giai đoạn 2 (15/12) — palette, mini panel, bảng mở rộng giống demo

Người dùng (15/12): "điều chỉnh toàn bộ tool để có được ngay giao diện đã chốt phương án C, mini palet và bảng mở rộng, yêu cầu phải giống y như đã thiết kế … làm một lượt xong hết".
Bản demo lưu ở `docs/reference/kieu-c/` (toan-bo-tool.pdf, mini-panel.pdf, bang-mo-rong.pdf). Đây là lời người dùng chốt các mục "để sau" ở điểm 8 — làm theo demo, không hỏi lại.

1. **⚙ Tiêu chuẩn**: Tỷ lệ & chữ = chip tỷ lệ (1:20 … 1:500 + Khác) + chữ thường / tiêu đề (= 2×, chỉ đọc) / chữ dim (mm giấy → "→ N trên bản vẽ"); đổi chữ dim → mọi kiểu dim
   `<tên>{tỷ lệ}` đổi Dimtxt khi Lưu. Layer + Vật liệu = ô 2 cột (nét mẫu / hatch mẫu + tên + màu), **bấm ô = gán cho đối tượng đang chọn** (`TPA_LAYER_ASSIGN` / `TPA_MATERIAL_ASSIGN`,
   chỉ pickfirst — chưa chọn thì chỉ chọn dòng để sửa), **icon hút** = bấm đối tượng → tab chọn đúng dòng (`TPA_LAYER_PICK` / `TPA_MATERIAL_PICK`); ô lọc chung; khung sửa dòng đang
   chọn ở dưới. Đặt tên: ô chèn {DA} {VITRI} {NHOM} vào mẫu tên block nhóm, quy tắc đánh số dạng hàng gọn (⋯ mở chi tiết). Khung tên bỏ khỏi ⚙ (chuyển sang Dự án).
2. **Dự án**: khối Khung tên (Đơn vị TK, Chủ trì, Thiết kế, Kiểm tra, Giai đoạn, Ngày) nằm trong thông tin dự án (`ProjectInfo.Lead / Checker / Phase / Date`); khung tên bản vẽ thêm
   hàng CHỦ TRÌ | KIỂM TRA | GIAI ĐOẠN và NGÀY (ngày riêng của bản vẽ trước, trống → ngày dự án). Template mang các ô này qua nhóm Khung tên (`TitleBlockSettings.Lead / Checker / Phase`).
   Template đã lưu: danh sách thẻ, nút Xuất / Xóa theo dòng đang chọn.
3. **Trục & Cos**: thẻ lưới / cao độ đã lưu có nút **ghim** = mẫu mặc định của Vẽ lưới / Vẽ cao độ (khóa `ToolState` sẵn có), thẻ ghim lên đầu, viền cam. Bỏ ô xem trước Bảng cao độ.
4. **Triển khai**: nút Ký hiệu tag + Khung tên vào khối Chú thích; "Mẫu cắt" (`TPA_SECTION_SYMBOL`) chỉ còn gõ lệnh; khối Ký hiệu cos giữ (thư viện ký hiệu cos — demo không vẽ
   nhưng chưa có chỗ khác). Mẫu phòng / kịch bản dạng thẻ.
5. **Xuất bản**: khối Bộ bản vẽ (Danh mục, In / PDF — chưa có lệnh, mờ, Đánh số) + danh sách bản vẽ dạng thẻ có ↑ ↓ trên tên khối, số bản vẽ đang xem màu nhấn.
   **Đối tác**: 5 ô (thêm Nạp lại), Nhật ký áp thay đổi dạng thẻ + trạng thái trống có nút Quét file đối tác. **Thống kê**: dòng nhắc "Bấm vào bảng đã đặt…" (`CommandPlacements.TabHints`).
6. **Mini panel**: thao tác Xoay / Lật / Xóa / Cập nhật lên đầu panel (`PanelHeader.Actions`, xóa = icon đỏ `Tpa.IconButton.Danger`); con mắt = `Tpa.EyeToggle`; ô số có đơn vị
   (`FieldUnit`); "Thông số" Đồng bộ | Riêng có nhãn; Tự đánh / Tự chọn = chip gạt (`Tpa.ToggleChip`); khổ giấy khung tên = dãy ô gạt A4…A0 (`Tpa.SegmentList`); đồ nội thất
   "Áp tường" Tự do | Áp tường.
7. **Bảng mở rộng**: khung bảng chung (`Tpa.Dialog.Template`, `DialogChrome.Icon` — ô icon + tên + ×), nhãn trái (`Tpa.Form.Label`), dòng nhắc chân bảng (vd. Kiểu tường "Lưu → mọi
   tường T230 vẽ lại theo kiểu mới").

Chưa làm (không có dữ liệu / lệnh phía sau, báo người dùng): ô "Dãn" (tỷ lệ nét theo layer), bộ mẫu tên đầy đủ của demo (chỉ {DA} {VITRI} {NHOM} cho tên block nhóm), In / PDF.

## Lượt 2 (15/12 tối) — một tông cam, sáng khi đang dùng

Người dùng (ảnh nhóm BẢN VẼ của tab Triển khai): "chuyển hết toàn bộ các nút của tool đồng bộ sang tone cam … toàn bộ nút cam sáng lên … chỉ sáng khi nào nút đó đang được sử
dụng / chọn", logo chuẩn như thiết kế, ⚙ Tiêu chuẩn xuống dưới Thống kê, Tỷ lệ & chữ xuống dưới Vật liệu, ô layer / vật liệu 3 cột (bỏ ô màu, nét mảnh), Ghi xref + Bộ dữ liệu
dự án thành nút thanh dọc dưới Đối tác (Ghi xref sáng cam khi có xref cần cập nhật). Thay điểm 1–2 ở trên:

- Màu nhóm (điểm 2) BỎ — mọi nhóm màu nhấn (`PaletteTones.Color` = Accent; mã nhóm giữ).
- Nút đầu nhóm nổi bật (điểm 1) BỎ — nút sáng cam khi lệnh của nó đang chạy (`TPArch.UI.Controls.TileLight` + Host `RunningCommandWatcher`, sự kiện chỉ ghi tên lệnh).
- Thanh icon dọc (điểm 5): ⚙ Tiêu chuẩn chặng Bản vẽ, ngay sau Thống kê; nút module góp dưới ô tab bằng `ITpaHost.AddRailItem` (style `Tpa.RailAction`).
- `TPA_XREF_UPDATE` rời khối Chuẩn hóa tab Vẽ (mỗi chức năng một chỗ — mục 34); icon Đồng bộ rời đầu palette.
