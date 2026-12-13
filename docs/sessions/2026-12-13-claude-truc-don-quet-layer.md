# 2026-12-13 — Claude Code (Opus 5.5) — Trục đơn, tỷ lệ lưới, quét lưới theo layer

Nhánh / PR: `claude/truc-don-quet-layer` (nền main 0.4.0)

## Người dùng yêu cầu
- (ảnh tab Trục & Cos) "thêm nút vẽ lưới đơn bên cạnh nút vẽ lưới, nút này bấm điểm đầu và điểm cuối sẽ ra 1 trục tự do, khi bấm vào hệ trục trong minitab thêm chỗ thay đổi
  tự do tỉ lệ trục (hiện sẵn các tỷ lệ phổ thông, mặc định tỷ lệ 1/100), nâng cấp phần quét lưới có thể quét nhận nét xuyên block, xref, trước khi quét sẽ pick để chọn layer
  trước, sau đó quét chọn thì chỉ lấy layer đã chọn làm trục."

## Đã làm
- Core: `Grids/GridSingleAxis.cs` (chiều trục phải / lên, tên theo phương + trục cùng phương, lưới nhận theo khung bao), `Grids/GridScales.cs` (tỷ lệ phổ thông, mặc định 100,
  tỷ lệ lưới mới), `Grids/GridScan.cs` (khớp layer, nét chạm vùng quét, bỏ vòng tròn bóng < 1500), `GridCurves.InOrder` + dùng trong `Absorb`.
- Module Project: `Commands/ProjectCommands.GridSingle.cs` (`TPA_GRID_SINGLE`, lặp như LINE), `Commands/ProjectCommands.GridScan.cs` (`AskScanLayers`, `ScanRegions` theo từng
  đối tượng, `ReadNestedCurves`), `PickCurves` / `ReadCurve` (polyline pháp tuyến −Z trong block soi gương), `SetGridScale` trong `ProjectCommands.GridAxis.cs`, `CreateOwnGrid`
  gán tỷ lệ nhớ; panel lưới hàng Tỷ lệ (ComboBox sửa được), tab nút [Trục đơn], ribbon, `CommandPlacements`.
- Tài liệu: spec free-drawing, CHANGELOG, HANDOFF, plan, F 1671–1678.

## Người dùng đã chốt (trong chat)
- Trục đơn bấm 2 điểm; tỷ lệ trục đổi tự do trên mini panel, sẵn tỷ lệ phổ thông, mặc định 1/100; quét lưới chọn layer trước, xuyên block / xref — ghi spec free-drawing.
- AI tự chọn (không hỏi, ghi spec): trục đơn vào lưới đang có khi bấm gần nó, không hỏi tên; tỷ lệ chỉ của lưới đang chọn, lưới mới nhớ tỷ lệ lần trước; Enter ngay ở bước
  layer = như cũ (không bắt chọn — mục 34).

## Kiểm tra
- Test Core 2197 xanh (thêm GridSingleAxisTests, GridScanTests, GridScalesTests, Absorb theo vị trí — test này đỏ khi bỏ sắp xếp). Build 2021 + 2025 xanh.
- AI thử AutoCAD 2021 riêng (DLL thử `TPArch.Module.ZzGrid` dựng block + xref, giả lập ô tỷ lệ): trục đơn, nhập vào lưới, quét block / xref, tỷ lệ + U đều đúng (lần đầu thấy lỗi tên
  6a / 6aa → sửa `InOrder`). Mẹo: QUIT trong script vẫn lưu bản vẽ → mỗi lần chạy chép bản vẽ trống mới.
- Người dùng thử AutoCAD: chưa (F 1671–1678).

## Còn dở / việc tiếp theo
- Trục nhập vào lưới có sẵn lấy độ dài tự động (như quét lưới cũ); trục đơn chưa có bóng tạm khi kéo.
