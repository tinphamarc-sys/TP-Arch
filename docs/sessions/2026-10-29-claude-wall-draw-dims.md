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
