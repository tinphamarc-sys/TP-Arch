# Bộ dữ liệu chung của dự án (file tổng + xref) — spec

> Người dùng 03/12: "File làm việc tổng và các file xref sẽ luôn có 1 bộ dữ liệu chung … hệ quy chiếu, hệ thông tin chung … mở xref lên để chuẩn hóa thì có sẵn các thiết lập về cao
> độ cũng như trục cột … khi tôi mang file tổng và các file xref qua máy khác, chỉ cần mở lên là có đầy đủ các thiết lập thông tin dự án chung."
> Đã hỏi từng câu (grill-me) 03/12 — 6 câu dưới. Người dùng duyệt, yêu cầu làm cả 6 chặng (03/12) — ĐÃ CODE DS1–DS6, người dùng tự thử (F 1330–1338).

## Đã có (dùng lại, không làm mới)

- Mỗi bản vẽ giữ dữ liệu tool trong Named Objects Dictionary (`TPA_PROJECT`, `TPA_SETTINGS`, `TPA_*TYPES`, `TPA_VIEWTEMPLATES`…) — phong bì có loại + schema, migration sẵn.
- Hồ sơ dự án `.tpaproj` (spec `project-package.md`): xuất / nạp TAY mọi bản ghi `TPA_…` trừ `TPA_INDEX`, `TPA_CHANGELOG` — dùng lại danh sách khóa + cách ghi.
- Chuẩn hóa xref: mở tab chép MỘT CHIỀU `XrefNormalize.CopiedKeys` sang xref; Xong chép lại `ReturnedKeys` (bộ kiểu) + lưới (câu 8 của xref-normalize).
- Nút sáng có số + chú thích (Cập nhật xref, ✓ Cập nhật trần) — cùng kiểu cho icon Đồng bộ.

## Các lựa chọn đã chốt

| # | Câu hỏi | Người dùng chốt |
| --- | --- | --- |
| 1 | Dữ liệu chung nằm ở đâu? | **Trong mọi file DWG**, không file rời ("tránh quên copy hoặc người khác xóa mất file đó"). Mỗi file mang ĐỦ một bản bộ dữ liệu. |
| 2 | Đồng bộ lúc nào? | Hai loại. **(a) Thứ làm đổi hình trên bản vẽ** (vd. lưới trục đổi): tool KHÔNG tự áp — **icon Đồng bộ trên đầu palette** sáng; rê chuột → dòng nhỏ tên **file chính** của bộ + các dòng mô tả thay đổi; bấm → cập nhật; không bấm → vẫn sáng. **(b) Thiết lập chưa đụng bản vẽ**: tool ngầm tự giữ giống nhau — mở file gốc hay xref, palette hiện cùng thiết lập. |
| 3 | Mục nào thuộc (a), mục nào (b)? | (a) chờ bấm: **lưới trục; tầng + cao độ; kiểu tường / cửa / cột / dầm / sàn ĐANG có đối tượng dùng trong file**. (b) ngầm: thông tin dự án, kiểu mới / chưa dùng, kịch bản bản vẽ, mẫu triển khai, sổ mẫu cửa xref, **cả ⚙ Tiêu chuẩn** (layer, màu, nét, hatch, dim, vật liệu, đặt tên — nét đã vẽ giữ nguyên tới lần vẽ lại kế). |
| 4 | File biết mình thuộc bộ nào? | **Gán tay từ tab đang mở**: file chưa có bộ → icon sáng; bấm → danh sách các file ĐANG MỞ đã có bộ (bộ giống nhau gộp một dòng, ghi tên file chính); chọn dòng → file nhận bộ đó và từ đó tự giữ. Muốn đổi bộ: mở file có bộ khác lên cạnh rồi chọn lại như vậy. |
| 5 | File B biết file A (cùng bộ) vừa đổi bằng cách nào? | So với: (1) **tab đang mở** cùng bộ; (2) **xref đang gắn** trong file (AutoCAD đã nạp sẵn); (3) **file đã lấy bộ lần trước** — nhớ đường dẫn TƯƠNG ĐỐI, lúc mở chỉ ĐỌC file đó trên ổ đĩa (không mở tab, không ghi). Mở riêng xref ở máy khác vẫn biết; copy cả thư mục dự án vẫn đúng. |
| 6 | Hai file cùng sửa một thứ trước khi đồng bộ? | **Bên sửa sau cùng thắng**, không hỏi. NHƯNG (người dùng nhấn mạnh): đồng bộ chỉ là đồng bộ THÔNG TIN — **nghiêm cấm tool tự sửa bản vẽ**; tool chỉ thông báo + đề xuất, người dùng bấm đồng ý mới sửa; không chặn, không tự hoàn tác thao tác của người dùng (AGENTS.md mục 29). |

