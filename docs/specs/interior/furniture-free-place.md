# Đặt đồ nội thất tự do, thư viện 3 mặt theo phòng, tự chỉnh — spec (12 câu, người dùng chốt 23/12)

Trạng thái: **spec + demo, CHƯA code** — chờ người dùng xem demo và bảo "code" · Lệnh: nâng cấp `TPA_FURNITURE_PLACE` (nút "Đặt đồ", tab Vẽ), không thêm nút · Demo:
`docs/reference/dat-do-noi-that/demo-dat-do-noi-that.html` (đặt đồ) + `demo-thu-vien-phong.html` (thư viện, phòng vệ sinh) · Nền: `furniture.md` (R4b), mẫu theo cửa: `walls/door-free-place.md`, `door-folder-library.md`, `door-views.md`, `door-codes.md`.

## Lời người dùng (23/12)

"Dựa vào việc nâng cấp các tool trước, hãy lên kế hoach nâng cấp nút đặt đồ nội thất toàn diện, tự do, tham khảo nút cửa, vì đồ nội thất cũng có 3 thư viện mặt bằng, mặt đứng, mặt bên"

Lượt 2 (sau demo 1): "bổ sung thêm thư viện nhà vệ sinh, phần thư viện nên thiết kế khoa học dễ dàng chọn và xếp nôi thất cho các phòng"

Lượt 3: "Thiết kế thêm phần tự do custum bộ thư viện"

## Chỗ gò bó tìm được (code hiện tại)

- `Furniture` chỉ có rộng × sâu + hình mặt bằng; không có cao, không có mặt đứng / mặt bên → mặt đứng, mặt cắt phòng không hiện đồ (`DeployFurniture` chỉ dùng ở mặt bằng).
- Chọn đồ = ComboBox chữ; thư viện = một thư mục phẳng `Thư viện\Nội thất\*.dwg`, không nhóm, không hình.
- `FurnitureJig` chỉ áp mặt tường đọc được dữ liệu (`RoomRenderer.FaceLines` — MẶT LÕI, chưa phải mặt hoàn thiện); nét CAD / xref chưa chuẩn không áp được.
- Không hút góc / giữa / đồ bên cạnh, không dim tạm; phím X, L khác cửa (R, F); gạt Áp tường không nhớ.
- Mỗi món độc lập, không có mã: đổi mẫu cả công trình phải chọn hết.

## Các lựa chọn đã chốt (hỏi từng câu)

