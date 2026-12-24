# Vẽ ở mọi hình: mặt bằng · mặt cắt · mặt đứng (chặng VH)

Trạng thái: **VH1 đã code + thử thật 24/12** (sàn, dầm, tường, cột). VH2: cửa, cửa sổ, hốc. VH3: len, chỉ trần, đồ, trần giật cấp, rèm.

Người dùng 24/12: "mọi công cụ đều có thể giúp người dùng tạo nhanh các cấu kiện nhanh một cách tự do ở mọi diện của bảng vẽ, mặt bằng, cắt, đứng,... ví dụ có thể vẽ dầm, sàn,... tự do ở mặt cắt chẳng hạn"
(AGENTS mục 36) và "tool không được ngăn cản, hoặc undo, hay chặn người dùng thao tác tự do" (mục 37). Các mục dưới là AI tự chốt theo hai câu đó và câu "tùy chỉnh lại tool tùy ý bạn".

## 1. Công tắc hình

- Ba nút **Bằng · Cắt · Đứng** ở đầu tab Kiến trúc, Nội thất (`DrawViewSwitch`). Một lựa chọn chung, nhớ trên máy (`draw.view`).
- Cùng nút, cùng lệnh, cùng kiểu (T110, S100, DM200x300, C200): hình đang chọn quyết định vẽ gì. Nút đổi hình minh họa theo (Core `DrawViews.Picture`); công cụ chưa vẽ được ở hình đó thì mờ hình đi nhưng vẫn bấm
  được, chạy như mặt bằng.
- Đang vẽ vẫn đổi được: bấm nút, hoặc từ khóa **M** Mặt bằng · **C** Mặt cắt · **D** Mặt đứng (cùng chữ với Chỉ trần). Không có phím một chạm: chữ E, C… nuốt mất chữ đầu của END, CEN.

## 2. Đối tượng trên mặt cắt

Vẽ rời, **không cần tầng, trục hay mặt bằng** (mục 34). Mỗi món là polyline kín thường của AutoCAD + hatch + lớp trát, đúng quy ước hình triển khai (mục 30):

| Món | Hình |
| --- | --- |
| Sàn, dầm, cột | một polyline kín, layer cấu kiện, hatch bê tông |
| Tường | lõi = polyline kín + hatch vật liệu; mỗi lớp trát = một polyline mảnh, không hatch |
| Mặt đứng / nét thấy | một polyline kín trên layer nét thấy, mặc định không hatch |

- Thứ tự chồng: trát → tường → bê tông.
- **Hình trên bản vẽ là nguồn chuẩn.** Dữ liệu trong XData (`TPA_MC` ở polyline chính, `TPA_MC_NET` ở hatch / lớp trát) chỉ giữ thứ hình không nói được: loại, kiểu, vật liệu, phần dầm nằm trong sàn. Số đo luôn đọc lại từ hình.
- Đối tác mở bằng AutoCAD thường: polyline, hatch, sửa như nét của họ.

## 3. Cách vẽ

| Món | Bấm | Tự làm |
| --- | --- | --- |
| Sàn | nhiều điểm như PLINE theo mặt sàn (F: theo đáy), Enter xong | bề dày xuống dưới; lên xuống bậc = sàn giật cấp, một nét kín |
| Dầm | một lần bấm; **R** Nhìn dọc = bấm hai đầu | treo dưới sàn gần nhất, mặt trên bằng mặt sàn, chỉ vẽ phần dưới đáy sàn |
| Tường, cột | một lần bấm | đầy từ mặt sàn tới đáy dầm / đáy sàn trên; không có gì để chạm thì cao theo ⚙ |
| Tường mặt đứng | hai mép | như trên |

- **Vẽ thứ tự nào cũng được**: sàn / dầm vẽ sau thì món đứng dưới tự nhường phần nằm trong nó (U lùi cả hai).
- **Con trỏ tự nắn** khi rê tự do, trong 6 điểm ảnh: mặt sàn gần ngang → ngang; mép / tim thẳng hàng với dầm, cột, trục có sẵn (nét dóng xanh); giữa khoảng trống; khoảng cách ra số tròn theo độ phóng. **Điểm bắt OSNAP và số gõ
  giữ đúng tuyệt đối.** (Core `SectionSteering`, `SnapWatch`.)
