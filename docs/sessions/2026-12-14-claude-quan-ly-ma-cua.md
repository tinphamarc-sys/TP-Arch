# 2026-12-14 — Claude — Bảng Mã cửa (quản lý mã cửa đang dùng)

**Nhánh:** `claude/quan-ly-ma-cua` (nối tiếp `claude/keo-cua-o-mau` — PR #110 chưa gộp, nên PR này gồm cả phần đó)

## Người dùng yêu cầu

"tạo nút bên cạch nút đặt cửa với chức năng là mở ra danh sánh quản lí các mã cửa đang được sử dụng, với đầy đủ các chức năng, thông tin của toàn bộ mã cửa, đặc biệt là biết cửa
nào đang sử dụng với số lượng bao nhiêu, có thể xóa,đổi tên,... được mã cửa đang sử dụng, xóa được cửa đang không dùng trong bảng vẽ"

## Người dùng đã chốt (hỏi 5 câu — ghi ở spec `docs/specs/walls/door-codes.md`)

1. Nâng cấp bảng Kiểu cửa cũ thành bảng Mã cửa; nút tab + ⚙ panel mở cùng bảng (ngoại lệ AGENTS mục 32 — đã ghi vào AGENTS).
2. Đếm chia cột theo nguồn: File · Block (× số bản chèn) · Xref · Tổng; hình md / mc và hình triển khai không tính.
3. Xóa mã đang dùng → hỏi: chuyển sang mã khác / xóa cửa.
4. Thêm: Nhân bản mã, Dọn mã không dùng (không làm: chọn trên bản vẽ, gộp mã).
5. Bố cục danh sách + khung chi tiết; Lưu mới áp, một bước UNDO.

## Đã làm

- Core: `Walls/DoorCodes.cs` — `DoorSource`, `DoorCodeUsage`, `DoorCount`, `XrefOnlyCode`, `DoorCodeTally`, `DoorCodeRules` (`Match`, `Tally`, `Unused`, `Resolve`, `Decide`);
  test `DoorCodeRulesTests` (7). `CommandPlacements`: nút `TPA_DOORTYPES` "Mã cửa" (icon Table) sau Đặt cửa; test vị trí nút.
- Walls: `Services/DoorCodeCensus` (đếm; block nhóm tầng = File; block động `*U`); `DoorTypeRowViewModel` / `DoorTypesDialogViewModel` viết lại (số theo nguồn, chuyển / xóa,
  Dọn, tìm, lỗi ô Mã trùng / trống + ô cỡ chữ sai bằng FieldError); `Views/DoorTypesDialog.xaml` (danh sách + chi tiết, khung hỏi xóa, chân bảng chuẩn);
  `WallCommands.DoorTypes.cs` — `SaveDoorCodes` (internal), `ApplyRemovals`, `PurgeDoorBlocks`.
- UI: icon `Tpa.Icon.Clean` (chổi) trong `Dark.xaml`.
- Tài liệu: spec door-codes (mới), pointer trong door-types, glossary, CLAUDE.md module Walls, AGENTS mục 32, plan, CHANGELOG, F 1726–1737.

## Kiểm tra

- Test Core: 2266 xanh. Build 2021 + 2025 OK.
- AI thử AutoCAD 2021 riêng (DLL thử ZzDoor `Test3.cs` gọi ViewModel + `SaveDoorCodes`, chụp bảng ra PNG): đếm D1 = File 3 · Block 4 · Xref 2; xóa D2 + UNDO; chuyển D2 → D1;
  đổi D1 → DX (7 cửa, block `_DX_`, `_DX_MD`); nhân bản; Dọn bỏ 4 mã + 3 block. Ảnh: danh sách, khung hỏi xóa, Dọn, lỗi trùng mã, tìm không ra.
- Soát code (agent cad-api-reviewer + ui-reviewer) → đã sửa: xóa cửa trên layer khóa, Dọn block chạy SAU bảng thống kê, block nhóm tầng đếm File, block động `*U`, refresh
  block một lần, mã đích mất → cảnh báo; ô sửa dùng `Tpa.Field.*` + FieldError, `HasError` báo đúng, icon cảnh báo / lỗi, "Không có mã khớp", câu nhắc ngắn, icon chổi.
  Chưa làm (ghi lại): gộp ba vòng duyệt tường lúc Lưu thành một (chỉ tốn khi bản vẽ rất lớn).
- Người dùng thử: chưa — F 1726–1737.

## Còn dở / việc tiếp theo

- Người dùng thử F 1726–1737 (và F 1706–1725 của PR #110).
- Cửa trong `*U` của block động: đếm được nhưng chuyển / xóa chỉ sửa định nghĩa gốc (bản `*U` không đổi) — như các lệnh sửa kiểu cửa khác.
