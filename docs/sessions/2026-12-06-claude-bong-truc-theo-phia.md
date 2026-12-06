# 2026-12-06 — Claude Code (Opus 5.5) — Khóa gióng lại + bóng trục theo phía

Nhánh / PR: `claude/bong-truc-theo-phia` (nền `claude/v6-trien-khai`), PR ghi ở HANDOFF.

## Người dùng yêu cầu
- (Ảnh mini panel trục A) "xử lí trường hợp khi trước đó bỏ khóa gióng trục nhưng bây giờ muốn gióng trục này lại và khóa gióng lại".
- "Nâng cấp việc tắt bóng trục … tắt cùng lúc các bóng cùng hướng, đưa việc tắt bóng trục cùng lúc thành mặc định, còn việc tắt bóng từng trục thành lựa chọn riêng
  cho từng trục."

## Đã làm
- Gốc lỗi 1: `GridEndAlignment.SetFree(false)` chỉ đặt lại cờ — đầu đã kéo lệch vẫn lệch, `Aligned` không thấy nó thẳng hàng nên kéo hàng không kéo nó (test cũ
  `Only_Currently_Aligned_Ends_Follow` còn khẳng định hành vi này). Nay khóa lại → `Realign`: đầu về đường gióng gần nhất của đầu cùng phía còn khóa; cả hàng tự động →
  đầu này tự động (thử bố trí, không khớp thì đặt tay); không có hàng / đã thẳng hàng → giữ.
- Bóng theo phía: Core `Grids/GridBubbles.cs` (`Shows`, `State`, `SetSide`, `SetOwn`, `SideLabel(s)`, `Mode`), `GridSystem.BubbleSides` (+ `CopyBubbles` ở 5 chỗ chép
  bóng của lưới chung / mẫu), `GridLayout.AddBubbles` dùng `GridBubbles.Shows`, `PlacedGrid.Map` xoay luật theo góc đặt, `GridAxisInfo.Bubbles`.
  Phía = hướng ra ngoài của đầu trục (trục song song / lẻ); nhóm quạt + cung đồng tâm = cùng nhóm + cùng đầu (cung tự động lệch góc vì đoạn thò đo theo chiều dài).
- Mini panel: hàng "Bóng" hai ô tên phía theo màn hình (thứ tự trên → dưới, trái → phải); ▸ Nâng cao "Bóng trục" = nút gạt Cùng phía | Riêng (thay ô chọn 5 mục);
  bỏ ô "Bóng hai đầu". Thông báo nhỏ khi khóa lại / đổi Riêng. Bảng đầy đủ: đổi "Bóng tên hai đầu" = đặt lại luật phía.
- Test: `GridBubblesTests` (9), `GridEndAlignmentTests` (thay 1, thêm 3).

## Người dùng đã chốt (trong chat)
- Hai yêu cầu trên (ghi spec grid-v2 "Khóa gióng lại + bóng trục theo phía"). Phần AI tự chọn (không hỏi — nâng cấp chức năng có sẵn): đường gióng GẦN NHẤT khi khóa lại;
  tên ô theo phía màn hình; Riêng giữ đúng bóng đang hiện; trục Riêng không theo phía; bỏ ô cũ trên panel (một chức năng một chỗ).

## Kiểm tra
- Test Core: xanh (1915). Build 2021 + 2025: xanh. `ui-reviewer` soát panel (đã sửa chữ tooltip, "Cùng phía"). Chưa chạy AutoCAD — F 1424–1428.

## Còn dở / việc tiếp theo
- Hình chép lưới trên mặt cắt / trích đoạn (`DetailViews`) vẫn theo cách cũ (không đọc luật phía).
- Người dùng thử F 1424–1428; nếu muốn khóa lại về hàng ĐÔNG trục nhất thay vì gần nhất → đổi `Realign`.
