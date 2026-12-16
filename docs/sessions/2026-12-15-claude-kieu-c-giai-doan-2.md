# 2026-12-15 — Claude (Claude Code) — Giao diện kiểu C, giai đoạn 2 (palette + mini panel + bảng mở rộng)

## Người dùng yêu cầu

- "điều chỉnh toàn bộ tool để có được ngay giao diện đã chốt phương án C, mini palet và bảng mở rộng, yêu cầu phải giống y như đã thiết kế trong kế hoạch, làm một lượt xong hết".
- Gửi link demo + 3 PDF (Toàn bộ tool kiểu C, Mini panel, Bảng mở rộng) → lưu ở `docs/reference/kieu-c/`. Đây là lời chốt cho các mục "để sau" của giai đoạn 1 → làm theo demo, không hỏi lại.

## Đã làm

- **UI chung** (`Dark.xaml` + control): `Tpa.EyeToggle`, `Tpa.ToggleChip`, `Tpa.IconButton.Boxed / .Danger`, `Tpa.HeaderButton(.Primary)`, `Tpa.RowCard`, `Tpa.RowButton`, `Tpa.PinCard`,
  `Tpa.Pill`, `Tpa.TokenButton`, `Tpa.FilterChip`, `Tpa.Form.Label`, `Tpa.Dialog.Template`, `Tpa.SegmentToggle`, `Tpa.SegmentList`, `Tpa.ChipList`, `Tpa.InverseBool`, icon Eyedropper /
  Search; control `PanelHeader.Actions`, `FieldUnit`, `SectionTools`, `DialogChrome`. `CommandBar` thêm dòng nhắc tab (`CommandPlacements.TabHints`).
- **⚙ Tiêu chuẩn**: viết lại theo demo (chip tỷ lệ + Khác, chữ thường / tiêu đề / dim, ô lọc, layer / vật liệu 2 cột + khung sửa dòng chọn, Đặt tên có ô chèn + quy tắc gọn). Lệnh mới
  `StandardsAssignCommands` (gán / hút layer + vật liệu); Lưu đổi Dimtxt các kiểu dim khi chữ dim đổi. Tên layer trên ô bỏ "A_" (câu treo ở giai đoạn 1 — chọn bỏ cho gọn, tên đủ ở khung
  sửa + chú thích).
- **Dự án**: form nhãn trái, khối Khung tên (Core `ProjectInfo.Lead / Checker / Phase / Date`; khung bản vẽ thêm hàng CHỦ TRÌ | KIỂM TRA | GIAI ĐOẠN, NGÀY lấy ngày dự án khi bản vẽ
  trống; thuộc tính `CHU_TRI / KIEM_TRA / GIAI_DOAN` thuộc dự án), template dạng thẻ + Xuất / Xóa theo thẻ chọn; Core `ProjectTemplates` chép Khung tên dự án ↔ template.
- **Trục & Cos**: ghim thẻ lưới / cao độ (= mẫu mặc định của Vẽ lưới / Vẽ cao độ), bỏ ô xem trước Bảng cao độ (bảng vẫn mở được từ panel trục cos).
- **Triển khai**: Ký hiệu tag + Khung tên vào Chú thích; Mẫu cắt chỉ gõ lệnh; Mẫu phòng / kịch bản thẻ. **Xuất bản**: Bộ bản vẽ + danh sách thẻ ↑ ↓. **Đối tác**: Nạp lại + nhật ký
  thẻ + trạng thái trống. **Thống kê**: dòng nhắc.
- **Mini panel**: nội thất, phòng, khung tên, trục cos, dim, tag cửa, trục lưới, triển khai (cos / lanh tô / cấu kiện) — thao tác lên đầu, mắt, mm, nhãn "Thông số", chip gạt.
- **Bảng mở rộng**: khung chung + nhãn trái cho các bảng kiểu / lưới / cao độ / mã cửa / thư viện…; dòng nhắc chân bảng Kiểu tường.
- Test mới: khung tên (Chủ trì / ngày dự án / ngày riêng / đối tác sửa Chủ trì), template ↔ khung tên, bảng lệnh (nút mới + TabHints). 2341 test xanh; build 2021 + 2025 0 lỗi.

## Tự soát → đã sửa

- Lệnh gán mở đối tượng với `forceOpenOnLockedLayer = true` → layer khóa vẫn bị sửa và không bao giờ báo "bỏ qua" → đổi `false`.
- Bấm ô layer khi chưa chọn gì vẫn gửi lệnh → bước UNDO rỗng (quy tắc 20) → VM hỏi `StandardsPick.HasSelection` (module đọc pickfirst) rồi mới gửi; lệnh chỉ dùng vùng chọn sẵn, không hỏi.

## Kiểm

- Không chạy AutoCAD (AutoCAD của người dùng đang mở). **Chưa thử trong AutoCAD**: F 1764–1785.

## Chưa làm / lệch demo

- Ô "Dãn" (tỷ lệ nét theo layer — chưa có dữ liệu), bộ mẫu tên đầy đủ ({TANG}, {SO}… — chỉ {DA} {VITRI} {NHOM} cho tên block nhóm), In / PDF (chưa có lệnh, nút mờ).
- Khối Ký hiệu cos (thư viện ký hiệu cos) vẫn ở Triển khai — demo không vẽ nhưng chưa có chỗ khác.
- Kiểu tường / cột "Thông số Đồng bộ | Riêng" và dầm "Đáy dầm / Theo sàn" của demo chưa có dữ liệu phía sau — giữ panel cũ.

