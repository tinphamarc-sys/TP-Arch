# Cửa 3 mặt + chọn mẫu trên bản vẽ — spec (grill-me 30/11, người dùng DUYỆT 30/11)

Mở rộng thư viện cửa có sẵn (`door-library.md` — `DoorModel`, `DoorLibrary`, `%AppData%\TPArch\DoorLibrary`), KHÔNG làm thư viện mới.

## Lời người dùng (30/11)

> "một model cửa do tool vẽ ra hoặc lúc quét nhập thông tin mặt bằng từ đối tác người dùng sẽ pick chọn lần lượt cho cửa đi, cửa sổ, ô trống,... thì tool sẽ nhận và
> quản lí 1 đối tượng có đủ thông số bim kích thước và hình dạng cửa của mặt bằng, mặt đứng, mặt cắt của cửa đó, khi người dùng chưa pick mẫu thư viện thì tool sẽ mặc định
> vẽ ra các polyline khép kín đại diện cho mặt bằng, mặt đứng, mặt cắt có gán thông số bim đầy đủ, sau khi ra các mặt triển khai thì người dùng chỉ cần pick vào 1 trong 3 hình
> sẽ mở ra phần minitab thiết lập thông số cho cửa, sẽ có hình chụp cad review 3 mặt của cửa, mỗi hình có nút pick hoặc quét vào đối tượng thư viện cửa đang hiện trên màn
> hình cad làm việc do người dùng chuẩn bị, khi đó tool sẽ tự động quét thông tin chuẩn hoá để thay thế hình thức cửa vào các hình cơ bản, kích thước thì tool sẽ tự động
> stretch cho đúng thông số sau đó sẽ có nút lưu để giữ lại làm thư viện cửa tái sử dụng được."

## Quy trình

1. Mỗi kiểu cửa (cửa tool vẽ, hoặc mẫu block cửa nhận khi quét nền đối tác — cửa đi / cửa sổ / ô trống) = một đối tượng đủ thông số BIM + hình **3 mặt**: mặt bằng (MB),
   mặt đứng (MD), mặt cắt (MC).
2. Chưa chọn mẫu → hình mặc định là polyline kín (MB: hình tham số hiện có; MD: biên dạng ô cửa — đã chốt 30/11; MC: khuôn + cánh / khung + kính như `CutOpeningShapes`).
3. Bấm cửa trên BẤT KỲ hình nào (mặt bằng phòng, mặt cắt, mặt đứng) → mini panel cửa có **ảnh xem trước 3 mặt**; mỗi ảnh một nút **Chọn mẫu** → bấm / quét nét mẫu
   người dùng vẽ sẵn trên màn hình → tool chuẩn hóa, thay hình mặt đó, giãn theo kích thước cửa.
4. Nút **Lưu vào thư viện** → model dùng lại cho bản vẽ khác (ô **Mẫu thư viện** trên panel chọn lại model đã lưu).

## Các lựa chọn đã chốt (từng câu, người dùng chọn)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Chọn mẫu cho một cửa → cửa nào đổi theo? | **Mọi cửa cùng kiểu** (D1 ở mọi bản vẽ) + nút gạt **Đồng bộ \| Riêng** (AGENTS mục 31) |
| 2 | Mẫu khác kích thước cửa → giãn thế nào? | **Như lệnh STRETCH**: dải mép (khuôn, nẹp) giữ dày, phần giữa giãn. Bề rộng dải mép tool tự đo từ mẫu, sửa được trên panel. Mẫu là block động có tham số Rộng / Cao → đổi tham số (như `DoorBlockMap`) |
| 3 | Mép ô cửa / đáy lấy ở đâu? | **Khung bao của mẫu**. MD + MC: khung bao = ô cửa, đáy = sàn (cửa đi) / bậu (cửa sổ). MB: bấm thêm **một điểm** gần góc bản lề phía cửa mở → bản lề + hướng mở. Chữ + dim bỏ qua; **hatch NHẬN** (người dùng: "nhận hatch đưa về quy chuẩn"), vẽ lại theo đường bao sau khi giãn |
| 4 | "Chuẩn hóa" là gì? | **Theo ⚙ Tiêu chuẩn**: hatch so mẫu hatch với bảng vật liệu → trùng thì dùng vật liệu đó (layer, màu, tỷ lệ theo tỷ lệ bản vẽ); hatch lạ → panel liệt kê để chọn vật liệu, nhớ cho lần sau (`ToolState`). Nét → layer cửa (cắt / thấy theo hình), màu + nét ByLayer; nét đứt giữ = nét khuất |
| 5 | Chiều sâu mẫu (qua bề dày tường) trên MB / MC? | **Giữ chiều sâu của mẫu**, áp sát mặt tường **phía cửa mở**; panel có ô **Vị trí trong tường: Phía mở \| Giữa \| Phía kia** |
| 6 | Mặt đứng hai phía khác nhau? | **Một mẫu** = mặt nhìn từ phía cửa mở; phía kia tool **lật gương**. (Sau này có thể thêm nút "Mẫu phía kia".) |
| 7 | Cửa nền đối tác? | Tool **quét và tạo block mới của mình** cho mỗi kiểu cửa, đặt tên theo mã dự án (câu 9). Cùng thư viện, cùng mini panel với cửa tool vẽ |
| 8 | Thay block cửa trên mặt bằng GỐC của đối tác? | **Không**. Block mới chỉ dùng trong các hình triển khai (mặt bằng phòng, mặt cắt, mặt đứng); file gốc đối tác giữ nguyên để so bản gửi lại (ADR-0011) |
| 9 | Tên block? | **`<Mã dự án>_CUA_<mã cửa>_MB` / `_MD` / `_MC`** (vd. `NHA-A_CUA_D1_MD`, `NHA-A_CUA_S1_MC`) — tên gốc `TPA_CUA_…` (loại `TPA_CUA_` đã có trong `ToolBlockNames.Kinds`), đổi mã dự án / mã cửa → tên đổi theo |

