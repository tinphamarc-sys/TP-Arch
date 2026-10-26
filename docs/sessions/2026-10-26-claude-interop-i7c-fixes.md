# 2026-10-26 — Claude Code (web) — I7c: sửa theo review (lưới trục)

Nhánh / PR: `claude/interop-i7c-fixes` (từ `main` sau PR #16), PR vào `main`.

## Người dùng yêu cầu
- Tiếp tục sau khi hết lượt dùng. PR #16 đã được người dùng merge trước khi review xong → sửa ở nhánh mới.

## Đã làm (theo review cad-api-reviewer)
- Core `GridObjects.ApplyBubbleNames`: tìm trục theo tên cũ (`FieldChange.Before`), không còn trục → lỗi; `GridRenames.Apply` (đổi tên theo cũ → mới,
  đổi chéo được). Test thêm (560 xanh).
- `GridSync` hai bước: `Sync` chỉ đưa block về gốc + gom sửa bóng; `Finish` → `Rename` một lần sau vòng lặp (`SymbolEditSync`).
- `UpdateBlocks` bỏ qua block có tên trục sửa chưa quét / bản COPY chưa đồng bộ + báo (cả `TPA_GRID_FORM`, `TPA_DIM_AUTO`).
- `Rename` chỉ ghi lưới vào khung ĐÃ LƯU; bản nháp tab đổi tên sau giao dịch (`GridSync.RenamePending`) — lệnh đồng bộ và bộ áp.
- Lưới: `Prepare` KHÔNG bỏ qua bản chép lồng (nét toạ độ thật → bản chép trong trích đoạn / kịch bản giữ block cũ); `GridReader.TryRead` tính góc từ
  ảnh phương lưới (khớp `GridObjects.Transform`); `GridReader.InModel`; `GridRenderer.Create(grid, spaceId)` (bộ áp chèn vào Model); Normal đặt trước Rotation.
- Bản COPY lưới (trong phiên / đối tác) vẽ theo lưới chung; sửa tên trên bản sao → báo bỏ qua. Ghi chú đổi tên không bị nuốt.
- ⟳ (`ViewUpdater.UpdateAll`) bỏ qua bản COPY tên bản vẽ chưa đồng bộ + báo.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới.

## Kiểm tra
- Test Core: xanh (560). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 354–360).

## Còn dở / việc tiếp theo
- Bộ áp đối tác đổi tên trục chưa báo tab nạp lại ngay (tab nạp lại ở lần thay đổi sau / mở lại tab).
- I7d: bảng thống kê + danh mục → AutoCAD Table.