## Lượt 3 (cùng ngày, theo ảnh người dùng)

- Yêu cầu: "chuyển hết toàn bộ các nút của tool đồng bộ sang tone cam … chỉ sáng khi nào nút đó đang được sử dụng / chọn", logo chuẩn như thiết kế, ⚙ Tiêu chuẩn xuống dưới
  Thống kê, Tỷ lệ & chữ xuống dưới Vật liệu, ô layer 3 cột bỏ ô màu + nét mảnh, vật liệu 3 cột, Ghi xref + Bộ dữ liệu dự án thành nút thanh dọc dưới Đối tác.
- Làm: `PaletteTones.Color` → màu nhấn (test `Every_Tone_Is_The_Theme_Accent`); `TPArch.UI.Controls.TileLight` (lệnh đang chạy → `IsLit`) + Host `Palette/RunningCommandWatcher`;
  `Tpa.CommandTile` sáng theo `IsLit` / Tag, `Tpa.TabTile.Lead` thôi nổi bật; XAML tile gắn `c:TileLight.Command`; logo vẽ lại theo số đo PDF (xuất trang PDF bằng
  Windows.Data.Pdf, so ảnh WPF vẽ thử); `ITpaHost.AddRailItem` + `ShellViewModel.RailItems` + style `Tpa.RailAction`; `ShareChip` thành nút thanh dọc (danh sách mở sang phải),
  `XrefRailButton` mới; `TPA_XREF_UPDATE` rời tab Vẽ (`Elsewhere` = Thanh icon dọc). Test 2370, build 2021 + 2025. Chưa thử AutoCAD: F 1786–1792.

## Lượt 4 (cùng ngày, 3 ảnh người dùng)

- Yêu cầu: "LOGO CHƯA CÓ CHỮ TP Arch như trong thiết kế", "phần giao diện lưới trục và cao độ chưa đúng với ảnh thiết kế", tab ⚙ Tiêu chuẩn "bỏ phần mô tả này đi" (dòng mô tả,
  "Đang dùng tiêu chuẩn gốc của tool", gợi ý gán), "nét demo layer dày hơn chút".
- Gốc lỗi chữ "TP Arch": DataTrigger `HasHeaderItems` ẩn chữ khi module có thứ gắn đầu khung (chip cập nhật, thanh sửa block, chuẩn hóa — luôn đăng ký dù đang ẩn) → bỏ trigger,
  đầu khung thành Grid: logo · "TP Arch" (rút "…") · thứ module gắn · icon.
- Thẻ lưới / cao độ: `GridPreview.RenderCard` + `ElevationPreview.RenderCard` (vẽ theo điểm ảnh 66 × 46; đầu có bóng lấy từ `GridLayout` với `BubbleRadius` > 0 — mặc định 0 thì không
  ghi bóng nên quạt từng ra bóng ở tâm); Core `GridTable.CardSummary`, `PersonalLevelLibrary.CardSummary` (+ test); tên 13 thường, tóm tắt 12 một dòng (`Tpa.Text.Muted` tự xuống
  dòng nên phải NoWrap). Kiểm bằng ảnh WPF vẽ thử 7 mẫu lưới + 4 bộ cao độ (so ảnh cắt từ PDF thiết kế).
- Test 2373, build 2021 + 2025. Chưa thử AutoCAD: F 1793–1796.

## Lượt 5 (ảnh thanh icon dọc)

- Yêu cầu: icon Tiêu chuẩn "đổi thành icon khác dễ nhận biết đúng chức năng"; "dời 2 nút này xuống dưới" (Bộ dữ liệu dự án, Ghi xref); ô "?" đáy "đổi thành icon bánh răng".
- Làm: `ShellIcons` "standards" = chồng layer, "help" = bánh răng (vẽ thử ảnh WPF); `TpaShell.xaml` RailItems dock dưới, trên ô đáy. Test 2373, build 2021 + 2025. Chưa thử: F 1797.

## Lượt 6 (ảnh tab Xuất bản: "giảm độ ám cam nâu này của tool xuống 1 chút")

- Đo ảnh: nền palette #232323 (xám trung tính) cạnh nền AutoCAD #2E3440 (xanh xám) → trông ấm / nâu; ô icon cam pha 14 % (#493530) làm nâu thêm.
- Làm: theme Tối nghiêng lạnh vài đơn vị (Background #222326, Rail #1B1C1F, Surface #2D2E32, SurfaceAlt #37383D, Overlay #434449, Border #46474D, AccentSoft #33292A);
  `PaletteTones.Soft` 14 % → 10 %. Bảng màu design-system 1.1 cập nhật. Test 2373 (gồm độ tương phản), build 2021 + 2025. Chưa thử: F 1798.
- Cùng lượt (ảnh tab Vẽ: "chuyển màu chữ ở cấp độ này thành trắng"): tên nhóm = `Tpa.Text` ở MỌI chỗ — `Collapse.GroupCaption` (CommandBar, `PanelMore`; bỏ tham số màu nhóm)
  + template `Tpa.Section`. F 1799.
