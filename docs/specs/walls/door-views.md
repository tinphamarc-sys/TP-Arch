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
| DV2 ◐ | Block `<Mã>_CUA_<mã>_MB/MD/MC` + chèn vào mặt bằng phòng / mặt cắt / mặt đứng triển khai (cửa tool vẽ + cửa nền đối tác) | AI thử AutoCAD 2021 |
| DV3 ◐ | Mini panel: 3 ảnh xem trước, nút Chọn mẫu (quét nét; MB thêm 1 điểm), danh sách hatch lạ → vật liệu, dải mép, Vị trí trong tường, Đồng bộ \| Riêng, Mẫu thư viện, Lưu vào thư viện | AI thử bằng chuột |
| DV4 ◐ | Mẫu là block động (đổi tham số Rộng / Cao); đối tác sửa block bằng BEDIT → đọc lại | AI thử AutoCAD 2021 (nền đối tác, mặt đứng) |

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

## Ghi chú DV2 + DV3 (30/11 — mặt đứng / mặt cắt + chọn mẫu cho CỬA NỀN ĐỐI TÁC; AI thử AutoCAD 2021)

- Core: `RoomOpening.Style`, `RoomDeployInput.CodeOf`, `RoomViewDrawing.DoorBlocks` (`DeployDoorBlock`: tên gốc, chỗ chèn, lật, nội dung đã giãn). Mặt đứng (tường nhìn thấy): có mẫu MD
  và ô cửa không bị cắt bởi lòng phòng / trần → block thay biên dạng; mẫu = mặt nhìn từ phía mở, **bản lề bên TRÁI** — bản lề hiện bên phải trên hình → lật. Mặt cắt (tường bị
  cắt): có mẫu MC → block thay khuôn / cánh mặc định, mép trái mẫu = phía cửa mở, áp sát mặt hoàn thiện phía mở ± `DepthPlacement` (lanh tô vẫn vẽ). Tên
  `DoorSamples.BlockName` (`TPA_CUA_<mã>_MD`, cỡ khác `ForWidth/ForHeight` → `_<rộng>x<cao>`). `SectionBlockRules.GeneratedHash` gồm cửa theo mẫu.
- Module Project `Services/DoorSampleBlocks.cs`: định nghĩa block tạo / vẽ lại chỉ khi dấu nội dung (Comments `#…`) đổi — sửa BEDIT của đối tác được giữ tới khi mẫu đổi;
  cùng tên mà lần vẽ đã dựng nội dung khác → `_2`, `_3`… Chèn ở cả mặt cắt thường (`Put` khóa `{hình}/DB/i`) lẫn block mặt cắt (`FillSection`).
- Nền đối tác: `PartnerOpeningType.Style` (Đồng bộ), `PartnerOpeningOverride.Style` (Riêng; null → theo kiểu), `PartnerManualOpening.Style`; `PartnerOpeningPatch.SampleView / Sample /
  DepthPlacement`; `PartnerOpeningState.Style` cho ảnh xem trước. Kiểu không còn mẫu + vị trí mặc định → `Style = null` (JSON gọn).
- Mini panel cửa nền đối tác: hàng **Mẫu cửa** 3 ô (Mặt bằng / Mặt đứng / Mặt cắt — ảnh `Views/DoorSamplePreview` vẽ từ dữ liệu, thùng rác bỏ mẫu) + **Trong tường: Phía mở | Giữa | Phía kia**.
- Lệnh `TPA_DOOR_SAMPLE` (`Commands/ProjectCommands.DoorSample.cs`): từ ô mẫu trên panel, HOẶC gõ lệnh → bấm cửa trên hình triển khai (GetNestedEntity, cả trong block mẫu / mặt
  cắt) → [B Mặt bằng / D Mặt đứng / C Mặt cắt] → quét nét → (mặt bằng: bấm góc bản lề phía mở) → hatch lạ hỏi vật liệu (chữ tắt ≤ 3 chữ từ mã vật liệu, nhớ
  `project.doorSample.hatchMaterials`) → áp theo Đồng bộ | Riêng → vẽ lại mọi bộ nền đối tác. Cad `Interop/DoorSampleReader` đọc nét (đường, polyline giữ cung, cung, tròn,
  đường cong khác chia điểm, hatch, bung block lồng; nét có kiểu nét gạch → nét khuất; chữ / dim bỏ).
- AI thử AutoCAD 2021 (bản chép file đối tác): (1) mẫu ghi sẵn vào kiểu D1 → block `DA_CUA_D1_MD` ở 2 mặt cắt, giãn 900 × 2200, hatch + nét khuất đúng layer; (2) gõ
  `TPA_DOOR_SAMPLE` → bấm D1 trên Mặt cắt B → D → quét 3 chữ nhật + hatch ANSI32 → hỏi vật liệu → DA → D1 ra mẫu, ô pano hatch đá; vẽ lại 2 bộ 499 + 178 ms.
