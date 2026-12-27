# Mặt cắt / mặt đứng có cấu kiện (R5b)

Nối tiếp khung mặt cắt P2c-5 (README.md "Khung mặt cắt"). Code: Core `TPArch.Core.Project/SectionModel.cs` (SectionKinds, SectionSolid,
SectionSolids, SectionCutter) + `SectionViews.cs` (Kind, tên mặt đứng, trục kéo dài) — test `SectionModelTests`; module
`TPArch.Module.Project` `Services/SectionRenderer.cs` (DrawSolids, ReadSolids, NearestGrid), lệnh `TPA_SECTION_VIEW` / `TPA_ELEVATION_VIEW`
(`Commands/ProjectCommands.Views.cs`, chung `CreateVerticalView`).

## Dữ liệu

- `tpa.sectionview` v1 thêm `kind` ("section" | "elevation", thiếu = section) và `solids` (vẽ cấu kiện; mặc định bật — mặt cắt cũ
  sau ⟳ cũng có cấu kiện). `tpa.sectioncut` thêm `kind` (mặt đứng: không có nét cắt đậm hai đầu, chỉ đường nhìn mảnh + mũi tên + ký hiệu).
- Không lưu hình: mỗi lần tạo / ⟳ đọc lại cấu kiện từ Model.

## Gom cấu kiện của mọi tầng

Mỗi tầng vẽ trên một mặt bằng riêng (lưới riêng, vị trí riêng trên Model). Đường cắt vẽ trên MỘT mặt bằng (lưới nguồn = lưới có khung
bao chứa trung điểm / đầu / cuối đường cắt; mặt đứng ngoài lưới → lưới có tâm khung bao gần nhất) được quy về toạ độ lưới, và áp lên
mọi lưới:

1. Đọc mọi đối tượng cấp ngoài cùng mang `tpa.wall` / `tpa.column` / `tpa.beam` / `tpa.slab` (bản chép trong trích đoạn / bản vẽ kịch bản là
   block lồng → không bị đọc). Khối đang ẩn thì bỏ; **tường thì không xét ẩn hiện**: dữ liệu tường nằm ở nét tim, nét này luôn ẩn từ 01/12
   (có lúc điều kiện "đang hiện" làm mất hết tường trên mặt cắt, mặt đứng, 3D — sửa 26/12).
2. Mỗi cấu kiện thuộc lưới có khung bao (lưới + bóng tên, `ViewRules.Contains`) chứa tâm của nó → đổi sang toạ độ lưới đó.
   Không thuộc lưới nào → bỏ + cảnh báo "n cấu kiện nằm ngoài mọi lưới trục". Bản vẽ không có lưới → dùng toạ độ thật.
3. Cao độ lấy từ dữ liệu cấu kiện (tuyệt đối, đã theo tầng sau ⟳): tường chân → chân + cao; cột chân → chân + cao; dầm đỉnh − cao → đỉnh;
   sàn đỉnh − dày → đỉnh.

## Khối đứng (`SectionSolids`)

- Tường: mỗi đoạn thẳng của đường vẽ một khối, đường bao = 4 góc mặt lõi trái / phải (offset có vát góc nối, không gồm lớp trát; cung
  tính như dây cung). Đầu tường hở kéo / cắt tới chỗ nối đúng như mặt bằng (`WallLayout.EndPoint`, 26/12) → bốn tường rời gặp nhau ở góc nhà vẫn
  kín góc, hình và thể tích 3D y như một vòng tường. Lỗ mở: phần [station − B/2, station + B/2] nằm trong đoạn → A, B trên tim tường, đáy = chân + bậu, đỉnh =
  đáy + H (≤ đỉnh tường).
- Cột: đường bao tiết diện (tròn = 24 cạnh). Dầm: 4 góc thân dầm (có lệch). Sàn: biên sàn.

## Dựng hình (`SectionCutter.Build`, toạ độ khung X = dọc đường cắt, Y = cos)

- station s = (p − đầu)·u, độ sâu d = (p − đầu)·n, n chỉ về phía nhìn. X = s (nhìn trái) hoặc L − s (nhìn phải). Mọi nét chỉ lấy
  trong 0 … L.
