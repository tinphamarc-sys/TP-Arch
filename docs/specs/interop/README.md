# Tương thích đối tác — file mở bằng AutoCAD thường, tool đọc lại thay đổi (chặng I)

Trạng thái: **đã chốt 25/10** — mục tiêu, nguyên tắc, Q1–Q5 (cuối file). Đã ghi `AGENTS.md`, ADR-0011. Đang làm I1 (nhánh
`claude/interop-plan`).

## Mục tiêu (người dùng chốt 25/10)

1. **Đối tác không cài TP-Arch** dùng AutoCAD thường vẫn quản lý và chỉnh được dễ dàng mọi thứ trong file. Đặc biệt là mọi thứ tool tạo
   ra: tag, ký hiệu, tường, cửa, cấu kiện, nội thất, thư viện, mô hình…
2. **Người có TP-Arch nhận lại file**: tool quét và đọc lại những gì đối tác đã chỉnh, chuẩn hóa về BIM của tool. Một **tab Thay đổi**
   liệt kê và quản lý các thay đổi đó, để người dùng biết đối tác đã sửa gì rồi vẽ tiếp dự án bằng tool.
3. Cách làm người dùng gợi ý: mọi thư viện, cấu kiện, ký hiệu… của tool là block có thông tin (block reference / block động / thuộc tính /
   block definition), để tool hiểu theo BIM mà AutoCAD thường vẫn sửa được.
   Ảnh tham khảo 25/10 là block của công ty người dùng:
   - Cửa `CUADI - MB - 1C`: tham số động RCUA, DT, Hinge, Swing, Opening Angle; thuộc tính TEN_CUA, KICH_THUOC, QUI_CACH.
   - Ký hiệu cửa tròn `Ky hieu cua`: thuộc tính Kyhieucua, Kich thuoc, Cao do.
   - Ký hiệu cos `level_elev`: tham số động vị trí chữ; thuộc tính COTCAODO, TENSAN.
   - Ký hiệu mặt cắt `NT_Ky hieu cat doi`: tham số động Distance, Flip state, Angle; thuộc tính ky hieu, BANVE.

## Hiện trạng (25/10)

