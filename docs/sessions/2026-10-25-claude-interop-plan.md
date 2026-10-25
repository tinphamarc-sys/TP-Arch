# 2026-10-25 — Claude Code (web) — kế hoạch tương thích đối tác (chặng I)

Nhánh / PR: `claude/interop-plan` (đặt trên `claude/tags-v3-block-attr` / PR #6), PR vào `main` (link trong chat cuối phiên)

## Người dùng yêu cầu
- Lên kế hoạch bổ sung quy tắc phát triển quan trọng:
  - đối tác không cài TP-Arch dùng AutoCAD thường vẫn quản lý, chỉnh được mọi thứ tool tạo ra;
  - người có tool nhận lại file thì tool quét, đọc thay đổi, chuẩn hóa theo BIM; có tab quản lý thay đổi;
  - gợi ý: mọi thư viện / cấu kiện / ký hiệu là block có thuộc tính (reference, attribute, definition, block động).
- 5 ảnh block công ty làm tham khảo: cửa động CUADI - MB - 1C, ký hiệu cửa tròn, cos level_elev, ký hiệu mặt cắt NT_Ky hieu cat doi,
  EATTEDIT.

## Đã làm (chỉ tài liệu, chưa code)
- Spec `docs/specs/interop/README.md`: mục tiêu, hiện trạng, 6 nguyên tắc, ràng buộc kỹ thuật (API không tạo được block động; block ẩn
  danh của block động; XRecord với COPY / EXPLODE; BricsCAD / ZWCAD), bộ quét (vân tay, mục lục, 9 loại thay đổi), tab Thay đổi, mức hỗ
  trợ theo 12 loại đối tượng, lộ trình I0–I7, Q1–Q5.
- ADR-0011. AGENTS.md: mục "Nguyên tắc cốt lõi: tương thích đối tác"; quy tắc bất biến 5 thêm "quét trước khi sinh lại".
- plan.md: chặng I. HANDOFF.

## Người dùng đã chốt (trong chat)
- Mục tiêu + hướng (block có thuộc tính / block động, đọc lại thay đổi, tab Thay đổi) → AGENTS.md, ADR-0011, spec.
- Chi tiết Q1–Q5: CHƯA chốt.

## Kiểm tra
- Không đổi code. Test Core vẫn 423 xanh (từ PR #6).

## Còn dở / việc tiếp theo
- Người dùng duyệt Q1–Q5.
- Rồi I1: `BimSignature`, `ObjectIndex`, `ChangeScanner`, `ParamMap`, mẫu trên tag. Rồi I2 tab Thay đổi.
