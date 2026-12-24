# 2026-12-24 — Claude Code (Claude 1) — phòng trên nét CAD, len / chỉ trần vẽ trước tag

Nhánh: `claude1/phong-len-theo-cua` → `thu-nghiem` (nền PR #162).

## Người dùng yêu cầu
- Hai AI tự làm, tự thử (23/12). Lượt này sửa 3 lỗi robot tìm ra ở lượt trước.

## Đã làm
- **Biên phòng từ nét CAD**: AutoCAD dò biên đi men theo cánh + cung cửa. Core `DoorSwings` tìm cung cửa, khép ô cửa theo mặt tường. `LayerMute` tắt tạm layer không phải biên (chỉ trần, len, đồ, trục…) trong một giao dịch rồi hủy.
- **Len ở phòng chưa có tag**: đi theo tường tool / nét CAD đã khép cửa, hở đúng ô cửa.
- **Chỉ trần / len vẽ trước tag** (chế độ Phòng) chờ tag, đặt phòng thì tự gắn; triển khai phòng chưa có tag cũng thấy. COPY cả phòng: chép thuộc phòng mới.
- **Tên phòng** trên bảng nhỏ và Bảng chỉ / len đọc theo tag hiện tại. Đổi phòng → `RoomTables.UpdateAll` cập nhật đủ 4 bảng.

## AI tự chốt (người dùng chưa phản đối)
- Chỉ / len "Tự do" không bao giờ bị gắn vào phòng.
- Nằm theo biên phòng từ 75% chiều dài mới gắn.

## Kiểm tra
- Core 2967 đạt. Build AutoCAD 2021 + 2025.
- AutoCAD 2021 thật: `phong-net-cad` 23/23; chạy lại 9 kịch bản cũ, kết quả ghi trong PR. Triển khai một phòng vẫn 1,3–1,4 giây.
- Chưa kiểm: F 2152 (cửa hai cánh, cửa mở ra, cửa ở góc, tường cong trên nét CAD) — mới có test Core.

## Còn dở / việc tiếp theo
- Lỗi 4: dời / xóa / đổi rộng cửa thì len vẫn hở chỗ cũ.
- Dời cả bức tường, len không theo. Phòng nét CAD: mặt cắt triển khai chưa có tường / cửa. Cửa CAD mở ra ngoài có nét ngưỡng: len chưa hở.