- CHƯA làm: mẫu **MẶT BẰNG** chưa vẽ vào mặt bằng phòng (mới lưu + ảnh xem trước); cửa do TOOL vẽ (mini panel cửa module Tường) chưa có ô mẫu; **Lưu vào thư viện / chọn mẫu
  thư viện**; DV4 (block động, đọc lại BEDIT). CHƯA thử bằng chuột: bấm ô mẫu trên panel, thùng rác, Trong tường, Riêng.

## Ghi chú mặt bằng + cửa tool vẽ (30/11, lượt sau; AI thử AutoCAD 2021 phần nền đối tác)

- Core: `DoorPlanFrame` (gốc = góc bản lề trên mặt phía mở, X dọc ô cửa, Y ra phía mở, rộng, dày tường), `DoorSamples.PlanFrame(khe, nét cửa đối tác)` (cung cánh lớn nhất →
  tâm = bản lề, khe gần bản lề = mặt phía mở, phía có cung = phía mở; không cung → khe đầu, phía xa khe kia; rộng làm tròn 10 mm khi lệch ≤ 2 mm — nét đối tác lệch vài phần mm),
  `DoorSamples.PlanShapes` (giãn + CẢ cửa dời theo vị trí trong tường — 10/12: thân trong tường `PlanBody` (khuôn / khung, đo cả khoảng trống mẫu quét kèm) sát phía mở /
  giữa / sát phía kia, cánh / cung đi theo khuôn; người dùng MOVE cửa trong tường → `WallOpening.Depth` thắng nút, panel không nút nào sáng, bấm nút = về nút. Ký hiệu
  tham số / block tự vẽ choán đủ bề dày → hàng nút ẩn, MOVE dời cả ký hiệu). Lượt 4 (10/12, ảnh "chức năng này chưa khả dụng"): **Phía mở mặc định = đúng như mẫu** (cửa đối
  tác đã chuẩn hóa không tự xê dịch; panel không nút nào sáng khi mẫu còn khoảng trống); **bấm nút** → `DoorSamples.Place` bỏ khoảng trống mẫu (đỉnh thân về mặt tường) rồi
  đặt sát phía mở / giữa / sát phía kia (lệnh `TPA_OPENING_SAMPLE` + panel cửa nền đối tác).
- **Nét đứt của mẫu mặt bằng giữ nét đứt trên block cửa** (10/12: "cửa mặt bằng được chuẩn hóa có đường cong bán kính mở cửa là nét đứt giống cửa trong bảng thống kê cửa"):
  nét khuất của mẫu (`DoorSampleShape.Hidden` — nét đứt của block đối tác) → `OpeningSymbol.HiddenLines / HiddenArcs` → block cửa vẽ kiểu nét của layer nét khuất ⚙
  (`LayerIds.Hidden`), lts = tỷ lệ tầng × 0,125 (`DoorSamples.SwingLinetypeScale`, như block mẫu bảng cửa); nét liền / đứt khác → tên block khác.
- Nền đối tác: `PartnerBaseReader.EnsureBlocks` khi chép block nền — bản chèn cửa có kiểu (hoặc ô Riêng) mang mẫu MẶT BẰNG → chèn block `<Mã>_CUA_<mã>_MB` vào khe (khe từ
  `PartnerRooms.OpeningGaps` + khe tự khép có block phủ, khớp theo khóa bản chèn), KHÔNG chép nét cửa đối tác vào bản chép; nét gốc đối tác giữ nguyên (câu 8). Dấu block nền
  thêm `|mb:<băm mẫu>` chỉ khi có mẫu mặt bằng. Định nghĩa block dùng chung `Services/DoorBlockDefinitions` (cả mặt cắt / mặt đứng — dấu nội dung ở Comments, tên phụ _2…).
- Cửa tool vẽ: `OpeningSymbolGeometry.Build` — có mẫu mặt bằng → ký hiệu = nét mẫu (khung như block tự vẽ `PlaceBlock`, cung → `ArcData`), thay ký hiệu tham số / block tự vẽ;
  mặt bằng tầng, hình xem trước, mặt bằng triển khai (block nhóm) tự theo. Mini panel cửa module Tường: hàng **Mẫu cửa** 3 ô + **Trong tường**; lệnh `TPA_OPENING_SAMPLE`
  (`Commands/WallCommands.DoorSample.cs`): cửa theo kiểu → ghi kiểu + mọi cửa cùng kiểu (Đồng bộ), cửa thông số riêng → chỉ cửa đó; `ForWidth / ForHeight` = cỡ kiểu.
