# Tường nét rời: polyline kín + hatch theo vật liệu (W1–W5, ADR-0021)

Người dùng (10/11): "tường vẽ ra từ tool sẽ là nét polyline kín và hatch, để người dùng không có tool vẫn có thể chỉnh tường dễ dàng chứ không phải là tường block
att như hiện tại rất khó điều chỉnh cho người không dùng tool". Thay block tường `TPA_TUONG_…` của I4 (spec `interop/README.md` "Ghi chú I4").

## Người dùng chốt (hỏi từng câu 10/11)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Mỗi tường gồm nét gì | **Mỗi lớp cấu tạo một polyline kín + hatch liên kết** (associative) trên layer của lớp; nét tim = line riêng |
| 2 | Đối tác kéo grip polyline rồi gửi lại | **Hiểu lại thành tường**: dải song song → tính lại tim / dài / bề dày, vẽ lại trát + góc + cửa; hình lạ → giữ hình, báo tab Thay đổi |
| 3 | Chỗ tường nối nhau | **Gộp tường cùng vật liệu** thành một polyline / hatch (không đường nối) |
| 4 | Vùng gộp bị sửa | **Dò cạnh → tường**: mỗi cạnh vùng nhớ là mặt / đầu tường nào; dời cạnh → mặt tường đó dời; kéo cạnh đầu → tường dài ra; cạnh lạ → báo |
| 5 | Thông số (mã kiểu, cao, cao độ chân) | **Chỉ sửa bằng tool** — đối tác chỉ sửa hình |

## Hình vẽ ra trên bản vẽ

```
Tầng 1, 3 tường gạch T220 trát 2 mặt nối chữ U:

  ┌──────────────────────────────┐   polyline TRÁT NGOÀI (vùng gộp) + hatch trát      layer finish-outer
  │┌────────────────────────────┐│   polyline LÕI GẠCH (vùng gộp 3 tường) + hatch gạch layer wall-edge / hatch layer wall-hatch
  ││╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲╲││
  ││╲╲╲┌──────────────────────┐╲╲││
  ││╲╲╲│                      │╲╲││   polyline TRÁT TRONG (vùng gộp) + hatch trát       layer finish-inner
  └┘───┘                      └──┘┘
   - - - - tim T1 - - - -  (line / polyline riêng mỗi tường, layer tim — mang dữ liệu BIM)
```

- **Nét tim** (mỗi tường một nét, theo đường vẽ có cung): envelope `tpa.wall` (không đổi schema) + vân tay kind `wall`, BimId = mã tường. Layer `LayerIds.WallAxis`.
  Là "đối tượng BIM" của tường: COPY nét tim = tường mới (`WallObjects.MakeCopy` như I4), ERASE = xóa tường, MOVE / ROTATE / MIRROR = dời tường (`WallTransform`).
- **Vùng gộp** (mỗi lớp cấu tạo × vật liệu × layer × mẫu hatch, mỗi nhóm tường chạm nhau trên cùng tầng / không gian): polyline kín biên ngoài + polyline kín mỗi lỗ,
  layer của lớp; **hatch liên kết** các polyline đó (mẫu / tỉ lệ / góc theo vật liệu, mật độ ADR-0018). Envelope mới `tpa.wallregion` trên polyline biên ngoài:
  mã các tường trong vùng, **bảng cạnh** (mỗi đoạn: mã tường, vai trò `left | right | start | end | join`, lớp), vân tay hình lúc vẽ. Polyline lỗ + hatch có
  XData trỏ về vùng. Vân tay kind `wallregion` (không phải đối tượng BIM riêng — đối tác sửa vùng = sửa các tường của nó).
- **Cửa**: block cửa riêng như I3 (không đổi); vùng gộp khoét chỗ cửa (biên đi vòng qua lỗ mở).
- **Nét trát trên / dưới, ký hiệu đầu tường…** có trong block cũ: theo lớp tương ứng (polyline vùng của lớp đó).

## Gộp vùng (Core — W1)

1. Mỗi tường → đa giác từng lớp sau khi làm sạch góc (`WallGeometry` + `WallJoiner` hiện có — đã cho đa giác không chồng nhau, chỉ chạm cạnh).
2. Nhóm theo khóa (tầng, lớp / vật liệu, layer, mẫu hatch) → gộp các đa giác chạm cạnh: chia cung thành đoạn, cắt cạnh tại đỉnh của đa giác khác nằm trên nó (chữ T),
   bỏ các cặp cạnh trùng ngược chiều, nối cạnh còn lại thành vòng (vòng ngoài ngược chiều kim đồng hồ, lỗ cùng chiều), gộp đoạn thẳng liền thẳng hàng, `ArcFit` gộp
   lại thành cung. Mỗi đoạn kết quả giữ nguồn (mã tường + vai trò) → bảng cạnh. Không thêm thư viện (ADR-0004).
3. Thuần, có test: chữ L, T, X, U kín (có lỗ), tường cong, hai vật liệu gặp nhau (hai vùng chung biên), cửa khoét, tường đơn.

## Hiểu lại sửa của đối tác / sửa bằng lệnh AutoCAD (Core — W1, nối vào EditSync W4)

So hình vùng hiện tại với bảng cạnh lúc vẽ (vân tay khác = có sửa):

| Đối tác làm | Tool hiểu |
| --- | --- |
| Kéo grip / STRETCH cạnh mặt tường song song d | Mặt đó dời d. Cả hai mặt cùng dời → tường dời (tim theo). Một mặt → bề dày mới → kiểu tường cùng cấu tạo có bề dày đó; không có → báo "chưa có kiểu dày X" |
| Kéo cạnh đầu tường dọc tim | Tường dài / ngắn lại (cửa giữ vị trí từ đầu kia như grip R2e) |
| MOVE / ROTATE cả vùng | Mọi tường trong vùng dời / xoay theo |
| MOVE / COPY / ERASE nét tim | Dời / chép / xóa tường (như block tường I4) |
| ERASE vùng | Không xóa tường (vùng vẽ lại) — muốn xóa tường thì xóa nét tim; báo một lần ở tab Thay đổi |
| Thêm đỉnh, cạnh xiên, răng cưa, cạnh không khớp mặt nào | GIỮ hình đối tác (không vẽ đè), mục "chưa hiểu" ở tab Thay đổi: Áp (vẽ lại theo dữ liệu) / Bỏ qua |
| Polyline kín mới vẽ tay trên layer tường | Nhận nuôi "nét CAD → tường" (I8b) như hiện có |

