# Thống kê cửa + sửa khối lượng tồn đọng (R6a)

Code: Core `TPArch.Core/Walls/DoorSchedule.cs` (DoorSchedule `tpa.doorschedule` v1, DoorScheduleRow, DoorScheduleRules) — test
`DoorScheduleTests`; module Tường `Commands/WallCommands.Schedule.cs` (`TPA_DOOR_SCHEDULE`, `PickTableCorner` dùng chung),
`Services/WallScheduleRenderer.cs` (bảng tường + cửa dùng chung), `Services/WallScheduleWatcher.cs`.

## Bảng thống kê cửa

`THỐNG KÊ CỬA [— TẦNG n]` | STT | KÝ HIỆU | LOẠI | MÔ TẢ | B×H (mm) | BẬU (mm) | SL | DT (m²) | + hàng TỔNG (SL, DT).

- Một dòng = một kiểu cửa (D1, S1…) + cùng B × H + cùng bậu (cửa cùng kiểu mà kích thước khác — sửa tay — tách dòng riêng).
- Cửa chưa có kiểu / kiểu đã xóa: gộp theo ký hiệu vẽ + B × H + bậu; KÝ HIỆU = tên cửa + "?" (vd. "D-9?"), không tên → "?";
  MÔ TẢ "(chưa có kiểu)".
- LOẠI = tên loại cửa ở Cài đặt (Cửa đi, Cửa sổ…) theo loại của kiểu (cửa không kiểu: loại của cửa).
- Thứ tự: theo chữ rồi số tự nhiên (D1, D2, D10, S1), dòng "?" cuối.
- DT = B × H × SL (m², diện tích lỗ).
- Lệnh `TPA_DOOR_SCHEDULE` (tab Thống kê → mục Cửa → ▤ Bảng thống kê cửa): bấm góc trái trên; T = chỉ tầng đang vẽ, M = mọi tầng.
  Tỷ lệ = tỷ lệ bản vẽ. Bảng = BlockReference + *U, hình bảng `TableDrawing`.

## Tự cập nhật (cả bảng tường + cửa)

- Lệnh tường (qua `AutoJoin`) và bảng kiểu tường: như R2d, giờ vẽ lại cả bảng cửa.
- `WallScheduleWatcher` (CommandEnded): sau TPA_OPENING_*, TPA_DOOR* (kiểu cửa, thư viện cửa), TPA_LINTEL* (thiết lập lanh tô) — trừ
  lệnh có chữ SCHEDULE — nếu bản vẽ có bảng tường / cửa → gửi `TPA_WALL_SCHEDULE_UPDATE` (không hiện lệnh). Đóng việc tồn đọng
  "lệnh cửa không cập nhật bảng tường".
- ⟳ Cập nhật bảng (`TPA_WALL_SCHEDULE_UPDATE`) vẽ lại mọi bảng tường + cửa. Watcher của module Cấu kiện bỏ qua mọi lệnh có chữ SCHEDULE.

## Khối xây trừ lanh tô

- `WallScheduleRules.MasonryVolume(wall, q, lintels)`: khối xây (đã trừ lỗ cửa) − Σ khối lanh tô của tường (`LintelRules.ForWall`) khi
  lanh tô bật; không âm. Thiết lập đọc từ NOD `TPA_LINTELS`, thiếu = mặc định (bật, cao 150, gối 200) — cùng cách module Cấu kiện.
- Bảng thống kê tường cột XÂY dùng giá trị này → BT lanh tô (bảng cấu kiện) + XÂY (bảng tường) không tính trùng.

## Diện tích tường của phòng trừ cửa

- `RoomRules.WallArea(room, walls)` = chu vi × cao trần − `OpeningArea`: cửa có tâm (trên tim tường) cách biên phòng ≤ ½ dày tường
  + 30 mm, phần tính = B × (phần chiều cao dưới cao trần, từ bậu). Tường khác tầng (khi cả hai có tầng) bỏ qua. Cửa giữa hai phòng
  trừ cho cả hai phòng.
- Dùng ở bảng nhỏ phòng (dòng "tường … m²").

## Ca kiểm thử (Core, `DoorScheduleTests`)

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Gộp + thứ tự | D1 × 3 (900×2200), S1 (1200×1500, bậu 900), D10, D2, cửa không kiểu "D-9" | D1, D2, D10, S1, D-9?; D1 SL 3, DT 5,94; loại "Cửa đi" / "Cửa sổ"; bảng có "THỐNG KÊ CỬA", tổng 7 |
| Tách kích thước + tầng | D1 900 + D1 800 ở L1, D1 900 ở L2 | L1: 2 dòng; L2: 1 dòng; mọi tầng: 3 cửa |
| Lanh tô | tường 6000 × 200 × 3000, cửa 1000 ở station 3000 | XÂY giảm 1,4 × 0,2 × 0,15 m³; lanh tô tắt → không giảm |
| Tường phòng | phòng 3800 × 3800 cao trần 2700; cửa đi 900×2100 tường dưới; cửa sổ 1200×2000 bậu 900 tường trái; cửa ở tường xa | 41,04 − (1,89 + 2,16) = 36,99 m² |
