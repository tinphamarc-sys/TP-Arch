# 2026-12-06 — Claude Code (Opus 5.5) — Ký hiệu trục cos hai đầu + gióng

Nhánh / PR: `claude/truc-cos-ky-hieu` (nền main sau PR #74 + #81), PR ghi ở HANDOFF.

## Người dùng yêu cầu
- (Ảnh trục cos) "đồng bộ và chuẩn hóa các chức năng của trục cao độ bên triển khai nhanh để đưa vào chỗ này, và bổ sung thêm kí hiệu cote có thể tắt mở linh hoạt cả 2 đầu
  trong minitab".

## Người dùng đã chốt (hỏi từng câu)
1. Ký hiệu: **Dùng chung** ký hiệu cos triển khai (block COS + TEN, Tam giác / Tròn chia 4, theo tỷ lệ bản vẽ; tên dưới vạch trong ký hiệu, bỏ chữ tên rời; trục cũ tự chuyển).
2. Hai đầu: "mặc định tắt / mở tự động các cote cùng phía, có thêm lựa chọn phụ tắt mở riêng, giống nguyên tắt mở bóng trục, có thêm chức năng kéo, gióng trục cote tương tự
   trục mặt bằng luôn".
3. Trục mới: ký hiệu ở **đầu trái**.
Ghi ở spec free-drawing câu V4-4b + bảng "Ký hiệu trục cos hai đầu + gióng".

## Đã làm
- Core `Project/LevelAxisMarks.cs`: `LevelAxisLook` (mẫu + luật phía, NOD `TPA_LEVEL_AXIS_LOOK`, `tpa.levelaxislook` v1), `LevelAxisMarks` (Shows / SetSide / SetOwn / State /
  AdoptLegacy / Symbol / Values — mặc định chỉ đầu trái theo UCS lúc vẽ), `LevelAxisAlignment` (Aligned / Follow / Guide(s) / Realign — đầu cùng phía trên cùng đường vuông góc
  = thẳng hàng; kéo quá đầu kia thì không kéo trục đó). `LevelAxis` thêm trường mặc định (StartMark / EndMark, MarkOwn, ShowStart / ShowEnd, NameHidden, StartFree / EndFree,
  Ends) — không tăng phiên bản; `Legacy` = trục vẽ trước bản này.
- Module: `Services/LevelAxes.cs` viết lại (ký hiệu qua `LevelMarkTemplates` + `SymbolBlocks.Ensure` của Cad — cùng block triển khai; XData `TPA_TRUC_COS` kèm handle ký hiệu
  để dọn khi nét bị xóa; Convert bản cũ; FollowAll đổi tỷ lệ → vẽ lại ký hiệu), `Services/LevelAxisSync.cs` (mới — sau lệnh AutoCAD), lệnh `TPA_LEVEL_AXIS_SYNC_AUTO`
  (EditSync `TrackCurves` mới: theo dõi nét có dấu XData do module khai), `TPA_LEVEL_AXIS_EDIT` thêm mẫu / ẩn tên / ký hiệu phía / Riêng / khóa gióng, nét đứt gióng ở
  `GridSelectionWatcher.ShowLevelGuides`. ⟳ bỏ qua ký hiệu KHCOS vừa bị thay (`ViewUpdater.UpdateAll`).
- Mini panel trục cos: Mẫu · Cos · Tên + mắt · Ký hiệu (Trái / Phải) · Đồng bộ | Riêng + Bảng cao độ; ▸ Nâng cao: Ký hiệu Cùng phía | Riêng, Khóa gióng hai đầu.
- Test: `LevelAxisMarksTests` (12).

## Kiểm tra
- Test Core: xanh (1940). Build 2021 + 2025: xanh. Chưa chạy AutoCAD — F 1429–1437.
- `ui-reviewer`: đã sửa — chữ đã áp so theo bản cắt khoảng trắng, ô trống trả chữ cũ, thứ tự ô phía như panel trục mặt bằng (Trên / Trái trước), nhãn "Phạm vi" trong ▸ Nâng cao. Để sau: `FieldError` cho cos gõ sai (đang báo bằng thông báo nhỏ).
- `cad-api-reviewer`: đã sửa — xóa nét chỉ dọn ký hiệu khi XData mang đúng handle của chính nét + vân tay trục cos; panel nhận bản COPY trước khi chuyển bản cũ; nhận bản chép trên layer khóa; ký hiệu người dùng xóa thì không vẽ lại (thành tắt riêng); block người dùng thay thì giữ; không tạo lại thuộc tính khi chữ không đổi; ký hiệu mới xoay theo nét hiện tại; chọn polyline thường chỉ đọc XData; xóa nét khác (tường, trục lưới) không gửi lệnh trục cos.

## Còn dở / việc tiếp theo
- Cos sửa tay bằng EATTEDIT trên ký hiệu trục cos bị ghi đè khi trục được vẽ lại (Bảng cao độ là nguồn).
- Không có grip riêng cho đầu trục cos (dùng grip đỉnh polyline của AutoCAD + đồng bộ sau lệnh).