Sau khi hiểu: cập nhật `tpa.wall`, tự trim (`AutoJoin`), vẽ lại các vùng chứa tường đó + cửa + thống kê. Một lệnh = một bước UNDO (như EditSync hiện có).

## Người dùng tool

- Bấm vùng gộp / hatch / nét tim → chọn **tường gần chỗ bấm nhất** (PointMonitor như chọn cửa) → mini panel tường, dim tạm, grip như R2b / R2e / R2f. Grip tool đặt
  trên **nét tim** (đầu / góc / tâm cửa); grip gốc của polyline vùng để nguyên (kéo bằng grip gốc = như đối tác sửa → hiểu lại ở trên).
- Lệnh F1 / CHA1 / TR1 / EX1 / O1 / CO1 / AR1 / BR1 / J1 / X1: chọn tường bằng cách bấm vùng / hatch / tim → tường gần chỗ bấm.
- Mặt cắt, trích đoạn, kịch bản, 3D, triển khai phòng, thống kê, khối lượng: đọc `tpa.wall` từ nét tim (bỏ đọc block tường). Trích đoạn / kịch bản chép vùng + hatch
  + tim như nét thường (lọc theo vùng chép).

## Chuyển đổi

Tường block cũ (`*U` / `TPA_TUONG_…`) → lần vẽ lại đầu (sửa tường, ⟳, `TPA_WALL_REGEN`, mở bản vẽ rồi lệnh bất kỳ đụng tường): xóa block reference, tạo nét tim
(chép envelope + vân tay) + vẽ vùng; dọn định nghĩa block không ai dùng. Không đổi `tpa.wall`.

## Chặng

| Chặng | Nội dung | Nghiệm thu |
| --- | --- | --- |
| W1 | Core: gộp vùng theo vật liệu + bảng cạnh (`WallRegions`), hiểu lại vùng sửa (`WallRegionEdits`), test đủ hình (L, T, X, U, cong, 2 vật liệu, cửa) | `dotnet test` xanh |
| W2 | Vẽ: nét tim mang dữ liệu + vùng + hatch liên kết (`WallRenderer`), đọc tường từ nét tim (`WallReader` / `WallSelection`), chuyển tường cũ; các module đọc tường (mặt cắt, trích đoạn, kịch bản, 3D, triển khai, thống kê) | Bản vẽ cũ ⟳ → tường thành polyline + hatch, mọi bản vẽ phụ đúng như trước |
| W3 | Chọn / mini panel / dim tạm / grip trên nét tim; lệnh sửa tường chọn bằng vùng / hatch / tim | Mọi thao tác tường của tool như trước |
| W4 | Hiểu lại sửa bằng lệnh AutoCAD + file đối tác (EditSync, bộ áp, tab Thay đổi "chưa hiểu") | Kéo grip polyline / STRETCH / MOVE → tường BIM đúng hình mới |
| W5 | Dọn I4 (thuộc tính tường, block tường), tài liệu, mục F | — |

## Ghi chú W1–W3 (đã code 10/11, người dùng duyệt "làm tới W3 rồi test")

- **Core** `Walls/WallRegions.cs` (`Build`, `KeyOf`, `PieceOf`, vai trò cạnh), `WallRegionEdits.cs` (`Interpret` — dùng ở W4), `WallRegionStorage.cs` (`tpa.wallregion`).
  Test `WallRegionTests` (15). Ở chỗ chuyển tường thẳng hàng (đầu tường a nối mặt tường b) GIỮ đỉnh — mỗi cạnh một nguồn.
- **Cad** `Walls/WallEntities.cs`: đọc tường từ nét tim (mốc XData 1010 / 1011 → phép dời / xoay / lật) hoặc block cũ; `InSpace` cho mọi module; thẻ XData vùng
  `TPA_VUNG_TUONG` (tầng, khóa, vai trò outer / hole / hatch / finish, mã tường). `Fingerprints.Stamp(Entity…)`; `EditSync` theo dõi cả nét tim (chỉ Curve có XData
  `TPA_TUONG`). `SelectionCensus` / `ScenarioViews` coi vùng gộp là Tường.
- **Module Tường** `WallRenderer` viết lại: nét tim (`Create` / `Update` đổi đỉnh giữ handle / `Erase`), cửa I3 không đổi (chủ = handle nét tim), `FlushRegions`
  cuối mỗi lệnh dựng lại theo (không gian, tầng): xóa vùng cũ (hatch trước), chuyển block tường cũ cùng tầng (`Replaced` cũ → mới, phiên sửa đổi theo), gộp,
  vẽ polyline biên / lỗ (layer mép) + hatch liên kết (layer hatch, dưới cùng) + nét trát rời. `TouchSpace` khi nét tim bị ERASE bằng lệnh AutoCAD.
  `WallSelection` (nét tim / vùng / hatch / nét trát → tường; bấm = tường gần điểm bấm), `WallSelectionWatcher` (con trỏ), grip overrule cả Polyline (nét tim),
  `KeepCarrierSelection` sau sửa nhanh / grip, lệnh nét CAD → tường bỏ qua nét của tool. Các module đọc tường (sàn, phòng, lanh tô, mặt cắt, dim, triển khai) nhận nét tim.
- Thử AutoCAD 2021 (kịch bản): 5 block tường → 5 nét tim, 10 vùng + 10 hatch liên kết, 35 nét trát, 5 cửa giữ; vẽ lại lần 2 không thừa; MOVE nét tim 3000 + đồng bộ →
  tường giữ chỗ mới, vùng tách đúng.
