# ADR-0010: Ký hiệu của tool là block có thuộc tính, đặt riêng ngoài Model

Trạng thái: Đã chốt (2026-10-25) — người dùng yêu cầu sau ảnh thử bảng Ký hiệu tag (tags-v2 T3 / T4)

## Bối cảnh

Đối tác không cài TP-Arch vẫn mở file DWG của người dùng và cần sửa chữ trên ký hiệu (mã cửa, kích thước, cao độ…). Bản 24/10 vẽ tag thành
nét + chữ rời nằm TRONG block ẩn danh của bộ tag. Muốn sửa phải EXPLODE hoặc REFEDIT. Mục "Block công ty" của bản 24/10 (dùng block có sẵn
của công ty) không đúng ý người dùng và bị bỏ. Ý người dùng là một chỗ để tự tạo, chỉnh và lưu ký hiệu riêng vào thư viện cá nhân, bắt đầu
từ ký hiệu mẫu.

## Quyết định

- Từ 25/10, **mọi ký hiệu tool chèn vào bản vẽ là BLOCK CÓ THUỘC TÍNH**: mỗi chữ thay đổi là một ATTDEF có tên (chữ HOA, không dấu) và lời
  nhắc tiếng Việt, căn giữa, khóa vị trí trong block. Nét trong block nằm trên layer 0, nên ký hiệu lấy layer của chỗ chèn.
- Ký hiệu là **block reference đặt riêng ngoài Model** (cấp ngoài cùng), không lồng trong block ẩn danh. Người không có TP-Arch bấm đúp
  (EATTEDIT) hoặc dùng ATTEDIT là sửa được chữ.
- Tên block do tool sinh ra: `TPA_TAG_<8 hex>`, băm từ HÌNH của ký hiệu (khung, vạch, vị trí / cỡ / tên thuộc tính), không tính chữ.
  Cùng hình thì dùng lại một block. Chữ dài hơn làm khung rộng hơn, thành block khác.
- Dữ liệu vẫn là nguồn chuẩn (quy tắc 5). Mỗi ký hiệu mang một envelope nhỏ (`tpa.tag`: bộ nào, lưới nào), bộ tag giữ danh sách handle.
  Bấm ⟳ là xóa rồi chèn lại theo mô hình, nên chữ đối tác sửa tay sẽ bị ghi đè khi người dùng có TP-Arch bấm ⟳ (như Revit: tag lấy
  theo mô hình).
- Áp dụng ngay cho **tag tường / cửa / cửa sổ** (`AnnotationRenderer.InsertTag`). Ký hiệu khác chuyển dần khi sửa tới (ghi trong
  `docs/plan.md`): ký hiệu cos, bóng tên trục, tag phòng, tên bản vẽ / khung tên.

## Hệ quả

- File DWG dùng được với người không có TP-Arch (sửa chữ ký hiệu bằng lệnh AutoCAD thường).
- Bản vẽ có thêm block `TPA_TAG_*`. PURGE dọn được khi không còn dùng.
- Bộ tag cũ (tag lồng trong block ẩn danh) tự chuyển sang kiểu mới ở lần ⟳ đầu tiên: block bộ tag được dọn trống, tag chèn riêng.
- Bản vẽ kịch bản chép cả các tag riêng theo `gridHandle` (`ScenarioRenderer`).
- Xóa riêng block neo của bộ tag thì các tag còn lại thành ký hiệu thường (không ⟳ nữa).
