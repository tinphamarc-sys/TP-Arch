# 2026-10-27 — Claude Code (web) — G7: hoàn thiện lưới (mặt cắt dọc trục, mẫu cá nhân, hướng dẫn)

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #26 (cùng PR với G5 + G6 — chưa merge).

## Người dùng yêu cầu
- "G7" (sau G6). Chặng cuối của lưới trục v2.

## Đã làm
- Core:
  - `SectionRules.AlongAxis` / `AxisTitle` — mặt cắt dọc một trục thẳng.
  - `Grids/PersonalGridLibrary.cs` (mới) — thư viện mẫu lưới cá nhân; `GridTemplate.IsPersonal`.
  - `BeamRules.SetAxisLength` — ô Dài dầm cong = dài cung.
  - `AnnotationRules.BottomReserve(chains, fans, …)` — tên bản vẽ chừa dim quạt / cung.
  - Test `GridFinishTests` (5) — tổng 728 xanh.
- UI: `TPArch.UI.Grids.GridTemplateStore.cs` (`IGridTemplateStore`, `FileGridTemplateStore` — `%AppData%\TPArch\Grids\grid-templates.json`); bảng lưới: ô tên + Lưu mẫu
  / Xóa mẫu, danh sách mẫu có sẵn + ★.
- Module Công trình: `TPA_SECTION_VIEW` từ khóa Trục; `AnnotationRenderer.BottomDimReserve` dùng dim quạt. Module Cấu kiện: bảng nhỏ dầm dài cung.
- Tài liệu: hướng dẫn người dùng `docs/user-guide/luoi-truc-v2.md` (mới, link ở `docs/user-guide/README.md`); spec grid-v2 "Ghi chú G7" + dòng G7; F 476–481;
  HANDOFF; plan; CLAUDE.md module Công trình / Cấu kiện.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — theo dòng G7 của spec grid-v2; mặc định khi code ghi ở "Ghi chú G7")

## Kiểm tra
- Test Core: xanh (728). Biên dịch thử module + UI trên Linux (tham chiếu AutoCAD 2025): xanh. Build PR: chờ CI. Người dùng thử AutoCAD: chưa (F 444–481).

## Còn dở / việc tiếp theo
- Hết chặng G. Tiếp R6c (khối lượng → Excel / dự toán), R7, R8.
- Để sau bản 1: dim tạm tường / dầm cong + khi vẽ trục, mini panel chế độ vẽ trục, grip uốn đoạn thẳng thành cung, sàn / phòng đi theo lưới, dim góc / bán kính
  trong trích đoạn.
