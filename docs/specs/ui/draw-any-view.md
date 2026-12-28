# Vẽ ở mọi hình: mặt bằng · mặt cắt · mặt đứng (chặng VH)

Trạng thái: **VH1 đã code + thử thật 24/12** (sàn, dầm, tường, cột). **VH2 đã code + thử thật 25/12** (cửa, cửa sổ, lỗ thủng, hốc — mục 9). **VH3 đã code + thử thật 25/12**: chỉ trần, len (mục 10), đồ nội thất (mục 11), trần giật cấp, khe rèm, khe LED (mục 12).

Người dùng 24/12: "mọi công cụ đều có thể giúp người dùng tạo nhanh các cấu kiện nhanh một cách tự do ở mọi diện của bảng vẽ, mặt bằng, cắt, đứng,... ví dụ có thể vẽ dầm, sàn,... tự do ở mặt cắt chẳng hạn"
(AGENTS mục 36) và "tool không được ngăn cản, hoặc undo, hay chặn người dùng thao tác tự do" (mục 37). Các mục dưới là AI tự chốt theo hai câu đó và câu "tùy chỉnh lại tool tùy ý bạn".

## 1. Đổi hình

- **Trên dòng lệnh, không có nút trên tab** (người dùng 28/12: "các tab không còn phân chia ra mặt bằng, mặt đứng, mặt cắt nữa vì người dùng có thể thay đổi chức năng đó nhanh dưới thanh command"). Lời nhắc
  đầu của mọi lệnh vẽ có **M** Mặt bằng · **C** Mặt cắt · **D** Mặt đứng (chỉ hiện hai hình còn lại; cùng chữ với Chỉ trần). Bấm chữ đó trên dòng lệnh cũng được. Không có phím một chạm: chữ E, C… nuốt mất chữ
  đầu của END, CEN.
- Một lựa chọn chung cho mọi lệnh: đã sang mặt cắt thì tường, dầm, sàn, cửa, đồ bấm sau đó vẽ tiếp trên mặt cắt. Đầu tab và bảng nhỏ ghi rõ ("Vẽ tường · Mặt cắt").
- Chỉ nhớ trong phiên AutoCAD. Mở lại AutoCAD thì về mặt bằng, vì trên tab không còn chỗ nào báo hình đang chọn.
- Cùng nút, cùng lệnh, cùng kiểu (T110, S100, DM200x300, C200). Công cụ chưa vẽ được ở hình đó thì chạy như mặt bằng.
- Đồ nội thất và chỉ trần có thêm ô hình trong bảng nhỏ (Bằng · Đứng · Bên; Mặt bằng | Mặt cắt).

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

- Core `tests/…/Sections` (457 test), `Interior/MoldingSpotsTests` (19 test).
- Robot AutoCAD 2021, VH1: `ve-mat-cat`, `-2`, `-3`, `sua-mat-cat`, `-2`, `-3`, `mat-bang-cau-kien`. VH2: `cua-mat-cat`, `-2`, `-3` (đặt), `sua-cua-mat-cat`, `-2` … `-5` (bảng nhỏ, dời / chép / xóa, cả cụm, vẽ thứ tự nào cũng được, mặt đứng).
  Thân cửa một khối: `than-cua`, `-2`, mẫu mặt đứng / mặt cắt của mã cửa: `mau-cua-mat-cat`.
  VH3: `chi-len-mat-cat`, `chi-len-mat-dung`; `do-mat-cat`, `do-mat-dung`, `sua-do-mat-cat`, `-2`; `tran-mat-cat`, `-2`, `tran-mat-dung`, `sua-tran-mat-cat`, `-2` … `-5`.
- Người dùng thử: F 2191–2202 (VH1), F 2203–2212 (VH2), F 2213–2217 (thân cửa một khối, mẫu), F 2218–2221 (chỉ trần, len), F 2222–2227 (đồ nội thất), F 2228–2234 (trần).

## 9. Cửa, cửa sổ, hốc (VH2)

Cùng nút **Đặt cửa**, **Hốc tường**, cùng mã cửa (D1, S1…) và cùng bộ số hốc với mặt bằng. Mọi điều dưới đây là AI tự chốt (người dùng đổi lại được), hình theo quy ước hình triển khai đã duyệt (AGENTS mục 30).

