# 2026-12-24 — Claude Code (Claude 1) — len chân tường theo cửa

Nhánh: `claude1/len-theo-cua-doi` → `thu-nghiem` (nền PR #163).

## Người dùng yêu cầu
- Hai AI tự làm, tự thử (23/12). Lượt này sửa lỗi 4 robot tìm ra: dời cửa thì len vẫn hở chỗ cũ và chạy xuyên cửa mới.

## Đã làm
- Core `SkirtingDoors`: so chỗ cửa đi trước và sau một lệnh, nối len ở chỗ cửa cũ, cắt ở chỗ cửa mới. Nối lại thành một nét khi cùng loại len.
- Module `SkirtingDoorWatcher`: nhớ chỗ cửa trong bộ nhớ, lệnh xong mới đọc lại đúng tường / cửa vừa đổi. Lệnh tự chạy `TPA_SKIRTING_DOORS_AUTO` ghi kết quả, cập nhật Bảng len và bảng nhỏ đang mở.
- Ba kịch bản robot mới: `len-theo-cua`, `len-theo-cua-2`, `len-theo-cua-3`.

## AI tự chốt (người dùng chưa phản đối)
- Tự chạy, không hỏi, không thông báo (như dim tự theo). Muốn len chạy qua cửa thì gạt Liền.
- Đầu len kéo khỏi má cửa quá 7 mm coi là người dùng cố ý, không tự nối.
- Không ghi thêm dữ liệu vào bản vẽ. Cách đầu tiên (ghi lại chỗ đã cắt trong dữ liệu len) bỏ vì len cũ không có và phải đổi cấu trúc dữ liệu.

## Kiểm tra
- Core 2988 đạt. Build AutoCAD 2021 + 2025.
- AutoCAD 2021 thật: `len-theo-cua` 18/18, `len-theo-cua-2` 23/23, `len-theo-cua-3` 21/21; chạy lại 10 kịch bản cũ đều đạt.
- Đo: xét + cắt len 0–6 ms (lần đầu sau khi mở AutoCAD 48 ms); dời cửa ở phòng đã triển khai, cả lệnh đồng bộ 132–171 ms, vẽ lại một lần.

## Còn dở / việc tiếp theo
- Dời cả bức tường thì len không theo.
- Dời cửa đè lên cửa khác: cửa rời tường thành block thường (chốt 02/12), dời ra lại không tự gắn. Nay có cửa đứng riêng tự gắn vào tường → nên dùng cho ca này.
- Kịch bản cho các mục F chưa thử; căn hộ mẫu đo thời gian.