| Thứ | Đang vẽ thế nào | Đối tác làm được gì (không có tool) |
| --- | --- | --- |
| Tường, cột, dầm, sàn, phòng, khung nhìn, bảng thống kê | Block **ẩn danh** `*U` + JSON trong XRecord | Dời / xoay / copy / xóa cả khối. Chữ, kích thước nằm trong JSON → không thấy, không sửa được |
| Cửa / cửa sổ | Vẽ **lồng trong block tường** (block cửa thư viện lồng bên trong) | Không chọn riêng được cửa |
| Tag tường / cửa | Block có thuộc tính đặt riêng (ADR-0010, PR #6) | Bấm đúp sửa chữ ✔ |
| Ký hiệu cos, mặt cắt, trích đoạn, bóng trục, khung tên | Nét + chữ rời trong block ẩn danh | Phải EXPLODE / REFEDIT |
| Nội thất | Block có tên (thư viện) + JSON | Dời / xoay / copy; không có thuộc tính |
| ⟳ Cập nhật | Vẽ lại từ JSON | Sửa của đối tác **bị ghi đè** |

Đã có sẵn một phần đọc lại: MOVE / ROTATE / MIRROR khối tường được gộp vào dữ liệu (`WallTransform`, `WallReader`).

## Nguyên tắc (đã ghi AGENTS.md — áp dụng cho MỌI thứ tool vẽ từ nay)

1. **Chỉ dùng đối tượng AutoCAD chuẩn**: block, thuộc tính, block động, polyline, hatch, dim, MText, Table. Không đối tượng riêng (custom
   object / proxy). Xem, in, sửa đều không cần TP-Arch.
2. **Mỗi đối tượng BIM = một block reference cấp ngoài cùng trong Model, có tên dễ đọc**. Vd. `TPA_CUA_D1`, `TPA_TUONG_T220_<mã hình>`,
   `TPA_TAG_<mã hình>`. Dùng block có tên, không dùng `*U`, để đối tác nhìn tên trong Properties là biết. Thông tin chia 4 lớp:
   - **Thuộc tính hiện** cho chữ ghi trên bản vẽ: mã, kích thước, cao độ, tên phòng…
   - **Thuộc tính ẩn** (Invisible) cho thông số BIM đối tác hay sửa: MA_KIEU, RONG, CAO, DAY, CAO_DO_CHAN, VAT_LIEU… Đối tác sửa trong
     Properties › Attributes hoặc bấm đúp (EATTEDIT).
   - **Tham số động** (block động) cho kích thước kéo được: rộng cửa, hướng mở, bản lề, lật, độ dài đường cắt… Chỉ dùng với đồ thư viện.
   - **JSON trong XRecord** (như nay) cho phần đối tác không chạm tới: id, quan hệ (cửa thuộc tường nào, tag thuộc bộ nào), lịch sử, kèm
     **dấu vân tay** lúc tool ghi lần cuối.
3. **Mỗi thông số BIM khai báo MỘT chỗ ở trên bản vẽ** (bảng ánh xạ `ParamMap`): thuộc tính tên X / tham số động Y / hình (điểm chèn, góc,
   tỷ lệ). Tool ghi và đọc hai chiều qua bảng này, không viết cứng ở nhiều nơi.
4. **Không bao giờ ghi đè im lặng sửa của đối tác.** Trước ⟳ và khi mở file có TP-Arch → quét. Có chỗ lệch → báo, xử lý ở tab Thay đổi.
   Ngoại lệ an toàn (Q2): dời / xoay có thể tự nhận.
5. **Tên block, layer, thuộc tính: chữ không dấu, theo ⚙ Tiêu chuẩn** (đối tác đọc được, máy không bị lỗi font). Lời nhắc thuộc tính tiếng
   Việt có dấu.
6. **Thư viện = file DWG chứa block (có thể là block động) + file khai báo ánh xạ thông số.** Công ty thay bằng block của mình được (Q1).

## Ràng buộc kỹ thuật phải biết

- **Block có thuộc tính thì tool tự tạo được, block động thì không** (người dùng hỏi 25/10).
  - Block thuộc tính chỉ là block thường có thêm ô chữ ATTDEF. API có đủ hàm để tạo, nên tag hiện nay tool tự sinh được.
  - Block động có thêm tham số (Linear, Flip, Visibility…) và hành động (Stretch, Move, Flip…) nối thành "đồ thị" bên trong block.
    Autodesk chỉ cho tạo đồ thị đó bằng Block Editor; .NET / ObjectARX không có hàm công khai để tạo.
  - Hướng khả thi: (a) vẽ tay một lần bằng Block Editor rồi để trong thư viện DWG, tool chèn + đặt giá trị (chắc chắn, đã chọn);
    (b) tool gõ thay người dùng các lệnh của Block Editor (BEDIT, BPARAMETER, BACTION…) — dễ gãy theo phiên bản AutoCAD, chỉ thử
    nghiệm sau.
- **AutoCAD .NET API không tạo được tham số / hành động của block động.** API chỉ đọc và đặt giá trị trên block động đã có sẵn
  (`DynamicBlockReferencePropertyCollection`). ⇒ Block động phải vẽ tay bằng Block Editor (người dùng / công ty, AI hướng dẫn từng bước)
  rồi để trong thư viện DWG. Tool chèn, đặt giá trị (RCUA = 900…), rồi đọc lại.
- Đổi tham số động thì AutoCAD đổi block của reference sang block ẩn danh theo trạng thái. Tên thật lấy qua
  `DynamicBlockTableRecord` → ghi `docs/api-cheatsheet/`.
- Hình tự do (tường nhiều đoạn, sàn, mái, phòng) không làm block động được → block có tên + thuộc tính. Muốn đối tác sửa được HÌNH thì
  xem Q3.
- XRecord đi theo COPY: id trùng → tool nhận là "bản sao" và cấp id mới. XRecord mất khi EXPLODE / ERASE → tool nhận "đã nổ / đã xóa" nhờ
  mục lục.
- Phần mềm khác (BricsCAD, ZWCAD, GstarCAD): block + thuộc tính chạy tốt; block động chỉ hỗ trợ một phần. Đối tác dùng các phần mềm này
  vẫn sửa được thuộc tính.

## Đọc lại thay đổi (bộ quét)

- **Dấu vân tay** của mỗi đối tượng, tool ghi mỗi lần vẽ: handle, tên block, điểm chèn, góc, tỷ lệ (âm = lật), layer, giá trị thuộc tính,
  giá trị tham số động, băm hình. `toolLayer` (26/12): layer tool đã đặt, chỉ ghi khi người dùng đã chuyển đối tượng sang layer khác → vẽ lại vẫn để ở layer của người dùng.
- **Mục lục** (NOD `TPA_INDEX`): id → handle + vân tay. Dùng để biết thứ đã bị xóa / nổ.
- **Quét khi người dùng chọn file (hoặc nhiều file trong thư mục) đối tác gửi lại** (Q4). Tool đọc file đó ngầm (không cần mở lên màn
  hình) và **so 3 chiều**:
  - **Gốc** = dấu vân tay nằm trong file đối tác. Đó là trạng thái lúc tool ghi lần cuối, trước khi gửi.
  - **Đối tác** = hiện trạng các đối tượng trong file đối tác.
  - **Của tôi** = file đang mở trên máy người có tool. Người dùng có thể đã vẽ tiếp sau khi gửi.
  - Đối tác đổi một thông số mà người dùng KHÔNG đổi → áp được. Cả hai cùng đổi một thông số, hoặc đối tượng đã bị xóa ở file của tôi →
    **xung đột**: cảnh báo, không tự áp.
  - Thay đổi được áp vào **file đang mở** (file gốc của người dùng). File đối tác chỉ đọc, không bị sửa.
- Mục lục (`TPA_INDEX`) được tool ghi lại mỗi lần LƯU file. File đối tác lưu bằng AutoCAD thường không cập nhật mục lục, nên mục lục
  trong file đối tác = danh sách lúc gửi → biết đối tác đã xóa gì.
- Phân loại:

| Loại thay đổi | Nhận biết | Tool đề xuất (chấp nhận = chuẩn hóa) |
| --- | --- | --- |
| Dời / xoay / lật | điểm chèn / góc / tỷ lệ âm khác | cập nhật vị trí trong dữ liệu (tường đã có) |
| Sửa thuộc tính | giá trị khác vân tay | đổi thông số BIM. Vd. KICH_THUOC "900x2200" → rộng 900, cao 2200; chữ không hiểu → hỏi |
| Sửa tham số động | giá trị khác | đổi thông số (RCUA → rộng cửa, Swing → hướng mở…) |
| Bản sao | id trùng / handle khác vân tay | thêm đối tượng mới, cấp id mới |
| Xóa | id trong mục lục, không còn trong bản vẽ | xóa khỏi mô hình (thống kê, dim, tag cập nhật) |
| Nổ (EXPLODE) | như xóa + nét rời tại chỗ cũ | hỏi: dựng lại từ dữ liệu / xóa hẳn |
| Chèn thêm block thư viện | block đã đăng ký nhưng chưa có dữ liệu | "nhận nuôi": tạo dữ liệu từ thuộc tính / tham số |
| Đổi layer / màu | khác vân tay | ghi nhận, mặc định bỏ qua |
| Nét CAD thường mới | line / polyline trên layer tường… | gợi ý chuyển thành tường (giống "Nét CAD → trục" của G2) — làm sau |

## Tab "Đối tác" — bảng thay đổi (Q2)

- Nút **Chọn file đối tác…** (chọn một hoặc nhiều file DWG) → quét → đầu bảng tóm tắt: "File X: đối tác sửa 12 thứ — 3 cửa đổi kích thước,
  1 tường dời, 2 tag sửa chữ, 1 cửa bị xóa; 1 xung đột".
- Bảng mỗi dòng một đối tượng: loại, mã, thay đổi (cũ → mới), trạng thái (**Áp được** / **Xung đột: lý do** / **Chưa hiểu**). Bấm dòng
  → zoom tới đối tượng trong file đang mở.
- Mỗi dòng một ô chọn. Nút **Áp các mục đã chọn**, **Áp hết** (bỏ qua các dòng xung đột), **Bỏ qua**.
- **An toàn khi áp** (người dùng chốt: tránh làm hỏng file / đối tượng khiến tool mất thông tin BIM):
  1. Mỗi mục áp trong **một giao dịch riêng**. Lỗi giữa chừng → hủy riêng mục đó (file không đổi), dòng chuyển "Lỗi: …". Các mục khác vẫn
     áp tiếp.
  2. Trước khi áp, kiểm tra hợp lệ bằng Core: thông số đọc được (vd. "900x2200"), kiểu tồn tại, tường còn đủ dài cho cửa… Không hợp lệ →
     cảnh báo, không áp.
  3. Sau khi áp, đọc lại đối tượng và kiểm tra dữ liệu BIM đọc được. Không đọc được → hoàn tác mục đó.
  4. Dòng xung đột / lỗi giữ trong bảng kèm lý do + nút zoom, để người dùng tự sửa bằng tool trên file của mình.
  5. Một lần mở bảng (một lệnh, có thể áp nhiều lượt) = một bước UNDO của AutoCAD.
- **Nhật ký** lưu trong bản vẽ (NOD `TPA_CHANGELOG`): file đối tác, ngày quét, từng mục, kết quả (đã áp / bỏ qua / xung đột / lỗi).
- Mỗi loại đối tượng có một **bộ áp** riêng (module của loại đó đăng ký với module Đối tác), cùng khung an toàn ở trên.
- Sau: xuất danh sách thay đổi (Excel / PDF) gửi lại đối tác.

## Mức hỗ trợ theo loại đối tượng (đề xuất)

| Đối tượng | Đối tác sửa bằng AutoCAD thường | Tool đọc lại |
| --- | --- | --- |
| Tag tường / cửa | chữ (EATTEDIT), dời | chữ khác mô hình → hỏi đổi mã kiểu / giữ chữ tay; dời → giữ vị trí tay |
| Cửa / cửa sổ | **I3 ✔**: block `TPA_CUA_…` riêng, thuộc tính ẩn MA_KIEU, RONG, CAO, CAO_DO; dời dọc tường, lật, xoay 180°, copy, xóa. Sau (I8): block động rộng / hướng mở | đổi thông số + vị trí trên tường, tường khoét lại |
| Tường | **I4 ✔**: block `TPA_TUONG_…`, dời / xoay / lật / copy / xóa; thuộc tính MA_KIEU, DAY, CAO, CAO_DO_CHAN; hình (Q3 → I8) | dời / copy / xóa + thuộc tính |
| Cột, dầm, sàn | **I5 ✔**: block `TPA_COT_ / TPA_DAM_ / TPA_SAN_…`; thuộc tính mã kiểu, ký hiệu, kích thước, cao / cao độ; dời / xoay / lật / copy / xóa | cập nhật |
| Nội thất | **I6 ✔**: block thư viện có tên + vân tay; đồ dựng sẵn thuộc tính TEN, RONG, SAU; dời / xoay / lật / copy / xóa. Block động: I8 | cập nhật / nhận nuôi (I8) |
| Phòng | **I6 ✔**: tag `TPA_PHONG_…` — TEN_PHONG (hiện), SO_PHONG, VAT_LIEU_SAN / TUONG / TRAN, CAO_TRAN (DIEN_TICH, COS chỉ đọc) | tên, số, vật liệu, cao trần, dời tag |
| Ký hiệu cos | **I7a ✔**: block `TPA_KHCOS_…` (COS hiện, TEN_TANG ẩn) hoặc block tự vẽ của công trình ở cấp ngoài cùng | cos sửa tay → gắn tầng / lệch |
| Mặt cắt / trích đoạn | **I7b ✔**: đường cắt `TPA_DUONG_CAT_…` (TEN_MAT_CAT / TEN_MAT_CAT_2 hiện), khung mặt cắt `TPA_MAT_CAT_…`, vùng trích `TPA_VUNG_TD_…` (TEN_TRICH_DOAN), khung trích đoạn `TPA_TRICH_DOAN_…` (TEN_BAN_VE / TY_LE). Block động (lật, độ dài): I8 | tên, tên bản vẽ, tỷ lệ, vị trí / phía nhìn đường cắt |
| Lưới trục | **I7c ✔**: block `TPA_LUOI_…`; mỗi bóng là thuộc tính hiện `TRUC_D1… / TRUC_N1…` (bóng đầu kia `_2`); trục = line trong block | sửa tên trục → đổi tên trong lưới chung; dời / xoay / copy / xóa |
| Dim | dim thường | không đọc (sinh lại) |
| Khung tên, bảng thống kê | **I7a ✔** khung tên `TPA_KHUNG_…` 9 thuộc tính; **I7d ✔** bảng thống kê / danh mục = AutoCAD Table (bấm đúp sửa ô) | tên bản vẽ, ngày; thông tin dự án → ghi chú; bảng: tiêu đề, tên bản vẽ / tên + vật liệu phòng, dời, xóa; ô số liệu → ghi chú |
| Mô hình 3D | solid thường | không đọc (dựng lại) |

## Lộ trình — chặng I (Q5: làm ngay, nâng cấp MỌI đối tượng đã có, sau đó mọi phát triển đi theo hướng này)

| Bước | Nội dung | Nghiệm thu |
| --- | --- | --- |
| I0 | Spec + quy tắc AGENTS.md + ADR-0011 (25/10) | ✔ người dùng chốt Q1–Q5 |
| I1 | Nền:<br>• Core `Interop`: `BimFingerprint`, `BimIndex`, `ChangeScanner` so 3 chiều + xung đột, `AttributeValues` đọc số liệu thuộc tính<br>• lớp Cad `Fingerprints` (đọc / đóng vân tay, tên block động, tham số động)<br>• module **Đối tác** (`TPArch.Module.Partner`): ghi mục lục khi lưu; lệnh `TPA_PARTNER_SCAN` chọn file đối tác → in tóm tắt<br>• tag đóng vân tay | đối tác sửa chữ / dời / copy / xóa tag → quét liệt kê đúng, xung đột đúng |
| I2 | Tab **Đối tác**: bảng thay đổi, zoom, áp từng mục / áp hết, khung áp an toàn, nhật ký; bộ áp cho tag | áp hết không hỏng file; mục lỗi có cảnh báo |
| I3 ✔ code | **Cửa / cửa sổ** thành block reference riêng (tách khỏi block tường, tường khoét theo cửa) + thuộc tính MA_KIEU, RONG, CAO, CAO_DO… + bộ áp | đối tác đổi kích thước / dời cửa → áp được, tường khoét lại |
| I4 ✔ code | **Tường** → block có tên + thuộc tính (MA_KIEU, DAY, CAO, CAO_DO_CHAN) + bộ áp (dời đã có) | đối tác sửa thuộc tính / dời / copy / xóa → áp được |
| I5 ✔ code | **Cột, dầm, sàn** (Cấu kiện) → như trên | như trên |
| I6 ✔ code | **Phòng, nội thất** + thư viện: thuộc tính, đăng ký block (động) của công ty + bảng ánh xạ | block công ty dùng như đồ của tool |
| I7a ✔ code (cos, tên bản vẽ, khung tên) / I7b ✔ code (mặt cắt, trích đoạn) / I7c ✔ code (lưới trục) / I7d ✔ code (bảng thống kê, danh mục) | **Ký hiệu**: cos, mặt cắt / mặt đứng, trích đoạn, bóng trục, tên bản vẽ, khung tên, bảng thống kê → block thuộc tính | sửa ký hiệu không cần tool, quét đọc lại |
| I8 | Block động thư viện (cửa, cos, mặt cắt — người dùng vẽ bằng Block Editor theo hướng dẫn); nhận nuôi block thư viện / nét CAD → tường. Chia: **I8a ✔ code** cửa block động (người dùng chốt 26/10 làm trước) → **I8b ✔ code** nhận nuôi (block thư viện đối tác chèn thêm, nét CAD → tường) → **I8c ✔ code** block động nội thất / cos (+ giữ tham số động ngoài ánh xạ của cửa) → I8d ký hiệu mặt cắt block động của công ty | đối tác kéo tham số động / vẽ thêm → tool nhận |

Mỗi bước = 1–2 phiên, một PR. Làm I1 → I8 trước G1b. Mỗi loại chuyển xong thì bản vẽ cũ tự nâng cấp ở lần ⟳ đầu (có migration + test).

Nghiệm thu chung: mở file trên máy KHÔNG có TP-Arch (máy thứ 2 của người dùng) → sửa thử ~10 loại thay đổi ở bảng trên → mở lại bằng tool
→ tab Thay đổi liệt kê đủ → chấp nhận → bản vẽ đúng chuẩn, vẽ tiếp bình thường.

## Ghi chú I1 (đã code 25/10, nhánh `claude/interop-plan`)

- Core `TPArch.Core/Interop`:
  - `BimFingerprint` (+ `BimKinds`, `BimIndex`, `InteropStorage`: khóa `TPA_FP` / `tpa.fp`, NOD `TPA_INDEX` / `tpa.index`);
  - `ChangeScanner` (`ScannedObject`, `PartnerChange`, `FieldChange`; so 3 chiều, bản sao, xóa, thêm mới, xung đột từng trường);
  - `AttributeValues` (số, kích thước, cao độ).
  - Test `ChangeScannerTests`, `AttributeValuesTests`.
- Cad `TPArch.Cad.AutoCAD/Interop/Fingerprints` (Capture / Stamp / Read / ScanModel / EffectiveName); `EnvelopeStore.WriteKey / ReadKey`.
- Module `TPArch.Module.Partner` (Order 30, chưa có tab):
  - `IndexWriter` ghi mục lục khi lưu;
  - `TPA_PARTNER_SCAN` + `PartnerScanner` (ReadDwgFile, chỉ đọc), in kết quả ra dòng lệnh;
  - nút ribbon "Đối tác › Quét file đối tác".
- Tag tường / cửa đóng vân tay (mã BIM `tag:<bộ>:<tường:đoạn | lỗ mở>`, `TagPlacement.SourceId`).
- Thử tay: mục F 287–291.

## Ghi chú I2 (đã code 25/10, nhánh `claude/interop-i2`)

- Core:
  - `PartnerChange.Theirs` / `SourceFile` / `ApplyStatus` / `ApplyMessage`, `ApplyStatuses`;
  - `ChangeLog` (NOD `TPA_CHANGELOG`, tối đa 500 mục);
  - `TagOverride` trong bộ tag (`tagOverrides`: vị trí / góc theo toạ độ lưới, chữ thuộc tính, ẩn — giữ qua ⟳);
  - `AnnotationRules.ToLocal` / `ApplyOverride`, `TagIds`.
- Cad: `IPartnerApplier` + `PartnerAppliers` (danh bạ, mỗi module đăng ký bộ áp cho loại của mình), `PartnerApplyResult`.
- Project: `TagPartnerApplier`, đăng ký ở `ProjectModule`.
  - Áp dời / xoay / sửa chữ / xóa của tag qua `TagOverride`, rồi vẽ lại bộ tag và kiểm tra tag còn đọc được.
  - Bản sao / thêm mới → "chưa hỗ trợ"; layer / tỷ lệ → bỏ qua kèm ghi chú.
- Module Partner:
  - tab **Đối tác** (thanh icon, chặng Xuất bản): nút quét, mở bảng, tóm tắt, nhật ký 15 mục mới nhất;
  - bảng giữa màn hình `PartnerChangesDialog`: chọn, lọc, Áp mục đã chọn, Áp hết, Zoom tới;
  - `PartnerApplyRunner`: mỗi mục một giao dịch con, lỗi → hoàn tác mục đó, ghi nhật ký;
  - lệnh `TPA_PARTNER_CHANGES`.
- Một lần mở bảng (một lệnh) = một bước UNDO cho mọi lần áp trong lệnh đó.
- Loại chưa có bộ áp (tường…) hiện "Chưa hỗ trợ" tới I4–I8 (cửa: I3).
- Thử tay: F 292–298.

## Ghi chú I3 (đã code 25/10, nhánh `claude/interop-i3-doors`)

- Mỗi cửa / cửa sổ = MỘT block reference riêng cạnh tường (cùng không gian), tên `TPA_CUA_<mã kiểu>_<8 hex băm hình>`; block tường chỉ còn
  tường đã khoét. Trong block: nét trên layer 0, màu / kiểu nét ByBlock (theo block ref) + 4 thuộc tính ẩn **MA_KIEU, RONG, CAO, CAO_DO** (lời nhắc tiếng
  Việt). Chèn tại điểm neo (giữa lỗ mở trên tim tường), xoay theo tường, layer cửa.
- Dữ liệu trên block cửa: envelope `tpa.opening` {wallId, wallHandle, openingId} + vân tay (kind `door`, BimId = mã lỗ mở). Dữ liệu tường
  (`tpa.wall`) vẫn là nguồn chuẩn; `Wall.OpeningRefs` (mã lỗ mở → handle block cửa) để biết block cửa nào bị xóa.
- Core `Walls/OpeningObjects.cs`: neo / hình cục bộ / tên block / giá trị thuộc tính; `OpeningSync.Apply` (kiểm tra hết rồi mới đổi: mã kiểu
  phải có trong bảng Kiểu cửa, RONG / CAO / CAO_DO là số, dời phải còn trên tường, chỉ xoay 180° hoặc lật — lật trái phải đổi bản lề, lật
  trong ngoài đổi hướng mở, không chồng cửa khác) và `OpeningSync.AddCopy`. Test `OpeningObjectsTests`.
- Sửa bằng lệnh AutoCAD TRONG PHIÊN (MOVE, COPY, ERASE, MIRROR, ROTATE 180°, Properties, EATTEDIT): `OpeningSyncWatcher` nhớ handle đối
  tượng vừa sửa → lúc rảnh gửi `TPA_OPENING_SYNC_AUTO` (chỉ các đối tượng đó, không gửi trùng) → tường khoét lại theo cửa. MIRROR có xóa
  bản gốc / cắt + dán (bản mới thay bản gốc) = dời / lật cửa gốc, không phải "thêm + xóa" (bộ so 3 chiều cũng vậy: bản gốc mất + đúng một
  bản sao → "sửa"). Tường đọc lỗi → giữ nguyên cửa của nó (không xóa). Sửa sai (dời ra khỏi tường, xoay xiên, gõ chữ vào RONG…) →
  cửa về như cũ + báo dòng lệnh. Dời / xoay / lật / COPY tường kèm cửa → cửa đi theo tường. U lùi bước đồng bộ, không đồng bộ lại.
- Mở thẳng file đối tác gửi lại: KHÔNG tự áp (Q4) — tab Đối tác › **Quét file đang mở** (`TPA_PARTNER_SCAN_SELF`) so với vân tay + mục lục
  trong chính file → bảng thay đổi như quét file đối tác (không có xung đột). Quét TRƯỚC khi lưu (lưu ghi mục lục mới → mất dấu thứ bị xóa).
  Gõ tay `TPA_OPENING_SYNC` = đồng bộ hết không hỏi.
- Bộ áp `DoorPartnerApplier` (module Tường): sửa / dời / xoay / lật → `OpeningSync.Apply`, dời tính theo ĐỘ DỜI của đối tác cộng vào vị trí
  cửa trong file của bạn; xóa → bỏ lỗ mở; bản sao → thêm lỗ mở; cửa đối tác chèn thêm → "chưa hỗ trợ" (I8). Áp xong vẽ lại tường, kiểm tra
  mọi block cửa còn vân tay. Đổi MA_KIEU sang kiểu dùng block thư viện → nạp block trước giao dịch (`IPartnerApplierPreparation`). Quét file
  đang mở: bản sao / bản thay chỗ của đối tác nằm ngay trong file → áp xong bộ chạy xóa bản đó (`PartnerChange.InOpenFile`).
- Tường vẽ trước I3 (cửa nằm trong block tường): vẫn hiển thị như cũ; lần vẽ lại đầu tiên (sửa tường / cửa, ⟳, `TPA_WALL_REGEN`) tự tách cửa
  thành block riêng.
- Chưa: tham số động (rộng / lật bằng grip động — I8); đối tác xoay tường cả cụm → cửa báo "phải song song tường" tới I4.
- Thử tay: F 299–312.
- **Đối tác cũng có TP-Arch** (người dùng thử 25/10: sửa file đối tác trên máy có tool → quét ra 0 thay đổi): tool bên đó vẽ lại → đóng
  vân tay MỚI, lưu → ghi lại mục lục ⇒ mất "gốc lúc gửi". `ChangeScanner` nhận ra khi một đối tượng chung có vân tay bên đối tác mới hơn
  bên bạn (không có TP-Arch thì đối tác không tạo được vân tay mới), rồi:
  - gốc của đối tượng = vân tay CŨ hơn trong hai bên (bên đối tác mới hơn → gốc = bên bạn) → thấy dời / sửa;
  - mốc lúc gửi = vân tay mới nhất hai bên còn giống hệt; có bên bạn, không còn bên đối tác: ghi trước mốc → "đã xóa" (áp được), ghi sau
    mốc → xung đột "đối tác xóa hoặc bạn thêm / vẽ lại sau khi gửi";
  - chỉ có bên đối tác, ghi sau mốc → "thêm mới" (đối tác thêm bằng TP-Arch; cửa: chưa áp được — I8);
  - tag (sinh từ mô hình) không so kiểu này — tool vẽ lại tag không phải đối tác sửa tay. Dòng loại này có ghi chú "File đối tác đã được
    TP-Arch ghi lại". Test `ChangeScannerTests.Partner_With_Tool_*`.
- Tường chưa có vân tay → dời / sửa tường chưa hiện trong bảng tới I4.

## Ghi chú I4 (đã code 25/10, nhánh `claude/interop-i4-walls`)

- Mỗi tường = block reference tại gốc toạ độ trỏ tới block CÓ TÊN `TPA_TUONG_<mã kiểu>_<8 hex băm dữ liệu tường>` (trước: `*U`); trong block:
  hatch, mép, tim, trát + 4 thuộc tính ẩn **MA_KIEU, DAY, CAO, CAO_DO_CHAN** (ở điểm đầu tường). Vân tay kind `wall`, BimId = mã tường.
  Tường vẽ trước I4 chuyển sang block có tên ở lần vẽ lại đầu (sửa tường, `TPA_WALL_REGEN`, MOVE…). Block tường không còn ai dùng
  (khung nhìn chép tường cũ đã vẽ lại) được dọn để danh sách block của đối tác gọn.
- Core `Walls/WallObjects.cs`: `WallAttributeTags`, `WallObjects` (tên block, giá trị thuộc tính, `MakeCopy` — bản sao = tường mới, cửa
  mã mới), `WallSync.ApplyAttributes` (MA_KIEU → áp kiểu; DAY → đổi dày giữ tim / giữ mặt ngoài nếu là tường ngoài, không khớp kiểu nào
  thì thành thông số riêng; CAO → cao nhập tay; CAO_DO_CHAN) và `WallSync.ApplyPose` (dời / xoay / lật cả block; SCALE → lỗi). `Interop/
  BimPose` (phép biến đổi giữa hai tư thế). Test `WallObjectsTests`.
- Trong phiên (`TPA_OPENING_SYNC_AUTO`): MOVE / ROTATE / MIRROR tường → vẽ lại về gốc (cửa đi theo, vân tay mới); COPY tường → bản sao
  thành tường mới (nhận ra qua vân tay ghi handle khác); EATTEDIT / Properties sửa MA_KIEU / DAY / CAO / CAO_DO_CHAN → dữ liệu tường, sai →
  về như cũ + báo.
- Bộ áp `WallPartnerApplier`: dời / xoay / lật (phép biến đổi gốc → đối tác áp vào tường của bạn), sửa thuộc tính, xóa (xóa cả block cửa),
  bản sao (tường mới); block tường đối tác chèn thêm / sửa nét trong block → chưa hỗ trợ (I8). Chỗ nối với tường khác cập nhật ở lần vẽ
  lại sau (⟳ / `TPA_WALL_REGEN`).
- `ChangeScanner.FollowParents`: đối tác dời / xoay / copy cả tường KÈM cửa, tag → cửa / tag đi đúng theo phép biến đổi của tường thì bỏ
  phần dời của chúng (áp tường là đủ, tránh dời hai lần); bản sao cửa đi kèm bản sao tường → bỏ dòng.
- Chưa: block tường đặt tại gốc toạ độ (điểm chèn ở 0,0 — MOVE vẫn bình thường); sửa HÌNH tường (kéo nét trong block) → I8 nhận nuôi.
- Thử tay: F 314–322.

## Ghi chú I5 (đã code 25/10, nhánh `claude/interop-i5-components`)

- Cột: block `TPA_COT_<mã>_<băm tiết diện>` DÙNG CHUNG cho các cột cùng tiết diện + hatch + layer (đặt tại tâm, xoay theo cột); dầm:
  `TPA_DAM_<mã>_<băm mã dầm>` (riêng từng dầm — nét đã trim); sàn: `TPA_SAN_<mã>_<băm mã sàn>` (tại gốc). Trước: `*U`. Vân tay kind
  `column / beam / slab`, BimId = mã đối tượng. Đồ vẽ trước I5 chuyển ở lần vẽ lại đầu (⟳ `TPA_COMPONENT_REGEN`).
- Thuộc tính ẩn: cột MA_KIEU, KY_HIEU, RONG, SAU, CAO, CAO_DO_CHAN (tại tâm); dầm MA_KIEU, KY_HIEU, RONG, CAO (cao tiết diện),
  CAO_DO_DINH (tại điểm đầu); sàn MA_KIEU, KY_HIEU, DAY, CAO_DO_DINH (mặt sàn, tại nhãn).
- Core `Components/ComponentObjects.cs`: `ComponentAttributeTags`, `ComponentObjects` (tên block, giá trị thuộc tính), `ComponentSync`
  (ApplyColumn / ApplyBeam / ApplySlab — sửa kích thước khớp kiểu thì gán kiểu, không thì thành thông số riêng; cao / cao độ nhập tay bỏ
  "theo tầng"; MoveColumn / MoveBeam / MoveSlab — phép biến đổi tư thế, lật dầm đổi bên lệch tim, sàn giữ biên ngược kim đồng hồ). Test
  `ComponentObjectsTests`.
- Bộ theo dõi sửa bằng lệnh AutoCAD gom về lớp Cad `Interop/EditSync` (dùng chung: module Tường đăng ký `TPA_OPENING_SYNC_AUTO`, module
  Cấu kiện đăng ký `TPA_COMPONENT_SYNC_AUTO`). Trong phiên: MOVE / ROTATE / MIRROR (đọc lại từ block đã gộp tư thế) → vẽ lại + vân tay mới;
  COPY → đối tượng mới (mã mới — chỉ khi bản gốc còn; MIRROR xóa gốc / cắt + dán giữ mã); sửa thuộc tính → dữ liệu; cột / dầm đổi → trim lại
  dầm. Gõ tay `TPA_COMPONENT_SYNC` = cả không gian hiện tại.
- Bộ áp `ComponentPartnerApplier` (một lớp, đăng ký 3 loại): dời / xoay / lật, thuộc tính, xóa, bản sao; block chèn thêm → chưa hỗ trợ (I8).
- Trim lại dầm hàng loạt (sau mọi lệnh cột / dầm) BỎ QUA dầm có sửa chưa đồng bộ (vân tay ≠ hiện trạng, vd. file đối tác mở thẳng chưa
  quét) — không ghi đè im lặng. Lưu ý: ⟳ vẽ lại toàn bộ (`TPA_WALL_REGEN`, `TPA_COMPONENT_REGEN`) vẫn vẽ theo dữ liệu tool — mở file đối tác
  thì "Quét file đang mở" TRƯỚC. Block cấu kiện không còn ai dùng được dọn sau mỗi lần trim / đồng bộ.
- Thử tay: F 323–330.

## Ghi chú I6 (đã code 25/10, nhánh `claude/interop-i6-interior`)

- Phòng: tag = block DÙNG CHUNG `TPA_PHONG_<cỡ chữ>_<băm>` đặt TẠI ĐIỂM TAG (trước: `*U` tại gốc chứa DBText). Trong block chỉ có thuộc tính:
  3 dòng HIỆN như cũ — **TEN_PHONG** (sửa được), **DIEN_TICH** ("P2 · 12.50 m²", tool tự tính), **COS** (tool tự tính) — và ẩn **SO_PHONG,
  VAT_LIEU_SAN, VAT_LIEU_TUONG, VAT_LIEU_TRAN, CAO_TRAN**. Đối tác bấm đúp sửa tên / số / vật liệu / cao trần. `RoomReader`: tag mới tính
  biến đổi từ tư thế lúc vẽ (dời tới điểm tag); tag cũ như trước. Vân tay kind `room`.
- Đồ nội thất: block vốn có tên (`TPA_NT_…` dựng sẵn, `TPA_NTF_…` từ file, block của bạn) → thêm vân tay kind `furniture`; đồ DỰNG SẴN có thuộc
  tính ẩn **TEN, RONG, SAU** (block cũ được thêm ở lần dùng sau); block thư viện / của bạn giữ nguyên (không thêm thuộc tính). Mặt đứng / mặt bên vẽ trên mặt cắt, mặt đứng (25/12, spec `ui/draw-any-view.md` mục 11): block `TPA_DO_<LOẠI>_<R>x<S>x<C>_TRUOC | _BEN`,
  dữ liệu `tpa.furnitureface`, KHÔNG có vân tay BIM (hình vẽ, không phải món được đếm).
- Core `Interior/InteriorObjects.cs` (`RoomAttributeTags`, `FurnitureAttributeTags`, `InteriorObjects` — tên block, bố cục 3 dòng, giá trị;
  `InteriorSync.ApplyRoom / MoveRoom / ApplyFurniture`), `BimPose.Apply` (tư thế block sau phép biến đổi, lật → tỷ lệ Y âm). Test
  `InteriorObjectsTests`.
- Lớp Cad `Interop/ToolBlocks`: phần chung block có tên + thuộc tính (tạo / đặt tên / dọn, ATTDEF, AttributeReference căn giữa, bản COPY,
  `HasPendingEdits`) — module Cấu kiện dùng lại.
- Trong phiên (`TPA_INTERIOR_SYNC_AUTO` qua `EditSync`): sửa tag phòng → đọc ra dời chữ / dời cả phòng / sang phòng khác (26/12, spec interior/rooms.md "Tên phòng sửa tự do"); COPY → phòng / đồ mới;
  sửa thuộc tính → dữ liệu; dời / xoay đồ → vân tay mới. `TPA_ROOM_UPDATE` (tự chạy sau lệnh tường) BỎ QUA phòng có sửa chưa quét + báo.
- Bộ áp `InteriorPartnerApplier` (phòng + đồ): sửa / dời / xóa / bản sao; đổi block khác / chèn thêm → chưa hỗ trợ (I8).
- Thử tay: F 331–337.

## Ghi chú I7a (đã code 25/10, nhánh `claude/interop-i7-symbols`)

I7 chia 2 phần: **I7a** (làm) = ký hiệu cos, tên bản vẽ dưới khung mặt bằng, khung tên; **I7b** (sau) = đường cắt / khung mặt cắt,
trích đoạn, bóng trục, bảng thống kê / danh mục.

- Ký hiệu cos `TPA_LEVELMARK`: mẫu tool → block `TPA_KHCOS_<băm mã>` (▽ + nét + thuộc tính **COS** hiện, **TEN_TANG** ẩn); ký hiệu tự vẽ của
  công trình → block reference CHÍNH LÀ block đó ở cấp ngoài cùng (trước: lồng trong `*U`), thuộc tính COS / TEN… điền chữ (block chưa có
  thuộc tính COS → dùng mẫu tool + cảnh báo). `LevelMark.Id` mới (rỗng ở bản vẽ cũ → cấp khi vẽ lại). Sửa COS: đúng cos một tầng → gắn tầng
  đó; không → lệch so với tầng đang gắn; chữ sai → về như cũ.
- Tên bản vẽ (khung mặt bằng): block `TPA_TEN_BV_<băm mã>` — **TEN_BAN_VE**, **TY_LE** là thuộc tính hiện (căn giữa như cũ). Sửa tên → tên
  riêng (gõ lại đúng tên tự đặt → bỏ tên riêng); sửa "TL 1:50" → tỷ lệ. Dời → bỏ qua (tên luôn bám lưới).
- Khung bản vẽ (từ 23/11, người dùng chốt "khung tên có tỉ lệ theo quy chuẩn như kí hiệu"): block DÙNG CHUNG `TPA_KHUNG_<khổ><N/D>` vẽ CỠ GIẤY (mm), co giãn đều, bản chèn
  **Scale X = tỷ lệ** (A3 1:25 → Scale 25) — như ký hiệu hướng nhìn / bóng trục. Đối tác / người dùng sửa Scale X (Properties, SCALE) = đổi tỷ lệ khung (đồng bộ trong phiên: hình
  bên trong vẽ lại theo như bảng nhỏ; file đối tác: báo, đổi bằng bảng nhỏ). Bản vẽ trước 23/11: `TPA_KHUNG_<khổ><N/D>_<tỷ lệ>` cỡ thật, Scale 1 — ⟳ chuyển sang block mới. Giá trị ô là thuộc tính hiện **SO_HIEU, TY_LE, NGAY,
  THIET_KE, NGUOI_VE, TEN_BAN_VE, CHU_DAU_TU, DIA_DIEM, CONG_TRINH**. Áp được: TEN_BAN_VE, NGAY; số hiệu (tool tự đánh), tỷ lệ (theo khổ) và
  thông tin dự án (chung mọi khung — sửa ở tab Dự án) → ghi chú. Bảng danh mục vẫn `*U` (I7b).
- Core `Project/SymbolObjects.cs`, `Sheets/SheetObjects.cs` (+ `SheetText.Key`), `BimKinds.LevelMark / PlanTitle / Sheet`; test `SymbolObjectsTests`.
- Đồng bộ trong phiên: `TPA_SYMBOL_SYNC_AUTO` (module Công trình), `TPA_SHEET_SYNC_AUTO` (module Bộ bản vẽ) qua `EditSync`. ⟳ (`TPA_VIEW_UPDATE`,
  `TPA_SHEET_UPDATE`, đánh số lại) bỏ qua ký hiệu / khung có sửa chưa quét + báo.
- Bộ áp: `SymbolPartnerApplier` (cos, tên bản vẽ), `SheetPartnerApplier` (khung).
- Tiền tố block cos MẪU của tool là `TPA_KHCOS_` (khác `TPA_COS_<tên>` của ký hiệu cos tự vẽ trong thư viện cá nhân — tool không bao giờ xóa / đổi
  tên block thư viện). `LevelMark.id` thêm mới là trường tùy chọn (bản cũ đọc được, cấp khi vẽ lại) — không đổi `schemaVersion`.
- Lệnh bộ bản vẽ (đánh số, sửa, thêm khung…) DỪNG + báo khi có khung tên đối tác sửa chưa quét (đánh số bỏ sót khung đó sẽ lệch danh mục);
  `TPA_DIM_AUTO` không vẽ lại tên bản vẽ đối tác sửa chưa quét; COPY tên bản vẽ trong phiên → bỏ bản sao + báo.
- Thử tay: F 338–344.

## Ghi chú I7b (đã code 26/10, nhánh `claude/interop-i7b-symbols`)

I7b làm mặt cắt / mặt đứng và trích đoạn; **I7c** (sau) = bóng trục (TEN_TRUC) và bảng thống kê / danh mục.

- **Đổi 27/12 (rà "tự do" phần 8): đường cắt, vùng trích là tay cầm của hình, vẽ lại ngay sau lệnh; bản chép là hình sống; khung dời, xoay, lật, phóng riêng thì giữ; chữ
  gõ tay giữ; nét sửa trong khối giữ — `project/sections.md` "Ký hiệu là tay cầm của hình".** Các dòng dưới tả bản đầu (26/10), chỗ nào khác thì theo mục đó.
- Đường cắt: block `TPA_DUONG_CAT_<băm mã>`, ký hiệu hai đầu là thuộc tính hiện **TEN_MAT_CAT** (đầu) / **TEN_MAT_CAT_2** (cuối). Sửa một đầu →
  đổi tên mặt cắt, khung mặt cắt vẽ lại theo ("MẶT CẮT B-B"); hai đầu ghi khác nhau / để trống → giữ đúng chữ đã gõ (27/12).
- Khung mặt cắt / mặt đứng: block `TPA_MAT_CAT_<băm mã>`; khung trích đoạn: `TPA_TRICH_DOAN_<băm mã>` (nét chép vẫn nằm trong block ẩn danh lồng
  bên trong — đối tác không cần sửa). Tên bản vẽ + tỷ lệ là thuộc tính hiện **TEN_BAN_VE / TY_LE** (như mặt bằng). Sửa tên → tên riêng (gõ lại
  đúng tên tự đặt → bỏ); sửa tỷ lệ → tỷ lệ khung (trích đoạn: tỷ lệ trích đoạn, nét chép phóng lại).
- Khung vùng trích: block `TPA_VUNG_TD_<băm mã>`, ký hiệu trong vòng tròn là **TEN_TRICH_DOAN** → đổi tên trích đoạn, khung trích đoạn vẽ lại.
- Mã BIM: khung dùng mã của mặt cắt / trích đoạn; đường cắt = `<mã>/cut`, vùng trích = `<mã>/callout` (bộ so 3 chiều ghép theo mã — không trùng).
  `BimKinds.SectionCut / Section / Callout / Detail`. Core `Project/SymbolObjects.Views.cs`, test `ViewSymbolObjectsTests`.
- Đồng bộ trong phiên: `TPA_VIEW_FOLLOW_AUTO` chạy sau mọi lệnh đồng bộ khác (`Services/ViewFrameSync`, `ViewFrameSet`; trước 27/12 chung `TPA_SYMBOL_SYNC_AUTO`, bỏ bản sao).
- Bộ áp `ViewFramePartnerApplier` (4 loại): làm lại trên bản của bạn đúng điều đối tác làm (dời, xoay, lật, phóng, kéo dài, gõ chữ, tham số động) rồi nhận như khi chính bạn vừa
  sửa. Khung hình chỉ dời / xoay theo + báo (hình vẽ lại theo đường cắt, lật hay phóng nữa là sai hai lần). Xóa ký hiệu → khung đi kèm giữ + báo. Bản chép, chèn thêm trong
  file riêng của đối tác → chưa hỗ trợ.
- ⟳ (`TPA_VIEW_UPDATE`) bỏ qua đường cắt / khung có chữ sửa chưa quét + báo. Bản vẽ cũ (`*U`): ⟳ chuyển sang block có tên, nhìn y như cũ.
- Sửa sau review (26/10, nhánh `claude/interop-i7b-fixes`): khung mặt cắt / trích đoạn tìm lại đường cắt / vùng trích theo mã khi handle đổi
  (MIRROR xóa gốc, cắt + dán); vùng trích bị lật → nét chép không xoay ngược; khung mặt cắt / trích đoạn bị xoay / lật / co giãn → dựng thẳng
  lại + báo (trong phiên), ⟳ giữ nguyên + báo khi chưa quét; ⟳ không vẽ lại bản COPY chưa đồng bộ (trùng mã) + báo; layer khóa không làm hỏng
  ⟳; bản chép lồng trong khung nhìn không làm block ký hiệu tách tên mới mỗi lần ⟳ (`ToolBlocks.Prepare(ignoreNestedCopies)`); dọn block thừa
  sau khi vẽ lại cả bản vẽ kịch bản; gõ lại đúng tên mặt đứng tự đặt theo trục ("MẶT ĐỨNG TRỤC 1-5") → bỏ tên riêng.
- Thử tay: F 345–353.

## Ghi chú I7c (đã code 26/10, nhánh `claude/interop-i7c-grids-tables`)

I7c làm **lưới trục**; bảng thống kê / danh mục tách sang **I7d** (đổi sang đối tượng AutoCAD Table — đụng 5 bộ vẽ bảng, làm riêng — xem
"Ghi chú I7d").

- Block lưới: `TPA_LUOI_<băm mã>`, đặt tại gốc toạ độ như cũ (nét trục + vòng bóng trong block). Tên trục là thuộc tính HIỆN căn giữa vòng:
  `TRUC_D<n>` = trục dọc thứ n, `TRUC_N<n>` = trục ngang thứ n, bóng đầu kia thêm `_2` (lưới hai đầu bóng). Lời nhắc "Tên trục dọc thứ 1"….
- Mã BIM của block lưới: `grid:<guid>` (lưới chung không có mã; mỗi block lưới là một chỗ đặt). `BimKinds.Grid`. Core `Grids/GridObjects.cs`
  (`BubbleTag / TryParseTag / ApplyBubbleNames / Transform`), `GridShape.BubbleTags`; test `GridObjectsTests`.
- Sửa tên ở bóng (EATTEDIT / Properties) → đổi tên trục trong **lưới chung** (khung công trình + bản nháp tab) → mọi block lưới + khung nhìn vẽ
  lại (`Services/GridSync.Rename`). Để trống, hai bóng của một trục ghi khác nhau, trùng tên trục khác → về như cũ + báo. Đổi chéo tên hai trục
  được.
- Dời / xoay block lưới → chỗ đặt mới (như trước); lật / co giãn → chỉ giữ dời / xoay + báo; COPY → chỗ đặt lưới mới (mã mới, dùng chung tên +
  nhịp). Đồng bộ trong phiên: chung `TPA_SYMBOL_SYNC_AUTO`.
- Bộ áp `GridPartnerApplier`: sửa tên, dời / xoay, xóa (tường / khung mặt bằng giữ), bản sao → chỗ đặt mới; chèn thêm → chưa hỗ trợ.
- Bản vẽ cũ (`*U`): lần sửa lưới / ⟳ lưới tiếp theo (`TPA_GRID_FORM`) chuyển sang block có tên.
- Sửa sau review (26/10, nhánh `claude/interop-i7c-fixes`): đổi tên trục theo TÊN CŨ ở bóng (không theo số thứ tự — lưới chung thêm / bớt trục
  sau khi gửi file vẫn đổi đúng trục; không còn trục đó → báo, không đổi); đồng bộ trong phiên làm hai bước (gom sửa của mọi block lưới, đổi tên
  một lần cuối) → không ghi đè sửa của block chưa tới lượt; vẽ lại lưới hàng loạt (`TPA_GRID_FORM`, `TPA_DIM_AUTO`, đổi tên) bỏ qua block có
  tên trục sửa chưa quét / bản COPY chưa đồng bộ + báo; ⟳ bỏ qua bản COPY tên bản vẽ chưa đồng bộ; bản chép lưới trong trích đoạn / bản vẽ kịch
  bản giữ block cũ tới khi khung nhìn vẽ lại (không lệch khi dời lưới); bản COPY lưới vẽ theo lưới chung; chỉ ghi lưới vào khung công trình ĐÃ
  LƯU (không kéo theo tầng đang vẽ); bản nháp tab đổi tên SAU khi giao dịch xong; đồng bộ / bộ áp tìm lưới trong Model (không theo layout đang mở).
- Thử tay: F 354–359, 391.

## Ghi chú I7d (đã code 26/10, nhánh `claude/jolly-feynman-2xr104`)

- Mọi bảng của tool là **đối tượng AutoCAD Table** (trước: BlockReference + block `*U` chứa nét + chữ): thống kê tường, cửa, cấu kiện, phòng, nội
  thất, danh mục bản vẽ. Đối tác bấm đúp sửa ô bằng AutoCAD thường. Nhìn như bảng cũ: hàng tiêu đề gộp ô (chữ 3,5 mm giấy, không viền), đầu cột +
  dòng (2,5 mm, căn giữa / căn trái theo cột), cao hàng 7 mm, viền mảnh 0,18 + khung ngoài / dưới đầu cột / trên dòng TỔNG đậm 0,50, kiểu chữ =
  kiểu chữ hiện hành của bản vẽ.
- Core `Sheets/TableDrawing.cs`: `TableSpec` (nội dung bảng — các `…Rules.Table` / `SheetRules.IndexTable` trả về TableSpec; `TableDrawing.Build`
  vẫn ra nét + chữ cho xem trước / test). `Sheets/TableObjects.cs`: khóa ô cho vân tay — tiêu đề `TIEU_DE`, đầu cột `DAU_COT_<n>`, ô
  `<KHÓA CỘT>_<dòng>` (khóa cột = tên cột không dấu: `TEN_BAN_VE_3`, `SO_HIEU_3`, `DT_M2_2`; dòng TỔNG là dòng cuối); `Classify` (tiêu đề / đầu cột /
  ô + các ô cùng dòng lúc tool ghi); `TableOverride` (tiêu đề riêng, khóa `TPA_TBL`, `tpa.tableoverride` v1); `BimKinds.Schedule / SheetIndex`
  (loại sinh từ mô hình — như tag). Test `TableObjectsTests`.
- Lớp Cad `Interop/ToolTables` (dùng chung): `Create` / `Render` (đổ lại nội dung, giữ chỗ + layer người dùng đặt, tiêu đề riêng, vân tay; bảng
  `*U` cũ → Table cùng chỗ, chép dữ liệu, xóa bản cũ; bản COPY → mã mới), `HasPendingEdits` (chỉ ô — dời / xoay không tính), `ApplyEdits`,
  `ReportSkipped`; `Fingerprints.Capture` đọc ô của Table làm "thuộc tính". Mỗi module vẽ bảng đăng ký **nguồn bảng** `IToolTableSource`
  (`WallTableSource`, `ComponentTableSource`, `RoomTableSource`, `FurnitureTableSource`, `SheetIndexTableSource`): vẽ lại một bảng + áp ô sửa.
- **Đổi 26/12: ô sửa tay, hàng, cột người dùng thêm bớt đều GIỮ — xem "Bảng: sửa tay" ngay dưới.** Bản đầu (26/10) làm thế này:
- Sửa ô áp được: **tiêu đề** (mọi bảng → tiêu đề riêng; gõ lại đúng tiêu đề tự đặt hoặc để trống → bỏ); **TÊN BẢN VẼ** trong danh mục → đổi tên
  khung có số hiệu cùng dòng (khung tên + mọi danh mục vẽ lại); **TÊN PHÒNG / SÀN / TƯỜNG / TRẦN** trong bảng phòng → đổi phòng có số + tên cùng
  dòng (như sửa ở tag). Ô số liệu (SL, dài, diện tích, khối lượng, số hiệu, khổ, tỷ lệ…) và đầu cột → bảng vẽ lại theo mô hình + ghi chú.
- Đồng bộ trong phiên: `TPA_TABLE_SYNC_AUTO` (module Đối tác, đăng ký `EditSync`) — mỗi bảng một giao dịch, lỗi (tên để trống) → bảng về như cũ
  + báo; gõ tay `TPA_TABLE_SYNC` = mọi bảng. Bộ áp đối tác dùng chung `TablePartnerApplier` (lớp Cad, module Đối tác đăng ký cho 2 loại): sửa ô,
  dời / xoay, xóa; bản sao / chèn thêm → chưa hỗ trợ; chỉ ô số liệu → "Chưa hỗ trợ" + ghi chú (quét file đang mở: bảng vẽ lại theo mô hình).
- Lệnh cập nhật bảng (sau lệnh tường / cửa / cấu kiện / phòng, đánh số bản vẽ, ⟳) BỎ QUA bảng có ô sửa tay chưa quét + báo dòng lệnh — không
  ghi đè im lặng (file đối tác mở thẳng: quét trước).
- Bảng ở layout (không phải Model) vẫn cập nhật, nhưng bộ quét đối tác chỉ quét Model (như mọi loại khác).
- Thử tay: F 360–369.

## Bảng: sửa tay (26/12, nhánh `claude1/tu-do-bang`; AGENTS mục 29, 32, 37)

Người dùng sửa bảng bằng lệnh AutoCAD, tay nắm hay ribbon Table Cell thì bảng giữ đúng như vậy; chỗ không ai đụng vẫn theo mô hình. Thay cho phần "ô số liệu, đầu cột → vẽ lại theo mô
hình" ở Ghi chú I7d (đó là đề xuất của AI ngày 26/10; người dùng chốt 02/12: không nhận được thì giữ nguyên chữ, không trả về như cũ).

| Người dùng làm | Bảng |
| --- | --- |
| gõ số khác vào ô tool tính, sửa tiêu đề, đầu cột, đặt công thức | giữ qua mọi lần cập nhật, dòng lệnh báo ngắn; bảng nhỏ tô cam ô đó, bấm vào là lấy lại chữ của tool. Gõ lại đúng chữ của tool cũng vậy |
| gõ đè một số, gõ số trên dòng mình thêm | dòng TỔNG cộng đúng những số đang thấy phía trên nó (xem dưới bảng này) |
| xóa trắng một ô | ô trống, vẫn đúng cỡ chữ khi gõ tiếp |
| gõ tên phòng, số phòng, sàn, tường, trần; tên bản vẽ; mã NCC, đơn giá của chỉ, len | phòng / khung bản vẽ / các chỉ của dòng đó đổi theo, mọi bảng khác đổi theo. Để trống tên → ô trống, phòng vẫn giữ tên + báo |
| chèn hàng, cột, gõ ghi chú | đi theo hàng, cột đứng trước nó; tool không ghi vào. AutoCAD chép cả nét đậm của hàng bên cạnh vào giữa bảng → tool kẻ lại thành nét mảnh, một lần duy nhất lúc vừa chèn |
| xóa hàng, cột của tool | thôi vẽ; số thứ tự và dòng TỔNG tính theo hàng còn lại. Bấm mắt ở bảng nhỏ là hiện lại đúng chỗ |
| đổi rộng cột, cao hàng, cỡ chữ, phông, màu, nét | giữ; hàng, cột mới lấy dáng của hàng, cột bên cạnh. Xóa hàng, cột ở mép thì khung ngoài vẫn đậm |
| gộp ô, tách ô | giữ, kể cả khi hàng đổi chỗ, cột ẩn rồi hiện lại (xem dưới bảng này). Tách ra thì ô của tool có chữ lại |
| dời, xoay, lật, SCALE | giữ; hàng mới theo cỡ chữ đang có trên bảng |
| COPY | bảng thứ hai, có sổ riêng, cũng theo mô hình |
| EXPLODE | thành nét + chữ của người dùng, tool thôi quản |
| khóa ô, nối Excel | tool không ghi vào ô đó |

Dòng TỔNG (Core `TableTotals`): số gõ đè thay cho số của tool; ô xóa trắng, gạch ngang thì không tính; số trên dòng người dùng thêm cũng cộng. Đọc được 12,5 · 1 234 567 · 1.234.567 · 12 m². Ô gõ chữ
("theo thực tế") thì vẫn tính số của tool. Không cộng: dòng mở đầu bằng "Tổng" / "Cộng" (đã là phép cộng), dòng nằm dưới TỔNG hay trên đầu cột, công thức trên dòng người dùng thêm (có thể nó đang lấy từ chính
dòng TỔNG). Gõ đè lên chính ô TỔNG thì giữ như mọi ô khác.

Ô gộp (`TablePlan.Merges`): đi theo hàng, cột của nó; mất bớt thì rút lại, cột hiện lại ở giữa thì nới ra. Dòng khác chen vào giữa: cùng chữ thì vẫn là một ô, khác chữ thì tách (để gộp là bảng giấu mất
số của dòng đó). Chữ người dùng gõ trong ô gộp và dáng của ô theo ô đầu mới. Ô đầu của tool trống (gộp STT với KIỂU ở dòng tổng) thì hiện chữ đầu tiên trong vùng: AutoCAD chỉ giữ chữ của ô đầu, để mặc là
mất chữ TỔNG. Số khuất dưới ô gộp không ai thấy nên TỔNG không cộng.

Cách làm:
- **Sổ của bảng** (`TableMemory`, nằm trong `TPA_TBL`): khóa từng hàng (kiểu tường, phòng, tờ… chứ không phải số thứ tự), từng cột, chữ tool ghi lần cuối, hàng / cột đã xóa, ô người dùng gõ. Mỗi hàng, cột
  của AutoCAD Table mang khóa đó trong custom data `TPA` → chèn, xóa, dời hàng kiểu gì cũng nhận ra.
- Core `Sheets/TableKeeping.cs`: `TableKeeper.Plan` so ba bên (chữ tool ghi lần cuối · chữ trên bảng · nội dung theo mô hình) → các bước chèn / xóa / ghi ô ít nhất. Cad `ToolTableGrid` (đọc bảng, đổ bảng mới),
  `ToolTableEditor` (làm từng bước, giữ dáng), `ToolTables.Sync` (ô áp được → mô hình qua `IToolTableSource.ApplyCells`, rồi vẽ).
- Bảng bản cũ chưa có sổ: dựng sổ từ vân tay (đủ chữ từng ô). Bảng cũ kẻ nhầm mọi nét 0,50 mà chưa ai sửa nét nào → kẻ lại một lần theo chuẩn (nét trong 0,18), chữ dài lùi khỏi nét kẻ.
- Mini panel (module Đối tác: `TableSelectionWatcher`, `TablePanelHost`, `TableQuickPanel`): **hình thu nhỏ của chính bảng đó** (Core `TableSketch`), mắt trên mỗi cột, bên trái mỗi hàng; phần đang ẩn mờ đi mà không
  đổi chỗ. Nút đầu bảng: hiện lại hết · lấy lại hết chữ của tool. Mỗi lần bấm là một lệnh `TPA_TABLE_QUICKEDIT` = một Ctrl+Z.

AutoCAD Table, đã đo trên 2021 (đừng đoán lại):
- Sau khi thêm bớt hàng, cột phải gọi cả `GenerateLayout()` lẫn `RecomputeTableBlock(true)`, thiếu cái sau thì chữ ở chỗ mới mà nét kẻ của bảng cũ.
- Ghi chữ trống thì ô mất cỡ chữ, gõ tiếp ra chữ li ti → ghi chữ trước, đặt cỡ sau (`ToolTableGrid.SetText`).
- `CellRange.Borders.Top`… của một vùng kẻ MỌI ô trong vùng → đặt nét từng ô. Hai ô kề nhau chung một nét.
- `Borders.Left.Margin` đổi lề PHẢI; lề trái phải dùng `Table.SetMargin(…, CellMargins.Left, …)` dù AutoCAD ghi là lỗi thời.
- Người dùng gộp ô, hoặc lưu rồi mở lại bảng có ô gộp, thì AutoCAD quên nét quanh vùng gộp: nét dưới chỉ còn ở cột đầu, nét phải chỉ còn ở hàng đầu của vùng (bảng vẽ lại là nét dưới tiêu đề mảnh đi, kẻ kiểu gì
  trước khi lưu cũng vậy) → `ToolTableEditor.LostLines` trả lại mỗi lần tool đụng vào bảng.
- Gộp ô: AutoCAD chỉ giữ chữ của ô đầu, kể cả khi ô đầu trống (ribbon và `EditTableCell … _O _M _A` hỏi Yes / No bằng hộp thoại, `MergeCells` thì không). Tách ra: các ô kia trống, cỡ chữ 5.
- Chèn, dời, xóa hàng nằm trong một ô gộp nhiều hàng: AutoCAD tự nới hoặc tự tách, chữ hàng chen vào bị che → tool tách trước, làm xong mới gộp lại (`ToolTableEditor.Unmerge` / `Merge`).
- `Cell.IsMerged` chỉ đúng ở ô ĐẦU của vùng gộp; hỏi một ô có đang khuất dưới ô gộp không thì dùng `Cell.GetMergeRange()` (ô nào trong vùng cũng trả vùng đó, ô thường trả null).
- Xóa cột đầu thì mất chữ ở ô tiêu đề gộp → chép trước, ghi lại sau. Hàng cao lên vì chữ xuống dòng không tự thấp lại.
- `InsertRowsAndInherit` / `InsertColumnsAndInherit` chép đủ cỡ, căn lề, màu, nét, lề; `InsertRows` thì không.
- Hàng chèn bằng `InsertRowsAndInherit` chỉ MƯỢN nét, chép nó sang chỗ khác bằng `CopyFrom` thì hàng mới mất nét đứng → đọc nét trước
  khi dời, dời xong kẻ lại (`ToolTableEditor.SideLine`). `TableCopyOptions.SkipFormat` chỉ chép chữ.

## Ghi chú I8a (đã code 26/10, nhánh `claude/interop-i8-dynamic-blocks`, PR riêng sau I7d — người dùng chốt 26/10)

- Model cửa trong thư viện gắn được **block động** của người dùng / công ty: Thư viện cửa › **Gắn block động…** → bấm block động đã chèn → tool
  dò tham số + thuộc tính (Core `DynamicDoors.Suggest`: rộng = khoảng cách tên RCUA / RONG / WIDTH…, góc mở = tham số góc, bản lề / hướng mở = tham
  số lật HINGE… / SWING…, tên = TEN_CUA / KY_HIEU…, kích thước = KICH_THUOC / KT…) → người dùng xác nhận / sửa từng mục ở dòng lệnh → chép NGUYÊN
  định nghĩa block động vào thư viện (`DoorBlocks.ExportDefinition`: block nằm trong bảng block của file .dwg, nạp lại bằng `WblockCloneObjects` —
  giữ tham số động; block thường vẫn WBLOCK / Insert như cũ).
- Bảng ánh xạ = `DoorBlockMap` (ParamMap của cửa — nguyên tắc 3) lưu trong `OpeningStyle.Dynamic` (trường mới tùy chọn `dynamic`, không đổi
  `schemaVersion`) → bản vẽ tự đủ.
- Quy ước block như block cửa tự vẽ: gốc = mép ô cửa phía BẢN LỀ trên mặt tường phía cửa MỞ, X dọc ô cửa, Y ra phía mở, tham số rộng kéo về +X.
  Hướng dẫn vẽ: `docs/user-guide/block-dong-cua.md`.
- Vẽ: cửa = CHÍNH block động ở cấp ngoài cùng (không lồng trong `TPA_CUA_…` — để đối tác dùng tay nắm), xoay / lật reference theo bản lề + hướng
  mở, tỷ lệ 1 (có tham số rộng; không có → co giãn đều như block thường), đặt rộng = B, góc mở = góc của kiểu vẽ, tham số lật = 0, thuộc tính ánh
  xạ (tên = mã kiểu, kích thước = "BxH"); envelope `tpa.opening` + vân tay `door` như cửa thường. Grip của tool trên cửa nhường cho grip động.
- Đọc lại (đồng bộ trong phiên + bộ áp đối tác, chung `OpeningSync.Apply`): `DynamicDoors.ToAnchorChanges` quy đổi tư thế reference + tham số
  động + thuộc tính ánh xạ → tư thế ĐIỂM NEO + MA_KIEU / RONG / CAO như block cửa thường: kéo rộng → RONG (giữ khoảng cách nách gần —
  ResizeCenter), lật tham số → đổi bản lề / hướng mở, góc → góc mở vẽ, KICH_THUOC "1000x2200" → rộng + cao, TEN_CUA → mã kiểu; tham số không có trong
  bảng ánh xạ → ghi chú. Bản COPY: điểm neo = ảnh của neo gốc qua phép biến đổi reference (`DynamicDoors.CopyAnchor`).
- Lớp Cad `Interop/DynamicBlocks` (đọc danh sách / đặt giá trị tham số động). Test Core `DynamicDoorsTests`.
- Chưa: block động đối tác chèn thêm (không có dữ liệu) → I8b nhận nuôi; block động nội thất / cos / mặt cắt → I8c.
- Thử tay: F 370–378.

## Ghi chú I8b (đã code 26/10, nhánh `claude/interop-i8b-adoption`, đặt trên I8a)

- **Nhận nuôi** = biến thứ vẽ / chèn bằng AutoCAD thường (chưa có dữ liệu BIM) thành đối tượng của tool:
  - **block cửa**: `TPA_CUA_…` dán từ file khác (thuộc tính MA_KIEU / RONG / CAO / CAO_DO), block của model thư viện / kiểu cửa (block thường co giãn
    theo B hoặc block động — I8a). Quy ước block cửa: gốc = mép bản lề trên mặt tường phía mở. Core `DoorAdoption`: tâm ô cửa, bản lề / hướng mở theo
    hướng block so với chiều vẽ tường, rộng (tham số động / bề rộng gốc × tỷ lệ), tham số lật đang bật, chữ tên / kích thước ánh xạ → lỗ mở trên tường
    gần nhất (trong nửa bề dày + 50 mm), kiểm tra vừa chỗ như bản COPY. Không nằm trên tường / chồng cửa khác → lỗi, giữ nguyên;
  - **block đồ nội thất**: `TPA_NT_…` (dựng sẵn: loại + kích thước từ tên, thuộc tính TEN / RONG / SAU), `TPA_NTF_…` (thư viện file), block đã dùng làm
    đồ trong bản vẽ (Core `FurnitureAdoption`). Block trong file → gắn dữ liệu vào CHÍNH block đó (giữ tư thế); từ file đối tác → đặt đồ mới;
  - **nét line / polyline thẳng trên layer TIM TƯỜNG** (layer trục tường của ⚙ Tiêu chuẩn — Q3) → tường theo kiểu đang chọn, nét = đường vẽ (`WallLineAdoption`,
    `BimKinds.WallLine`). Polyline có cung / nét mép tường đôi → chưa nhận (làm sau). Chỗ nối với tường khác cập nhật khi ⟳ / Trim giao.
- Lớp Cad `Interop/Adoption`: `IAdopter` (module Tường: `DoorAdopter`, `WallLineAdopter`; Nội thất: `FurnitureAdopter`), `Adopters.Catalog` (tên block / layer
  nhận nuôi được theo thư viện + bản vẽ của bạn), `Adopters.Capture` / `ScanCurves` (nét không có vân tay — đường chở trong vân tay "hiện trạng" bằng
  `CurvePath`).
- Bộ quét đối tác: block thư viện chưa có dữ liệu + nét trên layer tim tường → dòng "thêm mới, chưa có dữ liệu BIM (áp = nhận nuôi…)"; thứ đã có y hệt
  trong file của bạn (cùng handle) → bỏ khỏi bảng. Bộ chạy áp: dòng thêm mới → bộ nhận nuôi của loại đó (nạp block thư viện trước khi áp từ file đối tác).
- Lệnh **`TPA_ADOPT`** (tab Đối tác › **Nhận nuôi…**): chọn đối tượng trong file đang mở → nhận nuôi từng cái (mỗi cái một giao dịch, lỗi → giữ nguyên + báo).
- Test Core `WallAdoptionTests`, `FurnitureAdoptionTests`.
- Thử tay: F 379–386.

## Ghi chú I8c (đã code 26/10, nhánh `claude/interop-i8c-dynamic-symbols`, đặt trên I8b)

- **Đồ nội thất block động** (thư viện file / block của bạn): kéo tham số (rộng, sâu, kiểu…) bằng AutoCAD → kích thước đồ = khung bao hình block hiện
  tại × tỷ lệ (Core `InteriorSync.ResizeFromBlock`, không cần bảng ánh xạ — đúng với mọi tên tham số); đồ dựng sẵn của tool không đổi. Trong phiên:
  `InteriorEditSync` (trường `dyn:` của đồ); file đối tác: `InteriorPartnerApplier` đặt tham số đối tác lên block của bạn (`DynamicBlocks.ApplyChanges`)
  rồi đo lại. Bảng thống kê nội thất cập nhật.
- **Ký hiệu cos block động** (ký hiệu tự vẽ của công trình): ⟳ KHÔNG gán lại định nghĩa gốc nữa (so `DynamicBlockTableRecord`) → tham số người dùng / đối
  tác kéo (vị trí chữ, lật…) giữ nguyên; sửa trong phiên → vân tay mới; file đối tác → đặt tham số lên ký hiệu của bạn.
- **Cửa block động (I8a)**: tường vẽ lại giữ các tham số động NGOÀI bảng ánh xạ (vd. dày khuôn DT) như lần vẽ trước; ghi chú đổi thành "không đổi thông số cửa".
- Cad: `DynamicBlocks.ApplyChanges` (đặt giá trị từ trường "Tham số …" — số / chữ Visibility), `ToolBlocks.DynamicChanges`. Test `InteriorObjectsTests`
  (`ResizeFromBlock`).
- Chưa (I8d): ký hiệu mặt cắt block động của công ty (vd. `NT_Ky hieu cat doi`: Distance, Flip, Angle, ky hieu, BANVE) thay đường cắt của tool.
- Thử tay: F 387–390.

## Ghi chú I8d (đã code 26/10, nhánh `claude/interop-i8d-section-symbols`, đặt trên I8c + gộp sửa review I7c)

- Đường cắt vẽ được bằng **block động ký hiệu mặt cắt của công ty** (vd. `NT_Ky hieu cat doi`): tab Khung nhìn › **✎ Ký hiệu cắt…** (lệnh
  `TPA_SECTION_SYMBOL`) → bấm block động đã chèn → tool dò (Core `SectionCutBlocks.Suggest`: dài = tham số khoảng cách DISTANCE / LENGTH / DAI…,
  lật = tham số lật FLIP / LAT…, ký hiệu = thuộc tính KY HIEU / TEN / MC… — một hoặc hai đầu; số bản vẽ BANVE / SHEET không ánh xạ) → xác nhận /
  sửa ở dòng lệnh (+ "block chưa lật nhìn bên trái / phải") → bảng ánh xạ `SectionCutBlockMap` (ParamMap — nguyên tắc 3) lưu trong khung công trình
  (`ProjectModel.SectionCutBlock`, trường tùy chọn, không đổi `schemaVersion`) → ⟳ đổi mọi đường cắt sang block đó. "Bo" → về đường cắt của tool.
- Quy ước block: gốc = điểm ĐẦU đường cắt, X dọc về điểm cuối, tham số dài kéo về +X. Hướng dẫn: `docs/user-guide/block-dong-mat-cat.md`.
- Vẽ: đường cắt = CHÍNH block động ở cấp ngoài cùng (`Services/SectionCutBlockRenderer`), đặt dài = chiều dài, lật = phía nhìn ≠ phía chưa lật của
  block, thuộc tính ký hiệu = tên mặt cắt; thuộc tính / tham số ngoài ánh xạ giữ như người dùng sửa; envelope `tpa.sectioncut` + vân tay như cũ.
  Block không có trong bản vẽ / không còn là block động → đường cắt tool + báo.
- Đọc lại: khung mặt cắt lấy chiều dài / phía nhìn theo tham số (+ MIRROR) (`ViewRenderer.CutGeometry`). Trong phiên (`ViewFrameSet.Accept`):
  kéo dài / bấm lật → dữ liệu đường cắt + khung mặt cắt cắt lại; sửa ký hiệu → tên mặt cắt (ký hiệu hai đầu khác nhau → giữ, 27/12). File đối tác
  (`ViewFramePartnerApplier`): đặt tham số đối tác lên block của bạn (`DynamicBlocks.ApplyChanges`) rồi đọc lại. ⟳ bỏ qua đường cắt có tham số động
  sửa chưa quét (`ViewUpdater.HasPendingDynamic`).
- Test Core `SectionCutBlocksTests`.
- Sửa sau review (cùng PR): đổi kiểu ký hiệu (tool ↔ block công ty, block công ty khác) → chèn reference MỚI cùng tư thế / dấu tỷ lệ / layer /
  không gian rồi xóa cái cũ (gán block khác lên block động giữ dữ liệu biểu diễn cũ); block không có tham số lật → phía nhìn theo block + báo (dữ liệu
  khớp hình); sau khi đặt tham số đọc lại giá trị thật (tham số có bước / giới hạn); sửa ký hiệu sai + kéo tay nắm cùng lúc → chỉ trả chữ về; đối tác
  sửa ký hiệu trên đường cắt tool cũ vẫn áp được; `TPA_SECTION_SYMBOL` dừng khi còn đường cắt sửa chưa quét; chữ tắt dòng lệnh khác nhau (Ok / Dai /
  Lat / Kyhieu / Cuoi / Phianhin), ESC = hủy.
- Thử tay: F 392–397.

## Ghi chú I9 (đã code 27/10, nhánh `claude/jolly-feynman-2xr104`) — mỗi trục một block (ADR-0012)

Người dùng chọn "Tách đủ" (27/10) sau khi thấy EATTEDIT của block lưới liệt kê mọi bóng trục chung một hộp thoại.

- Mỗi trục của mỗi chỗ đặt lưới = block reference `TPA_TRUC_<tên trục không dấu>_<8 hex băm mã>` (Core `Grids/GridAxisObjects`): nét trục + đường
  gãy + vòng bóng; thuộc tính HIỆN `TEN` (bóng đầu) / `TEN_2` (bóng cuối); điểm chèn = đầu trục, góc 0; envelope `tpa.gridaxis` {grid, axis}; vân tay
  `gridaxis`, mã BIM `<mã lưới>/<mã trục>`.
- Block `TPA_LUOI_…` còn lại làm **neo** chỗ đặt: không nét, không thuộc tính; giữ `PlacedGrid` + `axisRefs` (mã trục → handle). Mọi `gridHandle`
  không đổi. Cad `GridRenderer` (Create / Update / Erase / EraseAxis), `GridAxisReader` (TryRead / FindAnchor / AnchorOf).
- Đọc lại (Core `GridAxisSync.Apply`, test `GridAxisSyncTests`): sửa TEN / TEN_2 → đổi tên trục; MOVE một trục → như grip thân (đổi khoảng / bước /
  bán kính, trục sau đi theo; trục thẳng phải còn song song, trục cung không dời được); MOVE mọi trục cùng một phép → dời / xoay chỗ đặt; ERASE một
  trục → xóa trục khỏi lưới chung, ERASE mọi trục → bỏ chỗ đặt; COPY một trục → trục phụ song song (tên gõ ở bản sao hoặc tự đặt "2a"); COPY mọi
  trục cùng phép → chỗ đặt mới; xoay riêng / lật / dời trục cung → không nhận, vẽ lại như cũ + báo.
- Trong phiên: `TPA_SYMBOL_SYNC(_AUTO)` → `Services/GridAxisEditSync` (Observe TRƯỚC mọi lần vẽ lại lưới, Apply sau vòng ký hiệu, trước bước đổi tên
  I7c). Lưới chung đổi + bật "cấu kiện đi theo" → cột / dầm / tường đi theo NGAY, không hỏi (G6; U lùi được cả hai).
- File đối tác: `PartnerScanner` nhận `TPA_TRUC_` là loại `gridaxis`; bộ áp `GridAxisPartnerApplier` gom mục cùng một chỗ đặt (`Prepare`) và áp chung
  một lần — "Áp hết" nhận ra dời cả lưới / chép cả lưới; áp từng mục chỉ áp mục đó. Quét file đang mở → đọc thẳng như trong phiên. Bộ áp neo
  `GridPartnerApplier` xóa neo = xóa cả các block trục.
- Bấm chọn block trục → mini panel đúng trục đó; grip trên block trục = ba grip của trục đó (không grip gốc); Áp tường lên lưới nhận block trục (chỉ
  trục được chọn, nhịp của cả lưới); kịch bản chép block trục theo hạng mục Lưới; PURGE nội bộ dọn `TPA_TRUC_` mồ côi.
- Bản vẽ cũ: lần vẽ lại lưới tiếp theo (OK bảng lưới, mini panel, grip, Dim tự động) dọn neo + tách trục; sửa bóng `TRUC_…` chưa quét vẫn giữ như I7c.
- Thử tay: F 482–494.

## Quyết định đã chốt (25/10)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| Q1 | Thư viện block động lấy từ đâu | Theo đề xuất: **cả hai** — bộ mẫu cơ bản (người dùng vẽ bằng Block Editor theo hướng dẫn của AI) + đăng ký block động của công ty kèm bảng ánh xạ tên thông số (RCUA → rộng cửa…). Block thuộc tính thường: tool tự tạo |
| Q2 | Thay đổi của đối tác áp thế nào | **Bảng** liệt kê mọi thay đổi; người dùng chọn mục để áp + nút **Áp hết**. Mục áp được mà có thể lỗi do xung đột → **cảnh báo**, không áp, để người dùng tự sửa bằng tool trên file của mình. Áp an toàn: mỗi mục một giao dịch, kiểm tra trước / sau, lỗi thì hoàn tác mục đó — không bao giờ làm hỏng file hay để đối tượng mất thông tin BIM |
| Q3 | Đối tác sửa HÌNH tường / sàn | Theo đề xuất (a): dời / copy / xóa / sửa thuộc tính; đoạn tường mới vẽ bằng nét → tool nhận nét CAD → tường (I8) |
| Q4 | Khi nào quét | **Người dùng chọn file / thư mục đối tác gửi lại rồi quét** (không tự quét khi mở file). So 3 chiều gốc / đối tác / của tôi, áp vào file đang mở |
| Q5 | Làm khi nào | **Làm ngay**, nâng cấp **mọi đối tượng đã có** trong tool (I1 → I8 trước G1b); mọi phát triển sau luôn theo hướng này |

## Ghi chú bóng trục block riêng (09/11, ADR-0020)

Người dùng: "dùng các quy chuẩn của ký hiệu hướng nhìn hiện tại để áp dụng cho kí hiệu trục cột" + ảnh block AXIS (Ø700 đậm / Ø800 mảnh / vạch tới R500 / chữ 350
Arial 0,8 Middle ở 1/100), chọn "Bóng là block riêng, Scale = tỷ lệ".
- Mỗi bóng = block reference `TPA_BONG_TRUC_<băm>` (1:1 mm giấy, Scale Uniformly, Scale = tỷ lệ bản vẽ), thuộc tính `TEN`, envelope `tpa.gridbubble`, vân tay `gridbubble`
  (`<mã trục>#TEN|TEN_2`). Block trục `TPA_TRUC_…` chỉ còn nét, giữ handle bóng.
- Sửa chữ bóng (EATTEDIT / file đối tác) → đổi tên trục; xóa / dời / chép riêng bóng → vẽ lại trả về như cũ. Bộ áp đối tác loại `gridbubble` = `GridAxisPartnerApplier`
  (chỉ nhận sửa chữ). Bóng trong mặt cắt / trích đoạn / bộ triển khai dùng cùng block.

## Ghi chú tường nét rời W4b (11/11, ADR-0021)

- Tường không còn là block (ADR-0021): nét tim mang vân tay (`Fingerprints.CaptureCarrier` — vị trí / góc / lật suy từ mốc XData) → quét như block; vùng gộp (polyline +
  hatch) không có vân tay → **nguồn thay đổi thêm** `IPartnerChangeSource` (`PartnerChangeSources`) do module vẽ đăng ký, bộ quét gọi `Scan` rồi `Resolve`. Loại mới
  `wallregion` ("Vùng tường"). Chi tiết + quyết định người dùng: spec `docs/specs/walls/wall-loose.md` "Ghi chú W4b".

## Tên block theo mã dự án (người dùng chốt 27/11, ADR-0023)

Người dùng: "các block đổi tên TPA thành mã kí hiệu dự án". Câu 1 → **mọi block, kể cả thư viện**; câu 2 → **tự đổi tên hết** (⟳ / lưu Mã dự án mới).

- Tên trên bản vẽ = `<mã>_<loại>_…` (vd. `KIMTON_TRUC_3_0D6DEECC`, `KIMTON_BONG_TRUC_…`); mã = Mã dự án (trống → rút từ tên → `DA`), `_` trong mã thành `-`.
- Nhận block tool: tiền `TPA` hoặc mã hiện tại / mã cũ (`ProjectInfo.PastCodes`) + loại của tool. Block người dùng khác dạng đó không bị đụng.
- Bộ quét đối tác: file đối tác mang tên cũ (`TPA_…` / mã cũ) vẫn khớp; đổi mã không thành dòng "Block" trong bảng thay đổi.
- Block nhóm `{DA}-{VITRI}-{NHOM}` đổi tên theo mã mới khi lưu Mã dự án (đang mở sửa thì giữ). Thử: F 1071–1074, 1080.
- Nét trục = Polyline mang dữ liệu (ADR-0024): vân tay có "Hình"; tab Thay đổi hiện nét trục sửa hình, Áp = vẽ thẳng lại.

## Đồng bộ trong phiên: hai điều phải giữ (26/12, `Interop/EditSync`)

- **Lệnh tool tự chạy luôn để lại một thay đổi trong bản vẽ.** Sổ gộp Ctrl+Z (Core `UndoGroups`) chỉ dám lùi tiếp khi bước vừa lùi có đổi bản vẽ. Có lượt lệnh tự chạy không sửa gì (chỉ báo "giữ hình bạn
  sửa"), người dùng phải bấm Ctrl+Z hai lần. `EditSync.TakeScope` tăng số đếm `TPA_SYNC_STEP` trong Named Objects Dictionary (`KeepStep`); số này không mang dữ liệu, không theo hồ sơ dự án sang file khác
  (`ProjectPackage.FileOnlyKeys`). Lệnh gửi bằng `SendFollowUp` (cập nhật bảng, phòng, bộ triển khai, áp grip…) không qua
  `TakeScope`: khung `Run` của từng module gọi `EditSync.KeepFollowUp`, lệnh nằm ngoài khung thì tự gọi ở dòng đầu. Test `FollowUpRepoTests` canh cả hai. (26/12: bảng thống kê thôi ghi khi chữ đã đúng, thế là
  xóa một tường rồi Ctrl+Z phải bấm hai lần.)
- **Đuôi của lệnh tool không phải người dùng sửa.** Tool xóa một nét có hatch liên kết thì SAU CommandEnded AutoCAD mới gỡ liên kết và đụng vào nét đã xóa. `EditSync.Mark` bỏ qua các thay đổi đó khi lệnh vừa
  xong là lệnh `TPA_…` (`DocState.ToolEnded`); đuôi của lệnh AutoCAD vẫn tính là của lệnh đó.
