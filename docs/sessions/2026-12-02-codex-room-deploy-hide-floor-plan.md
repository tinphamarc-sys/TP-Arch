# 2026-12-02 — Codex — Ẩn bản vẽ lát sàn khi triển khai nhanh

Nhánh / PR: `codex/room-deploy-hide-floor-plan`, https://github.com/tinaphamarc-sys/TP-Arch/pull/70

## Người dùng yêu cầu
- Khi bấm Triển khai phòng, không tự xuất hiện bản vẽ mặt bằng lát sàn.

## Đã làm
- Luồng không mở bảng loại kịch bản phủ lát sàn khỏi danh sách mẫu; bảng thiết lập vẫn giữ đầy đủ kịch bản để người dùng chọn.
- Cập nhật spec, changelog, handoff và plan.

## Người dùng đã chốt (trong chat)
- Sửa để triển khai nhanh không tự tạo bản vẽ lát sàn; vẫn cho chọn trong bảng thiết lập.

## Kiểm tra
- Chưa chạy test / build và chưa thử AutoCAD theo yêu cầu người dùng; chờ CI của PR.

## Còn dở / việc tiếp theo
- Tạo PR, đợi release CI, rồi gửi người dùng nhánh để tự thử AutoCAD.