### Đặt

| Hình | Bấm | Tự làm |
| --- | --- | --- |
| Mặt cắt | **một lần bấm vào tường** (con trỏ cách tường tới 24 điểm ảnh vẫn nhận) | ô nằm gọn trong bề dày tường hoàn thiện, đáy theo cao đáy của mã cửa tính từ sàn; tường tự hở, có lanh tô, đà dưới bậu (cửa sổ), vữa bọc, **thân cửa**: mẫu Mặt cắt của mã cửa, chưa có mẫu thì khung + kính hoặc khuôn + cánh. Phía mở theo phía con trỏ, **V** đổi phía; **F** chỗ trong tường |
| Mặt cắt, hốc | như trên, miệng ở phía con trỏ, **F** Đổi phía | tường khoét vào đúng bề sâu, vữa hở ở miệng hốc |
| Mặt đứng | một lần bấm, **F** Canh mép | biên dạng ô đúng cỡ (một polyline kín trên layer cửa), dim tới mép tường và ô bên cạnh; mã cửa có mẫu Mặt đứng thì vẽ mẫu, **V** lật trái – phải |

- Sàn để tính cao đáy: chân tường, hoặc mặt sàn nối vào cạnh tường ngay dưới con trỏ (tường ngoài chạy suốt nhiều tầng: đúng sàn của tầng đang chỉ).
- Chỗ quen đã có ô khác, hoặc không có sàn → đáy theo con trỏ (số tròn). Đè lên ô đang có thì không vẽ, báo một dòng.
- **Vẽ trước, tường sau** cũng được: ô ở chỗ trống đứng riêng (chỉ có khung, kính); tường vẽ qua sau tự hở, ô nở theo bề dày tường.
- **Tab** gõ cao đáy, cao ngay trên dim: giữ cho các ô sau. **N Từ nét**: polyline kín có sẵn trên tường thành ô, giữ nguyên hình. **U** lùi từng ô, tường liền lại. **M / C / D** đổi hình ngay trong lệnh.
- Nhớ trên máy: mã cửa, cao đáy, lanh tô, khung theo loại + hình; phía mở, phía hốc (`components.section.<loại>.<hình>.flip`) nhớ riêng với mặt bằng.

### Thân cửa là một khối

Bấm chỗ nào trên cửa cũng là **cả cửa**: khung, kính, cánh (hoặc mẫu của mã cửa) là MỘT block `…_CUA_<mã>_MC / _MD`, cùng block với hình triển khai và bảng cửa. Chưa có mẫu: block hình mặc định theo cỡ (`…_CUA_CUASO_MC_60x1400`),
mọi cửa cùng cỡ dùng chung.

- Trước đó thân là các nét rời: bấm kính rồi MOVE thì AutoCAD chỉ dời nét kính. Không dùng GROUP: bật / tắt nhóm (PICKSTYLE) là cài đặt của người dùng.
- Quét mẫu, bỏ mẫu, xoay / lật mẫu, đổi **Trong tường** ở cửa mặt bằng, hoặc sửa block bằng BEDIT: cửa cùng mã đã vẽ trên các hình đổi theo ngay. Số đo và chỗ đã canh riêng của từng cửa giữ nguyên.
- Ba nút **Sát mặt trái · Giữa · Sát mặt phải** tường: trái, phải đúng như đang thấy trên hình. Nút đổi phía mở chỉ hiện khi cửa có mẫu (hình mặc định hai phía như nhau).

### Bảng nhỏ

Hình cột tường có ô, số gõ trên dim: cao, cao đáy, lanh tô trên, đà dưới, sâu hốc (mặt cắt); rộng, cao, cao đáy (mặt đứng). Hàng icon: chỗ trong tường (ba nút) · lanh tô trên · đà dưới bậu · khung, cánh cửa. Đổi mã cửa: cao đáy, lanh tô người dùng đã
gõ khác mã cũ thì giữ, trừ khi đổi cửa đi ↔ cửa sổ. Chọn **tường** đang có cửa rồi đổi bề dày, trát, cao: cả cột tường đổi, các ô trên đó theo.

