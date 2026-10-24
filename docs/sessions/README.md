# Nhật ký phiên làm việc

Mỗi phiên AI (Claude, Codex, Gemini, Copilot, Cursor…) viết MỘT file khi kết thúc: `YYYY-MM-DD-<công-cụ>-<việc>.md`.
Mục đích: AI sau (khác công cụ, khác model) biết đã làm gì, đã chốt gì và vì sao — các AI không đọc được chat của nhau.
Trạng thái hiện tại tóm tắt ở `docs/HANDOFF.md`; file ở đây là lịch sử, không sửa file cũ.

## Mẫu

```markdown
# <YYYY-MM-DD> — <công cụ / model> — <việc>

Nhánh / PR: <tên nhánh>, <link PR>

## Người dùng yêu cầu
- ...

## Đã làm
- ... (file chính đã sửa)

## Người dùng đã chốt (trong chat)
- ... (đồng thời đã ghi vào spec / plan / ADR nào)

## Kiểm tra
- Test Core: xanh / đỏ (số test). Build PR: xanh / đỏ. Người dùng thử AutoCAD: chưa / đạt / lỗi gì.

## Còn dở / việc tiếp theo
- ...
```
