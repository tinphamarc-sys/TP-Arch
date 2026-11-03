# 2026-11-03 — Claude Code (web) — Triển khai phòng TK13 (review lần 2)

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau 0.2.6), PR mới.

## Người dùng yêu cầu
- Review lần 2 + 3 ảnh (bản vẽ, mặt cắt B phóng to, bảng): bố cục / khổ giấy (tách từng hình ra từng khung, tỷ lệ chọn hoặc tự), mặt bằng (màu nội thất, tag phòng, dim
  nổi, chồng lấn), mặt cắt (ưu tiên cao nhất — đúng cấu kiện, không hình giả định), hệ dim (phân cấp, màu, chữ / mũi tên), viền bao (bo góc, offset, không đè dim, dày nét
  global width theo tỷ lệ), ký hiệu / tên phòng / cấu kiện là block thuộc tính.

## Người dùng đã chốt (trong chat)
- Mô hình gốc giữ nguyên chỗ người vẽ đặt. Thiếu sàn / dầm / trần thật → vẽ theo cấu tạo phòng (dầm chỉ khi có thật). Mỗi hình một khung = ô chọn, mặc định bật.
  → spec room-deploy mục TK13.

## Đã làm
- Core `RoomDeployLayout.cs`: `DeploySymbol` (tag, ký hiệu mặt cắt, cos, mã cửa), `LayerNotes`, dim 2 hàng + số đoạn ngắn ra ngoài, `FrameAround` (viền sau dim), `BuildPerSheet`
  / `FitView`; `RoomDeploy.SheetPerView / SheetHandles`, `DeployFrameSettings.OffsetPaper / RadiusPaper / Width`; mẫu mang `SheetPerView`; `DeployLayers` màu mới + màu cũ.
- Module: renderer block thuộc tính + kiểu dim `TPA_TK_DIM_` + tỷ lệ từng hình + global width viền + đổi màu layer cũ; lệnh đặt một khung / hình; bảng (ô Mỗi hình một khung,
  viền mm giấy + dày); xem trước (sửa chiều cung bo góc — lỗi từ TK12, hatch có mẫu, ký hiệu, nhiều tờ giấy, dim xám).
- Tài liệu: spec, CHANGELOG, HANDOFF, CLAUDE.md module, F mới.

## Kiểm tra
- Test Core 986 xanh (test mới: khung từng hình, tag 3 dòng không chồng, viền bọc dim, ký hiệu block). Biên dịch thử xanh. Người dùng thử AutoCAD: chưa.

## Còn dở / việc tiếp theo
- Chưa kiểm được trên máy: hatch trong AutoCAD có hiện không (xem trước thì có) — nếu vẫn không thấy, gửi ảnh + dòng lệnh. Grip trên hình triển khai, lát gạch / trần giật cấp,
  hình đứng nội thất để sau.
