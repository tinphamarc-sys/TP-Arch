# 2026-12-26 — Claude Code (Claude 1) — rà "tự do" (TD), phần 2: tường, cửa, lớp trát, tên phòng, diện tích

Nhánh: `claude1/tu-do-tuong` (nền PR #177) → `thu-nghiem`. Spec: `docs/specs/walls/wall-loose.md`, `wall-split.md`, `door-free-place.md`, `docs/specs/interior/rooms.md`, ADR-0021 mục bổ sung 26/12. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 37: mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách; hình ngay sau lệnh và sau khi tool chạy xong phải như nhau.
- Đo bằng `tudo` trước khi sửa: EXPLODE tường thì tool vẽ tường mới chồng lên mảnh; xóa tường rồi OOPS thiếu cửa và hatch; tên phòng xoay, phóng bị trả lại; màu, layer, mẫu hatch người dùng đặt mất sau mỗi lần vẽ lại; kéo tường thì diện tích phòng bên cạnh không đổi.

## Đã làm
- **Tường vẽ lại = dùng lại nét đang có**: tool sửa ngay trên nét, hatch cũ. Màu, layer, kiểu nét, mẫu hatch, GROUP, dim bám góc tường của người dùng còn nguyên, kể cả sau ⟳.
- **EXPLODE, đóng block, REGION, TRIM hết một nét tường**: đoạn tường đó thành nét của người dùng, nằm nguyên chỗ, tool thôi quản; tường còn lại vẫn là tường, cửa đứng nguyên chỗ và vẫn là cửa. EXPLODE cửa thì chỗ trống trên tường giữ nguyên.
- **Đóng cửa thành khối, cắt cửa ra file riêng**: khối mới nằm lại đúng chỗ (hộp BLOCK) thì chỗ trống trên tường giữ nguyên. Không để lại gì ở đó (`-BLOCK`, WBLOCK) thì như xóa: tường liền lại, OOPS là cửa về.
- **BREAK, TRIM, PEDIT Open, xóa riêng nét trong**: giữ hình người dùng cắt, hatch vẫn đúng thân tường; nối lại, OOPS thì hatch bám lại.
- **OOPS** lấy lại đúng tường, cửa, hatch, lớp trát cũ (màu, layer, chữ đã sửa còn nguyên), không sinh nét trùng.
- **Gõ E, rê chuột ngang qua tường khác rồi bấm một tường**: chỉ tường được bấm mất. Trước đây các tường chuột rê qua cũng mất theo (lỗi có cả ở bản đang phát hành): AutoCAD báo "vừa chọn" ngay lúc chuột mới rê.
- **Bấm mẫu tô của tường, Delete, rồi xóa thứ khác (một cửa)**: chỉ cửa đó mất. Trước đây mất luôn cả phòng (lỗi có cả ở bản đang phát hành): tool nhớ tường của lần xóa trước, lần xóa sau mới đem ra dùng.
- **Bấm một tường của phòng không cửa rồi Delete**: đầu hai tường bên cạnh về đúng chỗ ngay. Trước đây một đầu thừa đúng một bề dày tường (100 mm) tới lần vẽ lại sau (đọc mã: bản đang phát hành cũng vậy).
- **STRETCH, kéo góc, kéo khúc tường giữa hai cửa**: đọc cả cụm tường một lần; cửa trong khung chọn đi theo, má cửa bị kéo thì cửa rộng hẹp theo.
- **Một cửa là một khối từ đầu tới cuối**: layer, màu, nhóm người dùng đặt cho cửa còn nguyên khi tường vẽ lại, kéo, tách, chép, xóa phòng bên, khi cửa đổi rộng, rời tường rồi gắn lại. Trước đây tool xóa khối cũ,
  chèn khối mới ở layer và màu gốc. Nét trong khối cửa theo màu của bản chèn, nên đổi màu cửa là thấy ngay.
- **Lớp trát**: dời, xoay, lật, phóng riêng nét trát thì nét đó là của người dùng, mặt tường đó thôi trát (như xóa nét trát); nét trát khác của mặt đó đứng yên. Kéo xiên má cửa bắt cả nét trát thì nét trát nằm đúng chỗ vừa kéo.
- **Kéo xiên má cửa**: chỉ bên bị kéo thành tường tự do, bên kia vẫn là tường cũ, cửa còn trong tường. Kéo cả hai má hoặc kéo lấn vào lỗ cửa thì cửa đứng riêng, nguyên chỗ.
- **Chỗ sửa tay còn nguyên khi sửa tường khác của nhà**: nhà nhiều phòng là một vùng nét, trước đây thêm một cửa ở đầu này thì chỗ cắt hở ở đầu kia bị vẽ liền lại.
- **Vách chung**: chép phòng đặt sát, vẽ phòng theo mép vách, kéo tới trùng khít thì dữ liệu chỉ còn một vách (nét, hatch, khối lượng đều một). Xóa, dời, đổi cạnh phòng này thì phòng kia lấy lại vách của
  nó kèm cửa; chép riêng một phòng thì bản chép đủ bốn mặt, có cửa. Đè chéo, đè lệch thì nét là đường bao chung.
- **Tắt "Trim giao: Tự động"**: tường chồng nhau giữ nguyên nét riêng (trước đây phòng ở giữa bị tô đặc).
- **Gõ dim dời một cạnh phòng**: cửa trên cạnh đó đi thẳng theo (trước đây trượt dọc tường 118 mm khi dời 1 m).
- **Layer hatch đang khóa / đóng băng**: AutoCAD không cho hatch chạy theo nét, tool tự đưa hatch theo kịp tường.
- **Tên phòng**: dời, xoay, lật, phóng, đổi màu đứng nguyên; mốc cos đi theo tên, giữ độ lệch. Dời trong phòng không đọc lại diện tích; kéo sang phòng khác thì nhận phòng đó. Chép là phòng mới. Xóa rồi OOPS, cắt dán: về đủ tên và mốc cos.
- **Diện tích phòng đi theo tường** vừa kéo, xóa, thêm: đổi ngay, chung một lần Ctrl+Z với thao tác.
- **Ctrl+Z một lần**: lệnh tool tự chạy luôn để lại một dấu trong bản vẽ, nên cả khi tool chỉ "giữ hình bạn sửa" người dùng cũng không phải bấm hai lần.

## Tự chốt (người dùng đổi lại được)
- Nét trát tách riêng = mặt tường đó thôi trát trong số liệu. Muốn có lại thì chọn lại kiểu tường có trát.
- Hatch dời / chép riêng thành hatch của người dùng; đổi vật liệu bằng tool thì mẫu hatch về theo vật liệu.
- Tường bên cạnh phòng bị EXPLODE mà nét còn đó: phòng giữ diện tích cũ.
- Kéo tường vượt qua chỗ đặt tên phòng: phòng giữ vùng chứa phần lớn diện tích cũ. Xóa vách giữa hai phòng: cả hai tên ghi diện tích chung.
- Tên phòng nằm ngoài mọi vùng kín: giữ diện tích cũ, báo một dòng.
- ERASE cửa vẫn khép tường như trước; EXPLODE cửa thì để trống.

## Biết trước
- Khối Tường, Vật dụng đang đóng: chưa làm (phần 4).
- Phòng trên nét CAD: STRETCH nét CAD thường thì diện tích chưa tự đổi.
- Bản vẽ cũ đã có hai tường chồng đôi thì không tự dọn. Vách chung có hai góc trở lên bị kéo méo thì không trả lại được. Đổi kiểu tường của riêng một phòng thì vách chung không tách làm hai.
- Nét đã cắt hở (BREAK, TRIM) mà STRETCH tiếp: tường chưa đọc theo được.
- Bấm trúng mẫu tô trong thân tường rồi Delete: mẫu tô của cả nhà mất, tường còn (như bản cũ), dù bảng nhỏ đang ghi một tường. Phần 3 đổi thành xóa đúng tường đó.
- Nét trát kéo tay rồi dời cả phòng: nét trát đó vẽ lại theo tường.
- Bảng thống kê tường không tự làm mới khi chỉ cửa đổi.
- Khối cửa đã có sẵn trong bản vẽ cũ: nét bên trong vẫn theo layer, đổi màu riêng một cửa chưa thấy đổi cho tới khi cửa đổi cỡ (ra khối mới).
- Lệnh hỏi chọn tường (Gộp J1, Xóa, Chép…) và gõ E: bấm lần lượt nhiều tường của cùng một phòng thì chỉ tường bấm đầu được nhận, vì các tường chung một nét biên và AutoCAD coi lần bấm sau là trùng. Quét khung thì nhận đủ. Có từ trước; làm ở phần 3.

## Kiểm tra
- Core: 4.117/4.117. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot): 21 bài của phần này, 451 điểm kiểm, đạt hết; 26 bài cũ (cửa, tường, len, phòng, lưới, trục cos), 630 điểm kiểm, đạt hết. Ba sửa nhỏ cuối (bấm chọn và xóa tường) vào sau khi chạy các bài đó. Trên bản cuối đã chạy lại 12 bài có xóa tường / xóa cửa (9 bài mới, cùng `cua-roi-tuong-2`, `len-tuong`, `dat-cua`): 272 điểm kiểm, đạt hết. Các bài còn lại chưa chạy lại trên bản cuối.
- Phòng trong một nhà 200 phòng: xóa một phòng giữa nhà 104–133 ms (trước 234), dời một cạnh 195 ms (trước 309), đo riêng phần tính ở Core.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

## Việc tiếp
TD phần 3: cột, dầm, sàn (đã đo: layer bị trả về, chữ sàn bị xoay lại, xóa cột thì tường không liền lại); bấm chọn nhiều tường chung một nét biên. Sau đó: khối Tường / Vật dụng đang đóng; nét tường cắt hở rồi kéo tiếp; đồ, chỉ trần, len; tờ, bảng, dim, khung
mặt cắt / trích đoạn, bộ triển khai.

