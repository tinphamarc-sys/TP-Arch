# 2026-10-27 — Claude Code (web) — Tầng hầm + bảng tầng & cao độ trực quan hơn

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #27 (cùng PR với I9 + G8 — chưa merge).

## Người dùng yêu cầu
- Ảnh bảng "Thiết lập tầng & cao độ công trình": "review và nâng cấp giao diện thao tác trực quan hơn, nâng cấp thêm trường hợp có tầng hầm, nên cos âm chưa
  thấy hiện trên xem trước".

## Đã làm
- Core `ProjectRules`:
  - `Generate` thêm tầng hầm (`basementHeights` từ trên xuống, giữ tên hầm đã sửa); `BasementPrefix = "Hầm"`.
  - `GroundElevation` (Nền ≤ 0 hoặc ±0.000), `IsBasement`.
  - `TryParseCos` (mét hoặc mm).
  - `Above` bỏ qua Nền cho tầng hầm → cao Hầm 1 tới sàn tầng 1.
  - Test thêm trong `ProjectRulesTests` — tổng 758 xanh.
- Bảng tầng (`LevelsDialog`):
  - gõ nhanh xếp thành lưới nhãn / ô, thêm ô **Tầng hầm** (↓ từ tầng 1 xuống), chữ hướng dẫn ↑ / ↓;
  - nút **+ Thêm tầng hầm**;
  - bảng bỏ cột "Cos (mm)", cột **Cos** sửa được (gõ m hoặc mm), thêm cột **Loại** (Hầm / Nền / Mái);
  - tóm tắt ghi số hầm.
- Ảnh xem trước (`ElevationPreview`, dùng cả trên tab):
  - vạch mặt đất nâu + gạch đất;
  - vùng ngầm tô nâu nhạt;
  - chữ tầng hầm xanh dương;
  - khung ảnh luôn gồm mặt đất.
- Tài liệu: spec `docs/specs/project/README.md` (Quy tắc + Tab), F 501–507, HANDOFF, plan (dòng TH), CLAUDE.md module Công trình.

## Người dùng đã chốt (trong chat)
- Có tầng hầm; cos âm phải hiện trên xem trước — ghi ở spec project README mục Quy tắc.
- Mặc định khi code:
  - mặt đất = Nền (nếu có) hoặc ±0.000;
  - tên "Hầm 1" ngay dưới tầng 1;
  - Hầm 1 cao tới sàn tầng 1, không tới Nền.

## Kiểm tra
- Test Core: xanh (758).
- Biên dịch thử module + UI trên Linux: xanh.
- Build PR: chờ CI.
- Người dùng thử AutoCAD: chưa (F 482–507).

## Còn dở / việc tiếp theo
- Bảng chưa tự sắp lại dòng khi sửa cos làm đổi thứ tự (sắp lại sau Tạo tầng / thêm / xóa / mở lại bảng).
- Tiếp R6c, R7, R8.