- Dùng chung: Cad `Interop/DoorSamplePicker` (quét + điểm bản lề + chuẩn hóa + hỏi vật liệu hatch lạ), ảnh xem trước `TPArch.UI.Controls.DoorSamplePreview`.
- AI thử AutoCAD 2021 (bản chép file đối tác): gõ `TPA_DOOR_SAMPLE` → D1 → B (mặt bằng) → quét 2 má khuôn + cánh + cung → bấm góc bản lề → mặt bằng phòng triển khai ra cửa mẫu
  đúng chỗ / bản lề / hướng mở; 4 ô D1 trong file → 3 block (900, 1150, 800 — ô 899,63 gộp với 900). Vẽ lại 508 + 179 ms.
- CHƯA thử: cửa tool vẽ (panel + lệnh `TPA_OPENING_SAMPLE`, ký hiệu mặt bằng tầng) — chỉ test Core; bấm ô trên panel bằng chuột. Còn: Lưu / chọn thư viện, DV4.

## Ghi chú ảnh thử 30/11 (người dùng review 3 ảnh + 3 ý)

1. **Ô xem trước trống dù đã có mẫu** — gốc: `Tpa.Button` căn nội dung GIỮA, ô xem trước không báo cỡ → 0 × 0. `DoorSamplePreview.MeasureOverride` lấp đầy chỗ được cho.
2. **"Kéo dài viền cửa chiều ngang, cửa mẫu chỉ có 80 nhưng tool tạo ra 100"** — gốc: STRETCH chỉ giữ 4 dải mép ngoài, khung giữa nằm trong phần giãn (80 × 2600 / 2080 ≈ 100).
   Nay giãn NHIỀU LÁT: `DoorSample.XCuts / YCuts` = vị trí mọi nét đứng / ngang của mẫu; lát hẹp ≤ 150 (khuôn, khung giữa, đố) giữ bề dày, lát rộng (kính, pano) chia phần giãn
   (`DoorSamples.SliceStretch`). Mẫu cũ không có lát → 4 dải mép như trước. **Thay câu 2** (vẫn kiểu STRETCH, nhưng mọi khung giữ dày).
3. **"Điều chỉnh hatch kính góc 45 độ và độ dày nét theo quy chuẩn"** — gốc: hatch kính GOST_GLASS bị tự khớp vật liệu "BT lót" (cùng mẫu GOST_GLASS) → mật độ BT lót, dày đặc; góc
   mẫu không lưu. Nay hatch GIỮ ĐÚNG mẫu / góc / tỉ lệ như mẫu vẽ (`DoorSampleShape.Angle / Scale`, `DeployHatch.FixedScale`), layer hatch theo ⚙ (nét mảnh). Bỏ hỏi vật liệu cho
   hatch lạ. **Thay câu 4** (phần vật liệu): chỉ layer + nét theo quy chuẩn, hình hatch theo mẫu người dùng.
4. **"Cửa cùng model nhưng khác kích thước thì phải phân biệt mã ra … 800 và 900 … d1 và d2"** — `PartnerOpeningType.Sizes` (`PartnerSizeCode`), Core `PartnerOpeningCodes.Assign`:
   bề rộng nhiều ô nhất giữ mã mẫu, bề rộng khác lấy mã kế (D2, D3…); mã đã cấp giữ. Tính lại như nhau mỗi lần vẽ (`PartnerWalls`), lưu khi ghi thiết lập nền
   (`PartnerBaseStore.Write`). Mã ô cửa mang bề rộng `nen:o:<khóa>;<mẫu>|<rộng>` → mini panel hiện đúng mã. Block mẫu theo mã: `<Mã>_CUA_D2_MB`… Bề rộng làm tròn 10 mm khi lệch ≤ 2
   (`DoorSamples.RoundWidth`) cả mặt đứng.
5. **"Không thể bấm vào cửa trên mặt bằng (trích đoạn trong block)"** — nét cửa trong BẢN CHÉP block nền (và block mẫu mặt bằng) mang thẻ nguồn "opening" + mã ô cửa
   (`PartnerBaseReader.TagDoor`) → bấm cửa trên mặt bằng phòng mở mini panel cửa (đường bấm trong block có sẵn — `RoomDeployWatcher.NestedPick`). Khóa ô cửa CHUNG cho mọi khe của
   một bản chèn (`PartnerRooms.CanonicalKey` — hai mặt tường) → mặt bằng và mặt cắt cùng mã; sửa Riêng cũ theo khóa khe khác vẫn nhận.
