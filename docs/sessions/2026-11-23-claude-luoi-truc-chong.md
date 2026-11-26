# 2026-11-23 — Claude Code (web) — Lưới trục / bóng trục tạo chồng nhiều lớp

Nhánh: `claude/jolly-feynman-2xr104` (đặt lại lên `claude/trien-khai-block-goc` B1–B6c3a, nối nhánh cũ bằng merge `-s ours` — phần gộp kiểu dim trước đó đã có trong
block-goc).

## Người dùng yêu cầu
- Ảnh: chọn một trục ngang trên mặt bằng → Properties "Block Reference (16)", layer A_Grid, Position −4500 / 13700, Scale 1, Name *VARIES*. "kiểm tra và điều chỉnh
  lưới trục và bóng trục tạo của tool tạo ra nhiều đối tượng trùng nhau".

## Tìm gốc
- 16 block cùng điểm chèn, Scale 1 → block TRỤC (bóng có Scale = tỷ lệ), tên khác nhau → 16 chỗ đặt lưới khác mã BIM nằm chồng.
- `GridAxisEditSync.Observe` coi block trục cùng mã chỗ đặt mà neo không giữ là bản chép; Core `GridAxisSync` bước 3: mọi trục có bản chép cùng một phép → chỗ đặt mới
  (`renderer.Create`). Bản chép nằm đè đúng chỗ (phép đồng nhất) cũng rơi vào đây → chỗ đặt mới ĐÚNG chỗ cũ. `GridRenderer.RenderAxes` dọn bóng thừa (`SweepBubbles`)
  nhưng không dọn block trục thừa. COPY cả neo + trục còn làm ra HAI chỗ đặt ở chỗ dán (neo chép thành chỗ đặt + bước 3 tạo thêm một).
- Không có bản vẽ của người dùng nên chưa biết thao tác nào sinh ra bộ trục thừa đầu tiên; sửa để mọi đường đều không nhân lưới + tự dọn.

## Đã làm
- Core: `GridAxisSync` bỏ bản chép đồng nhất (`StackedCopiesRemoved`, không lỗi); `Grids/GridStacking` (`SamePlace`, `AnyAt`, `Clusters`, `Keeper`) + test.
- `GridAxisEditSync.Apply` / `GridPartnerApplier`: không tạo chỗ đặt đè lên chỗ đặt có sẵn.
- `GridRenderer.SweepStackedAxes` (vẽ lại xóa block trục cùng mã đè đúng chỗ block đang giữ), `EraseStacked` + `HeldHandles`.
- ⟳: `GridSync.RemoveStacked` đầu `ViewUpdater.UpdateAll` — gộp cụm chỗ đặt chồng, trỏ khung mặt bằng / bộ dim / bộ tag / block nhóm sang chỗ giữ lại
  (`ViewRenderer.DropAnnotation` bỏ bộ thứ hai cùng loại), vẽ lại chỗ giữ lại.
- Spec grid-v2 "Ghi chú lưới chồng", CHANGELOG, F 910–912, HANDOFF.

## Kiểm tra
- `dotnet test tests/TPArch.Core.Tests`: 1368 xanh (GridStackingTests, 3 test mới GridAxisSyncTests).
- Biên dịch thử Cad + module (net48, AutoCAD.NET 24, XAML lớp giả): 0 lỗi, không cảnh báo mới.
- Chưa thử trong AutoCAD: phiên web không vào được máy người dùng (Remote Control thấy thư mục TP-Arch nhưng máy chưa cho phiên đám mây dùng).