- **Chưa (W4 / W5)**: đọc lại vùng gộp / hatch bị kéo grip / STRETCH (hiện vẽ lại theo dữ liệu ở lần sửa sau — ghi F 822); lớp trát chưa thành polyline kín + hatch
  (vẫn nét rời như trước, trát vốn không hatch); bộ áp đối tác cho tường nét rời (quét vân tay nét tim); sửa đỉnh nét tim bằng PEDIT / Properties chưa đọc lại; dọn code I4.

## Ghi chú W4 (đã code 11/11 — sửa bằng lệnh AutoCAD trong phiên)

- **Core** `WallRegionEdits` thêm: `Drawn` (vòng như tool vẽ — `ArcFit.Compress` gom cung, giữ nguồn từng đỉnh), `InterpretDrawn` (so cả bulge; vòng có cung chỉ hiểu
  dời / xoay cả vòng), dời / xoay cả vòng (`Moved` + `Map`). Mặt tường: MỌI cạnh cùng nguồn phải dời bằng nhau (cạnh không dời = 0) — mặt bị chữ T / cột chia mà chỉ
  kéo một đoạn → không hiểu. `WallRegionApply.Apply` (vùng + polyline hiện tại + tường → bản sao tường đã sửa): dời / xoay cả vùng → `WallTransform`; một mặt dời →
  bề dày mới, tim giữa hai mặt (`Justification = Center`), kiểu cùng vật liệu có bề dày đó (`WallTypeRules.Match`), không có → tường thành **thông số riêng** + ghi chú
  "chưa có kiểu dày X"; hai mặt dời bằng nhau → tường dời ngang; cạnh đầu tường → `WallGripRules.MoveVertex` (cửa giữ chỗ, như grip R2e); cạnh má cửa / chỗ nối, mặt
  chạm nhau, kết quả không hợp lệ (`WallValidator`) → không hiểu. Tường còn mảnh ở vùng KHÔNG bị sửa (cửa / cột chia tường thành nhiều vùng — tham số `shared`):
  dời / đổi mặt → không hiểu, kéo đầu thì được. `SameResult`: một tường ở nhiều vùng cùng bị sửa (STRETCH qua cửa, dời cả tầng) — các vùng phải cho cùng kết quả
  (lệch số &lt; 0,001), khác → không hiểu. Test `WallRegionApplyTests` (17).
- **Cad** thẻ vòng `TPA_VUNG_TUONG` thêm handle chính nó + handle biên ngoài + số thứ tự vòng (`WallEntities.TagRegion` / `RegionLoopTag`): COPY giữ chuỗi handle cũ →
  nhận ra bản sao. `EditSync.Mark` theo dõi cả vòng vùng (bỏ qua ngay khi lệnh TPA_ đang chạy, trước khi đọc XData). `CarrierMap` coi phép biến đổi không cứng
  (STRETCH bắt một phần mốc 1011, SCALE) là "không dời".
- **Module Tường** `Services/WallRegionScanner` (chỉ Model / Layout): vòng bị ERASE → vẽ lại; bản COPY → bỏ (vẽ lại); vòng bị sửa → `RegionState` (dữ liệu vùng, polyline
  từng vòng, vùng láng giềng cùng tầng). `TPA_OPENING_SYNC(_AUTO)` bước 0 `SyncRegions`: nét tim của tường trong vùng cũng dời / chép → theo nét tim (vẽ lại vùng);
  tính mọi vùng rồi mới áp; vùng không áp được (không hiểu / xung đột / nét tim dời) → vùng khác đổi CÙNG tường đó cũng không áp (lặp tới khi ổn định — một mảnh
  không được dời cả tường làm mất hình mảnh kia); hiểu → tường cập nhật + vẽ lại + tự trim; **không hiểu → GIỮ hình người dùng vẽ** (`WallRenderer.Keep`: lệnh đó không
  dựng lại tầng trừ khi tầng phải vẽ lại — tường đổi, vùng bị xóa / chép, nét tim bị xóa (`TouchLevel`, `TouchSpace(force)`); cảnh báo nói đúng giữ hay đã vẽ lại) +
  cảnh báo (thông báo nhỏ + dòng lệnh); lần sau tường tầng đó được vẽ lại (sửa tường, ⟳ Vẽ lại tường) → vùng về theo dữ liệu.
- Thử AutoCAD 2021 (kịch bản): tường mới không cửa — đẩy mặt 50 → dày 80 → 130, tim giữa, ghi chú "chưa có kiểu dày 130"; MOVE vùng 1000 → tường dời 1000; MOVE
  mọi vùng của tầng 500 → mọi nét tim dời đúng 500 (cột đứng yên nên tường cắt ở mặt cột cũ — đúng); mảnh tường bị cửa chia: MOVE / đẩy mặt / ROTATE → giữ hình +
  cảnh báo; ERASE / COPY vùng → vẽ lại; kéo lệch một đỉnh → giữ hình qua hai lần đồng bộ; ⟳ Vẽ lại tường → về theo dữ liệu.
- Người dùng thử OK 11/11 (F 826–833). Một tường bị cửa chia thành nhiều vùng: muốn dời / đổi dày phải sửa CẢ các vùng (hoặc dùng tool / nét tim).

## Ghi chú W4b (đã code 11/11 — file đối tác gửi lại)

Người dùng chốt 11/11 (hỏi từng câu):
1. **Mỗi tường một dòng** ở bảng Thay đổi: "Tường (T1) — Dày: 80 → 130 (kiểu T130 / thông số riêng)", "Dài", "Vị trí: dời …", "Góc xoay" — áp từng tường được. Vùng
   không hiểu → một dòng "Vùng tường (tên tường) — Chưa hiểu: lý do".
2. **"Áp hết" gồm cả dòng chưa hiểu**: quét file đang mở → vẽ lại vùng theo tường (bỏ hình đã sửa); quét file đối tác → tường của bạn giữ nguyên (không có gì để áp).
   Không chọn dòng đó = giữ hình (file đang mở).

