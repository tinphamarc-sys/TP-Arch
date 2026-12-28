# Có gì mới — TP-Arch

> Mục **"## Chưa phát hành"** là ghi chú của bản sắp phát hành: khi bạn bấm Actions → release → Run workflow, nội dung mục này hiện trong bảng
> "Có bản mới" của tool trên máy người dùng (ADR-0014), rồi tự đổi thành "## <phiên bản> — <ngày>".
> AI: mỗi PR thêm 1–3 dòng ngắn, viết cho NGƯỜI DÙNG tool (việc làm được / lỗi đã sửa), không viết tên file / tên lớp.

## Chưa phát hành
- **Nút công cụ nét mảnh, gọn hơn**: icon vẽ lại nhỏ và tinh, mỗi icon là hình của thứ sẽ vẽ ra; cả tab Vẽ thấy hết trên một màn hình. Tab đi theo thứ tự làm hồ sơ (Dự án · Trục & Cos · Vẽ · Bản vẽ · Ghi chú · Thống kê · Tiêu chuẩn · Hồ sơ); nút ở góc phải trên cùng hiện hoặc ẩn tên tab.
- **Đổi mặt bằng, mặt cắt, mặt đứng ngay trên dòng lệnh**: đang trong lệnh vẽ, gõ **C** (mặt cắt), **D** (mặt đứng) hoặc **M** (mặt bằng), các lệnh sau vẽ tiếp ở hình đó. Ba nút Bằng · Cắt · Đứng ở đầu tab không còn.
- Mặt bằng kiến trúc, kích thước, nội thất, lát sàn, trần, kết cấu: mỗi loại một nút, bấm là quét rồi đặt ngay. Mẫu phòng, mẫu dự án cũng bấm là làm; lỡ xóa mẫu phòng thì bấm **Hoàn tác**.
- Gõ số khi vẽ trên mặt cắt, mặt đứng, dời đồ nội thất: tay chạm chuột đúng lúc bấm Enter thì số vẫn đúng như đã gõ (trước đây có lúc lệch vài mm).

## 0.6.4 — 2026-12-28
- **Vẽ trên mặt cắt, mặt đứng**: đầu tab Kiến trúc có ba nút Bằng · Cắt · Đứng. Chọn Cắt rồi vẽ sàn, dầm, tường, cột bằng đúng các nút quen: tường bấm một lần là đầy từ sàn tới đáy dầm, dầm tự treo dưới sàn, có sẵn hatch và lớp trát. Không cần tầng, trục hay mặt bằng.
- Món vẽ trên mặt cắt là nét AutoCAD thường: dời, xoay, kéo, co giãn, chép thoải mái, hatch và số đo theo hình mới. Bảng nhỏ có **hình của món, gõ số ngay trên đường dim**; nét có sẵn thì bấm N Từ nét.
- **Đặt cửa, cửa sổ, hốc ngay trên mặt cắt, mặt đứng**: chọn Cắt, bấm một lần vào tường là tường tự hở, có sẵn lanh tô, vữa bọc, khung kính, đáy cửa đúng cao từ sàn. Chọn Đứng thì ra ô cửa đúng cỡ. Cùng mã D1, S1… với mặt bằng.
- Dời, chép, kéo, xóa cửa trên mặt cắt bằng lệnh AutoCAD thoải mái: chỗ cũ tường tự liền, chỗ mới tự hở. Bấm cửa thì gõ cao, cao đáy, lanh tô ngay trên hình của bảng nhỏ.
- Cửa trên mặt cắt, mặt đứng là **một khối**: bấm vào kính, khung hay cánh đều là cả cửa. Mã cửa đã có mẫu thì vẽ đúng mẫu đó; đổi mẫu ở mặt bằng hoặc sửa block thì các hình đổi theo. Ba nút chọn chỗ đứng trong tường, V đổi phía mở.
- **Chỉ trần, len trên mặt cắt, mặt đứng**: chọn Cắt hoặc Đứng ở tab Nội thất, bấm một lần giữa phòng là xong cả dải, từ mặt tường này sang mặt tường kia. Len trên mặt đứng tự dừng ở cửa. Bảng nhỏ có hình của dải, bấm vào đầu nào thì đổi kiểu đầu đó.
- **Đặt đồ nội thất trên mặt cắt, mặt đứng**: chọn Cắt hoặc Đứng rồi đặt như ở mặt bằng, món tự đứng trên sàn, áp sát tường, cửa và món bên cạnh; tủ bếp trên treo đúng cao. Đầu bảng nhỏ có ba hình Bằng · Đứng · Bên, bấm hình nào vẽ mặt đó. Bảng đồ nội thất chỉ đếm món ở mặt bằng.
- **Vẽ trần giật cấp, khe rèm, khe LED trên mặt cắt, mặt đứng**: chọn Cắt hoặc Đứng ở tab Nội thất, bấm một lần trong phòng là có cả tấm trần, khung xương, đèn, ty treo tới đáy sàn. Bấm tiếp thì khe thêm vào chính trần đó. Bấm chọn trần thì gõ số ngay trên hình của bảng nhỏ.
- Kéo mép trần thì cả tấm đi theo mà vẫn dày đều; kéo một đầu lên thành trần dốc, uốn cong thành trần vòm cũng được, khung xương và ty treo tự theo. Trần áp mái, trần vòm: vẽ sẵn một LINE xiên hay một ARC, gõ N rồi bấm vào nét đó.
- **Lưới trục sửa thoải mái bằng mọi lệnh AutoCAD**: dời, xoay, lật, phóng, cắt, chép, xóa rồi OOPS, tách khối, đổi màu… hình giữ đúng như bạn vừa sửa, tool không trả về chỗ cũ. Bóng tên trục kéo đi đâu nằm đó, trục dời thì bóng đi theo.
- Cắt một nét trục thành nhiều khúc (BREAK, TRIM) thì vẫn là một trục: chọn khúc nào cũng dời cả trục, có thêm tay nắm ở chỗ cắt. Cả khối "Hệ trục" đang đóng cũng xoay, lật, phóng, tách được; layer đang khóa vẫn chạy đúng.
- **Trục cos cũng sửa thoải mái**: xoay, lật, phóng cả bộ thì ký hiệu ở đúng đầu, đúng cỡ, số cos giữ nguyên. TRIM, EXTEND một nét không kéo nét khác theo; xóa rồi OOPS về đủ nét và ký hiệu.
- **Tường, cửa, tên phòng sửa thoải mái bằng mọi lệnh AutoCAD**: dời, xoay, lật, phóng, kéo, cắt, chép, xóa rồi OOPS… hình giữ đúng như bạn vừa sửa. Bấm một tường rồi Delete là mất đúng tường đó, tường bên cạnh tự liền góc; diện tích phòng tính theo ngay.
- Sửa hai lỗi xóa nhầm: gõ E rồi rê chuột ngang qua tường khác thì tường ấy không bị xóa theo nữa; xóa mẫu tô của tường rồi xóa cửa thì cả phòng không biến mất nữa.
- **Cột, dầm, sàn sửa thoải mái**: có tay nắm, kéo từng cạnh được, mở khối ra vẽ thêm vẫn giữ; xóa cột thì tường tự liền. Nhiều tường chung một nét: bấm, quét, Shift + bấm nhận đúng từng tường, bảng nhỏ ghi đúng số tường đang chọn.
- **Khối Tường, khối Vật dụng đang đóng**: dời, xoay, lật, phóng cả khối rồi mở ra, mọi thứ đúng chỗ đang thấy. EXPLODE thì cửa không còn bị vẽ đôi; xóa khối thì bảng thống kê đổi ngay.
- **Chỉ trần, len sửa thoải mái**: bấm hoặc quét trúng mép là chọn cả dải, Delete không sót nét. TRIM, BREAK cắt ra hai dải, JOIN nối lại một; lật, phóng, dời, OOPS giữ đủ gân; gân bạn xóa hay sửa riêng thì tool thôi vẽ lại.
- Kéo tay nắm bằng chuột xong, bấm Ctrl+Z **một lần** là về (trước đây phải bấm hai lần).
- **Tag tường, ký hiệu cos, tên bản vẽ sửa thoải mái**: dời, xoay, lật, phóng, gõ chữ, đổi màu rồi bấm ⟳ vẫn y như bạn để. Tag đã xóa không tự hiện lại, bấm Tag tường là có lại. Chép hay lật cả mặt bằng thì tag của bản chép giữ chỗ, giữ chữ; dời lưới thì tên bản vẽ đi theo đúng khoảng bạn đã đặt.
- Khung tag và nét gạch dưới tên bản vẽ dài theo chữ: tên dài không còn thò ra ngoài.
- Bấm **Tạo tầng** lại thì mặt bằng, tường, ký hiệu cos đã vẽ vẫn đúng tầng cũ (trước đây bị ghi "TẦNG ĐÃ XÓA"); cao dầm riêng, tỷ lệ riêng của tầng cũng giữ.
- **Bảng thống kê, danh mục sửa thoải mái**: gõ số khác, chèn hay xóa hàng cột, đổi cỡ, đổi màu, phóng, chép… bảng giữ đúng như bạn sửa, phần còn lại vẫn tự cập nhật (trước đây bị trả về). Dòng TỔNG cộng đúng những số đang thấy, cả số bạn gõ. Gõ tên, số phòng ngay trong bảng thì phòng đổi theo; đơn giá, mã nhà cung cấp của chỉ trần, len cũng vậy.
- Bấm vào bảng là hiện **hình thu nhỏ của chính bảng đó**: bấm con mắt để ẩn, hiện từng cột, từng dòng; ô bạn gõ màu cam, bấm vào là về chữ của tool.
- Nét trong bảng thống kê nay mảnh, chỉ khung ngoài, đầu cột và dòng TỔNG đậm; chữ không còn dính sát nét kẻ.
- **Mặt cắt, mặt đứng công trình, mô hình 3D có lại tường** (bị mất từ đầu tháng 12): bản vẽ cũ chỉ cần bấm ⟳. Mặt đứng đủ nét hai góc nhà; tường vẽ rời từng bức thì góc vẫn kín, chân nhà còn một nét đậm.
- **Đường cắt, vùng trích là tay cầm của hình**: dời, lật, kéo tay nắm, gõ chữ… là mặt cắt, trích đoạn vẽ lại ngay, một lần Ctrl+Z lùi cả hai. Kéo phía nào khung dài ra phía đó, tường trong hình đứng yên.
- Khung mặt cắt, trích đoạn sửa thoải mái: dời, xoay, phóng, mở khối ra vẽ thêm, xóa nét, tô màu, bấm ⟳ vẫn còn. Chép cả đường cắt lẫn khung là được một cặp riêng.
- **Bảng nhỏ "Khung nhìn"**: bấm đường cắt, mặt cắt, mặt đứng hay trích đoạn là hiện hình nhỏ của nó, gõ thẳng chữ và kích thước trên hình; đổi tỷ lệ, bật tắt trục, cos, dim, lật hướng nhìn, nhảy qua lại giữa đường cắt và hình. Lỡ xóa một nửa thì có nút vẽ lại.
- Vẽ mặt cắt, mặt đứng không còn hỏi tên: tên tự ra, vẽ xong bảng nhỏ mở sẵn để sửa. Trích đoạn đầu tiên lấy tỷ lệ chẵn (1:10 thay cho 1:12).
- Ty treo trên mặt cắt triển khai: mảng hẹp không còn thành khối xám đặc.
- Hình nhỏ của tường, cửa, đồ trên tab và bảng nhỏ không còn bị cắt mất mép.
- **Tab bằng hình**: tab đi theo thứ tự làm hồ sơ (Dự án · Trục & Cos · Kiến trúc · Nội thất · Bản vẽ · Ghi chú · Thống kê · Tiêu chuẩn · Hồ sơ), có tên ngay dưới icon; mỗi nút là hình của thứ sẽ vẽ ra. "Từ nét", "Từ block" nằm cạnh nút vẽ cùng loại.
- **Vẽ ngay**: dưới nút Tường, Cửa, Đặt đồ có hàng ô T110, D1, G1… — bấm ô là vẽ luôn bằng kiểu đó; đang vẽ thì bấm để đổi kiểu.
- Mặt bằng kiến trúc, kích thước, nội thất, lát sàn, trần, kết cấu: mỗi loại một thẻ hình, bấm là quét rồi đặt ngay. Mẫu phòng, mẫu dự án cũng là thẻ; lỡ xóa mẫu phòng thì bấm **Hoàn tác**.
- Tab Dự án là một **khung tên thu nhỏ**, gõ thẳng vào ô, Enter sang ô kế.
- Mặt bằng lát sàn và mặt bằng trần nay có ô gạch / nét trần (trước đây bị trống).
- **Vẽ tường quanh phòng**: bấm lại điểm đầu rồi Space là tường kín, góc cuối liền (trước đây thiếu một ô vuông ở góc). Hụt vài phân thì hai đầu tự gặp nhau; kéo đầu tường về điểm đầu cũng vậy.
- **Thiết lập bộ** triển khai phòng: đổi nhiều ô liên tiếp không còn mất kích thước, không kéo cửa hay cao trần về số cũ. Đổi tên mặt cắt (A → 1, đổi chỗ B ↔ C) thì hình, khung và nét bạn sửa tay ở yên chỗ.
- "Vẽ lại cả nét sửa tay" là nút bấm một lần, không còn là ô tích dễ quên. Triển khai phòng xong là bảng nhỏ hiện ngay.
- Đặt phòng, len, chỉ trần quanh phòng vẽ bằng **nét CAD có cửa**: lấy đúng mặt tường, không còn chạy theo cánh cửa và cung mở (diện tích phòng trước đây bị thiếu), không vướng lưới trục, đồ hay chỉ trần đã vẽ.
- Vẽ len / chỉ trần **trước khi đặt tag phòng** cũng được: đặt tag sau là tự gắn, lên triển khai phòng. COPY cả phòng thì len, chỉ chép theo thuộc phòng mới.
- **Len theo cửa**: dời, đổi rộng, xóa hoặc đặt thêm cửa đi thì len chân tường tự liền chỗ cũ và hở đúng chỗ mới, cả trên bản triển khai phòng và Bảng len. Ctrl+Z một lần lùi cả hai; đầu len bạn đã kéo tay và len gạt Liền thì giữ nguyên.
- **Dời cửa thoải mái**: kéo cửa sang tường khác giữ nguyên mã, bản lề, phía mở (tường vuông góc thì cửa quay theo). Đè lên cửa khác, quá đầu tường, xoay lệch hay chép ra chỗ trống thì cửa vẫn là cửa, đứng riêng; đưa vào chỗ trống trên tường là tự gắn lại. Cắt rồi dán cửa, xóa rồi OOPS cũng giữ nguyên kiểu và bản lề.
- **Kéo cửa bằng tay nắm**: trượt dọc tường thì dừng sát cửa bên cạnh, không bị trả về chỗ cũ nữa. Kéo ra xa tường thì cửa đi theo con trỏ, tới gần tường khác là hút vào như lúc Đặt cửa; hình tạm có đủ cánh và cung mở.
- Đổi tên, số phòng: bảng thống kê chỉ trần / len ghi theo ngay.
- Block của mẫu đồ bạn lấy từ bản vẽ có tên không dấu, đối tác mở bằng AutoCAD thường không bị lỗi chữ.
- **Lấy mẫu đồ từ bản vẽ**: đang Đặt đồ bấm **S** (hoặc icon ống hút) → bấm một block / kéo khung 1–3 hình → thành món trong thư viện, đủ mặt bằng · đứng · bên, có ngay trên con trỏ. Chọn **Giãn** (đổi cỡ hình theo) hoặc **Cố định**.
- Thư viện đồ: kéo ô để xếp lại, đổi chủ đề, cho hiện thêm ở phòng khác; lỡ tay thì bấm **Hoàn tác** ở đáy bảng. Ô của file .dwg / block hiện hình thật.
- Bấm **ô vuông giữa món đồ** đang chọn để dời: tự hít mép tường, thẳng hàng món khác, số đo chạy theo. Shift đi thẳng, Ctrl không hút, R xoay, F lật.
- **Bỏ nút gạt Đồng bộ / Riêng** ở ký hiệu cửa, ký hiệu cos, trục cos, ghi chú vật liệu, ký hiệu hướng nhìn / trích đoạn, nét đứt bao phòng và bộ dim: sửa chỉ đổi thứ đang chọn. Muốn đổi cả loạt thì bấm nút "Áp cho N … khác" — rê chuột lên nút để thấy trước những gì sẽ đổi.
- Trục cos: sửa tên / cos chỉ đổi nét đó; nút "Áp cho cả tầng" mới ghi vào Bảng cao độ, nút "Theo bảng" để theo lại.
- **Thư viện đồ theo phòng**: 40 món có mã, trong đó trọn bộ vệ sinh (bồn cầu, lavabo, tắm, gương, phụ kiện). Chọn phòng → chủ đề → bấm hình; ★ đánh dấu hay dùng; tìm mọi phòng; tích nhiều món rồi **Đặt lần lượt** (N bỏ qua, T mở thư viện).
- **▸ Nâng cao** của đồ: thấy cùng lúc mặt đứng, mặt bên, mặt bằng kèm số đo, gõ số là hình đổi ngay. Thêm Cao, Cách sàn, Trống trước, Tim đến tường: gương đặt được trên lavabo, bồn cầu tự hút tim cách tường 400.
- Sửa một món đồ chỉ đổi món đó; muốn đổi cả loạt thì bấm nút "Áp cho N món … khác". **Lưu ý:** cập nhật mọi máy cùng lúc, bản cũ không đọc được đồ đặt bằng bản này.
- **Đặt đồ** (nội thất) tự do như Đặt cửa: gần tường tự áp mặt hoàn thiện, sát góc / sát đồ bên cạnh, giữa tường, thẳng tâm đồ đối diện; áp được cả tường chỉ là nét CAD / xref; chỗ trống đặt tự do. **R** xoay, **F** lật gương, **Tab** gõ số trên dim, **1–5** món gần đây (thay phím X, L).
- Bấm chọn một món đồ: hiện số đo tới tường / đồ xung quanh, **Tab** hoặc bấm số để dời đúng khoảng; đổi cỡ thì cạnh đang sát tường giữ nguyên chỗ; Lật = lật gương, không xoay 180° nữa.
- **Đặt cửa ở chỗ trống**: chưa có tường vẫn đặt được — cửa đi theo con trỏ, **R** xoay 90°; vẽ tường đi qua sau (hoặc dời cửa lên tường) là cửa tự gắn vào tường, giữ nguyên bản lề và phía mở.
- **Đặt cửa lên tường chỉ là nét CAD**: rê giữa hai nét song song (LINE / PLINE, cả xref) là cửa dính vào như tường thật; bấm đặt → tool cắt hở hai nét + vẽ má cửa. Xóa / dời cửa → nét tự liền lại. Nét trong xref chỉ đặt block cửa đè.
- **Đặt cửa** dễ hơn: bản lề tự sát nách gần (F lật), mép cửa tự hút cách nách 100 (đổi trong ▸) và thẳng tâm cửa trên tường song song (nét dóng xanh); Tab vòng 3 ô nách · rộng · nách (gõ rộng = đổi rộng cửa đang rê); **W** bấm hai mép ô cửa là đặt luôn.
- Bảng nhỏ Đặt cửa: 5 ô mã dùng gần đây (bấm hoặc phím 1–5), Bước kéo, Hút giữa, Bản lề sát nách — nhớ trên máy. Bỏ phím mũi tên khi đặt cửa (dùng F / V).

