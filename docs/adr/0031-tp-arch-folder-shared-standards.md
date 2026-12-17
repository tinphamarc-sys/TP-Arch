# ADR-0031: Thư mục TP Arch + bộ tiêu chuẩn chung (thay cài đặt riêng từng bản vẽ)

Trạng thái: Chấp nhận (2026-12-16, người dùng chốt 9 câu trong chat — spec `docs/specs/settings/tp-arch-folder.md`). Thay một phần ADR-0005 (cài đặt lưu trong NOD bản vẽ).

**Sửa 2026-12-17** (người dùng chốt, spec mục "Sửa 17/12"): bản vẽ CHỈ theo bộ chung khi người dùng bấm **Áp chuẩn** (`TPA_SETTINGS_APPLY`, áp bộ ĐÃ LƯU) — thay mục 4 bên
dưới: bỏ `TPA_SETTINGS_SYNC` + bộ theo dõi sau lệnh; Lưu / Nạp (gộp vào nút **Bộ chuẩn**) chỉ ghi file, không đụng bản vẽ. Lý do: tool không tự ý đổi bản vẽ (mục 29 / 34),
nhanh hơn (mục 33), Ctrl+Z gọn; người dùng thường chỉ dùng một bộ, đổi bộ hiếm. Dấu `TPA_STANDARDS_STAMP` giữ để Áp chuẩn biết có cần vẽ lại đối tượng không.

## Bối cảnh

Người dùng (16/12): "đổi tên nút bánh răng thành Thiết lập … nơi hiệu chỉnh đường dẫn chứa folder tổng thể tool TP Arch … lưu folder này trên Google Drive hoặc copy cả folder
qua máy khác có tool, vào thiết lập dẫn vào folder là tool nhận dữ liệu, thư viện bên trong … bấm icon lưu thì thông tin tab tiêu chuẩn lưu vào thư mục, thêm nút load để load các
bộ tiêu chuẩn khác". Trước đó dữ liệu người dùng nằm rải rác: `%AppData%\TPArch\…` (thiết lập, lưới, cao độ, template, ký hiệu, nội thất, hatch, triển khai) + thư viện cửa ở
thư mục riêng (`Documents\TP_Doors`); tiêu chuẩn lưu riêng TRONG từng bản vẽ (NOD `TPA_SETTINGS`). Câu 4 người dùng chốt: "thông tin của bảng trong tool chỉ nhận đúng 1
đường dẫn được chọn làm thiết lập chung, mở ở bất cứ dự án nào thì tool cũng là độc lập, không lưu riêng từng dự án nữa".

## Quyết định

1. **Một thư mục TP Arch** (Core `TpaFolder`, cây `TpaFolderLayout`): `Thư viện\(Cửa, Ký hiệu, Nội thất, Hatch)`, `Tiêu chuẩn\`, `Mẫu\(Lưới trục, Cao độ, Dự án\Sao lưu,
   Triển khai)`, `Thiết lập\` (state / ui / commands / shortcuts / recent-folder) + dấu nhận `tparch.json`. Tên có dấu; thư mục con tìm theo tên chuẩn hóa Unicode. Trên máy chỉ
   còn `%AppData%\TPArch\root.txt` (đường dẫn) + bộ nhớ đệm riêng máy. Mọi kho đọc đường dẫn qua `TpaFolder` — không tự ghép `%AppData%`.
2. **Lần đầu** tự tạo `Documents\TP Arch` + chép dữ liệu cũ (không ghi đè, không xóa nguồn). Đổi thư mục ở tab Thiết lập: có dữ liệu → dùng luôn; chưa → hỏi chép dữ liệu hiện tại.
   Thư mục không mở được → tool vẫn chạy với tiêu chuẩn gốc, báo đỏ, không tự tạo chỗ khác.
3. **Bộ tiêu chuẩn chung**: `Tiêu chuẩn\<tên>.json` (phong bì + schemaVersion như `TPA_SETTINGS`, Core `StandardsSets` / `StandardsLibrary`), bộ đang dùng ghi trong
   `tparch.json`. `ISettingsService.GetCurrent` trả bộ chung (bộ nhớ đệm, kiểm ngày sửa file tối đa 2 giây / lần, lỗi tạm thời giữ bộ cũ); KHÔNG đọc `TPA_SETTINGS` trong bản
   vẽ nữa (câu 5: bỏ qua, không báo). Lưu (`TPA_SETTINGS_SAVE`) ghi đè bộ đang dùng; Nạp (`TPA_SETTINGS_LOAD`) đổi bộ; danh sách bộ: lưu thành bộ mới, đổi tên, xóa vào Thùng rác.
4. **Bản vẽ theo bộ chung**: bản vẽ đang mở áp ngay khi Lưu / Nạp (layer, chữ dim, ⟳ khi đổi thật). Bản vẽ khác: dấu `TPA_STANDARDS_STAMP` trong NOD; lệnh TP-Arch đã sửa bản vẽ
   xong mà dấu khác → `TPA_SETTINGS_SYNC` theo sau (`EditSync.SendFollowUp`, Ctrl+Z lùi chung). Mở / xem / mở palette không ghi gì (dùng `EditSync.LastCommandChanged`).
5. **Nạp template / hồ sơ dự án** có nhóm ⚙ Tiêu chuẩn → ghi đè bộ đang dùng (`ISettingsService.SaveShared`; bản sao lưu "Trước lần nạp" giữ bộ cũ), không ghi NOD.
6. **Tab bánh răng** tên "Thiết lập": khối Thư mục TP Arch + khối Phiên bản (nội dung Trợ giúp cũ). Thư viện cửa bỏ ô chọn thư mục riêng.

## Hệ quả

- Copy / đồng bộ một thư mục là mang theo cả thư viện, mẫu, tiêu chuẩn, phím tắt, lựa chọn lần trước sang máy khác.
- Ctrl+Z sau Lưu / Nạp chỉ lùi phần áp lên bản vẽ; file bộ chung giữ — lệnh TP-Arch kế tiếp áp lại (ghi rõ trong spec / mục F).
- Gói dự án / bộ dữ liệu chung (project-share) vẫn mang bản ghi `TPA_SETTINGS` (đối tác, bản tool cũ đọc được) — tool không đọc; phần "⚙ Tiêu chuẩn" của bộ dữ liệu chung giữa
  các file nay thừa (mọi file đã cùng bộ) — dọn ở lượt sau.
- Giao diện sáng / tối và chỗ đặt palette theo thư mục mới từ lần mở AutoCAD sau; gõ tắt ghi lại vào acad.pgp lúc mở AutoCAD.
- Core có test: `TpaFolderTests`, `TpaFolderLayoutTests`, `StandardsSetsTests`, `StandardsLibraryTests`.
