# 2026-10-25 — Claude Code (web) — Tương thích đối tác I3: cửa / cửa sổ thành block riêng

Nhánh / PR: `claude/interop-i3-doors` (đặt trên `claude/interop-i2`), PR vào `main`.

## Người dùng yêu cầu
- "làm tiếp" sau I2 → I3 theo lộ trình spec interop: cửa / cửa sổ thành block reference riêng + thuộc tính + bộ áp.

## Đã làm
- Core `Walls/OpeningObjects.cs` (test `OpeningObjectsTests`):
  - `OpeningRef` (envelope `tpa.opening`), `OpeningAttributeTags`;
  - `OpeningObjects`: neo, hình cục bộ, tên block `TPA_CUA_<mã>_<băm>`, giá trị thuộc tính;
  - `OpeningSync.Apply / AddCopy / ResizedCenter`.
- `Wall.OpeningRefs` (mã lỗ mở → handle block cửa; `openingRefs`, không cần migration — mặc định rỗng = kiểu cũ).
- Module Tường:
  - `WallRenderer` vẽ cửa thành block riêng; block tường chỉ còn tường đã khoét;
  - `WallSelection.TryReadPicked / TryReadOpening`; panel cửa và grip hoạt động khi bấm vào block cửa;
  - lệnh `TPA_OPENING_SYNC` (`Commands/WallCommands.Sync.cs`), `Services/OpeningRefScanner`, `Services/OpeningSyncWatcher` (tự đồng bộ
    sửa bằng lệnh AutoCAD trong phiên, chỉ đối tượng vừa sửa, bỏ qua sau U / REDO);
  - `Services/DoorPartnerApplier` (đăng ký ở `WallsModule`).
- Module Đối tác:
  - block `TPA_CUA_` không vân tay → loại "cửa";
  - **Quét file đang mở** (`TPA_PARTNER_SCAN_SELF`, nút trên tab): so với vân tay + mục lục trong chính file.
- Tài liệu: spec interop "Ghi chú I3" + bảng mức hỗ trợ; `src/Modules/TPArch.Module.Walls/CLAUDE.md`; F 299–312; pitfalls (sự kiện Database +
  Idle); HANDOFF; plan.

- Review bằng agent `cad-api-reviewer`, đã sửa: lệnh tự gửi tách riêng `TPA_OPENING_SYNC_AUTO` (không gửi trùng / không lỡ đồng bộ cả
  bản vẽ); tường đọc lỗi không làm mất cửa; mở ForWrite cả trên layer khóa; tường copy (kể cả dán tại chỗ) nhận ra qua `OpeningRefs`;
  nạp block thư viện trước khi đổi MA_KIEU (`IPartnerApplierPreparation`); quét file đang mở xóa bản sao còn sót (`InOpenFile`).
- MIRROR có xóa bản gốc / cắt + dán: đồng bộ trong phiên và bộ so 3 chiều (`ChangeScanner`: bản gốc mất + đúng một bản sao → "sửa") coi là
  dời / lật bản gốc (test mới).

- Người dùng thử (ảnh 25/10): sửa file đối tác TRÊN MÁY CÓ TP-Arch (xóa cửa, dời tường) → quét ra 0 thay đổi. Nguyên nhân: tool bên đối
  tác đóng vân tay mới + lưu ghi lại mục lục → mất gốc lúc gửi; tường chưa có vân tay (I4). Sửa: `ChangeScanner` nhận ra đối tác dùng
  TP-Arch (vân tay bên đó mới hơn) → so thẳng với file của bạn (gốc = vân tay cũ hơn; mốc lúc gửi cho xóa / thêm mới; bỏ qua tag vẽ lại),
  `PartnerChange.Note` hiện ở cột Ghi chú. Thử F 313.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới. Áp dụng Q4: mở thẳng file đối tác KHÔNG tự áp (tự đồng bộ chỉ cho sửa trong phiên; file đối tác → nút
  "Quét file đang mở").

## Kiểm tra
- Test Core: xanh (494). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 299–312).

## Còn dở / việc tiếp theo
- Đối tác xoay cả tường kèm cửa → bộ áp cửa báo "phải song song tường" (tường chưa có bộ áp tới I4).
- Tham số động cho cửa (kéo rộng / lật bằng grip động) — I8.
- I4: tường → block có tên + thuộc tính + bộ áp.
