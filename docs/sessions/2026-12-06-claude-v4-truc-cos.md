# 2026-12-06 — Claude (Opus 5.5) — V4: Trục & Cos mới

Nhánh / PR: `claude/v4-truc-cos` (nền `claude/v3-mini-panel`, PR #78), PR (xem HANDOFF)

## Người dùng yêu cầu
- "v4" — làm chặng V4 theo lộ trình spec `docs/specs/ui/free-drawing.md` mục 8.

## Người dùng đã chốt (trong chat, hỏi từng câu)
- V4-1: mỗi lưới độc lập, mini panel Đồng bộ | Riêng; lưới cũ giữ Đồng bộ.
- V4-2: bảng gọn (Trục dọc / Trục ngang: khoảng + tên đầu, Mẫu ★, xem trước) → Vẽ → bấm điểm gốc; đoạn thò / bóng / Đồng bộ ở panel; ▸ Cấu kiện đi theo + Bảng đầy đủ.
- V4-3: chỉ lưu khi bấm ★ Lưu (không tự lưu mọi lưới), sắp theo tên.
- V4-4: trục cos bấm 2 điểm, T chọn tầng, panel tên / cos / Đồng bộ | Riêng / Bảng cao độ; chưa có tầng → tầng mặc định ⚙.
- V4-5: một PR.

## Đã làm
- Core: `PlacedGrid.Own` + `Source` / `Follow`, `GridStacking` theo Own, `GridQuick` (bảng gọn), `GridAxisDims` (dim ảo), `GridAxisEdits` chain (Cả dãy),
  `LevelAxis` (bố cục, `ParsePick`, `MatchLevel`, góc UCS), `BimKinds.LevelAxis`, `ShortcutSet` v9 (bỏ LT / XT), `CommandPlacements`.
- UI: `GridQuickDialog` + `GridQuickViewModel` (nhớ số / mẫu trên máy).
- Module Project: lệnh `TPA_GRID_QUICK` / `TPA_GRID_PLACE` / `TPA_GRID_SAVE` (jig `GridPlaceJig`), `TPA_LEVEL_AXIS` / `TPA_LEVEL_AXIS_EDIT` (`LevelAxes`,
  `LevelAxisPanelHost`, `LevelAxisQuickPanel`), panel lưới hai lớp mới (Cả dãy, Đồng bộ | Riêng, ★ Lưu, dim ảo Tab), tab Trục & Cos viết lại (thẻ lưới đã lưu),
  `ViewRenderer` dời trục cos Đồng bộ theo Bảng cao độ, bỏ `ProjectCommands.WorkingLevel`.
- Soát bằng agent ui-reviewer + cad-api-reviewer → đã sửa: ghi lưới Riêng bỏ qua block có chữ sửa tay chưa đọc lại, layer khóa khi dời trục cos, panel trục cos đúng bản vẽ,
  Esc ở bước chọn tầng thoát lệnh, nhắc / lỗi bảng gọn, nút không lấy focus, thông báo xóa thẻ.
- Tài liệu: spec "Kết quả V4", ADR-0026, plan, CHANGELOG, F 1387–1402, AGENTS mục 14, glossary, HANDOFF.

## Kiểm tra
- Test Core 1874 xanh. Build 2021 + 2025 xanh (chỉ cảnh báo cũ AnnotationRenderer). Ảnh dựng XAML ngoài AutoCAD: bảng vẽ lưới (bình thường / lỗi / mẫu ★), tab Trục & Cos
  có thẻ, panel trục cos, panel lưới đóng / mở Nâng cao — đúng bố cục.
- Chưa chạy AutoCAD — F 1387–1402.

## Còn dở / việc tiếp theo
- Đối tác đổi tên trục lưới Riêng → `GridPartnerApplier` vẫn ghi lưới chung; đoạn thò tự khớp dim chỉ lưới chung; trục cos COPY theo Bảng cao độ sau lần sửa đầu;
  grip nhiều lưới Riêng chậm (mỗi lưới một lần ghi); `GridLibraryChanged` là sự kiện tĩnh (VM tab sống suốt phiên — chưa gỡ đăng ký).
- Chặng tiếp: V6 (Triển khai) theo lộ trình spec mục 8.
