# 2026-12-26 — Claude Code (Claude 1) — rà "tự do" (TD), phần 3: cột, dầm, sàn; gộp tường; chọn nhiều tường

Nhánh: `claude1/tu-do-cau-kien` (nền #178) → `thu-nghiem`. Spec: `docs/specs/components/columns.md`, `beams.md`, `slabs.md` (mục "Sửa tự do bằng lệnh AutoCAD"), `docs/specs/walls/wall-split.md` mục "Gộp", `docs/specs/walls/wall-loose.md` mục "Chọn tường". Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 37: mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách; hình ngay sau lệnh và sau khi tool chạy xong phải như nhau.
- Đo bằng `tudo` trước khi sửa: layer riêng của cột, dầm, sàn bị trả về; chữ nhãn sàn bị xoay lại, phóng thì về cỡ cũ; xóa cột trong tường thì tường không liền lại; cột chỉ đổi cỡ được bằng cách chọn kiểu khác, sàn không kéo được góc.

## Đã làm
- **Cột, dầm, sàn vẽ lại = sửa ngay trong khối đang có**: layer, màu, chữ, nét người dùng thêm trong khối còn nguyên, kể cả sau ⟳.
- **Tay nắm**: cột kéo từng mặt (cột tròn: đổi đường kính), dầm kéo hai đầu và giữa, sàn kéo góc, giữa cạnh, nhãn. Rê tự do thì cỡ cột tròn 10 mm; bắt điểm, gõ số thì đúng số đó. STRETCH của AutoCAD ra đúng kết quả như kéo tay nắm. ESC giữa chừng thì hình như cũ, không sót nét.
- **Cột đổi cỡ bằng kéo, SCALE, mở khối sửa**: tool tự tạo kiểu cột cỡ mới (`C400x200`…), tường và dầm chừa theo ngay.
- **Xóa, OOPS, dời, chép, cắt dán, cắt ra file (WBLOCK) cột trong tường**: tường liền lại chỗ cũ, chừa chỗ mới ngay, một lần Ctrl+Z.
- **EXPLODE cột trong tường**: nét cột thành của người dùng, tường vẫn chừa đúng chỗ kể cả sau ⟳; xóa nét đó rồi ⟳ thì tường liền.
- **Dầm giao nhau**: xóa, OOPS, dời, kéo một dầm thì dầm kia liền lại hoặc cắt lại đúng chỗ.
- **Sàn có cạnh cong**: vẫn là cung tròn sau khi kéo góc và ⟳ (trước đây thành nhiều đoạn thẳng).
- **Bảng nhỏ Cột** có thêm ô Cao.
- **Gộp tường (J1)**: nối được cả hai tường gặp nhau ở góc mà hai đường vẽ chưa chạm hẳn, hoặc hai tường vẽ theo hai mép khác nhau; hình đứng yên.
- **Chọn nhiều tường chung một nét**: cả nhà chung một nét biên nên trước đây bấm tường thứ hai là AutoCAD bỏ qua. Nay bấm lần lượt, quét khung, Shift + bấm bỏ ra đều nhận đúng những tường đó: bảng nhỏ ghi
  đúng số tường, tim các tường đó sáng cam, Delete / E / Gộp / Chép / Xóa / Trim chạy trên đúng các tường đó. Quét một góc nhà rồi Delete chỉ mất các tường khung chạm tới, không mất cả nhà.
- **Phóng gần, bấm vào mẫu tô trong thân tường rồi Delete**: xóa đúng tường đó. Trước đây tường còn nguyên mà mẫu tô của cả nhà mất, dù bảng nhỏ đang ghi một tường. Các tường còn lại giữ màu, mẫu người dùng đặt; OOPS lấy lại được.
- **Tường nằm trong nhóm (GROUP)**: bấm một tường là chọn cả nhóm, Delete mất cả nhóm. Trước đây chỉ mất tường được bấm, tool vẽ lại các tường kia.
- **Chip "Chỉ chọn"** trên bảng nhỏ ghi số tường (trước đây ghi số nét: phòng 4 tường ghi 6), bấm vào thì vẫn đúng những tường đang chỉ.
- **Lệnh gõ `TPA_WALL_EDIT`**: bảng nhỏ còn mở sau khi chọn tường (trước đây tự đóng ngay).

## Tự chốt (người dùng đổi lại được)
- Rê chuột tự do thì cỡ cột làm tròn 10 mm.
- Cột kéo ra cỡ chưa có thì tự thêm kiểu cỡ đó vào danh sách, không sửa kiểu cũ (cột khác cùng kiểu đứng yên).
- EXPLODE cột thì tường giữ chỗ chừa; ERASE cột thì tường liền.
- Quét khung phải sang trái rồi Delete: mất các khúc tường khung chạm tới (trước đây mất mọi tường nối liền với nó). Ctrl + A, chọn bằng lệnh khác: vẫn là mọi tường của nét.
- MOVE, COPY, tay nắm lúc không có lệnh vẫn chạy trên cả nét đang chọn, như người dùng nhìn thấy.

## Biết trước
- Đóng cột trong tường thành khối khác, hoặc ARRAY: tường liền lại ở lần vẽ lại sau.
- Dời, xóa nét của cột đã EXPLODE: chỗ chừa đổi ở lần vẽ lại sau, không đổi ngay.
- Dầm đã EXPLODE: dầm cạnh nó liền lại khi có thứ gần đó vẽ lại.

## Kiểm tra
- Core: 4.186/4.186. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot), trên đúng bản giao: 9 kịch bản của phần này (`tu-do-cau-kien`, `-2`, `-3`, `-4`, `tach-gop-tuong`, `chon-nhieu-tuong`, `-2`, `-3`, `-4`) đạt 211/211 kiểm tra; 43 kịch bản có từ trước (tường, cửa, phòng, len, mặt cắt, tab Bảng, diện tích) đạt 861/861.
- Bản vẽ làm bằng bản cũ, mở bằng bản mới: hình không nhúc nhích, ⟳ giữ chỗ, kéo và dời được như bản vẽ mới.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

## Việc tiếp
TD phần 4: khối Tường / Vật dụng đang đóng; nét tường cắt hở rồi kéo tiếp; đồ, chỉ trần, len; tờ, bảng, dim, khung mặt cắt / trích đoạn, bộ triển khai.
