# 2026-10-27 — Claude Code (web) — G5b: dầm cong, vẽ cung bằng chuột, sàn / phòng diện tích cung thật

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #26 (cùng PR với G5a — chưa merge).

## Người dùng yêu cầu
- "G5B" (sau G5a tường cong).

## Đã làm
- Core:
  - `Geometry/ArcFit.cs` (mới): `BulgePoint`, `Compress` (nhận lại cung thật từ dây cung), `SignedArea` / `Area` / `Length` / `Perimeter` (công thức cung),
    `BulgeThrough`, `TangentBulge`, `EndTangent`, `MidPoint`, `SegmentLength`, `Densify`. `Polyline2.Chains`.
  - Dầm cong: `Beam.Bulge` (trường mới có mặc định, không tăng version), `BeamRules.ArcOf / AxisPoints / ChordCount / AxisLength / Middle / Outline / Pieces`,
    `Edges` + `ClearLength` theo cung, `Create(…, bulge)`, `GridSpan.Bulge` + `GridSpans` gồm nhịp cung. `ComponentSchedule` vật che `Pieces`, `SlabOver` giữa cung;
    `SectionSolids.FromBeam` dùng `Outline`; `ComponentObjects.MoveBeam` lật đổi dấu bulge.
  - `SlabRules.Area / Perimeter`, `RoomRules.Area / Perimeter` theo `ArcFit`.
  - `WallGripRules.ArcMids / MoveArcMid`.
  - Test: `ArcFitTests` (9), `BeamCurveTests` (9), `SlabTests` + `RoomTests` (+1 mỗi file), `WallPathTests` (+1) — tổng 712 xanh.
- Cad: `EntityFactory.CreateArcPolyline` (polyline có cung, Plinegen khi có cung); hatch `FillHatch` gộp dây cung thành cung.
- Module Tường: `TPA_WALL_DRAW` từ khóa Cung / Qua / Thẳng + xem trước theo con trỏ (PointMonitor); grip giữa cung; nét tường vẽ bằng cung thật.
- Module Cấu kiện: `BeamRenderer` (vật che `Pieces`, dầm cong vẽ polyline có cung, MIRROR đổi dấu bulge), `BeamJig` + `TPA_BEAM_DRAW` từ khóa Cung,
  `TPA_BEAM_GRID` nhịp cung → dầm cong, `SlabRenderer` biên có cung + dây cung dầm cong cho `RegionFinder`. Nội thất: `RoomHighlight` tô biên có cung.
- Tài liệu: spec grid-v2 "Ghi chú G5b" + dòng G5; spec beams (trường `bulge`); F 454–465; HANDOFF; plan; CLAUDE.md module Tường / Cấu kiện.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — mặc định chốt khi code ghi ở spec grid-v2 "Ghi chú G5b")

## Kiểm tra
- Test Core: xanh (712). Biên dịch thử module trên Linux (tham chiếu AutoCAD 2025): xanh, không cảnh báo mới. Build PR: chờ CI. Người dùng thử AutoCAD:
  chưa (F 444–465).

## Còn dở / việc tiếp theo
- G6: cấu kiện đi theo lưới (đọc `host`). G7: dim tạm tường / dầm cong, grip uốn đoạn thẳng thành cung, ô "Dài cung" trên bảng nhỏ dầm.
