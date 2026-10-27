# 2026-10-27 — Claude Code (web) — G8: thêm hệ trục từ nét CAD vào lưới đang có + review giao diện bảng lưới

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #27 (cùng PR với I9 — chưa merge).

## Người dùng yêu cầu
- Ảnh bảng "Sửa lưới trục" + bản vẽ: lưới tool vẽ trước đó, bên cạnh hệ trục xiên vẽ bằng nét CAD. "review giao diện, đồng thời nâng cấp thêm chức năng
  nút quét thêm từ nét cad 1 hệ trục khác để thêm vào hệ trục đã vẽ trước đó".

## Đã làm
- Core: `GridCurves.Merge` + `GridCurveMerge`, `GridCurves.Covers` (nét nằm trên trục có sẵn). Test `GridCurveMergeTests` (6) — tổng 744 xanh.
- UI: bảng lưới có nút "＋ Thêm từ nét CAD…" (`GridDialogViewModel.CanPickCurves / TakeDraft`, `GridDialog.PickCurvesRequested / Draft`, mở lại chọn sẵn dòng mới
  `selectId`); sửa bố cục theo ảnh: ô xếp PHẢI xuống dòng, nút thêm 2 cột, cột rộng hơn, dòng nhắc trong hộp Kiểm tra lưới trống, hàng dưới tự xuống dòng.
- Module Công trình: `ShowGridDialog` (vòng lặp bảng + chọn nét), `MergeCurves`, `NearestPlacement`, `PickCurves`, `OfferEraseCurves`; `TPA_GRID_FORM` dùng
  vòng lặp; `TPA_GRID_FROM_CURVES` hỏi [Thêm vào lưới / Thay lưới] khi đã có lưới. Tooltip nút Nét CAD → trục trên tab.
- Tài liệu: spec grid-v2 "Ghi chú G8", hướng dẫn `luoi-truc-v2.md`, F 495–500, HANDOFF, plan, CLAUDE.md module Công trình.

## Người dùng đã chốt (trong chat)
- Thêm (không thay) hệ trục từ nét CAD vào lưới đã vẽ — ghi ở spec grid-v2 "Ghi chú G8". Mặc định khi code: Enter = Thêm; hệ mới không cắt nhóm cũ; tên đánh tiếp.

## Kiểm tra
- Test Core: xanh (744). Biên dịch thử module + UI trên Linux (AutoCAD.NET 25): xanh. Build PR: chờ CI. Người dùng thử AutoCAD: chưa (F 482–500).

## Còn dở / việc tiếp theo
- Hệ trục mới chỉ kéo dài tới nhau; muốn trục xiên cắt cả lưới cũ → sửa dòng nhóm trong bảng (chưa có ô chọn "cắt nhóm nào").
- Tiếp R6c, R7, R8.
