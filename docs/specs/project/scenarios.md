# Bản vẽ theo kịch bản (R5a)

ADR-0007 (bản vẽ đặt và in trên MODEL). Code: Core `TPArch.Core.Project/ScenarioViews.cs` (ViewCategories, ViewOverlays, ViewTemplate,
ScenarioView, ScenarioRules, ScenarioStorage), `TPArch.Core.Sheets/SheetFit.cs` (chọn khổ giấy) — test `ScenarioViewTests`;
module `TPArch.Module.Project` (`Services/ScenarioRenderer.cs`, `Services/ViewTemplateStore.cs`, `Commands/ProjectCommands.Scenarios.cs`,
`ViewModels/ProjectViewModel.Scenarios.cs`, `Views/ViewTemplatesDialog`); module Bộ bản vẽ cung cấp `ISheetPlacer` (Abstractions).

## Ý tưởng

Người dùng chỉ dựng MỘT mô hình trên mặt bằng tầng (`TPA_PLAN_VIEW`). Mọi bản vẽ khác của tầng (kiến trúc, kích thước, bố trí
nội thất, lát sàn, trần, định vị kết cấu) là **bản chép** của mặt bằng tầng, lọc theo **kịch bản** (giống View Template của Revit).
Sửa mô hình → bấm ⟳ → mọi bản chép chép lại. Không vẽ / sửa trên bản chép.

## Kịch bản (`ViewTemplate`, NOD `TPA_VIEWTEMPLATES`, tpa.viewtemplates v1)

```
{ items: [ { id, name, title, group, categories: [..], overlay } ] }
```

- `name`: tên trên tab ("Mặt bằng kiến trúc"); `title`: tên bản vẽ chữ hoa, ghép tên tầng phía sau ("MẶT BẰNG KIẾN TRÚC TẦNG 1");
  `group`: nhóm khung bản vẽ (Kiến trúc / Nội thất / Kết cấu / Điện nước / Khác — `SheetRules.Groups`, đánh số KT-01…).
- `categories` — hạng mục chép (`ViewCategories`):

| Id | Tên | Đối tượng |
| --- | --- | --- |
| grid | Lưới trục | `tpa.grid` |
| walls | Tường + cửa | `tpa.wall` (cửa nằm trong tường) |
| columns | Cột | `tpa.column` |
| beams | Dầm | `tpa.beam` |
| slabs | Sàn | `tpa.slab` |
| rooms | Tag phòng | `tpa.room` |
| furniture | Đồ nội thất | `tpa.furniture` |
| dims | Kích thước | Dimension của AutoCAD |
| annotations | Chữ, cos, ghi chú | DBText, MText, Leader, MLeader, Table; `tpa.levelmark`, `tpa.callout`, `tpa.sectioncut` |
| other | Nét khác | mọi entity còn lại (line, pline, hatch, block thường…) và loại dữ liệu TP-Arch chưa biết |

  KHÔNG BAO GIỜ chép: khung tên mặt bằng (`tpa.planview`), trích đoạn, khung mặt cắt, bản vẽ kịch bản khác, khung bản vẽ,
  danh mục bản vẽ, mọi bảng thống kê (`*schedule`).
- `overlay` — lớp vẽ thêm (`ViewOverlays`): không / lát sàn / trần (mục dưới).
- Bản vẽ chưa lưu kịch bản → bộ mặc định (Id cố định `tpl-*`, bản vẽ đã tạo vẫn trỏ đúng khi lưu lần đầu):

| Id | Tên | Nhóm | Hạng mục | Vẽ thêm |
| --- | --- | --- | --- | --- |
| tpl-kt | Mặt bằng kiến trúc | Kiến trúc | lưới, tường, cột, phòng, dim, chữ, nét khác | — |
| tpl-kth | Mặt bằng kích thước | Kiến trúc | lưới, tường, cột, dim, chữ | — |
| tpl-nt | Mặt bằng bố trí nội thất | Nội thất | lưới, tường, cột, phòng, đồ nội thất, chữ | — |
| tpl-ls | Mặt bằng lát sàn | Nội thất | lưới, tường, cột, chữ | lát sàn |
| tpl-tr | Mặt bằng trần | Nội thất | lưới, tường, cột, dầm | trần |
| tpl-kc | Mặt bằng định vị cột, dầm, sàn | Kết cấu | lưới, tường, cột, dầm, sàn, dim | — |

