# 2026-10-27 — Claude Code (web) — G5a: tường cong

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #25), PR mới vào `main`.

## Người dùng yêu cầu
- "lam g5" (sau khi merge PR #25 = G4). Phiên này làm phần tường cong (G5a); dầm cong, diện tích sàn / phòng theo cung thật, vẽ cung bằng chuột để G5b.

## Đã làm
- Core:
  - `Walls/WallPath.cs` (mới): `WallArc`, `WallPath.Points` (chia dây cung võng ≤ 0,5 mm), `SegmentSources` / `SegmentGroups`, `Arcs`, `ArcOf`, `BulgeOf`,
    `LengthAt` / `CenterLength`, `Clean`, `FromCurve`, `Curves`. `Wall.Points` dùng `WallPath.Points` → mọi hình học cũ (nối, cửa, hatch, mặt cắt, 3D,
    phòng, sàn) chạy với tường cong.
  - `WallValidator`: bỏ chặn bulge, kiểm bán kính phía trong cung. `WallGeometry.SegmentLimits` gộp nách theo cung; má cửa / ký hiệu cửa trên cung.
    `OpeningPlacementSolver.TryGap` nhận cửa ở dây cung khác của cùng cung.
  - `WallQuantities`: L theo cung thật (bù đầu tường hở), mỗi cung một đoạn, `LeftFaceLength` / `RightFaceLength` cho trát hai mặt.
  - `WallTransform`: MIRROR đổi dấu bulge, `ReversePath` chuyển bulge đúng đoạn.
  - `SectionSolid.Arc` / `Sequence` / `Curved`; `SectionCutter.Build` gộp dây cung liền nhau ở mặt đứng (`MergeHoles`); `DetailStations` bỏ dây cung.
  - `AnnotationRules.WallTags`: một tag mỗi cung (`SourceId` `<id>:a<đoạn>`).
  - `WallTemplate.CreateWall(IEnumerable<WallVertex>, …)`; `AxisSplitter.SplitCurves` + `Same(Curve2…)`; `GridHosts.Match(…, mid)` cho nhịp cung.
  - Test: `WallPathTests` (mới, 24 test) + `GridHostsTests.Curved_Wall_Piece_Matches_Arc_Span` — tổng 691 xanh.
- Module Tường: `TPA_WALL_FROMCURVE` nhận polyline có cung / ARC / CIRCLE (`TryGetVertices`); `TPA_WALL_ASSIGN` nhận cung / đường tròn + trục cung của
  lưới (`CurvesOf`, `SplitCurves`, `WallPath.FromCurve`).
- Tài liệu: spec grid-v2 "Ghi chú G5a" + dòng G5; spec wall-data (bulge); F 444–453; HANDOFF; plan; CLAUDE.md module Tường.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — mặc định chốt khi code ghi ở spec grid-v2 "Ghi chú G5a": dữ liệu giữ cung thật, hình học chia dây cung, khối lượng công thức cung)

## Kiểm tra
- Test Core: xanh (691). Biên dịch thử module trên Linux (tham chiếu AutoCAD 2025): xanh. Build PR: chờ CI. Người dùng thử AutoCAD: chưa (F 444–453).

## Còn dở / việc tiếp theo
- G5b: dầm cong (nhịp cung), diện tích sàn / phòng theo cung thật, vẽ tường cong bằng chuột (`TPA_WALL_DRAW`), grip giữa cung, dim tạm tường cong,
  nét mép tường vẽ bằng cung thật (giờ là polyline nhiều đỉnh).
