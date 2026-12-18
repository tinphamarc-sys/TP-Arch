# 2026-12-18 — Claude (Opus 5.5) — Kế hoạch hốc tường (spec, chưa code)

Nhánh / PR: `claude/hoc-tuong-spec` (nền main 3360d51 = 0.5.4)

## Người dùng yêu cầu
- Ảnh mặt bằng WC (triển khai phòng trên tường nét CAD, 2 hốc nét tím trong tường trái): "tạo một kế hoạch thiết kế nút chức năng vẽ hốc tường trên mặt bằng như hình,
  nút này nằm cạnh nút vẽ tường, lấy chức năng như vẽ cửa hốc tường này trên mặt cắt sẽ có dầm lanh tô, bấm vào nét hốc này có thể chỉnh được các kích thước giống cửa,
  gồm phần bậu, cao, rộng, đỉnh hốc,... yêu cầu vẽ một cách tự do nhất cho người dùng".

## Đã làm
- Đọc đường cửa có sẵn (spec `walls/opening.md`, `WallOpening`, `OpeningPlacementSolver`, `LintelRules`, `PartnerOpeningType`, `CommandPlacements`, `standards/layers.json`) để
  hốc đi cùng đường (AGENTS "tận dụng cái đã làm").
- Gửi bản nháp kế hoạch, hỏi 7 câu từng câu (grill-me). Người dùng chọn: câu 1 như cửa + phím V; câu 2 **luôn nét liền** (khác đề xuất "theo cao cắt"); câu 3 cho xuyên;
  câu 4 lanh tô trên có / dưới không; câu 5 dòng layer riêng mặc định A_Wall; câu 6 cả hai loại tường; câu 7 kệ / LED để sau.
- Viết spec `docs/specs/walls/niche.md` (câu chốt, hành vi, dữ liệu, quy tắc, chặng HT1–HT5, 10 ca thử, file dự kiến); thêm dòng plan (chặng HT), README specs Tường,
  glossary "Hốc tường", HANDOFF.
- Không đổi CHANGELOG (chưa có gì mới cho người dùng tool).

## Lưu ý cho AI sau
- `WallOpening.Depth` đã có nghĩa khác (vị trí cửa trong bề dày tường, bảng cửa lượt 3) → độ sâu hốc dùng trường mới `NicheDepth`.
- Cao cắt mặt bằng triển khai phòng là `RoomDeployLayout.PlanCutHeight` = 1000 — không dùng cho hốc vì câu 2 chốt luôn nét liền.
- Gõ tắt `HT` chỉ là đề xuất trong spec; kiểm tra trùng trong `ShortcutRules.DefaultAliases` trước khi thêm.

## Kiểm tra
- Chỉ tài liệu, không có code → không chạy test / build.

## Lượt 2 — xem demo
- Demo thao tác (`docs/reference/hoc-tuong/demo-hoc.html`). Người dùng sửa: kích thước gom vào MỘT minitab (hiện lần đầu, sau nhớ, đổi = phím K); thêm N Từ nét cho hốc
  hình bất kỳ; mặt bằng thêm polyline kín nét thấy (bậu hốc), hốc xuyên mất nét tường mặt bên kia; mặt đứng khung hốc theo layer nét thấy. Ghi vào spec mục "Sửa sau khi xem
  demo"; bỏ dòng layer riêng "Hốc tường".
