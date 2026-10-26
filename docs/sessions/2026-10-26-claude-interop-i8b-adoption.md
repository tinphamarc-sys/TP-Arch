# 2026-10-26 — Claude Code (web) — Tương thích đối tác I8b: nhận nuôi block thư viện / nét tim tường

Nhánh / PR: `claude/interop-i8b-adoption` (đặt trên `claude/interop-i8-dynamic-blocks` = I8a, PR #18), PR riêng vào `main`.

## Người dùng yêu cầu
- "bat dau i8b".

## Người dùng đã chốt (trong chat)
- Không có quyết định mới (làm theo lộ trình I8b ghi ở spec / plan; PR riêng như I8a).
- Chọn kỹ thuật (ghi ở spec "Ghi chú I8b"): nét nhận nuôi = nét thẳng trên layer TIM TƯỜNG (nét mép đôi / có cung → sau).

## Đã làm
- Core: `Interop/CurvePath` (đường nét chở trong vân tay hiện trạng), `BimKinds.WallLine`; `Walls/WallAdoption.cs` (`AdoptedDoor`, `DoorAdoption`: Read /
  FindWall / Add; `WallLineAdoption`); `Interior/FurnitureAdoption.cs`; chữ dòng "thêm mới" trong bảng thay đổi. Test `WallAdoptionTests`,
  `FurnitureAdoptionTests` (600 xanh).
- Cad: `Interop/Adoption.cs` (`IAdopter`, `AdoptionCatalog`, `Adopters`: Register / Catalog / Capture / ScanCurves / TryGetPath).
- Module Tường: `DoorAdopter`, `WallLineAdopter`; Nội thất: `FurnitureAdopter`, `FurnitureLibrary.FileForBlock`; Đối tác: bộ quét nhận block thư viện + nét,
  bỏ dòng "thêm mới" đã có sẵn ở file của bạn, bộ chạy áp chuyển dòng thêm mới cho bộ nhận nuôi, lệnh `TPA_ADOPT` + nút "Nhận nuôi…".
- Tài liệu: spec interop "Ghi chú I8b"; plan; HANDOFF; AGENTS; F 379–386; CLAUDE.md module Tường / Nội thất / Đối tác.

## Kiểm tra
- Test Core: xanh (600). Biên dịch thử Cad + mọi module với AutoCAD.NET 25.0 trên máy chủ: không lỗi. Build thật: check `release` của PR.
- Người dùng thử AutoCAD: chưa (F 379–386).

## Còn dở / việc tiếp theo
- Nét mép tường đôi → tường (ghép cặp nét song song), polyline có cung → tường cong (sau G5).
- I8c: block động nội thất / cos / mặt cắt; rồi G1b.
