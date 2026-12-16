# Triển khai chuẩn đúng: sai số 4 mm, mã nét cố định, thêm bớt tự do — spec

Trạng thái: **người dùng chốt 16/12; DP1–DP4 (trừ "dời giữ độ lệch") đã code 16/12, nhánh `claude/mat-cat-chuan`** (hỏi từng câu, mục "Các lựa chọn đã chốt"). Áp cho MỌI hình triển khai (mặt bằng phòng, mặt cắt, mặt đứng, trích đoạn) và bước
chuẩn hóa tường / cửa. Kế thừa `room-deploy.md`, `normalize.md`, `xref-normalize.md` (chỗ khác ghi "thay").

## Lời người dùng (16/12, thử hành lang + WC P3 trong bản chép T3)

"Tôi cần fix tool xử lí triệt để vấn đề tạo các mặt cắt … vị trí nhận cửa không đúng, nét thấy trên mặt cắt sinh ra dư thừa, các mặt bằng cad thực tế sẽ bị sai lệch do người
dùng bắt điểm không chính xác … sai số có thể dưới 3-4mm thì coi như nét trùng … nâng cấp việc tool tự cân chỉnh lại sai số dưới 3-4mm ngay từ lúc chuẩn hóa luôn … tường
thực tế sẽ không có bị số lẻ như tường dày 98, 99, 97, nó phải là 100 … cửa file gốc có thể bị lệch dưới 3-4mm thì tự cân đối lại về chẵn, khớp với tường … về phần ảnh hưởng
tới vấn đề khối lượng bóc tách tạm thời bỏ qua, hãy ưu tiên triển khai chuẩn đúng trước". Về sửa tay: "tool cứ vẽ đúng phần của mình trước, khi người dùng thêm vẽ thêm nét vào
mặt cắt thì tool tự động ghi nhớ vào … người dùng có quyền thao tác tự do với các đối tượng đó, tool không được cản trở thao tác … khi người dùng gộp dim thủ công, ý là không
muốn dim đối tượng đó nữa, thì tool cũng ngầm nhớ không cần dim lại khi bấm cập nhật". "Tool là để sử dụng cho nhiều dự án, chứ không phải để sửa mỗi bản chép T3."

## Đo trên bản chép T3 (16/12, trước khi sửa)

- Bộ dựng mặt cắt coi nét trùng khi lệch ≤ 0,5 mm (`SectionCutter.Tol`, `RemoveDuplicateLines`), dim gộp mốc ≤ 1 mm (`RoomDeployRules.Distinct`). 42 dim < 10 mm trong file.
- Xref MB tầng 3 (đã chuẩn hóa): tường dày 4,2 · 15 · 19,1 (mẩu rác ở mặt tiền xiên 3,887°) · 91 · 100,1 · 174 · 176,2 · 187,5 · 306,1; mẫu cửa sâu 200,28 / 99,51 / 200,90
  trên tường 200 / 100; vị trí cửa trên tường 4100,018 · 2299,79.
- **Gốc lớn nhất của "nét dư thừa", "dim 1230525"**: khóa đối tượng của hình triển khai theo THỨ TỰ (`D/L/0`, `D/D/2`…). Đối tượng bị coi là sửa tay → giữ, và CHẶN đối tượng
  mới cùng số thứ tự (`Put` → `kept.ContainsKey`) dù là thứ khác hẳn. Mặt cắt D (2175) của bộ WC P3: dim cũ 1524 + 250 giữ, dim mới 543 bị chặn, nét thấy cũ (lệch 62,9) +
  nét thấy mới (lệch 293) cùng hiện; 19 đối tượng "sửa tay" trong bộ; ngoài ra có bản trùng không thuộc sổ bộ (cùng khóa `plan/D/1` × 5).
- Ký hiệu cửa trên hình cũng khóa theo thứ tự (`/DB/<n>`) → cửa cũ giữ, cửa đúng chỗ bị chặn = "vị trí nhận cửa không đúng" (giả thuyết, kiểm khi thử lại).

