# 22/12 — Claude — Đặt cửa tự do (demo + spec)

**Nhánh**: `claude/dat-cua-tu-do` (nền main 6f32c53 sau PR #152) · Spec `docs/specs/walls/door-free-place.md` · Demo `docs/reference/dat-cua-tu-do/demo-dat-cua-tu-do.html`.

**Người dùng**: "lên demo nghiên cứu nâng cấp nút đặt cửa tự do hơn, dễ dùng hơn, cho tôi xem demo".

**Làm**
- Đọc spec `opening.md`, `door-codes.md`, free-drawing; code `WallCommands.AddOpening` (dừng khi không có tường tool), `KeyHook.ForDoor` (mũi tên + F / V / G / Tab / T), mini panel `DoorPanel`.
- Demo tương tác (canvas): 3 cảnh tường tool / nét CAD / chỗ trống; hút EQ · thẳng hàng · cách nách 100 · bước; Tab 3 ô; W hai mép; 5 ô mã + phím 1–5; chọn cửa kéo grip (người dùng không lấy grip).
  Đã chạy thử bằng sự kiện giả (rê, bấm, Tab, Esc, chọn) — không lỗi console.
- Hỏi 7 câu → chốt (bảng trong spec). Glossary thêm "Đặt cửa tự do / cửa đứng riêng"; sửa dòng Len tường (`TPA_SKIRTING` đã có). Plan thêm dòng CTD.

**Chưa code** — chờ người dùng.

Cũng trong phiên (nhánh `claude/len-chan-tuong`, đã gộp PR #152): ô hình len đứng trên sàn; nét len / chỉ trần ByLayer; bấm ô layer ở ⚙ Tiêu chuẩn → màu ByLayer.
