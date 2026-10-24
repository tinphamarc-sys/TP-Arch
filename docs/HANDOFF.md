# Bàn giao — trạng thái hiện tại

> AI nào mở phiên mới: đọc `AGENTS.md` rồi file này. Cuối phiên: cập nhật file này (ghi đè, giữ ngắn ~1 trang) +
> viết nhật ký trong `docs/sessions/`. Lịch sử chi tiết ở `docs/sessions/`, kế hoạch đầy đủ ở `docs/plan.md`.

Cập nhật: 2026-10-24 — Claude Code (web)

## Đã phát hành

- **v0.1.0** (24/10) — bản cài đầu tiên ở GitHub Releases; người dùng đã cài và chạy được trên máy khác.

## Đang làm / vừa xong

- Đóng gói + phát hành tự động (ADR-0008) — xong, đã merge (PR #1).
- Bộ nhớ chung cho nhiều AI: `AGENTS.md` (gốc), `CLAUDE.md` / `GEMINI.md` trỏ về, file này, `docs/sessions/`,
  hướng dẫn cho người dùng `docs/HUONG-DAN-QUY-TRINH.md` — xong, đã merge (PR #2).
- `THU-NHANH.bat` (người dùng chỉ vibe code trên web): chọn nhánh GitHub → build → cài vào AutoCAD trên PC — xong, đã merge (PR #3).
- Lưới trục v2 bản 3 (ADR-0009, spec `docs/specs/project/grid-v2.md`): nhóm trục lưu tường minh + gắn nút / trục, cấu kiện gắn cặp
  mã trục + độ lệch tâm, Nét CAD → trục + Kiểm tra lưới lên G2 — người dùng đồng ý cả 4 ý 24/10; chỉ sửa tài liệu — xong, đã merge (PR #4).
- **G1a** (Core lưới v2: `Curve2`, `GridSystem`, `GridLayout`, `GridSuggest`, `GridLint`, `GridEditor`, migration v1 → v2) — xong code + 63 test
  (tổng 371 xanh), nhánh `claude/g1a-grid-core`. Chưa nối vào AutoCAD → không cần thử trong AutoCAD. Chi tiết: spec grid-v2 "Ghi chú G1a".
- **Sửa R6b theo ảnh thử G0 (24/10)**, nhánh `claude/r6b-dim-fixes` (đặt trên nhánh G1a): tên bản vẽ đè dim phía dưới → tên xuống dưới
  dim; lớp chi tiết lặp lại lớp trục ("40 3600 3600 3600 40") khi mặt ngoài không có cửa → bỏ, chỗ nối các đoạn tường không thành điểm
  dim; chuỗi còn lại xếp sát vào. Spec `docs/specs/project/annotations.md`. Chờ người dùng thử lại bằng THU-NHANH.bat.

## Cách người dùng làm việc (chốt 24/10)

- Vibe code **chỉ trên web** (claude.ai…). PC `D:\Vide code\TP-Arch` = bản sao để thử, không sửa tay.
- Cuối phiên AI báo **tên nhánh** → người dùng chạy `THU-NHANH.bat` → thử trong AutoCAD → merge PR → tự phát hành.

## Việc tiếp theo (theo thứ tự, `docs/plan.md`)

1. **G0**: người dùng thử R6b 24/10 (ảnh: dim 4 phía, tên đè dim dưới, lớp chi tiết thừa) → đã sửa, chờ thử lại nhánh
   `claude/r6b-dim-fixes`; tag tường + cửa (mục F 253–262) chưa báo. Đạt → G1b.
2. **G1b**: chuyển 26 file / 95 chỗ dùng `AxisGrid` / `GridGeometry` sang `GridSystem` + `GridLayout` (danh sách việc ở dòng G1b của
   spec grid-v2), giao diện chưa đổi; nghiệm thu = làm lại mục F cũ liên quan trục, kết quả y hệt.
3. G1b → G7, rồi mới R6c (khối lượng → Excel), R7 (in hàng loạt), R8 (test máy sạch).

## Chờ người dùng thử trong AutoCAD

- R6b: bản sửa dim 24/10 (`claude/r6b-dim-fixes`) + tag tường / cửa — mục F 253–262.
- R3d: bê tông, ván khuôn khớp tính tay.
- R2f: dim tạm mặt lõi → mặt lõi.

## Ghi chú kỹ thuật đang mở

- Build Release có 10 cảnh báo nullability `OnImpliedSelectionChanged(object sender…)` ở `PlanSelectionWatcher`,
  `ColumnSelectionWatcher`, `SheetService` — vô hại, dọn khi sửa các file đó (đổi thành `object? sender`).
- GitHub cảnh báo actions dùng Node.js 20 (checkout / setup-dotnet / upload-artifact @v4) — nâng phiên bản khi có bản mới.
- AutoCAD 2027 (gói NuGet AutoCAD.NET 26.x) chưa hỗ trợ — xem ADR-0008.