## 0.6.3 — 2026-12-22
- Bấm ô layer ở tab ⚙ Tiêu chuẩn: đối tượng đang chọn vào layer với màu ByLayer; chưa chọn gì thì layer thành hiện hành và màu vẽ mới về ByLayer.
- Nút mới **Len tường** (nhóm Sàn mới, tab Vẽ): vẽ len chân tường như chỉ trần — bấm điểm theo mặt tường, chọn nét có sẵn (N), quanh phòng (P) hoặc trên mặt cắt (C, nhiều điểm, đứng trên sàn). Mặt bằng là một nét trùng mặt tường, tự hở ở cửa đi (gạt Cắt cửa / Liền); thư viện len riêng L1–L5 (gỗ, gạch, nhựa, nhôm).
- Nút mới **Bảng len** (tab Thống kê): dài theo tường trừ chỗ cửa đi. Triển khai phòng vẽ len từ len bạn đã vẽ (thay ô "Cao len" cũ).
- Nút mới **Chỉ trần** (nhóm Trần): vẽ chỉ thạch cao / PU trên mặt bằng như PLINE theo mặt tường, chọn nét có sẵn (N), quanh cả phòng (P — không cắt ở cửa) hoặc đặt biên dạng trên mặt cắt (C). Mặt bằng có đủ gân, đầu chỉ vát 45° hoặc vuông.
- Bảng nhỏ Chỉ trần: 5 biên dạng gần đây, Cao · Rộng (giữ tỷ lệ) · Cos một hàng, gạt Tự do / Phòng; khối **Thư viện** ngay trong bảng: tìm, chọn bộ (thư mục con), lọc ★ / vật liệu, bấm ô là dùng, ＋ Từ bản vẽ tự lưu vào "Của tôi", sửa tên / vật liệu, nhân bản, chèn ra bản vẽ, lấy lại hình.
- Chỉ trần trên mặt cắt vẽ được nhiều điểm: bấm góc trần → các góc gấp của tường → điểm cuối; góc gấp hiện đúng hình phào, đầu chỉ cắt / thấy / cụt (phím C), F lật góc, U lùi. Chỉ che nét thấy cạnh tường phía sau — xóa / sửa chỉ thì nét tự trở lại.
- Chỉ trần theo tường cong và biên dạng có bán kính vẽ bằng cung trơn (không còn gãy khúc, không nét bán kính dọc cung).
- Chỉ trần theo phòng tự lên triển khai phòng thay cho phào (biên dạng cắt + nét thấy, cả tường xiên / trần giật cấp); ⌖ Nét trần bấm được trên nét trần của mặt cắt; phím F lật ngay khi đang vẽ.
- Nút mới **Bảng chỉ trần** (tab Thống kê): dài theo mặt tường × đơn giá, tự cập nhật; quét chọn nhiều chỉ để sửa cả nhóm một lần.
- ⚙ Tiêu chuẩn: khối mới **Kiểu dim** — hút một dim trên bản vẽ làm mẫu (Lưu → thư mục TP Arch), chỉnh nhanh chữ, mũi tên, gióng cố định, khoảng lớp, màu…; Áp chuẩn tạo / ghi đè kiểu M-Dim_1.xx cho các tỷ lệ bạn chọn, mọi dim tool vẽ dùng theo.
- Khối Kiểu dim gọn hơn: nút mũi tên nhỏ một hàng, dòng riêng cho vị trí chữ, ô màu nhỏ, chip tỷ lệ nhỏ có ô thêm ngay cuối hàng.
- Đổi ô trong khối Kiểu dim (nhãn cam) rồi bấm icon áp + quét dim: chỉ các dim đó đổi theo, ô tự về như chuẩn.
- Hốc tường trên tường có trát giờ bám đúng mặt vữa (trước bị lùi vào trong bằng bề dày vữa); hốc đã vẽ tự dời ra đúng chỗ khi bấm ⟳. Hốc xuyên tính bề dày cả lớp vữa.
- ⚙ Tiêu chuẩn: bấm Lưu là mẫu hatch chưa có trong thư viện TP Arch (mẫu đối tác, mẫu công ty) được chép vào TP Arch › Thư viện › Hatch — máy khác dùng thư mục TP Arch là có mẫu. Hút hatch đối tác giờ nhận cả mẫu kiểu PreDefined.

## 0.5.7 — 2026-12-19
- ⚙ Tiêu chuẩn: icon Lưu chỉ sáng khi có thay đổi thật — thêm rồi xóa ô, hay đổi rồi chọn lại như cũ thì icon mờ lại.
- ⚙ Tiêu chuẩn: icon hút cạnh LAYER / VẬT LIỆU giờ THÊM nhanh ô mới — bấm liên tiếp nét / hatch trên bản vẽ (Enter = xong), ô lấy đúng màu, kiểu nét, mẫu hatch; bấm Lưu để giữ. Mẫu hatch riêng chưa có trên máy được lưu vào thư mục TP Arch › Thư viện › Hatch.
- ⚙ Tiêu chuẩn › Tỷ lệ & chữ: dòng **Số lẻ** (= UNITS › Precision) có nút gạt — bật thì bản vẽ mở / tạo mới và khi Lưu tự theo số lẻ của tool; tắt thì bản vẽ giữ số riêng, tool vẫn nhớ số đã chọn.

## 0.5.6 — 2026-12-19
- Palette TP-Arch giữ đúng bề rộng bạn đã kéo khi vào / ra Block Editor (BEDIT) hoặc sửa xref (REFEDIT) — không còn bị nới to; cỡ AutoCAD tự đổi không còn bị nhớ nhầm.

## 0.5.5 — 2026-12-19
- Nút **Hốc tường** (gõ tắt HT) cạnh Vẽ tường: rê dọc mặt tường (tường TP-Arch, nét CAD, nét trong xref) như đặt cửa, có dim tạm hai bên, Tab gõ số; kích thước nhập một lần trên bảng nhỏ (gõ K để đổi); V vẽ khung 2 điểm, N biến nét PLINE / LINE / ARC thành hốc hình bất kỳ; sâu ≥ dày tường = hốc xuyên.
- Hốc là polyline thường: tường TP-Arch tự khoét, tường nét CAD bị cắt nét + khoét hatch đúng miệng hốc; MOVE / COPY / xóa hốc bằng lệnh AutoCAD thì tường tự nối lại / khoét chỗ mới. Mặt cắt / mặt đứng công trình và triển khai phòng có hốc, tự cập nhật.
- Bấm một hốc → bảng nhỏ sửa Rộng · Sâu · Bậu · Cao · Đỉnh, lật mặt, lanh tô. Triển khai phòng có hốc: mặt bằng khoét tường, mặt cắt qua hốc có mặt bên hốc nét thấy + lanh tô, mặt đứng có khung hốc.
- ⚙ Tiêu chuẩn: bấm ô layer / vật liệu để gán không còn làm ô sáng xanh — chỉ hiện thông báo nhỏ.
- Hốc tường đặt trong file xref mặt bằng giờ hiện trên mặt cắt / mặt đứng triển khai phòng và mặt cắt công trình ở file tổng.

## 0.5.4 — 2026-12-18
- Giao diện mới cho mọi tab: tên nhóm ở cột trái, nút icon + chữ xếp ngang gọn; icon trung tính, chỉ sáng cam khi rê chuột hoặc lệnh đang chạy. Mọi nhóm thu / mở được (▾) và nhớ trên máy; hàng Sửa chỉ còn icon (rê chuột xem tên + gõ tắt).
- ⚙ Tiêu chuẩn: ô layer 3 cột, layer đang vẽ nền cam nhạt + vạch cam bên trái; ô layer / vật liệu vừa gán sáng xanh thoáng qua. Ô vật liệu hiện tên mẫu hatch chữ mờ dưới tên.
- ⚙ Tiêu chuẩn: bấm số lượng layer / vật liệu trên đầu khối để chọn 2 – 5 ô một hàng (nhớ trên máy). Vật liệu 4 ô = hình trên tên dưới, 5 ô = chỉ hình, rê chuột xem tên.

## 0.5.3 — 2026-12-18
- ⚙ Tiêu chuẩn › Độ giãn nét của ô layer giờ áp cả cho nét bạn vẽ: chọn nét rồi bấm ô → nét nhận đúng độ giãn của ô; bấm ô để vẽ mới → nét vẽ ra theo độ giãn đó (đổi sang layer khác thì trả lại như cũ).
- ⚙ Tiêu chuẩn › Vật liệu: hình hatch trên ô vẽ đúng màu sẽ ra trên bản vẽ — mặc định màu của layer (ByLayer), chọn Màu riêng thì theo màu đó; đổi màu layer, ô đổi theo.