### Sửa bằng lệnh AutoCAD

| Thao tác trên ô | Kết quả |
| --- | --- |
| MOVE, grip, STRETCH dọc tường (bấm nét ô hay bấm thân cửa đều được) | chỗ cũ liền, chỗ mới hở; thân cửa, lanh tô theo |
| Dời ngang riêng thân trong bề dày tường | ô đứng yên, thân lệch đúng chừng đó; bấm một trong ba nút chỗ trong tường thì về chỗ canh sẵn. Sang tường mỏng hơn mà thò ra ngoài cũng về chỗ canh sẵn |
| Dời / chép sang tường khác | tường cũ liền (dời), tường mới hở; ô ở đúng chỗ người dùng đặt, bề ngang theo tường mới |
| Dời ra ngoài tường, xoay, lật, phóng thân | vẫn là cửa, đứng riêng đúng chỗ vừa thả; đưa vào tường lại thì hở lại |
| Dời, chép, lật, xoay, phóng **cả cụm** tường + ô | không đổi gì ngoài chỗ đứng |
| ERASE nét ô hoặc thân cửa | xóa cả cửa, tường liền; OOPS thì hở lại; Ctrl+Z một lần |
| Xóa riêng lanh tô, vữa bọc, hatch | coi như tắt, không vẽ lại |
| EXPLODE thân cửa | nét thường, ô và chỗ hở giữ nguyên; bật icon **Khung, cánh cửa** thì có thân mới |
| Đổi thân sang block khác (Properties, BLOCKREPLACE) | giữ block của người dùng, vẫn đi theo cửa |
| EXPLODE, BREAK, TRIM nét ô | nét thường; tường giữ nguyên chỗ hở |

- Tường chỉ liền lại khi hai mảnh quanh ô còn đúng chỗ lúc khoét. Người dùng đã sửa mảnh tường khác đi thì tool để yên.
- Một ô trên một chỗ tường. Hai hốc đối lưng hai mặt tường thì được.

### Biết trước

- Tường chỉ là nét CAD, tường của mặt cắt triển khai: ô đứng riêng, không khoét. Tường hai lớp: chỉ khoét lớp có ô.
- Mảng tường mặt đứng có hatch: hatch không tự hở ở ô.
- Chỉ dời sàn thì cao đáy ghi trên bảng nhỏ là số cũ tới lần sửa ô kế tiếp.
- Đổi **cỡ** một mã cửa trong Bảng kiểu không đổi ô đã vẽ trên mặt cắt (như mục 6); đổi **mẫu** thì có.
- BEDIT block hình mặc định chỉ đổi các cửa cùng cỡ đang dùng block đó. Muốn cả mã cửa đổi thì quét hình đó làm mẫu.

### Code

Core `SectionHole` (dữ liệu ô), `SectionHoles` (nét của ô, bật / tắt), `SectionWallSet` (khoét, liền, dời nhiều ô một lượt, đổi cả cột tường), `SectionFrame` (hệ trục của ô đã xoay / lật), `SectionBody` (thân cửa: cỡ, chỗ trong tường, thế đứng, ô đi theo thân). Cad `SectionDoors`: cửa trên hình theo mẫu của mã. Cad `SectionSync.Reseat`: nhận lại
tường và món khác trước, rồi liền chỗ cũ + hở chỗ mới trong một lượt. Module Cấu kiện `SectionPartEditor`: bảng nhỏ sửa nhiều món. Module Tường cho mượn mã cửa và bộ số hốc qua `IOpeningCatalog`.

## 10. Chỉ trần, len (VH3)

Cùng nút **Chỉ trần**, **Len tường**, cùng mẫu (CT1, L1…) và cùng bảng nhỏ với mặt bằng. Người dùng đã chốt cách bấm nhiều điểm trên mặt cắt ngày 21/12 (spec `interior/ceiling-molding.md` lượt 3); phần còn lại
dưới đây là AI tự chốt, người dùng đổi lại được.

### Đặt

