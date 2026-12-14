# Thư viện cửa TP_Doors (15/12)

Trạng thái: **xong TL1 → TL4, chờ người dùng thử (F)** — còn lại: TL5 (bên dưới).

Nâng cấp thư viện cửa có sẵn (`door-library.md`, `door-views.md` — `DoorModel`, `DoorSample`, quét mẫu `DoorSamplePicker`), KHÔNG làm thư viện thứ hai.

## Lời người dùng

"nâng cấp thư viện cửa với giao diện tương đồng như mã cửa, với các chức năng chính như quét, pick chọn (giống cách lấy model cửa vào minitab cửa), với nguyên tắc sắp xếp gồm 4
phần chính của cửa là mặt bằng, mặt đứng, mặt cắt, và bộ cửa (do người dùng tự biên soạn bằng cách chọn và lưu lại từ model mặt bằng, mặt đứng, mặt cắt bằng cách quét/pick model
hoặc chọn từ 3 phần rời ở trên), yêu cầu có các đầy đủ thông số thiết lập, hình demo, giao diện bố cục trực quan, với các nhóm, danh sách trong nhóm, bộ thư viện này sẽ được lưu thành
thư mục block autocad tự động sắp xếp gọn gàng vào thư mục cửa TP_Doors do người dùng chọn đường dẫn (lưu trên foder google driver pc chẳng hạn, để dùng máy khác chỉ cần load
đường dẫn là nhận), sau đó chỉ cần người dùng nhấn vào cửa, click vào chỗ để quét chọn, thì bây giờ mặc định là chọn trong thư viện này để áp vào minitab cửa/bảng mã cửa, còn
pick/quét chọn là chức năng phụ chọn dưới thanh command"

## Các lựa chọn đã chốt (hỏi từng câu, 15/12)

1. **Thư mục** → "4 phần → nhóm": `TP_Doors\1 Mat bang\<Nhóm>\<Tên>.dwg`, `2 Mat dung\…`, `3 Mat cat\…`, `4 Bo cua\…`. Mỗi mẫu = MỘT file .dwg mở bằng AutoCAD thường
   được (hình nằm trong Model + block), kèm hình demo và thông số.
2. **Bộ cửa** → "Chép riêng vào bộ": một file .dwg chứa sẵn cả 3 mặt (chép từ mẫu rời / quét lúc ghép). Sửa mẫu rời sau đó không đổi bộ.
3. **Nhóm** → "Tự đặt, có sẵn 3 nhóm": lần đầu có Cửa đi / Cửa sổ / Ô trống trong mỗi phần; thêm / đổi tên / xóa nhóm tùy ý (nhóm = thư mục con). Mẫu mới tự vào nhóm hợp
   loại cửa, đổi được.