6. **"Nét đứt mờ màu cam khi chọn làm lag — bỏ hết ở toàn bộ tool"** — `SelectionGlow.Enabled = false`, Host không khởi động `PanelGlowWatcher` (AGENTS.md mục 32 đã sửa).
- AI thử AutoCAD 2021 (bản chép file đối tác): mẫu mặt bằng → block `D1_MB`, `D2_MB`, `D3_MB` (900 / 800 / 1150); 86 nét cửa trong block nền mang mã ô cửa; mẫu mặt đứng có kính
  GOST_GLASS 45° tỉ lệ 10 → mặt cắt B giữ đúng mẫu hatch. CHƯA thử bằng chuột: bấm cửa trên mặt bằng phòng → panel; ô xem trước trên panel.

## Ghi chú lượt 30/11 (tối): kính, mã cam, xoay / lật, cửa sổ mặt bằng, chữ nhắc theo con trỏ, thư viện

- **Vật liệu Kính / gương** (người dùng: "thêm vật liệu kính vào mẫu của tool dùng hatch AR-RROOF, xoay 45 độ"): `MaterialDefinition.HatchAngle` (độ, `hatchAngle`), vật liệu `glass`
  (`ConstructionMaterials.Glass`, `standards/materials.json`). Bảng vật liệu CŨ của bản vẽ tự có thêm MỘT lần (`ProjectSettings.SeenMaterials` / `AddNewDefaultMaterials`); xóa đi thì không
  thêm lại. Góc hatch áp ở tường (`WallRenderer`), cột, hatch vật liệu của bộ triển khai; ⚙ Tiêu chuẩn giữ góc khi sửa dòng (chưa có ô sửa góc).
- **Tiêu đề mini panel cửa** = MÃ cửa đang chọn, chữ cam đậm (`QuickPanelWindow.SetHeader(…, accent: true)`) — thay "Mẫu D1_plan".
- **Xoay / lật mẫu** (người dùng: "bổ sung icon xoay / mirror cho các mặt của cửa, chọn nhầm hướng không phải pick lại"): dưới mỗi ô mẫu có ↔ Lật trái phải, ↕ Lật trên dưới
  (mặt bằng: Đổi phía mặt tường), ⟲ Xoay 90° (mặt đứng / mặt cắt) — Core `DoorSamples.Transformed` (`DoorSampleTransform`), patch `SampleTransform` / `DoorSampleRequest.Transform`.
  Lật trên dưới MẶT BẰNG (10/12 — "nút này làm cửa văng ra khỏi tường"; trước: lật quanh mặt tường → khuôn ra ngoài, cánh chui vào tường): có thân trong tường + phần ra phía
  mở → lật THÂN quanh giữa chính nó (đổi phía gờ khuôn), cánh / cung giữ; chỉ có thân (cửa sổ) → lật quanh giữa thân; cung cánh nằm phía trong tường hoặc mẫu nằm hẳn ngoài
  tường (nhận nhầm phía / lần lật cũ) → lật quanh mặt tường để trả về đúng phía (`DoorSamples.FlipPlan`).
- **Mặt bằng cửa sổ phóng to / lệch so với mặt cắt** — gốc: mẫu không có cung bị lấy "phía mở" = phía nhiều nét (chính thân cửa sổ) → thân bị coi là cánh, phóng đều + nằm ngoài
  tường. Nay `DoorSamples.SwingSide`: có cung → phía chứa cung; không cung → phía ÍT nét (thân mẫu trong bề dày tường). AI thử: mẫu không cung → nằm gọn trong tường, đúng 900.
- **Chữ nhắc theo con trỏ** khi quét mẫu / bấm góc bản lề (`TPArch.Cad.AutoCAD.CursorHint` — hình tạm cam, không cần Dynamic Input F12).
- **Thư viện (bước tiếp theo)**: hàng "Mẫu cửa" trên cả 2 mini panel có ô chọn mẫu đã lưu + nút Lưu. Dùng CHÍNH thư viện model cửa có sẵn (`DoorLibraryStore`, mẫu nằm trong
  `DoorModel.Style`); dịch vụ chung `IDoorLibraryService` (Abstractions, module Tường đăng ký `Services/DoorLibraryService`). Lưu: tên = mã + cỡ (trùng → "(2)"). Chọn mẫu thư viện →
  thay mọi mặt mẫu + vị trí trong tường của cửa (nền đối tác: patch `LibraryStyle`; cửa tool vẽ: `DoorSampleRequest.LibraryModelId`), theo Đồng bộ / Riêng như ô khác.
- CHƯA thử bằng chuột: nút xoay / lật, ô thư viện + nút Lưu, tiêu đề mã cam, chữ nhắc con trỏ (script không thấy). Còn: DV4 (block động, đọc lại BEDIT), ô sửa góc hatch ở ⚙.