Cách làm:
- **Nét tim** có vân tay từ W2 → `Fingerprints.ScanModel` quét cả nét tim (`CaptureCarrier`: vị trí / góc / lật suy từ mốc XData 1010 / 1011) → MOVE / ROTATE / MIRROR /
  COPY / ERASE nét tim thành dòng "Tường" như block tường I4 (bộ áp `WallPartnerApplier` có sẵn: `WallSync.ApplyPose`); mục lục `TPA_INDEX` có nét tim → biết tường bị xóa.
- **Vùng gộp** không có vân tay → nguồn thay đổi thêm `IPartnerChangeSource` (`PartnerChangeSources`, lớp Cad; module Đối tác gọi trong `Scan` / `ScanSelf`) — module Tường
  cài `WallRegionPartnerSource`: `WallRegionScanner.Find` trên bản vẽ đó → `WallRegionApply` (tường đọc từ nét tim trong CHÍNH file đó = lúc gửi) → Core
  `WallRegionBatch.Decide` (chung với `TPA_OPENING_SYNC`: không hiểu / xung đột / chặn lan) → dòng tường (`PartnerChange.Payload` = `WallRegionPatch` trước / sau) hoặc
  dòng "Vùng tường" (`BimKinds.WallRegion`). Tường có nét tim cũng dời / chép → bỏ dòng vùng (dòng nét tim lo).
- **Ghép với file của bạn** (`Resolve`): tường theo mã; không còn → xung đột; dữ liệu tường của bạn khác lúc gửi (`WallRegionChanges.SameShape`) → xung đột "Bạn cũng đã sửa
  tường này sau khi gửi" (không tự áp — nguyên tắc 4 ADR-0011).
- **Áp** dòng tường: `WallRegionChanges.Merge` (hình đối tác + mã / liên kết cửa của bạn) → kiểm tra hợp lệ → vẽ lại + tự trim các tường cùng không gian
  (`WallCommands.JoinChanges`) → kiểm tra còn đọc được. Dòng "Vùng tường" (file đang mở): `TouchLevel` → vẽ lại vùng của tầng.
- **File đang mở**: vòng bị ERASE không còn trong file đã lưu → tường (nét tim không dời) không thuộc vùng nào của tầng = vùng bị xóa → một dòng mỗi tầng; nét tim bị xóa →
  vẽ lại vùng các tầng có vùng chứa tường đó (`WallRegionScanner.LevelsOf`, mọi Model / Layout). Xung đột so TOÀN BỘ dữ liệu tường của bạn với lúc gửi (trừ chỗ
  nối / handle cửa) — bạn thêm cửa, đổi cao / kiểu sau khi gửi → không tự áp.
- Thử AutoCAD 2021 (kịch bản + UI Automation bấm bảng): quét file đang mở — đẩy mặt + kéo lệch → 2 dòng, Áp hết → dày 130 + vùng lệch vẽ lại; quét file đối tác (SAVEAS
  bản đối tác, sửa, lưu; UNDO về trước khi sửa, SAVEAS bản của tôi) — MOVE nét tim 300 + đẩy mặt + kéo lệch → 3 dòng, Áp hết → tường dời 300, dày 130, tường kia giữ.
- **Chưa (W5)**: sửa đỉnh nét tim (PEDIT / grip trên nét tim của đối tác), lớp trát thành polyline kín, dọn I4.

## Ghi chú W5 (người dùng chốt 11/11 — "làm w5")

Người dùng chốt (hỏi từng câu):
1. **Lớp trát = vùng kín, KHÔNG hatch** — polyline kín gộp theo loại trát (trong / ngoài) như lõi tường; bản vẽ nhìn như hiện nay; đối tác kéo grip mặt trát → tool hiểu
   thành đổi bề dày trát.
2. **Sửa đỉnh nét tim** (grip / PEDIT / Properties bằng AutoCAD thường) → **nét tim mới = đường vẽ tường** (kể cả thêm / bớt đỉnh, cung); cửa giữ đúng chỗ trên bản
   vẽ (chiếu lên nét mới, như grip R2e); cửa rời khỏi thân tường / tường không hợp lệ → trả nét tim về như cũ + báo.

Chia hai phần (phần trát lớn — dựng dải trát cho mọi trường hợp góc / chữ T / cửa vữa bọc má / đầu tường bọc vữa / bo góc + đọc lại):

### W5a (đã code 11/11)
- Core `WallAxisEdits` (`Drawn` = nét tim như tool vẽ, `Apply`): nét tim vẽ ở đường TIM (đường vẽ lệch `CenterOffset`) → đường vẽ = nét tim lệch ngược (đoạn thẳng);
  tường cong vẽ lệch tim → chuyển thành vẽ từ tim (hình không đổi, có ghi chú). Tâm cửa trên đường tim cũ chiếu lên đường mới; lệch quá nửa bề dày → không áp. Chỗ nối giữ
  nguyên — tự trim tính lại (như grip). Test `WallAxisEditsTests` (10).
- Nhận ra SỬA ĐỈNH (`WallAxisEdits.Matches`, Cad `WallEntities.VertexEdit`): so nét tim với nét tim tool vẽ từ dữ liệu GỐC (chưa gộp phép dời) qua phép dời / xoay / lật của mốc
  — MOVE / ROTATE / MIRROR (giữ thứ tự đỉnh, đổi dấu bulge) / REVERSE / tường kín bắt đầu ở đỉnh khác KHÔNG tính; SCALE → không áp ("tường không co giãn được"),
  trả về như cũ; STRETCH bắt cả mốc → đọc trên dữ liệu gốc (cửa ở chỗ cũ). Vân tay nét tim bị sửa đỉnh không báo dời (tránh hai dòng một tường).
- Trong phiên: `TPA_OPENING_SYNC` bước 0b (sau vùng gộp — STRETCH bắt cả hai thì vùng áp trước) + `OpeningRefScanner.AxisEdit` / `NeedsSync`; lỗi → vẽ lại (nét tim về
  như cũ) + báo. `WallEntities.CarrierVertices`.
- File đối tác / file đang mở: `WallRegionPartnerSource` đọc nét tim bị sửa đỉnh TRƯỚC vùng → dòng tường "Dài / Đường vẽ: 2 → 3 đỉnh…" (`Payload` như W4b); không áp được
  → dòng "Chưa hiểu" (áp = vẽ lại tường theo dữ liệu). Vùng của tường đó bỏ dòng riêng.