## 0.5.2 — 2026-12-18
- Bảng cửa tự tính số cửa mỗi tờ: cửa rộng (cửa trượt, cửa xếp…) không còn đè sang cột bên — một tờ A4 chứa 1–2 cửa, cột giãn theo cửa. Nét sàn tự cân giữa mặt đứng và mặt bằng, cửa cao vẫn đủ chỗ.
- Bảng cửa: chữ / hình bạn đã dời tay vẫn cập nhật khi đổi cấu tạo hay kích thước cửa — nội dung mới hiện ngay chỗ bạn đã dời.
- ⚙ Tiêu chuẩn: ô layer hai tầng (tên trên, nét dưới) dễ nhìn hơn, layer hiện hành tô cam nhẹ. Bỏ khoảng trống dưới tên tab ở mọi tab.
- Chuột phải ô vật liệu thêm Màu (mặc định ByLayer): hatch vẽ hoặc đổi từ ô ra đúng màu đã chọn.
- Sửa: gõ số mật độ, góc, tên, mã vật liệu và trong suốt, tên layer không được — giờ gõ NGAY trong menu chuột phải (nhận cả "2,5"), Enter là xong. Mũi tên › trong menu hiện đủ.
- ⚙ Tiêu chuẩn: ô layer xếp theo tên A–Z.
- Tab Vẽ gọn hơn: nhóm Tường chỉ còn nút Vẽ tường — "Từ nét" và "Theo lưới" thành lựa chọn ngay dòng lệnh khi vẽ tường (gõ N / L).
- Chuột phải ô layer thêm **Độ giãn nét** (hệ số, vd. 0,5 = gạch dày gấp đôi): nét đứt tool vẽ trên layer đó giãn theo; bấm Áp chuẩn thì nét tool đã vẽ cũng đổi.

## 0.5.1 — 2026-12-17
- ⚙ Tiêu chuẩn › Vật liệu: ô 2 cột thấp hơn (tên + mẫu hatch chữ nhỏ), thấy hết không cần lăn chuột. Chuột phải ô vật liệu chỉnh nhanh ngay trong menu: tên, mã, mẫu, mật độ, góc, layer.
- Chuột phải ô layer thêm Kiểu nét, Độ dày, Trong suốt; Áp chuẩn đặt đúng các thuộc tính này vào bản vẽ.

## 0.5.0 — 2026-12-17
- Nhóm Layer gọn hơn: 4 ô một hàng, bỏ 2 ô Dim / Hatch (layer dim / hatch có chữ cam D / H trên ô) và bỏ khung sửa; chuột phải ô layer để Đổi tên (gõ ngay trên ô), Màu, Làm layer dim / hatch. Icon Áp chuẩn, Hút mới. Ô vật liệu thấp hơn, thấy nhiều ô hơn.
- Palette TP-Arch nhớ cỡ bạn kéo: mở lại AutoCAD vẫn đúng bề rộng (khi dock) / rộng × cao (khi nổi).

## 0.4.9 — 2026-12-17
- ⚙ Tiêu chuẩn › Vật liệu: ô to hơn (2 cột, hình hatch lớn + tên mẫu). Bấm ô khi chưa chọn gì = chạy lệnh HATCH của AutoCAD với sẵn mẫu, tỉ lệ, góc của vật liệu; đang chọn hatch thì đổi các hatch đó sang vật liệu.
- Chuột phải ô vật liệu: Sửa vật liệu, Mẫu hatch, Layer riêng (mặc định theo layer hatch), Nhân bản, Xóa.

## 0.4.8 — 2026-12-17
- ⚙ Tiêu chuẩn › Layer gọn hơn: layer trùng tên gom một ô, ghi đủ tên (`A_Dim`); bấm ô khi chưa chọn gì = đặt layer hiện hành (ô hiện hành sáng cam), chọn đối tượng trước = đưa vào layer. Chuột phải ô → Làm layer dim / hatch: dim, hatch bạn vẽ tự vào layer đó.
- Nhóm mới **Layer hệ thống** (tim tường ẩn, len, phào, trần) dưới nhóm Layer, thu gọn được. Áp chuẩn chỉ thêm layer thường vào bản vẽ; layer hệ thống đã có thì cập nhật màu / nét. Layer `A_illustrator` đổi chữ i thường.

## 0.4.7 — 2026-12-17
- Tab bánh răng đổi tên **Thiết lập**: chọn **thư mục TP Arch** chứa mọi thư viện (cửa, ký hiệu, nội thất, hatch), mẫu (lưới, cao độ, dự án, triển khai), bộ tiêu chuẩn và thiết lập cá nhân (phím tắt, lựa chọn lần trước). Lần đầu tool tự tạo `Documents\TP Arch` và chép dữ liệu cũ sang; để thư mục này trên Google Drive hoặc copy sang máy khác, chọn lại ở tab Thiết lập là có đủ.
- ⚙ Tiêu chuẩn giờ là MỘT bộ chung cho mọi bản vẽ, đầu tab còn 2 nút: **Bộ chuẩn** (Lưu, Gốc, chọn bộ khác, lưu thành bộ mới, đổi tên, xóa — chỉ ghi vào thư mục TP Arch) và **Áp chuẩn** (áp bộ đã lưu vào bản vẽ đang mở). Bản vẽ chỉ đổi khi bạn bấm Áp chuẩn.
- Nhanh hơn trên bản vẽ có nhiều bộ triển khai phòng: sau mỗi lệnh, bấm ⟳, bấm ký hiệu, Áp trần — tool không còn đọc lại cả bản vẽ cho từng bộ (file 12 bộ: bước xét từ ~1 giây còn ~0,2 giây).
- Sửa lỗi: bảng thống kê tường / cửa / phòng không tạo được trên bản vẽ mới; "Tường từ nét đối tác" lỗi cả lệnh khi hatch tường chồng lệch; lỗi ghi log khi đóng AutoCAD, khi chọn tường có cửa sát mép, khi xóa đối tượng cạnh bộ triển khai.
- Lệnh mới `TPA_PERF` (gõ tay): đo tốc độ bộ triển khai trên bản vẽ đang mở — gửi kèm file log khi thấy chậm.
- Bảng thống kê cửa: mặc định tỷ lệ 1/50 trong khung A4 ngang; gõ T khi đặt bảng để đổi sang 1/100 khung A3. Hình cửa luôn đúng kích thước thật, chỉ khung, chữ, ký hiệu, nét nhỏ theo tỷ lệ.
- Mini panel tường rộng hơn: đủ chữ "Mép trái · Tim · Mép phải", ô kiểu, số cao; đầu panel ghi "Tường" + mã kiểu · chiều dài. Số trong ô nhập của mọi mini panel không còn bị cắt mép dưới.
- Mặt cắt, mặt bằng triển khai chuẩn hơn: nét / dim lệch dưới 4 mm coi là một (hết nét thấy kép, dim lẻ 1–4 mm); cửa trên mặt cắt khít đúng bề dày tường; nét sửa tay cũ không còn chặn nét đúng (báo một lần "bỏ N nét sửa tay cũ", Ctrl+Z lấy lại).
- Dim bạn tự tách / gộp (kéo grip, chép dim) được giữ, tool không vẽ dim đè lên; dim / nét tool đã xóa không tự hiện lại khi cập nhật.
- Chuẩn hóa xref: tường dày lẻ về số tròn (98 → 100, 197 → 200) giữ mặt thẳng hàng, cửa lệch đầu tường ≤ 4 mm tự khít; bấm lại bước Tường trên file đã chuẩn hóa để cân chỉnh tại chỗ.

## 0.4.6 — 2026-12-16

- Giao diện mới "kiểu C": nút lệnh to hơn, có tên ngắn dưới dạng chữ cạnh icon, mỗi nhóm một màu (tab Vẽ); tên nhóm có màu, bấm để thu gọn.
- Logo và tên "TP Arch" ở đầu palette; ⚙ Tiêu chuẩn chuyển lên ngay sau Dự án; nhóm Sửa xuống cuối tab Vẽ.
- ⚙ Tiêu chuẩn mới: chọn tỷ lệ bằng chip, cỡ chữ dim đổi được; chọn đối tượng rồi bấm ô layer / vật liệu là gán ngay, icon hút lấy layer / vật liệu từ bản vẽ. Khung tên (Chủ trì, Kiểm tra, Giai đoạn, Ngày) chuyển về tab Dự án.
- Mini panel gọn hơn: Xoay / Lật / Xóa lên đầu panel, ô số có "mm"; Trục & Cos ghim được lưới / cao độ mặc định; Xuất bản, Đối tác, Triển khai dạng thẻ như bản thiết kế.
- Mọi nút cùng tông cam, nút chỉ sáng khi lệnh của nó đang chạy; logo mới. ⚙ Tiêu chuẩn xuống dưới Thống kê; nút Bộ dữ liệu dự án và Ghi xref (sáng khi có xref cần cập nhật) ở thanh icon dọc dưới Đối tác.
- Đầu palette luôn có chữ "TP Arch"; thẻ lưới / cao độ đã lưu có ảnh nhỏ và tóm tắt một dòng như bản thiết kế; ⚙ Tiêu chuẩn bỏ dòng mô tả, nét mẫu layer dày hơn.
- Icon ⚙ Tiêu chuẩn đổi thành chồng layer, ô Trợ giúp ở đáy là bánh răng; nút Bộ dữ liệu dự án và Ghi xref xuống đáy thanh icon.
- Giao diện tối bớt ám nâu: nền xám nghiêng lạnh một chút, ô icon cam nhạt hơn. Tên nhóm (Tường, Cửa, Chuẩn hóa…) chữ trắng.

## 0.4.5 — 2026-12-15

- Giao diện thứ ba đổi sang tông trang web GitHub (nền tối gần đen, khung xám xanh, chữ sáng), nút chính vẫn cam. Nút theme đầu palette đổi vòng Tối → GitHub → Sáng; ai đã chọn giao diện AutoCAD sẽ tự sang GitHub.

## 0.4.4 — 2026-12-15

- Giao diện mới "AutoCAD": palette, mini panel và các bảng TP-Arch dùng nền xanh xám như AutoCAD, nút chính vẫn cam. Bấm nút theme ở đầu palette để đổi vòng Tối → AutoCAD → Sáng; tool nhớ lựa chọn.

## 0.4.3 — 2026-12-15

- Mini panel cửa: nhấn giữ ô hình Mặt bằng / Mặt đứng / Mặt cắt rồi kéo ra bản vẽ → đặt cửa (hoặc hình mặt đứng / mặt cắt) cùng mã, bấm nhiều chỗ, X xoay, L lật.
- Sửa block cửa mặt bằng bằng BEDIT → mọi cửa cùng mã (trên tường và cửa kéo ra) đổi theo, như block mặt đứng / mặt cắt.
- Kéo cửa từ mọi nơi: cửa trong block (bấm block chỗ cửa → mini panel Cửa), cửa trên hình triển khai, cửa xref — cùng mã ra cùng một block. Cửa kéo từ xref nối mã hai chiều: sửa kiểu ở file tổng → bấm "Cập nhật xref" là xref đổi theo.
- Nút **Mã cửa** (tab Vẽ, cạnh Đặt cửa): danh sách mọi mã cửa kèm số cửa đang dùng (trong file · trong block · trong xref). Đổi tên, sửa cỡ, nhân bản mã; xóa mã đang dùng thì chọn chuyển cửa sang mã khác hoặc xóa luôn các cửa đó; Dọn bỏ mã và block cửa không dùng.
- **Thư viện cửa** thành thư mục `TP_Doors` (mặc định trong Documents, đổi sang Google Drive được — máy khác chọn cùng thư mục là dùng chung): 4 phần Mặt bằng · Mặt đứng · Mặt cắt · Bộ cửa, chia nhóm, mỗi mẫu một file .dwg có hình demo. Thêm mẫu bằng bấm / quét nét; Bộ cửa ghép từ 3 mẫu rời hoặc quét. Thư viện cũ tự chuyển vào.
- Bấm ô Mặt bằng / Mặt đứng / Mặt cắt trên mini panel cửa hoặc bảng Mã cửa → ô chọn nhanh thư viện hiện cạnh bên, bấm hình là áp; vẫn bấm / quét nét trên bản vẽ được cùng lúc. Nút **Bộ cửa** áp cả 3 mặt.

## 0.4.2 — 2026-12-14
- **Trục cos** giống lưới trục: nét gạch chấm theo tỷ lệ như nét lưới; ô kéo hai đầu và nét đứt gióng nằm ở mép ngoài ký hiệu cos.
- Chọn một trục cos → **dim ảo** tới trục cos dưới / trên; Tab hoặc gõ số để đổi khoảng cách giữa các cao độ.
- Trục cos: ô **Tự đánh** cạnh ô Tên — COPY / xóa / dời một trục thì tên tầng tự nhảy lại (Tầng 1, 2… · Mái trên cùng); COPY hoặc dời một trục lên xuống thì chữ cos đổi theo chỗ mới.
- Nút Bảng cao độ trên mini panel trục cos Riêng mở bảng của **đúng bộ đang chọn**: sửa / thêm / xóa cao độ là các trục của bộ đổi theo.

