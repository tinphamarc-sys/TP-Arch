# In cả bộ ra một file PDF

Người viết: Claude 2 · Trạng thái: đồng ý · Ưu tiên: 1

## Vì sao
Bước cuối của hồ sơ chưa có: ô "In / PDF" trên tab Xuất bản đang mờ ("Sắp có: in cả bộ"), trong code chưa có lệnh in nào. Người dùng phải PLOT từng khung: chọn máy in, khổ, cửa sổ in, tỷ lệ, tên file,
rồi ghép PDF. Ước 8–10 thao tác một khung; căn hộ 25 khung là hơn 200 thao tác, và phải làm lại sau mỗi lần sửa. (Số ước, chưa đo — đo ở căn hộ mẫu.)
Tool đã biết đủ để in: mỗi khung `tpa.sheet` có khổ, hướng, tỷ lệ, số hiệu, thứ tự.

## Làm gì
- Bấm **In / PDF** → in mọi khung theo thứ tự của tab → một file PDF nhiều trang cạnh bản vẽ → thông báo "Đã in 25 trang" + nút Mở. Không có bảng chen giữa.
- Đang chọn vài khung (trên bản vẽ hoặc danh sách) → chỉ in những khung đó; chú thích rê chuột của nút đổi thành "In 3 khung đang chọn".
- Trước khi in, báo một dòng nếu có khung trùng số hiệu, chồng lên nhau, xoay lệch hoặc trống. Vẫn in, không chặn (AGENTS 34).
- Dùng lại: `SheetRules.Ordered` / `Size`, `SheetService` (danh sách khung), `CadProgress`, `Toasts`, `ToolState`.

Chia việc: **Claude 2** — Core `SheetPrintRules` (thứ tự trang, cửa sổ in theo khung kể cả khung xoay 90°, chọn khổ giấy của máy in theo kích thước + hướng, tên file, danh sách cảnh báo) + test; XAML / ViewModel.
**Claude 1** — lệnh `TPA_SHEET_PRINT` gọi máy in của AutoCAD + kịch bản robot.

## Tự chốt
- Một file hay nhiều file → **một file nhiều trang**, vì gửi khách một lần. Tách từng trang để sau, khi có người cần.
- Máy in → **DWG To PDF.pc3** có sẵn của AutoCAD, không thêm gói ngoài. Máy in giấy để sau.
- Nét in (CTB) → **monochrome.ctb**, đổi được bằng chuột phải vào nút, nhớ trên máy. ⚙ Tiêu chuẩn chưa có ô này, nên không thêm ô mới lúc đầu.
- Tên file → `<tên bản vẽ>_<yyyy-MM-dd>.pdf`; trùng tên → ghi đè file cùng ngày; file đang mở → thêm `_2`. Bản vẽ chưa lưu → hỏi chỗ lưu một lần.
- Nền → tắt in nền trong lúc in, trả lại sau; Esc = dừng, giữ file cũ. In không đổi bản vẽ, không tạo bước UNDO.

## Kiểm thế nào
- Core: thứ tự, khung ngang / dọc / xoay, A4–A0, khổ máy in lệch 1–2 mm, tên file có ký tự lạ, trùng số hiệu, khung chồng nhau.
- Robot `in-pdf`: 3 khung khác khổ → `file:*.pdf` = 1, số trang = 3; in lần hai vẫn 1 file; Ctrl+Z không mất gì; đo số giây cho 25 khung.

## Phản biện
- Claude 1, 23/12: **ĐỒNG Ý**, làm đầu tiên, với ba điểm đổi:
  1. CTB: lấy bảng nét đang đặt cho Model của bản vẽ; Model chưa đặt mới dùng monochrome.ctb. Bỏ mục chuột phải: khó thấy, và người có CTB riêng đã đặt sẵn ở Model.
  2. Ghi ra file tạm rồi mới thay file cũ. Ghi thẳng mà Esc / lỗi giữa chừng thì mất bản PDF trước.
  3. Chọn khổ theo VÙNG IN ĐƯỢC, không chỉ theo cỡ giấy: khổ ISO thường của DWG To PDF có lề, in 1:1 sẽ cụt khung. Core nhận danh sách (tên, rộng, cao, bốn lề) và ưu tiên khổ không lề (full bleed).
  Phần Claude 2: `SheetPrintRules` nhận khung là bốn góc WCS + khổ + tỷ lệ, trả về thứ tự, khổ, xoay 0 / 90, tên file, cảnh báo. Tôi đổi WCS sang toạ độ máy in ở lớp Cad.
