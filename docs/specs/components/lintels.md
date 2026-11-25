# Lanh tô + thống kê cấu kiện (R3d)

Module `TPArch.Module.Components`, tab **Cấu kiện** (mục "Lanh tô & thống kê"). Core `Components/Lintels.cs`, `Components/ComponentSchedule.cs`.

## Lanh tô theo cửa (không lưu riêng)

- Thiết lập của bản vẽ: NOD `TPA_LINTELS` (`tpa.lintels` v1) — Tính lanh tô (bật), cao tiết diện (100 — 25/11, trước 150), gối mỗi bên (200), bê tông (B20),
  bỏ lỗ hẹp hơn (0). Bảng `TPA_LINTEL_SETTINGS`.
- Mỗi lỗ mở trên tường → một lanh tô (`LintelRules.ForWall`): dài = rộng lỗ + 2 × gối (cắt ở đầu tường), rộng = bề dày lõi tường, đáy = chân
  tường + bậu + cao lỗ. Bỏ khi đỉnh lỗ + cao lanh tô > cao tường (dầm / sàn làm lanh tô) hoặc lỗ hẹp hơn ngưỡng.
- KHÔNG vẽ trên mặt bằng (lanh tô nằm trên mặt cắt mặt bằng), tính lại từ cửa mỗi lần thống kê → thêm / dời / đổi rộng / xóa cửa là lanh tô
  tự đúng. Bê tông = dài × rộng × cao; ván khuôn = 2 mặt bên + đáy phần trên lỗ.
- Chưa trừ thể tích lanh tô khỏi khối xây tường (thống kê tường) — làm cùng R6.

## Bảng thống kê cấu kiện

- `TPA_COMPONENT_SCHEDULE`: bấm góc trái trên (T = chỉ tầng đang vẽ, M = mọi tầng) → bảng CAD
  STT | LOẠI | MÃ | KÍCH THƯỚC | SL | DÀI / DT | BT (m³) | VK (m²) + hàng TỔNG (SL, BT, VK). Dữ liệu `tpa.componentschedule` (tỷ lệ,
  tầng). Layer text, cỡ chữ 2,5 mm giấy × tỷ lệ (`TableDrawing`).
- Dòng theo kiểu, thứ tự: Cột (dài = tổng chiều cao), Dầm (dài thông thủy), Sàn (diện tích), Lanh tô (theo bề rộng tường "LT220").
  Chưa có kiểu / kiểu đã xóa → mã theo tiết diện có "?".
- Dầm (`ComponentScheduleRules.Beams`): dài thông thủy = trục trừ phần trong cột cùng tầng và trong dầm CHÍNH (cao hơn; cao bằng nhau thì
  dầm tạo trước là chính); sàn cùng tầng đè lên dầm (thử hai bên trục ở giữa dầm) → trừ bề dày sàn khỏi h khi tính BT và VK
  (VK = (2 × (h − t) + b) × dài).
- Cập nhật: cuối MỌI lệnh cấu kiện (cùng bước UNDO, qua `Run`), ⟳, và sau lệnh tường / cửa (`ComponentScheduleWatcher` gửi
  `TPA_COMPONENT_SCHEDULE_UPDATE` không hiện lệnh — bước UNDO riêng) nếu bản vẽ có bảng.

## Kiểm thử

Core `tests/TPArch.Core.Tests/Components/ComponentScheduleTests.cs`; AutoCAD: test guide F dòng 179–188.