## 0.4.1 — 2026-12-14
- Sửa lỗi **Tag cửa** / **Bảng cửa** không quét được cửa nằm trong block (mặt bằng đã đóng block tầng), xref đặt trong block, xref lồng xref. Xref bị lệch tỷ lệ do khác đơn vị → báo rõ tên xref và tỷ lệ.
- **Bản vẽ triển khai mượt hơn**: dời chữ ghi chú, hay quét chọn dời nguyên một mặt cắt → không còn vẽ lại cả bộ (hatch, dim, nét giữ nguyên); leader tự nối theo chữ (trước 0,5–3 giây, nay dưới 0,1 giây).
- Sau mỗi lệnh, tool chỉ xét bộ triển khai có đối tượng vừa đổi (trước đọc lại mọi bộ). Lần sửa đầu tiên sau khi cập nhật bản mới vẫn vẽ lại một lần.
- **Dời tên phòng** (tag phòng) trong phòng: tức thì, không tìm lại biên phòng, không vẽ lại bộ triển khai (trước ~1–1,5 giây mỗi lần dời).
- **Mặt cắt triển khai**: cột nằm trong tường / lệch mặt tường ít (dưới 30 mm — nét mặt bằng vẽ chưa khít) không còn sinh nét thấy thừa ở mép cột.
- **Mini panel cửa** trong file và cửa xref ở file tổng nay là MỘT bảng giống hệt nhau: Kích thước rộng × cao, Bậu / Đỉnh mỗi thứ một hàng; Đồng bộ | Riêng và các icon (lật, dời, loại cửa, xóa) gom một hàng; icon xóa / lật / xoay mẫu nằm dọc trong ô mẫu (cỡ đủ), ô mẫu cố định không co kéo khi chọn mẫu.
- Sửa lỗi bấm ô mẫu cửa khi cửa đang được chọn: tool tự lấy luôn block cửa làm mẫu (Mặt bằng → Mặt đứng) thay vì chờ bạn quét.
- Cửa trong file sửa được Loại / Rộng / Cao / Bậu và đổi tên mã (bấm mã trên đầu panel) ngay trên mini panel: Đồng bộ = mọi cửa cùng kiểu đổi theo, Riêng = chỉ cửa này. Bỏ ô Bước kéo khỏi panel cửa.
- **Trục phụ** (vd. 2a): bấm chọn hoặc vừa thêm thì hiện dim ảo tới hai trục bên cạnh như trục chính — Tab / gõ số để chỉnh khoảng.
- Mini panel **trục**: ô **Giảm dần** cạnh tên trục — đảo tên cả dãy A–E thành E–A (1–5 thành 5–1), chỉ đổi chữ trong bóng, lưới giữ nguyên kích thước.
- Nút **Trục đơn** (tab Trục & Cos): bấm điểm đầu → điểm cuối là ra một trục; bấm gần lưới đang có thì trục vào lưới đó, tên tự đánh tiếp.
- Mini panel lưới có ô **Tỷ lệ** (sẵn 1/50, 1/100, 1/200…, gõ được tỷ lệ khác); lưới mới mặc định 1/100.
- **Quét lưới** bấm nét để chọn layer trục trước, rồi quét lấy được cả nét trục nằm trong block / xref (bỏ nét khác layer, bỏ vòng tròn bóng).
- **Cao độ** làm như lưới trục: [Vẽ cao độ] (bảng gọn gõ "3600 3x3300" rồi bấm 2 điểm), [Cos đơn] (bấm 2 điểm, cos tự tính theo trục cos bên cạnh), [Quét cao độ] (chọn layer, quét nét ngang cả trong block / xref thành trục cos).
- Mini panel trục cos có ô **Tỷ lệ** và nút ★ **Lưu**: cao độ đã lưu hiện thành thẻ trên tab, bấm thẻ rồi bấm 2 điểm là vẽ lại ở bản vẽ khác.

## 0.4.0 — 2026-12-11
- **Bấm cửa** trên hình triển khai / mặt bằng xref: mini panel hiện ngay (trước khựng 1–2 giây trên file có nhiều bản chèn xref).
- Sửa lỗi cửa trên **mặt cắt triển khai** khác mẫu trên mini panel: hình đã dời nguyên khối nay vẽ lại theo mẫu mới (trước bị coi là sửa tay nên giữ bản cũ); file cũ tự sửa ở lần đồng bộ đầu.
- **Chọn mẫu cửa** (Mặt đứng / Mặt cắt) quét từ bản vẽ: giữ lại chữ và ký hiệu của bạn (chữ, mũi tên tô đặc, leader); hatch kính phủ qua đố / khung tự khoét theo đố — nhanh cả khi khung vẽ nhiều nét song song (hatch nhôm trong khung giữ nguyên).
- Sửa lỗi hiển thị ô **Cấu tạo** trên mini panel Cửa: chữ "Chọn mẫu" không còn đè lên tên mẫu.
- Sửa lỗi **Bảng thống kê cửa**: dời bảng (hoặc chỉ vài khung của bảng) rồi chọn cấu tạo / đổi mẫu cửa → bảng vẽ lại đúng chỗ mới (trước: chữ nằm chỗ cũ, mẫu mặt đứng mới không lên bảng); chữ lỡ nằm chỗ cũ tự về đúng khung.
- **Cửa mặt bằng**: cửa đối tác đã chuẩn hóa có cung mở cửa nét đứt → block cửa giữ nét đứt (gạch dày như bảng thống kê cửa).
- Nút **Phía mở / Giữa / Phía kia** của cửa có mẫu mặt bằng: cửa đứng đúng như mẫu cho tới khi bấm; bấm thì bỏ khoảng trống rồi đặt đúng chỗ. Nút lật ⇕ dưới ô Mặt bằng
  không còn làm cửa văng ra khỏi tường (lật khuôn tại chỗ, cánh giữ nguyên).
- **Bảng thống kê cửa**: bảng cách đều 4 cạnh khung A3 (3000 ở 1/100), ký hiệu cos sàn hoàn thiện nằm trong cột nhãn (chữ cao 200 rộng 0,7), nét sàn là nét trục, nét đứt hướng mở cửa dày đều hơn.
- Ký hiệu cos tam giác (bảng cửa, mặt cắt, trục cos): vạch ngang cao hơn, chữ tên nằm giữa vạch và mũi — mũi đặt đúng nét sàn mà chữ không cắt nét.
- **Cửa dời tự do**: MOVE cửa lệch trong tường → giữ đúng chỗ (không bị kéo về); kéo hẳn ra ngoài tường → thành cửa tự do đúng chỗ thả, không còn báo cấm. Nút Phía mở / Giữa / Phía kia dời được cả cửa có mẫu quét kèm khoảng trống.
- Mini panel **Cửa** có thêm mục ▸ **Cấu tạo**: chọn trong 65 mẫu cấu tạo cửa thông dụng (gỗ cánh phẳng / pano, MDF, HDF, nhôm hệ 55 / 93 / slim, uPVC, kính, thép chống cháy, cửa cuốn, cửa sổ…) hoặc gõ tự do, lưu thành "mẫu của tôi". Cửa cùng mã dùng chung cấu tạo, tự lên hàng CẤU TẠO của bảng.
- Sửa lỗi: **Bảng thống kê cửa** và **Tag cửa** không nhận cửa của mặt bằng xref khi quét từ trái sang phải (khung xanh) hoặc khi quét qua các ký hiệu cửa — nay quét kiểu nào cũng lấy được cửa xref có tâm trong khung.
- Sửa lỗi: gỡ xref khỏi file tổng xong, bấm Cập nhật xref vẫn báo "không còn xref này trong bản vẽ tổng". Nay sửa cửa của xref đã gỡ được bỏ qua; nếu cùng file với xref còn lại thì ghi vào xref đó.
- Sửa lỗi: cửa tự do nằm trong xref — ở file tổng bấm vào không ra mini panel, Tag cửa không nhận. Nay bấm ra panel cửa xref như cửa trên tường, Tag cửa / bảng thống kê cửa đếm được, Cập nhật xref ghi được sửa vào file xref.
- Sửa lỗi: file tổng gắn cùng một file xref dưới hai tên khác nhau (vd. `MB_KT_T1_v2` và `KIMTON_T1_MB`) → mẫu cửa trên mặt cắt vẽ lệch chỗ, Tag cửa thiếu ký hiệu. Nay mỗi bản chèn có cửa riêng; sửa cửa ở bản chèn nào cũng hiện đúng ở mọi bản chèn.
- **Chuẩn hóa cửa** (tab Vẽ › Chuẩn hóa › Cửa) không còn đụng vào tường bạn vẽ: trước đây cửa nằm trong khe giữa hai đoạn tường có thể làm mất một đoạn tường — nay tường giữ nguyên.
- Cửa không nằm trong tường (cửa trong khe tường, cửa lùa / cửa xếp dài, cửa đứng riêng) nay vẫn chuẩn hóa được thành **cửa tự do**: hình giữ đúng chỗ, bấm vào ra mini panel Cửa, Tag cửa và bảng thống kê cửa đếm được; dời / xoay / chép tự do.
- Sửa: Ctrl+C / Ctrl+V bộ triển khai phòng (kèm mặt bằng xref) sang bản vẽ khác có lúc làm các hình của bộ hiện thêm một lần ở chỗ cũ, kèm nét chú thích kéo dài — nay bộ dán nằm đúng chỗ dán, không vẽ lại, không sinh hình thừa.
- Bộ triển khai dán bằng AutoCAD không cài tool (đối tác dán rồi gửi lại) cũng được nhận đúng chỗ dán khi mở bằng tool.
- Mini panel **Cửa** (bấm cửa trên hình triển khai — cửa xref hoặc nền đối tác): thêm ô **Đỉnh** = bậu + cao; gõ đỉnh là tool tự tính lại chiều cao cửa (bậu giữ nguyên).
- Bấm vào **mã cửa** (chữ cam góc trên bên phải panel) để đổi tên tự do: Đồng bộ đổi mọi cửa cùng mã, Riêng chỉ cửa đó. Bỏ dòng chữ "Mã …" thừa dưới Đồng bộ / Riêng.
- Mini panel **Cửa** (cửa xref): thêm ô **Rộng** — Đồng bộ đổi cả kiểu, Riêng chỉ cửa đó.
- **Tag cửa** (tab Triển khai › Chú thích): quét chọn qua các cửa → mỗi cửa một ký hiệu tròn như mẫu công ty (mã · rộng x cao · cos bậu). Đổi cửa là chữ tự theo; chữ bạn gõ tay và chỗ bạn dời được giữ.
- Ký hiệu cửa mặc định 1/100: chữ mã cao 200, kích thước và cos bậu cao 150; dòng dài tự co cho vừa vòng tròn.
- **Bảng thống kê cửa** (tab Thống kê): quét chọn các cửa trên mặt bằng → bảng hình khổ A3 tỷ lệ 1/100, mỗi mã một cột (ký hiệu cửa, mặt đứng, mặt bằng, dim sơ bộ, số lượng), nét sàn + ký hiệu cos "SÀN HOÀN THIỆN". Cửa đã gán mẫu hiện đúng hình mẫu, chưa có mẫu thì vẽ khung + dim.
- Bảng thống kê cửa tự theo khi bạn sửa / gán mẫu cửa (hoặc bấm ⟳); nét, chữ bạn đã dời / sửa / xóa trong bảng được giữ.
- Sửa lỗi: ở file tổng, bấm vào phần hình cửa nằm ngoài tường (vd. cửa sổ bục có mẫu mặt bằng nhô ra) của cửa trong xref không hiện mini panel — nay bấm vào nét nào của cửa cũng ra.
- Bấm ký hiệu cửa → mini panel: gõ **tỷ lệ** tự do hoặc bấm nút sẵn 1/10 · 20 · 25 · 50 · 100 · 200, Đồng bộ ǀ Riêng, ẩn / hiện dòng kích thước, cos, Xóa; ▸ Nâng cao đổi mẫu ký hiệu.

## 0.3.9 — 2026-12-09
- **Dim không cần lưới** (tab Triển khai › Chú thích › **Dim**): quét chọn tường, cửa, cột hoặc nét CAD thường → ra dim đủ 4 phía (chi tiết → trục → tổng) trên cả bản vẽ trống. Sửa / dời tường, cửa là **dim tự theo**; dim bạn đã kéo tay được giữ, dim bạn đã xóa không vẽ lại.
- Bấm một dim → mini panel **Bộ dim**: bật / tắt từng phía, Đồng bộ ǀ Riêng, Cập nhật, Xóa (▸ Nâng cao: Gốc). Dời hoặc xoay cả mặt bằng kèm dim thì dim giữ nguyên; lật / phóng cả hình thì dim giữ nguyên và chuyển Riêng (bấm Cập nhật để vẽ lại).
- **Chuẩn hóa mặt bằng nằm trong block** (tab Vẽ › Chuẩn hóa › **Mở xref / block**): bấm block mặt bằng của đối tác → nét trong block hiện ra ngay tại chỗ như nét thường → bấm Tường / Cửa / Nét thấy / Cột như chuẩn hóa nét CAD → bấm **✓** ở đầu palette: block đóng lại, giữ nguyên tên, bên trong có tường / cửa của tool. Muốn bỏ: Ctrl+Z. Sửa tiếp: bấm block → **Mở**.
- Sửa: ở bước hút layer khi chuẩn hóa, gõ L không đặt lại được layer (AutoCAD hiểu là "đối tượng cuối") — nay gõ **X** (Xóa layer).
- Sửa: mở rồi lưu block tầng có thể làm hatch nổi lên che nét — nay giữ đúng thứ tự trên / dưới.
- **Chuẩn hóa nét CAD ngay trong bản vẽ** (tab Vẽ › Chuẩn hóa, không cần mở xref): mỗi bước Tường / Cửa / Nét thấy / Cột / Trục = bấm nét mẫu để **hút layer** → **quét chọn** vùng → chỉ đối tượng trong vùng quét và đúng layer thành cấu kiện tool. Khi chuẩn hóa file xref: Xong / Dọn ngoài vùng / Hủy là 3 icon ở đầu bảng.
- **Bước Cửa mới**: nhận cả cửa là block lẫn cửa vẽ bằng nét rời; tool tự chia nhóm cửa giống nhau, bấm một cửa là cả nhóm hiện viền nét đứt + nhãn "mã · kích thước"; mini panel **Nhóm cửa** đổi loại / cao / bậu / mã; bấm chỗ trống rồi quét để thêm / bớt cửa của nhóm (cửa cùng hình mặt bằng nhưng khác mã).
- **Template dự án** (tab Dự án, thay "Hồ sơ dự án"): bấm **Lưu** để giữ thiết lập của bản vẽ (layer, vật liệu, chữ / dim, ký hiệu, kiểu tường / cửa / cấu kiện, mẫu triển khai, khung tên, bảng cao độ) thành một template trên máy; ở bản vẽ khác bấm tên template → tick nhóm muốn lấy → **Nạp**. Nhóm không tick và kiểu riêng của bản vẽ giữ nguyên; hình đã vẽ chỉ đổi khi bấm ⟳.
- Nút **Gốc** nay cũng chọn được nhóm; dòng **"Trước lần nạp"** trả thiết lập về đúng lúc trước khi nạp. Icon Nhập / Xuất để mang template sang máy khác (file hồ sơ .tpaproj cũ vẫn nhập được).
- Sửa: đổi **Mẫu ký hiệu trục cos** xong thì lần sửa / kéo kế tiếp báo "Lỗi khi sửa trục cos" / "Lỗi khi đồng bộ trục cos".
- **Trục cos đồng bộ mọi nơi**: nét ±0.000 nay cùng layer trục với các tầng khác (bản vẽ cũ tự chuyển khi ⟳); ký hiệu cos trên mặt cắt / mặt đứng công trình dùng chung ký hiệu với trục cos và mặt cắt phòng.
- Một **mẫu ký hiệu cos** cho cả bản vẽ: đổi Tam giác / Tròn chia 4 ở trục cos hoặc ở ký hiệu cos của mặt cắt phòng → trục cos, mọi bộ triển khai, mặt cắt công trình cùng đổi (ký hiệu đang "Riêng" giữ nguyên).
- Sửa: **viền bao mặt bằng phòng** (và nét đứt bao phòng trên mặt bằng tổng) cắt ngang cột khi phòng giáp cột — nay viền bao trọn mọi cột giáp phòng, cách cột bằng "Cách tường", vẫn là nét thẳng sạch (tường xiên gặp cột góc ra một nét thẳng). Bộ đã triển khai tự sửa viền khi bấm ⟳; viền bạn đã kéo tay thì giữ nguyên.
- Chép (Ctrl+C / Ctrl+V) bộ triển khai phòng sang bản vẽ khác: mặt bằng xref trong khung giữ nguyên khung cắt (không bung XCLIP), hình và khung tên nằm đúng chỗ dán, không nhảy lung tung, khung tên có sẵn của bản vẽ đích đứng yên.
- File làm trước bản này: bấm ⟳ một lần trước khi chép; nếu quên, bộ vừa dán tự vẽ lại tại chỗ dán để có lại khung cắt.
- Chép cả phòng sang chỗ khác / bản vẽ khác: nét len, phào, trần của phòng đi theo phòng; bộ triển khai vẽ lại đúng phòng ở chỗ mới.

