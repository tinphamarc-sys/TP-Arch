# 2026-12-24 — Claude Code (Claude 1) — vẽ sàn, dầm, tường, cột trên mặt cắt / mặt đứng (VH1)

Nhánh: `claude1/ve-moi-hinh` (nền PR #170) → `thu-nghiem`. Spec: `docs/specs/ui/draw-any-view.md`.

## Người dùng yêu cầu
- "mọi công cụ đều có thể giúp người dùng tạo nhanh các cấu kiện nhanh một cách tự do ở mọi diện của bảng vẽ, mặt bằng, cắt,đứng,... ví dụ có thể vẽ dầm, sàn,... tự do ở mặt cắt chẳng hạn."
- "tool không được ngăn cản, hoặc undo, hay chặn người dùng thao tác tự do."
- "người dùng nhìn vào là thao tác nhanh để vẽ nhanh được ngay"; được tùy chỉnh tool tùy ý.

## Đã làm
- Công tắc **Bằng · Cắt · Đứng** đầu tab Kiến trúc, Nội thất; cùng nút, cùng lệnh, cùng kiểu với mặt bằng. Đổi được giữa lệnh (M / C / D).
- Sàn, dầm, tường, cột vẽ rời trên mặt cắt / mặt đứng: tự chạm sàn, tự treo dưới sàn, tự nhường nhau; con trỏ tự nắn ngang / thẳng hàng / tròn số (điểm bắt và số gõ giữ đúng); N Từ nét.
- Món vẽ ra là polyline thường + XData; sửa bằng lệnh AutoCAD thì tool nhận lại hình (`SectionSync`).
- Bảng nhỏ mẫu mới: hình của món, gõ số thẳng trên dim (`DimFigure`) — dùng tiếp cho BH3.
- `EditSync`: Ctrl+Z một lần lùi cả lệnh xóa nét có hatch liên kết (trước: chỉ trả hatch).
- Robot: bước `kem`; tự đánh thức AutoCAD thử khi nó bỏ qua chuột ảo; 7 kịch bản mới.
- `docs/HANDOFF.md` rút về một trang; phần cũ sang `ban-giao-cu.md` (file cũ 230 KB, AI nào mở phiên cũng phải đọc).

## Tự chốt (người dùng đổi lại được)
- Hình trên bản vẽ là nguồn chuẩn, dữ liệu chỉ giữ thứ hình không nói được.
- Dời riêng hatch / lớp trát thì nó thành nét của người dùng. EXPLODE / BREAK thì tool thôi quản, không khôi phục.
- Sửa một kiểu trong Bảng kiểu không đổi món đã vẽ trên mặt cắt.
- Mặt đứng mặc định không hatch. Không có phím một chạm đổi hình (tránh nuốt chữ END, CEN).
- Sàn / dầm vẽ sau thì tường, cột đứng dưới tự ngắn lại.

## Kiểm tra
- Core 3306 test xanh. Build 2021 + 2025 không lỗi.
- AutoCAD 2021 thật (robot): `ve-mat-cat`, `ve-mat-cat-2`, `ve-mat-cat-3`, `sua-mat-cat`, `sua-mat-cat-2`, `sua-mat-cat-3`, `mat-bang-cau-kien`; chạy lại 16 kịch bản cũ (228 điểm kiểm) — tất cả đạt.
- Đo: đọc 20 000 nét quanh chỗ vẽ 63 ms.
- Chưa kiểm: palette hẹp 300 px; UCS xoay; dầm / cột theo lưới trục (T) sau khi bọc `ByView`.

## Việc tiếp: rà "tự do" (TD) — chỗ code đang trả về / khóa
Đã tìm bằng cách đọc code, chưa sửa; robot sẽ đo từng cái trước khi sửa:
- Lưới trục: Core `Grids/GridAxisSync.cs`, module Project `GridSync.cs`, `GridAxisEditSync.cs`, `ViewFrameSync.cs`.
- Khung bản vẽ: `SheetEditSync.cs`, `SheetsCommands.Setup.cs`.
- Tường / cửa: `WallCommands.Sync.cs`, Core `Walls/OpeningObjects.cs`; kéo đầu tường qua cửa bị từ chối.
- Bảng thống kê: `TableSyncCommands.cs`.
- Thuộc tính bị khóa vị trí: `GridBubbleBlocks.cs`, `ToolBlocks.cs`, `AnnotationRenderer.cs`, `WallRenderer.cs`.
- Layer khóa: `GroupBlockSpaces.cs`, `PartnerBlockSpaces.cs`.
- Hatch tường mặt bằng dời riêng: có thể bị vẽ lại chỗ cũ (chưa đo).