- Khối có độ sâu lớn nhất ≤ 0,5 (sau lưng người nhìn) → bỏ.
- **Cắt** (chỉ mặt cắt): đoạn station mà đường cắt nằm trong đường bao (giao cạnh đổi dấu độ sâu, sắp xếp, ghép cặp), cắt về 0 … L,
  bỏ đoạn < 0,5. Hình cắt = [s0, s1] × [đáy, đỉnh] trừ lỗ mở chứa trung điểm đoạn → cắt qua cửa sổ còn phần dưới bậu + trên đầu cửa,
  qua cửa đi còn phần trên đầu cửa. Tô SOLID (layer hatch tường) + viền đậm 0,50 (layer mép tường); viền bỏ phần nằm trong lòng
  hình cắt khác.
- **Phía sau** (mặt cắt: khối không bị cắt + sàn bị cắt; mặt đứng: mọi khối): hình chiếu = [s min, s max] × [đáy, đỉnh], độ sâu = độ
  sâu nhỏ nhất (≥ 0). Lỗ mở chiếu hẹp hơn 30 % bề rộng thật (tường gần vuông góc mặt cắt) → bỏ; còn lại vẽ viền ô cửa.
  Lỗ mở KHÔNG trong suốt khi che (bản vẽ gọn).
- **Che khuất**: nét của một khối bị bỏ phần nằm trong (kể cả trên biên, dung sai 0,5) hình cắt hoặc hình chiếu của khối gần hơn. Khối CÙNG mặt
  (lệch ≤ 4 mm) chỉ che cạnh mà nó **nối tiếp ra phía ngoài** (`Continues`, 26/12): hai đoạn tường thẳng hàng không còn vạch nối, còn hai tường cùng
  kết thúc ở góc nhà thì nét góc vẫn vẽ. Nét trùng nhau chỉ vẽ một lần. Cuối cùng gộp các đoạn cùng hàng
  chồng / hở ≤ 1 mm. Nét mảnh 0,18 (layer mép tường).
- **Mặt đứng**: thêm đường mặt đất đậm 0,70 tại cos thấp nhất của nét, kéo ra 4 × chữ hai bên; nét chân tường nằm trùng nó thì bỏ (`SectionCutter.Ground`).
- Thứ tự vẽ: nét phía sau → tô cắt → viền cắt → vạch cos, trục, dim, tên (như P2c-5).

## Lệnh

- `TPA_SECTION_VIEW` (nút ⊟ Mặt cắt): như P2c-5; sau khi tạo có cấu kiện. Không hỏi tên (27/12); vẽ xong mở **bảng nhỏ "Khung nhìn"** ([view-panel.md](view-panel.md)):
  chữ, chiều dài, tỷ lệ, lớp hiện, lật, đến hình, xóa cả cặp, vẽ lại nửa đã xóa.
- `TPA_ELEVATION_VIEW` (nút ▭ Mặt đứng, ribbon "Mặt đứng"): điểm đầu / cuối đường nhìn (đặt NGOÀI công trình) → bấm về phía công trình
  → điểm đặt (cos ±0.000 ở đầu trái); ký hiệu tự ra (MĐ1, MĐ2…). Trục: kéo dài vô hạn để đường nhìn ngoài lưới vẫn cắt.
  Tên: "MẶT ĐỨNG TRỤC 1-5" (trục trái → phải theo chiều nhìn, khi ≥ 2 trục), không thì "MẶT ĐỨNG MĐ1".
- ⟳ (`TPA_VIEW_UPDATE`, chạy sau WallRegen / ComponentRegen): vẽ lại mặt cắt / mặt đứng theo mô hình hiện tại. Sửa tường, cửa, tầng thì bấm ⟳;
  sửa chính đường cắt, vùng trích thì không cần (mục dưới).

## Ký hiệu là tay cầm của hình (27/12 — AGENTS mục 29, 32, 37)

Đường cắt, vùng trích trên mặt bằng điều khiển mặt cắt, mặt đứng, trích đoạn của nó. Sửa bằng lệnh AutoCAD nào cũng được; hình vẽ lại ngay sau lệnh, một lần
Ctrl+Z lùi cả hai.

