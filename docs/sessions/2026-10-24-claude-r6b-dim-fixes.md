# 2026-10-24 — Claude Code (web) — sửa dim tự động (R6b) theo ảnh thử G0

Nhánh / PR: `claude/r6b-dim-fixes` (đặt trên `claude/g1a-grid-core` để tài liệu bàn giao không xung đột)

## Người dùng yêu cầu
- Gửi ảnh thử `TPA_DIM_AUTO` (nhà 3 nhịp 3600 × 4500, tường 80, 2 cửa ở tường trong): "tự review và điều chỉnh theo ảnh test".

## Rà ảnh — thấy
1. Tên bản vẽ "MẶT BẰNG TẦNG 1 / TL 1:50" nằm đè lên 3 chuỗi dim phía dưới (tên tính theo khung lưới, không biết có dim).
2. Lớp chi tiết "40 3600 3600 3600 40" (trên / dưới), "40 4500 40" (trái / phải): mặt ngoài không có lỗ mở nên chỉ lặp lại lớp trục; điểm
   3600 / 7200 là chỗ nối các đoạn tường trên cùng mặt ngoài, điểm 0 / 10800 do góc nhà thuộc tường đầu hồi.
3. Đúng spec: 3 lớp 4 phía ngoài bóng trục, dim AutoCAD thật, tổng 10880 / 4580 = mặt ngoài → mặt ngoài.

## Đã làm
- `AnnotationRules.DimChains`: lớp chi tiết = hai đầu mỗi mặt ngoài liền (hợp chân tường trên mép khung bao nhà, kể cả tường vuông góc)
  + mép lỗ mở; bỏ chuỗi trùng số (chi tiết = tổng / trục; tổng = trục khi chỉ 2 trục, không tường); chuỗi còn lại xếp sát vào.
- `AnnotationRules.BottomReserve` + `ViewRules.PlanTitleLayout(…, bottomReserve)`: tên bản vẽ dưới dim phía dưới 3 × chữ.
- Module: `ViewRenderer.FillPlan` tính khoảng chừa từ bộ dim của lưới (`BottomDimReserve`); `TPA_DIM_AUTO` vẽ lại khung mặt bằng của lưới.
- Spec `annotations.md`: quy tắc mới + ca kiểm thử.

## Người dùng đã chốt (trong chat)
- Không có (sửa theo ảnh; bỏ lớp chi tiết khi trùng là đề xuất của AI — người dùng có thể yêu cầu giữ).

## Kiểm tra
- Test Core: 375 xanh (thêm ca người dùng, mặt ngoài 2 đoạn, tên dưới dim, không tường 2 / 3 trục). Module AutoCAD chưa build được trên
  cloud (thiếu WPF) — dựa vào kiểm tra `release` của PR.

## Còn dở / việc tiếp theo
- Người dùng thử lại bằng THU-NHANH.bat (`claude/r6b-dim-fixes`): `TPA_DIM_AUTO` rồi ⟳.
- Bản chép kịch bản (R5a) chép vùng lưới + 2 × chữ → dim ngoài vùng đó bị cắt mất; chưa xử lý, chờ người dùng xác nhận có dùng hạng mục
  "Kích thước" trong kịch bản không.
