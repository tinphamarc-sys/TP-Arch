# 2026-10-26 — Claude Code (web) — G2b: dim xiên + đoạn thò theo nhóm, cột xoay theo trục, cấu kiện lưu `host`

Nhánh / PR: `claude/jolly-feynman-2xr104` (nối tiếp G2a, cùng PR #24 vào `main`).

## Người dùng yêu cầu
- "G2B" (sau khi PR #24 G2a xanh, chưa merge).

## Đã làm
- Core:
  - `Project/Annotations.cs`: `DimChains(GridSystem, …)` theo nhóm (lưới vuông góc = bản cũ y hệt), `SideChains` tách từ bản cũ, `DimChain.FrameAngle`
    / `GroupId` / `Local`, `RequiredAxisOverhangs` + `GridOverhangNeeds` (đoạn thò từng đầu trục theo nhóm, `Apply`, `Short`), `BottomReserve` theo
    điểm thấp nhất đường dim.
  - `Grids/GridHosts.cs`: `GridNodeHost` (cột: nút + du / dv + turn), `GridSpanHost` (dầm / tường: trục + nút–nút + lệch), `ForNode`, `Center`, `ForSpan`,
    `Match`. `Column.Host`, `Beam.Host`, `Wall.Host` (trường tùy chọn, không tăng version).
  - `ColumnRules.GridNodes`: cột xoay theo trục U tại nút; `GridNode` thêm trục U / V; `ColumnRules.Attach`. `GridSpan.Host`, `BeamRules.Attach`,
    `AttachBetween`, `SpanBetween`.
  - Test: `GroupDimTests`, `GridHostsTests` — 650 xanh.
- Module Công trình: `AnnotationRenderer` vẽ dim theo khung nhóm; `TPA_DIM_AUTO` chỉnh đoạn thò theo nhóm (`SetSharedGrid`), hết `ToAxisGrid`.
- Module Cấu kiện: cột / dầm lưu `host` khi đặt theo lưới. Module Tường: Áp tường lên lưới lưu `host`.
- Tài liệu: spec grid-v2 "Ghi chú G2b" + dòng G2 + mục gắn cấu kiện (không tăng version); F 419–426; HANDOFF; plan; CLAUDE.md các module.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — mặc định chốt khi code ghi ở spec grid-v2 "Ghi chú G2b")

## Kiểm tra
- Test Core: xanh (650). Module biên dịch thử với AutoCAD.NET 25.0 (net8) trên máy chủ: được. Build PR: xem check `release`.
  Người dùng thử AutoCAD: chưa (F 406–426).

## Còn dở / việc tiếp theo
- G3 (sửa trục trên bản vẽ). G4: dim góc + bán kính cho quạt / cung. G6: đọc `host` (kiểm vị trí khớp trước khi dịch — xem spec).
