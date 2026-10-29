# 2026-10-29 — Claude Code (web) — Vẽ tường: F đường vẽ, Tab gõ số trên dim tạm

Nhánh / PR: `claude/jolly-feynman-2xr104`, cùng PR #34.

## Người dùng góp ý (ảnh đang vẽ tường + mini panel)
- "Phím Tab và F đang cùng công dụng"; chuyển đường vẽ: nút trên mini panel đã chuyển nhưng hình trên màn hình lúc nhảy lúc không.
- "Khi nét ảo tường hiện lên thì Tab sẽ giúp nhập số dim ảo (khoảng cách) cho phần nét tường ảo so với các tường bên cạnh."

## Đã làm
- Bộ phím v6 (Core `ShortcutSet`, migration + test): Đổi đường vẽ mặc định F; Gõ số trên dim tạm = Tab cho tường + cửa; nhóm phím vẽ tường {đường vẽ, dim}.
- Core `WallDrawDims` (Compute / ShiftStart / EndAtLength) + `TempDimKind.WallLength`, 4 test. Tổng 880 test xanh.
- `TPA_WALL_DRAW`: dim tạm của đoạn đang vẽ vẽ trong PointMonitor; Tab → từ khóa ẩn `TempDim` → `TypeOnDim` (hình + dim đứng yên, ô số đè dim, Tab trong ô = dim
  kế) → dời đoạn / chốt dài. `TempDimDisplay.Draw` có bản vẽ vào ViewportDraw.
- Lỗi hình tạm không khớp: `CursorNudge` cũ dịch đi rồi trả lại (+ phím gọi 2 lần) → con trỏ về chỗ cũ, AutoCAD không vẽ lại. Nay con trỏ đứng ở chỗ mới, gộp lần
  gọi sát nhau. Mini panel vẽ: bấm nút xong trả phím về bản vẽ.
- Gợi ý phím (mini panel, tab, dòng lệnh) = "F Đường vẽ · Tab Khoảng cách". AGENTS.md mục 16 thêm quy tắc Tab = dim tạm; spec shortcuts.md, temp-dims.md; F 648–653.
- Biên dịch thử sạch với thư viện AutoCAD 2025 thật.

## Còn lại
- Chờ người dùng thử F 648–653. Có thể sau: dim tạm trước điểm đầu (con trỏ → tường bên cạnh), dim cho đoạn cung.

## Lần 2 (ảnh có ghi chú đỏ)
- "Fix lại dễ nhìn hơn": số dim dài (xoay đứng) chồng lên số dim trái → bỏ dim dài (ô Dynamic Input của AutoCAD đã hiện chiều dài); dim hiện xanh lơ vì
  `Geometry.Draw` theo màu entity (ByLayer) → đặt `ColorIndex` trên entity.
- "Số bị lệch": DBText vẽ ngoài bản vẽ không căn giữa được → số MText `MiddleCenter` (cả dim tạm khi chọn tường / cửa).
- "Sắp xếp Tab rồi mới tới F": gợi ý phím Tab Khoảng cách → F Đường vẽ (mini panel, tab, dòng lệnh); ô phím cạnh "Đường vẽ" lấy từ bảng Phím tắt (`CycleKey`).
- Core bỏ `EndAtLength` / `WallLength`; 879 test xanh; biên dịch sạch.

## Lần 3 — lỗi mất mép tường ở chỗ chữ T (ảnh)
- Dựng lại trong Core: tường gấp khúc (ngang → rẽ xuống) + tường khác chạm vuông góc đúng góc gấp → khoảng hở mép tính theo station lố qua đỉnh gấp, ăn
  mất mép ngoài nhánh kia một khúc bằng bề dày thân phụ (đúng như ảnh). Sửa `WallJoiner.AddGap` (hở trong phần từng đoạn, đoạn kế chỉ hở khi thân phụ phủ qua
  đỉnh) + `WallPathFrame.Extract` (đầu / cuối nét rơi đúng đỉnh → góc vát của nét dời). 2 test (một test tái hiện lỗi — đỏ trước khi sửa). 881 test xanh.
- Bản vẽ cũ: chạy Trim giao tường / sửa một tường để tính lại chỗ nối. F 654.

## Lần 4 — ảnh 3 lỗi
- "Tường không nối vào nhau": dựng lại trong Core — tường dọc vẽ tới đúng mặt xa (góc ngoài) của hai tường ngang thẳng hàng → luật "không nối thẳng xuyên thân
  tường liền" (27/10) chặn nhầm. Nay chỉ chặn khi tường thứ ba đi QUA hẳn cặp. Chưa chắc đúng ca trong ảnh → Trim giao tường báo lý do không nối (tường lỗi /
  tắt trim giao) để người dùng gửi lại nếu còn.
- "Chọn vào tường (gấp khúc) không hiện dim ảo": dim theo từng đoạn, gõ số dời một đoạn (đỉnh trượt dọc đoạn kề).
- "Các dim ảo không thẳng hàng": hai dim một đoạn cùng một đường (giữa đoạn, kẹp vào phần chồng chung).
- 4 test mới (885 xanh), biên dịch sạch. F 655–657.
