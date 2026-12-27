# Tab "Công trình" — khung công trình (P2c)

ADR-0006. Code: Core `TPArch.Core.Project` (ProjectModel, BuildingLevel, ProjectRules, ProjectStorage — test `ProjectRulesTests`),
module `TPArch.Module.Project` (ProjectService, tab, lệnh), dùng chung `TPArch.UI.Grids` (form lưới) + `TPArch.Cad.AutoCAD.Grids` (block lưới).

## Lộ trình P2c

| Bước | Nội dung | Trạng thái |
| --- | --- | --- |
| P2c-1 | Dữ liệu khung: tầng, lưới chung, thông tin; lưu bản vẽ; chuyển cao độ cũ | Đã viết, chờ build |
| P2c-2 | Tab Công trình: thông tin, bảng tầng + gõ nhanh + xem trước mặt đứng, lưới chung, tầng đang vẽ | Đã viết, chờ build |
| P2c-3 | Khung mặt bằng tầng (lưới + cos + tên bản vẽ), Cập nhật; tường gắn tầng; ký hiệu cos mẫu tool + thư viện cá nhân | Đã viết, chờ build |
| P2c-4 | Trích đoạn (khung chữ nhật, tỷ lệ lớn, lưới cắt theo khung, dim trục, cos), Cập nhật | Đã viết, chờ build |
| P2c-5 | Khung mặt cắt: đường cắt A-A, vạch cos tầng, trục bị cắt (tường / sàn ở P5) | Đã viết, chờ build |

## Dữ liệu (`TPA_PROJECT`, tpa.project v1)

```
{ info: { name, address, zeroElevation },               // zeroElevation: cao độ tuyệt đối của cos ±0.000 (m, chỉ để ghi chú)
  levels: [ { id, name, elevation, beamDepth } ],      // elevation mm so với ±0.000; beamDepth < 0 = theo mặc định
  defaultBeamDepth, currentLevelId,
  grid: AxisGrid,                                       // lưới chung (không có điểm gốc / góc — mỗi block lưới tự giữ)
  levelMarkerBlock }                                    // rỗng = ký hiệu cos mẫu của tool
```

## Quy tắc (Core `ProjectRules`)

- Tầng sắp theo cos tăng dần. Cao tầng = cos tầng trên − cos tầng này; tầng trên cùng (vd. Mái) không có cao tầng.
- Cao tường mặc định của tầng = cao tầng − cao dầm (tầng hoặc mặc định); chân tường = cos tầng.
- Chữ cos: m, 3 số lẻ, có dấu: `±0.000`, `+3.600`, `-0.450`.
- Gõ nhanh tầng: **Cos tầng 1** + **Chiều cao các tầng** (`3x3600 3300`) + tùy chọn **Cos nền** (vd. −450) →
  `Nền −0.450`, `Tầng 1 ±0.000`, `Tầng 2 +3.600`… và tầng trên cùng tên `Mái`. Giữ tên đã sửa khi gõ lại.
- **Tạo tầng** khi đã có tầng (`ProjectRules.Regenerate`): tầng nào còn thì vẫn là tầng đó, mặt bằng, tường, ký hiệu cos đã vẽ không mất tầng; cao dầm, tỷ lệ riêng giữ nguyên.
  Khớp theo thứ tự: tầng đếm từ dưới lên, hầm đếm từ trên xuống, Nền với Nền; thêm bớt tầng thì Mái trên cùng vẫn là Mái.
- Bản vẽ chưa có khung: tạo từ Cài đặt cũ — `Tầng 1` = cao độ chân tường, `Tầng 2` = cao độ sàn trên, cao dầm mặc định.
- Hợp lệ: ≥ 1 tầng, tên không trống / không trùng, cos không trùng, cao dầm ≥ 0 và < cao tầng.
- **Tầng hầm** (người dùng yêu cầu 27/10, kèm ảnh bảng tầng): gõ nhanh thêm ô **Tầng hầm** = cao từng hầm từ tầng 1 đi XUỐNG (`3000 3300` →
  `Hầm 1 −3.000`, `Hầm 2 −6.300`; trống = không hầm; tên hầm đã sửa được giữ). **Mặt đất** = cos tầng `Nền` nếu có (≤ ±0.000), không có → ±0.000
  (`GroundElevation`); tầng thấp hơn mặt đất là **tầng hầm** (`IsBasement`). Tầng trên của tầng hầm bỏ qua `Nền` (nền đất / sân không phải sàn trên
  hầm) → cao Hầm 1 = tới sàn tầng 1.