- Dọn I4: bỏ `WallObjects.BlockName` / `AttributeValues` / `WallAttributeTags`, `WallSync.ApplyAttributes` (+ test). Block tường CŨ chưa chuyển bị sửa thuộc tính → không áp
  (ADR-0021: thông số chỉ sửa bằng tool): đồng bộ vẽ lại (chuyển sang nét rời) + báo; bộ áp đối tác bỏ qua + báo. Nhận ra block `TPA_TUONG_…` cũ vẫn giữ (chuyển đổi).
- Thử AutoCAD 2021 (kịch bản): đồng bộ tay ngay sau ⟳ không báo sai tường nào; kéo đỉnh cuối 6000 → 7000, thêm đỉnh (gấp khúc), dồn đỉnh về một điểm (trả về + báo);
  quét file đối tác có nét tim bị kéo đỉnh → dòng "Dài: 6000 → 7000", Áp hết → tường dài 7000. Sau review: MIRROR / REVERSE không báo gì, SCALE 1.5 → báo + trả về,
  đẩy mặt vùng rồi gõ đồng bộ tay → chỉ "theo vùng" (dày 130), nét tim không kéo ngược.

### W5b (đã code 11/11)
- Cách dựng: dải trát tách theo từng tường KHÔNG đúng ở góc / chữ T (ô vuông nhỏ góc trong thuộc cả hai tường) → **vùng trát = hợp "nửa vỏ trát" cùng loại − mọi lõi
  tường − cột**. Nửa vỏ (`WallShape.LeftFinishShell`) = từ tim (hoặc mặt kia nếu chỉ một mặt trát) tới nét trát, theo station của nét trát (đầu hở kéo ra lớp vữa bọc,
  đầu nối cắt theo đường cắt trát), trừ ô cửa. Phép hợp / trừ đa giác tổng quát Core `Geometry/PolygonBoolean` (chia cạnh tại giao điểm, xét số vòng quấn hai bên mỗi
  đoạn, giữ nguồn cạnh) — test `PolygonBooleanTests` (7). `WallRegions.BuildFinishes`: khóa `tầng|finish:<loại>`; cạnh trên nét trát → vai trò mặt (trái / phải); cạnh
  lõi / cột → "đầu" (không mã tường). Test `WallFinishRegionsTests` (13: tường tự do = vòng quanh lõi, trong / ngoài tách vùng, một mặt trát nhận cả vữa đầu, cửa,
  góc L, chữ T, cột, kéo mặt trát, kiểu khớp, dời riêng / kéo mép lõi, theo mặt).
- Vẽ (`WallRenderer.RebuildRegions`): vùng trát VẼ TRƯỚC lõi (nét lõi nằm trên chỗ trùng), layer trát ngoài / trong, không hatch, thẻ vòng + dữ liệu vùng như lõi
  (`DrawLoops`). Tường bo góc đặc có trát → nét trát rời như cũ (`FinishRegionsUnsupported`).
- Đọc lại (`WallRegionApply.ApplyFinish`): cạnh mặt trát dời d → trát mặt đó dày thêm d; kiểu cùng lõi + cùng hai lớp trát nếu có, không → thông số riêng + ghi chú;
  dời / xoay riêng lớp trát, kéo đầu / mép lõi / cột, trát < 1 mm, mặt trát còn mảnh ở vùng trát khác chưa sửa (xét THEO MẶT "mã tường|trái / phải") → không hiểu
  (giữ hình). Đồng bộ trong phiên + quét đối tác chạy HAI LƯỢT: vùng lõi trước, rồi vùng trát — bỏ vùng trát có tường đã đổi lõi (STRETCH bắt cả lõi lẫn trát ở đầu
  tường: lõi quyết định, trát vẽ lại). Vùng lân cận chỉ xét cùng loại (lõi với lõi, trát với trát). Bảng đối tác: "Trát trái: 15 → 20".
- Thử AutoCAD 2021 (kịch bản): ⟳ → 12 vùng trát, không còn nét trát rời, hình đúng (ảnh); đồng bộ tay sau ⟳ không báo; đẩy mặt trát tường bị cửa chia → giữ hình
  + báo; bỏ hết cửa, đẩy đều vòng trát ngoài tường kín 5 → "trát trái 15 → 20", thông số riêng; MOVE mọi vùng → tường dời, không báo trát; quét file đang mở → dòng
  "Trát trái: 15 → 20", Áp hết đúng.
- An toàn: phép trừ không dựng trọn (vòng hở / lỗ lạc) → loại trát đó vẽ nét rời + cảnh báo (không vẽ hình sai); STRETCH bắt đầu tường A + mặt trát tường B → A theo
  lõi, mặt trát B vẫn áp (`ApplyFinish(ignore)`); quét file đang mở báo cả vùng trát bị xóa (theo mặt). Tốc độ: 840 tường ≈ 0,3 s.
- Chưa: trát của tường bo góc đặc (vẫn nét rời); kéo trát một đoạn của mặt bị cửa / tường khác chia (giữ hình — muốn đổi thì sửa bằng tool).

## Sửa tự do (người dùng chốt 02/12)

> "Yêu cầu từ bây giờ các đối tượng do tool vẽ ra người dùng có thể điều chỉnh tự do tuỳ ý … move, xoay, mirror, chỉnh các cạnh tường … tool không được chặn, tự động undo … tường sửa thành hình tự do
> thì tool tự nhận lại đúng tường vừa đổi với thông tin tường tự do là được, với tường chuẩn song song do người dùng kéo 200-300 thì tool tự tạo thành loại tường mới và nhận ngầm đặt tên đúng, loại nào bị
> xô lệch không chuẩn thì không cần đặt tên."

Thay bảng "Hiểu lại" ở trên (các dòng "giữ hình / vẽ lại / bỏ bản sao"):

