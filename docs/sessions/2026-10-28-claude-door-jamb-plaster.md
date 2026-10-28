# 2026-10-28 — Claude Code (web) — Vữa bọc má cửa

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #30 merge), PR mới.

## Người dùng yêu cầu (ảnh cửa trên tường có trát, ghi chú đỏ)
- "Phần cửa đặt vào tường thì tường phải có lớp vữa, có thể tùy chọn on / off vữa" — má cửa đang cắt thẳng: nét trát dừng ở mép cửa, không quay vào má.

## Đã làm
- Quy ước (giống "wrapping at inserts" của Revit): bề rộng cửa = lỗ đã trát (vị trí / ký hiệu cửa không đổi); lõi tường lùi thêm lớp trát dày nhất hai mặt
  (`WallLayout.JambCoat`, cùng bề dày vữa bọc đầu tường); nét trát dừng đúng mép cửa, nối trái ↔ phải bằng nét ngang (`WallGeometry.AddJambCoat`, vẽ ở
  `FinishCaps` — lớp trát); mặt không trát: mép lõi kéo từ chỗ lùi tới mép cửa. Hatch lõi cắt theo chỗ lùi.
- Bật / tắt từng cửa: `WallOpening.NoJambCoat` (mặc định bọc; trường có mặc định → không tăng version). Mini panel cửa (khi sửa) thêm hàng "Vữa má cửa" ô
  "Bọc hai má" — chỉ hiện khi tường có trát; lệnh `TPA_OPENING_QUICKEDIT` (`DoorQuickPatch.JambCoat`), một bước UNDO.
- Test Core mới `Door_Jamb_Is_Wrapped_With_Plaster_Unless_Turned_Off`; tổng 835 xanh. Biên dịch thử sạch.

## Còn lại
- Khối lượng: phần lõi lùi + diện tích trát má cửa chưa tính (sai số nhỏ) — để chặng khối lượng.
- Chờ người dùng thử F 587–589.
