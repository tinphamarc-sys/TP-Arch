# 2026-11-10 — Claude Code — Tường nét rời (polyline kín + hatch) — spec

Nhánh `claude/tuong-net-roi` (tách từ `claude/thu-song-song`).

## Việc
- Người dùng: "tường vẽ ra từ tool sẽ là nét polyline kín và hatch, để người dùng không có tool vẫn chỉnh tường dễ dàng — block att như hiện tại rất khó điều chỉnh".
- Hỏi từng câu (AGENTS.md): (1) mỗi lớp một polyline + hatch liên kết; (2) đối tác sửa → hiểu lại thành tường; (3) **gộp tường cùng vật liệu** (người dùng chọn, không
  theo đề xuất "mỗi tường riêng"); (4) vùng gộp bị sửa → dò cạnh → tường; (5) thông số chỉ sửa bằng tool.
- Viết ADR-0021 + spec `docs/specs/walls/wall-loose.md` (chặng W1–W5), dòng W trong plan, glossary. Chưa code — chờ người dùng duyệt kế hoạch.

## Ghi chú cho phiên sau
- Gộp đa giác viết trong Core (không có sẵn; `PolygonClip` chỉ cắt chữ nhật) — dựa vào việc đa giác tường sau `WallJoiner` chỉ chạm cạnh. Cung: chia đoạn + `ArcFit`.
- Phạm vi đổi rất rộng (mọi chỗ coi tường = BlockReference) — xem mục "Hệ quả" ADR-0021.

## W1–W3 (người dùng: "đồng ý và làm tới W3 luôn rồi test 1 lần")
- W1 Core: `WallRegions` (gộp chạm cạnh, cắt chữ T, bỏ cặp cạnh ngược, nối vòng, lỗ), `WallRegionEdits` (hiểu lại — cho W4), `WallRegionStorage`. 15 test, tổng 1155 xanh.
- W2: `TPArch.Cad.AutoCAD.Walls.WallEntities` (nét tim + mốc XData 1010/1011, `InSpace`, thẻ vùng), `WallRenderer` viết lại (nét tim, `FlushRegions` theo tầng, hatch
  liên kết, nét trát rời, chuyển block cũ, `Replaced`, `TouchSpace`), `Fingerprints.Stamp(Entity)`, `EditSync` theo dõi nét tim; module Cấu kiện / Nội thất / Công trình
  + `SelectionCensus` + `ScenarioViews` nhận nét tim / vùng.
- W3: `WallSelection` (vùng / hatch / nét trát → tường gần điểm bấm), watcher theo con trỏ, grip overrule cả Polyline, chọn lại nét tim sau sửa nhanh / grip, lệnh nét CAD →
  tường bỏ qua nét của tool.
- Soát `cad-api-reviewer`: sửa UpgradeOpen hai lần, ERASE nét tim không cửa không dựng lại vùng, id cũ sau khi chuyển tường (Split / Corner / phiên sửa), bản sao nét tim
  không nhận ra, lệnh nét → tường lấy nhầm nét tool, `EditSync` quá rộng, xóa hatch trước biên, cache hình theo handle. Để W4: đọc lại vùng bị sửa tay (hiện vẽ đè ở lần sau),
  `CarrierMap` coi biến đổi là cứng (STRETCH / SCALE lệch), PEDIT nét tim chưa đọc lại, hiệu năng `RegionWalls` khi quét nhiều đối tượng.
- AutoCAD 2021 thử (kịch bản): 5 block tường → 5 nét tim, 10 vùng + 10 hatch liên kết, 35 nét trát, 5 cửa; vẽ lại lần 2 không thừa; MOVE nét tim + đồng bộ → giữ chỗ mới;
  COPY → 6 nét tim; ERASE → 4 nét tim, vùng + nét trát của tường đó mất. Ảnh: vùng gạch liền ở góc / vách WC, dừng ở mặt cột. Mini panel / grip / lệnh tay chưa thử
  tự động (kịch bản không mở panel) → F 815–822.

## Ctrl+Z một lần (người dùng: "xóa tim tường … ctrl z lại thì chỉ tường xuất hiện, ctrl lần 2 mới xuất hiện tim")
- Gốc: lệnh đồng bộ tự chạy (`TPA_OPENING_SYNC_AUTO`, `TPA_ROOM_DEPLOY_SYNC`…) là bước UNDO riêng. Có từ trước (ADR-0016 ghi "cần hai lần"), áp cho mọi đối tượng.
- Sửa chung: Core `Interop/UndoGroups` (13 test) + `EditSync` theo dõi lệnh / LISP / khung nhìn từng bản vẽ; lệnh tự chạy gửi bằng `EditSync.SendFollowUp`
  (bảng thống kê tường / cấu kiện, phòng, áp grip tường / trục, triển khai phòng, vẽ lại tag) → U lùi bước tự chạy thì tự gửi thêm U; MREDO tương tự.
  An toàn: U / MREDO sửa khác điều sổ chờ, sửa ngoài lệnh, LISP có sửa, UNDO có số, UNDOCTL tắt / nhóm → quên sổ (lùi như AutoCAD thường, không lùi quá tay).
- Đo trong AutoCAD 2021 (ghi ở pitfalls): mọi lệnh có bước trừ NoUndoMarker; cuộn chuột = bước INTELLIZOOM không có sự kiện; phần đuôi sau CommandEnded.
- Thử AutoCAD 2021 qua COM: ERASE nét tim → 1 U trả đủ (5 nét tim, 10 vùng); MOVE + 2 lệnh tự chạy → cuộn → U lùi cuộn, U nữa lùi cả 3 bước; LINE thường U / MREDO
  như cũ. Ctrl+Y sau khi lùi tường: AutoCAD báo "Nothing to redo" (cả với leader vẽ tay, không do tool) → sổ tự quên. Chưa thử bằng tay → F 823–825.
- Soát `cad-api-reviewer`, đã sửa: U không sửa gì mà thao tác có nhiều bước → không nối (có thể là lần cuộn về đúng chỗ cũ); bộ đếm U / MREDO đã gửi tự xóa
  khi có lệnh mới / lỗi gửi; MREDO n / All / Last → quên (đọc số qua `Editor.PromptedForInteger`, đo: Ctrl+Y = 1); đuôi lệnh chỉ bỏ qua Hatch / Leader / MLeader /
  DrawOrderTable / DimStyle; try/catch mọi sự kiện + `SendFollowUp`; quét lệnh NoUndoMarker chịu lỗi DLL; lúc rảnh gỡ trạng thái lệnh / LISP kẹt; nghe thêm
  Unappended / Reappended. Còn để F: lệnh AutoCAD khác có thể không ghi bước (PROPERTIES, QSAVE…) — nếu lệch thì sổ tự quên (lùi như cũ, không lùi quá).
- Người dùng thử trên PC: "test oke rồi" — Ctrl+Z một lần đạt (F 823–825).
- Người dùng: "w1 -3 đã test oke" — tường nét rời W1–W3 đạt (F 815–822). Việc tiếp: W4 / W5.
