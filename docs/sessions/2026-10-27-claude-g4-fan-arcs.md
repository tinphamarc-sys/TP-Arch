# 2026-10-27 — Claude Code (web) — G4: lưới quạt + trục cung (dim góc / bán kính, mặt cắt, trích đoạn, bóng tên)

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #24), PR mới vào `main`.

## Người dùng yêu cầu
- "lam g4" (sau khi merge PR #24 = G2 + G3).

## Đã làm
- Core:
  - `GridLayout`: trục quạt mặc định chỉ bóng đầu ngoài; `PushBubbles` đẩy bóng chồng nhau + `LaidOutAxis.Leaders`; `GridObjects.BubbleTags` theo đầu có bóng.
  - `Project/Annotations.cs`: `FanDim`, `AnnotationRules.FanDims` (góc từng bước + tổng, bán kính), `RequiredFanOverhangs`; `GridOverhangNeeds.Apply` mọi loại nhóm,
    làm tròn bỏ sai số.
  - `SectionRules.AxisCrossings` cắt qua cung; `DetailRules.ClipAxes` / `ClipArc` / `Layout` (khúc cung, dim nhóm xiên, `DimLine.TextRotation`).
  - Test: `FanViewTests` (mới), `GroupDimTests` (+ quạt), `GridLayoutTests` (đẩy bóng, quạt) — 666 xanh.
- Cad / module: `GridRenderer` vẽ đường gãy; `AnnotationRenderer` dim góc / bán kính; `DetailRenderer` vẽ cung + chữ dim xoay. UI: ảnh xem trước có đường gãy
  + dim quạt.
- Tài liệu: spec grid-v2 "Ghi chú G4" + dòng G4; F 437–443; HANDOFF; plan; CLAUDE.md module Công trình.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — mặc định chốt khi code ghi ở spec grid-v2 "Ghi chú G4")

## Kiểm tra
- Test Core: xanh (666). Module + UI biên dịch thử với AutoCAD.NET 25.0 (net8) trên máy chủ: được. Build PR: xem check `release`.
  Người dùng thử AutoCAD: chưa (F 406–443).

## Còn dở / việc tiếp theo
- G5 cấu kiện cong. Nhỏ: tên bản vẽ chưa chừa chỗ cho dim quạt phía dưới; trích đoạn chưa có dim góc / bán kính.