| Người dùng làm | Tool |
| --- | --- |
| Kéo mặt song song / kéo đầu | Như cũ; bề dày mới chưa có kiểu → tự tạo kiểu `T<dày tổng>` cùng vật liệu + lớp vữa của tường (`WallTypeRules.ForEdited`) |
| MOVE / ROTATE / MIRROR vùng | Mọi tường của vùng theo (MIRROR: `WallRegionEdit.Mirrored`) |
| Kéo xiên góc, thêm / bớt đỉnh, kéo một đoạn mặt, mảnh cạnh cửa… | `WallRegionFree.Convert`: ĐÚNG tường bị sửa → tường tự do (`Wall.Outline`, không gắn kiểu), tường khác giữ; tường gấp khúc tách từng đoạn trước; hình mới là chữ nhật → tường chuẩn |
| Sửa tường tự do về chữ nhật | Thành tường chuẩn lại (nối góc lại) |
| COPY / ARRAY / MIRROR giữ gốc / Ctrl+X Ctrl+V vùng | Tường mới đúng chỗ (đủ mọi mảnh → kèm cửa; một mảnh cạnh cửa → chỉ mảnh đó) |
| Xóa: bấm nét rồi Delete, E rồi bấm, quét khung, Ctrl+X | Đúng những tường đã bấm; quét khung → khúc tường khung chạm tới (khung kéo từ trái sang phải: khúc nằm trọn trong khung). Xem "Chọn tường". OOPS → đúng nét, hatch, cửa cũ, vẫn là tường |
| EXPLODE / BLOCK / REGION… nét tường, `entdel`, TRIM / EXTEND làm mất cả nét (26/12, thay "vẽ lại vùng") | Tool thôi quản: nét, hatch ở lại là của người dùng, cửa thành cửa đứng riêng đúng chỗ. EXPLODE block đó ra → lại là tường |
| BREAK / TRIM / PEDIT Open nét tường, xóa riêng nét trong (26/12) | Giữ đúng hình đang thấy, cả khi ⟳; tường, cửa còn dữ liệu; hatch nằm đúng thân tường. Nối kín lại / OOPS → như cũ |
| EXPLODE một CỬA, đóng nó thành khối nằm lại đó (hộp BLOCK) (26/12) | Nét cửa là của người dùng, chỗ trống trên tường để nguyên |
| ERASE một CỬA, cắt nó ra file (WBLOCK), `-BLOCK` không để lại gì ở đó (26/12) | Tường khép. OOPS → cửa về, chỗ trống mở lại |
| Đổi màu, layer, loại nét, bề rộng nét; mẫu, tỷ lệ, góc hatch; xóa hatch (26/12) | Giữ khi tường đổi và khi ⟳, chép sang mảnh tách ra. Đổi vật liệu bằng tool → hatch theo vật liệu mới |
| Dời / chép riêng hatch, nét trát (26/12) | Thành nét của người dùng |
| Nét trát: xóa hết nét của một mặt / chép / sửa lạ | Mặt đó thôi trát / nét thường / giữ hình |
| Cửa: đổi layer, màu, kiểu nét, cho vào nhóm (GROUP) (26/12) | Giữ mãi: mọi lần vẽ lại, đổi rộng / kiểu, chép, sang tường khác, rời tường rồi gắn lại đều sửa ngay trên block đó. Còn ở layer cửa của tool thì theo ⚙ Tiêu chuẩn |
| Cửa: dời ngang trong / sát tường (10/12) | GIỮ đúng chỗ người dùng đặt (`WallOpening.Depth`, Core `OpeningDepth`) — không kéo về tim / mặt tường; lồi ra tới nửa bề dày vẫn là cửa của tường |
| Cửa: kéo ra khỏi tường, đè cửa khác, xoay lệch, SCALE | Tường khác trúng chỗ → cửa của tường đó, giữ bản lề + phía mở; không → **cửa đứng riêng** đúng chỗ đó (giữ mã, kiểu, mẫu, mini panel), ô cửa khép, đưa vào chỗ trống trên tường là tự gắn lại (24/12, door-free-place phần 4); SCALE = đổi bề rộng; chữ sai → giữ chữ, chưa áp |

- Tường tự do: có cửa thì giữ đường vẽ + bề dày danh nghĩa (cửa đứng yên), thân cắt ngang ở ô cửa; lớp vữa = đường bao nới từng cạnh; tường thường dừng ở mặt tường tự do (`WallFreeCut`).
- `WallRenderer.HandEdited`: nét người dùng sửa mà tường của nó không đổi → không vẽ đè (kể cả ⟳). Bỏ hình sửa: tab Thay đổi › Áp dòng "Vùng tường".
- **Nét trát = MỘT nét liền** (thay "vùng kín" W5b): vỏ trát mọi loại hợp chung − lõi − cột, bỏ cạnh trùng lõi; trát hai mặt = nét kín quanh tường, một mặt = nét hở; layer theo loại trát dài hơn.
- ⟳: cột / cửa không đổi không bị đụng tới (`ColumnRenderer.Unchanged`, `WallRenderer.KeepDoor`); block cột / cửa / dầm / sàn / tag / khung người dùng sửa thành block ĐỘNG được giữ; dọn block đếm cả bản chèn
  đã kéo của block động (`ToolBlocks.CountLiveReferences`).
- Cột: kích thước theo hình thật (`ComponentShapes.Adopt`: block động, BEDIT, SCALE) → kiểu tự tạo. Dầm SCALE: dài × trục X, rộng × trục Y. Sàn: SCALE, sửa biên trong block.
- Giới hạn: tường tự do chưa có lệnh tách / bo / offset (báo); tường cong sửa cung → tường tự do nhiều đỉnh; lưới trục MIRROR / tên trống và chữ đường cắt sai vẫn trả về.

## Chọn tường (26/12)

Cả cụm nhà chung một nét biên, nên AutoCAD chỉ biết "đã chọn nét đó", không biết người dùng đang chỉ tường nào. Tool đọc theo CHỖ bấm và khung quét:

