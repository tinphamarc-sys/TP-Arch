# Mục KIỂU DIM trong ⚙ Tiêu chuẩn

Người dùng 19/12: "thêm 1 dòng thiết lập tiêu chuẩn dim nằm dưới tỷ lệ và chữ, chức năng có thể hút 1 dim trên cad lưu vào folder của tool, khi chọn mẫu dim đó, bấm áp chuẩn
thì tool áp vào bản vẽ cad dim đó mặc định với các tỷ lệ thông dụng khác nhau (có thể thiết lập tùy chọn thêm / bớt), cho xem trước demo". Demo (4 lượt, đã duyệt):
https://claude.ai/artifact/MtnchkNbumBxdMF497eV2j

## Đã chốt (theo thứ tự hỏi)

1. **Mẫu thay M-Dim cho MỌI dim tool vẽ** (câu 1 — "Chọn thay cho mọi dim"): dim tự động, triển khai phòng, mặt cắt… dùng kiểu theo mẫu đang chọn (AGENTS mục 30 vẫn giữ: kiểu
   `<tên>_1.<tỷ lệ>`). Mẫu "M-Dim (tool)" = như trước.
2. **Mục riêng "Kiểu dim"** ngay dưới Tỷ lệ & chữ (khối thu gọn được, nhớ đóng / mở `settings.dimstyle`). Ô "Chữ dim" chuyển từ Tỷ lệ & chữ vào đây.
3. **Gióng cố định (Fixed length extension lines, DIMFXLON) LUÔN BẬT** — ô chỉ đổi độ dài (mặc định 7 mm), chữ mờ "Luôn bật". Hút dim không bật → lấy 7.
4. **Áp chuẩn ghi đè kiểu trùng tên**: bản vẽ đã có `M-Dim_1.50`… → tool ghi đè bằng thông số của tab; kiểu khác (copy M-Dim, NCD…) giữ nguyên. Dim đang dùng kiểu bị ghi đè được
   tính lại hình. (Vẽ dim ngoài Áp chuẩn vẫn như cũ: kiểu chưa có thì tạo, đã có thì dùng nguyên — `DimStyles.Ensure`.)
5. **Thiết lập thường dùng** (lượt 3): lớp ngoài = Mẫu (ô chọn + icon hút) · Tên kiểu · Chữ dim · Mũi tên (cỡ + 4 hình: Gạch kiến trúc / Gạch chéo mảnh / Mũi tên đặc / Chấm tròn)
   · Gióng cố định · Khoảng lớp · Số lẻ (DIMDEC) + Trên đường | Giữa đường (DIMTAD) · Màu Nét / Chữ · Tạo cho (chip tỷ lệ × / ＋). "▸ Nâng cao" (`PanelMore`): Kiểu chữ · Rộng chữ ·
   Chữ cách đường (DIMGAP) · Đường dim thò (DIMDLE) · Gióng thò qua (DIMEXE) · Gióng cách điểm đo (DIMEXO) · Làm tròn (DIMRND). Số đo = mm khi in.
6. **Tên kiểu** (câu 2 — người dùng không chọn; theo đề xuất, đã báo): ô "Tên kiểu" mặc định M-Dim → kiểu `M-Dim_1.<tỷ lệ>` dù mẫu hút từ file nào (mẫu chỉ mang HÌNH DÁNG) → Áp chuẩn
   luôn ghi đè đúng bộ kiểu của tool.
7. **Tạo cho**: mặc định 1:20 · 1:25 · 1:50 · 1:100 · 1:200; Áp chuẩn tạo / ghi đè kiểu cho các tỷ lệ này + tỷ lệ bản vẽ (luôn có) và đặt kiểu theo tỷ lệ bản vẽ làm hiện hành.
8. **Hút mẫu**: icon hút → bấm MỘT dim → thông số thật của dim (gồm thiết lập riêng) đổi ra mm giấy (dim DIMSCALE > 1: giữ; dim vẽ cỡ thật — DIMSCALE ≤ 1, chữ > 20 — chia tỷ lệ bản
   vẽ trên tab). Tên mẫu = tên kiểu bỏ đuôi `_1.xx`. Mẫu vào ô Mẫu "(mới)", **chờ bấm Lưu** mới ghi file `TP Arch\Thư viện\Dim\<tên>.json` (cùng tên → ghi đè) — như hút layer / hatch.
