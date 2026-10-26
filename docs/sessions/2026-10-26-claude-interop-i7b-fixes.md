# 2026-10-26 — Claude Code (web) — I7b: sửa theo review

Nhánh / PR: `claude/interop-i7b-fixes` (từ `main` sau khi PR #6 → #14 đã merge), PR vào `main`.

## Người dùng yêu cầu
- Tiếp tục sau khi hết lượt dùng (review I7b bị ngắt giữa chừng). PR #14 đã được người dùng merge trước khi review xong → sửa ở nhánh mới.

## Đã làm (theo review cad-api-reviewer)
- Layer khóa: `ClearDetail`, `ViewRenderer.Clear` mở đối tượng với forceOpenOnLockedLayer.
- `SectionRenderer.FindCut` / `DetailRenderer.FindBoundary`: handle không còn → tìm lại theo mã, ghi handle mới.
- Vùng trích lật: `UpdateDetail` cộng π khi tỷ lệ X âm; bộ áp lật → chỉ dời tâm.
- Khung mặt cắt / trích đoạn xoay / lật / co giãn: trong phiên dựng thẳng lại + báo (`ViewFrameSync.IsTilted`), ⟳ giữ nguyên khi chưa quét
  (`ViewUpdater.HasPendingTilt`), bộ áp báo.
- ⟳: bỏ qua bản COPY chưa đồng bộ của 4 loại khung + báo; `PurgeOrphans` chạy sau cùng (sau bản vẽ kịch bản, 3D).
- `ToolBlocks.CountTopLevelReferences` + `Prepare(ignoreNestedCopies)` cho block ký hiệu / khung (bản chép lồng trong khung nhìn không làm tách
  block mới mỗi lần ⟳). Tường / dầm / sàn giữ cách cũ (chủ ý tách để bản chép giữ hình cũ tới khi khung nhìn vẽ lại).
- `ClearDetail` không xóa block nét chép còn tham chiếu khác; nét chép lồng đặt layer 0; `entity.Bounds` bọc try/catch.
- Core: `SectionRules.AxesLeftToRight / AutomaticTitle`; `ApplySectionTitle(view, fields, automatic)` nhận tên tự đặt theo trục
  (`ViewRenderer.SectionAutoTitle`). Test thêm (552 xanh).

## Người dùng đã chốt (trong chat)
- Không có quyết định mới.

## Kiểm tra
- Test Core: xanh (552). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 345–353).

## Còn dở / việc tiếp theo
- Rủi ro chưa kiểm chứng (cần thử máy): `GetBlockReferenceIds` thấy tham chiếu vừa đổi block trong cùng giao dịch (dọn block thừa) — F 353 AUDIT;
  chữ thuộc tính trên đường cắt đã lật có bị ngược không — F 353.
- Xóa khung trích đoạn mồ côi để lại block ẩn danh nét chép tới khi lưu (AutoCAD tự bỏ block ẩn danh không dùng khi lưu).
- I7c: bóng trục, bảng thống kê / danh mục.
