# 2026-12-09 — Claude Code (Opus 5.5) — Bảng thống kê cửa dạng hình (BC1)

Nhánh / PR: `claude/bang-cua` (xếp chồng trên `claude/tag-cua` PR #92 ← `claude/cua-dinh-ma` PR #91 — merge #91 → #92 → PR này)

## Người dùng yêu cầu
- (Ảnh bảng D43 / D44 / W41.) "Tạo chức năng bảng thống kê cửa như trên ảnh, khi quét/chọn cửa trên mặt bằng, ví dụ chọn hoặc quét cùng lúc 3 cửa, thì tạo bảng 3 loại cửa như
  trên, có dim kích thước sơ bộ như ảnh, cửa nào chưa có mẫu cho các diện thì dùng nét polyline rồi dim là được, khi nào người dùng bấm vào cửa để gán mẫu cửa vào bằng minitab
  thì sẽ hiện lên trên bảng, tận dụng kí hiệu cote để làm kí hiệu sàn hoàn thiện."

## Người dùng đã chốt (6 câu, spec `docs/specs/project/door-board.md`)
- B1 mỗi mã một cột, chỉ đếm cửa đã quét · B2 dùng chung block mẫu 3 mặt · B3 tự theo, giữ sửa tay · B4 tên + cấu tạo thuộc kiểu cửa, sửa ở mini panel ·
  B5 giữa khổ A3, 1/100, khung = MỘT polyline kín, layer theo chuẩn · B6 dim sơ bộ + một nét sàn chung.

## Đã làm
- Core `Project/DoorBoards.cs` (dữ liệu bảng, cột, bố cục, dấu nội dung), `DoorType.Construction`, `RoomDeployRules.SampleDoorBlock`; test `DoorBoardsTests` (11).
- Module Project: `Services/DoorBoardService` (sổ NOD, vẽ / đối chiếu từng mục theo vân tay hình `DeployRepresentation.Fingerprint`), `Services/DoorBoardJig`,
  `Commands/ProjectCommands.DoorBoards` (`TPA_DOOR_BOARD`, `SyncDoorBoards`, `DoorBoardsStale`); `DoorTagService.DoorReader.BoardDoor` + `InsertPlain`;
  `ViewRenderer.InsertSampleDoor` / `LayerFor`; móc tự theo vào `DimRegionWatcher` / `TPA_DIM_SYNC_AUTO`, ⟳, sửa cửa xref. Nút tab Thống kê + icon `Tpa.Icon.DoorBoard`.
- Tài liệu: spec (mục "Đã làm BC1"), CHANGELOG, plan (V9), HANDOFF, F 1593–1599.

## Kiểm tra
- Test Core 2136 xanh. Build AutoCAD 2021 + 2025 xanh.
- AutoCAD 2021 thử riêng (thu nhỏ, bản sao file mẫu + xref, script + LISP, không đụng AutoCAD người dùng): quét cả bản vẽ → 7 mã / 3 khung / 99 mục, đọc 471 ms + vẽ / commit 232 ms;
  ⟳ → 99 mục giữ nguyên handle; MOVE chữ "SỐ LƯỢNG" → ⟳ giữ chỗ dời; xóa chữ "CỬA ĐI" → ⟳ không vẽ lại; U ×3 đúng; in PNG khung 1 + 3 soát hình. Sửa theo ảnh in: ký hiệu cos
  ở cột nhãn làm chữ "SÀN HOÀN THIỆN" đè đường kẻ → dời sang cột cửa đầu.
- Agent cad-api-reviewer soát — đã sửa: mục vẽ hỏng không bao giờ thử lại + xóa hình cũ trước khi vẽ mới; vân tay dim lệch sau lưu / mở lại; đổi mẫu ký hiệu cửa chung không
  cập nhật bảng; bộ theo dõi xét bảng sau MỌI bản ghi không thuộc nét (nay chỉ 3 bản ghi NOD liên quan); MOVE cả bảng bị coi là sửa tay; JSON hỏng làm mất khỏi sổ; cửa không đọc
  được làm mất cột (nay giữ nguyên bảng); bọc lỗi từng mục; đọc mẫu cos có try/catch. AI thử lại: MOVE cả bảng → ⟳ giữ 99 mục, gốc mới.
- CHƯA kiểm: gán mẫu / đổi cửa qua mini panel (WPF) → bảng tự theo; cửa tool vẽ (file thử chỉ có cửa xref); lệnh theo sau của bộ theo dõi (script không chạy được).

## Việc tiếp theo
- BC2: mini panel bảng (tỷ lệ, khổ, số cột, tên loại + Cấu tạo của kiểu, quét thêm / bớt cửa, xóa) + bấm hình cửa trong bảng → panel cửa.
