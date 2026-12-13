# 2026-12-11 — Claude Code (Opus 5.5) — Mini panel cửa dùng chung (cửa trong file = cửa xref ở file tổng)

Nhánh / PR: `claude/panel-cua-chung` (nền main 0.4.0)

## Người dùng báo
- 2 ảnh: panel cửa D4 trong file KIMTON_T3_MB và panel cửa xref D305 ở file tổng — "đồng bộ chức năng và giao diện minitab trên hình giống hệt minitab cửa trên file tổng hình 2,
  nhưng phần điền kích thước rong cao bau dinh đang thừa nhiều ô nhập, sắp xếp gọn lại, 2 minitab này từ giờ giống nhau, sửa hoặc nâng cấp thì tự đồng bộ".
- Trả lời 2 câu hỏi: (1) giữ cả 2 bộ chức năng, gộp thành một bảng gọn, không trùng; thiết lập = bánh răng; icon chức năng xếp ngang cạnh nhau, không để một nút chiếm cả dòng
  (Loại cửa cũng vậy); icon dưới ô mẫu xếp thẳng hàng dưới thùng rác, hình mẫu thu vào tránh đè icon. (2) "2 ô một hàng".

## Đã làm
- UI dùng chung (TPArch.UI): `QuickPanel/DoorPanel.xaml` + `DoorPanelModel` (gốc trừu tượng: trạng thái `DoorPanelState`, nguồn Tool / Xref / Partner, móc `OnEdit`,
  `OnSample`, `OnAction`, `OnLibraryPicked`, `OnConstruction`, `OnTypePicked`, `OnJambCoat`); `DoorTypeItem`, `DoorTypeSwatch`, `StepOption` chuyển sang UI.
- Module Tường `DoorQuickViewModel`, module Dự án `PartnerOpeningQuickViewModel` = lớp con chỉ nối lệnh; bỏ `DoorQuickPanel.xaml` và `PartnerOpeningQuickPanel.xaml`.
- Core `DoorPanelEdits` (Changes / ApplyTo kiểu / ApplyTo cửa / Leave / Rejoin) dùng lại `XrefDoorEdits.Values / SetType`. Test 3.
- Lệnh: `WallCommands.DoorShape` (Loại / Rộng / Cao / Bậu / Đồng bộ | Riêng cho cửa trên tường và cửa tự do, trong `TPA_OPENING_QUICKEDIT`); Đồng bộ ghi kiểu + áp mọi cửa
  cùng kiểu qua `ApplyTypeChanges` (tách từ bảng kiểu cửa) + `UpdateFreeDoors`. `DoorQuickPatch.Queue` gộp các ô số gõ liền tay.
- Bố cục (dựng thử offline WPF, rộng 270): Loại · Kiểu ⚙ · Kích thước R × C · Bậu / Đỉnh · Lanh tô ⚙ · [Đồng bộ | Riêng] + lật / mở / dời / loại cửa / sửa trong xref … 🗑 ·
  Mẫu cửa 💾 ⇄ · 3 ô mẫu (icon dọc bên phải) · Trong tường · ▸ Cấu tạo · ▸ Nâng cao.
- Tài liệu: spec `walls/door-types.md` mục "Mini panel cửa dùng chung", CHANGELOG, HANDOFF, F 1652–1660.

## Review (cad-api-reviewer + ui-reviewer) — đã sửa
- Bấm Riêng rồi gõ số liền tay (hai patch chờ) mất phạm vi → `DoorQuickPatch.Queue` gộp mọi ô (loại, số, phạm vi, lanh tô, cấu tạo); lệnh áp phạm vi trước, số sau.
- Đồng bộ ghi kiểu trước khi biết tường đang chọn hợp lệ → thử áp kiểu lên bản đọc của tường đó, không hợp lệ thì không ghi; tường đang chọn vẽ từ bản đã áp (giữ lanh tô / về Đồng bộ cùng patch).
- Nạp lại panel theo handle mới khi vẽ lại thay tường (`WallEditSession.ReplaceHandle` cập nhật cả cửa đang sửa); số không hợp lệ → ô về số trong bản vẽ; kiểu đã xóa → cửa riêng; cấu tạo ghi sau khi mã đổi (D → S).
- UI: chữ danh sách kiểu dùng `Tpa.Text.Mono` / `Muted`; ô Kiểu / Bước kéo không lấy focus; "Tắt"; tooltip ngắn; nút Loại cửa chỉ lúc sửa (lúc đặt không còn hàng một nút).

