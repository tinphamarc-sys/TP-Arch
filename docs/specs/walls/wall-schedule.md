# Thống kê tường theo kiểu (R2d)

Trạng thái: **đã viết code, chờ build**.

## Bảng

`THỐNG KÊ TƯỜNG [— TẦNG n]` | STT | KIỂU | MÔ TẢ | SL | DÀI (m) | XÂY (m³) | TRÁT (m²) | + hàng TỔNG.

- Một dòng = một kiểu tường (thứ tự như danh sách kiểu). Tường chưa có kiểu / kiểu đã xóa gộp theo bề dày, mã `T110?`.
- DÀI = dài tim sau khi nối (`WallQuantities.Length`); XÂY = khối xây đã trừ lỗ cửa; TRÁT = tổng diện tích trát mọi mặt.
- Bảng = BlockReference + *U trong không gian đang vẽ, dữ liệu `tpa.wallschedule` v1 { scale, levelId, levelName } (`Core/Walls/WallSchedule.cs`).
  Hình bảng dựng bằng `TPArch.Core.Sheets.TableDrawing` (dùng chung với danh mục bản vẽ / thống kê sau này): hàng 7 mm, chữ 2,5 mm giấy × tỷ lệ.

## Thao tác

- Tab **Thống kê** (đăng ký từ module Tường, thay trang "sắp có"): ▤ Bảng thống kê tường → bấm góc trái trên; gõ T = chỉ tầng đang vẽ,
  M = mọi tầng (mặc định). Tỷ lệ = tỷ lệ bản vẽ ở Tiêu chuẩn.
- Tự cập nhật: sau mọi lệnh gọi `AutoJoin` (vẽ, Line → Tường, áp lưới, sửa nhanh, xóa, vẽ lại / ⟳), sau bảng kiểu tường; R6a: sau lệnh
  cửa / kiểu cửa / lanh tô (`WallScheduleWatcher`). XÂY trừ thêm lanh tô (R6a, spec door-schedule.md).
- Đặt tên T1..Tn từng tường + bảng theo từng tường (spec plan-walls.md mục 6): để sau, khi có tag tường (R6).
