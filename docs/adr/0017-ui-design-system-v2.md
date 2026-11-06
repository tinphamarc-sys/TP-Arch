# ADR-0017: Quy chuẩn UI v2 — token, control dùng chung, phản hồi trong palette

Trạng thái: Đã chốt (2026-11-06, người dùng xem demo và duyệt "lưu quy chuẩn + thay đổi toàn diện, giao 1 đợt, có hiệu ứng nhẹ"). Bổ sung ADR-0007 (bố cục / màu),
không thay. Spec `docs/specs/ui/design-system.md`.

## Bối cảnh

Giao diện đã có nền tốt (ADR-0007, AGENTS 1–22) nhưng khảo sát 06/11 thấy: 384 chú thích rê chuột trắng của Windows, ô tick hệ thống, không có viền bàn phím, ba kiểu chân
bảng, style chép lại trong ~25 file, màu xem trước viết tay, ~290 thông báo chỉ ở dòng lệnh (dễ trôi), không có tiến độ cho lệnh lâu, tab trống trắng trơn, người mới không biết
bắt đầu. Người dùng muốn một chuẩn chuyên nghiệp mà mọi chức năng sau bám theo.

## Quyết định

1. **Một nguồn màu**: Core `ThemeColors` (có test độ tương phản WCAG) → `TpaPalette` → key `Tpa.*`. Thêm nền cấp 3 `Overlay`, màu `Info` + nền dịu `*Soft` cho màu báo.
   Ô xem trước giữ tối (`Tpa.Preview.*`, `PreviewColors`).
2. **Một file theme** `Dark.xaml` (không tách — tránh lỗi thứ tự StaticResource giữa các dictionary): token chữ / khoảng cách / bo góc, style ngầm ToolTip / CheckBox /
   RadioButton / ProgressBar (chỉ trong dictionary merge vào view, không lên Application → không đổi ribbon AutoCAD), style dùng chung thay bản chép (file cũ giữ key cũ
   trỏ `BasedOn` bản chung — không đổi chỗ dùng).
3. **Control dùng chung** trong `TPArch.UI.Controls`: `EmptyState`, `HintBar` (nhớ trong state.json), `FieldError`, `Motion`; chân bảng = style `Tpa.Dialog.Footer`.
4. **Phản hồi trong palette**: `TPArch.UI.Feedback.Toasts` (quy tắc ở Core `ToastBook`, có test) ở đáy khung palette; dòng lệnh vẫn in như cũ. Lệnh dài dùng
   `CadProgress` (thanh trạng thái AutoCAD) vì lệnh đồng bộ chặn palette vẽ lại — KHÔNG DoEvents.
5. **Ngữ cảnh + chọn nhiều + quy trình**: dòng ngữ cảnh dưới tên tab lấy từ tiêu đề mini panel; Host đếm loại trong vùng chọn (`SelectionCensus`, Core `SelectionMix`) → chip
   "Chỉ chọn" + lệnh `TPA_SELECT_ONLY` (NoUndoMarker); tab Dự án có quy trình 8 bước (Core `WorkflowProgress`, đếm chỉ đọc khi tab hiện); bảng "Có gì mới" một lần sau
   khi cài (Core `ReleaseNotesGate`). Thêm `ITpaHost.ShowPaletteTab`.
6. **Lưới an toàn**: test `XamlResourceTests` (chạy trên CI Linux) chặn key resource thiếu, StaticResource tới trước trong Dark.xaml, brush palette dùng StaticResource, màu hex
   trong view.
7. **Chuyển động** 100–150 ms (chuyển tab, thông báo), tắt theo Windows / Remote Desktop.

## Hệ quả

- Giao diện mới phải theo `docs/specs/ui/design-system.md` + AGENTS 23–28; agent `ui-reviewer` soát trước khi commit; template module + skill có bước UI v2.
- Style ngầm CheckBox / Radio đổi mọi ô tick không có style riêng (kể cả mini panel) — chủ đích. Style riêng không `BasedOn` sẽ mất template mới → phải `BasedOn Tpa.CheckBox`.
- XAML vẫn chỉ biên dịch được trên Windows (check `release` của PR); máy chủ Linux chỉ biên dịch C# với lớp giả + test XAML bằng chữ.
- Để sau: ô phím dưới icon mini panel, bảng dữ liệu lọc / sắp xếp, gộp `ShellIcons` vào XAML.