## Ghi chú DV4 (30/11 — block động + đọc lại BEDIT; AI thử AutoCAD 2021)

AI tự quyết theo câu 2 ("mẫu là block động có tham số Rộng / Cao → đổi tham số") + "Hệ quả" ("đối tác sửa block bằng BEDIT → tool đọc lại"):
- **Mẫu là block động** (chỉ mặt đứng / mặt cắt) — **người dùng chốt 30/11 (ảnh thử): MẶC ĐỊNH quét nét thường như trước** (block, kể cả block động, bung thành nét); muốn lấy block
  động thì gõ / bấm từ khóa **D Block động** ngay ở lời nhắc quét (bấm lại = về nét thường; không nhớ sang lần sau — mặc định luôn là nét thường theo lời người dùng). Chế độ block
  động + vùng chọn chỉ có MỘT bản chèn block động → tool THỬ tăng từng tham số khoảng cách (giao dịch bị hủy, block người dùng
  không đổi), tham số làm khung bao rộng thêm = tham số rộng, cao thêm = tham số cao (không đoán theo tên) — Cad `Interop/DoorDynamicSamples.Measure`, dữ liệu Core
  `DoorSample.Dynamic` (`DoorSampleDynamic`: block, xoay, tỷ lệ ±, mọi tham số lúc chọn, tham số + tỉ lệ rộng / cao). Khi vẽ: block `…_CUA_<mã>_MD/MC` chứa CHÍNH block động đó,
  tham số = giá trị lúc chọn + (cỡ cửa − cỡ mẫu) / tỉ lệ (`DoorSamples.DynamicValues`), dời để góc dưới trái khung bao về gốc. Bản vẽ không có block động (thư viện sang bản vẽ
  khác) → vẽ nét đã bung + giãn như mẫu thường. Xoay / lật trên panel đổi tư thế block (xoay 90° đổi vai rộng ↔ cao). Mặt bằng chưa dùng block động (khung bản lề / vị trí trong
  tường) — vẫn giãn nét.
- **Đọc lại BEDIT**: mỗi lần tool vẽ nội dung block cửa theo mẫu → ghi `DoorBlockInfo` (mặt, mã cửa nguồn, cỡ, độ dời phần trong tường, vân tay nội dung) vào Extension Dictionary
  của định nghĩa (Cad `Interop/DoorBlockRecords`, khóa `TPA_DOORBLOCK`). Đóng Block Editor / REFEDIT (BCLOSE / REFCLOSE) → `EditSync.AfterBlockEdit` gửi lệnh
  `TPA_DOOR_BLOCK_SYNC` (theo sau, Ctrl+Z một lần) → block có vân tay khác → nét trong block (toạ độ block = hệ mẫu, đã đúng cỡ) thành mẫu mới cho mặt đó (Core
  `DoorSamples.FromBlock`; mặt bằng dời trả phần trong tường) → nền đối tác: kiểu / ô Riêng như ô mẫu trên panel; cửa tool vẽ: module Tường ghi qua `DoorSampleWriters`
  (`Services/OpeningSampleWriter`) → vẽ lại bộ triển khai (cửa cùng mã khác cỡ giãn từ mẫu mới). File đối tác gửi lại (đã sửa block ngoài phiên) → gõ `TPA_DOOR_BLOCK_SYNC`.
  Chữ / dim trong block bỏ qua như khi quét. Sửa trong block có block động lồng → đọc thành nét (mất liên kết block động). Đối tác sửa CHÍNH block động → AutoCAD tự cập nhật, tool
  không đọc lại (vân tay chỉ tính tên + tư thế bản chèn lồng).
- Block vẽ trước DV4: dấu nội dung thêm "dv4" → dựng lại MỘT lần để có thông tin (mặt bằng: dấu block nền `|dv4`).
- AI thử AutoCAD 2021 (bản chép file đối tác): quét block động `D1a_elevation` của đối tác cho D3 → "rộng = Distance, cao = Distance1"; block `DA_CUA_D3_MD` (900) và
  `DA_CUA_D2_MD` (800) chứa bản chèn block động đúng cỡ (hình: khuôn, cánh, bản lề, tay nắm). BEDIT `DA_CUA_D3_MD` thêm một nét → BCLOSE → lệnh tự chạy "đọc lại block cửa sửa tay:
  D3 mặt đứng — vẽ lại 2 bộ"; mặt đứng D3 có nét mới. CHƯA thử: cửa tool vẽ (module Tường), mặt cắt / mặt bằng sửa BEDIT, Ctrl+Z sau BCLOSE.

## Ghi chú ảnh thử DV4 (30/11)

