# Module Bộ bản vẽ (TPArch.Module.Sheets) — tab Hồ sơ (trước 24/12: Xuất bản; ADR-0007, R1b)

Bản vẽ đặt và in trên MODEL. Bảng như Sheet Set Manager: bấm tên bản vẽ → màn hình zoom vừa khung. Spec `docs/specs/ui/README.md` mục 4.

## Trạng thái

- R1b (đã viết code, chờ build): khung bản vẽ `tpa.sheet` + khung tên mẫu, danh mục `tpa.sheetindex`, lệnh TPA_SHEET_*, tab Xuất bản.
- R7: in / PDF hàng loạt theo khung, chọn nhiều, kéo thả; khung tên block thuộc tính lấy từ Tiêu chuẩn.

## Cấu trúc

- Core `TPArch.Core.Sheets` (`SheetModels.cs`, test `tests/TPArch.Core.Tests/Sheets`): SheetFrame, SheetRules (khổ × tỷ lệ, nhóm + tiền tố,
  Ordered / Renumber / Move, hình khung + khung tên, bảng danh mục), SheetStorage.
- `Services/SheetService` (ISheetBoard): quét Model → `SheetItem` (handle, khung, khung bao). Quét lại khi đổi bản vẽ và sau lệnh có thể
  thêm / xóa / dời khung (ERASE, COPY, MOVE, UNDO… và mọi TPA_SHEET_*). Bấm chọn khung trên bản vẽ → `Highlighted`.
- `Services/SheetRenderer`: vẽ khung (block có tên `TPA_KHUNG_…` + thuộc tính, I7a) / danh mục (AutoCAD Table qua `ToolTables`, I7d), cập nhật
  giữ vị trí. `Services/SheetIndexTableSource`: sửa ô TÊN BẢN VẼ trong danh mục → đổi tên khung (qua `Rewrite`, `applied` = handle bảng).
- `Commands/SheetsCommands`: mọi lệnh sửa gọi `Rewrite` — đọc mọi khung + danh mục, sửa danh sách, vẽ lại TẤT CẢ trong 1 transaction.

## Quy tắc

- Tab chỉ gửi lệnh: đặt `PendingGoto / PendingEdit / PendingMove` trên service rồi `ICommandSender.Send` (rule wpf-mvvm).
  Gõ lệnh tay: chọn sẵn khung (pickset) hoặc bấm chọn.
- Số hiệu KHÔNG gõ tay: tiền tố nhóm + 2 chữ số theo thứ tự trong nhóm (`SheetRules.Renumber`).
- Khung tên lấy thông tin qua `IProjectService.GetCurrent()` (Tên, Chủ đầu tư, Địa điểm, Đơn vị thiết kế, Người vẽ — tab Dự án).
- Không mở layout / viewport (layout làm sau bản 1, ADR-0007). `TPA_SHEET_GOTO` đưa về Model (TILEMODE = 1) trước khi zoom.

- B6b (16/11, spec room-deploy "B6"): mini panel khung tên — `Services/SheetPanelHost` (vùng chọn một khung → `Views/SheetQuickPanel` / `ViewModels/SheetQuickViewModel`), lệnh
  `TPA_SHEET_SETUP` (`Commands/SheetsCommands.Setup.cs`: hỏi `ISheetContent` của module sở hữu hình — bộ triển khai — không có thì `UpdateDirect` đổi khung giữ góc). `SheetPlacer.UpdateSheet`
  cho module khác dời / đổi cỡ khung. `SheetService` xét vùng chọn lúc rảnh nếu đang có lệnh / LISP, quét khung khi danh sách rỗng.
