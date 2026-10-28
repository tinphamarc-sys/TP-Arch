# 2026-10-28 — Claude Code (web) — Bo góc đặc

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #31 merge), PR mới.

## Người dùng yêu cầu (ảnh góc chữ T có cung bo lấp đặc, hatch + trát theo cung)
- "Tôi muốn tường vẽ ra ở góc giao này có thể bo góc tường đặc như ảnh minh họa."

## Đã làm
- Khác lệnh Bo / vát góc cũ (uốn cả thân tường): đây là LẤP góc trong chỗ thân phụ chạm tường khác.
- Core: `CornerFill` (đầu + mặt + bán kính mặt lõi + vát) trong `Wall.CornerFills` (null khi không có — không đổi dữ liệu tường cũ, không tăng version);
  `CornerFillGeometry.Compute` (cung tiếp xúc hai mặt chia 24 đoạn / đoạn vát); `WallLayout.FillShape` (góc = giao mặt thân phụ với đường cắt của chỗ nối
  thân phụ); `WallGeometry` (mặt dừng ở điểm tiếp xúc + mép bo, hatch vùng lấp, nét trát bán kính trừ lớp trát); `WallJoiner.AddFillGap` (tường kia hở mặt /
  nét trát từ góc tới điểm tiếp xúc); đảo chiều / tách / gộp mang bo theo đầu. Test `CornerFillTests` (4), tổng 839 xanh.
- Lệnh `TPA_WALL_CORNERFILL` (gõ tắt BD): bấm góc trong (chỉ đầu nối kiểu thân phụ, phía phòng), xem trước cung cam theo con trỏ, từ khóa Bánkính / Vát / Bo / Xóa,
  nhiều góc một lệnh. Nút icon "Bo góc đặc" ở hàng SỬA tab Tường + mini panel tường.

## Còn lại
- Khối lượng chưa cộng phần lấp; chữ thập / nối thẳng chưa bo; vai trò góc L đổi thì bo cũ không vẽ (bo lại). Ghi ở spec wall-joins.md.
- Chờ người dùng thử F 596–600.
