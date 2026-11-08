# 2026-11-07 — Claude Code — Sửa THU-NHANH.bat trên máy chưa clone git + màu kẹt khi đổi sáng / tối

## Việc đã làm

- Người dùng bấm `THU-NHANH.bat` trên máy khác (thư mục tải ZIP, không phải git repo) → ba lỗi:
  1. "fatal: not a git repository" — chưa có `.git/`.
  2. "untracked working tree files would be overwritten by checkout" — file ZIP là untracked, `git checkout` từ chối ghi đè.
  3. "You do not have the initial commit yet" — lần chạy sau khi lần trước hỏng: `.git` có nhưng 0 commit → stash lỗi.
- Sửa `tools/thu-nhanh.ps1`:
  - Phát hiện thư mục chưa có `.git` → tự `git init` + `git remote add origin`.
  - Đổi cờ `$justInitialized` thành `$isEmptyRepo`: kiểm tra "chưa có commit" (bao gồm init lần trước hỏng).
  - Bỏ stash + thêm `--force` vào checkout khi repo rỗng (ghi đè file ZIP bằng file đúng từ nhánh).
  - Máy đã kẹt (script cũ trên máy chưa có bản sửa): người dùng gõ tay một lần `git checkout -f -B main origin/main` → chạy được.
  - PR #47 merge chỉ có lỗi 1; lỗi 2 + 3 đẩy sau merge → đưa vào PR mới cùng nhánh.
- Cập nhật `docs/HUONG-DAN-QUY-TRINH.md`: bỏ yêu cầu clone bắt buộc, ghi rõ tải ZIP cũng chạy được.

### Ảnh thử AutoCAD (tab Cửa + mini panel Tường T100)