- Tự do đổi khổ / tỷ lệ (người dùng chốt 23/11): `TPA_SHEET_SETUP` bật `SheetsRuntime.AdoptPendingEdits` (try/finally) → `UpdateDirect` gặp khung có chữ sửa tay chưa đồng bộ thì nhận
  (`SheetEditSync.Collect/Apply` + `Rewrite` giới hạn khung đó, như TPA_SHEET_SYNC) rồi đổi, trả `adopted`; ngoài lệnh này (⟳, đồng bộ bộ triển khai) vẫn không tự nhận. Không thêm
  đường từ chối mới cho khổ / tỷ lệ — chỉ cảnh báo.
- Bấm viền hình (24/11): `SheetService.Evaluate` — chọn MỘT đối tượng không phải khung → `ISheetContent.IsViewBorder` (module sở hữu, chỉ đọc) → khung chứa tâm viền →
  `SheetSelected` (`PickedBorder`); `TPA_SHEET_SETUP` đổi xong chọn lại khung (viền bị vẽ lại) để bảng nhỏ không đóng.
- Tự do dời (24/11, AGENTS.md mục 29): `UpdateDirect` với chỗ đặt của module → Core `SheetRules.PlaceKeepingUserOffset` (khung không đổi cỡ → ĐỨNG YÊN dù hình dời; đổi cỡ → theo
  hình + giữ độ lệch người dùng dời; ghi `SheetFrame.Placed` — trường thêm, vẫn
  schema 1 để bản cài cũ đọc được); dời khung bằng `TransformBy(Displacement)` (KHÔNG gán `Position` — thuộc tính không đi theo). Ô khung tên không khóa vị trí (`Unlock` block
  có sẵn); `UpdateSheet` giữ chữ dời tay (`ToolBlocks.MovedAttributes`), bỏ khi chuyển từ block cỡ thật cũ.
- Khung tên theo quy chuẩn ký hiệu (23/11): block `TPA_KHUNG_<khổ><N/D>` cỡ giấy (`SheetRules.PaperFrame`), `BlockScaling.Uniform`, bản chèn Scale = tỷ lệ (giữ dấu lật) — `SheetRenderer`.
  KHÔNG đọc kích thước khung từ block / extents — luôn từ dữ liệu (`SheetRules.Size`). Scale sửa tay = tỷ lệ mới: `SheetEditSync.ScaleEdits / HasScaleEdit` (Core
  `SheetObjects.ScaleFromInsert`), `RunSheetSync` ghi tỷ lệ mới trong `Rewrite` rồi gọi `ISheetContent.Apply` cho hình bên trong; `Rewrite` coi Scale sửa tay chưa quét là sửa chờ.
- Sắp xếp khung (27/11, spec room-deploy "Sắp xếp khung tên thẳng hàng"): lệnh `TPA_SHEET_ARRANGE` (`Commands/SheetsCommands.Arrange.cs`: Core `SheetRules.ArrangeRow` — hàng thẳng đáy,
  khung trái nhất làm mốc, khe = `ToolState` `sheets.arrange.gap` (0 = 20 mm giấy × tỷ lệ lớn nhất). Khung bộ triển khai → `ISheetContent.CanMoveContent / MoveContent` (module Công trình dời
  đúng nét theo thẻ hình + neo nếu là mặt bằng, vẽ lại bộ ngay để ghim, `DeploySheetSync`); nét thường (không dictionary / XData / xref) trong khung dời theo; khung khác có đối tượng của tool
  (mặt bằng tầng, mặt cắt, trích đoạn — toạ độ trong dữ liệu) GIỮ NGUYÊN + báo; khung xoay / lật giữ; khung dời → `PlacedX/Y` + vân tay đóng lại (không thành sửa chưa quét).
  Quét chọn ≥ 2 khung → `SheetService.SheetsSelected` → `Services/SheetArrangeHost` (panel `Views/SheetArrangePanel`). Đổi khổ / tỷ lệ ở `TPA_SHEET_SETUP` → `ISheetContent.Row` (bộ triển khai)
  → xếp lại cả hàng; mini panel khung tên có ô Khoảng cách + nút xếp hàng khi khung thuộc hàng.
