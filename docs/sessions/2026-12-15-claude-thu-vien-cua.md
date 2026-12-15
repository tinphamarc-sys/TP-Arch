# 2026-12-15 — Claude — Thư viện cửa TP_Doors

**Nhánh:** `claude/thu-vien-cua` (nền main 11c7598 — đã có PR #110, #111)

## Người dùng yêu cầu

"nâng cấp thư viện cửa với giao diện tương đồng như mã cửa, với các chức năng chính như quét, pick chọn (giống cách lấy model cửa vào minitab cửa), với nguyên tắc sắp xếp gồm 4
phần chính của cửa là mặt bằng, mặt đứng, mặt cắt, và bộ cửa (do người dùng tự biên soạn bằng cách chọn và lưu lại từ model mặt bằng, mặt đứng, mặt cắt bằng cách quét/pick model
hoặc chọn từ 3 phần rời ở trên), yêu cầu có các đầy đủ thông số thiết lập, hình demo, giao diện bố cục trực quan, với các nhóm, danh sách trong nhóm, bộ thư viện này sẽ được lưu thành
thư mục block autocad tự động sắp xếp gọn gàng vào thư mục cửa TP_Doors do người dùng chọn đường dẫn (…), sau đó chỉ cần người dùng nhấn vào cửa, click vào chỗ để quét chọn, thì
bây giờ mặc định là chọn trong thư viện này để áp vào minitab cửa/bảng mã cửa, còn pick/quét chọn là chức năng phụ chọn dưới thanh command"

## Người dùng đã chốt (hỏi 9 câu — ghi ở spec `docs/specs/walls/door-folder-library.md`)

1. Thư mục 4 phần → nhóm → file .dwg. 2. Bộ cửa chép riêng cả 3 mặt. 3. Nhóm tự đặt, có sẵn Cửa đi / Cửa sổ / Ô trống. 4. Bấm ô mẫu → ô chọn nhanh cạnh panel, dòng lệnh
bấm / quét gộp một chức năng chạy cùng lúc. 5. Mặc định `Documents\TP_Doors`, chuyển thư viện cũ, đổi bằng icon thư mục, máy nhớ. 6. Áp Bộ cửa = chỉ 3 mặt (+ vị trí trong
tường). 7. Chép, không liên kết. 8. Thêm mẫu trong Thư viện bằng quét / pick; Bộ cửa ghép từ mẫu rời hoặc quét. 9. Panel: nút Bộ cửa + giữ Lưu (hỏi tên + nhóm).

## Đã làm

- Core `Walls/DoorFolderLibrary.cs`: `DoorLibrarySection`, `DoorFolderLibrary` (tên an toàn, không trùng, nhóm mặc định, đường dẫn, chuyển thư viện cũ), `DoorLibraryRecord`
  (mẫu rời / Bộ cửa), `DoorLibraryCache`, `DoorLibraryRecordStorage`; test `DoorFolderLibraryTests` (29).
- Abstractions: `DoorLibraryEntry` thêm phần / nhóm / đường dẫn / 3 hình / NoPreview; `IDoorLibraryService` thêm Items / Groups / StyleOf / DefaultGroup / Save(tên, nhóm…);
  `TpaCommandNames.DoorLibrary`.
- Walls: `Services/DoorLibraryDwg` (mới), `DoorLibraryStore` (viết lại, giữ API cũ), `DoorLibraryService`, `DoorLibraryQuickPick` (mới); `ViewModels/DoorLibraryViewModel`
  (viết lại) + `DoorLibraryRow` (mới); `Views/DoorLibraryWindow` (viết lại); `WallCommands.DoorLibrary` (thêm mẫu rời, quét một mặt của Bộ cửa); `DoorTypeRowViewModel`
  `SetSample` / `ApplySet` + bảng Mã cửa bấm ô mẫu / nút Bộ cửa; `DoorQuickPanelHost`.
- Cad: `DoorSamplePicker.Library` hook + `Pick(…, useLibrary)`.
- UI: `QuickPanel/DoorLibraryPicker` + `DoorLibraryPickerModel` (mới; `Open(…, anchor)` đặt cạnh ô bấm trong bảng), `Controls/FolderPicker` (mới), `DoorPanel` (nút Bộ cửa),
  `QuickPanelWindow.VisibleBounds` / `VisibleOwner`, icon `Tpa.Icon.Folder`.
- Project: panel cửa đối tác dùng cùng thư viện / nút.
- Tài liệu: spec door-folder-library (mới), pointer trong door-library, glossary, CLAUDE.md module Walls, plan, CHANGELOG, HANDOFF, F 1738–1750.

## Kiểm tra

- Test Core: 2295 xanh. Build 2021 + 2025 OK.
- AI thử AutoCAD 2021 riêng (DLL thử ZzDoor `Test4.cs`, thư mục thử trong scratchpad, thư viện cũ = bản chép): tạo 4 phần + 3 nhóm, chuyển 2 model cũ + 6 block (file cũ giữ);
  quét 161 ms lần đầu, 2–6 ms nhờ bộ nhớ đệm (cả khi đọc lại từ file đệm); ghi 4 mẫu rời → đọc lại khớp từng hình; trùng tên → "(2)"; ghép Bộ cửa qua VM từ 3 mẫu rời → Lưu;
  thêm / đổi tên / xóa nhóm, chuyển / chép / đổi tên / xóa mẫu; bảng Mã cửa áp Bộ cửa + mẫu mặt đứng → Lưu → kiểu D1 đủ 3 mặt (cỡ theo mã), cửa trên tường vẽ theo mẫu;
  hook ô chọn nhanh chọn mẫu lúc lời nhắc chọn nét đang chờ → Ctrl+C hủy lời nhắc, Pick trả mẫu thư viện, ô đóng. Chèn file mẫu vào bản vẽ in ra đúng hình. Ảnh cửa sổ Thư viện
  (Bộ cửa / Mặt đứng / Mặt bằng), ô chọn nhanh (Mặt đứng / Bộ cửa / Lưu), bảng Mã cửa.
- Thấy khi thử + sửa: icon cửa thay hình demo không có nét (style icon lấy màu từ nút cha), ô chọn mẫu rời của Bộ cửa trống không chữ → "Từ mẫu rời…".
- Soát code (agent cad-api-reviewer + ui-reviewer) → đã sửa: quét thư mục khi file vừa bị xóa (Drive) không văng lỗi; ô chọn nhanh lỗi vẫn cho chọn trên
  bản vẽ; bấm hai lần chỉ hủy lời nhắc một lần; đồng bộ sau lệnh không quét lại thư mục (`Load` dùng kết quả quét đã có — mục 33); cờ chuyển thư viện cũ chỉ bật khi chuyển đủ;
  `Save` lỗi từng file → cảnh báo, file khác vẫn ghi; lỗi AutoCAD khi đọc / ghi .dwg → IOException (ViewModel không biết AutoCAD); nút panel bắt mọi lỗi. Giao diện: nút Thêm
  thành nút phụ (một nút chính), EmptyState cho danh sách trống + chưa chọn mẫu, ô Tên có FieldError, ô hình của ô chọn nhanh nền xem trước (chế độ sáng), màu chữ / icon
  trên nền xem trước `Tpa.Preview.Dim`, bo góc theo token, tooltip ngắn, đóng bảng tự lưu (bỏ MessageBox), ô chọn nhanh chế độ Lưu trả phím cho bản vẽ khi đóng, ô mẫu bảng
  Mã cửa thành nút (Tab + Space). Chạy lại thử AutoCAD 2021 sau sửa: đạt. Chưa làm (ghi lại): ô hình mini panel cửa trên nền nút (có từ trước — chế độ sáng hơi nhạt);
  lần quét đầu chưa có thanh tiến trình / đo `RedrawTimer`.
- Người dùng thử: chưa — F 1738–1750 (chuột thật: ô chọn nhanh không lấy focus, Ctrl+C hủy đúng lời nhắc, Google Drive).

## Còn dở / việc tiếp theo

- TL5: nhận file .dwg chép tay vào thư mục (hiện chỉ hiện mờ + cảnh báo).
- Người dùng thử F 1738–1750 (và F 1706–1737 của PR #110, #111).
