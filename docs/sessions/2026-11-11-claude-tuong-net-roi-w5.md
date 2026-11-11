# 2026-11-11 — Claude Code (Opus 5.5) — Tường nét rời W5a: sửa đỉnh nét tim + dọn I4

Nhánh / PR: `claude/tuong-net-roi-w5` (tách từ `claude/tuong-net-roi-w4b` 2631c07), https://github.com/tinphamarc-sys/TP-Arch/compare/main...claude/tuong-net-roi-w5

## Người dùng yêu cầu
- "làm w5" (sau khi W4b được giao).

## Người dùng đã chốt (trong chat, hỏi từng câu)
1. Lớp trát: **vùng kín, KHÔNG hatch** (đề xuất được chọn).
2. Sửa đỉnh nét tim bằng AutoCAD thường: **nét tim mới = đường vẽ tường** (kể cả thêm / bớt đỉnh, cung), cửa giữ chỗ, lỗi → trả về như cũ + báo.
- Ghi vào spec `docs/specs/walls/wall-loose.md` "Ghi chú W5". Chia W5a (nét tim + dọn I4 — phiên này) / W5b (trát thành vùng kín — lớn, làm sau).

## Đã làm (W5a)
- Core `Walls/WallAxisEdits.cs` (`Drawn`, `Matches`, `Apply`) + test (10); `WallRegionChanges.Describe` thêm "Đường vẽ: n → m đỉnh".
- Cad `WallEntities.CarrierVertices`, `ReadRaw`, `CarrierScale`, `VertexEdit` (+ `CarrierVertexEdit`); `Fingerprints.CaptureCarrier` bỏ tư thế khi nét tim bị sửa đỉnh.
- Module Tường: `OpeningRefScanner.AxisEdit` + `NeedsSync`; `TPA_OPENING_SYNC` bước 0b; `WallRegionPartnerSource` dòng nét tim (trước dòng vùng).
- Dọn I4: bỏ `WallObjects.BlockName` / `AttributeValues` / `WallAttributeTags`, `WallSync.ApplyAttributes` (+ 8 test); sửa thuộc tính block tường cũ → không áp + báo.

- Reviewer (cad-api-reviewer) — đã sửa: MIRROR / REVERSE nét tim bị nhận nhầm là sửa đỉnh; gõ đồng bộ tay sau khi kéo vùng thì bước nét tim kéo ngược sửa vùng; SCALE
  làm tường co giãn; STRETCH bắt cả mốc làm cửa trượt — sửa một lần bằng `WallAxisEdits.Matches` (so với dữ liệu GỐC qua phép dời / lật của mốc) + `VertexEdit` dùng
  chung (phiên, quét đối tác, vân tay).

## Kiểm tra
- Test Core: 1199 xanh (bỏ 8 test hàm đã xóa, thêm 11). Build 2021 + 2025 xanh.
- AutoCAD 2021 (kịch bản): đồng bộ tay sau ⟳ không báo sai; kéo đỉnh cuối 6000 → 7000; thêm đỉnh; dồn về một điểm (trả về + báo); quét file đối tác có nét tim bị kéo đỉnh
  → "Dài: 6000 → 7000", Áp hết đúng. Sau sửa review: MIRROR / REVERSE không báo, SCALE → báo + trả về, đẩy mặt vùng + đồng bộ tay không bị kéo ngược.
- Chưa kiểm trong AutoCAD: cửa giữ chỗ khi kéo đầu tường có cửa (có test Core), sửa thuộc tính block tường cũ. Người dùng thử F 840–845.

## Còn dở / việc tiếp theo
- W5b: lớp trát thành vùng kín không hatch + đọc lại khi kéo mặt trát.

## W5b (người dùng: "đã thử, bạn làm tiếp" — W5a thử OK F 840–845)
- Lần đầu dựng dải trát tách theo từng tường → test góc L hở ô vuông góc trong / góc ngoài (phần trát thuộc cả hai tường) → đổi cách: vùng trát = hợp nửa vỏ trát cùng
  loại − mọi lõi − cột, viết Core `Geometry/PolygonBoolean` (hợp / trừ đa giác tổng quát theo số vòng quấn, giữ nguồn cạnh). `WallRegions.BuildFinishes`,
  `WallShape.LeftFinishShell / RightFinishShell`, `WallRegionApply.ApplyFinish`, `WallRegionChanges.Describe` (trát trái / phải).
- Module: `WallRenderer` (`DrawLoops`, vùng trát vẽ trước lõi, không hatch), `WallRegionScanner` (lân cận cùng loại; vùng trát ghi theo MẶT), `SyncRegions` +
  `WallRegionPartnerSource` hai lượt (lõi rồi trát).
- Thử AutoCAD: lần đầu đẩy "cạnh dài nhất" của vùng trát → báo "mép lõi bị kéo" — đúng (cạnh đó là phía lõi), sửa kịch bản chọn cạnh xa tim; mặt trát của tường
  kín bị chặn vì mặt trong cùng tường ở vùng khác → sửa: xét "còn mảnh ở vùng khác" theo MẶT trát. Kết quả: xem spec "Ghi chú W5" / W5b.
- Test Core 1219 xanh. Người dùng thử F 846–851.
- Reviewer W5b — đã sửa: `PolygonBoolean` trả vòng chưa khép / lỗ lạc → nay báo "không dựng trọn" (`TryDifference`), tường của loại trát đó vẽ nét rời dự phòng
  (+ cảnh báo) thay vì hình sai; số vòng quấn tính trên chính các đoạn đã chia (cạnh gần trùng không lệch phía), bỏ vệt mỏng hơn nửa sai số; nối vòng rẽ TRÁI nhất (test
  hai hình chạm góc); nhanh hơn: một lần dò mỗi đoạn + dải Y xếp theo X, chỉ lõi / cột trong khung bao vỏ (840 tường: 706 → 307 ms); vùng trát có tường đã đổi lõi
  không bỏ cả vùng — bỏ cạnh của tường đó (`ApplyFinish(ignore)`), vẫn áp mặt trát tường khác; quét file đang mở báo vùng TRÁT bị xóa (theo mặt); kiểu tường giữ kiểu
  hiện tại nếu còn khớp, so cả chiều cao trát. Test Core 1222 xanh.

## Sửa lỗi: bảng mini tường tắt sau mỗi lần đổi (người dùng báo 11/11)
- Gốc (tái hiện bằng LISP `sssetfirst` + lệnh + `(ssget "I")`): sau lệnh tường, các lệnh TỰ CHẠY `TPA_ROOM_UPDATE`, `TPA_ROOM_DEPLOY_SYNC`,
  `TPA_COMPONENT_SCHEDULE_UPDATE`, `TPA_VIEW_UPDATE` thiếu `CommandFlags.UsePickSet | CommandFlags.Redraw` → AutoCAD xóa lựa chọn → `WallSelectionWatcher` thấy không còn
  tường → ẩn panel. Bản vẽ có phòng / bộ triển khai mới lộ (bản vẽ thử W1–W3 không có). Thêm hai cờ cho cả bốn lệnh (không lệnh nào hỏi chọn); ghi quy tắc ở
  `EditSync.SendFollowUp` + pitfalls.
- Thử AutoCAD 2021: trước sửa 2 lệnh làm MẤT chọn; sau sửa cả 4 CÒN chọn; UI Automation bấm "Lật phía" trên bảng mini 2 lần → bảng vẫn hiện. Người dùng thử F 852.
