# 2026-12-17 — Claude (Opus 5.5) — Bảng cửa tự xếp cửa / tờ, nét sàn cân, dời tay vẫn tự theo

Nhánh / PR: `claude/bang-cua-tu-xep` (nền main 5e78cd0 = 0.5.1)

## Người dùng yêu cầu
- Ảnh bảng cửa A4 1/50 (cửa đi, cửa trượt ~4 m, cửa xếp ~4,8 m — hai cửa rộng đè sang cột bên): "tính toán lại phần bảng cửa, tool tự tính toán nếu cửa chiều dài lớn thì có thể
  1 tờ a4 chứa 1 - 2 cửa để đủ bố trí, cân chỉnh lại phần thừa của mặt bằng để cho phần mặt đứng cửa để dự trù cho trường hợp cửa cao hơn vẫn đủ chỗ, cho tôi xem trước demo".
- Sau demo: "ở phần 2, tool tự cân chỉnh dời mặt đứng lên chút vì tôi thấy bên trên dư nhiều mà cửa mb lại hơi hẹp" → demo lượt 2 → "duyệt, và bổ sung thêm vấn đề khi người
  dùng tự điều chỉnh tay, move sắp xếp lại tự do, thì đổi nội dung cấu tạo cửa thì chưa thấy cập nhật vào bảng".

## Demo
- HTML vẽ lại khung A4 1/50 bằng đúng số đo của Core (lề 15, cột nhãn 28, hàng 14 / 7 / 24, dim 7): hiện tại (tràn cột, cửa 3,4 m chạm hàng KÍ HIỆU) và đề xuất.
- Lượt 1: nét sàn hạ hết cỡ (mặt bằng vừa đủ) → người dùng: mặt đứng thừa trên, mặt bằng chật. Lượt 2: phần dư chia đôi, mặt bằng giữa vùng → duyệt. Ghi spec câu B10.

## Đã làm
- Core `DoorBoardRules`: `NeedWidth`, `Pack` (1–3 cột / khung theo bề rộng cần, giãn kín khi có cột rộng), `Sheets(columns, scale, paper, perSheet)`, `PlanSwing`, `Levels` (nét sàn +
  tâm mặt bằng chung cả bảng, làm tròn 5 mm giấy, không đủ chỗ → mặt đứng ưu tiên), `ContentAnchor`, `ApplyItemOffsets`; cụm hình + dim cao căn giữa cột; bỏ `FloorAt` / `PlanAt`.
  `DoorBoardItem.At` / `Offset` (JSON `at` / `offset`, tùy chọn).
- Lỗi cấu tạo không lên bảng — gốc: `DoorBoardService.Render` coi mọi mục có vân tay khác lúc vẽ là sửa tay → giữ nội dung cũ; MOVE một chữ cũng đổi vân tay. Sửa: `UserMove`
  (mốc hiện tại − mốc đã ghi; lùi đúng độ lệch đó thì vân tay khớp = chỉ dời) → `PinUserMove` cộng độ dời riêng, vẽ nội dung mới ở chỗ dời. Dời mục rồi dời cả bảng / khung:
  `FollowMove` / `FollowSheets` ghi độ lệch của mục so với khung. Mốc: đỉnh đầu polyline / điểm chèn block / chỗ đặt chữ / gốc gióng đầu dim; bảng cũ chưa có mốc → điểm đầu
  trong dấu nội dung.
- Test `DoorBoardsTests` +6 (cửa rộng 1–2 / tờ + hình trong cột, cửa thường 3 cột đều, cửa rộng hơn bảng, nét sàn chia đôi + mặt bằng giữa vùng, cửa 3,4 m, độ dời riêng + JSON).

## Kiểm tra
- Test Core 2496 xanh; build 2021 + 2025 xanh. Hình dựng từ `DoorBoardRules.Layout` thật (PowerShell nạp TPArch.Core.dll → SVG) khớp demo đã duyệt.
- Trong AutoCAD: CHƯA (AutoCAD người dùng đang mở) — F 1867–1873.

## Còn dở / việc tiếp theo
- Mẫu cửa (block MD / MB) của bảng vẽ từ bản cũ, đã dời tay: chưa có mốc → lần đổi đầu vẫn coi là sửa tay; từ lần tool vẽ lại nó thì theo được.
- BC2 mini panel bảng (đổi tỷ lệ / khổ / số cột bảng đã vẽ) vẫn chưa làm.
