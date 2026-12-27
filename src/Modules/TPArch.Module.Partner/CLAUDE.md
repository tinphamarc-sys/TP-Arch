# Module Đối tác (TPArch.Module.Partner) — chặng I

Spec: `docs/specs/interop/README.md`. Quyết định: ADR-0011 (+ ADR-0010). Nguyên tắc chung: AGENTS.md mục "Nguyên tắc cốt lõi: tương thích
đối tác".

## Vai trò

- `Services/IndexWriter`: trước mỗi lần LƯU (`Database.BeginSave`) ghi mục lục `TPA_INDEX` (NOD) = vân tay mọi đối tượng gốc. Lỗi chỉ ghi log.
- `TPA_PARTNER_SCAN` (`Commands/PartnerCommands`): chọn file đối tác (hoặc cả thư mục) → `Services/PartnerScanner` đọc ngầm
  (ReadDwgFile, không sửa file đó) → `ChangeScanner.Compare` (Core, so 3 chiều) → `PartnerState.Results` → mở bảng thay đổi.
  `TPA_PARTNER_CHANGES` mở lại bảng.
- Bảng `Views/PartnerChangesDialog` (+ `ViewModels/PartnerChangesViewModel`): đóng với hành động Áp / Zoom → lệnh làm rồi mở lại.
- `Services/PartnerApplyRunner`: mỗi mục một giao dịch con; bộ áp lấy từ `PartnerAppliers` (lớp Cad) theo loại; ghi nhật ký `TPA_CHANGELOG`.
- Tab `Views/PartnerView` (+ `PartnerViewModel`, `IPartnerState`): nút chỉ gửi lệnh; tóm tắt + nhật ký.
- Bảng thống kê / danh mục (I7d, AutoCAD Table) — ngoại lệ vì bảng do 4 module vẽ: module này đăng ký bộ áp DÙNG CHUNG `TablePartnerApplier`
  (lớp Cad, loại `schedule` + `sheetindex`) và lệnh `TPA_TABLE_SYNC(_AUTO)` (`Commands/TableSyncCommands`, đăng ký `EditSync`). Phần riêng của từng
  loại bảng nằm ở module vẽ bảng đó (`IToolTableSource`, `ToolTables.Register`) — module này vẫn không tham chiếu module khác.
- Mini panel của bảng (26/12, spec "Bảng: sửa tay"): `Services/TableSelectionWatcher` (chọn đúng một bảng của tool, không có lệnh → hiện) → `Services/TablePanelHost` →
  `Views/TableQuickPanel` (hình thu nhỏ, Core `TableSketch`). Bấm → `TableChange` → lệnh `TPA_TABLE_QUICKEDIT` → `ToolTables.Change`; bấm liền tay thì dồn vào một lệnh.

- I9: block `TPA_TRUC_…` → loại `gridaxis` (bộ áp ở module Công trình).

## Quy tắc

- Module này CHỈ đọc vân tay (`TPArch.Cad.AutoCAD.Interop.Fingerprints`) — không tham chiếu module khác.
- Đóng vân tay là việc của module vẽ đối tượng (`Fingerprints.Stamp` ngay sau khi vẽ / vẽ lại).
- Bộ áp của từng loại nằm ở module vẽ loại đó (vd. `TPArch.Module.Project/Services/TagPartnerApplier`), đăng ký bằng
  `PartnerAppliers.Register` trong `Initialize`; tự kiểm tra trước / sau, trả lỗi để bộ chạy hoàn tác.
- Logic so sánh / đọc số liệu ở Core `TPArch.Core.Interop` (có test) — không viết ở đây.
- Nhận nuôi (I8b): bộ quét dùng `Adopters.Catalog` / `ScanCurves` (lớp Cad) nhận block thư viện / nét tim tường chưa có dữ liệu → dòng "thêm mới";
  `PartnerApplyRunner` chuyển dòng thêm mới cho bộ nhận nuôi (`IAdopter`, đăng ký ở module vẽ loại đó); lệnh `TPA_ADOPT` (`Commands/AdoptCommands`,
  nút "Nhận nuôi…" trên tab).
- ADR-0020: block `TPA_BONG_TRUC_…` → loại `gridbubble` (bộ áp ở module Công trình, chỉ nhận sửa chữ = đổi tên trục).
- W4b (tường nét rời, ADR-0021): `Fingerprints.ScanModel` quét cả nét tim tường (vân tay trên Curve). Thứ không có vân tay (vùng gộp tường) → nguồn thay đổi thêm
  `IPartnerChangeSource` (`PartnerChangeSources`, lớp Cad) do module vẽ đăng ký; `PartnerScanner` gọi `Scan` (trong giao dịch bản vẽ đó) rồi `Resolve` (với file đang mở).