| Người dùng làm | Kết quả |
| --- | --- |
| Dời, xoay đường cắt | Hình cắt lại ở chỗ mới |
| Lật đường cắt | Đổi phía nhìn |
| Kéo một đầu (tay nắm, STRETCH) | Đường cắt dài, ngắn, chếch theo; chữ và mũi tên không méo. Khung dài ra ở đúng phía vừa kéo, tường trong hình đứng yên trên giấy |
| Dời đường cắt dọc theo chính nó | Khung trượt theo, tường trong hình đứng yên trên giấy |
| Kéo giữa đường thẳng | Dời cả đường |
| Đường gãy: kéo giữa một đoạn | Đoạn đó dời ngang với chính nó, hai đoạn bên dài ra, ngắn lại; kéo hết chỗ gãy thì hai đoạn nhập một. STRETCH bắt đỉnh nào thì đoạn bên cạnh trượt theo, vẫn song song / vuông góc |
| Dời, xoay, phóng vùng trích; kéo góc, kéo cạnh | Trích đoạn lấy đúng vùng mới, vẫn đứng thẳng. Kéo cạnh nào khung dài ra phía đó, hình đang có đứng yên |
| Gõ chữ ở một đầu đường cắt | Đổi tên cả hai đầu và tên khung. Gõ hai đầu khác nhau, để trống, ghi thêm chữ vào tỷ lệ → giữ đúng chữ đã gõ, không trả về |
| Dời, xoay, phóng, lật, đổi màu riêng khung hình | Đứng yên đúng như người dùng để, ⟳ không dựng thẳng lại |
| Chép cả đường cắt lẫn khung | Một cặp mới, sửa riêng được; chép nhiều lần trong một lệnh thì ghép đúng từng cặp |
| Chép riêng khung | Hình thứ hai của cùng đường cắt |
| Chép riêng đường cắt | Đường cắt mới, chưa có hình |
| Mở khối (BEDIT, REFEDIT): thêm nét, xóa nét, đổi màu, dời một nét | ⟳, dời đường cắt, sửa tường đều giữ. Nét tô màu theo tường khi tường dài ra, dời đi. Nguồn của nét không còn (tường đã xóa) thì nét bỏ theo |
| Mở khối đường cắt, vùng trích rồi kéo chính nét đường, nét khung | Nhận như kéo tay nắm |
| Lật, phóng cả bản vẽ | Hình vẽ lại theo ký hiệu; khung không lật ngược chữ, không to gấp hai lần |
| Dời, chép cả mặt bằng đã quét cùng đường cắt | Khung mặt bằng đã quét đi theo; bản chép có mặt bằng đã quét riêng |
| Kéo, chép đường cắt hay vùng trích ra chỗ không có gì của nhà | Giữ hình đang có + báo; kéo về là vẽ lại |
| Đổi màu, layer của đường cắt, vùng trích | Cả ký hiệu đổi theo, giữ qua mọi lần vẽ lại |
| Khối động, khối người dùng tự thay vào | Tool chỉ thay chữ, không vẽ đè |

Cách làm:

- **Sau mọi lệnh đồng bộ khác**: `ViewFrameSync.Note` chỉ ghi sổ đối tượng vừa đổi; `TPA_VIEW_FOLLOW_AUTO` (`EditSync.RegisterLast`) chạy khi tường, lưới đã là số mới. So với
  vân tay không khác gì (đổi màu, dời khung) → không chạy lệnh nào.
- `ViewFrameSet.Settle` nhận mọi điều người dùng vừa làm (tách bản chép, đọc chữ, đọc hình kéo, đi theo mặt bằng) rồi đánh dấu cái phải vẽ lại. ⟳ dùng chung đường này.
- Hình kéo → số liệu: Core `CutShape`, `CalloutShape`, `FrameFollow` (`ViewFrames.cs`); chép: `ViewCopies.Pair`; mặt bằng đã quét: `PlanScans.Follow`, `CutPlan`.
- Tay nắm, STRETCH: `ViewGripOverrule`; đường thẳng và vùng trích chỉ đổi tư thế bản chèn (`BlockStretch`, chung với cột, dầm), đường gãy sửa nét trong khối riêng của nó.
- **Vẽ lại mà giữ phần sửa tay** (`ViewRenderer.Redraw`): vẽ hình mới vào khối, so từng nét với nét đang có. Mỗi nét của tool có thẻ (XData `TPA_KHUNG_NET`: khóa + hình, áo, chữ lúc
  vẽ), sổ nét nằm trên bản chèn (`TPA_KHUNG`). Khác thẻ = người dùng đã sửa → giữ; có trong sổ mà không còn trong khối = người dùng đã xóa → không vẽ lại. Tính ở Core `ViewParts.Plan`.
  Nét tường nhận ra theo hình; nét đã tô màu mà tường dài ra, dời đi thì truyền áo cho nét nối tiếp nó (cùng phương, trùng ≥ nửa chiều dài; đường cắt đứng yên thì cả nét cùng cỡ).
