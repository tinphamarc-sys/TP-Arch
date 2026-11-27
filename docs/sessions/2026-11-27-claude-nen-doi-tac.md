# 2026-11-27 — Claude Code — thiết kế triển khai phòng trên nền đối tác

Nhánh / PR: `claude/trien-khai-nen-doi-tac` (đặt trên `claude/truc-pline-ma-du-an`, nhánh đó chưa merge)

## Người dùng yêu cầu
- Tư vấn + lên kế hoạch: cần bản vẽ triển khai phòng khi mặt bằng là file CAD của đối tác, chưa có dữ liệu BIM, chưa đúng chuẩn.

## Đã làm
- Đọc code: triển khai phòng chỉ đọc dữ liệu BIM (dò phòng chỉ theo tường của tool; mặt bằng dựng từ dữ liệu); trích đoạn chép được nét thường.
- Đọc bản sao file mẫu của đối tác bằng accoreconsole (không đụng AutoCAD của người dùng, không sửa file gốc).
- Viết spec `docs/specs/project/partner-base.md`, ghi `docs/plan.md`, `docs/glossary.md`, `docs/HANDOFF.md`. Chưa code.

## Người dùng đã chốt (trong chat)
- 7 lựa chọn — ghi trong spec, mục "Người dùng đã chốt". Câu 2 người dùng chọn mở thẳng file đối tác (đề xuất XREF không được chọn).

## Kiểm tra
- Chỉ tài liệu — không build, không test. Chưa thử dò phòng trên file mẫu.

## Còn dở / việc tiếp theo
- Người dùng duyệt spec (chặng N1–N4, mục "AI đề xuất") → N1, bắt đầu bằng thử dò vùng kín trên file mẫu.