- **Chữ nhắc theo con trỏ ra "?ng, Enter xong"** — gốc: chữ tạm dùng kiểu chữ hiện hành của file đối tác (font SHX không có chữ tiếng Việt → "?"), và nằm dưới phải con trỏ, đúng chỗ ô nhắc
  Dynamic Input của AutoCAD → bị che nửa đầu. Nay `CursorHint` dùng `SymbolTables.ReadableTextStyle` (kiểu hiện được tiếng Việt, thiếu thì tạo TPA_Arial) và đặt PHÍA TRÊN phải con trỏ.
- **"Muốn mặc định quét block thường như trước, khi nào muốn lấy block động thì thay đổi lựa chọn dưới command"** — từ khóa `D Block động` ở lời nhắc quét (mặt đứng / mặt cắt).

## Ghi chú 10/12 (tối): giữ chữ / ký hiệu, khoét hatch theo đố

Người dùng (ảnh cửa lùa có chữ "FIT", mũi tên ↔, hatch kính phủ qua đố): "quét chọn cửa thì giữ lại chữ và ký hiệu của người dùng"; "tự tính toán xóa hatch nằm chồng lên đố
cửa khi chọn cửa từ bản vẽ trong minitab". **Thay câu 3 phần "Chữ + dim bỏ qua"** cho Mặt đứng / Mặt cắt:

- **Giữ**: chữ (TEXT, MTEXT), thuộc tính hiện của block, leader / mleader (bung: nét + đầu mũi tên + chữ), solid 2D, đoạn polyline có bề rộng (mũi tên PLINE) → vùng tô đặc
  (`SOLID`, không hỏi vật liệu). Chữ = hình CHỮ của mẫu (`DoorSampleShape.Note`: tâm, cao, góc): không tính vào khung bao / dải mép, giãn cửa chỉ dời chỗ (cỡ chữ giữ), lật
  ngang / dọc vẫn đọc xuôi, xoay 90° xoay theo. Block cửa vẽ chữ layer chữ ⚙ (nhiều dòng → MTEXT); cửa nhìn từ phía kia mà mẫu có chữ → block riêng hậu tố `_L` lật sẵn
  nét (chữ không ngược), BEDIT block đó đọc ngược lật trả (`DoorBlockInfo.Mirror`).
- **Vẫn bỏ**: dim (số đo sai khi cửa giãn), bảng; chữ trên mẫu Mặt bằng; ký hiệu cửa của đối tác (chuẩn hóa xref, nền đối tác) chỉ lấy nét như cũ.
- **Khoét hatch** (`DoorSamples.ClipHatches`, chỉ MD / MC lúc quét chọn): hai đoạn thẳng đứng (hoặc ngang) song song cách nhau ≤ 150 mm (`MaxBand` — cùng ngưỡng dải khuôn / đố
  khi giãn) có phần chồng nhau = một dải đố / khung; thêm ô góc nơi dải đứng gặp dải ngang. Hatch (trừ tô đặc) trừ mọi dải → ô kính tách theo đố. Trừ không dựng trọn → giữ
  hatch; phủ hết → bỏ. Mẫu đã chọn trước đây không tự khoét — chọn mẫu lại.
- **Tốc độ** (người dùng 10/12: "cửa có hatch … xử lý quá nặng, load quá lâu"): dải = HỢP các dải đã gộp thành ít chữ nhật rời nhau (lưới nén toạ độ, cộng dồn 2 chiều); cặp nét
  có nét ở giữa chạy suốt phần chồng thì bỏ (khung N nét song song → N − 1 dải, không N² / 2). Đo: khung 10 nét 78 s → 2 ms, 40 nét 26 ms. Hatch hẹp ≤ 150 mm (hatch tiết diện
  khung / đố của người dùng) không khoét.

## Kéo cửa từ ô mẫu (14/12)

Người dùng: "phát triển chức năng nhấn giữ vào hình minh họa cửa trên minitab có thể kéo được block cửa tự do ra, cửa này vẫn đúng là cửa của mã đó, chọn vào vẫn hiện minitab
đồng bộ, khi sửa block cửa này thì các cửa cùng mã sẽ thay đổi theo". Hỏi 3 câu:

1. **Kéo từ ô nào ra cái gì** → "kéo từ mb thì ra cửa mb, kéo mđ ra mđ, kéo mc ra mc". Ô Mặt bằng → cửa tự do mặt bằng (block ký hiệu `…_CUA_<mã>_<băm>` như cửa trên
   tường, đếm vào Tag cửa / bảng cửa / xref). Ô Mặt đứng / Mặt cắt → bản chèn CÙNG block mẫu `…_CUA_<mã>_MD / _MC` của hình triển khai / bảng cửa (chỉ là hình vẽ, KHÔNG đếm).
   Ô trống (chưa có mẫu mặt đó) → không kéo được (bấm để quét mẫu như cũ).
