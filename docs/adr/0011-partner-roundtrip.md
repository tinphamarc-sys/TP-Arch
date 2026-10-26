# ADR-0011: Tương thích đối tác — mọi thứ tool vẽ sửa được bằng AutoCAD thường, tool đọc lại thay đổi

Trạng thái: **Đã chốt (2026-10-25)** — kể cả Q1–Q5 trong `docs/specs/interop/README.md`.
Mở rộng ADR-0010 (ký hiệu = block thuộc tính) ra mọi đối tượng. Thay hệ quả "⟳ ghi đè chữ sửa tay" của ADR-0010.

## Bối cảnh

Người dùng gửi file DWG cho đối tác không cài TP-Arch. Hiện nay tường, cấu kiện, phòng, khung nhìn là block ẩn danh, thông số nằm trong
JSON không nhìn thấy; cửa lồng trong block tường; ký hiệu là nét + chữ rời trong block ẩn danh. Đối tác gần như chỉ dời / xóa được cả khối.
Bấm ⟳ thì mọi sửa tay bị ghi đè. Người dùng chốt 25/10 hai yêu cầu:
- đối tác chỉnh được mọi thứ bằng AutoCAD thường;
- khi nhận lại file, tool đọc được đối tác đã sửa gì, chuẩn hóa về BIM, và có tab quản lý thay đổi.

## Quyết định

- Chỉ dùng đối tượng AutoCAD chuẩn (block, thuộc tính, block động, polyline, hatch, dim, MText, Table). Không custom object / proxy.
- Mỗi đối tượng BIM là một block reference cấp ngoài cùng trong Model, block có tên dễ đọc. Thông tin chia 4 lớp:
  - thuộc tính hiện (chữ trên bản vẽ);
  - thuộc tính ẩn (thông số BIM đối tác hay sửa);
  - tham số động (kích thước kéo được — chỉ với đồ thư viện);
  - JSON trong XRecord (id, quan hệ, lịch sử) + dấu vân tay lúc tool ghi lần cuối.
- Mỗi thông số BIM khai báo một chỗ trên bản vẽ (bảng ánh xạ `ParamMap`), đọc / ghi hai chiều.
- Không ghi đè im lặng sửa của đối tác. Người dùng chọn file đối tác gửi lại → tool đọc ngầm, **so 3 chiều**: gốc = vân tay trong file
  đối tác, đối tác = hiện trạng file đó, của tôi = file đang mở. Mục lục NOD `TPA_INDEX` được ghi mỗi lần lưu, dùng để biết thứ bị xóa.
- Bảng thay đổi (tab **Đối tác**): áp từng mục / áp hết. Xung đột (cả hai cùng sửa, đã xóa bên tôi) → cảnh báo, không áp. Mỗi mục áp
  trong một giao dịch riêng, kiểm tra trước / sau, lỗi thì hoàn tác mục đó. Nhật ký `TPA_CHANGELOG`.
- Thư viện = DWG chứa block (có thể là block động; vẽ bằng Block Editor vì .NET API không tạo được tham số động) + file ánh xạ.

## Hệ quả

- Quy tắc bất biến 5 ("hình vẽ sinh lại từ dữ liệu") thêm điều kiện: **quét thay đổi của đối tác trước khi sinh lại**.
- Module mới `TPArch.Module.Partner` (quét, bảng thay đổi, nhật ký). Mỗi module đăng ký bộ áp cho loại đối tượng của mình.
- Cửa phải tách khỏi block tường thành block reference riêng (I3), đây là thay đổi cấu trúc lớn của module Tường.
- Mỗi loại đối tượng chuyển dần (I3–I7). Mỗi lần chuyển một loại: tăng `schemaVersion` nếu đổi dữ liệu, có migration + test. Bản vẽ cũ
  được chuyển ở lần ⟳ đầu.
- Phần mềm khác (BricsCAD, ZWCAD) sửa được thuộc tính; block động chỉ được hỗ trợ một phần.
- Thêm việc: bộ block động mẫu phải có người vẽ trong AutoCAD (người dùng, theo hướng dẫn của AI).
