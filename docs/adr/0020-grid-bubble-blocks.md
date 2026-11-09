# ADR-0020: Bóng trục là block riêng 1:1, Scale = tỷ lệ bản vẽ

Trạng thái: Đã chốt (2026-11-09). Người dùng: "dùng các quy chuẩn của ký hiệu hướng nhìn hiện tại để áp dụng cho kí hiệu trục cột" (kèm ảnh block AXIS mẫu),
chọn "Bóng là block riêng, Scale = tỷ lệ" thay cho "giữ 1 block / trục, bóng theo mm giấy". Bổ sung ADR-0012 (mỗi trục một block), không thay thế.

## Bối cảnh

- Quy chuẩn ký hiệu hướng nhìn (09/11): block chuẩn 1:1 kích thước mm GIẤY, Scale Uniformly, chèn với Scale X/Y/Z = tỷ lệ bản vẽ (1/100 → 100), chữ Arial
  hệ số rộng 0,8; nét ký hiệu layer ký hiệu (A_Symbol), chữ layer chữ (A_Text).
- Bóng trục cũ nằm TRONG block trục `TPA_TRUC_…` (vòng 1,2 × cao chữ + thuộc tính TEN / TEN_2) → không thể có Scale = tỷ lệ vì block trục chứa nét trục dài thật.
- Mẫu người dùng (đo ảnh ở 1/100): vòng đậm Ø700 (vàng như chữ), vòng mảnh Ø800, 4 vạch từ vòng đậm ra R500, chữ cao 350 Arial 0,8 căn Middle.

## Quyết định

1. **Mỗi bóng một block reference riêng** trong Model: block dùng chung `TPA_BONG_TRUC_<băm kích thước + layer chữ>` (Core `GridBubble`, Cad `GridBubbleBlocks`),
   1:1 mm giấy: vòng đậm R3,5 (polyline bề rộng 0,2, layer chữ), vòng mảnh R4 + 4 vạch R3,5→R5 (layer 0 ByBlock — theo layer ký hiệu của block reference),
   thuộc tính `TEN` Arial 0,8 cao 3,5 căn Middle. `BlockScaling.Uniform`; Scale = `ProjectSettings.DrawingScale`; xoay để một vạch trùng phương trục (trục
   ngang / dọc → 0). Block reference trên layer ký hiệu (`LayerIds.WallTag` = A_Symbol).
2. Block trục giữ nét trục + đường gãy, KHÔNG còn thuộc tính; `GridAxisRef.Bubbles` (TEN / TEN_2 → handle bóng). Bóng mang envelope `tpa.gridbubble`
   {grid, axis, end} + vân tay `gridbubble`, mã `<mã trục>#TEN|TEN_2`. Nét trục dừng ở đầu vạch: tâm bóng cách đầu nét = 5 mm × tỷ lệ
   (`GridRenderer.BubbleRadius` = `GridBubble.Reach`).
3. Sửa bằng AutoCAD / file đối tác: sửa chữ TEN ở bóng = đổi tên trục (đầu trục / đầu kia theo `end`); xóa / dời / xoay / chép riêng bóng → không có nghĩa BIM,
   lần đồng bộ vẽ lại trả về như cũ (bóng thừa của chỗ đặt bị dọn — `SweepBubbles`). Bấm bóng = chọn trục của nó (grip, mini panel trục).
4. Mặt cắt, trích đoạn, mặt bằng bộ triển khai phòng chèn cùng block bóng (lồng trong khung nhìn / nét rời của bộ), Scale theo cỡ chữ của khung.
5. Bản vẽ cũ: lần vẽ lại lưới kế tiếp (bảng Lưới trục bấm Lưu, sửa / vẽ trục, đồng bộ sau khi sửa trục) tự tách bóng ra block riêng, bỏ thuộc tính trên block trục. Chữ bóng cũ
   sửa chưa đồng bộ vẫn đọc từ block trục trước khi vẽ lại.

## Hệ quả

- Đối tác bấm đúp bóng → sửa đúng tên trục; Properties của bóng thấy Scale = tỷ lệ, Scale Uniformly.
- Mỗi trục thêm 1–2 block reference; một định nghĩa bóng dùng chung cho mọi trục.
- MOVE một trục mà không chọn bóng → bóng ở lại tới lần đồng bộ (vẽ lại đưa bóng theo trục). Chọn cửa sổ (trục + bóng) như trước.
- COPY trục + bóng trong phiên: tên trục mới = chữ ở bóng bản chép (tìm bóng chép đúng chỗ bóng gốc dời theo phép COPY). File đối tác: mục bóng chỉ giữ dòng sửa chữ
  (dời / xóa / chép bóng bị bỏ khỏi bảng thay đổi); COPY trục từ file đối tác lấy tên tự đặt. File đối tác gửi TRƯỚC khi chuyển (bóng còn trong block trục) — sửa tên trên
  trục cũ có thể bị báo xung đột (chưa xử lý).
- Kèm sửa lỗi có từ I9: COPY trục không ra trục mới (`ToolBlocks` dọn nhầm block vừa tạo — pitfalls 09/11).