- Ô cos gõ được **mét** như chữ trên bản vẽ (`+3.600`, `-3,000`, `-3`, `±0.000`) hoặc **mm** (`-3000`, `3600mm`): có dấu chấm / phẩy thập phân hoặc
  |số| < 100 = mét (`TryParseCos`).

## Tab Công trình (gọn — chốt 19/10: thiết lập bằng bảng giữa màn hình)

- Trên cùng: ô **Tầng đang vẽ** (tường mới lấy chân / cao theo tầng này; có hiệu lực ngay, lưu cùng lần ghi sau).
1. **Thông tin chung** (gọn lại 27/10, spec `project-package.md`): tên công trình, chủ đầu tư, địa điểm, ghi chú (nhiều dòng — thay ô cos ±0.000). Đơn vị thiết kế /
   người vẽ ở ⚙ Tiêu chuẩn › Khung tên. Sửa trên tab → **Lưu** (`TPA_PROJECT_SAVE`). Thẻ **Hồ sơ dự án**: Lưu / Nạp `.tpaproj`, Về mặc định của tool.
2. **Tầng & cao độ**: tóm tắt + danh sách tầng (tên · cos · cao tầng) + ảnh mặt đứng nhỏ + nút **⚙ Thiết lập tầng & cao độ…**
   (`TPA_LEVELS_FORM`) mở **bảng giữa màn hình**: trái = gõ nhanh (cos tầng 1, Nền, "3600 3x3300" ↑, tầng hầm "3000 3300" ↓) + bảng Tên · Loại
   (Hầm / Nền / Mái) · Cos (gõ m hoặc mm) · Cao tầng · Dầm · Cao tường + **+ Thêm tầng trên / + Thêm tầng hầm** / xóa + cao dầm mặc định + tầng đang
   vẽ; phải = hình mặt đứng LỚN (vạch cos + ▽ + tên + dim cao tầng; bấm dòng → sáng vàng; tầng đang vẽ xanh; vạch nâu + gạch đất = mặt đất, vùng
   tô nâu nhạt bên dưới = phần ngầm, chữ tầng hầm xanh dương). **Lưu cao độ** = ghi thẳng vào bản vẽ.
3. **Lưới trục chung**: tóm tắt + ảnh nhỏ + nút **⚙ Thiết lập lưới trục…** (`TPA_GRID_FORM`, form giữa màn hình: sửa lưới chung →
   cập nhật mọi block lưới; chưa có block → hỏi điểm gốc để vẽ).

### Giao diện làm lại (người dùng yêu cầu 29/10 — "thiết kế đẳng cấp", theo nguyên tắc AGENTS.md 11 / 12 / 14 / 19)

- **Tab Trục & Cos**: mỗi nhóm MỘT nút chính cam đặc có icon (Thiết lập tầng / Thiết lập lưới / Đặt mặt bằng); tóm tắt chữ MỜ một dòng
  ("2 tầng · ±0.000 → +3.600 · dầm 400") — không tô màu; bảng tầng gọn có tiêu đề cột nhỏ (TẦNG / COS / CAO), số chữ đều, dòng tầng đang vẽ nền nhấn nhạt
  + vạch + chữ màu nhấn; lưới: hàng "SỬA" icon (Vẽ trục / Trục từ nét CAD / Kiểm tra lưới — tên khi rê chuột); ảnh xem trước khung đủ 4 cạnh.
- **Bảng Tầng & cao độ**: trái = thẻ **Tạo nhanh** (nhãn thẳng cột, ô cao 28, đơn vị mm, "↑ lên / ↓ xuống", ví dụ trong chú thích rê chuột, nút phụ
  "Tạo tầng") → thanh **Danh sách tầng** (ô Dầm mặc định + icon Thêm tầng trên / Thêm tầng hầm / Xóa) → bảng (cột số căn phải); phải = **Xem trước** + tóm tắt
  cùng hàng tiêu đề, **chú giải màu nằm trong ô bản vẽ** (Đang vẽ / Đang chọn / Mặt đất / Hầm); chân bảng: một dòng nhắc (lỗi thay chỗ) + **Hủy** + **Lưu**
  (nút chính). Bỏ ô "Tầng đang vẽ" trong bảng (đổi ở ô đầu khung — nguyên tắc 14). Sửa lỗi ô "Cao dầm mặc định" bị che mất.