## Người dùng chốt lại sau lần thử đầu (03/12, lượt 3 — THAY câu 2a, 2b, 4, 6 ở trên chỗ khác nhau)

> "tool không được can thiệp vào thao tác vẽ của người dùng … tôi mở file xref lên, tôi chuẩn hóa / vẽ hoặc quét lưới trục thì tool sẽ ghi nhận vào tool, tôi bấm Ctrl+S file này,
> thông tin chung mới sẽ được lưu lại, sau đó tôi qua bên file gốc / hoặc file cad khác sẽ báo có cập nhật thông tin vào tool => bấm cập nhật thì ghi thông tin vào tool, tuyệt đối
> không được vẽ lại bất cứ thứ gì, hoặc ngăn cản, undo thao tác của người dùng, thông tin chung là chỉ lưu thông số."

- **Đồng bộ = CHỈ GHI THÔNG SỐ.** Bấm cập nhật (icon Đồng bộ) → ghi thông tin vào dữ liệu tool của file; KHÔNG vẽ lại gì (không ⟳, không áp kiểu, không đổi tên block khi mã dự án
  đổi — block mang mã cũ vẫn được nhận ra). Bản vẽ theo thông số mới khi người dùng TỰ bấm ⟳.
- **Mọi cập nhật đều báo rồi chờ bấm** (bỏ đồng bộ ngầm câu 2b): icon sáng, rê chuột thấy dòng thay đổi, bấm mới ghi. Tool không tự gửi lệnh nào.
- **Không chép đè**: mục CHƯA THIẾT LẬP (lưới mặc định 3 × 3, chưa có tầng, thông tin trống) không phải mục của bộ — không bao giờ đè lên mục thật của file khác. Nhận bộ / chuẩn
  hóa xref chỉ điền mục file chưa có; mục hai bên khác nhau → bên cũ hơn được báo. Kiểu gộp theo mã (nhận kiểu mới / kiểu đổi, không xóa kiểu chỉ file này có). Chuẩn hóa xref
  không còn chép một chiều toàn bộ TPA_PROJECT / ⚙ / kiểu từ file tổng sang xref (mở tab, Cập nhật xref), Xong không còn chép kiểu / lưới thẳng vào file tổng — đi qua icon.
- **Hai chiều, sửa sau cùng thắng**: giờ sửa từng mục ghi CÙNG lệnh làm đổi (một bước UNDO); giờ sửa trong phiên theo dõi trong bộ nhớ — không dùng "bản vẽ đang có sửa" (lỗi:
  file đang xem luôn thắng nên không nhận được cập nhật từ file kia).
- **Lưới đã vẽ mà thông tin lưới trống** (file bị lưới chưa thiết lập của file khác chép đè trước bản sửa này — KIMTON_T3_MB): icon báo "Lưới trục: nhận lưới đã vẽ trong bản vẽ (n
  trục)", bấm → thông tin lưới = lưới đang vẽ (không vẽ lại).

## BẮT BUỘC: file CAD vẫn là file CAD bình thường (người dùng 03/12, lưu ý trước khi làm)

> "Toàn bộ file cad khi có thêm thông tin không được gây lỗi trong mọi trường hợp, với mọi máy tính, với người không có tool, file cad này hoàn toàn là một file cad bình thường."

- **Chỉ dùng thứ AutoCAD có sẵn**: bộ dữ liệu là XRecord chữ trong Named Objects Dictionary (như `TPA_PROJECT` hiện nay — ADR-0011). KHÔNG custom object / proxy, KHÔNG reactor
  lưu trong file, KHÔNG gắn thêm xref / file ngoài, KHÔNG thêm gì vào đối tượng vẽ. Người không có tool: không có thông báo "proxy", không thấy gì khác.
- **Mọi thao tác AutoCAD thường vẫn chạy**: mở / lưu / Save As bản cũ (2013, 2018), AUDIT, RECOVER, PURGE, WBLOCK, eTransmit, XATTACH / XREF / BIND, DWG TrueView, máy không cài tool,
  AutoCAD khác phiên bản (2021–2025). Dung lượng thêm nhỏ (chỉ chữ JSON — không chép thư viện / file ảnh vào bản vẽ).
