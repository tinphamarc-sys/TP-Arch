# 2026-12-25 — Claude Code (Claude 1) — rà "tự do" (TD), phần 1: lưới trục, trục cos, khối "Hệ trục"

Nhánh: `claude1/ra-tu-do` (nền PR #176) → `thu-nghiem`. Spec: `docs/specs/project/grid-v2.md` mục cuối, `docs/specs/ui/free-drawing.md` bảng trục cos. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 37 (người dùng chốt 24/12): mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách, tool không chặn, không hoàn lại; rà cả công cụ cũ.
- Đo bằng robot trước khi sửa thì lưới trục sai nhiều nhất: bóng dời, xoay, phóng, xóa đều bị trả lại; lật, phóng cả lưới bị trả lại; OOPS thiếu bóng; khối "Hệ trục" đang đóng không nhận lật, phóng.

## Đã làm
- **Robot có bước `tudo`**: chạy lần lượt mọi lệnh sửa của AutoCAD trên từng món, chụp bản vẽ ngay sau lệnh và sau khi tool chạy xong; lệch là không đạt. Dùng lại được cho mọi loại đối tượng.
- **Lưới trục**: hình ngay sau lệnh = hình sau khi tool xong = hình sau lần vẽ lại kế tiếp. Dời, xoay, lật, phóng, STRETCH, chép, xóa rồi OOPS, cắt dán, đổi màu, đổi layer: giữ đúng cho nét, bóng, đường gãy và cả lưới.
- **Bóng tên trục** dời, xoay, phóng được; trục dời thì bóng đi theo, giữ độ lệch đã đặt. Xóa bóng thì không tự hiện lại.
- **Nét trục bị cắt khúc** (BREAK, TRIM) vẫn là một trục: chọn, dời, xóa cả trục, có thêm tay nắm ở chỗ cắt, JOIN là liền lại.
- **Khối "Hệ trục" đang đóng**: nhận đủ dời, xoay, lật, phóng, cắt dán, EXPLODE, xóa. Khối đã xóa không còn được đọc là mô hình.
- **Lưới khít có đường gãy**: đường gãy gắn với đầu trục, đi theo cả khi trục nghiêng, lưới phóng to, đổi tỷ lệ.
- **Layer đang khóa**: tool vẫn đưa bóng, đường gãy theo trục, không báo lỗi, không mở khóa layer.
- **Trục cos**: xoay, lật, phóng cả bộ thì ký hiệu ở đúng đầu, đúng cỡ, số cos giữ nguyên, bộ vẫn là một bộ. TRIM, EXTEND, BREAK chỉ đổi đúng nét đó; EXPLODE giữ ký hiệu; OOPS về đủ.
- **Ctrl+Z một lần**: xóa hoặc phá cả bộ trục cos trước đây phải Ctrl+Z hai lần (tool chạy theo một lệnh không làm gì). Bước `tudo` nay kiểm luôn việc này.
- Ô Tên trên bảng nhỏ của trục: chữ không còn bị cắt.

## Tự chốt (người dùng đổi lại được)
- Lật / phóng cả lưới = lưới đổi thật (khoảng trục, đoạn thò). Bản vẽ còn lưới Đồng bộ khác thì lưới vừa lật tách thành lưới Riêng, chỗ kia đứng yên.
- Tay nắm đầu trục của tool vẫn kéo cả hàng thẳng nhau như 26/11; lệnh AutoCAD (STRETCH, TRIM…) chỉ đổi đúng trục đó.
- EXPLODE một nét trục: thành nét thường, lưới bỏ trục đó, bóng ở lại thành block thường.
- EXPLODE khối "Hệ trục" = người dùng muốn tách: Triển khai phòng không tự đóng lại khối đó.
- Phóng khối hai chiều khác nhau: giữ hình, số liệu lưới như cũ, báo một dòng.
- Trục cos phóng cả bộ: số cos giữ nguyên, bộ nhớ đã phóng mấy lần; chép thêm tầng tính theo khoảng đã phóng. Phóng một nét lẻ: chỉ là nét dài ra, ký hiệu to ra.
- Trục cos xoay, lật: ký hiệu ở đầu nào thì ở lại đầu đó. Trước 25/12 spec để ký hiệu chạy theo luật Cùng phía nên lật xong nó nhảy sang đầu kia.

## Biết trước
- Khối Tường, Vật dụng đang đóng: chưa làm (vẫn như cũ). Neo lưới bị dời một mình: vẫn theo đường cũ.
- Nét trục cos bị cắt giữa: khúc thứ hai thành nét thường, dời cos thì khúc đó ở lại.
- File đối tác: khúc của trục bị cắt chưa có dòng riêng ở tab Thay đổi.
- Đo trước, chưa sửa (lượt sau): tường EXPLODE thì vẽ chồng, OOPS thiếu cửa và hatch; COPY cửa ra chỗ trống bị hút vào tường; tag phòng xoay, phóng bị trả lại.

## Kiểm tra
- Core: 3.858/3.858. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot, bản cuối): 13 bài mới `tu-do-luoi` … `-10`, `tu-do-cos` … `-3` đạt 413/413 mục; 10 bài cũ có dùng lưới (mặt bằng cấu kiện, nội dung mặt bằng, tab bằng hình, thiết lập bộ ×2, triển khai phòng, phòng từ nét CAD, thẻ mẫu, len theo cửa, vẽ mặt cắt) đạt 167/167.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật. Phần quét file đối tác mới đọc code, chưa chạy.

## Việc tiếp
TD phần 2: tường, cửa, tag phòng, khối Tường / Vật dụng; rồi các loại còn lại (tờ, bảng, dim, khung mặt cắt / trích đoạn, cột, dầm, sàn, đồ, len, chỉ trần, bộ triển khai).