| Con trỏ ở | Bấm một lần thì |
| --- | --- |
| giữa phòng (mặt cắt), giữa mảng tường (mặt đứng) | **xong cả dải**, từ mặt tường hoàn thiện này sang mặt tường kia; chỉ sát đáy trần, len trên mặt sàn |
| sát tường (24 điểm ảnh, không quá 1/4 phòng) hoặc trong bề dày tường | bắt đầu từ góc phòng ở mặt gần nhất, biên dạng tự quay vào phòng; bấm tiếp các góc gấp, điểm cuối, Enter. Enter ngay = một biên dạng |
| chỗ trống | bắt đầu tại con trỏ, quay về phía dùng lần trước, **F** đổi phía |

- **Mặt đứng**: len dừng ở má cửa, hông tủ (đầu cụt), mỗi khúc một dải; gạt **Liền** thì chạy suốt. Chỉ trần chạy suốt trên cửa.
- **Mặt cắt đi qua cửa**: phía đó không có mặt tường bị cắt, nên đầu dải là đầu thấy.
- Điểm gõ số, điểm bắt đúng một chỗ (đầu nét, giao nét, tâm) giữ nguyên. Bắt giữa chừng một nét (gần nhất, vuông góc, giữa) hoặc trúng nét trong lòng tường thì chỉ, len vẫn nằm vào mặt vữa.
- Bấm lại chỗ đã có đúng dải đó: không vẽ trùng, báo một dòng. **U** lùi từng dải; Ctrl+Z một lần lùi cả lệnh.
- **Hai đầu**: bảng nhỏ có hình của dải theo đúng biên dạng đang chọn; bấm nửa trái hoặc nửa phải để đổi đầu đó: cắt → thấy → cụt. Hình này thay hai ô chữ "Đầu" của demo 21/12. Đầu trái, đầu phải nhớ riêng, mặt cắt và
  mặt đứng cũng nhớ riêng.
- Hình đang vẽ dùng chung với mọi công cụ (mục 1). Cách vẽ trên mặt bằng (bấm điểm, từ nét, phòng) vẫn nhớ riêng.
- [Tự do | Phòng] ẩn khi đang vẽ trên mặt cắt, mặt đứng; muốn gắn phòng thì chọn dải đã vẽ rồi gạt như cũ.

### Nhận ra phòng từ nét đang có

Sàn, trần là nét ngang chạy gần hết khoảng giữa hai mặt tường; mặt tường là nét đứng lên tới trần. Mặt bàn, tủ, cửa thấy ở tường phía sau không bị nhầm là phòng. Đúng cả trên bản vẽ của đối tác chỉ có LINE: hai nét đứng cách
nhau dưới 400 là bề dày tường. Trần có nhiều cao độ: lấy trần ngay trên con trỏ, mỗi cao độ một dải.

### Biết trước

- Dời cửa trên mặt đứng thì len đã vẽ không tự hở theo (mặt bằng thì có, spec `interior/skirting.md`): kéo đầu len, hoặc xóa rồi bấm lại.
- Bề cao tủ chạm trần thì khoảng giữa hai tủ được coi là một phòng riêng.

### Code

Core `SectionBays` (khoảng trống quanh con trỏ: mặt sàn / đáy trần, hai mặt tường, ô cửa — đồ vẽ sau này dùng lại), `MoldingSpots` (cả dải hay một góc, mặt hoàn thiện của tường, điểm bắt có phải một chỗ nhất định).
Module Nội thất `MoldingSectionSession` (vẽ), `MoldingSectionJig` / `MoldingRunJig` (rê), `MoldingRunView` (hình dải trên bảng nhỏ).

## 11. Đồ nội thất (VH3)

Cùng nút **Đặt đồ**, cùng thư viện, cùng bảng nhỏ với mặt bằng. Người dùng đã chốt ngày 23/12 (spec `interior/furniture-free-place.md` câu 6): đổi mặt ngay trong lệnh bằng phím hoặc ba ô hình, đứng trên nét sàn, hút mép tường,
chỉ mặt bằng được đếm, nhớ mặt đang dùng. Phần còn lại dưới đây là AI tự chốt, người dùng đổi lại được.

### Đặt