- **Ảnh nhỏ trên tab** (người dùng góp ý 29/10 "khó nhìn quá"): vẽ riêng cho cỡ palette — `ElevationPreview.RenderThumbnail` vẽ theo ĐIỂM ẢNH (rộng 250, chữ 11,
  nét 1; cao theo số tầng, mỗi khoảng tầng ≥ 16 px, chữ sát nhau tự đẩy lên); `GridPreview.RenderThumbnail` chỉ trục + bóng tên to (size / 14, không quá nửa
  khoảng hai đầu trục gần nhất), không dim. Ảnh là nút: rê chuột viền nhấn, bấm = mở bảng tầng / bảng lưới. Bảng giữa màn hình vẫn dùng ảnh lớn có dim.
- **Bảng lưới trục** (người dùng góp ý 29/10 "không có nút lưu"): cùng mẫu "bảng giữa màn hình" — thanh icon thêm nhóm / trục / xóa trên danh sách; thẻ
  **Mẫu lưới** (chọn mẫu + icon Dùng / Xóa; ô tên + **Lưu mẫu** luôn bấm được, tên trống = `PersonalGridLibrary.SuggestName` "Lưới 5 × 4 trục", trùng → "(2)");
  giữa: nhãn ngắn thẳng cột + đơn vị, ví dụ cách gõ trong chú thích rê chuột, thẻ **Chung** (đoạn thò, bóng hai đầu, đi theo lưới); phải: icon Kiểm tra lưới, chú
  giải màu trong ô xem trước; chân bảng: dòng nhắc (thông báo / lỗi thay chỗ) + Hủy + MỘT nút chính có icon Lưu ("Lưu" / "Đặt lưới" / "Vẽ lưới").
4. **Khung nhìn**: P2c-3+.

## Khung mặt bằng + ký hiệu cos (P2c-3)

Core `ProjectViews.cs`: `PlanView` (tpa.planview v1, trên BlockReference khung tên), `LevelMark` (tpa.levelmark v1), `ViewRules`
(tên bản vẽ, chữ tỷ lệ, chữ cos, hình ▽ mẫu, bố cục tên dưới lưới, ô đặt cos sàn, khoảng xếp các tầng, điểm thuộc khung nào),
`LevelMarkSymbol` / `LevelMarkLibraryData` (thư viện cá nhân). Test `ProjectViewTests`.

- **Mặt bằng tầng** `TPA_PLAN_VIEW`: bấm điểm gốc (giao trục đầu, theo UCS) → block lưới chung + khung tên
  "MẶT BẰNG <TÊN TẦNG>" (cao 2 × chữ, gạch chân đôi) + "TL 1:n" căn giữa dưới lưới (cách bóng tên trục 3 × chữ) + ký hiệu cos sàn
  ở giữa ô lưới đầu. `[Tang]` chọn tầng, `[Moi]` mọi tầng xếp sang phải (bước = rộng lưới + max(5000, 30 %)). Tầng vừa vẽ = tầng đang vẽ.
  Khung tên nhớ handle block lưới → Cập nhật bám theo vị trí / góc của lưới (người dùng MOVE lưới).
- **Sửa tay** (26/12, AGENTS mục 29, 37; code `MarkRenderer.cs`, luật `ViewRules.TitleFollow` / `MarkFactor`; F 2287–2290):
  - Tên bản vẽ, ký hiệu cos dời, xoay, lật, phóng, đổi màu, đổi layer, kéo riêng dòng chữ: Cập nhật giữ nguyên. Đổi màu là thấy ngay (nét, chữ trong khối theo màu bản chèn).
  - Lưới dời thì tên đi theo, giữ đúng khoảng người dùng đã để. Tên đã dời tay thì thêm bớt gian lưới không kéo nó đi.
  - Đổi cos tầng, chữ dài ra: ký hiệu vẽ lại cho vừa chữ, cỡ và chiều lật người dùng đặt vẫn giữ. Đổi tỷ lệ bản vẽ: phóng thêm đúng phần chênh.
  - Ký hiệu cos dời, lật ra ngoài mặt bằng: giữ cỡ của mặt bằng vừa rời (`LevelMark.Scale`), không nhảy về tỷ lệ chung.
  - Mở khối ra sửa (BEDIT), đổi sang khối khác, khối động: tool chỉ thay chữ.
  - Bản chép tên bản vẽ thành khối thường; bản chép ký hiệu cos là ký hiệu mới.
