# 2026-12-06 — Claude (Opus 5.5) — Kế hoạch quy hoạch lại tool: vẽ tự do, vẽ nhanh (V0)

Nhánh / PR: `claude/ve-tu-do-plan` (từ main), PR (xem HANDOFF)

## Người dùng yêu cầu
- 05/12: định hình lại tool theo hướng vẽ tự do, vẽ nhanh, không ràng buộc thao tác; "vẽ trước, định nghĩa sau"; không nút trùng tab ↔ mini panel; chỉ vẽ lại chỗ liên
  quan; mô tả ý tưởng từng tab (Dự án + template, Trục & Cos vẽ nhanh / quét lưới / lưới đã lưu, Vẽ gom các nhóm + Chuẩn hóa, Triển khai gộp Khung nhìn + mặt cắt nhanh,
  Tag thư viện pick CAD, Thống kê / Xuất bản / Đối tác làm sau); bắt buộc giữ chức năng đang tốt (triển khai phòng), tận dụng cái đã làm.

## Đã làm
- Khảo sát: 13 tab, 62 file XAML (danh sách nút từng tab), ~25 chỗ chặn "chưa có … trước" (ghi vào spec mục 5).
- Viết `docs/specs/ui/free-drawing.md`, `docs/adr/0025-free-drawing.md`, AGENTS mục 34, plan.md "Hướng mới từ 05/12", glossary, ghi chú ở `docs/specs/ui/README.md`.

## Người dùng đã chốt (trong chat) — ghi ở spec mục 2
1. Thanh icon 7 ô (gộp cả Chú thích vào Triển khai). 2. Một hàng Sửa chung trên tab Vẽ. 3. Từ khóa dòng lệnh chỉ tên, chữ đầu = phím. 4. Gán tầng khi cần (bỏ ô tầng, khung
tầng). 5. Template: tick nhóm rồi đè. 6. Trục độc lập + nút Cả dãy. 7. Mặt bằng: quét → tick loại → đặt + mini panel bản chép (đổi loại, tỉ lệ, + Khung tên) — người dùng
trả lời lại câu 7, chọn kết hợp. 8. Triển khai phòng: bấm là ra, bỏ bảng; thêm triển khai trên mặt bằng chưa chuẩn (quét + pick layer), xref / block chép ra vẫn là xref /
block. 9. Gỡ ràng buộc trước.

## Kiểm tra
- Chỉ tài liệu; không đổi code.

## Còn dở / việc tiếp theo
- V1 gỡ ràng buộc (spec mục 5) — grep lại toàn bộ trước khi sửa.
