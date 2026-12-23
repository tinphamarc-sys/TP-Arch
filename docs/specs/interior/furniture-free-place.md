# Đặt đồ nội thất tự do, thư viện 3 mặt — spec (6 câu, người dùng chốt 23/12)

Trạng thái: **spec + demo, CHƯA code** — chờ người dùng xem demo và bảo "code" · Lệnh: nâng cấp `TPA_FURNITURE_PLACE` (nút "Đặt đồ", tab Vẽ), không thêm nút · Demo:
`docs/reference/dat-do-noi-that/demo-dat-do-noi-that.html` · Nền: `furniture.md` (R4b), mẫu theo cửa: `walls/door-free-place.md`, `door-folder-library.md`, `door-views.md`, `door-codes.md`.

## Lời người dùng (23/12)

"Dựa vào việc nâng cấp các tool trước, hãy lên kế hoach nâng cấp nút đặt đồ nội thất toàn diện, tự do, tham khảo nút cửa, vì đồ nội thất cũng có 3 thư viện mặt bằng, mặt đứng, mặt bên"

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

## Hệ quả (AI tự quyết — người dùng chưa phản đối)

- Phím: **R** xoay 90° (chỗ trống), **F** lật 180° (giữ chỗ chiếm), **Tab** vòng 3 ô khoảng trái · rộng · khoảng phải, **1–5** món gần đây; giữ ô danh sách để chọn mọi món. X, L cũ bỏ.
- Hút theo thứ tự: sát góc / sát đồ bên cạnh → giữa (EQ) → thẳng tâm đồ đối diện → bước kéo. Không chặn đồ chồng nhau, không chặn đồ che cửa (mục 29, 34).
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
| 2 | Mã đồ + dữ liệu v2 (cao, cách sàn); mẫu 3 mặt; thư viện 4 phần chia nhóm + ô chọn nhanh; quét / bấm lấy mẫu; 17 món dựng sẵn thêm mặt đứng, mặt bên; đặt thẳng mặt đứng / mặt bên | xUnit + F |
| 3 | Đồ trên mặt đứng / mặt cắt của Triển khai phòng: chọn mặt, che khuất, bấm đồ → cùng mini panel | xUnit + F, đo thời gian vẽ lại |
| 4 | Bảng Mã đồ, kéo từ ô mẫu, đọc lại BEDIT, nhận block đối tác cả loạt, cụm đồ, bảng thống kê theo mã có hình | xUnit + F |

So với bản nháp gửi trong chat: mã đồ chuyển từ phần 4 lên phần 2, vì mẫu 3 mặt được lưu theo mã.

## Cách làm (dùng lại đường đã có)

- Core dùng lại nguyên: `DoorSampleShape`, `DoorSamples` (chuẩn hóa, giãn nhiều lát, xoay / lật, khoét hatch), luật tên / nhóm / bộ nhớ đệm của `DoorFolderLibrary`, luật hút của
  `OpeningPlacementSolver` (tách phần chung, không chép).
- Module Nội thất KHÔNG tham chiếu module Tường: phần thư viện cửa đang nằm trong module Tường (`DoorLibraryDwg`, `DoorLibraryStore`, cửa sổ Thư viện) và bộ đọc nét CAD (`RawLines`) phải
  chuyển phần dùng chung xuống `TPArch.Cad.AutoCAD` / `TPArch.UI` trước. Cửa chạy y như cũ (test cửa hiện có phải xanh).
- Mặt đứng / mặt cắt: chèn block mẫu theo đường `DeployDoorBlock` / `DoorSampleBlocks`, qua `DeployReuse` để chỉ vẽ lại món đổi.

## Còn mở

- Phím đổi mặt trong lệnh (đề xuất **E**) chốt khi người dùng thử phần 2.