## Kiểm
- `dotnet test` Core 2189 xanh (gồm `XamlResourceTests`); build AutoCAD 2021 + 2025.
- **CHƯA kiểm trong AutoCAD** (cần chuột, AutoCAD người dùng đang mở): F 1652–1660.

## Việc tiếp
- Người dùng thử F 1652–1660 (và PR #103 F 1650–1651). PR #103 cùng thêm dòng vào `test-autocad-2021.md` — gộp sau sẽ phải chỉnh chỗ chồng.

## Lượt 2 (ảnh ô mẫu: "thích bố trí kiểu hình 1 … icon nằm bên cạnh cùng vùng ô demo … các ô nên cố định … kiểu mới icon bị nhỏ và chữ không cân đối")
- Ô mẫu: icon (thùng rác → lật → xoay) cỡ đủ 22 × 22, xếp dọc mép phải TRONG ô (như thùng rác góc ô của bản cũ); hình mẫu luôn chừa chỗ cột icon → ô cố định (Height 92),
  cỡ ô như nhau trước / sau khi chọn mẫu; chữ tên mặt giữa ô. Dựng thử offline: ô có mẫu / không mẫu cùng cỡ.

## Lượt 3 (ảnh ô mẫu + hộp "AutoCAD cannot continue" trên KIMTON_T3_recover: "giảm kích thước icon xuống tí … bị lỗi văng … bỏ chức năng bước kéo … minitab cửa trong vùng làm việc vẫn thiếu so với tab mở trong xref")
- Icon ô mẫu 18 px (nút 20), ô cao 88 — giữa bản 16 px (nhỏ quá) và 20 px (to quá).
- Bỏ ô Bước kéo khỏi panel cửa (▸ Nâng cao chỉ còn Vữa má cửa, chỉ hiện khi tường có trát); bước kéo chung vẫn ở panel tường.
- Đồng bộ chức năng: cửa tool thiếu **đổi tên mã trên đầu panel** (cửa xref có từ 09/12) → `SubtitleEditable` + `DoorQuickPatch.Code` → `DoorShapeEdit` (luật `XrefDoorEdits.Values`: Đồng bộ = mã của kiểu, Riêng = mã cửa; mã trùng kiểu khác → báo, không đổi).
- Lỗi văng: dump `%LocalAppData%\Temp\acminidump.dmp` 21:32 (khớp dòng log cuối) = truy cập bộ nhớ 0xC0000005 khi CHẠY ở địa chỉ heap (DEP), trong lúc WPF xử lý thông điệp cửa sổ (PresentationCore / WindowsBase / clr trên ngăn xếp), không thấy khung acdbmgd / acmgd → chưa chỉ ra được dòng code; nhật ký TP-Arch không có lỗi. Chờ người dùng cho biết thao tác ngay trước khi văng để tái hiện.
- F 1658–1659.

## Lượt 4 (ảnh ô mẫu "chọn vào đây để quét chọn model để thêm hoặc thay thế"; hỏi 1 câu → "bấm vào mặt đứng thì tool tự lấy cái cửa mặt bằng đưa vào mặt đứng luôn")
- Gốc: `TPA_OPENING_SAMPLE` (và lệnh mẫu cửa xref) có `UsePickSet` để giữ cửa đang sửa → `DoorSamplePicker.Pick` gọi `GetSelection` nhận NGAY vùng chọn sẵn (block cửa đang
  chọn, có grip) làm nét mẫu, không chờ quét. Sửa: `Pick` bỏ vùng chọn sẵn trước khi quét, Esc / quét hỏng thì chọn lại như cũ (lệnh tự chọn lại cửa khi xong). Có thể liên quan
  lỗi văng 21:32 (đọc chính block cửa làm mẫu rồi vẽ lại cửa đó) — chưa khẳng định. F 1660.
