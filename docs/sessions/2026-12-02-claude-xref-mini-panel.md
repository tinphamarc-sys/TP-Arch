# 02/12 — Claude — Mini panel cấu kiện xref trên hình triển khai + nút Cập nhật xref

Người dùng gửi ảnh mặt cắt phòng trên xref đã chuẩn hóa (đang chọn cửa, không có mini panel) + "tận dụng hết các chức năng triển khai phòng đã làm trước đó vào đối với mặt bằng chuẩn hóa". Hỏi 1 câu (sửa ghi vào đâu)
→ "Theo 1 nhưng thêm nút sáng nếu xref cần cập nhật, người dùng muốn cập nhật lúc nào thì click".

Làm: xem HANDOFF + spec xref-normalize "Sửa cửa xref từ hình triển khai". Dùng lại panel cửa nền đối tác, lệnh mẫu cửa, đường mở tab xref, đường vẽ phòng tool cho hình không có đồ.

Kiểm: test Core (XrefDoorEditsTests mới + hình trần trên xref), build 2021 + 2025, AI thử AutoCAD 2021 trên bản chép (AutoCAD của người dùng để yên). Thử ra lỗi AutoCAD thoát khi đóng tab còn dim ảo → sửa.
CHƯA thử: quét mẫu, thư viện, BEDIT, cột, bấm xref gốc, nhiều xref, xref lật. Chờ người dùng F 1305–1316.
