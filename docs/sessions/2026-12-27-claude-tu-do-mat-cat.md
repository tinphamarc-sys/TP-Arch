# 2026-12-27 — Claude Code (Claude 1) — rà "tự do" (TD), phần 8: đường cắt, khung mặt cắt, vùng trích, trích đoạn

Nhánh: `claude1/tu-do-khung` (nền #184) → `thu-nghiem`. Spec: `docs/specs/project/sections.md` mục "Ký hiệu là tay cầm của hình". Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 32: "dời / sửa ký hiệu → hình đi theo (vd. dời ký hiệu cắt → mặt cắt cắt lại đúng chỗ mới)"; mục 37: mọi đối tượng sửa tự do bằng mọi cách.
- Đo trước khi sửa: dời đường cắt thì mặt cắt không đổi cho tới khi bấm ⟳. Đường cắt không có tay nắm, STRETCH không ăn. ⟳ dựng thẳng khung người dùng đã xoay, vẽ lại cả khối nên nét sửa trong khối mất hết.
  Chép cả cặp thì bản chép vẫn trỏ về đường cắt cũ; lật cả bản vẽ thì chữ trong khung ngược.

## Đã làm
- **Sửa ký hiệu là hình vẽ lại ngay**, chung một lần Ctrl+Z: dời, xoay, lật, phóng, kéo tay nắm, STRETCH, mở khối kéo nét. Chạy sau mọi việc đồng bộ khác nên dùng đúng tường, lưới mới.
- **Tay nắm**: đường cắt hai đầu + giữa; đường gãy thêm tay nắm ở từng đoạn, kéo thế nào cũng vẫn song song, vuông góc; vùng trích bốn góc + bốn cạnh. Chữ, mũi tên không méo.
- **Hình không nhảy**: kéo phía nào khung dài ra phía đó, tường trong hình đứng yên trên giấy. Ghi chú vẽ đè lên hình không bị lệch.
- **Sửa tay trong khối còn nguyên**: nét thêm, nét xóa, nét tô màu, nét dời. Nét tô màu theo tường khi tường dài ra, dời đi.
- **Chữ**: gõ ở một đầu đường cắt hay ở vùng trích là tên khung đổi theo. Gõ khác khuôn (hai đầu khác nhau, để trống, ghi thêm chữ) thì giữ đúng chữ đã gõ.
- **Khung hình đứng đúng như người dùng để**: dời, xoay, phóng, lật, màu, layer.
- **Chép**: cả cặp thì thành cặp riêng, chép nhiều lần trong một lệnh cũng ghép đúng; chép riêng khung thì là hình thứ hai của cùng đường cắt.
- **Cả bản vẽ** dời, xoay, lật, phóng, chép: hình vẽ lại theo ký hiệu, không ngược chữ, không to gấp đôi. Mặt bằng đã quét đi theo đường cắt của nó.
- **Không để hình trống**: đường cắt, vùng trích ra chỗ không có gì của nhà thì giữ hình cũ, báo một dòng; kéo về là vẽ lại.
- Đường cắt, vùng trích theo màu của bản chèn: đổi màu là cả ký hiệu đổi.
- **Ký hiệu cắt là khối động riêng của công ty** cũng là tay cầm: dời, kéo dài, lật, gõ chữ thì mặt cắt theo. Bài thử này bắt được một lỗi có từ trước: đổi đường cắt đang có sang khối của công ty thì AutoCAD tắt
  ngang (xóa một đối tượng mới mở để đọc). Đã sửa.
- **File đối tác**: nhận file có đường cắt, vùng trích đã sửa thì hình của mình vẽ lại theo; "Quét file đang mở" nhận chữ đối tác gõ.
- **Hết nét thừa trên mặt cắt**: đường cắt dừng giữa nhà không còn vạch đứng ở mép hình; mặt cắt gãy không còn hai nét chồng ở chỗ gãy (AGENTS mục 30).

## Tự chốt (người dùng đổi lại được)
- Chép riêng đường cắt: đường mới giữ tên cũ, chưa có hình.
- Đoạn chếch vẽ tay trong khối của đường cắt gãy được nắn về vuông góc (đường gãy chỉ có đoạn song song, vuông góc với đoạn đầu).
- Dời cả vùng trích: khung trích đoạn đứng yên, chỉ nội dung đổi.

## Biết trước
- Mặt bằng đã quét mà dời KHÔNG kèm đường cắt nào của nó thì khung quét không theo; mặt cắt giữ hình cũ và báo.
- Vùng trích đặt trên mặt cắt, mặt đứng: hình còn trống (làm ở PR sau).
- Mini panel của đường cắt, vùng trích, khung hình: PR kế tiếp.
- Lật riêng một khung hình: chữ cao độ, số dim trong khung lật theo, như mọi khối của AutoCAD (lật cả bản vẽ thì không).
- Chèn nguyên một file có nhà rồi nổ ra, hoặc chép cả nét tim ẩn: mỗi cửa ra hai khối chồng nhau. Có từ trước, thuộc phần tường; làm ở PR riêng.
- Dán nhà giữa hai bản vẽ khác đơn vị (AutoCAD tự phóng 25,4 lần): tường nhảy về cỡ và chỗ cũ, thứ khác ở cỡ mới. Có từ trước, cùng PR riêng đó.

## Kiểm tra
- Core: 4639/4639. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot): 21 bài, 347 lượt kiểm, đạt hết: 8 bài mới (112), 13 bài cũ chạy lại (235).
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

## Việc tiếp
Mini panel "Khung nhìn", trích đoạn lấy từ mặt cắt / mặt đứng. Rồi hốc tường, trần trên mặt bằng, tờ, bộ triển khai.
