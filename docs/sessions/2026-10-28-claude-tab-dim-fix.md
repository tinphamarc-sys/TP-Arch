# 2026-10-28 — Claude Code (web) — Sửa lỗi Tab nhập dim tường / cửa

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #29 (chưa merge).

## Người dùng yêu cầu
- "Kiểm tra và fix lỗi khi tab nhập dim tường cửa" (không kèm mô tả chi tiết). AI rà lại mọi đường Tab → ô số.

## Lỗi tìm thấy và đã sửa
1. **Chọn đối tượng mới → Tab mở dim giữa chừng** (sai F 131 "ô số mở ở dim đầu").
   - Nguyên nhân: `TempDimInput._next` nhớ từ đối tượng chọn trước.
   - Sửa: bộ dim đổi → về dim đầu (`_nextFor`).
2. **Ô số có thể tắt ngay khi vừa hiện.**
   - Nguyên nhân: AutoCAD giành lại focus sau phím Tab → `Deactivated` → đóng.
   - Sửa: chỉ đóng sau khi ô đã nhận focus; 400 ms đầu thì lấy lại focus (`DimInputBox.Show`); ô hỏi trong lệnh (`Ask`) chỉ đóng sau Activated.
3. **Ô số khi đặt cửa lệch chỗ số dim khi OSNAP hút điểm.**
   - Nguyên nhân: tính theo con trỏ thật trừ điểm đã hút.
   - Sửa: dùng chung cách của ô số khi sửa (`TempDimInput.ScreenOf`: khung nhìn chuột vừa rê + ClientToScreen).
4. **Xung đột Dynamic Input (AGENTS.md mục 20).** Khi vẽ tường, gõ chiều dài rồi Tab (AutoCAD chuyển sang ô góc) bị tool lấy để đổi đường vẽ.
   - Sửa: `KeyHook` đếm ký tự đang gõ dở. Đang gõ dở thì không chặn phím nào; về 0 khi Enter / Space / Esc / bấm chuột.

## Kiểm tra
- Biên dịch thử (stub XAML): sạch. Test Core không đổi (818 xanh).
- Chờ người dùng thử F 574–577 — nếu lỗi người dùng gặp khác 4 lỗi trên, cần mô tả / ảnh để tái hiện.