## Các lựa chọn đã chốt (16/12)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| P1 | Sai số coi là trùng / tự cân chỉnh | **4 mm** — dùng chung cho mặt cắt, dim, chuẩn hóa tường / cửa (`TPArch.Core.Geometry.Tolerance.Draft`). Dưới khe LED 5, tấm trần 9 nên không nuốt chi tiết thật |
| P2 | Tường dày lẻ làm tròn về đâu | **Số tròn**: bội 10 nếu lệch ≤ 3 mm (98 → 100, 197 → 200), không thì bội 5 (174 / 176,2 → 175, 196 → 195) — cài đặt `LineSnap.Round`. Mọi bề dày đều cách bội 5 không quá 2,5 mm nên tường DẢI luôn về số tròn; tường VÙNG TỰ DO (hình chữ T, khấc — số dày chỉ là trung bình, hình theo đường bao) không đổi |
| P3 | Đổi bề dày thì giữ mặt nào | **Mặt thẳng hàng** với tường bên cạnh / mặt phòng; không có → giữ tim |
| P4 | File ĐÃ chuẩn hóa | **Chuẩn hóa lại** (mở xref, bấm lại bước Tường / Cửa) = cân chỉnh tại chỗ, giữ mã / kiểu / mẫu cửa. Hình triển khai dùng sai số mới ngay khi vẽ lại |
| P5 | Nét tool vẽ người dùng sửa / xóa; nét người dùng vẽ thêm (người dùng đề xuất, AI ghép) | **A.** Tool vẽ đúng phần của mình: mỗi đối tượng có **mã cố định theo nội dung** (vai trò + nguồn + hình học trong hình), không theo thứ tự; tự dọn bản trùng mỗi lần vẽ lại. **B.** Người dùng vẽ thêm trong hình → tool ghi nhớ là nét tự do, không bao giờ đụng; **không tự dim** vào nét đó (người dùng chọn "Không tự dim"). **C.** Gộp dim thủ công (kéo grip nối hai đoạn / xóa một đoạn) = không muốn dim mốc đó → ngầm nhớ, cập nhật không dim lại. **D.** Nét tool vẽ: xóa → nhớ, không vẽ lại (tới khi nguồn đổi); dời → giữ; nguồn đổi / mất → bỏ nét sửa tay cũ, vẽ theo mô hình, báo "bỏ N nét sửa tay cũ" (Ctrl+Z lấy lại). "Vẽ lại cả nét sửa tay" trả lại mọi thứ đã nhớ bỏ |

## Thiết kế

### 1. Mã cố định (P5-A, D) — `TPArch.Module.Project/Services/RoomDeployRenderer` + Core `DeployItemKeys`

- Khóa = `<hình>/<loại>/<mã>`; `<mã>` = băm ngắn (hex) của vai trò + nguồn + hình học TRONG HÌNH (toạ độ trước khi cộng gốc hình, làm tròn 1 mm) — dời cả hình không đổi
  khóa; hai đối tượng y hệt → hậu tố `-2`, `-3` theo thứ tự xuất hiện. Loại giữ nguyên chữ (`L`, `D`, `P`, `H`, `DB`, `T`, `C`, `S`, `LD`) để mọi chỗ đọc tiền tố còn đúng.
  Khóa cố định sẵn (`/B`, `/F`, `/G/…`, `/N/…`, `/S/elev`) giữ.
- Vẽ lại: đối tượng sửa tay (vân tay khác) chỉ chặn đối tượng mới CÙNG khóa (= cùng thứ, nguồn chưa đổi). Khóa không còn trong lần vẽ này = nguồn đã đổi / mất → xóa đối
  tượng sửa tay đó, đếm, báo một dòng. Bộ vẽ trước bản này (khóa theo thứ tự) → lần vẽ lại đầu tiên dọn hết đối tượng sửa tay cũ (đã có thể chặn sai thứ) — báo số.
- Người dùng XÓA đối tượng tool vẽ → sổ bộ nhớ khóa (`RoomDeploy.RemovedKeys`, nhớ khóa theo handle `RoomDeploy.ItemKeys` để biết khóa cả khi đối tượng đã mất sau lưu / mở);
  lần vẽ sau không vẽ khóa đó. Nguồn đổi → khóa khác → vẽ lại bình thường. "Vẽ lại cả nét sửa tay" xóa sổ này.
- Tự dọn: đối tượng mang thẻ của bộ mà không có trong sổ bộ (bản trùng do chép / Ctrl+Z / bản cũ) trùng khít đối tượng vừa vẽ hoặc chưa ai sửa → xóa; đã sửa (người dùng
  chép ra dùng) → bỏ thẻ, thành nét thường của người dùng.

### 2. Sai số 4 mm trong hình triển khai (P1) — Core

- `SectionCutter`: gộp nét thấy song song cách ≤ 4 mm, mẩu / khe < 4 mm bỏ / liền; `RoomDeployRules.Distinct` (mốc dim) gộp ≤ 4 mm; `RemoveDuplicateLines` / `MergeCollinear`
  coi trùng khi lệch ≤ 4 mm (và không đòi hai nét song song tuyệt đối — đo theo khoảng cách hai đầu). Chi tiết tool tự dựng mỏng hơn (không có) / bằng (khe LED 5) vẫn giữ.

### 3. Cân chỉnh khi chuẩn hóa (P2–P4) — Core `XrefWalls` / `XrefDoors` / `WallTrace`