- Đo màu điểm ảnh: thanh icon trái #EBEBEA, nền dòng gợi ý #EAF0FD, nền ô "Đường vẽ" #EBEBEA = đúng màu CHẾ ĐỘ SÁNG của `Rail` / `InfoSoft`; mọi
  màu khác (#232323, #2E2E2E, #383838, #F2603D) đúng chế độ TỐI → hai brush bị WPF freeze nên `TpaPalette.Apply` bỏ qua (`if (!brush.IsFrozen)`), chữ gợi ý
  (màu chữ tối) gần như trắng trên nền trắng, ô Đường vẽ mất chữ "Mép trái / Tim".
- Không tìm thấy code nào cố ý freeze hai brush đó (XAML chỉ DynamicResource; code vẽ có ghi chú không Freeze) → sửa tận gốc: `TpaPalette` đổi mỗi brush thành
  brush có Color BINDING tới `PaletteColorSource` (INotifyPropertyChanged, Apply = đổi bộ màu + báo đổi). Brush có binding → `CanFreeze = false` → WPF
  không freeze được, đổi chế độ luôn đổi đủ. `SectionSwatch` đổi `Clone()` → `CloneCurrentValue()`.
- Ghi chú vào `docs/specs/ui/design-system.md` mục 1. Thử: F 736–738.

### Quy tắc mới từ superpowers (github.com/obra/superpowers)

- Người dùng hỏi plugin superpowers giúp gì → không cài (dự án đã có spec → duyệt → test → review; plugin chỉ Claude dùng được, worktree / tự đề nghị merge
  vướng quy trình, nhiều subagent tốn). Lấy 2 ý vào `AGENTS.md` mục "Trước khi báo xong": chạy thử thật đủ trường hợp; sửa lỗi phải tìm gốc trước.

### Quy tắc từ mattpocock/skills (github.com/mattpocock/skills)

- Không cài (nhiều skill dựa vào issue tracker, tạo chỗ tài liệu riêng). Lấy 2 ý: `AGENTS.md` "Đầu phiên" bước 3 — chức năng mới chưa có spec thì hỏi người dùng
  từng câu một tới hết mơ hồ (ý `grill-me`); `docs/glossary.md` mới — người dùng nói ↔ tên trong code ↔ spec, mọi tên đã kiểm bằng grep (ý `domain-modeling`).
- Ý 3 (rà kiến trúc định kỳ) không cần thêm gì: người dùng nói "rà kiến trúc" khi muốn.

### Bộ hatch vật liệu theo bảng công ty + tỉ lệ hatch tự tính (ADR-0018)

- Người dùng gửi bảng "Tên gọi — hatch" của công ty, chốt qua 4 câu hỏi: BTCT = BT-01; bỏ gạch nung / không nung / AAC (còn "Tường gạch" ANSI31, giữ id `brick-fired`);
  đá AGAVEL, gỗ WOOD7, gỗ cắt qua WOOD2; tôn nền DOTS. Rồi yêu cầu: tỉ lệ hatch phải TỰ TÍNH theo tỷ lệ bản vẽ, không quá dày / thưa.
- Gốc lỗi: `hatchScale` cố định + AutoCAD đọc acadiso.pat / acad.pat theo MEASUREMENT (chênh 25,4) + triển khai phòng dùng một tỉ lệ cho khung 1:20 / 1:50 + cột hằng 10.
- Core `Hatching/HatchDensity` (khoảng nét gốc từ định nghĩa .pat, tỉ lệ = mật độ × tỷ lệ ÷ gốc, test); `MaterialDefinition.HatchSpacing` (mặc định 2 mm, không tăng
  schema); `DeployHatch.PaperSpacing`; `SettingsValidator` kiểm mật độ; bỏ `SettingsRules.HatchScaleFor`. Cad `HatchPatternCatalog.Find(name, db)` / `ScaleFor`
  (đúng file theo `db.Measurement`). `WallRenderer`, `ColumnRenderer` (tỉ lệ trong khóa block), `RoomDeployRenderer` (tỷ lệ riêng từng khung) dùng tỉ lệ tự tính.
  ⚙ Tiêu chuẩn cột "Mật độ". `standards/materials.json` 19 vật liệu; Builtin bê tông BT-01. F 739–743.

### Ảnh tab Tiêu chuẩn sau bộ vật liệu mới

- Ô Mã dòng đang sửa nền trắng: `DataGridTextColumn` tạo TextBox style riêng (không nhận `Tpa.TextBox`), `NumberEdit` cũng không kế thừa theme → 61 cột chữ
  toàn tool bị → sửa một chỗ `DataGridBehaviors.OnPreparingCellForEdit` (gán màu theme cho ô nhập của mọi `Tpa.DataGrid`).
- Tên "Bê tông gạch vỡ, đá (BT lót" bị cắt cụt → `NameCell` cắt "…" + chú thích đủ; đổi tên thành "BT lót (gạch vỡ, đá)".
- Ô hatch Đá (AGAVEL) đen trơn = máy KHÔNG có mẫu AGAVEL → `IHatchPicker.IsAvailable`, `MaterialRowViewModel.HatchMissing` (viền cam, chú thích hướng dẫn cài),
  `SettingsViewModel.MissingPatternsText` (dòng cam trên bảng), đọc lại sau mỗi lần mở bảng chọn mẫu. Hỏi người dùng AGAVEL hay GRAVEL (mẫu đá có sẵn AutoCAD). F 744–746.

- Người dùng chốt Đá = **GRAVEL** (có sẵn AutoCAD) thay AGAVEL; gộp "Tấm tường" + "Panel" (trùng — người dùng khoanh) thành một dòng `wall-panel`
  "Tấm tường / panel", mã TT, không hatch (18 vật liệu).

### Dim ảo tự né (ảnh "dim đè tường", "dính chữ"; người dùng thêm "ưu tiên thẳng hàng")

- Gốc: `TempDimRules.SegmentDims` đặt dim máy móc ở giữa đoạn kẹp vào phần chồng theo TIM → rơi lên tường vuông góc ở góc; phòng kín dim đứng + ngang ở tâm → số
  dính; mỗi khoảng còn hiện hai lần (đoạn A→B và B→A).
- Core: `SegmentCandidates` + `FreeStations` (phần chồng trừ chỗ thân tường cắt ngang dải đo, chừa 1,5 × cao chữ), bỏ dim trùng, `TempDimLayout` (thẳng hàng → giữa →
  lan ra; số trượt dọc nét; kiểm khung chữ / nét bằng hình chữ nhật xoay). `TempDim.LabelPoint / UpNormal / LabelShift` (display gọi Core). `WallDims` /
  `WallDrawDims.Compute` nhận cao chữ; module truyền ở `TempDimService`, `WallGripOverrule`, vẽ tường, lệnh dời theo số. Test tái hiện 2 ảnh + thẳng hàng (đã
  thử tắt phần thẳng hàng → test đỏ). F 747–749.

### Layer mặc định theo bảng layer công ty

- Người dùng gửi bảng Layer Properties (20 layer A_*: tên, màu ACI / RGB, kiểu nét, độ dày, trong suốt). Ánh xạ (đề xuất, người dùng gửi lại bảng có A_Wall):
  tường → A_Wall, tường BTCT + cột → A_structure wall, dầm + sàn → A_Structure slab, trục / tim tường → A_Grid, trát → A_illustrator, tag → A_Symbol, khung tên →
  A_Khung tên, triển khai nét thấy / khuất → A_Seen / A_Hidden Line; 6 layer vẽ tay tạo sẵn.
- Core `LayerDefinition` + `trueColor / linetype / lineweight / transparency` (có mặc định), `LayerStyles` (RGB, kiểu nét — "CONTINOUS" coi là liền, độ dày gần
  nhất, alpha), `LayerIds` mới (`WallStructure`, `Sheet`, `Seen`, `Hidden`, `Illustrator` + 6 vẽ tay), `LayerIds.WallEdgeFor` (bê tông → tường kết cấu nếu bản vẽ
  có), validator. Cad `SymbolTables.EnsureLayer(LayerDefinition, apply)` (nạp .lin theo MEASUREMENT) thay mọi chỗ tạo layer; lưu Tiêu chuẩn chỉ đặt thuộc tính đã
  khai báo. `DeployLayers.SettingsLayerFor` (bản vẽ chưa có layer chuẩn → TPA_TK_* cũ), `SheetRenderer` khung → `sheet`, `LayerRowViewModel` giữ thuộc tính +
  chú thích `StyleText`. F 750–753.
- Lưu ý: lệnh Nhận nuôi (TPA_ADOPT) nhận nét trên layer tim tường (nay A_Grid) — nét trục vẽ tay trên A_Grid có thể bị đề xuất thành tường.

### Cột theo ảnh review (cột ở góc tường chồng lên tường)

- Người dùng: cột layer A_Structure slab, hatch vật liệu BTCT (sửa mật độ), hatch đúng layer hatch vật liệu, cột và tường chồng nhau. Hỏi 2 câu, người dùng chọn:
  **tường dừng ở mặt cột** (như Revit) và **hatch theo vật liệu của kiểu cột** (ô Vật liệu thay ô mẫu hatch, mặc định BTCT).
- Gốc: `ColumnRenderer` hatch theo mẫu lẻ của kiểu (mặc định SOLID) với mật độ mặc định + tỉ lệ dự phòng 10, hatch trên layer cột; tường không biết có cột.
- `layers.json` cột → A_Structure slab (6, 35). Core `ColumnType` / `Column.MaterialId` (mặc định concrete, dữ liệu cũ → BTCT), `ApplyTo` chép;
  `ComponentObjects.ColumnBlockName` băm vật liệu. `ColumnRenderer`: vật liệu → mẫu + `HatchPatternCatalog.ScaleFor(mật độ vật liệu)`, hatch layer `wall-hatch`, khóa
  block gồm layer + mẫu + tỉ lệ. Bảng Kiểu cột: ô Vật liệu (`MaterialOptions`).
- Tường dừng ở mặt cột: Core `Geometry/ConvexClip` (Cyrus–Beck chuyển từ `BeamRules`, `Outside`, `Subtract` vùng nhiều vòng trừ đa giác lồi theo dải nửa mặt phẳng),
  `Walls/WallColumnCut` (mép / trát / nắp / má cửa / hatch; tim giữ; cùng tầng). Cad `Interop/WallCutters` (sổ: `IColumnCutterSource`, `IWallRefresher`). Tường:
  `WallRenderer.Compute(wall, space)` cắt theo cột, `WallColumnRefresher`. Cấu kiện: `ColumnCutterSource`, `ColumnRenderer.Create / Update / Erase` vẽ lại tường chạm
  chỗ cũ (dữ liệu lưu + BlockReference) + chỗ mới, cùng transaction; không đổi chỗ / tiết diện / tầng thì bỏ qua. F 754–757.

### Quy chuẩn tiết diện mặc định

- Người dùng chốt: tường không vữa 100 / 200; có vữa 110 (15 + 80 + 15), 230 (15 + 200 + 15); cột / dầm theo kích thước thông dụng nhà ở (200 / 250 / 300 / 350 /
  400…); sàn 100 / 120 / 150 / ….
- `WallTypeRules.Defaults` T100, T110 (lõi 80), T200, T230 (lõi 200, trong / ngoài), mã = bề dày tổng (`TotalThickness`, `Duplicate` đề xuất mã theo tổng), Id
  `wt-default-t<tổng>` (khác Id cũ → tường cũ không đổi nghĩa). `ColumnRules.Defaults` C200, C200x300, C250, C300, C300x400, D300; `BeamRules.Defaults` 200×300,
  200×400, 250×400, 250×500, 300×600; `SlabRules.Defaults` thêm S200. Ô gợi ý kích thước các bảng kiểu theo bước 50; tường gợi ý lõi 80 / 100 / 150 / 200 / 250 / 300.
- Test hình học / thống kê chuyển sang bộ cố định `ComponentFixtures` (tiết diện cũ) — test bộ mặc định kiểm đúng quy chuẩn mới. F 758–759.

## Kiểm tra

- `dotnet test tests/TPArch.Core.Tests`: 1023 xanh.
- `THU-NHANH` chạy thử bằng `pwsh` 7.4 trên Linux (GitHub thay bằng bản sao bare qua `url.insteadOf`): tải ZIP lần đầu, `.git` có nhưng 0 commit,
  clone + file sửa tay → cả 3 lấy đúng nhánh (bước 2/3 xong, tình huống 3 cất stash). Bước 3/3 build / cài lỗi như dự kiến (chỉ chạy trên Windows).
- Hatch: `dotnet test` 1036 xanh; biên dịch thử Cad + UI + Infrastructure + module Walls / Components / Project / Settings (AutoCAD.NET 24, net48, XAML = lớp giả): sạch.
- Cột / tường dừng ở mặt cột: `dotnet test` 1078 xanh (ConvexClipTests, WallColumnCutTests, cột MaterialId); biên dịch thử Cad + module Tường / Cấu kiện /
  Công trình / Cài đặt (net48): 0 lỗi, không cảnh báo mới. Hiển thị chỉ kiểm được trong AutoCAD (F 754–757).
- Biên dịch thử `TpaPalette.cs` + `ThemeColors.cs` trên Linux với gói tham chiếu net48 (WPF): sạch, không cảnh báo. Chạy thật chỉ kiểm được trong AutoCAD.

## Nhánh

`claude/jolly-feynman-2xr104` (lấy lại từ `main` sau PR #46 merge; đã merge `main` sau PR #47 + phát hành 0.2.9)
