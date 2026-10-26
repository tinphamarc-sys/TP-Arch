# 2026-10-25 — Claude Code (web) — tương thích đối tác: kế hoạch + I1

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

## Lượt 2 — người dùng trả lời Q1–Q5
- Q1 theo đề xuất. Người dùng hỏi vì sao tool tự tạo được block thuộc tính mà không tạo được block động → đã giải thích, ghi vào spec
  (ràng buộc kỹ thuật).
- Q2: bảng thay đổi; áp từng mục + nút áp hết; mục có thể lỗi do xung đột → cảnh báo, để người dùng tự sửa bằng tool; không được làm hỏng
  file / đối tượng.
- Q3 theo đề xuất. Q4: người dùng chọn file / thư mục đối tác rồi quét. Q5: làm ngay, nâng cấp mọi đối tượng đã có, mọi phát triển sau
  theo hướng này.
- Đã ghi: spec (quyết định, so 3 chiều, tab Đối tác + áp an toàn, lộ trình I1–I8), ADR-0011, AGENTS.md (nguyên tắc 4, 7), plan, HANDOFF.

## Đã làm thêm (I1)
- Core `src/Core/TPArch.Core/Interop/` (BimFingerprint, ChangeScanner, AttributeValues) + test (+39).
- Cad `Interop/Fingerprints.cs`, `EnvelopeStore.WriteKey / ReadKey`.
- Module mới `src/Modules/TPArch.Module.Partner/` (IndexWriter, PartnerScanner, TPA_PARTNER_SCAN), thêm vào `TPArch.sln` (sửa tay vì
  `dotnet sln add` không chạy trên máy ảo).
- Tag đóng vân tay (`AnnotationRenderer.InsertTag`, `TagPlacement.SourceId`).
- Cheatsheet: BeginSave (chưa kiểm chứng), block động, ReadDwgFile.

## Kiểm tra
- Test Core: 462 xanh.
- Lớp Cad + module Partner biên dịch được trên máy ảo (tắt WPF / WinForms, `EnableWindowsTargeting`). Module Project / Settings chờ
  build `release` của PR.
- Người dùng thử AutoCAD: chưa (F 287–291).

## Còn dở / việc tiếp theo
- I2: tab Đối tác + áp an toàn + nhật ký + bộ áp cho tag. Rồi I3 → I8, rồi G1b.
