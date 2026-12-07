# 2026-12-07 — Claude Code (Opus 5.5) — trục cos: sửa lỗi đổi mẫu + đồng bộ mọi nơi

Nhánh / PR: `claude/truc-cos-dong-bo` (xếp chồng trên `claude/vien-bao-cot`, PR #83), PR #PRNUM

## Người dùng yêu cầu
- Ảnh tab Trục & Cos, mini panel Trục cos (Mẫu = Tròn chia 4), hai thông báo đỏ "Lỗi khi sửa trục cos" / "Lỗi khi đồng bộ trục cos", ghi chú "khi đổi mẫu thì báo lỗi sửa" và
  "Chưa chuẩn hóa layer" (chỉ vào nét ±0.000). Lời: "fix lỗi sau đó đồng bộ về mọi mặt trục cote này với trục cote triển khai phòng nhanh và toàn bộ tool liên quan tới trục cote".

## Đã làm
- **Tìm gốc trước**: máy này không có lỗi đó trong log → dựng AutoCAD 2021 thử RIÊNG (thư mục tạm, script `.scr` + một DLL thử tên `TPArch.Module.ZzHarness` để Host tự nạp, không
  nằm trong repo) và tái hiện: đổi mẫu → lần sửa kế `eWasErased` tại `LevelAxes.SameAttributes ← RefreshMarks`. Nguyên nhân: `ToolBlocks.SetAttributes` xóa thuộc tính cũ, mã đã xóa
  còn trong `AttributeCollection`. Sửa: `ToolBlocks.LiveAttributes` / `SameAttributes` (Cad), `LevelAxes.RefreshMarks`, `XrefGrid.BubbleText`, `DeployLevel.MarkAttributes`; test
  `Repo/AttributeLoopRepoTests` quét mọi vòng duyệt `AttributeCollection` trong `src`; bài học vào `docs/api-cheatsheet/pitfalls.md`.
- **Layer**: Core `LevelAxisRules.LineRole` (= vai trò nét trục của hình triển khai), `LevelAxis.LayerVersion` + `NeedsLayerFix`; `LevelAxes.Create / FixLayer / FollowAll` — nét ±0.000
  mới và nét ±0.000 bản cũ (còn trên layer chữ) về layer trục; `SectionRenderer` vạch ±0.000 của mặt cắt công trình cũng vậy.
- **Một mẫu ký hiệu cos, hai chiều**: Core `LevelMarkRules.SharedSectionTemplate / SetSharedSectionTemplate / SharedSectionTemplateOf`; module `Services/LevelMarkSharing` gọi từ
  `TPA_LEVEL_AXIS_EDIT` (→ bộ triển khai + mặt cắt công trình), `TPA_ROOM_DEPLOY_LEVEL` (→ trục cos + mặt cắt công trình), `NewDeploy` (bộ mới lấy mẫu đang dùng), `TPA_LEVEL_AXIS`
  (trục đầu tiên lấy mẫu của bộ đang có).
- **Mặt cắt / mặt đứng công trình**: `ViewRenderer.AddMarkSymbol` vẽ block mẫu chung (COS + TEN) lồng trong khung thay ▽ cũ + chữ tên rời; block ký hiệu riêng của công trình giữ ưu tiên.
- Tài liệu: spec `ui/free-drawing.md` "Trục cos đồng bộ mọi nơi" (bảng so + quyết định), `room-deploy.md` (C2), AGENTS mục 31, glossary ("trục cote"), plan, CHANGELOG, F 1442–1449,
  CLAUDE.md của module.

## Người dùng đã chốt (trong chat)
- Chỉ câu yêu cầu ở trên (sửa theo ảnh thử → không hỏi từng câu). Các lựa chọn AI tự chốt theo AGENTS mục 31 + "tận dụng cái đã làm" đã ghi ở spec free-drawing (mặt cắt triển khai là
  chuẩn; một mẫu cho cả bản vẽ; ký hiệu "Riêng" và cos mặt bằng không theo; bản vẽ đang lệch mẫu không tự gộp). Cần người dùng xác nhận khi thử: đổi mẫu ở trục cos kéo theo MỌI mặt cắt phòng.

## Kiểm tra
- Test Core: xanh (1965). Build 2021 + 2025: xanh.
- AI chạy trong AutoCAD 2021 thử riêng (script): đổi mẫu ↔ bật / tắt ký hiệu ↔ kéo grip + đồng bộ không còn lỗi; layer A_Grid cho mọi nét; bản cũ chuyển layer khi ⟳ (nét tầng khác /
  nét người dùng tự đổi layer giữ); trục cos → bộ triển khai (8 ký hiệu) + mặt cắt công trình; bộ triển khai → trục cos + mặt cắt công trình; bộ mới lấy mẫu đang dùng; số đối tượng
  Model không đổi sau các lần đổi mẫu.
- Người dùng thử AutoCAD: chưa — F 1442–1449 (bấm panel thật, Ctrl+Z / Ctrl+Y, nhìn hình).

## Còn dở / việc tiếp theo
- `TPA_LEVELMARK` (Ghi cos mặt bằng) chưa dùng block mẫu chung (C2 phần mặt bằng); ký hiệu cos trong khung mặt cắt công trình chưa có mini panel riêng.
- Thấy trong log, chưa sửa (ngoài phạm vi): "Lỗi khi dừng module walls" mỗi lần đóng AutoCAD (`TransientPreview.Clear` gọi `TransientManager` lúc Terminate; `GridSelectionWatcher.Dispose` cũng vậy).
- PR #83 (viền bao trọn cột) còn câu hỏi mở: cột nhô ra thì dời cả cạnh viền (hiện tại) hay chỉ phình quanh cột.