- **Bấm chọn khung tên** (không trong lệnh) → tầng đang vẽ = tầng của khung đó (`PlanSelectionWatcher`).
- **Ghi cos** `TPA_LEVELMARK`: bấm điểm → cos của tầng có khung mặt bằng chứa điểm (khung bao lưới + bóng tên), không thì
  tầng đang vẽ; `[Lech]` độ lệch (vd. −50 sàn WC), `[Tang]` cố định tầng. Chữ = cos tầng + lệch.
- **Cập nhật** `TPA_VIEW_UPDATE` (+ tự chạy sau Lưu tầng / lưới / ký hiệu): khung tên (tên tầng, tỷ lệ, bám lưới), chữ cos,
  kiểu ký hiệu. Nút tab "⟳ Cập nhật tất cả" = `TPA_VIEW_UPDATE` + `TPA_WALL_REGEN`.
- **Tường gắn tầng**: `Wall.LevelId` (từ `LevelSettings.LevelId` của tầng đang vẽ lúc vẽ). Cập nhật tường / Áp dụng lại tính cao độ
  theo tầng CỦA tường (không theo tầng đang vẽ). Tường cũ (chưa có tầng) giữ cách cũ.
- **Ký hiệu cos**: mặc định mẫu tool (▽ tô đặc cạnh 1,2 × chữ, mũi = điểm đo, nét ngang + chữ cos phía trên). Tự vẽ:
  `TPA_LEVELMARK_NEW` chọn nét (ATTDEF tag chứa COS = chữ cos, TEN / TANG = tên tầng; không có tag COS → chữ cos đặt phía trên),
  điểm đo cos, tên → block `TPA_COS_*` lưu `%AppData%\TPArch\Symbols\<block>.dwg` + `level-marks.json`
  { items: [{ name, block, drawnScale }] }, dùng ngay cho công trình (`levelMarkerBlock`, `levelMarkerScale`).
  Chèn ở tỷ lệ S → phóng S / drawnScale. Tab: ô chọn ký hiệu (mẫu tool + thư viện), Tạo / Xóa / Mở thư mục; đổi → Lưu.

## Trích đoạn (P2c-4)

Core `DetailViews.cs`: `DetailView` (tpa.detailview v1, trên khung trích đoạn), `CalloutBoundary` (tpa.callout v1, khung vùng trên
mặt bằng), `DetailRules` (hệ số phóng = tỷ lệ mặt bằng / tỷ lệ trích, ký hiệu TĐn, cắt trục Liang–Barsky, bố cục). Test `DetailViewTests`.

- `TPA_CALLOUT` (nút ⬚ Trích đoạn): 2 góc vùng (theo UCS) → điểm đặt tâm bản phóng to. Tỷ lệ và ký hiệu (TĐ1, TĐ2…) tool tự đặt, không hỏi (V6); muốn khác thì
  sửa ở bảng nhỏ (mở sẵn khi vẽ xong — [view-panel.md](view-panel.md)) hoặc gõ lên chữ. Tỷ lệ = như trích đoạn vẽ gần nhất; cái đầu tiên lấy số chẵn, phóng ít nhất 4 lần
  (mặt bằng 1:100 → 1:25, 1:50 → 1:10; trước 27/12 ra số lẻ như 1:12).
- Trên mặt bằng: khung vùng (chữ nhật) + bóng ký hiệu ngoài góc phải trên. Khung vùng là **tay cầm của trích đoạn** (27/12): dời, xoay, phóng, kéo góc,
  kéo cạnh → trích đoạn vẽ lại ngay — [sections.md](sections.md) "Ký hiệu là tay cầm của hình".
- Bản trích đoạn (phóng k = planScale / n): **nét chép** mọi đối tượng Model giao vùng (trừ lưới, khung tên, trích đoạn, khung vùng)
  bằng DeepClone vào block ẩn danh lồng trong khung, phóng k, **XCLIP** theo vùng; viền vùng; trục cắt theo vùng kéo ra 2 × chữ,
  bóng tên đầu dưới / trái; dim chuỗi trục (số THẬT = khoảng cách trên mặt bằng) + dim tổng khi ≥ 3 trục; tên "TRÍCH ĐOẠN TĐn"
  gạch chân đôi + "TL 1:n". Chữ / ký hiệu trong nét chép cũng phóng k (bản 1: chấp nhận; người dùng ghi chú thêm trên trích đoạn).
- Cos: ký hiệu cos nằm trong vùng được chép (chữ đúng sau Cập nhật).
- ⟳ (`TPA_VIEW_UPDATE`, tự chạy sau lưu tầng / lưới): chép lại nét từ mặt bằng, vẽ lại lưới / dim / tên. Nét người dùng thêm, sửa, xóa trong khung giữ nguyên.