| # | Câu | Chốt |
| --- | --- | --- |
| 1 | Sửa một món → món cùng loại | **Có mã như cửa** (G1, SF1, TA1…): mọi món cùng mã đổi theo; gạt Đồng bộ \| Riêng; thống kê gom theo mã |
| 2 | Mặt đứng / mặt cắt lấy hình nào | **Tự chọn theo hướng nhìn**: nhìn thẳng → Mặt đứng; bên hông → Mặt bên (bên kia lật gương); sau lưng → khung bao; đồ xiên → mặt gần nhất. Panel đổi tay được cho từng hình |
| 3 | Đổi kích thước → hình giãn | **Tùy từng mẫu**: "Giãn như cửa" (giữ dày ván / khung) hoặc "Cố định" (không đổi cỡ); tool đoán theo nhóm, người dùng đổi được |
| 4 | Block đồ của đối tác | **Bấm một block là nhận cả loạt** cùng tên: gán mã + bộ đồ; hình mặt bằng đối tác giữ nguyên tới khi bấm Thay hình. Đồ trong xref: chỉ ghi thông tin ở file tổng |
| 5 | Cụm đồ | **Lưu cụm, đặt một lần, đặt xong là rời** (mỗi món vẫn là đồ riêng) |
| 6 | Đặt thẳng mặt đứng / mặt bên lên bản vẽ CAD | **Có, đổi mặt trong lệnh** (phím hoặc 3 ô hình); đứng trên nét sàn, hút mép tường; chỉ mặt bằng được đếm; nhớ mặt đang dùng |
| 7 | Thư viện xếp theo gì | **Theo phòng**: Phòng → loại đồ → mẫu; mỗi món MỘT ô đủ 3 mặt; con trỏ trong phòng nào thì mở sẵn mục phòng đó; một món hiện được ở nhiều phòng |
| 8 | Xếp cả một phòng | **Cả hai, làm cách 1 trước**: tích món → **Đặt lần lượt** (xong món này tự sang món kế, nhớ danh sách tích theo loại phòng). Tool gợi ý cách xếp = phần cuối, chỉ WC trước |
| 9 | Vùng trống để sử dụng | **Hiện lúc đặt, không chặn**: vùng nét đứt trước thiết bị, đặt xong thì mất; thiếu chỗ → số màu vàng, vẫn đặt được; hút thêm tim bồn cầu cách tường 400; số sửa theo từng mẫu |
| 10 | Nhiều bộ thư viện? | **Chỉ một thư viện** (không chia bộ có tên) — tự thêm, sửa, xếp phòng / loại / món |
| 11 | Tạo món mới | **Quét nét trên bản vẽ** + **ghép từ món có sẵn**. KHÔNG làm nạp cả thư mục .dwg, KHÔNG làm tách bản vẽ thư viện (người dùng không chọn) |
| 12 | Sửa / xóa món có sẵn của tool | **Sửa thẳng, có nút Gốc**; cập nhật tool không ghi đè phần đã sửa; đồ đã đặt trong bản vẽ giữ nguyên |

## Thư viện theo phòng (câu 7, 8)

- Phòng có sẵn: Khách · Ngủ · Bếp + ăn · Vệ sinh · Làm việc · Trang trí; thêm / đổi tên / xóa được, loại đồ trong phòng cũng vậy.
- Trên đĩa: `Thư viện\Nội thất\<Phòng>\<Loại>\<Tên>.dwg` — MỘT file một món, chứa cả 3 mặt (khác thư viện cửa: cửa chia 4 thư mục theo mặt). Món thuộc nhiều phòng: file nằm ở phòng đầu,
  danh sách phòng nằm trong dữ liệu của file.
- Bảng thư viện: trái = phòng (số món), phải = ô 3 hình + mã + tên + rộng × sâu × cao, trên = ô Tìm (mã / tên / loại, gõ không dấu được, tìm trong mọi phòng), dưới = số món đã tích + một nút
  chính **Đặt lần lượt**. Bấm ô = tích, số trên ô = thứ tự đặt.
- Phòng đang đứng: đọc tag phòng (`Room.Name`) chứa con trỏ; không có tag → mục dùng lần trước.
- Khi đặt lần lượt: dải tên món trên mini panel, bấm tên = nhảy tới món đó, **N** bỏ qua, Esc xong (món đã đặt giữ).
- Bản vẽ trống / phòng chưa có tag vẫn dùng được hết (mục 34).

## Tự chỉnh thư viện (câu 10–12)

Nút **Sửa thư viện** ngay trên bảng thư viện (không cửa sổ riêng): bảng thêm khung sửa bên phải, bấm ô = chọn để sửa thay vì tích. Bấm **Xong** về lại chọn đồ.

