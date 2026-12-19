# 2026-12-19 — Claude (Opus 5.5) — Hốc tường bám mặt vữa

Nhánh / PR: `claude/hoc-lech-tuong` (nền main 19831ce = 0.5.7)

## Người dùng yêu cầu
- Ảnh mini panel Hốc tường 600 × 2800, bậu 0, "hốc xuyên · tường 100"; polyline hốc lệch vào trong so với nét tường (mũi tên): "hốc tường tool tạo ra lệch với tường",
  "kiểm tra lỗi hình trên".

## Đã làm
- Gốc lỗi: tường TP-Arch có vữa — `NicheJig.Collect` rê theo mép lõi (`shape.LeftEdge / RightEdge`), `NicheRules.Best / HostOutline / ToWorld` tính từ `layout.LeftFace / RightFace`
  → miệng hốc lùi vào đúng bề dày vữa; nét vữa vẫn bị cắt trong khoảng hốc nên trông lệch.
- Core `NicheRules`: `FaceOffset`, `FinishedThickness`, `FinishedFaces`, `ShiftMouth`; gắn theo mặt hoàn thiện (mặt lõi chỉ nhận cho hốc cũ → `WallNicheHost.Realign / Realigned`);
  `HostOutline / HostCutLines / HostThrough / CutAt / ToWorld` theo mặt hoàn thiện; `WallGeometry.AddNiches` kéo miệng ra 1 mm; `RoomDeployLayout` dò phòng theo mặt hoàn thiện.
- Module Tường: `NicheJig.Collect` dùng mặt hoàn thiện + bề dày cả vữa; `WallRenderer.RealignNiches` + `NicheWriter.Realign` dời polyline hốc cũ.
- 7 test mới (`NicheRulesTests`), spec niche "lượt 7", F 1966–1969, CHANGELOG, HANDOFF, CLAUDE.md module Tường.

## Kiểm tra
- Test Core 2658 xanh; build Walls 2021 + 2025, Project 2025 xanh. Trong AutoCAD: CHƯA (F 1966–1969).

## Lưu ý cho AI sau
- Chưa đo được ảnh chắc chắn tường trong ảnh có vữa (dựa vào độ lệch ~ bề dày vữa + panel "tường 100" = bề dày lõi). Ảnh thử vẫn lệch → hỏi kiểu tường / bật ⟳ rồi gửi lại.
- Lòng hốc chưa có lớp vữa riêng (như vữa má cửa) — chưa ai yêu cầu.