2. **Thả thế nào** → "Thả rồi bấm điểm đặt": nhả chuột ngoài panel → lệnh `TPA_DOOR_DRAG`, cửa theo con trỏ, bấm chỗ đặt; X xoay 90°, L lật; bấm nhiều chỗ; Space / Enter xong,
   Esc thôi (cửa đã đặt giữ). Mặt bằng: góc như cửa gốc; mặt đứng / mặt cắt: đứng thẳng theo UCS. Một lệnh = một bước UNDO. Xong → chọn sẵn cửa vừa đặt (mini panel của nó).
3. **"Sửa block" là gì** → BEDIT / REFEDIT nét trong block: đóng Block Editor → `TPA_DOOR_BLOCK_SYNC` đọc lại thành mẫu mặt đó của mã → mọi cửa cùng mã (trên tường, tự do, kéo
   ra) vẽ lại. Cửa Riêng giữ nguyên.

Hệ quả (AI tự quyết):

- Dữ liệu: `FreeDoor.View` ("" mặt bằng, "md", "mc"; dữ liệu cũ = mặt bằng). Đường đếm (`FreeDoorEntities.PlacedWall`, xref, bảng cửa) chỉ lấy mặt bằng; đường vẽ lại (đồng bộ
  mẫu, sửa kiểu) lấy cả hình mặt đứng / mặt cắt — cửa kéo ra mặt nào cũng Đồng bộ theo mã.
- Block ký hiệu mặt bằng (nét, không phải block thư viện) ghi `DoorBlockInfo` có **khung mẫu** (gốc bản lề, trục dọc ô cửa, trục ra phía mở, dày) + vân tay nội dung → BEDIT đọc
  ngược qua khung (Core `DoorSamples.FromPlanBlock`; lật / xoay / bản lề / phía mở đều đúng). Block cũ được ghi khung lần đầu tool vẽ lại nó.
- Block mẫu ghi mã cửa NGUỒN thật; cửa nguồn đã bị xóa → lấy cửa khác còn dùng chính block đó.
- Lật hình mặt đứng / mặt cắt trên mini panel = MIRROR bản chèn qua trục đứng giữa hình (dữ liệu giữ).
- Kéo = nhấn giữ rồi rê quá 2 lần ngưỡng kéo của Windows (con trỏ 4 chiều); rê ít hơn = bấm (quét mẫu như cũ). Nhả NGOÀI khung panel (kể cả trên palette / ribbon) là
  bắt đầu lệnh đặt — Esc thoát nếu nhả nhầm.
- Giới hạn: block ký hiệu dùng chung của hai cửa đối xứng nhau mang khung của một cửa; block ký hiệu cũ sau khi đọc lại thành block mồ côi (PURGE được); cửa dùng block thư viện /
  block động không có khung (BEDIT block thư viện như cũ). Kéo ô mặt bằng của cửa chưa có mẫu mặt bằng → ký hiệu thông số (như cửa trên tường). Lật hình mặt đứng / mặt cắt
  có CHỮ trong mẫu → chữ ngược (chưa dùng block lật sẵn `_L` như hình triển khai). Bản TP-Arch trước 14/12 mở file có hình mặt đứng / mặt cắt kéo ra sẽ coi chúng là cửa mặt
  bằng (trường `view` mới, dữ liệu cũ vẫn đọc đúng). Chỉ kéo ra Model (đang ở không gian giấy → báo). Block MĐ / MC cùng nội dung đã có (hình triển khai tỷ lệ khác) → dùng nguyên.

## Kéo cửa từ mọi nơi (14/12, lượt sau)

Người dùng: "nâng cấp phần đặt cửa có thể lấy cửa từ bất cứ chỗ nào, hiện tại chỉ có thể kéo cửa từ bên trong file xref". Hỏi 2 câu:

1. **Lấy từ đâu** → "cửa đã chuẩn hóa của xref, trong block, cửa chuẩn hóa trong file làm việc bình thường, cửa trên hình triển khai, các cửa này cùng 1 mã thì là 1 block
   duy nhất được coppy ra, chứ không phải là block khác nhau".
2. **Kéo cửa xref ra file tổng thì nó thuộc đâu** → "File tổng, nối mã 2 chiều": cửa kéo ra là cửa tự do của FILE TỔNG, mang kiểu cùng mã với cửa xref. Sửa kiểu ở xref
   → file tổng theo; sửa kiểu ở file tổng → ghi chờ cho xref (bấm "Cập nhật xref" mới ghi vào file xref, như sửa cửa xref từ file tổng).

Hệ quả (AI tự quyết):