- **Xếp**: kéo ô đổi thứ tự / sang loại khác; kéo ô thả vào tên phòng = hiện THÊM ở phòng đó (phòng cũ giữ); kéo tên phòng đổi thứ tự.
- **Phòng**: + Phòng, đổi tên, xóa. Xóa phòng KHÔNG xóa món: món chỉ có ở phòng đó vào mục "Chưa xếp" (mục này tự hiện khi có, tự mất khi hết).
- **Loại đồ**: đổi tên trong khung phòng; gõ tên mới ở món = loại mới; loại hết món thì tự mất.
- **Món**: mã, tên, 3 hình, rộng / sâu / cao / cách sàn, trống trước, tim cách tường, Giãn như cửa | Cố định, loại, hiện ở phòng nào.
- **Từng mặt**: Quét nét (bấm block hoặc quét khung, như lấy mẫu cửa) · lấy từ món khác · Lật · Khung bao. Món MỚI lấy cỡ theo nét quét; món đã có cỡ → giữ cỡ, hình giãn theo. Mặt chưa có → khung bao.
- **Nhân bản** (mã kế tiếp), **Xóa** (món tự tạo, hỏi một dòng ngay trong khung), món của tool thì **Ẩn** / Hiện lại và **Gốc**.
- **Lưu ngay** từng thay đổi + **Hoàn tác** từng bước trong lần mở bảng. Không dính Ctrl+Z của bản vẽ (file thư viện nằm ngoài bản vẽ).
- Trên đĩa: thứ tự phòng / loại / món + món ẩn ở `Thư viện\Nội thất\thu-vien.json`; món tool đã sửa = file .dwg ghi đè theo khóa gốc (`Gốc` = bỏ file đó) → cập nhật tool chỉ thêm món mới. Hai
  máy cùng sửa qua Google Drive: mỗi món một file nên không giẫm nhau; file thứ tự thì bản lưu sau thắng, món lạ xếp cuối loại, không mất món.
- Sửa thư viện KHÔNG đụng bản vẽ. Muốn đồ đã đặt theo mẫu mới → chọn lại mẫu trên mini panel (mã Đồng bộ thì cả loạt đổi).

## Thiết bị vệ sinh có sẵn (tool vẽ đủ 3 mặt, đổi được cỡ)

| Loại | Món |
| --- | --- |
| Bồn cầu | Bồn cầu 1 khối · 2 khối · treo tường · xổm · bồn tiểu nam |
| Lavabo | Lavabo treo · đặt bàn · tủ lavabo · tủ lavabo đôi |
| Tắm | Cabin tắm kính vuông · chữ nhật · vách kính đơn · sen cây · bồn tắm nằm · bồn tắm góc |
| Gương, phụ kiện | Gương · tủ gương · móc giấy · giá khăn · kệ · vòi xịt · phễu thu sàn · máy nước nóng |
| Khác | Máy giặt · máy sấy (cũng hiện ở Bếp) · vách ngăn vệ sinh công cộng |

- Cỡ mặc định, vùng trống trước (600), tim cách tường (400) là số AI đề xuất theo cỡ thông dụng, KHÔNG trích từ tiêu chuẩn; sửa được theo từng mẫu. Thiết bị hãng thật: quét mẫu của người dùng.
- 4 món cũ (`toilet`, `basin`, `tub`, `shower`) giữ khóa cũ để đồ đã đặt không mất nguồn.

## Hệ quả (AI tự quyết — người dùng chưa phản đối)