- **Dim tạm** hai bên + cao / dài; **Tab** gõ số ngay trên dim. Gõ cao = giữ cho các món sau; icon *Tự chạm* để về tự động.
- **F** đổi mép canh, **R** xoay / đổi cạnh, **U** lùi từng món, **N Từ nét**: polyline kín có sẵn thành cấu kiện tại chỗ; sàn nhận cả LINE / polyline hở làm mặt sàn.
- Kiểu dùng chung với mặt bằng: chọn T220 ở tab là mặt cắt cũng vẽ T220. Gõ cỡ trùng một kiểu = chọn kiểu đó; không trùng = cỡ riêng, không cần đặt tên.
- Nhớ theo loại + hình: kiểu, canh, cao gõ tay, trát, hatch, tỷ lệ (`components.section.*`).
- Nét quanh chỗ vẽ đọc một lần lúc vào lệnh (20 000 nét: 63 ms). Vẽ được trên nét CAD thường, mặt cắt triển khai, xref.

## 4. Bảng nhỏ

Mẫu của chặng BH3 (bảng nhỏ bằng hình): **hình của món, số gõ thẳng trên đường dim** (`DimFigure`) → hàng ô kiểu → một hàng icon (canh, xoay, tự chạm, trát, hatch, nét thấy) → ▸ Vật liệu, Tỷ lệ.
Lúc vẽ và lúc chọn cùng bố cục. Chọn nhiều món: số khác nhau hiện "—", gõ là áp cho cả loạt. Đổi cỡ giữ nguyên mép đang canh; món đã xoay đổi theo hướng của nó.

## 5. Sửa bằng lệnh AutoCAD

Tool **nhận lại** hình vừa sửa (`TPA_PART_SYNC_AUTO`), không trả về:

| Thao tác | Kết quả |
| --- | --- |
| MOVE, ROTATE, MIRROR, SCALE, STRETCH, grip | số đo, lớp trát, hatch theo hình mới; trùng kiểu nào thì mang tên kiểu đó, không thì cỡ riêng |
| COPY, dán | món mới, đủ dữ liệu; chép riêng nét viền thì tự có hatch, trát |
| ERASE | xóa nét viền thì hatch, trát đi theo; OOPS trả đủ. Ctrl+Z một lần |
| Dời riêng hatch / lớp trát | thành nét của người dùng: không kéo về, không bị xóa theo; bật lại hatch / trát thì có nét mới |
| Xóa riêng hatch / trát | coi như tắt |
| EXPLODE, BREAK | nét thường, tool thôi quản, không khôi phục |
| Đổi màu, layer, kiểu nét (Properties) | giữ nguyên |

Chọn bằng bấm nét viền là đủ để dời cả món (hatch liên kết đi theo). Bấm hatch thì AutoCAD chọn riêng hatch; bảng nhỏ vẫn mở đúng món.

## 6. Biết trước

- Sửa kích thước một kiểu trong Bảng kiểu không đổi món đã vẽ trên mặt cắt (muốn đổi thì chọn rồi bấm ô kiểu).
- Tắt rồi bật *Nét thấy*: lớp trát lấy lại theo kiểu, số trát gõ tay không nhớ.
- UCS xoay: chưa hỗ trợ trên mặt cắt.
- Esc lúc danh sách Vật liệu / Tỷ lệ đang mở thì đóng luôn cả bảng.
- Hàng ô kiểu tường trên tab không đổi gì ở mặt đứng (mảng tường không thấy bề dày).
- STRETCH có khung chứa tâm hatch thì AutoCAD dời hatch đó (cách AutoCAD vốn chạy).

## 7. Code

Core `Sections/`: `SectionPart` (dữ liệu), `SectionPlacer` (hình tại con trỏ), `SectionSteering` (nắn con trỏ), `SectionScene` (tra nét quanh), `SectionShapes` (đo, lớp trát, dải sàn), `SectionPartEdits` (đổi số trên hình),
`SectionSetup` (nhớ). Cad `Sections/`: `SectionWriter`, `SectionSync`, `SectionSceneReader`, `SectionEntities`. Module Cấu kiện: `SectionDrawSession`, `SectionPartJig`, `SectionPartPanelHost`; tường gọi qua `ISectionDrawer`
(module không tham chiếu nhau).

Món mới ở VH2, VH3 dùng lại: `SectionScene` để chạm, `SectionSteering` để nắn, `DimFigure` cho bảng nhỏ, `SectionSync` để nhận lại sửa tay.

## 8. Kiểm

- Core `tests/…/Sections` (152 test). Robot AutoCAD 2021: `ve-mat-cat`, `ve-mat-cat-2`, `ve-mat-cat-3`, `sua-mat-cat`, `sua-mat-cat-2`, `sua-mat-cat-3`, `mat-bang-cau-kien`.
- Người dùng thử: F 2191–2202.