- **Tool không bao giờ làm hỏng hay làm treo vì dữ liệu này**: dữ liệu hỏng / thiếu / của bản tool MỚI hơn / bị đối tác xóa một phần → bỏ qua mục đó + ghi log, file vẫn mở và làm việc
  bình thường như chưa có bộ. Đọc file khác trên ổ đĩa (câu 5): không thấy, đang bị khóa, Google Drive chưa tải về, ổ mạng chậm → bỏ qua lặng lẽ, có giới hạn thời gian, KHÔNG chặn AutoCAD.
- **Không ghi file người dùng không mở**: chỉ ĐỌC file khác; chỉ ghi file đang mở và chỉ khi lệnh chạy (một bước UNDO). Không đổi định dạng / phiên bản lưu của file.
- **Kiểm trước khi giao** (mỗi chặng): test Core với dữ liệu hỏng / thiếu / bản mới hơn; mở bản chép file thử bằng `accoreconsole` KHÔNG nạp tool → AUDIT không lỗi, lưu lại được,
  Save As 2013 rồi mở lại vẫn đủ dữ liệu; xóa tay bản ghi `TPA_SHARE` → tool coi như file chưa có bộ.

## Thiết kế (AI đề xuất theo các câu trên)

**Dữ liệu** (Core, thuần + test): bản ghi mới `TPA_SHARE` trong mỗi file:
- mã bộ (GUID tạo khi file đầu tiên lập bộ), tên + đường dẫn tương đối của **file chính** (file đầu tiên lập bộ, đổi được bằng cách lập bộ lại);
- từng **mục** (tầng, lưới, ⚙, từng kiểu, thông tin dự án, kịch bản, mẫu triển khai, sổ mẫu cửa): dấu nội dung + giờ sửa UTC + máy sửa; mục = khóa NOD hiện có, kiểu tách từng kiểu theo mã;
- danh sách file đã lấy bộ (đường dẫn tương đối) — câu 5 (3).
- Bản ghi riêng từng file (không vào bộ): `TPA_INDEX`, `TPA_CHANGELOG`, `TPA_XREF_NORMALIZE` (tầng / sửa cửa chờ của từng xref), `TPA_SHARE` chính nó.

**So bộ** (Core `ProjectShareRules`): hai bản cùng mã bộ → mỗi mục: giống dấu → bỏ; khác → bản giờ sửa sau thắng (câu 6). Mục thắng thuộc loại (b) → ghi ngầm vào file đang mở (ghi dữ liệu, KHÔNG vẽ lại gì).
Thuộc loại (a) → dòng chờ trên icon. Mô tả từng dòng bằng chữ ngắn: "Lưới: thêm trục 5", "Tầng 3: cos 7200 → 7500", "T200: dày 200 → 220 (12 tường)".

**Icon Đồng bộ** (đầu palette, cạnh tầng đang vẽ — `ITpaHost.AddPaletteHeaderItem`, AGENTS.md mục 14):
- tối: file đã có bộ, không có gì chờ; sáng: file chưa có bộ, hoặc có dòng (a) chờ;
- rê chuột: tên file chính + các dòng chờ (hoặc "Chưa có bộ dữ liệu dự án");
- bấm khi chưa có bộ → danh sách tab đang mở có bộ (+ dòng "Lập bộ mới từ file này"); bấm khi có dòng chờ → áp: ghi dữ liệu + vẽ lại ĐÚNG phần đổi (lưới, cos, tường / cửa của kiểu đổi) — MỘT lệnh, MỘT bước UNDO.

**Khi nào xét**: mở / kích hoạt bản vẽ, sau lệnh Lưu thiết lập, sau Xong chuẩn hóa xref, sau tải lại xref — đọc nhẹ (dấu từng mục), không đọc trong sự kiện từng đối tượng (mục 33).

**Chuẩn hóa xref**: mở tab = xref nhận bộ của file tổng (nếu chưa có) → có sẵn tầng, lưới, kiểu; Xong không còn chép riêng — đi qua bộ chung.

## Ghi chú khi code (03/12)