## 0.3.8 — 2026-12-07
- **Trục cos** dùng chung ký hiệu cos với triển khai (tam giác / tròn chia 4, tên nằm dưới vạch trong ký hiệu); trục mới có ký hiệu ở đầu trái. Mini panel: tick "Trái" / "Phải" = bật / tắt ký hiệu mọi trục cos cùng phía ("Riêng" trong ▸ Nâng cao cho từng trục), đổi mẫu, ẩn / hiện tên.
- Kéo grip đầu trục cos → các đầu thẳng hàng chạy theo (nét đứt gióng như trục mặt bằng); bỏ / tick lại **Khóa gióng** để kéo riêng / về hàng. Trục cos vẽ trước đây tự đổi sang ký hiệu mới khi ⟳.
- **Bóng trục theo phía**: bỏ tick "Trên" / "Dưới" ("Trái" / "Phải") ở mini panel trục = tắt bóng phía đó của mọi trục cùng hướng, cả trục thêm sau; muốn riêng một trục thì gạt "Riêng" trong ▸ Nâng cao.
- Tick lại **Khóa gióng** của một đầu trục đã kéo riêng → đầu đó tự về thẳng hàng các trục cùng phía rồi khóa.
- **Mặt cắt / mặt đứng / Mặt bằng theo mặt bằng đã quét**: quét vùng mặt bằng một lần (2 góc → tầng hoặc cos → điểm gốc), tool nhớ trong bản vẽ; các mặt bằng rời nhau trên Model vẫn khớp nhau. Mặt cắt bấm nhiều điểm = cắt gãy, Space xong; mặt bằng CAD thường (layer tường / cột đã chỉ) cũng ra mặt cắt.
- Nút **Mặt bằng**: chọn mặt bằng → tick kịch bản trên bảng nhỏ → bấm chỗ đặt. Trích đoạn không hỏi tỷ lệ / ký hiệu nữa (theo lần trước).
- **Triển khai phòng không còn bảng lớn**: bấm trong phòng là ra bộ, ký hiệu hướng nhìn tự chọn sẵn → mini panel có nút **Thiết lập bộ** (mẫu, cấu tạo, mặt cắt, khổ giấy…, đổi là áp ngay) và icon Thêm ô cửa; nhân bản / nhập / xuất mẫu ở danh sách Mẫu phòng trên tab.
- Tab Trục & Cos mới: **Vẽ lưới** chỉ cần khoảng trục + tên đầu rồi bấm điểm gốc; mỗi lưới vẽ ra độc lập (mini panel lưới có Đồng bộ | Riêng); bấm ★ Lưu để có thẻ lưới đặt lại bằng một chạm ở mọi bản vẽ.
- Sửa khoảng một trục chỉ dời trục đó (tích "Cả dãy" để các trục sau dời theo); chọn trục có dim tạm, Tab gõ số. **Trục cos** cho mặt cắt / mặt đứng: bấm 2 điểm, mỗi tầng một nét + ký hiệu cos, chọn nét sửa tên / cos ngay.
- Bỏ lệnh LT / XT (lên / xuống tầng) và khối "Mặt bằng các tầng"; bảng tầng nay tên "Bảng cao độ".
- Mini panel tường / cửa / phòng gọn hơn: ô hay dùng ở trên, ô ít dùng gom vào "▸ Nâng cao" (bấm mở, tool nhớ). Kiểu, loại cửa, lanh tô, cập nhật phòng, thay cửa chuyển từ tab vào đúng mini panel; tab Vẽ chỉ còn nút vẽ / tạo + hàng Sửa.
- Đang vẽ tường / đặt cửa / cột / dầm / sàn: bấm ⚙ trên mini panel mở bảng kiểu ngay, đóng bảng là vẽ tiếp.
- Thanh icon gọn còn 7 ô: Dự án · Trục & Cos · **Vẽ** (tường, cửa, cột, dầm, sàn, nội thất, trần, chuẩn hóa + hàng Sửa thu gọn) · **Triển khai** (mặt cắt, mặt đứng, trích đoạn, triển khai phòng, 3D, cos / dim / tag) · Thống kê · Xuất bản · Đối tác. Mỗi lệnh một nút icon, rê chuột thấy tên + gõ tắt.
- Bỏ ô "tầng đang vẽ" ở đầu palette / thanh trạng thái và khối Quy trình ở tab Dự án. Nút mở thư mục thư viện đồ nội thất nay nằm cạnh ô Đồ trên mini panel đồ.
- Vẽ tự do trên bản vẽ trống: mặt cắt, mặt đứng, ghi cos không cần tạo tầng trước; cột / dầm "theo lưới" khi chưa có lưới thì đặt tự do; đặt phòng được trên nét CAD thường (không cần tường của tool); chuẩn hóa xref không cần tầng.
- Sửa trục lưới bằng lệnh AutoCAD (xoay, lật, dời…) mà tool không hiểu được thì tool GIỮ đúng hình bạn sửa, không kéo trục về chỗ cũ nữa.
- **Quét lưới** quét cả lưới đang có + nét CAD mới → nét mới nhập luôn vào lưới đó: tên trục đánh tiếp (E → F, G…), trục ngang tự kéo dài ôm tới. Nét xiên cũng vậy: trục xiên kéo dài cắt qua lưới, bóng thẳng hàng bóng các trục khác, tên đánh tiếp. Chỉ quét nét mới → lưới riêng như trước.
- Sửa: lưới vẽ bằng **Vẽ lưới** / lưới đã lưu / quét lưới — bấm trục hoặc bóng trục nay ra mini panel (trước đây không ra, lưới bị nhận nhầm là lưới chung).
- Triển khai phòng: bộ mới mặc định không vẽ mặt bằng lát sàn — muốn có thì bấm ký hiệu hướng nhìn → Thiết lập bộ → Mặt bằng thêm.
- Sửa: tool tìm file xref đúng chỗ AutoCAD đang nạp (trước đây sau khi AutoCAD lưu tự động, tool đi tìm xref trong thư mục Temp và báo "Không thấy file xref").
- Triển khai phòng: hàng dim trong cùng tự dim mọi mép tường gấp khúc (phòng chữ L), cửa ở mọi cạnh và nét thấy trên mặt cắt; mỗi thứ dim ở phía gần nó hơn (cao cửa bên trái hay phải theo chỗ cửa).
- Sửa: phòng giáp tường xref xiên / bậc có biên đúng mặt tường thật — mặt cắt không còn khe hở giữa sàn, trần và tường bị cắt (bấm Nội thất → Cập nhật phòng rồi ⟳ triển khai).
- Sửa: mặt cắt phòng không còn mất cột nhô ra khỏi tường (tường xiên / tường bậc) — chỉ phần cột nằm hẳn sau tường mới bị che.
- Mặt cắt phòng: tường / cột bị cắt che hẳn cửa, nét thấy, lớp sàn, tấm trần, ty treo phía sau (không còn vẽ xuyên). Panel viền mặt cắt có nút "Nét khuất" để hiện phần bị che bằng nét đứt.
- Sửa: đường bao phòng có cột nhô vào phòng không còn "ngón" thọc vào cột; tường cũ trong xref được cắt đúng ở mặt cột (bấm ⟳ Tường trong xref để vẽ lại).
- Triển khai phòng: đường bao có tường xiên là nét thẳng song song với tường (không còn gãy khúc), dim theo phương chính của phòng (không còn xiên theo một tường lệch).
- Mặt cắt phòng: cột / tường nằm sau tường không còn hiện nét thấy; nét thấy dừng ở trần (thạch cao che), không đâm xuyên tới sàn trên.
- Sửa: triển khai phòng hình chữ L / nhiều góc trên xref không còn báo "Chưa chèn được xref … (InvalidInput)" — mặt bằng phòng hiện đủ nét xref.

- Bộ dữ liệu chung của dự án: file tổng và các xref mang cùng tầng, lưới trục, ⚙ Tiêu chuẩn, kiểu… Sửa ở file nào rồi lưu → file kia hiện icon Đồng bộ sáng (rê chuột xem thay đổi), bấm mới ghi thông tin — tool không vẽ lại gì, muốn vẽ lại thì bấm ⟳. File vẫn mở bình thường khi không có tool.
- Sửa: file tổng có xref đã chuẩn hóa — Triển khai phòng nhận mặt bằng xref ngay (kể cả file tổng mới, tầng đã đổi), không còn tự dựng tường riêng đè lên xref.
- Triển khai phòng trên XREF: mặt bằng trích đoạn là chính xref cắt theo đường bao (không bọc block) — REFEDIT, XOPEN, XCLIP như xref thường.
- COPY / dán cụm hình triển khai (hình + dim + viền): bản chép làm việc độc lập — cập nhật theo mô hình, bấm viền ra mini panel riêng, tắt / mở không kéo theo hình gốc (trước đây chép cả tên hình làm mất nét hình gốc).
- Triển khai phòng trên XREF đã chuẩn hóa: bấm cửa trên mặt cắt / mặt bằng là ra mini panel cửa (cao, bậu, loại, lanh tô, 3 mẫu, thư viện, Đồng bộ | Riêng) — hình đổi ngay, Ctrl+Z được. Nút Cập nhật xref mở đúng file đang nạp, không tìm nhầm đường dẫn Temp.
- Bấm tường / cột trên hình triển khai của xref (hoặc nút Sửa trong xref): mở tab xref, chọn sẵn đúng cấu kiện; bấm Xong thì hình triển khai tự đổi theo. Mặt bằng trần / lát sàn trên xref không còn đồ, chữ, dim của đối tác.
- Sửa lỗi AutoCAD thoát đột ngột khi đóng bản vẽ lúc đang chọn tường / cửa.

## 0.3.7 — 2026-12-02

- Sửa tường tự do bằng lệnh AutoCAD: kéo góc, cạnh, thêm đỉnh, MOVE / ROTATE / MIRROR / COPY / xóa — tool nhận lại, không trả về như cũ. Kéo song song (200 → 300) → tự có kiểu T300; hình xô lệch → tường tự do (giữ cửa, lớp vữa).
- Lớp vữa tường vẽ thành một nét liền. Cột / cửa bạn sửa thành block động không còn bị ⟳ biến thành block thường; SCALE, kéo block động cột → tool nhận kích thước mới, tự tạo kiểu.
- Cửa kéo ra khỏi tường, bản chép tên bản vẽ / mặt cắt / trích đoạn, khung bạn xoay: giữ nguyên như bạn làm, không bị xóa hay trả về.
- Triển khai phòng trên file tổng có XREF đã chuẩn hóa: bấm vào phòng trong xref → dò được phòng, mặt bằng phòng là xref cắt theo đường bao (xref đổi thì hình đổi), mặt cắt có tường / cửa / cột của xref. Dò phòng tự khép khe nhỏ chỗ tường dừng ở mặt cột.
- Chuẩn hóa xref: mặt bằng có tường xiên — cửa sổ trên tường xiên vẽ gãy / côn nhẹ chuẩn hóa được, tường xiên không còn bị cắt ngang ở chỗ vách chạm vào; góc tường đổi bề dày (200 → 100) không còn hở; cửa có khuôn sát mặt kia của tường không còn lệch ra ngoài tường.
- Chuẩn hóa xref: nút Phạm vi — khoanh mặt bằng cần chuẩn hóa, xóa mọi thứ nằm ngoài (layer rác ở xa không làm lỗi tường). Sửa: hatch che nét không còn thành tường lồi, hốc trống cạnh cột giữ trống, vách mỏng hợp khối với tường bên cạnh, dời cửa thì ô cửa đi theo, cửa sổ đổi được Phía mở / Giữa / Phía kia.
- Chuẩn hóa xref: thêm nút Cột (bấm nét cột mẫu, kể cả nét nằm trong block → cột tool đúng tiết diện, tường tự dừng ở mặt cột) và Trục (bấm nét trục + bóng trục mẫu → lưới trục tool đúng tên trục của đối tác; bấm Xong thì thành lưới chung dự án).
- Chuẩn hóa xref: nét, tường, cửa, nét thấy tự về số chẵn mm (dim tạm 2600 thay 2599,9, cửa 382 thay 382,2); sửa tường chỗ gãy khúc bị hỏng sau bước Cửa; cửa sổ giữ nét mặt tường qua ô cửa (thành nét thấy).
- Nét tim tường luôn ẩn kể cả khi bật layer; bấm vào tường nào mới thấy tim nét đứt cam của tường đó.
## 0.3.6 — 2026-12-01