- Phím: **R** xoay 90° (chỗ trống), **F** lật 180° (giữ chỗ chiếm), **Tab** vòng 3 ô khoảng trái · rộng · khoảng phải, **1–5** món gần đây; giữ ô danh sách để chọn mọi món. X, L cũ bỏ.
- Đồ rộng gần góc / gần đồ khác → tự dừng sát, không chui vào tường (muốn chồng thì tắt Áp tường). Đồ ở độ cao khác nhau hút thẳng tim nhau (gương trên lavabo).
- Hút theo thứ tự: thẳng tim đồ khác độ cao → tim cách tường (bồn cầu) → sát góc / sát đồ bên cạnh → giữa (EQ) → thẳng tâm đồ đối diện → bước kéo. Không chặn đồ chồng nhau, không chặn đồ che cửa (mục 29, 34).
- Áp MẶT HOÀN THIỆN của tường tool (mục 30); nét CAD / xref dùng lại cặp nét của Đặt cửa (`RawLines` / `RawWallIndex`), không cắt nét nào.
- Đồ treo (cách sàn > 0) và đồ thấp ở cùng chỗ không coi là "bên cạnh nhau" (tủ bếp trên nằm trên tủ bếp dưới).
- Mặt cắt đi qua đồ: vẽ NGUYÊN hình nhìn thấy, không cắt, không hatch. Đồ sau đường nhìn không hiện. Đồ gần che đồ xa và che nét tường phía sau (đi qua khối che đã có của `SectionCutter`).
- Bộ đồ = một món đủ 3 mặt (như Bộ cửa). Cụm đồ = nhiều món; hai từ khác nhau, giữ đúng trong giao diện.
- File .dwg cũ ở gốc `Thư viện\Nội thất` GIỮ NGUYÊN chỗ, vẫn chọn được (chỉ có mặt bằng), hiện ở nhóm "Chưa phân nhóm"; mặt thiếu → khung bao theo rộng × sâu × cao.
- Dữ liệu `tpa.furniture` v1 → v2 (mã kiểu, cao, cách sàn, Riêng) có migration + test; đồ cũ nhận mã theo tên + cỡ, hình trên bản vẽ không đổi.

## Các phần

| Phần | Nội dung | Kiểm |
| --- | --- | --- |
| 1 | Đặt tự do: hút, dim tạm + Tab, R / F / 1–5, mặt hoàn thiện, nét CAD / xref, ô hình gần đây, nhớ lựa chọn | xUnit + F |
| 2a | Mã đồ + dữ liệu v2 (cao, cách sàn, vùng trống); thư viện theo phòng + ô Tìm; đồ dựng sẵn đủ 3 mặt gồm bộ thiết bị vệ sinh; tích → Đặt lần lượt; vùng trống khi rê | xUnit + F |
| 2b | Tự chỉnh thư viện (sửa / xếp / phòng / loại / Gốc / Hoàn tác), quét nét + ghép từ món có sẵn; đặt thẳng mặt đứng / mặt bên | xUnit + F |
| 3 | Đồ trên mặt đứng / mặt cắt của Triển khai phòng: chọn mặt, che khuất, bấm đồ → cùng mini panel | xUnit + F, đo thời gian vẽ lại |
| 4 | Bảng Mã đồ, kéo từ ô mẫu, đọc lại BEDIT, nhận block đối tác cả loạt, cụm đồ, bảng thống kê theo mã có hình | xUnit + F |
| 5 | Gợi ý 2–3 cách xếp cho phòng vệ sinh theo tường + cửa (hỏi thêm trước khi code) | xUnit + F |

So với bản nháp gửi trong chat: mã đồ chuyển từ phần 4 lên phần 2, vì mẫu 3 mặt được lưu theo mã.

## Cách làm (dùng lại đường đã có)

- Core dùng lại nguyên: `DoorSampleShape`, `DoorSamples` (chuẩn hóa, giãn nhiều lát, xoay / lật, khoét hatch), luật tên file / bộ nhớ đệm của `DoorFolderLibrary` (cây thư mục riêng theo phòng), luật hút của
  `OpeningPlacementSolver` (tách phần chung, không chép).
- Module Nội thất KHÔNG tham chiếu module Tường: phần thư viện cửa đang nằm trong module Tường (`DoorLibraryDwg`, `DoorLibraryStore`, cửa sổ Thư viện) và bộ đọc nét CAD (`RawLines`) phải
  chuyển phần dùng chung xuống `TPArch.Cad.AutoCAD` / `TPArch.UI` trước. Cửa chạy y như cũ (test cửa hiện có phải xanh).
- Mặt đứng / mặt cắt: chèn block mẫu theo đường `DeployDoorBlock` / `DoorSampleBlocks`, qua `DeployReuse` để chỉ vẽ lại món đổi.

## Còn mở

- Phím đổi mặt trong lệnh (đề xuất **E**) chốt khi người dùng thử phần 2.
