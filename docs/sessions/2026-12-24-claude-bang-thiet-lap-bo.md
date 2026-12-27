# 2026-12-24 — Claude Code (Claude 1) — bảng Thiết lập bộ triển khai phòng

Nhánh: `claude1/bang-thiet-lap-bo` → `thu-nghiem`.

## Người dùng yêu cầu
- Hai AI tự làm, tự thử (23/12). Chiều 24/12: vào vai người dùng tool, thiết kế lại các tab / bảng nhỏ (nhiều hình, icon, ít chữ); được tùy chỉnh tool tùy ý; in PDF và file đối tác làm sau cùng. Ghi ở đầu HANDOFF.

## Đã làm
- Đổi nhiều ô liên tiếp trong Thiết lập bộ không mất dim / khung, không kéo cửa, cao trần về số cũ (chỉ ghi ô vừa đổi).
- Đổi tên, đổi chỗ tên mặt cắt, lấy tên của mặt cắt đang tắt: hình, khung, ghi chú, nét sửa tay, block mặt cắt ở yên chỗ.
- "Vẽ lại cả nét sửa tay" là nút chạy một lần. Đặt bộ xong bảng nhỏ hiện ngay. Ctrl+Z đóng bảng.
- Robot: `"nhãn[2]"`, chờ lệnh thật sự bắt đầu rồi mới bấm (máy bận thì cú bấm thành quét chọn), đẩy bảng lớn của tool về nửa phải màn hình.

## Kiểm tra
- Core 3061 test xanh; build 2021 + 2025 không lỗi.
- AutoCAD 2021 thật: `thiet-lap-bo` 16/16, `thiet-lap-bo-2` 21/21; chạy lại `trien-khai-phong` 8/8, `phong-net-cad` 23/23, `len-theo-cua-2` 23/23.
- Chưa kiểm: khung bản vẽ đi theo khi đổi tên (bộ mới chưa có khung — việc kế tiếp).

## Tìm ra (chưa sửa)
- Ô "Đặt vào khung bản vẽ" luôn mờ nên bộ mới không bao giờ có khung; "Bố trí", "Khoảng cách", "Mỗi hình một khung" không có tác dụng với bộ đã có.
- Đặt phòng ở chỗ chưa khép kín: AutoCAD bật hộp thoại tiếng Anh "A closed boundary cannot be determined".