- Chuẩn hóa xref: nét đối tác hở / lệch / xiên vài mm được tự nắn lại trước khi dựng tường (hết mẩu tường mỏng, tường dày đúng số tròn, chỗ tường gãy khúc liền kín); thêm nút Nét thấy: bấm nét mẫu (P pick thêm) → bệ cửa sổ, lan can… thành polyline nét thấy chuẩn, bấm vào đổi được nét thấy / khuất / mảnh.
- Tường: dim tạm đo tới mặt lớp vữa; "Vữa đầu" khi vẽ nhớ lần trước; nút bảng kiểu trên mini panel mở đúng kiểu đang chọn (cả cửa); tường vẽ ra nằm dưới cùng; sửa một tường không vẽ lại các vùng tường khác.
- Chuẩn hóa xref: tường vát / hình lạ thành tường đúng hình nét gốc (tính khối lượng, mặt cắt đúng); dọn sạch hatch và nét tường cũ; sửa góc tường ngắn bị mất, tường biên bị cụt, tường đôi chồng nhau; đặt được cửa sổ nằm giữa hai tường khác bề dày, xóa nét khung cửa rời.
- Nét tim tường không còn hiện trên bản vẽ (layer A_Wall_Center tắt sẵn): bấm vào tường mới thấy tim nét đứt cam; bấm tường rồi Delete là xóa đúng tường đó.
- Chuẩn hóa xref › Cửa: bấm block cửa mẫu (hỏi một lần cửa đi / cửa sổ, cao, bậu) → tool đặt cửa tool đúng chỗ, khoét tường, hình cửa giữ đúng hình block; mã cửa (D3, S2…) dùng chung mọi tầng, cùng mẫu cùng cỡ = cùng mã.
- Chuẩn hóa mặt bằng XREF (tab Triển khai › Mặt bằng xref): bấm xref → tool mở file xref thành tab (tự sao lưu bản gốc), bấm nét + hatch tường mẫu → tool vẽ lại tường chuẩn đúng bề dày, xóa nét cũ → Xong là lưu và tải lại xref.
## 0.3.5 — 2026-11-30

- Mẫu cửa là block động (gõ D lúc quét mẫu): tool dùng chính block đó và đổi tham số Rộng / Cao theo từng cửa; mặc định vẫn quét nét như trước. Sửa block cửa bằng BEDIT rồi đóng → mọi cửa cùng mã đổi theo.
- Vẽ trần: tab Triển khai có nút Giật cấp / Khe rèm / Khe LED chọn sẵn layer để vẽ bằng lệnh CAD bất kỳ (REC, PLINE, CIRCLE…); nút ✓ Cập nhật sáng khi có thay đổi.
- Cập nhật mặt cắt nhanh hơn nhiều (giữ nguyên dim không đổi); sửa nét trần không còn tự vẽ lại. Ô rộng khe rèm đổi được khung vẽ tay.
- Sửa lag nặng: ✓ Cập nhật trần từ khoảng 14 giây còn dưới 1 giây; vẽ lại chỉ đụng chỗ thay đổi; vẽ / dời nhiều nét không còn bị tool làm khựng.
- Mặt cắt: hết nét chạy ngang trong trần; dim phía trên theo mép trần; cửa nhìn thấy chỉ còn khung ô, mã cửa mặc định tắt; layer khe rèm / khe LED cùng màu giật cấp.
- Vật liệu mới Kính / gương (hatch AR-RROOF xoay 45°). Mini panel cửa: tiêu đề là mã cửa (chữ cam), nút xoay / lật từng mặt mẫu, lưu mẫu vào thư viện và chọn lại cho cửa khác; mẫu mặt bằng cửa sổ không còn bị phóng to / lệch; chữ nhắc hiện ngay cạnh con trỏ khi chọn mẫu.
- Bỏ nét đứt cam khi chọn đối tượng (đỡ lag). Mẫu cửa: khung giữa / đố giữ đúng bề dày khi giãn, hatch giữ đúng mẫu + góc như bạn vẽ, cửa cùng mẫu khác bề rộng tách mã (D1, D2…), bấm cửa trên mặt bằng phòng mở mini panel cửa.
- Mẫu mặt bằng của cửa: mặt bằng phòng triển khai vẽ cửa theo mẫu (nền đối tác — file gốc đối tác không đổi); cửa do tool vẽ cũng có 3 ô mẫu trên mini panel cửa, ký hiệu mặt bằng theo mẫu.
- Cửa nền đối tác: mini panel cửa có 3 ô mẫu (mặt bằng / mặt đứng / mặt cắt) — bấm ô rồi quét nét mẫu trên bản vẽ, tool giãn đúng cỡ và vẽ thành block `<Mã>_CUA_<mã>_MD / MC` trên mặt cắt. Gõ `TPA_DOOR_SAMPLE` cũng được.
- Khe LED mới: vẽ phần hở từ mép gờ tới tường (chữ nhật, hoặc chỉ một nét mép gờ); mặt cắt ra máng hắt có gờ và dây LED. Khe LED vẽ theo kiểu cũ cần vẽ lại.

- Triển khai phòng trên file CAD của đối tác (chưa có dữ liệu TP-Arch): chỉ layer tường / cột / cửa một lần, bấm vào phòng là tool tự dò; mặt bằng phòng lấy nét của đối tác theo layer chuẩn của bạn, có dim, tag, khung tên.
- Chữ của tool (tên hình, khung tên, ghi chú) hiện đúng tiếng Việt cả trên file đang dùng font VNI / .Vn; đường bao phòng có gờ cột không còn làm mất mặt bằng phòng.
- Triển khai phòng trên file đối tác: cửa đi / cửa sổ tự nhận theo block cửa của đối tác (mỗi mẫu hỏi một lần: loại, cao, bậu) — mặt cắt có cửa, mặt bằng có mã cửa.
- Sửa: khung bản vẽ của bộ triển khai đôi khi lệch khỏi hình (hình to hơn khổ khung đã đặt).
- File đối tác: bấm một cửa trên mặt cắt → bảng nhỏ đổi loại / cao / bậu cho cả mẫu (Đồng bộ) hoặc riêng cửa đó (Riêng); ô cửa không có block thì gõ T lúc triển khai phòng, bấm 2 mép là thêm được.
- File đối tác: phòng vẫn dò được khi cửa sổ / cửa đi nằm ở layer chưa chỉ hoặc ô cửa không có block — tool tự khép chỗ hở của tường và tự nhận block cửa nằm trong chỗ hở.
- Sửa: bấm chuột vào mục trong menu cạnh con trỏ (vd. "Cửa sổ" khi hỏi mẫu cửa) không chọn được — mọi lựa chọn của tool nay hiện dạng "S Cửa sổ", bấm hay gõ chữ đều được.
- Bấm chọn đối tượng để sửa bằng mini panel → đối tượng sáng nổi nét cam (cửa trong mặt cắt chỉ sáng đúng ô cửa đó).
- Mặt cắt: nét cửa là polyline kín liền mạch, bỏ nét bậu cửa sổ, bỏ nét thấy bị tường che; tường cắt của file đối tác có hatch.
- Mặt cắt: mọi khối cắt (tường, sàn, dầm, lớp sàn / trần) là polyline kín, không còn nét trùng; nền đối tác hết cửa vẽ hai lần, tường theo kiểu tường đã chọn.
- Cos dưới tên phòng căn giữa theo chữ; nét sáng khi sửa bằng mini panel mảnh hơn; nét đứt bao phòng mặc định theo layer của bảng Tiêu chuẩn.
- Nét sáng khi sửa bằng mini panel thành nét đứt mảnh theo khung, nhẹ, không giật; Esc trong bản vẽ đóng mini panel.
- Mặt cắt chỉ lấy phần phòng trên đường cắt (hết phần thừa sang phòng bên); cột của file đối tác có hatch bê tông.
- File đối tác: cửa sổ đúng layer cửa, hatch cột nằm trong block nền, hết nét cột thừa trên mặt cắt; bấm sàn / trần không còn sáng cả loạt nét.
- Mặt cắt phòng: bấm trần / sàn / lớp sàn / tường nền là hiện bảng nhỏ riêng để sửa ngay (cao trần, không trần, ẩn ty treo, dày sàn, lớp sàn, kiểu tường).
- Cửa sổ có đà lanh tô dưới bậu; bảng nhỏ của cửa có nút bật / tắt Đà trên, Đà dưới. Nền đối tác tách 2 block: tường + cửa và đồ đạc.
- Sửa: đổi số trên bảng nhỏ Sàn / Trần / Lớp sàn nay lưu thật. Đổi gạch lát thì vữa lót tự bù (sàn kết cấu đứng yên); bấm len chân tường để sửa / ẩn len, phào.
- Bỏ trần thì nét tường thấy lên tới đáy sàn; bấm viền mặt cắt để bật lại trần, ty treo, len, phào đã ẩn.
- Len chân tường / phào tùy chỉnh: bật "Nét len" ở viền mặt bằng phòng, cắt / xóa / vẽ thêm bằng lệnh CAD (vd. chỗ tủ áp tường) — mặt cắt tự khớp theo.
- Trần nâng cao: panel Trần có Giật cấp (nhiều cấp, hắt LED), Khe rèm, Khe LED — sửa hình bằng lệnh CAD trên mặt bằng, mặt cắt tự khớp; mặt bằng trần ghi cao trần từng vùng.
- Sửa: đổi rộng / sâu khe rèm trên bảng nhỏ không còn làm mất khe. Mặt cắt trần: khung xương chạy theo cả hốc / tấm đứng, có dây LED trong máng hắt, hết nét trùng dưới gờ hắt; bảng nhỏ Trần làm nổi chức năng đang dùng.
- Bấm nét giật cấp / khe LED / khe rèm trên mặt bằng: dim ảo tới tường và nét trần khác, nhấn Tab gõ số như sửa tường; bấm chọn rồi Esc không còn vẽ lại (hết lag), có sửa thì mặt cắt cập nhật một lần khi bỏ chọn.
- Nét đứt bao phòng bao trọn tường ngoài và cột, thẳng, không còn gấp khúc nhỏ; lúc chọn phòng vùng phòng hiện nét đứt sáng, lúc chỉ layer nét được bấm sáng lên.
- Khung tên: đổi khổ / tỷ lệ một khung của bộ triển khai → cả hàng khung tự xếp lại thẳng đáy, cách đều; quét chọn nhiều khung → bảng nhỏ có nút Sắp xếp và ô Khoảng cách.
- Triển khai phòng: nét đứt bao phòng cách đều mặt ngoài từng bức tường; mặt cắt cắt đúng qua ký hiệu hướng nhìn ngay lần triển khai đầu; mặt cắt có nét thấy của tường đứng trong tầm nhìn.
- Mỗi trục lưới giờ là MỘT Polyline (không còn block): kéo grip đầu / thân như cũ; sửa nét bằng lệnh AutoCAD (STRETCH, kéo đỉnh) là lưới đổi theo; bẻ gãy / kéo lệch thì nét giữ đúng hình bạn vẽ.
- Đổi Mã dự án → block nhóm (vd. KIMTON-MBT1-TRUC) cũng đổi tên theo.
- Mọi block tool vẽ (kể cả block thư viện) mang Mã dự án thay "TPA" (vd. KIMTON_TRUC_3_…); bản vẽ cũ / đổi Mã dự án → bấm ⟳ là tự đổi tên hết, block riêng của bạn giữ nguyên.
- Nét trục lưới nay là Polyline (trục cong / lưới tròn là Polyline có cung); mọi block trục đặt tại giao trục 1 × A như block lưới.

## 0.3.4 — 2026-11-26

- Sửa lỗi "Lỗi khi triển khai phòng / cập nhật phòng" khi phòng chưa có cos dưới tag; cos mặt bằng dưới tag nay hiện đúng.
- Dời ký hiệu hướng nhìn (trên mặt bằng gốc hoặc mặt bằng triển khai) → mặt cắt cắt lại đúng chỗ mới, hai ký hiệu cùng về chỗ đó.
- Bấm khung bản vẽ → bảng Khổ / Hướng / Tỷ lệ; bấm viền hình triển khai → bảng riêng "Viền hình": Tỷ lệ hình + ẩn / hiện tag phòng, cos.
- Bấm tường / cột / dầm / sàn trên mặt bằng hoặc mặt cắt triển khai → mini panel của cấu kiện đó, sửa xong mọi hình vẽ lại.
- Bấm viền mặt cắt triển khai → bảng "Viền hình" riêng: ẩn / hiện cos, ghi chú của riêng mặt cắt đó.
- Mặt cắt qua lỗ thủng nay có dim bậu, cao lỗ và nét má lỗ; bảng cửa có ô Cao độ đỉnh cửa tự tính (bậu + cao).
- Lưới trục dời tự do (MOVE cả lưới hoặc block Hệ trục) không còn bị mất; điểm đặt hệ trục là nút 1-A.
- Kéo đầu trục như Revit: các đầu thẳng hàng chạy theo, có nét đứt gióng; mini panel trục có ô "Khóa gióng" để kéo riêng một đầu.

## 0.3.3 — 2026-11-23

