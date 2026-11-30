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

## Lượt 2 (4 ảnh thử)

Người dùng: ô rộng khe rèm không chỉnh được; khe LED phải hiện đúng rộng trên mặt bằng, mặt cắt thiếu dây LED; vẽ được bằng mọi lệnh CAD (REC…); nút cập nhật tối khi chưa
đổi gì; cập nhật bị lag. Hỏi 1 câu (vẽ khe LED thế nào) → "dùng lệnh vẽ mặc định, ví dụ rec" → nút chỉ đặt layer, khe LED = tim vẽ tự do, tool hiện đúng rộng.

- Đo trước khi sửa: mỗi lần vẽ ~0,8 s / bộ, trong đó ~100 `RotatedDimension` ~635 ms → `DeployDimReuse` (giữ dim cùng hình): ~0,2–0,4 s / bộ.
- Bỏ gọi PLINE; `CurvePoints` đọc thêm ARC / CIRCLE / ELLIPSE / SPLINE; bộ theo dõi không đưa nét trần vào đồng bộ tự động, đặt cờ cho nút ✓ (`CeilingUiState`).
- Test 1620; build Release 3 bản. AI thử AutoCAD 2021: REC + CIRCLE hạ 200, không vẽ lại giữa chừng, ✓ sáng → mờ sau cập nhật, layer trả về; khe LED REC đúng rộng + dây LED
  mặt cắt A; ERASE → ✓ sáng, 0 lần vẽ lại. CHƯA thử: đổi rộng khe rèm trên panel trong AutoCAD (có unit test), bấm nút bằng chuột, ELLIPSE / SPLINE, AutoCAD 2025 / 2026.
- Công cụ thử: `MainWindowHandle` của AutoCAD thử đổi sang cửa sổ dòng lệnh nổi → script tìm cửa sổ theo tiêu đề; gõ toạ độ vào PLINE phải dùng biểu thức LISP.

## Còn dở / việc tiếp theo

- Người dùng thử F 1174–1182. Phát hành v0.3.5 còn chờ kho Artifacts GitHub tính lại (phiên `2026-11-27-claude-nen-doi-tac.md` lượt 23).