- Hợp lệ: ≥ 1 kịch bản; tên không trống, không trùng (không phân biệt hoa thường); có tên bản vẽ; ≥ 1 hạng mục.

## Bảng kịch bản (`TPA_VIEW_TEMPLATES`, nút ⚙ Kịch bản…)

Cửa sổ giữa màn hình: trái = danh sách kịch bản (tên · nhóm · "n bản vẽ" / "chưa dùng"), **+ Chép thành mới** (chép kịch bản đang
chọn, Id mới, tên "… (2)"), **− Xóa** (chỉ kịch bản chưa có bản vẽ dùng, còn ≥ 1). Phải = tên, tên bản vẽ, nhóm khung, vẽ thêm,
lưới ô tích hạng mục (2 cột). **Lưu & cập nhật bản vẽ** = ghi NOD + `ViewUpdater.UpdateAll` (mọi bản vẽ kịch bản chép lại theo
kịch bản mới). Lỗi hợp lệ hiện chữ đỏ ở đáy, không đóng.

## Tạo bản vẽ (`TPA_SCENARIO_VIEW`)

Tab **Khung nhìn**, mục "Bản vẽ theo kịch bản": danh sách kịch bản có ô tích (mặc định chỉ "Mặt bằng kiến trúc"), ô **Tầng**
("Mọi tầng đã có mặt bằng" hoặc một tầng), ô **Đặt sẵn vào khung bản vẽ** (mặc định bật), nút **▦ Tạo bản vẽ** (tắt khi chưa tích
kịch bản nào). Gõ lệnh trực tiếp: liệt kê kịch bản → "1,3" / "*"; tầng (0 = mọi tầng); Đặt vào khung [Có / Không].

1. Tầng nguồn = tầng có khung mặt bằng (`tpa.planview`); tầng chọn riêng mà chưa có mặt bằng → cảnh báo; không tầng nào → dừng
   ("bấm Mặt bằng tầng trước").
2. Khung bao một bản vẽ (toạ độ lưới): `SourceRegion` = khung bao lưới + bóng tên (`ViewRules.GridBounds`) nới 2 × chữ;
   `ContentBounds` = thêm phần tên bản vẽ + tỷ lệ phía dưới.
3. Có khung: `SheetFit.Choose` chọn khổ NHỎ NHẤT A3 → A2 → A1 → A0 (nằm ngang) có vùng vẽ ≥ khung bao, ở tỷ lệ bản vẽ (Cài đặt).
   Vùng vẽ = trong lề trái 25 / lề 10 mm, phía trên dải khung tên 46 mm, chừa 8 mm (× tỷ lệ). Không khổ nào đủ → A0 + cảnh báo
   "nên đổi tỷ lệ". Bản vẽ đặt GIỮA vùng vẽ.
4. Bấm **một điểm** = góc trái dưới ô đầu. Xếp bảng: cột = tầng (dưới → trên, sang phải), hàng = kịch bản (xuống dưới).
   Bước ô: có khung = khổ giấy + 30 mm × tỷ lệ; không khung = khung bao + max(5000, 30 %).
5. Mỗi ô: block bản vẽ (layer chữ), dữ liệu `tpa.scenarioview` v1 { id, templateId, levelId, planHandle, title (rỗng = tự),
   scale (0 = tỷ lệ tầng nguồn — từ B6c3; trước B6c = Cài đặt), sheetHandle }. Có khung → `ISheetPlacer.CreateSheet` (module Bộ bản vẽ): tên "Mặt bằng kiến trúc tầng 1",
   nhóm theo kịch bản, cuối nhóm, đánh số lại cả bộ; handle khung ghi vào bản vẽ. Không có module Bộ bản vẽ → cảnh báo, bản vẽ vẫn tạo.

## Nội dung bản vẽ (`ScenarioRenderer`)

- Lưới nguồn = block lưới của khung mặt bằng tầng (theo `planHandle`; mất → khung mặt bằng cùng tầng, ghi lại handle).
  Người dùng MOVE / ROTATE mặt bằng → ⟳ vẫn chép đúng.
- Chép: entity cấp ngoài cùng của Model, ĐANG HIỆN, thuộc hạng mục kịch bản, khung bao giao vùng chép → DeepClone vào block ẩn danh
  lồng; block lồng xoay −góc lưới, dời −gốc lưới (gốc block bản vẽ = giao trục đầu, góc 0); XCLIP theo vùng chép.