| Con trỏ ở | Món đứng ở |
| --- | --- |
| trong phòng (mặt cắt), trước mảng tường (mặt đứng) | trên mặt sàn, hoặc đúng **cách sàn** của món (tủ bếp trên). Gần tường, má cửa, món cùng cao độ thì áp sát; giữa khoảng trống, thẳng tim món khác thì hút |
| trong bề dày tường | sát mặt tường của phòng gần con trỏ hơn |
| hình chỉ có nét sàn, không có tường | trên nét sàn dài ngay dưới con trỏ |
| chỗ không có sàn, hoặc đang gạt **Tự do** | giữa đáy món ở đúng con trỏ |

- Đầu bảng nhỏ có ba ô hình của chính món đó: **Bằng · Đứng · Bên**. Bấm ô nào thì vẽ mặt đó. Đang ở mặt bằng mà bấm Đứng, Bên thì sang luôn mặt cắt hoặc mặt đứng (hình dùng lần trước), vẫn trong lệnh.
- **R** (hoặc gõ **E**) đổi mặt đứng ↔ mặt bên. Mặt đang vẽ nhớ riêng cho mặt cắt và cho mặt đứng.
- **Mặt bên** tự quay lưng vào tường gần hơn và áp sát tường đó. **F** quay lưng ra phía kia, chỉ với món đang cầm. Ở mặt đứng, F lật trái – phải.
- **Tab** đi theo dim: trái → rộng → phải → cách sàn.
- Năm ô món hiện hình nhìn từ trước khi đang ở mặt cắt, mặt đứng.
- Bấm lại đúng chỗ đã có đúng món đó: không vẽ trùng, báo một dòng.
- **S** lấy mẫu: một hình quét trên mặt cắt, mặt đứng được hiểu là mặt đang vẽ của món.
- Block thường của người dùng chỉ có một hình: không có ô Bên; đáy block đứng trên sàn; ô Cao ghi cao của hình, không gõ được.

### Sửa

| Thao tác | Kết quả |
| --- | --- |
| Bấm món | bảng nhỏ như ở mặt bằng, đầu bảng hai ô **Đứng · Bên**; số đo ảo tới tường, món bên cạnh, sàn, trần |
| Đổi rộng, sâu, cao | cạnh đang chạm tường, sàn, món khác đứng yên, món nở ra phía kia |
| Đổi mặt, đổi món | giữa đáy đứng yên; mặt bên quay lưng vào tường gần hơn |
| Gõ cách sàn | món lên, xuống đúng số đó |
| Tay nắm giữa | dời, qua được phòng khác, hút nhẹ tường, món bên cạnh. Tay lệch lên xuống một chút (24 điểm ảnh, nhiều nhất 300 mm) thì món vẫn đứng đúng sàn, món treo vẫn đúng cách sàn cũ; kéo lệch hẳn là nâng, hạ thật. Ctrl = không hút |
| MOVE, COPY, grip, ROTATE, MIRROR, SCALE của AutoCAD | đứng đúng chỗ thả, không bị kéo về sàn; bảng nhỏ ghi cách sàn đo thật |
| **Áp cho N món** | gồm cả hình của món đó trên mặt cắt, mặt đứng; hình nào giữ mặt nấy |

### Không đếm

Hình trên mặt cắt, mặt đứng không vào Bảng đồ nội thất, không thuộc phòng, không vào Triển khai phòng và đối chiếu file đối tác. Tên block khác nhau để đếm bằng lệnh AutoCAD cũng không lẫn: mặt bằng `TPA_NT_…`, mặt đứng / mặt bên `TPA_DO_…_TRUOC`, `_BEN`.

### Biết trước

- Hình trên mặt cắt không nối với món trên mặt bằng: dời, đổi cỡ bên này thì bên kia đứng yên.
- Chưa che khuất: món đứng trước món khác thì nét hai món chồng lên nhau.
- Mẫu chưa có hình mặt đứng, mặt bên thì vẽ khung bao; quét thêm mặt đó ở NÂNG CAO.
- Món chưa biết cao thì vẽ cao 750; gõ số **Cao** là đúng.

### Code