- Sửa lỗi lưới trục / bóng trục bị tạo chồng nhiều lớp đúng một chỗ: tool không sinh thêm lưới khi gặp block trục thừa nằm đè; bấm ⟳ là lưới đang chồng tự gộp còn một (khung mặt bằng, dim, tag giữ nguyên).
- Mỗi tầng một tỷ lệ: bấm chọn khung bản vẽ bao mặt bằng tầng → đổi Tỷ lệ ở bảng nhỏ → tên bản vẽ, bóng trục, cos, dim và tag tự động của tầng đó vẽ lại theo tỷ lệ mới, khung đổi cỡ quanh mặt bằng; hình không vừa khổ thì bảng nhắc khổ / tỷ lệ cần đổi.
- Hatch tường / cột, nét đứt dầm, chữ sàn, tag phòng và dim tạm cũng theo tỷ lệ của tầng chứa chúng — đổi tỷ lệ tầng là vẽ lại ngay, Ctrl+Z một lần về như cũ.
- Bản vẽ kịch bản có tỷ lệ riêng: bấm chọn khung của bản vẽ kịch bản → đổi Tỷ lệ ở bảng nhỏ → chữ, dim, bóng trục, tag, hatch trong bản vẽ đó phóng / thu theo, mặt bằng tầng gốc giữ nguyên.
- Mặt cắt / mặt đứng công trình có tỷ lệ riêng thật: đổi Tỷ lệ ở bảng nhỏ khung (hoặc sửa TL dưới tên) → chữ cos, tên tầng, dim, bóng trục vẽ lại theo tỷ lệ đó. Mặt cắt đã ghi TL riêng từ trước sẽ đổi cỡ chữ theo TL đó ở lần ⟳ tới.
- Mặt bằng phòng triển khai: viền nét đứt giống hệt nét đứt trên mặt bằng gốc, nằm sát tường; dim ở ngoài viền rồi tới bóng trục; phòng có 2 trục chỉ còn 2 hàng dim.
- Bấm viền mặt bằng phòng là mở bảng nhỏ đổi khổ / tỷ lệ.
- Dim mặt bằng phòng: đường gióng kéo tới viền / hàng trước như dim tự động.
- Dời khung bản vẽ, chữ trong khung tên, dim, viền… tự do: tool giữ chỗ bạn dời, không kéo về. Dời cả mặt bằng thì khung bản vẽ đứng yên.
- Bố cục tự do: dời mặt bằng thì các mặt cắt đứng yên; dời nguyên một hình thì hình ở luôn chỗ mới và vẫn cập nhật theo mô hình.
- Bóng trục sát hàng dim ngoài cùng (½ khoảng dim).
- Đổi khổ / tỷ lệ một khung bản vẽ: các khung và hình khác không bị vẽ lại lệch.
- Tường có lớp vữa: dim tới mặt vữa, không tới lõi tường.
- Ký hiệu hướng nhìn và tag phòng trên mặt bằng phòng giống hệt mặt bằng gốc.
- Ký hiệu hướng nhìn trên mặt bằng phòng có cùng mini panel, Tab, sửa chữ như trên mặt bằng gốc; sửa ở đâu cũng đồng bộ, chọn "Riêng" để dùng mẫu riêng.
- Mặt cắt phòng theo quy chuẩn chung: viền bao hình, dim và bóng trục bên ngoài, hàng dim chi tiết → trục, bóng trục giống mặt bằng, ghi chú lớp thẳng hàng, không đè cửa.
- Mặt cắt: layer theo bảng Tiêu chuẩn, viền giống mặt bằng phòng, có trục cao độ, cửa + lanh tô trên tường cắt, trần thạch cao có khung xương + ty treo; bỏ hatch lớp vữa / hoàn thiện.
- Mặt cắt: sửa lỗi mất hết hatch vật liệu; chỗ tường bị cắt qua cửa có khung + kính (cửa sổ) hoặc khuôn + cánh (cửa đi); dim đứng có bậu và đầu cửa sổ; dầm nhìn thấy phía sau vẽ bằng nét thấy.
- Mặt cắt: sàn dừng bằng mặt dầm / trục, vữa tường chạy liền lên mặt dầm và mép sàn, ô cửa có vữa bọc trên / dưới; lanh tô mặc định cao 100.
- Mặt cắt: ghi chú vật liệu hoàn thiện (trần, tường, sàn) bằng leader + chữ như ký hiệu trích đoạn, chữ ra ngoài viền hai bên, thẳng cột. Dời chữ tự do — đầu chấm vẫn bám cấu kiện khi mô hình đổi.
- Mặt bằng phòng và mặt cắt có dim đủ 4 phía; dim cửa khi tường có vữa đúng số của cửa (900, không còn 915); bê tông nằm trên gạch, gạch nằm trên vữa.
- Mặt cắt: tường không có dầm bên trên vẽ lên tới đáy sàn; ghi chú tường thấy luôn có; leader ghi chú như ký hiệu trích đoạn (chữ trên vai, sàn / trần gãy vuông góc); bỏ lanh tô nét đứt ở tường thấy.
- Bấm một ghi chú vật liệu trên mặt cắt → bảng nhỏ: sửa chữ (ghi luôn vào ô hoàn thiện của phòng, hoặc Riêng cho ghi chú đó), chọn / lưu mẫu ghi chú của bạn, đổi đầu leader (chấm, mũi tên, gạch) và dáng (thẳng, vuông góc).
- Mặt cắt: bỏ cos trần và dim dầm; có nét thấy má cửa ở chỗ tường cắt qua cửa sổ; kéo chữ ghi chú thì leader tự nối lại; kéo chữ sang phía bên kia thì chữ tự canh lại theo cột phía đó.
- Ký hiệu cao độ trên mặt cắt phòng: mẫu tam giác / tròn chia 4 có tên tầng dưới vạch; bấm vào ký hiệu → bảng nhỏ đổi mẫu, gõ số cos / tên, ẩn tên, đặt cos bên trái hoặc phải, Đồng bộ mọi mặt cắt hoặc Riêng. Kích thước ký hiệu cos đúng theo mẫu chuẩn của bạn (tam giác nhỏ lại; chữ cos 2,5 mm, tên 2,0 mm giấy, hệ số rộng 0,8; vùng tô xám), tự theo tỷ lệ bản vẽ. Sửa ô tô của ký hiệu cos tròn bị tràn ra ngoài vòng.
- Tag phòng mới: tên phòng một dòng chữ đậm, dưới là diện tích; bấm tag → nút mắt ẩn / hiện tên hoặc diện tích (mọi bản vẽ cùng đổi).
- Ký hiệu cos mặt bằng (tròn chia 4) nằm căn giữa dưới tag phòng, trên mặt bằng gốc lẫn bản vẽ triển khai; dời tag thì cos đi theo, ẩn / hiện bằng nút mắt Cos.
- Bấm viền mặt bằng phòng → bảng khung có nút ẩn / hiện tag phòng và cos riêng hình đó. Dời ký hiệu hướng nhìn trên mặt bằng gốc → mặt cắt A–D cắt lại qua tâm ký hiệu.
- Mặt bằng phòng có "Tỷ lệ hình" riêng (phóng như trích đoạn, số dim vẫn thật). Bấm lanh tô trên mặt cắt → bảng nhỏ sửa cao / gối; bấm cửa trên hình triển khai → nút "Sửa" mở bảng cửa.
- Tầng chưa có dầm: triển khai phòng tự thêm dầm 200×400 theo trục lưới qua phòng (sửa / xóa được như dầm thường).
- Khung tên theo quy chuẩn ký hiệu: block khung vẽ cỡ giấy (TPA_KHUNG_A3N), Scale X = tỷ lệ bản vẽ (1:25 → 25); sửa Scale X trong Properties là đổi tỷ lệ khung. Khung cũ tự chuyển khi bấm ⟳.
- Bảng nhỏ khung bản vẽ: đổi khổ / tỷ lệ tự do — hình không vừa khổ chỉ cảnh báo, tool không tự đổi sang khổ khác; khung tên / mặt cắt / trích đoạn có chữ sửa tay chưa đồng bộ cũng đổi được (tool nhận chữ sửa trước rồi đổi).
- Trích đoạn: hình phóng theo tỷ lệ khung ÷ tỷ lệ trích đoạn; chữ, tag, bóng trục giữ cỡ như khung; dim là dim AutoCAD thật cùng kiểu dim với khung, DIMLFAC tự đặt nên số đúng kích thước thật. Đổi tỷ lệ ở bảng nhỏ khung → trích đoạn trong khung tính lại độ phóng.
- Mặt bằng tầng đóng thành block có tên theo quy trình triển khai (vd. KIMTON-MBT1-TUONG / -TRUC / -VATDUNG, gốc tại giao trục 1-A): Ribbon › Đóng block tầng / Trả block tầng; ô Mã dự án ở tab Dự án, mẫu tên ở ⚙ Tiêu chuẩn › Đặt tên. Dim tự động, mặt cắt, triển khai, thống kê vẫn đọc đúng sau khi đóng.
- Bộ triển khai phòng tự chọn tỷ lệ: khổ chuẩn A3 (đổi ở Mẫu), cả bộ một tỷ lệ chi tiết nhất mà mọi hình đều vừa; không vừa ở 1:100 thì lên khổ lớn hơn.
- Bấm chọn một khung bản vẽ → bảng nhỏ đổi Khổ / Hướng / Tỷ lệ riêng bản vẽ đó (ô Tự để về tự chọn); hình của bộ triển khai vẽ lại theo tỷ lệ mới, các khung tự xếp lại.
- Mặt cắt A–D của bộ triển khai phòng nay là block có tên (vd. KIMTON-MCA-P1-TUONG): sửa block (REFEDIT / BEDIT) mà lệch mặt bằng → thông báo "không khớp" có nút Cho khớp — chọn sửa mặt bằng theo mặt cắt (cao trần, lớp sàn / trần, cửa) hoặc dựng lại mặt cắt theo mặt bằng.
- Sửa lỗi: đang REFEDIT / BEDIT mà tool tự vẽ lại bộ triển khai làm nét chú thích lọt vào block đang sửa — nay tool đợi đóng REFEDIT rồi mới vẽ lại.
- Mặt bằng trong bộ triển khai phòng nay là bản chèn của chính block tầng (Tường / Hệ trục / Vật dụng), cắt theo đường bao ôm phòng — sửa block tầng là mặt bằng triển khai đổi theo; dim và bóng trục xếp cách đều 7 mm giấy ngoài đường bao. Bộ cũ tự chuyển khi bấm ⟳.
- Sửa mặt bằng đã đóng block bằng tool: bấm block tầng → Sửa (hoặc cứ bấm Vẽ tường / Đặt cửa / cột / đồ — tool tự mở), sửa như thường, xong bấm nút Lưu ở đầu palette. Triển khai phòng lần đầu trên một tầng tự đóng block tầng đó.
- Dim của tool (dim tự động mặt bằng, dim triển khai phòng) dùng kiểu dim mẫu M-Dim_1.<tỷ lệ> theo kiểu M-Dim_1.100 của bạn: chữ Arial vàng 2,5 mm, gạch ArchTick, đường xám. Bản vẽ đã có kiểu cùng tên thì tool dùng nguyên; bản vẽ cũ đổi sau khi bấm ⟳.

## 0.3.2 — 2026-11-23

## 0.3.1 — 2026-11-11

- Bấm một kiểu tường / kiểu cửa trong danh sách ở tab Tường / Cửa là vẽ tường / đặt cửa luôn theo kiểu đó (không cần bấm thêm nút Vẽ tường / Đặt cửa); nhấp đúp vẫn mở bảng sửa kiểu.
- Sửa lỗi: bấm Vẽ tường / Đặt cửa (và mọi nút trên bảng công cụ) xong chuột bị khựng, phải bấm vào bản vẽ một lần mới vẽ được — giờ vẽ được ngay.

- Sửa lỗi: đổi gì trên bảng mini tường (kiểu, lật, cao…) thì bảng tắt, phải chọn lại tường — gặp ở bản vẽ có phòng / bộ triển khai phòng. Giờ bảng giữ nguyên.

- Lớp trát giờ là vùng kín (polyline kín, không hatch) gộp theo loại trát như lõi tường — người không có tool kéo grip mặt trát là trát dày / mỏng theo (tìm kiểu có lớp trát đó, không thì thông số riêng). Bản vẽ cũ đổi khi vẽ lại tường.

## 0.3.0 — 2026-11-11

- Sửa nét tim tường bằng AutoCAD thường (kéo đỉnh trong Properties, PEDIT thêm / bớt đỉnh — cả file đối tác gửi lại): tường chạy theo nét tim mới, cửa đứng yên đúng chỗ. Sửa làm cửa rơi khỏi tường thì nét tim tự trả về như cũ và báo. Thông số tường (kiểu, dày, cao) chỉ sửa bằng tool — sửa thuộc tính trên block tường cũ không còn được áp.