- **Hình đứng yên trên giấy**: `FrameSlide` tính nét nhà trượt bao nhiêu trong khối, `ViewParts.Slid` xem nhà đứng yên hay đi cùng đường cắt (dời cả bản vẽ), `PartBook.Shift` nhớ tổng
  độ trượt để nét cũ vẫn so được với nét mới. Nét đang giữ trong khối dời theo, bản chèn lùi đúng chừng ấy. Vạch cos, dim, bóng trục có tên riêng (`As("cos/Tầng 2")`) nên không bị đếm là nét nhà.
- **Không để hình trống**: vẽ ra mà không có nét nhà nào, trong khi khung đang có → bỏ nét vừa vẽ, giữ hình cũ, số liệu của khung về đúng hình đang thấy.
- Bản vẽ cũ chưa có thẻ: ⟳ đầu tiên thay hết nét trong khối như trước, từ đó mới giữ.

## Ca kiểm thử (Core, `SectionModelTests`) — đường cắt (0, 0) → (10000, 0), nhìn trái (+Y)

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Cắt + che | tường y = 3000 (x 1000–9000, dày 200, cao 3000) + tường x = 5000 (y −2000 → 2000) | 1 hình cắt 4900–5100 × 0–3000; phía sau 6 nét (đỉnh / chân chia đôi quanh hình cắt); viền cắt 4 nét |
| Cắt qua lỗ | tường x = 5000, lỗ station 2000 rộng 900: bậu 900 cao 1200 / bậu 0 cao 2100 | 2 hình (0–900, 2100–3000) / 1 hình (2100–3000) |
| Nhìn phải | tường x = 3000 cắt + tường y = 3000 | hình cắt 6900–7100 (lật); tường y = 3000 sau lưng → không vẽ |
| Mặt đứng | tường y = 3000 có cửa sổ station 4000 rộng 1200, bậu 900, cao 1500 | không cắt; 8 nét (4 viền tường + 4 viền ô 4400–5600 × 900–2400) |
| Che khuất | thêm tường thấp y = 1500 (x 2000–4000, cao 1500) | 7 nét; nét chân y = 0 liền 1000–9000 |
| Sàn + dầm | sàn 0–6000 × ±3000 đỉnh 3600 dày 120; dầm x = 3000 rộng 220 cao 400 đỉnh 3600 | hình cắt sàn 0–6000 × 3480–3600; dầm 2890–3110 × 3200–3600 |
| Hai góc nhà | mặt đứng vòng tường kín 6 × 4 m dày 200 | đúng hai nét đứng ở hai góc ngoài, không có vạch ở bề dày tường hông |
| Bốn tường rời | như trên, tách thành bốn tường (vẽ mép trái / giữa / mép phải), cắt và đứng | nét giống hệt vòng tường kín |
| Mặt đất | tường có cửa đi | một nét đất, không còn nét chân tường nằm dưới |
| Dừng giữa nhà | đường cắt 5 m, tường phía sau và sàn chạy quá 5 m | mép hình để hở, không có nét đứng; tường hết đúng ở 5 m thì có nét đầu tường |
| Đường gãy | tường phía sau cả hai đoạn | liền qua chỗ gãy, không có vạch đứng |
| Tên | mặt đứng MĐ1 trục 1, 2, 3 | "MẶT ĐỨNG TRỤC 1-3"; không trục "MẶT ĐỨNG MĐ1"; ký hiệu tiếp MĐ2 |
| Trục kéo dài | lưới 1/2/3 × A/B, đường nhìn y = −100000 | không kéo dài: 0 trục; kéo dài: 1, 2, 3 |

## Chưa làm

- Ký hiệu cửa trên mặt đứng (khung, chia ô, chiều mở), vật liệu mặt ngoài, mái, cầu thang, lan can.
- Tô cắt theo vật liệu (hiện SOLID một màu); độ sâu nhìn giới hạn; lỗ mở trong suốt.
- 3D (R5c).