| Người dùng làm | Tool hiểu |
| --- | --- |
| Bấm một chỗ trên nét, hatch, nét trát, cửa | Tường gần chỗ bấm nhất (tính theo thân tường); bấm cửa trong câu hỏi "Chọn tường" = tường chứa cửa |
| Bấm tiếp chỗ khác trên CÙNG nét | Thêm tường đó. Tường bấm đầu tiên đứng đầu: là tường gốc khi gộp, là giá trị trên bảng nhỏ |
| Quét khung phải → trái / trái → phải | Tường khung chạm tới / tường nằm trọn trong khung, tính theo thân tường. Khung chỉ trúng nét trát thì đang chỉ nét trát, không phải tường |
| Giữ chuột khoanh một vùng tự do (lasso), CP, WP | Như quét khung, theo đúng hình đã khoanh: khoanh ngược chiều kim đồng hồ = chạm là lấy, thuận chiều = nằm trọn mới lấy |
| Shift + bấm, Shift + quét trong câu hỏi "Chọn tường" | Bỏ những tường đó ra |
| Ctrl + A, Select Similar, QSELECT, LISP (kể cả sau khi đã bấm một tường) | Mọi tường của nét |
| Bấm một món trong nhóm (GROUP) của người dùng | Cả nhóm: mọi tường của các nét trong nhóm; Delete mất cả nhóm |
| Chip "Chỉ chọn" trên bảng nhỏ | Vẫn đúng những tường đang chỉ. Chip ghi số TƯỜNG, không ghi số nét |
| Rê chuột ngang qua, chưa bấm | Không tính |
| Bấm / quét trúng mẫu tô (hatch) trong thân tường rồi Delete | Xóa đúng tường ở chỗ đó. Mẫu tô của các tường còn lại giữ nguyên màu, mẫu, layer người dùng đặt |
| Xóa riêng mẫu tô: QSELECT / Select Similar / LISP rồi Delete, hoặc Ctrl + X | Chỉ mẫu tô mất, tường ở lại; chỗ đó để trống cả khi ⟳ |

- Lúc không có lệnh, thứ được chọn vẫn là NÉT như người dùng nhìn thấy: MOVE, COPY, tay nắm chạy trên cả nét. Bảng nhỏ, tim tường sáng cam, Delete, các lệnh của tool chạy trên đúng những tường đã chỉ.
- Trong câu hỏi "Chọn tường" (gộp, xóa, chép, trim, sửa): nét vừa bấm được đổi thành nét tim của tường đó trong vùng chọn (`WallPicker`), dòng lệnh đếm đúng số tường.
- Core `WallPicks` (chỗ bấm, khung quét trúng tường nào), `WallPickLog` (sổ các lần bấm, quét); module `WallSelectionWatcher` (một sổ cho mỗi bản vẽ).
- AutoCAD chỉ báo lần bấm đầu lên một nét. Bấm lần nữa lên nét đã chọn: trong lệnh thì báo "duplicate", ngoài lệnh thì im → tool nhớ chỗ nhấn chuột. AutoCAD cũng báo "vừa chọn" cả khi chuột mới rê qua
  (cờ 1024): phải bỏ qua, không thì gõ E rồi rê ngang tường khác là tường đó mất theo.
- Bấm một tường rồi Select Similar / QSELECT: AutoCAD kể lại vùng chọn mà không còn chỗ bấm (`SelectionMethod.NonGraphical`) → tool cũng thôi nhớ (`WallPickLog.Forget`).
  Chip "Chỉ chọn" cũng làm mất chỗ bấm, nhưng do tool tự chọn lại: giữ (`Hold`). Nhóm: món vừa bấm có chỗ bấm, món đi theo thì `Unavailable` → tra nhóm chứa món đó (`WallSelectionWatcher.Grouped`).
- Phóng gần thì trong thân tường chỉ có hatch để bấm, mà một hatch tô cả nhà. `EditSync` báo cả hatch tường vừa bị xóa / vừa OOPS về; `WallEraseSelection.MeansWall` phân biệt bấm vào tường với xóa riêng hatch; phần tường còn
  lại được tô bằng hatch mới theo cái vừa mất (`WallRenderer`: `GoneHatch`), nhờ vậy OOPS vẫn đưa cái cũ về được.
- Tường nhớ từ lần ERASE trước phải bỏ ở mọi lệnh kế tiếp, kể cả ERASE: lỗi 26/12, xóa hatch rồi xóa cửa thì mất luôn cả phòng (`tu-do-tuong-14`).
- Robot: `chon-nhieu-tuong`, `-2`, `-3`, `-4`, `tu-do-tuong-14`.

## Dùng lại nét đang có (26/12, AGENTS mục 29, 37)

Trước đây vùng tường đổi là xóa polyline + hatch cũ rồi vẽ cái mới: mất màu, layer, bề rộng, mẫu hatch, GROUP, dim bám góc của người dùng. Nay tool sửa ngay trên nét cũ:

- Core `WallRegionReuse`: ghép vùng mới với nét đang có theo hình (`Match`, `MatchLoops`), xếp lại đỉnh sao cho đỉnh nào còn đúng chỗ thì giữ số thứ tự (`Align`, `Steadiest`) — dim của AutoCAD nhớ số thứ tự CẠNH.
  Dim bám góc buộc phải đổi số thì gỡ liên kết ngay trước khi sửa (đứng yên, không nhảy sang góc khác); dim khác vẫn chạy theo tường (`DimensionLinks`).
- Chỉ ghi lên bản vẽ đỉnh / thuộc tính thật sự khác. Một nét tách thành hai: nét cũ ở lại với mảnh trùng nhiều nhất, mảnh kia chép thuộc tính của nó.
- OOPS: nét người dùng xóa về lại, tool lấy lại nét tim, cửa, hatch đã xóa theo (`WallEraseLog`) rồi vẽ lại tầng đó theo dữ liệu tường. Nét vừa về KHÔNG được đọc như một lần sửa hình: lúc đó trên bản vẽ có
  cả nét tool đã vẽ thay nó.