- File đối tác gửi lại: tab Đối tác → Quét đọc được cả tường đối tác sửa bằng AutoCAD thường (kéo mặt tường, MOVE / chép / xóa nét tim, kéo vùng tường) — mỗi tường một dòng "Dày 80 → 130", "dời 300 mm"…; vùng sửa lạ có dòng "chưa hiểu" (Áp hết = vẽ lại theo tường của bạn). Tường bạn cũng đã sửa sau khi gửi → báo xung đột, không tự áp.
- Sửa tường bằng lệnh AutoCAD thường ngay trên vùng tường (polyline + hatch): kéo grip / STRETCH một mặt tường → tường dày / mỏng theo (tìm kiểu tường có bề dày đó); kéo hai mặt hoặc MOVE / ROTATE cả vùng → tường dời / xoay; kéo đầu tường → tường dài / ngắn. Sửa lạ tool chưa hiểu thì giữ nguyên hình bạn vẽ và báo; xóa / chép vùng thì tường không mất, vùng tự vẽ lại.
- Ctrl+Z một lần là đủ: xóa / dời tường, cửa, cột… bằng lệnh AutoCAD rồi Ctrl+Z → đối tượng và phần tool tự vẽ lại cùng trở về (trước đây phải bấm hai lần).
- Tường vẽ ra là **polyline kín + hatch liên kết** (không còn block): các tường nối nhau cùng vật liệu gộp thành một vùng sạch, mỗi tường có nét tim riêng. Người không có tool kéo grip / MOVE / COPY / ERASE như nét vẽ tay. Bản vẽ cũ tự chuyển khi vẽ lại tường (⚙ → Vẽ lại tường hoặc sửa một tường).
- Ký hiệu trục mới theo mẫu công ty: vòng đậm Ø700 + vòng mảnh Ø800 + 4 vạch, chữ Arial to (ở 1:100), tự theo tỷ lệ bản vẽ. Mỗi bóng trục là một block riêng (Scale = tỷ lệ) — bấm đúp bóng để đổi tên trục. Bản vẽ cũ đổi khi mở bảng Lưới trục và bấm Lưu.
- Ký hiệu hướng nhìn to hơn: vòng tròn Ø700 (ở 1:100).
- Ký hiệu trích đoạn theo mẫu công ty: vòng Ø800 / Ø900, số chi tiết cao 200, số bản vẽ 150 (ở 1:100), tự theo tỷ lệ bản vẽ; tên "CHI TIẾT …" trên vai leader (sửa ở bảng nhỏ); leader là Leader của AutoCAD, chấm tròn nằm đúng trên nét đứt bo góc. Bản vẽ cũ tự đổi sau ⟳.
- Đến bản vẽ từ ký hiệu trích đoạn: bấm ký hiệu rồi nhấn Tab (hoặc nút trên bảng nhỏ) — màn hình zoom vừa khung bản vẽ ghi trên ký hiệu; nhấn Tab lần nữa là về lại ký hiệu và nét đứt bao phòng.
- Ký hiệu hướng nhìn cũng vậy: bấm ký hiệu, rê chuột vào ô A / B / C / D rồi nhấn Tab — zoom tới đúng hình mặt cắt đó; Tab lần nữa về lại ký hiệu.
- Sửa lỗi COPY một trục lưới bằng lệnh AutoCAD: trước đây tool báo "chép trục → trục mới" nhưng trục mới không hiện; giờ ra trục mới, tên lấy theo chữ gõ ở bóng bản chép.
- Bảng công cụ không còn nhảy lên xuống khi chọn / bỏ chọn đối tượng (dòng mô tả dưới tên tab và dòng "đang chọn" giờ cùng một chỗ, cùng chiều cao); mô tả các tab ngắn gọn một dòng.
- Mini panel nét đứt bao phòng làm lại: nút gạt Mọi phòng / Phòng này; nút ⚙ mở phần Nét (độ dày — mặc định 0,25 mm giấy theo tỷ lệ, kiểu nét, tỉ lệ nét, layer, màu). Ẩn / hiện nét đứt bằng icon con mắt ở panel trích đoạn; phòng mới luôn có nét đứt, phòng bị ẩn do thiết lập cũ hiện lại sau ⟳.
- Ký hiệu hướng nhìn mới dạng hình thoi 4 ô (1 trên, 2 phải, 3 dưới, 4 trái); tắt mặt cắt nào thì ô đó để trống. Bấm vào ký hiệu / nét đứt / trích đoạn trên mặt bằng là hiện bảng nhỏ để sửa: bật tắt mặt cắt, cách tường và bo góc nét đứt (áp mọi phòng hoặc chỉ nét đang chọn), số trích đoạn, đánh số lại.
- Dùng được ký hiệu hướng nhìn / trích đoạn do bạn tự vẽ (block có thuộc tính): chọn block trong bản vẽ là tool tự nhận, lưu vào thư viện trên máy, gửi file cho đối tác vẫn hiện đúng.
- Sửa lỗi ký hiệu của bộ triển khai (tag, ký hiệu mặt cắt, cos, hướng nhìn, trích đoạn) mất vòng tròn / mũi tên sau khi cập nhật, chỉ còn chữ — bấm ⟳ là tự hiện lại.
- Triển khai phòng vẽ thêm ký hiệu lên mặt bằng gốc: nét đứt bo góc ôm theo hình phòng (ngoài tường), ký hiệu hướng nhìn A/B/C/D cạnh tag phòng, ký hiệu trích đoạn (số chi tiết / số bản vẽ) có leader. Dời ký hiệu bằng MOVE thì leader tự nối lại; sửa chữ bằng bấm đúp được giữ (sửa A thành A1 là đổi tên mặt cắt). Bộ triển khai cũ có ký hiệu sau lần ⟳ đầu.
- Triển khai phòng nhanh: chọn mẫu trên tab Triển khai (bấm một chạm), bấm Triển khai phòng rồi bấm một điểm trong phòng — tool tự lấy thông thủy theo tường, tạo phòng (tên theo mẫu) và bộ bản vẽ, không cần mở bảng. Gõ B trong lệnh để mở bảng như cũ, C để chọn tag / polyline.
- Mẫu triển khai có thêm ô "Tên phòng mới" (vd. mẫu Phòng ngủ → phòng mới tên "Phòng ngủ").
- Kiểu mặc định theo quy chuẩn mới: tường không trát T100 / T200, tường có trát T110 (15 + 80 + 15) và T230 (15 + 200 + 15); cột 200×200 → 300×400, dầm 200×300 → 300×600 (bước 50 mm); sàn 100 / 120 / 150 / 200.
- Cột: tường dừng đúng ở mặt cột (mép, hatch tường không còn chạy xuyên qua cột); đặt / dời / xóa cột là tường quanh đó tự vẽ lại.
- Cột theo bảng công ty: nét cột layer A_Structure slab, hatch theo vật liệu (mặc định Bê tông cốt thép BT-01, đúng mật độ theo tỷ lệ bản vẽ) trên layer A_Hatch; bảng Kiểu cột chọn Vật liệu thay cho mẫu hatch.
- Layer mặc định theo bảng layer công ty (A_Wall, A_structure wall, A_Structure slab, A_Grid, A_Door and Window, A_Hatch, A_Dim, A_Text…), đủ màu, kiểu nét, độ dày nét, độ trong suốt; tường BTCT tự vào layer tường kết cấu. Bản vẽ cũ giữ layer cũ — bấm Gốc ở Tiêu chuẩn để chuyển.
- Dim ảo khi chọn / vẽ tường tự né: không đè lên tường khác, số không dính nhau, các dim cùng phương ưu tiên thẳng hàng; phòng kín không hiện dim trùng.
- Bộ vật liệu mới theo bảng hatch công ty: tường gạch, tường chịu lửa, tấm tường / panel, BTCT (BT-01), BT lót, đá (GRAVEL), thảm cỏ, đất, tôn nền, gỗ, tôn, ngói.
- Tab Tiêu chuẩn: ô đang sửa trong mọi bảng không còn nền trắng; tên vật liệu dài có "…"; mẫu hatch máy chưa có được báo viền cam + nhắc cài.
- Hatch tự tính tỉ lệ theo tỷ lệ bản vẽ: không còn quá dày / quá thưa ở 1:20, 1:50, 1:100; tab Tiêu chuẩn chỉnh "Mật độ" (khoảng nét khi in, mm) thay cho tỉ lệ.

- Sửa lỗi giao diện tối: thanh icon bên trái, dòng gợi ý và ô "Đường vẽ" trên mini panel tường bị nền xám trắng, chữ không đọc được. Đổi sáng / tối giờ đổi đủ mọi phần.
- THỬ NHANH: máy tải ZIP chạy `THU-NHANH.bat` lần đầu không còn báo lỗi checkout / stash.

## 0.2.9 — 2026-11-07

- THỬ NHANH: bấm `THU-NHANH.bat` trên máy chưa clone git (tải ZIP / chép file) thì script tự liên kết với GitHub, không còn báo lỗi "not a git repository".

## 0.2.8 — 2026-11-07

- Giao diện mới đồng bộ toàn tool: chú thích rê chuột, ô tick, thanh tiến độ cùng tông sáng / tối; thông báo nhỏ ở đáy palette khi xong việc (vẽ lại, cập nhật, triển khai, áp đối tác) hoặc có lỗi; thanh tiến độ ở thanh trạng thái khi cập nhật nhiều.
- Tab Dự án có Quy trình 8 bước (đang ở bước nào, bấm để mở tab); gợi ý một dòng cho người mới (bấm × là ẩn, Trợ giúp › Hiện lại gợi ý); sau mỗi lần cập nhật hiện một lần bảng "Có gì mới".
- Chọn nhiều loại (tường + cột…): mini panel có hàng "Chỉ chọn" để lọc nhanh; dưới tên tab hiện đang vẽ / đang chọn gì.

## 0.2.7 — 2026-11-03

- Triển khai phòng: mặc định mỗi hình (mặt bằng, mặt cắt A–D) một khung giấy riêng, tick Tự để mỗi hình tự chọn tỷ lệ lớn nhất vừa khổ; bỏ tick để gộp một khung như cũ.
- Tag phòng, ký hiệu mặt cắt, cos, mã cửa là block có thuộc tính (sửa chữ bằng EATTEDIT, không cần TP-Arch); tag phòng hết đè dòng.
- Mặt cắt gọn hơn: dim chi tiết / tổng thể tách hàng, số đoạn ngắn đưa ra ngoài, cấu tạo sàn / trần ghi chú từng lớp; dim và nội thất màu xám dịu; viền bao bọc cả dim, dày nét theo mm giấy.

## 0.2.6 — 2026-11-03

- Cập nhật: tắt AutoCAD rồi mở lại quá nhanh (AutoCAD cũ chưa thoát hẳn) thì dòng lệnh báo rõ "chưa cài" và nhắc tắt hết, đợi 15 giây; tool tự cài ở lần tắt kế tiếp.

## 0.2.5 — 2026-11-03

- Triển khai phòng: chọn khổ giấy mà bộ không vừa → tự xếp lại (lưới 2 cột / hàng ngang); vẫn không vừa thì khung bản vẽ dùng khổ lớn hơn, không còn đè lên hình.

## 0.2.4 — 2026-11-03

- Phòng từ polyline: chọn polyline kín (mặt trong tường) → phòng có tên, diện tích, biên giữ đúng polyline (báo rõ nếu polyline hở / tự cắt / cạnh quá ngắn).
- Tường bao phòng: chọn polyline kín → dựng tường theo kiểu đang chọn ở phía ngoài polyline, tự nối góc.
- Tab mới "Triển khai": chọn một phòng (hoặc polyline) → bảng có xem trước → mặt bằng phòng + 4 mặt đứng nội thất có dim, cos, mã cửa; sửa phòng / cửa / tường rồi ⟳ là bộ vẽ lại.
- Tiêu chuẩn: đổi hatch / tỷ lệ vật liệu, layer… rồi bấm Lưu là tường, cấu kiện, phòng, khung nhìn trong bản vẽ vẽ lại theo ngay (không cần bấm ⟳).
- Trong bảng Triển khai: sửa cao trần, lớp sàn, cửa ngay tại chỗ; thêm mặt bằng lát sàn / trần…, đặt sẵn vào khung bản vẽ; lưu thành mẫu để dùng cho phòng sau.
- Triển khai phòng làm lại: mỗi nét bấm chọn được riêng, bấm tường / cửa / đồ là mở đúng panel của nó; sửa mô hình là bộ tự vẽ lại, nét bạn sửa tay được giữ.
- Mặt cắt A–D thành mặt cắt diện tường thật (sàn, trần, trát, cửa có khuôn / lanh tô, dầm, hatch từng lớp); mặt bằng phòng sạch, tag không đè đồ; tên "MẶT CẮT A" không gạch chân.
- Chọn khổ A4–A0, ngang / dọc, tỷ lệ tự vừa khổ, viền bao nét đứt bo góc; ô xem trước phóng / dời được và bấm cấu kiện để xem.

## 0.2.3 — 2026-11-02

- Sửa lỗi: tải bản mới xong, tắt rồi mở AutoCAD vẫn là bản cũ. Giờ tắt AutoCAD là bản mới tự cài. (Máy đang dùng 0.2.1 / 0.2.2 cài tay bản này một lần bằng CAI-DAT.bat.)
- Nút có bản mới ở đầu bảng công cụ chỉ còn icon mũi tên cam (không bị cắt chữ); rê chuột thấy số phiên bản.

## 0.2.2 — 2026-11-02

- Bảng chọn hatch đọc đúng tên mẫu (hết lỗi chữ ô vuông), thấy cả mẫu bạn đã cài trên máy, và có nút Thêm thư viện để nạp file .pat của bạn.
- Tab Tiêu chuẩn gọn hơn: Loại cửa chuyển sang tab Cửa (nút Loại cửa), ký hiệu tag chuyển sang tab Chú thích cạnh nút Tag.
- Tab Chú thích làm lại: Ghi cos, Dim tự động, Tag tường / Tag cửa rõ ràng, ký hiệu tag hiện bằng hình.

## 0.2.1 — 2026-11-02

- Tự cập nhật: có bản mới thì đầu bảng công cụ hiện nút mũi tên lên kèm số phiên bản — bấm để xem có gì mới và tải về; tắt AutoCAD rồi mở lại là dùng bản mới.
- Mọi thiết lập khi dùng tool (đường vẽ, lệch, cao tường, bước nhảy, kiểu đang chọn, cửa lần trước, vị trí đặt cửa, đồ nội thất, phòng mới…) nhớ trên máy, giữ nguyên khi mở lại AutoCAD hay khi cập nhật.
- Tab ⚙ Tiêu chuẩn làm lại: Lưu / Gốc là icon cạnh tên tab, bảng vật liệu / ký hiệu cửa có icon thêm / xóa, ký hiệu tag hiện bằng hình.
- Vẽ tường: F đổi đường vẽ, Tab gõ số trên dim tạm tới tường bên cạnh; dim tạm cho tường gấp khúc; sửa lỗi tường không nối / mất mép ở góc gấp.
- Tách rời tường gấp khúc (X1), bo / vát / cắt / kéo dài / offset / chép / mảng tường theo nhịp lệnh AutoCAD (F1, CHA1, TR1, EX1, O1, CO1, AR1, BR1, J1).
- Bảng tầng có tầng hầm; lưới trục v2 (xiên, quạt, cung), tường / dầm cong, cấu kiện đi theo lưới; mỗi trục là một block đối tác sửa được.
- Tương thích đối tác: mọi đối tượng tool vẽ là block có tên + thuộc tính; tab Đối tác so file gửi lại và áp thay đổi.

## 0.1.0 — 2026-10-24

- Bản cài đầu tiên.
