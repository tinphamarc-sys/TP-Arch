# Tương thích đối tác — file mở bằng AutoCAD thường, tool đọc lại thay đổi (chặng I)

Trạng thái: **đề xuất 25/10, chờ người dùng duyệt Q1–Q5** (cuối file). Mục tiêu và nguyên tắc dưới đây người dùng đã chốt 25/10
(đã ghi `AGENTS.md`, ADR-0011). Chi tiết kỹ thuật và thứ tự làm chờ duyệt.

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
  giá trị tham số động, băm hình.
- **Mục lục** (NOD `TPA_INDEX`): id → handle + vân tay. Dùng để biết thứ đã bị xóa / nổ.
- Quét khi: mở file (chỉ báo, Q4), trước ⟳, bấm nút "Quét thay đổi". Phân loại:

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

## Tab "Thay đổi"

- Đầu tab: "Đối tác đã sửa 12 thứ: 3 cửa đổi kích thước, 1 tường dời, 2 tag sửa chữ, 1 cửa bị xóa…", kèm ngày quét và tên file.
- Danh sách nhóm theo loại. Bấm một dòng → zoom tới + tô sáng (cũ / mới). Mỗi dòng có nút: **Chấp nhận** (chuẩn hóa: cập nhật dữ liệu →
  vẽ lại đúng chuẩn layer / kiểu / mã → chỗ nối, dim, tag, thống kê cập nhật theo), **Trả lại** (vẽ lại theo dữ liệu cũ), **Bỏ qua**.
  Có nút **Chấp nhận tất cả**.
- **Nhật ký** lưu trong bản vẽ (NOD `TPA_CHANGELOG`): lần quét, từng mục, quyết định, thời gian — xem lại được lịch sử.
- Sau: xuất danh sách thay đổi (Excel / PDF) gửi lại đối tác; so sánh hai file.

## Mức hỗ trợ theo loại đối tượng (đề xuất)

| Đối tượng | Đối tác sửa bằng AutoCAD thường | Tool đọc lại |
| --- | --- | --- |
| Tag tường / cửa | chữ (EATTEDIT), dời | chữ khác mô hình → hỏi đổi mã kiểu / giữ chữ tay; dời → giữ vị trí tay |
| Cửa / cửa sổ | block động: rộng, hướng mở, bản lề, góc mở; thuộc tính TEN_CUA, KICH_THUOC, QUI_CACH; dời dọc tường | đổi thông số + vị trí trên tường |
| Tường | dời / xoay / lật / copy / xóa; thuộc tính MA_KIEU, DAY, CAO, CAO_DO_CHAN; hình (Q3) | như nay + thuộc tính |
| Cột, dầm, sàn | thuộc tính kích thước / vật liệu; dời / copy / xóa | cập nhật |
| Nội thất | block thư viện (động nếu có); thuộc tính MA, TEN, KICH_THUOC | cập nhật / nhận nuôi |
| Phòng | thuộc tính TEN_PHONG, VAT_LIEU_SAN, VAT_LIEU_TRAN (DIEN_TICH chỉ đọc) | tên, vật liệu |
| Ký hiệu cos | block động kiểu `level_elev`; COTCAODO, TENSAN | cos sửa tay → hỏi |
| Mặt cắt / trích đoạn | block động kiểu `NT_Ky hieu cat doi` (lật, độ dài); KY_HIEU, BANVE | vị trí đường cắt, tên |
| Lưới trục | bóng trục = block thuộc tính TEN_TRUC; trục = line | sửa tên trục → đổi tên |
| Dim | dim thường | không đọc (sinh lại) |
| Khung tên, bảng thống kê | thuộc tính khung tên; bảng = Table | thông tin dự án từ khung tên |
| Mô hình 3D | solid thường | không đọc (dựng lại) |

## Lộ trình — chặng I

| Bước | Nội dung | Nghiệm thu |
| --- | --- | --- |
| I0 | Spec này + quy tắc AGENTS.md + ADR-0011 (25/10) | người dùng duyệt Q1–Q5 |
| I1 | Nền (Core + lớp Cad): `BimSignature` (vân tay), `ObjectIndex` (mục lục NOD), `ChangeScanner` thuần có test, `ParamMap` (thuộc tính / tham số động / hình ↔ trường BIM), đọc / ghi tham số động (cheatsheet). Làm mẫu trên **tag** (đã là block thuộc tính) | sửa chữ tag bằng EATTEDIT → tool liệt kê đúng |
| I2 | Tab **Thay đổi**: danh sách, zoom, chấp nhận / trả lại / bỏ qua, chấp nhận tất cả, nhật ký | mục I1 xử lý được trên tab |
| I3 | **Cửa / cửa sổ** thành block reference riêng (tách khỏi block tường, tường khoét theo cửa), thư viện block động + ánh xạ (RCUA → rộng…) | đối tác đổi RCUA / Swing / dời cửa → tool nhận, tường khoét lại |
| I4 | Tường, cột, dầm, sàn, phòng → block có tên + thuộc tính ẩn / hiện | đối tác sửa MA_KIEU / CAO → tool chuẩn hóa |
| I5 | Ký hiệu: cos, mặt cắt, trích đoạn, bóng trục, tag phòng, khung tên → block thuộc tính / block động | sửa ký hiệu không cần tool |
| I6 | Nội thất + thư viện: thuộc tính, đăng ký block (động) của công ty + bảng ánh xạ | block công ty dùng như đồ của tool |
| I7 | Nhận nuôi: block thư viện đối tác chèn thêm, nét CAD → tường | đối tác vẽ thêm cửa / tường → tool nhận |

Nghiệm thu chung: mở file trên máy KHÔNG có TP-Arch (máy thứ 2 của người dùng) → sửa thử ~10 loại thay đổi ở bảng trên → mở lại bằng tool
→ tab Thay đổi liệt kê đủ → chấp nhận → bản vẽ đúng chuẩn, vẽ tiếp bình thường.

## Quyết định cần người dùng chốt

| # | Câu hỏi | Đề xuất |
| --- | --- | --- |
| Q1 | Thư viện block động lấy từ đâu (API không tạo được block động) | **Cả hai**: tool có bộ mẫu cơ bản (người dùng vẽ bằng Block Editor theo hướng dẫn từng bước của AI, gửi lên repo) **và** cho đăng ký block động của công ty kèm bảng ánh xạ tên thông số (vd. RCUA → rộng cửa, Swing → hướng mở) |
| Q2 | Thay đổi của đối tác áp vào mô hình thế nào | Chỉ áp khi người có tool bấm **Chấp nhận** trên tab Thay đổi. Riêng dời / xoay / lật có tùy chọn "tự chấp nhận" (bật sẵn, vì an toàn — như tường hiện nay) |
| Q3 | Đối tác muốn sửa HÌNH tường / sàn (kéo dài, thêm đoạn) | **(a)** bản 1: tường là block, đối tác dời / copy / xóa / sửa thuộc tính; hình thì vẽ nét mới → tool nhận nét CAD → tường (I7). (b) thêm đường tim là polyline thật kéo grip được → nhân đôi đối tượng, dễ lệch — để sau |
| Q4 | Khi nào quét | Tự quét khi mở file có TP-Arch nhưng **chỉ báo** ("có 12 thay đổi — mở tab"), không tự sửa gì; quét lại trước ⟳ |
| Q5 | Làm khi nào so với lưới v2 (G1b…) | Làm **I1 + I2 trước G1b** (nền chung cho mọi loại đối tượng). Sau đó chặng nào đụng loại đối tượng nào thì chuyển loại đó sang chuẩn mới (I3–I7 xen vào G / R) |
