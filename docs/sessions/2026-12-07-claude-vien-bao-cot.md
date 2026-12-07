# 2026-12-07 — Claude Code (Opus 5.5) — Viền bao trọn cột (triển khai phòng)

Nhánh / PR: `claude/vien-bao-cot` (nền `claude/truc-cos-ky-hieu` — PR #82 chưa merge lúc làm), PR ghi ở HANDOFF.

## Người dùng yêu cầu
- (Ảnh MẶT BẰNG PHÒNG P4, file KIMTON_T3, mũi tên chỉ góc dưới trái) "sửa lỗi viền bao khi bấm triển khai phòng".

## Tìm gốc (trước khi sửa)
- AutoCAD của người dùng đang mở KIMTON_T3 → không chạy thử song song. Chép `KIMTON_T3.dwg` + xref `KIMTON_T3_MB.dwg` vào scratchpad, đọc XRecord `TPA_DATA` bằng
  accoreconsole + LISP (phòng, tường, cột), rồi chạy LÕI trên đúng dữ liệu đó bằng một chương trình thử nhỏ.
- Phòng P4: tường trái xiên 3,9° dừng ở cột góc 200 × 600; cạnh phòng dài 250 chạy dọc mặt cột, KHÔNG có tường. `DeployWallFaces` chỉ biết tường → cạnh đó nới 0 → đường bao
  (-19368,-17530) → (-19169,-17553) → (-19152,-18100): bẻ vào 200 mm, cắt ngang cột — đúng như ảnh.
- Đây là lần sửa thứ hai về viền gặp cột (04/12 "ngón viền" = lấp khe hẹp) → liệt kê mọi ca (bảng ở spec room-deploy "Ghi chú ảnh thử 06/12") và sửa một lần.

## Đã làm
- Core `DeployWallFaces`: thêm khối (`blocks` = đa giác cột). `MarginOf` (→ `Measure`) nới tới mặt xa của khối chạm cạnh / lấn THÂN tường (so mặt lõi; bỏ khối chỉ áp mặt
  ngoài tường, khối nhô < `BlockStep` 10 mm, khối sâu quá `MaxBlockDepth` 1500); `AdjacentBlocks` = khối giáp phòng (theo cạnh hoặc chạm đa giác phòng), trả về toạ độ phòng.
  Tường vùng tự do (`Wall.Outline`) đã giáp cạnh → mặt ngoài theo hình thật trong bề dài cạnh (chặn 4 lần bề dày); KHÔNG là khối.
- Core `DeployMarkupRules.Cover` (+ `PushEdge`): bảo đảm cuối trong `BoundaryOutline` — đỉnh khối giáp phòng thiếu khoảng "Cách tường" → cạnh gần nhất dời song song ra vừa đủ,
  nắn lại; chỉ nới; kết quả hỏng → giữ đường bao cũ.
- Core `RoomDeployRules.WallFaces(input, toWalls)`: MỘT chỗ gom tường cùng tầng + `OutlineWalls` + cột hiện trên mặt bằng (cắt +1000, quanh phòng 3 m, không cột nền đối tác) —
  dùng ở `RoomDeployRules.Build` (đường bao / viền hình triển khai) và `RoomDeployMarkupRenderer.MarkupInput` (nét đứt mặt bằng gốc).
- `DeployMarkupRules.Tidy`: bỏ nếp gập ngược (đỉnh mũi không diện tích).
- `RoomDeployRenderer.SourceHash`: dấu `|vien0612` CHỈ khi có cột / tường vùng tự do quanh phòng (bộ đó vẽ lại một lần ở ⟳).
- Test `DeployWallFacesTests` +14 (một test số đo thật P4: tái hiện lỗi rồi kiểm tứ giác sạch, song song tường, cách 100).

## Kiểm tra
- Test Core: xanh (1954). Build module 2021 + 2025: xanh.
- `cad-api-reviewer`: hai lỗi thật đã sửa + có test — (1) tường vùng tự do dài hơn cạnh phòng bị đưa vào `Cover` → viền chạy theo hết chiều dài tường (nay tường tự do không là
  khối); (2) cột nhô vào phòng giữa tường, mặt ngoài phẳng mặt tường → viền gập ngược 180° (nay `Tidy` bỏ nếp gập). Rủi ro đã chặn: khối quá sâu (trần 1500), cột phòng bên kia
  sau lớp hoàn thiện ≥ 30 (so mặt lõi), dấu nguồn cho bộ có tường vùng tự do.
- Chạy lõi trên dữ liệu thật KIMTON_T3 (4 phòng, 53 tường, 20 cột), trước → sau:
  - P4: 6 đỉnh có bậc cắt cột → tứ giác; cột cách viền 98 (góc cột nhô 1,8 mm khỏi mặt tường xiên — dưới 10 mm, không đẩy cả nét).
  - P2: cột góc trên trái nhô 149 khỏi mặt tường trên, trước bị viền cắt 49 → nay cạnh trên dời ra 149, cạnh trái song song tường xiên; cột cách viền 100.
  - P1 / P3: lệch 12 / 18 mm ở cạnh giáp tường vùng tự do (nay theo hình thật).
  - `RoomDeployRules.Build` cả bộ: 46–290 ms / phòng, viền 8 đỉnh (4 cung bo).
- CHƯA chạy trong AutoCAD (AutoCAD của người dùng đang mở) — F 1438–1441.

## Còn dở / việc tiếp theo
- Phòng không có tường nào mà có cột: vẫn đi đường cũ (nới đều `WallMargin`), cột chưa được tính.
- Cột bọc cả cạnh dài sẽ đẩy CẢ cạnh ra (chủ ý: nét thẳng sạch); nếu người dùng muốn bướu cục bộ quanh cột thì hỏi lại.
