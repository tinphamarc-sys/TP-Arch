# 2026-12-17 — Claude Code (Opus 5.5) — ⚙ Tiêu chuẩn: Layer hệ thống, ô layer gộp, layer dim / hatch

Nhánh / PR: `claude/layer-he-thong` (link PR trong HANDOFF / mô tả PR)

## Người dùng yêu cầu
- "trong mục layer cần tách riêng 1 hệ để thiết lập layer các nét chuyên biệt do tool tạo ra … gọi là layer hệ thống, thu gọn/mở ra được nhớ lần chỉnh trước đó, mục nằm dưới
  layer bình thường, khi bấm áp chuẩn chỉ đưa hệ layer thường vào bản vẽ, khi chỉ bấm vào các nút layer, thì nó sẽ thành layer hiện hành, còn chọn đối tượng trước mới bấm nút
  thì gán layer vào đối tượng, tất cả đều có thể lưu vào bộ chuẩn".
- Trả lời câu 1: "chọn 1, và thêm chức năng cho layer thường với 2 nút layer dùng để gán dimlayer và hatchlayer, 2 nút này xếp nằm cuối … bấm chuột phải …".
- Làm rõ: "chọn cách B, nhưng bạn xếp gọn lại bộ layer thường mặc định giúp tôi, các nét đang trùng nhau gom lại thành 1, tên hiện đúng tên layer vd: A_Dim".
- Câu 2: "Cập nhật layer đã có". Giữa chừng: "sửa giúp tôi luôn A_illutrator, chữ i ghi thường".

## Đã làm
- Core: `LayerIds.SystemIds` / `IsSystem`; `LayerGroups` (gom ô, `ShouldApply`, `RouteValue`); `ProjectSettings.DimLayerId / HatchLayerId` (+ `DimLayer` / `HatchLayer`),
  `FixOldDefaultLayerNames`; `standards/layers.json` xếp lại theo nhóm việc, `A_illustrator`. Test `LayerGroupsTests`.
- Áp chuẩn: `DrawingSettingsStore.ApplyLayers` bỏ layer hệ thống chưa có; `SymbolTables.EnsureLayer(apply)` đổi chữ hoa / thường; `StandardsAssignCommands.ApplyRoutes`.
- Lệnh `TPA_LAYER_CURRENT`, `TPA_LAYER_ROUTE`; `CommandPlacements.Elsewhere`.
- Tab: ô gộp (`LayerTiles.cs`), ô hiện hành sáng cam (`SettingsModule.TrackCurrentLayer` nghe CLAYER), 2 ô Dim / Hatch, menu chuột phải, nhóm LAYER HỆ THỐNG (nhớ thu gọn),
  khung sửa ô (tên, màu, loại đối tượng dùng). `Tpa.ContextMenu` / `Tpa.MenuItem` trong Dark.xaml.

## Người dùng đã chốt
- Ghi ở spec `docs/specs/settings/system-layers.md` (bảng "Các lựa chọn đã chốt").

## Kiểm tra
- Test Core 2472 xanh; build 2021 + 2025 0 lỗi.
- Dựng tab ngoài AutoCAD (WPF, stub màu ACI): 19 ô thường + 6 hệ thống, ô hiện hành sáng, menu chuột phải có ✓, ô hệ thống không menu, đổi tên gộp ô, bấm ô gửi đúng lệnh.
- AutoCAD: CHƯA thử (AutoCAD người dùng đang mở; thư mục TP Arch trên Google Drive — AutoCAD thử sẽ ghi vào đó). F 1839–1848.

## Còn dở / việc tiếp theo
- Chờ người dùng thử F 1839–1848.
- Tách một loại đối tượng khỏi ô gộp sang layer riêng; ô màu ACI 7 trên nền sáng.