4. **Chọn mẫu** → "Ô chọn nhanh cạnh panel": bấm ô Mặt bằng / Mặt đứng / Mặt cắt trên mini panel cửa hoặc bảng Mã cửa → ô nhỏ cạnh panel: nhóm ▾ + lưới hình demo của đúng phần,
   bấm hình = áp luôn, nút mở Thư viện đầy đủ. Dòng lệnh đồng thời cho chọn trên bản vẽ — **quét và pick gộp MỘT chức năng** (người dùng: "tích hợp cả 2 quét/pick thành 1
   chức năng chung"): bấm một đối tượng hoặc kéo khung quét đều được, như chọn đối tượng AutoCAD.
5. **Đường dẫn** → "Mặc định trong Documents": không hỏi; tự tạo `Documents\TP_Doors` + 4 phần + 3 nhóm, chuyển các model cũ (`%AppData%\TPArch\DoorLibrary`) vào
   `4 Bo cua`. Đổi sang Google Drive bằng icon thư mục trên cửa sổ Thư viện; máy nhớ đường dẫn; máy khác chọn cùng thư mục là nhận.
6. **Áp Bộ cửa** → "Chỉ áp 3 mặt": bộ thay hình MB / MD / MC (+ vị trí trong tường) của mã cửa; R × C, bậu, loại của mã giữ nguyên, hình giãn theo cỡ cửa (như chọn mẫu hiện nay).
7. **Sau khi áp** → "Chép, không liên kết": mẫu chép vào bản vẽ; sửa thư viện sau không đổi bản vẽ. Muốn bản mới → chọn lại.
8. **Thêm mẫu** → trong cửa sổ Thư viện bằng quét / pick (phần MB / MD / MC: + → chọn trên bản vẽ, MB bấm thêm góc bản lề như hiện nay). Phần Bộ cửa: + → 3 ô, mỗi ô chọn từ
   mẫu rời có sẵn hoặc quét / pick (đúng lời người dùng "chọn và lưu lại … bằng cách quét/pick model hoặc chọn từ 3 phần rời"). Không có nút nhập file .dwg ngoài.
9. **Panel cũ** → "Nút Bộ cửa + giữ nút Lưu": ô "Mẫu thư viện" trên mini panel → nút **Bộ cửa** (mở ô chọn nhanh phần Bộ cửa, áp 3 mặt); nút **Lưu vào thư viện** giữ — lưu 3 mặt
   hiện tại của cửa thành một Bộ cửa mới (hỏi tên + nhóm).

## Hệ quả (AI tự quyết)

- **File .dwg** (`TP_Doors`): dữ liệu mẫu (JSON — `DoorLibraryRecord` — mẫu rời hoặc `DoorModel`) nằm trong NOD XRecord `TPA_DOORLIB` của chính file .dwg = nguồn chuẩn; Model chứa hình đã chuẩn hóa
  (MB / MD / MC xếp ngang + tên dưới mỗi hình) và block `TPA_LIB_<tên>_MB/MD/MC` để người dùng INSERT tay được. Tên file = tên mẫu (bỏ ký tự Windows cấm). Đọc thư mục nhanh nhờ
  bộ nhớ đệm `%AppData%\TPArch\door-library-cache.json` (đường dẫn + cỡ + giờ sửa → dữ liệu) — chỉ mở .dwg đổi / mới. File không có XRecord (vd. block hãng chép tay vào thư
  mục) → hiện mờ trong danh sách + dòng cảnh báo "chưa dùng được"; muốn dùng: INSERT vào bản vẽ rồi Thêm (quét). Tự chuẩn hóa nét trong file = TL5.
- Block tự vẽ kiểu cũ (model có `BlockName`, R4) → `TP_Doors\_Block\<tên>.dwg` (DoorBlocks vẫn tìm ở đây).
- Thông số hiện trong thư viện: MB / MD / MC — tên, nhóm, ghi chú, kích thước gốc (R × C × sâu đo khi quét), dải mép (giãn kiểu STRETCH), vị trí trong tường (MB), vật liệu hatch
  đã nhận, ngày sửa. Bộ cửa — thêm loại cửa, ký hiệu, R × C, bậu, khuôn / cánh dày / góc mở / tỷ lệ cánh (của `DoorModel` — dùng khi Thay cửa theo model). Hình demo = vẽ từ dữ
  liệu (cùng `DoorSamplePreview` của panel), không cần file ảnh.
- Cửa sổ **Thư viện cửa** (`TPA_DOORLIB`, nút tab giữ): bố cục như bảng Mã cửa — trên: 4 thẻ phần; trái: nhóm (thêm / đổi tên / xóa) + danh sách mẫu (hình nhỏ, tên, cỡ); phải:
  hình demo lớn (Bộ cửa: 3 hình), thông số sửa được, nút + (quét / pick), nhân bản, xóa, đổi nhóm; trên cùng đường dẫn + icon thư mục (đổi) + icon mở thư mục trong Explorer.
- Hai máy cùng sửa (Google Drive): mỗi mẫu một file → không giẫm nhau; đổi trên máy khác → mở lại thư viện / ô chọn nhanh là thấy (đọc lại theo giờ sửa file).
- "Từ cửa" trong cửa sổ Thư viện (bấm cửa trên bản vẽ → Bộ cửa mới, lấy cả thông số) và "Lưu vào thư viện" trên mini panel (cửa đang chọn → Bộ cửa) cùng đích nhưng hai
  lối vào: người dùng chốt giữ nút Lưu trên panel (câu 9); "Từ cửa" là chức năng cũ của thư viện, giữ cho người đang ở trong cửa sổ Thư viện (mục 34 — ghi lý do).
- Các chức năng cũ của thư viện (Thay cửa theo model, Cập nhật cửa trong bản vẽ, Tạo model từ nét vẽ, Gắn block) tiếp tục dùng Bộ cửa. Xuất / Nhập .json bỏ — chia sẻ = chép
  thư mục.

## Chặng

| Chặng | Nội dung | Kiểm |
| --- | --- | --- |
| TL1 | Core: luật thư mục (4 phần, nhóm mặc định, tên file an toàn / không trùng), `DoorLibraryRecord`, bộ nhớ đệm, chuyển thư viện cũ → `4 Bo cua` | xUnit |
| TL2 | Cad: ghi / đọc .dwg mẫu (XRecord + hình + block) bằng database phụ; `DoorLibraryStore` đọc / ghi thư mục (giữ API cũ cho mọi chỗ đang dùng) | AI thử AutoCAD 2021 |
| TL3 | Cửa sổ Thư viện mới (4 phần, nhóm, danh sách, chi tiết, quét / pick, ghép Bộ cửa, đổi đường dẫn) | AI thử AutoCAD 2021 + ảnh |
| TL4 | Ô chọn nhanh cạnh panel: mini panel cửa (3 ô + nút Bộ cửa + Lưu), bảng Mã cửa (3 ô); dòng lệnh chọn trên bản vẽ (bấm / quét gộp) | AI thử AutoCAD 2021; F |
| TL5 | (sau) Nhận file .dwg chép tay vào thư mục: mở file bằng database phụ, quét nét như chọn trên bản vẽ → ghi XRecord | — |

## Cài đặt (15/12)

- Core `TPArch.Core.Walls.DoorFolderLibrary` (+ `DoorLibrarySection`, `DoorLibraryRecord`, `DoorLibraryCache`, `DoorLibraryRecordStorage`) — 29 test.
- Walls `Services/DoorLibraryDwg` (ghi / đọc .dwg bằng database phụ, lưu bản 2013), `DoorLibraryStore` (thư mục, quét có bộ nhớ đệm, thêm / sửa / đổi tên /
  chuyển nhóm / chép / xóa, nhóm, chuyển thư viện cũ một lần — file cũ giữ nguyên), `DoorLibraryService` (cho panel), `DoorLibraryQuickPick` (ô chọn nhanh khi bấm ô mẫu).
- UI `TPArch.UI.QuickPanel.DoorLibraryPicker` + `DoorLibraryPickerModel` (ô chọn nhanh, dùng chung panel cửa tool / cửa đối tác / bảng Mã cửa), `Controls/FolderPicker`.
- Cad `DoorSamplePicker.Library` (hook): lời nhắc chọn nét chạy cùng lúc với ô chọn nhanh; bấm hình trong ô → gửi Ctrl+C (ký tự 0x03 qua SendStringToExecute) hủy lời nhắc → trả mẫu thư viện (AI thử
  AutoCAD 2021 15/12: Pick trả đúng mẫu, ô đóng).