## Hệ quả (AI tự quyết theo các câu trên + quy chuẩn)

- Mỗi kiểu cửa LUÔN có 3 block MB / MD / MC; chưa chọn mẫu → nội dung là hình mặc định (mục Quy trình 2). Đối tác sửa block bằng BEDIT → mọi cửa kiểu đó đổi; tool đọc lại
  (interop, `EditSync` / bộ áp đối tác).
- Block chứa hình ở ĐÚNG kích thước của kiểu (đã giãn). Cửa "Riêng" khác kích thước → block riêng có hậu tố cỡ (vd. `…_CUA_D1_MD_900x2400`) — không phóng block chung.
- Dữ liệu mẫu (nét đã chuẩn hóa trong hệ ô cửa: gốc = góc dưới / mép bản lề, dải mép, vật liệu hatch) lưu trong kiểu cửa (`DoorType.Style` / `DoorModel.Style`, tăng
  schemaVersion + migration) → bản vẽ tự đủ; thư viện lưu cùng model JSON + .dwg như hiện nay.
- Nét mẫu người dùng vẽ sẵn KHÔNG bị xóa / sửa (chỉ đọc).
- Mặt đứng: cửa chưa có mẫu vẫn chỉ biên dạng (đã chốt 30/11); có mẫu → hình mẫu, không mã cửa (mã bật ở bảng Triển khai như hiện nay).
- Tốc độ (mục 33): giãn / chuẩn hóa làm MỘT lần khi chọn mẫu hoặc đổi kích thước kiểu; vẽ lại hình triển khai chỉ chèn block (đi qua `DeployReuse`).

## Chặng

| Chặng | Nội dung | Kiểm |
| --- | --- | --- |
| DV1 ✓ | Core: dữ liệu mẫu 3 mặt; chuẩn hóa (khung bao, bỏ chữ / dim, phân nét / hatch); giãn kiểu STRETCH (dải mép); lật gương; đặt trong bề dày tường (Phía mở / Giữa / Phía kia); hình mặc định; migration | xUnit |
| DV2 | Block `<Mã>_CUA_<mã>_MB/MD/MC` + chèn vào mặt bằng phòng / mặt cắt / mặt đứng triển khai (cửa tool vẽ + cửa nền đối tác) | AI thử AutoCAD 2021 |
| DV3 | Mini panel: 3 ảnh xem trước, nút Chọn mẫu (quét nét; MB thêm 1 điểm), danh sách hatch lạ → vật liệu, dải mép, Vị trí trong tường, Đồng bộ \| Riêng, Mẫu thư viện, Lưu vào thư viện | AI thử bằng chuột |
| DV4 | Mẫu là block động (đổi tham số Rộng / Cao); đối tác sửa block bằng BEDIT → đọc lại | AI thử |

## Ghi chú DV1 (30/11 — Core, xong)

- Core `Walls/DoorSamples.cs`: `DoorViewKind` (mb / md / mc + hậu tố block), `DoorDepthPlacement`, `DoorSampleShape` (vòng [x, y, bulge] như `GridAxisPolyline.Pack`; nét / nét khuất /
  hatch + mẫu hatch + vật liệu), `DoorSample` (hệ mẫu, rộng / cao / sâu, 4 dải mép), `DoorSamples`: `Normalize` (khung bao; mặt bằng: điểm bản lề bám đỉnh gần nhất → má bản lề =
  cạnh khung chứa điểm, mặt tường = đường qua điểm, phía mở = phía rộng hơn; vẽ xoay / lật đều ra cùng mẫu), `MeasureBands` (nét đứng / ngang thẳng xa mép nhất ≤ 150 và ≤ ¼
  cạnh), `Fit` (STRETCH; mặt bằng: phần trong tường giãn ngang, phần ra phía mở phóng đều quanh bản lề gần — cung → bản lề gần tâm cung), `MirrorX / MirrorY`, `DepthOffset`,
  `MaterialFor / AssignMaterials / UnknownPatterns / SetMaterial`. Test `DoorSamplesTests` (18).
- Lưu: `OpeningStyle.Samples` + `DepthPlacement` (dùng chung cho `WallOpening.Style`, `DoorType.Style`, `DoorModel.Style`). Trường THÊM, chỉ ghi khi có mẫu / khác mặc định →
  JSON cửa cũ không đổi (dấu dữ liệu, vân tay giữ nguyên); JSON cũ đọc ra không mẫu — không cần tăng schemaVersion.
- Hình mặc định khi chưa có mẫu: DÙNG LẠI đường vẽ hiện có (mặt bằng = ký hiệu tham số `OpeningSymbolGeometry`, mặt đứng = biên dạng ô cửa, mặt cắt = `CutOpeningShapes`) —
  DV2 đưa chúng vào block MB / MD / MC.
- Mặt cắt: mẫu giữ đúng chiều trái / phải như vẽ; DV2 đặt mép trái mẫu về phía cửa mở (chưa hỏi — nếu thử thấy ngược thì thêm nút lật).
- Cửa nền đối tác (`PartnerOpeningType`) chưa có chỗ lưu mẫu — thêm ở DV2.

## Chưa chốt / để sau

- Nút "Mẫu phía kia" (câu 6).
- Thống kê cửa dùng ảnh mặt đứng mẫu.