Core `FurnitureStanding` (phòng quanh con trỏ, chỗ đứng, đo lại phòng của món đã đặt, giữ sàn khi dời), `FurnitureFaceRules` (hình một mặt đúng như nhìn thấy, tên block). Dữ liệu `tpa.furnitureface`, cùng nội dung với `tpa.furniture` nhưng loại khác nên mọi chỗ
đếm đồ không thấy. Module Nội thất `FurnitureFaceScene` (đọc cảnh một lượt), `FurnitureFaceEdit` (đổi mặt, cách sàn). `FurniturePlaceJig`, `FurnitureMoveJig`, `FurnitureDimsHost` dùng chung cho mọi hình.

## 12. Trần giật cấp, khe rèm, khe LED (VH3)

Cùng ba nút **Giật cấp**, **Khe rèm**, **Khe LED** ở nhóm Trần. Đang vẽ mặt cắt hoặc mặt đứng thì vẽ thẳng lên hình đó, không cần phòng, tầng hay bộ triển khai; ở mặt bằng thì vẫn là cách vẽ trên trần của bộ Triển khai phòng.
Nét theo quy ước người dùng đã chốt 24/11: tấm thạch cao dày 10, nét khung xương cao 30 trên tấm, hatch thể hiện ty treo. Phần còn lại là AI tự chốt, người dùng đổi lại được.

### Hình

- Cả trần là **một polyline kín** chạy qua mọi bậc, khe, máng. Tấm đứng nằm phía cao; dây LED nằm trên máng, sau gờ. Ty treo là hatch đứng tới đáy sàn trên, chừa chỗ có dầm; mảng hẹp dưới 100 thì bỏ, mảng nào còn vẽ cũng có ít nhất một nét ty ở giữa.
- Bề rộng đo giữa các **mép nhìn thấy từ dưới**, đúng số người dùng đo lại bằng DIM.
- Số ban đầu giống hình triển khai: rìa 600, giật 100, máng 150, gờ 60; khe rèm rộng 200, sâu 150; khe LED rộng 150, sâu 200. Gõ số nào thì lần sau nhớ số đó, mặt cắt và mặt đứng dùng chung.

### Đặt

| Con trỏ ở | Bấm một lần thì |
| --- | --- |
| trong phòng (mặt cắt), trước mảng tường (mặt đứng) | **xong cả trần**, từ mặt tường này sang mặt tường kia. Cao như cao trần mặc định của phòng, tự thấp hơn đáy dầm. Khe rèm vào phía tường gần con trỏ, khe LED ở ngay con trỏ |
| dưới một trần đã vẽ | hình đang chọn **thêm thẳng vào trần đó**: giật cấp, khe rèm, khe LED chung một tấm |
| chỗ không đủ hai mặt tường | bấm hai đầu trần, cao theo điểm bấm đầu; khe rèm ở đầu bấm trước |

- Nhận phòng như mục 10: phòng chỉ có nét CAD thường cũng được.
- Đổi hình ngay trong lệnh: bốn ô **Phẳng · Giật cấp · Khe rèm · Khe LED** trên bảng nhỏ.
- **Tab** gõ số trên dim (rộng rìa / khe, khoảng cách hai bên khe LED, cao trần). Gõ cao trần = giữ cho các lần sau; xóa trống = tự theo sàn trên.
- **F** gờ hắt giấu đèn, **R** giữa cao ↔ giữa thấp, **U** lùi từng lần bấm, **M / C / D** đổi mặt bằng / cắt / đứng.
- **N Từ nét**: nét có sẵn (LINE, ARC, polyline) = mặt dưới trần, dốc hay cong đều được → trần áp mái, trần vòm chỉ cần vẽ một nét; vòng kín có sẵn = cả tấm trần, giữ nguyên hình. Vẽ từ bên nào, chiều nào cũng được. Nét chạy lùi thì bỏ qua, báo một dòng.
- Bậc, khe do tool thêm mà chạm sàn, dầm thì tự nông lại cho đủ chỗ tấm và khung xương. **Số người dùng gõ thì giữ đúng**, dù chạm.
- Chỗ đó đã có khe, hết chỗ: không vẽ, báo một dòng. Trần người dùng đã sửa thành hình khác (dốc, vòm, thêm đỉnh): không vẽ chồng, nhắc bấm một ô hình để dựng lại.

### Bảng nhỏ

