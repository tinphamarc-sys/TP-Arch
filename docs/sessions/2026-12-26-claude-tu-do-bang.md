# 2026-12-26 — Claude Code (Claude 1) — rà "tự do" (TD), phần 7: bảng thống kê, danh mục bản vẽ

Nhánh: `claude1/tu-do-bang` (nền #182) → `thu-nghiem`. Spec: `docs/specs/interop/README.md` mục "Bảng: sửa tay". Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 37: mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách; mục 32: loại đối tượng nào cũng có mini panel — bảng thống kê chưa có.
- Đo trước khi sửa: gõ số khác vào một ô thì bảng tự trả về số cũ; chèn hàng, cột ghi chú thì lần cập nhật sau mất sạch hoặc chữ chạy sang ô khác; xóa một cột thì cột mọc lại; rộng cột, cao hàng, cỡ chữ, căn lề, nét, ô gộp, SCALE cũng bị đặt lại.
  Nét trong bảng đậm 0,50 hết thay vì 0,18 (lỗi từ 26/10). Chữ căn trái dính vào nét kẻ.

## Đã làm
- **Bảng giữ đúng như người dùng sửa**: chữ gõ đè, công thức, ô xóa trắng, tiêu đề, đầu cột; hàng, cột chèn thêm hay đã xóa; rộng cột, cao hàng, cỡ chữ, màu, nét, ô gộp; SCALE, xoay, lật, chép. Chỗ không ai đụng vẫn theo mô hình.
  Hàng, cột mới lấy dáng của hàng, cột bên cạnh. Xóa bớt dòng thì số thứ tự và dòng TỔNG tính lại theo các dòng còn thấy.
- **Dòng TỔNG cộng đúng những số đang thấy**: số gõ đè, số trên dòng người dùng tự thêm. Bảng ghi SL 9 mà TỔNG ghi 1 thì in ra ai cũng tưởng tool cộng sai.
- **Gõ trong bảng là đổi mô hình** với tên phòng, số phòng (mới), sàn, tường, trần, tên bản vẽ; mã NCC, đơn giá của chỉ trần, len (mới): THÀNH TIỀN tự tính. Để trống tên thì ô trống, phòng vẫn giữ tên, dòng lệnh báo.
- **Bảng nhỏ khi bấm vào bảng**: hình thu nhỏ của chính bảng đó; mắt trên mỗi cột, bên trái mỗi dòng để ẩn / hiện; ô bạn gõ màu cam, bấm vào là về chữ của tool. Mỗi lần bấm là một Ctrl+Z.
- **Bảng đẹp lại**: nét trong mảnh, khung ngoài, đầu cột, dòng TỔNG đậm; chữ dài lùi khỏi nét kẻ. Bảng cũ chưa ai sửa nét thì tự chỉnh một lần khi cập nhật, bảng đã sửa nét thì để yên.
- Bảng chỉ mở ra ghi khi có gì đổi (trước đây lệnh nào cũng đổ lại cả bảng).
- Người dùng gộp ô, hay lưu rồi mở lại, thì AutoCAD quên độ đậm nét quanh ô gộp (cả nét dưới tiêu đề): tool kẻ lại. Chèn hàng, cột ở mép bảng thì AutoCAD chép nét đậm vào giữa bảng: tool kẻ lại thành nét mảnh, một lần lúc vừa chèn. Đầu cột nào cũng nằm gọn một dòng (cột BẬU, COS, SL… rộng thêm).
- **Người máy**: AutoCAD thử hay treo lúc mở là do hộp "Drawing Recovery", có sau mỗi lượt mở bản vẽ có sẵn rồi tắt ép. Nay đóng bản vẽ trước khi tắt, gặp hộp đó thì tự bấm đóng.

## Tự chốt (người dùng đổi lại được)
- Số người dùng gõ đè lên số tool tính thì GIỮ (trước đây trả về số của tool, là đề xuất của AI 26/10); bù lại ô đó màu cam trên bảng nhỏ để biết mà kiểm.
- Hàng ghi chú đi theo dòng đứng ngay trên nó.
- Tách ô gộp ra thì ô của tool có chữ lại (AutoCAD để trống); tự tay xóa hàng, cột ở mép thì khung ngoài vẫn đậm.
- Ô gộp đi theo hàng, cột: đổi số phòng làm hai dòng đổi chỗ, thêm phòng vào giữa, ẩn rồi hiện một cột thì ô vẫn gộp. Dòng chen vào giữa mà số khác thì tách ra. Gộp mấy ô đầu dòng tổng vẫn thấy chữ TỔNG.
- Dòng TỔNG không cộng: dòng mở đầu bằng "Tổng" / "Cộng", dòng nằm dưới TỔNG, công thức trên dòng người dùng thêm.
- Bản chép của bảng có phần ẩn, chữ gõ riêng; đổi bản này không kéo bản kia.

## Biết trước
- Gõ đè số lượng, chiều dài thì chỉ TỔNG của cột đó theo; số ở cột khác cùng dòng (thành tiền, khối xây) không tính lại theo số gõ.
- Chuột ảo của người máy bấm một cái vào bảng thì AutoCAD không nhận (bảng AutoCAD tự vẽ cũng vậy) → kịch bản bấm hai cái cùng chỗ. Chuột thật chưa thử.

## Kiểm tra
#KIEM_TRA

## Việc tiếp
Khung mặt cắt / trích đoạn, hốc tường, trần trên mặt bằng, tờ (`tu-do-khung`), bộ triển khai.