- Core `Project/ProjectShare.cs`: `ProjectShare` (`TPA_SHARE`), `ProjectShareRules` (tách mục, dấu, so bộ `Plan`, ghép `Merge`, đóng dấu `Stamp`, lập / nhận bộ `Create` / `Join`, mô tả dòng thay đổi,
  đường dẫn tương đối) — test `ProjectShareTests`. Giờ của thay đổi chưa đóng dấu: bản vẽ đang xem có sửa chưa lưu → bây giờ; còn lại → giờ lưu file.
- Project `Services/ProjectShareStore` (đọc tab / xref đang gắn / file trên ổ đĩa — chỉ đọc, file đám mây chưa tải về bỏ qua, nhớ theo giờ sửa file; ghi trong lệnh), `ProjectShareWatcher`
  (đổi bản vẽ, sau lệnh TPA_ / lưu / xref → so lúc rảnh), `ShareUiState`, icon `Views/ShareChip`; lệnh `TPA_SHARE_ASSIGN`, `TPA_SHARE_APPLY` (`TPA_SHARE_SYNC` ngầm đã bỏ ở lượt 3).
- ~~Vẽ lại sau khi bấm~~ — BỎ ở lượt 3 (người dùng 03/12: đồng bộ chỉ ghi thông số, không vẽ lại).
- Chuẩn hóa xref (DS6): mở tab → file tổng chưa có bộ thì lập, xref chưa có bộ thì nhận bộ của file tổng (`ProjectShareStore.JoinXref`); chép một chiều cũ vẫn giữ.
- Chưa kiểm (người dùng tự thử): toàn bộ phần AutoCAD; accoreconsole AUDIT / Save As 2013 của mục BẮT BUỘC chưa chạy (bản ghi là XRecord chữ như `TPA_PROJECT`).

## Ghi chú khi sửa (03/12, lượt 3)

- Gốc lỗi KIMTON_T3 (đọc bản chép bằng accoreconsole): KIMTON_T3_MB có lưới tool 9 trục đã vẽ (A–D, 1'–4) nhưng thông tin lưới = lưới mặc định 1–4 × A–C của file tổng (file tổng
  chưa dựng lưới, chưa lưu dữ liệu tool) — do mở tab chuẩn hóa chép một chiều TPA_PROJECT của file tổng sang xref. ⟳ lúc đó sẽ vẽ lại lưới về 7 trục mặc định.
- Core: `Part` bỏ mục mặc định; `Clock` / `WithSections` (giờ theo dõi), `Touch` (giờ ghi cùng lệnh — `EnvelopeStore.WriteNamed`), `JoinTakes` (chỉ mục chưa có + kiểu),
  `Merge` gộp kiểu theo mã. Module: `ProjectShareStore.ReadTracked` / `DrawnGrid`, `ProjectService.WriteData`; bỏ `TPA_SHARE_SYNC`, `TPA_WALL_TYPES_SYNC`.

## Chặng

| Chặng | Việc | Thử |
| --- | --- | --- |
| DS1 | Core: `TPA_SHARE`, dấu mục, so bộ, mô tả dòng thay đổi + test | `dotnet test` |
| DS2 | Icon Đồng bộ + gán bộ từ tab đang mở + lập bộ mới | Mở A có bộ, B chưa có → B sáng, chọn → B có tầng / lưới / ⚙ của A |
| DS3 | Đồng bộ ngầm loại (b) giữa tab đang mở + xref đang gắn | Đổi màu layer ⚙ ở A → B hiện cùng thiết lập, bản vẽ B không đổi |
| DS4 | Loại (a): dòng chờ + áp một lệnh, vẽ lại đúng phần đổi | Đổi cos tầng ở A → B sáng, chú thích đúng; bấm → B cập nhật, Ctrl+Z một lần về như cũ |
| DS5 | Đọc file đã lấy bộ trên ổ đĩa (đường dẫn tương đối) | Mở riêng xref ở máy khác (copy cả thư mục) → biết file tổng đã đổi |
| DS6 | Chuẩn hóa xref dùng bộ chung (thay chép một chiều) | Mở tab chuẩn hóa → có sẵn tầng, lưới |

## Ghi chú 15/12 (kiểu C lượt 2)

- Icon Đồng bộ (Bộ dữ liệu dự án) chuyển từ đầu palette xuống **thanh icon dọc**, ngay dưới Đối tác (người dùng 15/12); nút Ghi xref (Cập nhật xref) ngay dưới nó, sáng cam khi có cửa chờ ghi. Cách bấm / sáng giữ nguyên.