- Tường: bề dày lệch bội 5 ≤ 4 mm → về bội 5, giữ mặt thẳng hàng (P3); mặt / đầu tường lệch ≤ 4 mm → thẳng hàng / khít; tường mỏng < 30 mm (mẩu rác) → bỏ.
- Cửa: vị trí, bề rộng về số nguyên (mép cách đầu / góc tường ≤ 4 mm → khít); mẫu cửa co / giãn bề sâu về đúng bề dày tường (≤ 4 mm), cửa nằm giữa thân tường.
- Chạy lại bước Tường / Cửa trên file đã chuẩn hóa = cân chỉnh tại chỗ (P4).

### 4. Dim người dùng tự tách / gộp (P5-C) — Module `DeployItemBook.UserDimsCover` + Core `DeployDimCover`

- Dim tool sắp vẽ mà CÙNG HÀNG (cùng hướng, đường dim lệch ≤ 4 mm) **chồng** lên dim của người dùng hơn 4 mm → không vẽ (chạm đầu mút không tính). Chồng một phần cũng nhường:
  vẽ thêm chỉ thành dim trùng / chữ đè.
- Dim người dùng = dim không mang thẻ bộ nào; dim tool người dùng đã kéo grip (vân tay khác — kể cả mã đời cũ); bản chép dim tool rồi kéo (mang thẻ, không thuộc sổ bộ, vân tay
  khác). Dim tool chưa sửa / vừa vẽ / của bộ khác chưa sửa không tính. Dim sửa tay của bộ đang chồng một dim tool → giữ (không bỏ như "lỗi thời").
- Đo trên bản chép T3 (16/12): người dùng tách hàng 5546 của WC thành 2700 · 600 · 1500 · 300 · 446,6 (kéo grip dim tool + chép), hàng hành lang 2700 thành 300 · 300 · 1200 ·
  450 · 450, hàng 1774 mặt cắt D thành 1524 · 250 — trước đây tool bỏ đoạn kéo grip và vẽ lại 5546 / 2700 / 1230 + 356 + 187 đè lên. Nay giữ nguyên ý người dùng.
- Kiểm trong AutoCAD (bản chép): kéo grip dim 53,9 tới hết dim 600 bên cạnh → ⟳ → dim 600 không vẽ lại, dim gộp 654 giữ.
- Đọc mọi dim MỘT lần mỗi lệnh (`SelectAll` lọc DIMENSION), vân tay chỉ tính cho dim đang chồng (mục 33).

### 5. Đã làm 16/12 (bổ sung)

- Hình trích đoạn: trục cách nhau ≤ 4 mm = một mốc (không dim "1,7").
- Cửa trên mặt cắt: mẫu cửa sâu lệch bề dày tường ≤ 4 mm → co / giãn đúng bề dày tường (block mặt cắt tên thêm `_D<sâu>` khi khác mẫu).
- Cửa xref: mép ô cách đầu tường ≤ 4 mm → khít đầu tường, bề rộng tròn 10 khi lệch ≤ 4 mm.
- Chuẩn hóa lại (P4): bấm lại bước Tường (`TPA_XREF_WALLS`) trên vùng đã chuẩn hóa → hỏi "Chuẩn hóa lại: N tường dày lẻ (113 → 110 …), cửa lệch trên M tường [Vẽ/Hủy]" →
  bề dày tròn + giữ mặt thẳng hàng (`WallTidy`, `WallTypeRules.ApplyTo` giữ mặt), ô cửa tròn / khít, tự nối góc. Tường có lớp trát và tường vùng tự do không đổi. Bước Cửa chưa có
  "chuẩn hóa lại" riêng (cửa được cân chỉnh cùng bước Tường).
- Bản trùng mang thẻ bộ: chưa sửa → xóa; ĐÃ sửa (bản chép người dùng kéo) → GIỮ nguyên, không bỏ thẻ (thay ý "bỏ thẻ" ở mục 1 — để dim chép tay vẫn được nhận là dim người dùng).

## Chặng

| Chặng | Nội dung | Kiểm |
| --- | --- | --- |
| DP1 | Mã cố định + bỏ sửa tay lỗi thời + nhớ xóa + tự dọn bản trùng (mục 1) | Core test khóa; AI thử bản chép T3: ⟳ → đo bằng bộ đếm (nét song song ≤ 4 mm, dim < 4 mm, khóa trùng) |
| DP2 | Sai số 4 mm trong hình triển khai (mục 2) | Core test; đo lại T3 |
| DP3 | Cân chỉnh khi chuẩn hóa (mục 3) | Core test số thật của T3; thử chuẩn hóa lại xref MB tầng 3 bản chép |
| DP4 | Gộp / tách dim thủ công → tool nhường (P5-C, mục 4) — **đã code 16/12**; nét người dùng vẽ thêm → ghi nhớ (P5-B: hiện là "không đụng" — nét không thẻ tool không bao giờ xóa); dời → giữ độ lệch khi nguồn đổi — chưa | AI thử bản chép T3 |