Hình là một phòng nhìn cắt với đúng các bậc và khe đang có. Số gõ trên dim: rộng từng khoảng, cao từng bậc, cao trần; **gõ 0 = bỏ khoảng / bậc đó**. Đổi rộng một khoảng thì khoảng rộng nhất nhường chỗ, hai đầu trần đứng yên.

- Trần đã vẽ: bấm một ô hình = thêm hình đó, bấm lại = bỏ; **Phẳng** = bỏ hết.
- Hàng icon: khít hai tường + cao theo sàn trên · khung xương, ty treo · gờ hắt · giữa cao ↔ giữa thấp · lật trái – phải · nét thấy.
- **NÂNG CAO**: máng hắt phóng to, gõ rộng máng, cao gờ, dày tấm.

### Sửa bằng lệnh AutoCAD

| Thao tác | Kết quả |
| --- | --- |
| Kéo một đỉnh, một cạnh (tay nắm), STRETCH một khúc | phần còn lại đi theo để tấm vẫn đều bề dày: kéo mép = đổi rộng, kéo tấm đứng = đổi rộng máng, kéo đầu gờ = đổi cao gờ. Khung xương, đèn, ty treo theo |
| Kéo cả một đầu trần lên hoặc xuống | **trần dốc**: khung xương song song mặt tấm, ty treo vẫn đứng thẳng tới đáy sàn |
| Thêm đỉnh, sửa thành hình bất kỳ | giữ đúng hình đó, khung xương và ty treo theo mặt trên của nó. Bảng nhỏ ghi "hình tự do", không có số; bấm một ô hình = dựng lại hình đó ngay tại chỗ |
| Uốn cong một cạnh | **trần vòm**: khung xương, ty treo chạy theo đường cong; vòm chạm sàn thì ty treo dừng ở đó. Bảng nhỏ như trên |
| MOVE, COPY, MIRROR, ROTATE, SCALE: riêng nét bao hay cả cụm | đủ khung xương, đèn, ty treo ở chỗ mới; ty dài ngắn theo sàn ở đó. Đã xoay, lật, phóng vẫn gõ số được |
| ERASE nét bao | xóa cả trần; OOPS về đủ, còn nguyên màu đã đổi. Ctrl+Z một lần |
| Xóa riêng một mảng ty treo, một dây LED, khung xương | coi như tắt, không vẽ lại; icon **Khung xương, ty treo** bật lại |
| Đổi màu, layer từng nét | giữ nguyên |
| EXPLODE nét bao | nét thường |

### Biết trước

- Hình tự do không biết máng nằm đâu nữa: dây LED giữ nguyên chỗ; chép riêng nét bao của hình đó thì bản chép không có đèn.
- Xóa riêng một mảng ty treo rồi đổi hình trần: thứ tự mảng đổi thì mảng bị tắt có thể là mảng khác.
- Sàn vẽ sau, phía trên trần có sẵn: ty treo chưa có ngay. Sửa trần một lần, hoặc bấm icon khít hai tường, là có.
- Tắt rồi bật gờ hắt: máng, gờ về 150 / 60.
- Trần phẳng không có nút riêng trên tab: vào một trong ba nút rồi bấm ô **Phẳng**.
- Chép riêng một mảng ty treo: thành hatch thường.
- Trần vẽ ở đây là nét của hình đó, không sang bộ Triển khai phòng và mặt bằng trần.

### Code

Core `SectionCeiling` (dữ liệu), `SectionCeilings` (hình ↔ số, khung xương, đèn, ty treo, kéo một phần thì phần kia theo, hình tự do), `SectionCeilingEdits` (số ban đầu, thêm / bỏ hình, gõ số), `SectionCeilingLines` (Từ nét),
`SectionCeilingPlacer` (chỗ đặt, cao độ, đo lại, khít tường, dựng lại), `SectionCeilingFigure` (hình trên bảng nhỏ), `SectionBits` (nét đi theo, chung cho cửa và trần), `SectionShapes.Motion` / `WentAlong` (nhận ra cả cụm vừa dời, xoay, kéo cùng nhau).
Cad `SectionWriter.DrawBits` / `DrawFill`, `SectionSync.Hang`. Module Dự án `ProjectCommands.CeilingDraw` hỏi `ISectionDrawer` trước; đang ở mặt bằng thì chạy cách cũ.