9. **Áp dim chọn** (lượt 4, người dùng: "quy trình là người dùng chỉnh trên tab => quét dim => bấm vào icon áp"): đổi ô trên tab → nhãn ô khác bộ đã lưu chuyển **cam** → icon áp đầu
   khối (mờ khi không có ô cam) → chọn / quét dim (Enter = xong; có vùng chọn sẵn thì dùng luôn) → chỉ các ô cam được đặt RIÊNG lên dim đó (override), kiểu dim + dim khác giữ nguyên,
   một bước UNDO. Khoảng lớp đổi → các hàng dim đã chọn cùng hướng + cùng phía dời ra cho cách đều (hàng gần hình đứng yên — Core `DimRows.Respace`). Tên kiểu, Tạo cho không áp lên dim.
10. **Áp xong ô tự về như chuẩn** (câu 3 — "Tự về như chuẩn"): các ô cam trở lại số của bộ đã lưu → không lỡ Lưu / Áp chuẩn làm đổi cả bộ.
11. **Áp chuẩn sau khi đã áp riêng** (câu — người dùng không chọn; theo đề xuất, đã báo): dim giữ phần riêng (override không bị xóa), các ô khác theo kiểu.

## Code

- Core `Settings/DimStyleSpec.cs` thêm `textAbove`, `decimals`, `rounding`, `scales`, `sample` (có mặc định — không tăng version); `Settings/DimStyleRules.cs` (`DimField`, `Changes`,
  `FromDimension`, `ModelFactor`, `WithLook`, `ScalesToApply`, `BaseName` / `Pattern` / `SampleName`), `Settings/DimRows.cs`, `Settings/DimSampleLibrary.cs`; thư mục
  `TpaFolderLayout.Dim` / `TpaFolder.DimFolder`. Test `DimStyleRulesTests` (gồm `DimRowsTests`, `DimSampleLibraryTests`).
- Cad `DimStyles`: `Write` (tạo / ghi đè, chung `Fill` với `Ensure`), `MakeCurrent`, `Read` (dim → `DimReading`), `ApplyOverrides`. Standards `DrawingSettingsStore.ApplyDimStyles`
  (gọi trong Áp chuẩn — `SettingsCommands.ApplyToDrawing`).
- Module Settings: `ViewModels/DimStyleViewModel.cs`, `Commands/DimStyleCommands.cs` (`TPA_DIM_SAMPLE_PICK`, `TPA_DIM_APPLY`), cầu `StandardsPick.PendingDimApply` /
  `PendingDimSamples` / `DimPicked` / `DimApplied`; Lưu ghi mẫu chờ (`SettingsCommands.SaveDimSamples`). Khoảng lớp đổi → `DimSettings.SpacingPaper` (dim tự động) theo.

## Lưu ý

- Bố cục palette (19/12, người dùng: "điều chỉnh lại cho gọn gàng giống thiết kế của demo"): nhãn đủ chữ, mỗi dòng cao một ô nhập; mũi tên = 4 nút nhỏ một hàng;
  "Vị trí chữ" một dòng riêng; Màu = "Nét ▢ · Chữ ▢"; Tạo cho = chip nhỏ "1:20 ×" + ô "1: [ ] ＋" cuối cùng hàng; ▸ Nâng cao kèm tên biến AutoCAD mờ.
- Mũi tên đặc = DIMBLK rỗng; Gạch chéo mảnh = block `_OBLIQUE`; block mũi tên tạo bằng cách đặt tạm DIMBLK (`ArrowBlocks`) — chỉ được khi bản vẽ đang mở.
- Dim trên layer khóa: Áp dim chọn bỏ qua + báo số; Áp chuẩn không tính lại được hình (đổi khi REGEN).