- Layer hatch đang khóa / đóng băng: AutoCAD không cho hatch chạy theo nét vừa kéo → tool so khung, diện tích hatch với nét biên rồi tô lại (`WallRenderer.Behind`).
- Kéo cả nửa phòng bằng STRETCH: Core `WallRegionStretch` đọc đỉnh nào dời → tường dài ra, dày lên, cửa đi theo hay rộng ra; không đọc được mới thành tường tự do.
- Cửa (`WallRenderer.Doors.cs`): một cửa = một block từ đầu tới cuối. Tường vẽ lại → sửa định nghĩa, chỗ, góc, chữ ngay trên block (`PlaceDoor`). Tường nhả cửa ra (tách tường, xóa phòng giữ vách, gắn vào
  tường khác) → block nằm chờ (`Spare`), tường nào vẽ cửa đó thì nhận lại theo mã ô cửa, bản chép thì theo chỗ (`TakeDoor`); hết lệnh không ai nhận mới xóa. Phải dựng block khác (block động) → chép màu,
  layer của block cũ. Người dùng đã chuyển layer: vân tay nhớ layer của tool ở `toolLayer` (`Fingerprints.StampOnLayer`). Nét trong block cửa là ByBlock: đổi màu bản chèn là thấy.
- Robot: `tu-do-tuong*`, `tu-do-dien-tich`.

## Nét người dùng sửa tay đứng yên khi tool vẽ lại (26/12, AGENTS mục 29, 37)

Một vùng tường là cả cụm nhà, nên sửa một tường là cả vùng vẽ lại. Chỗ nào người dùng đã sửa tay ở vùng đó phải còn nguyên:

- **Khúc nét sửa tay** (BREAK, kéo riêng một đỉnh, xóa nét trong): Core `WallHandEdits` so nét đang có với nét tool vẽ lần trước, ghép khúc lệch vào nét mới. Khúc nào mà nét tool muốn vẽ ở ĐÚNG chỗ đó đã
  đổi (tường đó đổi) thì theo tường. Một nét chỉ giữ được một chỗ hở.
- **Nét trát** dời, xoay, lật, phóng, nổ riêng → nét của người dùng, mặt tường đó thôi trát trong dữ liệu. Mặt bị cửa chia thành nhiều khúc trát: các khúc kia đứng nguyên chỗ, cũng là nét của người dùng.
  OOPS lấy lại cả mặt. Kéo xiên cùng lúc lõi và trát: nét trát ở đúng chỗ vừa kéo (cách hình tool vẽ không quá 60 mm). Đầu tường ngay sát cửa (không còn lõi) thì không có nét trát.
- **Kéo xiên một góc má cửa**: bên bị kéo thành tường tự do đúng hình; bên kia cửa vẫn là tường cũ, ngắn lại, giữ cửa. Kéo cả hai má, hoặc kéo góc vào trong lỗ cửa: hình giữ đúng, cửa rời tường thành cửa
  đứng riêng, đứng nguyên chỗ (`WallRegionApplyResult.Loosened`).
- Nhiều nét của MỘT tường bị sửa trong một lệnh thì đọc chung một lần (`WallRegionFree.Convert` nhận cả nhóm), không sinh tường chồng nhau.

## Vách chung, tường chồng nhau (26/12)

Chép một phòng đặt sát phòng cũ, vẽ phòng bên bấm theo mép vách đang có: trên bản vẽ chỉ được có MỘT vách, không nét trùng (AGENTS mục 30); sửa phòng này thì phòng kia đứng yên (mục 31).

| Người dùng làm | Tool |
| --- | --- |
| Vẽ / chép / kéo tường tới trùng khít một đoạn tường đang có (cùng vật liệu, kiểu, cao, cao độ, lớp trát; lệch ≤ 0,5 mm) | Đoạn đó dùng chung tường đang có: phòng mới cắt hở ở đó, dữ liệu một tường, khối lượng tính một lần. Cửa trên đoạn trùng sang tường đang có, giữ bản lề và phía mở |
| Đặt cửa vào vách | Thông cả hai phòng |
| Kéo hoặc gõ dim đúng cái vách | Cả hai phòng theo |
| Xóa / dời / đổi cạnh phòng đang giữ vách | Phòng bên lấy lại vách của nó, kèm cửa ở đó |
| Bấm xóa đúng cái vách (tường chỉ có đoạn vách) | Vách mất, hai phòng thông nhau |
| Chép riêng phòng cắt hở (Chép tường, Mảng tường) | Bản chép đủ bốn mặt, kèm cửa ở vách |
| Đè chéo, lệch, khác kiểu một phần | Mỗi tường giữ dữ liệu của nó; nét vẽ là đường bao phần hợp, một hatch, không nét nào nằm trong thân tường |
| Tường nằm trọn trên tường khác | Giữ nét riêng, kéo ra được |
| Tắt **Trim giao: Tự động** trên bảng nhỏ của tường | Mỗi tường giữ nguyên nét và hatch của nó, không dùng chung vách |

- Core `WallDuplicates.Resolve` (bỏ đoạn trùng) · `WallShares` (`Restore` trả vách, `Detached` bản chép đủ mặt) · dữ liệu đoạn đã bỏ `Wall.Shared` (`SharedEnd`, `wall-data.md`) · `WallRegionOverlap` (đường bao phần hợp).
  Kiểm lại hình trước khi áp: bỏ đoạn trùng mà nét vẽ đổi thì tường để nguyên.
- Vẽ MỘT lần: bỏ đoạn trùng → tính chỗ nối (`JoinFirst`) → vẽ. Lệnh nào vẽ thêm tường thì gọi `WallCommands.DrawNew`; lệnh xóa / đổi hình tường đang có thì chụp `Snapshot` trước rồi `Settle(…, before)`.
- Phòng nằm giữa hai phòng còn hai tường rời (trên, dưới): bấm đoạn nào thì sửa, xóa đoạn đó. Một phòng bên mất đi thì hai đoạn lại liền thành một tường.
- Chưa làm: vách chung có từ hai góc trở lên bị kéo méo thì không trả lại được; bản vẽ cũ đã có tường chồng đôi không tự dọn; đổi kiểu / bề dày của riêng một phòng thì vách không tách làm hai.
- Robot: `tu-do-tuong-9`, `-13`, `-14`, `-15`.