## Khung mặt cắt (P2c-5)

Core `SectionViews.cs`: `SectionView` (tpa.sectionview v1, trên khung mặt cắt), `SectionCut` (tpa.sectioncut v1, đường cắt trên
mặt bằng), `SectionRules` (ký hiệu A, B…, giao trục × đường cắt, lật X theo phía nhìn, bố cục). Test `SectionViewTests`.

- `TPA_SECTION_VIEW` (nút ⊟ Mặt cắt): điểm đầu → điểm cuối đường cắt → bấm phía nhìn → điểm đặt (= cos ±0.000 ở đầu trái). Tên tự ra (A, B…), không hỏi (27/12);
  vẽ xong bảng nhỏ mở sẵn, muốn khác thì gõ ngay trên hình — [view-panel.md](view-panel.md).
- Đường cắt (gốc = điểm đầu, góc = phương cắt): nét mảnh suốt chiều dài, 2 đoạn đậm (bề rộng 0,5 × chữ) dài 3 × chữ ở hai đầu,
  mũi tên chỉ phía nhìn + ký hiệu (cao 1,5 × chữ) ở hai đầu. Dời, xoay, lật, phóng, kéo đầu, kéo đoạn gãy → khung mặt cắt vẽ
  lại ngay (27/12, [sections.md](sections.md) "Ký hiệu là tay cầm của hình").
- Khung mặt cắt (X dọc đường cắt; nhìn trái giữ chiều, nhìn phải lật; Y = cos mm, 0 = ±0.000; cùng tỷ lệ mặt bằng):
  vạch cos mọi tầng kéo ra 4 × chữ (vạch ±0.000 layer chữ, còn lại layer tim) + ký hiệu cos (mẫu / tự vẽ) ở đầu phải + tên tầng
  dưới vạch; trục bị cắt từ dưới tầng thấp nhất 6 × chữ tới trên tầng cao nhất 4 × chữ, bóng tên dưới; dim chuỗi trục (số thật)
  + tổng; dim cao tầng bên trái + tổng; "MẶT CẮT A-A" gạch chân đôi + "TL 1:n".
- ⟳ (tự sau lưu tầng / lưới, hoặc nút): vẽ lại theo tường, tầng, lưới hiện tại. Tường / cột / dầm / sàn bị cắt + phía sau, mặt đứng: R5b — [sections.md](sections.md).

## Ca kiểm thử (Core)

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Sinh tầng | cos tầng 1 = 0, cao `3x3600 3300`, cos nền −450 | Nền −450, Tầng 1 0, Tầng 2 3600, Tầng 3 7200, Tầng 4 10800, Mái 14100 |
| Cao tường | Tầng 2 (3600 → 7200), dầm 400 | cao tầng 3600, cao tường 3200, chân 3600 |
| Chữ cos | 0 / 3600 / −450 | `±0.000` / `+3.600` / `-0.450` |
| Chuyển cũ | chân 0, sàn trên 3600, dầm 400 | Tầng 1 0, Tầng 2 3600, dầm 400 |
| Hợp lệ | hai tầng cùng cos | báo lỗi |
| Tên mặt bằng | tầng "Tầng 2" → đổi tên "Lửng" | `MẶT BẰNG TẦNG 2` → `MẶT BẰNG LỬNG`; tên tự đặt giữ nguyên |
| Chữ cos | Tầng 2 cos 3600, lệch −50; đổi cos 3900 | `+3.550` → `+3.850` |
| Ô cos sàn | trục dọc 0/4000/8000, ngang 0/5000 | (2000, 2500) |
| Trích đoạn | lưới trục 0/4000/8000 × 0/5000, vùng tâm (4000, 2500) 9000 × 6000, 1:100 → 1:25 | phóng 4; dim 4000, 4000, tổng 8000; 5000 |
| Mặt cắt | lưới trên, đường cắt (−1000, 2500) → (9000, 2500); tầng Nền −450, 0, 3600, Mái 6900 | trục 1/2/3 tại 1000/5000/9000; dim 4000, 4000, 8000; cao tầng 450, 3600, 3300, tổng 7350 |
| Tường gắn tầng | tường Tầng 2 (3600→6900, dầm 400) rồi cos tầng 2 = 3900 | chân 3600 cao 2900 → chân 3900 cao 2600 |
