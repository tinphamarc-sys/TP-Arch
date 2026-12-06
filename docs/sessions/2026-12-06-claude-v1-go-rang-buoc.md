# 2026-12-06 — Claude (Opus 5.5) — V1: gỡ ràng buộc "phải tạo … trước"

Nhánh / PR: `claude/v1-go-rang-buoc` (nền `claude/ve-tu-do-plan`, PR #75), PR (xem HANDOFF)

## Người dùng yêu cầu
- "bắt đầu" — làm chặng V1 theo kế hoạch đã chốt (spec `docs/specs/ui/free-drawing.md`, câu 9: gỡ ràng buộc trước).

## Đã làm
- Lưới: `GridAxisEditSync.MarkHandShapes` — trục sửa không nhận → giữ hình (Hand) thay vì vẽ về; câu báo Core `GridAxisSync` đổi theo.
- Core `ProjectRules.EffectiveLevels` (vạch cos theo ⚙ khi chưa có tầng, chỉ để vẽ) → `SectionRenderer`; bỏ chặn tầng ở `CreateVerticalView`.
- Cos tự do: `ViewRules.MarkText` (LevelId rỗng = cos tuyệt đối), `SymbolObjects.ApplyLevelMark` (tầng đã xóa / tự do → giữ số sửa), `LevelMarkCommand` phím C.
- Cột / dầm theo lưới không lưới → `PlaceColumns` / `DrawBeams`; vẽ trục không lưới → `GridForm`.
- Đặt phòng: `RoomCommands.TraceCadBoundary` (`Editor.TraceBoundary`) khi không có / chưa khép tường tool → `FixedBoundary`.
- Chuẩn hóa xref: `AskLevel` không tầng → "" (chưa gán tầng).
- Tài liệu: spec mục 5 bảng kết quả + phần để V2 / V6 / V8 / V9, plan, CHANGELOG, F 1360–1366, HANDOFF.

## Người dùng đã chốt (trong chat)
- Không có điểm mới (theo 9 câu của V0).

## Kiểm tra
- Test Core 1826 xanh (thêm `Effective_Levels_Fall_Back_To_Settings_On_An_Empty_Drawing`, `Free_Or_Orphan_Level_Mark_Keeps_The_Typed_Cos`, cos tự do trong
  `Mark_Text_Uses_Level_Elevation_Plus_Offset`). Build 2021 + 2025 xanh, không cảnh báo mới. Chưa chạy AutoCAD (AutoCAD người dùng đang mở) — F 1360–1366.

## Còn dở / việc tiếp theo
- V2: thanh icon 7 ô, bảng lệnh → chỗ bấm + test, bỏ Quy trình / ô tầng / khung tầng, từ khóa `[Lưới/Nét]` (thử chữ có dấu trước).
