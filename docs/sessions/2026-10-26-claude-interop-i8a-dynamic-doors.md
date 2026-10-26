# 2026-10-26 — Claude Code (web) — Tương thích đối tác I8a: cửa dùng block động

Nhánh / PR: `claude/interop-i8-dynamic-blocks` (đặt trên `claude/jolly-feynman-2xr104` = I7d, PR #17), PR riêng vào `main`.

## Người dùng yêu cầu
- "có theo dõi, sau đó thực hiện i8" → bật theo dõi PR #17 (đã xanh), làm I8.

## Người dùng đã chốt (trong chat, 26/10)
- I8 đưa lên **PR riêng** (nhánh mới nối tiếp I7d), không gộp vào PR #17.
- Chia I8; phiên này làm **cửa block động trước** (I8a); nhận nuôi (I8b) và block động loại khác (I8c) sau. Đã ghi vào spec interop + plan.

## Đã làm
- Core: `Walls/DynamicDoors.cs` — `DoorBlockMap` (bảng ánh xạ tham số động / thuộc tính → thông số cửa), `DynamicDoors` (Suggest, Values, Attributes,
  ScalesByParameter, ToAnchorChanges, CopyAnchor, Is); `OpeningStyle.Dynamic` (trường tùy chọn mới); `OpeningSync.Apply` quy đổi cửa block động;
  `OpeningSymbolGeometry.PlaceBlock` tỷ lệ 1 khi có tham số rộng. Test `DynamicDoorsTests` (589 xanh).
- Cad: `Interop/DynamicBlocks` (đọc / đặt tham số động).
- Module Tường: `WallRenderer.RenderDynamicDoor`; `DoorBlocks.ExportDefinition` + `Ensure` giữ block động; `WallCommands.DynamicDoors.cs` (Gắn block
  động, sửa ánh xạ ở dòng lệnh); nút "Gắn block động…" (Thư viện cửa); grip động không bị grip tool che; đồng bộ / bộ áp đối tác: trường `dyn:`, điểm
  neo bản sao.
- Tài liệu: hướng dẫn `docs/user-guide/block-dong-cua.md`; spec interop "Ghi chú I8a" + lộ trình I8a–I8c; plan; HANDOFF; AGENTS; F 370–378;
  pitfalls; CLAUDE.md module Tường.

## Kiểm tra
- Test Core: xanh (589). Biên dịch thử Cad + mọi module với AutoCAD.NET 25.0 trên máy chủ (XAML thay bằng lớp giả): không lỗi. Build thật: check
  `release` của PR.
- Người dùng thử AutoCAD: chưa (F 370–378) — cần vẽ block động theo hướng dẫn trước.

## Còn dở / việc tiếp theo
- Chưa kiểm chứng: hình block động khi lật bằng reference + tham số lật = 0; chép block động qua file thư viện (`WblockCloneObjects`).
- I8b nhận nuôi (block thư viện đối tác chèn thêm, nét CAD → tường); I8c block động nội thất / cos / mặt cắt; rồi G1b.