- Tên bản vẽ + "TL 1:n" dưới lưới (bố cục như mặt bằng tầng, gạch chân đôi).
- **Lát sàn**: mỗi phòng của tầng (điểm tag trong vùng): hatch "_USER" theo vật liệu sàn (`ScenarioRules.FloorPattern`) — có "AxB"
  (600x600, 800 × 800; cạnh 50–2000) → lưới ô A; "gỗ" / laminate / parquet → nét song song 150; gạch / đá / granite / ceramic /
  porcelain không ghi cỡ → lưới 600; còn lại (láng, sơn, trống) → không hatch. Gốc hatch = đỉnh đầu phòng, góc = góc lưới.
  Ghi chú giữa phòng (dòng cách 1,6 × chữ, dòng đầu 1,2 × chữ): "P3. WC" / vật liệu sàn / cos sàn hoàn thiện ("+3.580").
- **Trần**: hatch theo vật liệu trần (`CeilingPattern`): "AxB" → lưới ô; "thả" / "tấm" → lưới 600; trần phẳng → không hatch.
  Ghi chú: tên phòng / vật liệu trần / "TRẦN +6.280" (cos sàn hoàn thiện + cao trần).
- Hatch / ghi chú vẽ TRƯỚC nét chép (nằm dưới). Hatch lỗi (biên tự cắt…) → bỏ hatch phòng đó + cảnh báo.
- Cảnh báo, chỉ vẽ tên: tầng đã xóa; tầng chưa có mặt bằng; kịch bản đã xóa.

## Cập nhật (⟳, `TPA_VIEW_UPDATE`)

Nút ⟳ đầu khung / tab: TPA_WALL_REGEN → TPA_COMPONENT_REGEN → TPA_ROOM_UPDATE → **TPA_VIEW_UPDATE** → TPA_SHEET_UPDATE (mô hình
trước, khung nhìn sau). `ViewUpdater.UpdateAll` chép lại mọi bản vẽ kịch bản sau trích đoạn: giữ vị trí / góc người dùng đặt,
tỷ lệ block về 1; bản COPY dùng chung block → tách block riêng. Tự chạy sau lưu tầng / lưới / kịch bản.

## Ca kiểm thử (Core, `ScenarioViewTests`)

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Mặc định | `Defaults()` | 6 kịch bản hợp lệ; KT không có đồ nội thất, NT có; LS vẽ thêm lát sàn; KC có dầm |
| Hợp lệ | trùng tên + kịch bản không hạng mục | 2 lỗi |
| Hạng mục | tpa.wall / tpa.furniture / tpa.levelmark / tpa.planview / tpa.roomschedule / loại lạ / null | walls / furniture / annotations / "" / "" / other / null |
| Tên | kịch bản KT, Tầng 1; tên tự đặt "MB tầng trệt" | "MẶT BẰNG KIẾN TRÚC TẦNG 1", khung "Mặt bằng kiến trúc tầng 1"; "MB tầng trệt" |
| Hatch sàn | "Gạch ceramic 600x600" / "Granite 800 × 800" / "Sàn gỗ công nghiệp" / "Gạch chống trơn" | lưới 600 / lưới 800 / nét 150 / lưới 600 |
| Không hatch | "Láng xi măng", "", trần "Thạch cao khung chìm" | null; trần "Trần thả 600x600", "Tấm nhôm thả" → lưới 600 |
| Ghi chú | P3 WC, cos tầng 3600, hạ −20, trần 2700 | "P3. WC" · vật liệu · "+3.580"; "TRẦN +6.280" |
| Khổ giấy | 30000 × 20000 ở 1:100 | A3, vùng vẽ (3300, 6400)–(40200, 27900); 40000 × 20000 → A2; 200000 → A0 không vừa; gốc khung (−6750, −7150) |

## Chưa làm (R5b+)

- Mặt cắt / mặt đứng có tường, sàn, dầm bị cắt (R5b); 3D (R5c).
- Bản vẽ kịch bản chưa có ký hiệu cos sàn riêng (cos đặt bằng `TPA_LEVELMARK` trên mặt bằng tầng được chép theo hạng mục chữ).
- Tên tự đặt / tỷ lệ riêng cho từng bản vẽ: có trường dữ liệu, chưa có ô sửa.
