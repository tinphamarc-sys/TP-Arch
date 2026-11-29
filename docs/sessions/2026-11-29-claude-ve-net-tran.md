# 2026-11-29 — Claude Code: vẽ nét trần bằng PLINE (nhánh `claude/ve-net-tran`, từ `main` sau PR #60)

## Người dùng yêu cầu

Công cụ giúp vẽ các kiểu nét trần trên mặt bằng bằng PLINE mặc định của CAD, nút gọn, tool tự chọn đúng layer; vẽ xong "lưu lại" thì mặt cắt tự cập nhật.

## Người dùng đã chốt (grill-me 5 câu — spec `docs/specs/project/deploy-components.md` "Vẽ nét trần bằng PLINE")

Nút trên tab Triển khai · "lưu" = nút ✓ Cập nhật · khe rèm vẽ tự do như giật cấp · khe rèm = khung kín · giật cấp hỏi cao ngay khi vẽ, nhớ số cũ.

## Đã làm

- Lệnh `TPA_CEILING_STEP / _CURTAIN / _LED / _APPLY` (`Commands/ProjectCommands.CeilingDraw.cs`, `Services/CeilingDrawSession`), nút tab Triển khai + ribbon.
- Dữ liệu `Room.CurtainSlots` (khung khe rèm kín); `CeilingRules.Pockets / HasFeatures / FromPolygons(…, raises)`; mặt bằng vẽ khung; đọc lại: kín = khung, mở = theo cạnh.
- Đang vẽ thì bộ theo dõi không đồng bộ khi nét 3 layer đổi.

## Kiểm tra

- 1616 test; build Release 2021 / 2025 / 2026.
- AI thử AutoCAD 2021 (bản chép file đối tác; toạ độ nhập bằng biểu thức LISP vì gõ giả lập toạ độ vào PLINE thường cũng mất dòng): hỏi mặt bằng → hỏi cao −150 / −200 →
  PLINE gốc trên đúng layer, layer cũ trả lại; không vẽ lại giữa chừng; ✓ → mặt cắt A / B hạ đúng vùng −200, hốc khe rèm 150 đúng chỗ; nét LED cố ý ngoài phòng → báo "1 nét
  chưa nhận". Lỗi tìm ra khi thử: so `Database` bằng `ReferenceEquals` → vẫn tự vẽ lại giữa phiên (sửa `==`).
- Chưa kiểm: bấm nút trên tab / ribbon bằng chuột, nhắc "chưa khép kín", khe LED nằm trong phòng, AutoCAD 2025 / 2026.

## Còn dở / việc tiếp theo

- Người dùng thử F 1174–1178. Phát hành v0.3.5 còn chờ kho Artifacts GitHub tính lại (phiên `2026-11-27-claude-nen-doi-tac.md` lượt 23).
