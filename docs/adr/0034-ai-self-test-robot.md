# ADR-0034: AI tự thử trong AutoCAD thật bằng chuột + phím ("người máy thử")

Trạng thái: Chấp nhận (2026-12-23).

## Bối cảnh

Test Core và accoreconsole không kiểm được jig, mini panel, grip, phím một chạm, Ctrl+Z. Phần này chờ người dùng thử tay nên dồn lại (F 1979–2146). Người dùng 23/12: "tôi muốn claude tự chủ động
test trên autocad thật trên máy tôi luôn, tôi sẽ mở máy tính treo cho tự làm".

## Quyết định

1. `tools/robot/thu-that.ps1 <kịch bản>` mở một AutoCAD riêng với bản đang sửa, gửi chuột + phím thật (SendInput), chụp ảnh, chấm từng điều mong đợi, đóng lại.
2. Đầu dò `TPArch.Module.ZzProbe` chạy trong AutoCAD thử, trả lời qua named pipe: đối tượng, thuộc tính, biến, nút đang hiện, đổi toạ độ bản vẽ → màn hình. Chỉ đọc, trừ việc gửi lệnh `lenh`. Không nằm
   trong `TPArch.sln` hay gói phát hành; không có biến `TPARCH_ROBOT` thì không làm gì.
3. Kịch bản là file chữ tiếng Việt trong `tools/robot/kich-ban/`, mỗi chức năng một file.

## Luật an toàn

- Chỉ bắt đầu khi người dùng rời máy ≥ 5 phút và màn hình không khóa. Chạm chuột / phím → dừng ngay, mã thoát 3, thử lại sau.
- Chỉ bấm / gõ khi cửa sổ nhận là của AutoCAD do script mở. Chỉ đóng đúng tiến trình đó. AutoCAD khác giữ nguyên.
- Chỉ chụp cửa sổ của AutoCAD thử (PrintWindow), không chụp màn hình.
- Thiết lập + thư viện vào thư mục giả qua biến `TPARCH_DEV_HOME` (`TpaFolder`). Bản vẽ: trống, hoặc bản chép.
- Kết quả ở `%LOCALAPPDATA%\TP-Arch\robot\`, giữ 20 lần gần nhất, không đưa lên GitHub.

## Hệ quả

- Máy phải bật, không ngủ, không khóa màn hình.
- Robot thấy đúng / sai theo điều đã viết; đẹp, thuận tay vẫn cần người dùng.
