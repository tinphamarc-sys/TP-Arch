# ADR-0034: AI tự thử trong AutoCAD thật bằng chuột + phím ("người máy thử")

Trạng thái: Chấp nhận (2026-12-23).

## Bối cảnh

Test Core và accoreconsole không kiểm được jig, mini panel, grip, phím một chạm, Ctrl+Z. Phần này chờ người dùng thử tay nên dồn lại (F 1979–2146). Người dùng 23/12: "tôi muốn claude tự chủ động
test trên autocad thật trên máy tôi luôn, tôi sẽ mở máy tính treo cho tự làm".

## Quyết định

1. `tools/robot/thu-that.ps1 <kịch bản>` mở một AutoCAD riêng với bản đang sửa, thao tác bằng chuột + phím, chụp ảnh, chấm từng điều mong đợi, đóng lại. Hai cách:
   - **Ảo (mặc định)**: AutoCAD thử ở NỬA PHẢI màn hình (người dùng chốt 23/12: "dùng nửa phải màn hình"), tin nhắn chuột / phím gửi thẳng vào khung bản vẽ, nút trên bảng gọi trực tiếp. Người dùng
     vẫn làm việc bình thường ở nửa trái, robot không cần chờ.
   - **Thật (`-ThatChuot`)**: SendInput, chiếm con trỏ. Chỉ cần cho kéo thả trong bảng.
2. Đầu dò `TPArch.Module.ZzProbe` chạy trong AutoCAD thử, trả lời qua named pipe: đối tượng, thuộc tính, biến, nút đang hiện, đổi toạ độ bản vẽ → màn hình. Chỉ đọc, trừ việc gửi lệnh `lenh`. Không nằm
   trong `TPArch.sln` hay gói phát hành; không có biến `TPARCH_ROBOT` thì không làm gì.
3. Kịch bản là file chữ tiếng Việt trong `tools/robot/kich-ban/`, mỗi chức năng một file.

## Luật an toàn

- Cách ảo: không đụng con trỏ, bàn phím của người dùng; chuột phím thật lướt qua cửa sổ thử bị bỏ qua; cửa sổ thử lỡ nhảy lên trước thì trả lại ngay cửa sổ người dùng đang dùng.
- Cách thật: chỉ bắt đầu khi người dùng rời máy ≥ 5 phút và màn hình không khóa; chạm chuột / phím → dừng ngay, mã thoát 3; chỉ nhả đúng phím robot đang giữ.
- Chỉ bấm / gõ khi cửa sổ nhận là của AutoCAD do script mở. Chỉ đóng đúng tiến trình đó. AutoCAD khác giữ nguyên.
- Chỉ chụp cửa sổ của AutoCAD thử (PrintWindow), không chụp màn hình.
- Thiết lập + thư viện vào thư mục giả qua biến `TPARCH_DEV_HOME` (`TpaFolder`); khi đó tool không ghi acad.pgp, Support Path thật (`TpaFolder.IsDevHome`). Bản vẽ: trống, hoặc bản chép.
- Kết quả ở `%LOCALAPPDATA%\TP-Arch\robot\`, giữ 20 lần gần nhất, không đưa lên GitHub.

## Hệ quả

- Máy phải bật, không ngủ; ổ đĩa còn ≥ 5 GB. Cách thật còn cần màn hình không khóa.
- Cách ảo không kiểm được: kéo thả trong bảng, hình con trỏ, bảng có giành bàn phím hay không. Những mục đó dùng cách thật hoặc người dùng thử.
- AutoCAD thử phải nằm SAU cửa sổ khác: khi nó ở trước, AutoCAD bỏ qua cú bấm ảo (đo 24/12: hỏng 5/5 khi ở trước, đạt 3/3 khi nhường). Robot luôn nhường, kể cả khi người dùng vắng mặt.
  Trừ lúc ô gõ số của tool đang mở mà không ai chạm máy từ 1 phút: nhường lúc đó thì ô tự đóng, như người dùng vừa bấm ra ngoài (đo 26/12: màn hình không còn cửa sổ nào ở trước, AutoCAD thử nhảy
  lên tới 61 lần một kịch bản, mọi bước gõ số hỏng). Gõ xong thì nhường trước cú bấm sau.
- Robot thấy đúng / sai theo điều đã viết; đẹp, thuận tay vẫn cần người dùng.
