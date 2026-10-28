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

## Lần 2 — "điều chỉnh thiết kế giao diện tab Cửa theo các ý tưởng tương tự phần tường" (ảnh tab Cửa)
- Bố cục như tab Tường: nút chính "Đặt cửa" → hai nút phụ có icon (Thư viện, Thay cửa — bỏ mục "Thư viện cửa" riêng) → hàng SỬA toàn icon (Dời, Lật bản lề │ Xóa)
  → Kiểu cửa → dòng phím.
- Danh sách kiểu cửa: mã (co giãn, cắt "…") → ký hiệu thu nhỏ `Views/DoorTypeSwatch` (vẽ bằng `OpeningSymbolGeometry` như bản vẽ, thu vừa ô) → kích thước; mô tả vào
  chú thích rê chuột (quy tắc mục 11, 19).
- Mini panel cửa: ô Kiểu mã → ký hiệu → kích thước; 4 nút chữ (⇆ Lật bản lề, ⇅ Mở vào / ra, ✥ Dời, Xóa) → hàng icon như bảng tường.
- Icon mới (lưới 20 × 20): `Tpa.Icon.Move`, `Swing`, `Library`, `Replace`. Biên dịch thử sạch. Chờ thử F 590–592.

## Lần 3 — "khi thao tác sửa cửa trên minitab thì mỗi thao tác làm mini tab bị tắt"
- Nguyên nhân 1: `TPA_OPENING_QUICKEDIT` vẽ lại tường → block cửa riêng (I3) bị xóa + tạo lại với mã mới → lựa chọn sẵn trỏ block đã xóa → `WallSelectionWatcher` đọc
  thấy không chọn gì → tắt panel. Sửa: chọn lại block cửa mới (`ReselectDoor`, theo `Wall.OpeningRefs`) sau sửa nhanh; sau kéo grip khi đang sửa cửa; sau Dời từ panel
  (`ReselectDoorAnywhere` — cửa có thể sang tường khác; `TPA_OPENING_EDIT` thêm cờ Redraw).
- Nguyên nhân 2: có bảng thống kê → bộ theo dõi gửi thêm `TPA_WALL_SCHEDULE_UPDATE` (không UsePickSet → xóa lựa chọn; thêm một bước UNDO). Sửa: sửa nhanh tự cập nhật
  bảng trong lệnh, bộ theo dõi bỏ qua lệnh này; lệnh cập nhật bảng có `UsePickSet | Redraw`.
- Bài học thêm vào pitfalls.md. Biên dịch thử sạch. Chờ thử F 593–595.