- **Cửa trong block** (block người dùng đóng, block nhóm / đối tác — không phải hình triển khai): bấm block ngay chỗ cửa (thân tường quanh ô cửa, ký hiệu, vùng cánh mở) →
  mini panel Cửa của cửa đó (Core dữ liệu của tường trong block, dò sâu 3 cấp). Sửa trên panel = sửa cửa trong block (tường trong block vẽ lại). Panel giữ khi vùng chọn vẫn là
  block đó. Nút Dời tắt (báo "mở block để dời"). Kéo ô mẫu ra = cùng block `…_CUA_<mã>_<băm>` với cửa trong block; góc theo bản chèn block (xoay / lật).
- **Cửa trên hình triển khai** (mặt bằng phòng, mặt cắt): bấm cửa → panel Cửa của cửa NGUỒN trong mô hình (Model hoặc block) — kéo / sửa như bấm cửa gốc. Cửa nguồn nằm trong
  xref → như cũ (panel cửa xref).
- **Cửa xref**: panel cửa xref có kéo được (trước chỉ cửa trong file). Lúc kéo: kiểu cùng mã trong file tổng được tạo / cập nhật theo cửa xref (Core
  `XrefDoorLinks.Resolve`: cùng mã kiểu → kiểu đó, khác → thêm kiểu mang đúng mã kiểu của xref) rồi mới đặt; mọi cửa file tổng cùng kiểu vẽ lại theo. Cửa xref Riêng → kéo ra
  theo thông số của nó, không đụng kiểu.
- **Nối 2 chiều**: xref → file tổng dùng đường sẵn có (sửa cửa xref từ file tổng → kiểu + cửa file tổng cùng kiểu đổi, kể cả cửa kéo ra). File tổng → xref: lưu kiểu cửa
  (`DoorTypeStore.Write`) so kiểu cũ / mới; kiểu đổi mà xref đang dùng → ghi chờ một mục "cả kiểu" cho xref đó (`XrefDoorLinks.RecordTypeChanges`, bảng chờ `TPA_XREF_NORMALIZE`)
  + thông báo có nút "Cập nhật xref". Trước khi bấm, file tổng đã hiện cửa xref theo số mới (đọc xref áp chờ). Ghi chờ CHỈ thông số vừa đổi (`XrefDoorLinks.Changes` — đổi cao không
  kéo rộng / mẫu của file tổng sang xref). Kéo cửa xref làm kiểu cùng mã của file tổng đổi theo xref → dòng lệnh báo "kiểu … lấy theo cửa xref — n cửa cùng kiểu trong file đổi theo".
- **Cùng mã = một block, cả trong block thường**: sửa kiểu (panel Đồng bộ, bảng kiểu cửa, quét / xóa mẫu, BEDIT đọc lại, sửa cửa xref) đổi cả cửa cùng kiểu nằm trong block người dùng
  (`NestedDoors.BlockWalls` / `BlockFreeDoors`; block vô danh — hình trích đoạn / kịch bản chép — không đụng); bản chèn block vẽ lại ngay (`GroupBlockSpaces.RefreshChain`).
- Dò cửa khi bấm block dùng chỉ mục mỗi block (đối tượng có dữ liệu tool; dựng lại khi danh sách đối tượng của block đổi) — bấm block thư viện / block lớn không mở lại từng nét.
- Cửa đối tác thô (chưa chuẩn hóa) không kéo được — chuẩn hóa trước.

Giới hạn: cửa trên tường lật bản lề dùng block hình đối xứng (khác băm — như trước; BEDIT vẫn đồng bộ cả mã). Kéo từ cửa xref không tính lật của bản chèn xref (MIRROR xref).
Cửa trong block không dời được bằng panel (mở block / REFEDIT để dời). Hình mặt đứng / mặt cắt kéo ra mà kiểu đã xóa mẫu mặt đó → giữ hình cũ (báo).

## Cửa vẽ rời trên mặt cắt / mặt đứng (25/12)

Cửa đặt thẳng trên mặt cắt, mặt đứng (spec `docs/specs/ui/draw-any-view.md` mục 9) dùng đúng mẫu MC / MĐ và vị trí **Trong tường** của mã cửa, cùng block `…_CUA_<mã>_MC / _MD` với hình triển khai. Đổi mẫu ở cửa mặt bằng hoặc
BEDIT block thì các cửa này đổi theo (`SectionDoors`), kể cả khi trên mặt bằng không còn cửa nào của mã đó. Không đếm vào bảng cửa. Bật / tắt chỗ canh riêng từng cửa bằng ba nút trên bảng nhỏ của nó.

## Chưa chốt / để sau

- Nút "Mẫu phía kia" (câu 6).
- Thống kê cửa dùng ảnh mặt đứng mẫu.
