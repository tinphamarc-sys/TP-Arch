# 2026-12-25 — Claude Code (Claude 1) — trần giật cấp, khe rèm, khe LED trên mặt cắt / mặt đứng (VH3 phần 3, hết chặng VH3)

Nhánh: `claude1/tran-mat-cat` (nền PR #175) → `thu-nghiem`. Spec: `docs/specs/ui/draw-any-view.md` mục 12. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 36: công cụ vẽ nào cũng phải vẽ tự do được trên mặt bằng, mặt cắt, mặt đứng. Ba nút Giật cấp, Khe rèm, Khe LED trước đây chỉ vẽ được trên mặt bằng của bộ Triển khai phòng.
- Người dùng đã chốt nét trần ngày 24/11: tấm thạch cao dày 10, khung xương cao 30, hatch thể hiện ty treo.

## Đã làm
- **Một lần bấm trong phòng** là có cả trần: tấm thạch cao, gờ hắt, dây LED, khung xương, ty treo tới đáy sàn trên. Bấm tiếp thì khe rèm, khe LED **thêm vào chính trần đó**. Chỗ không có tường thì bấm hai đầu.
- F gờ hắt, R giữa cao ↔ giữa thấp, Tab gõ số trên dim, N lấy từ nét có sẵn, U lùi từng lần, M / C / D đổi hình.
- Bảng nhỏ có hình một căn phòng với đúng các bậc, khe đang có; gõ số ngay trên hình, gõ 0 là bỏ. Bốn ô Phẳng · Giật cấp · Khe rèm · Khe LED để thêm / bỏ. NÂNG CAO: máng hắt phóng to.
- Sửa bằng lệnh AutoCAD: kéo một mép thì tấm vẫn dày đều, đèn và ty treo theo; dời, chép, lật, xoay, phóng cả cụm hay chỉ nét bao đều đủ nét; xóa rồi OOPS về đủ, giữ màu đã đổi.
- **Hình tự do**: kéo một đầu lên thành trần dốc, thêm đỉnh, uốn cong. Tool giữ đúng hình đó, khung xương và ty treo theo mặt trên; bấm một ô hình là dựng lại tại chỗ.
- Sửa lỗi có sẵn ở **Triển khai phòng**: mảng ty treo hẹp in ra thành khối xám đặc, nay luôn có một nét ty ở giữa.
- Cửa, hốc trên mặt cắt cũng được lợi: STRETCH ôm cả ô cửa lẫn nét phụ thì nét phụ vẫn là của tool.

## Tự chốt (người dùng đổi lại được)
- Số ban đầu lấy đúng của hình triển khai: rìa 600, giật 100, máng 150, gờ 60; khe rèm 200 × 150; khe LED 150 × 200. Hai hình (cắt, đứng) nhớ chung một bộ số.
- Rộng đo giữa các mép nhìn thấy từ dưới. Đổi rộng một khoảng thì khoảng rộng nhất nhường chỗ, hai đầu trần đứng yên.
- Khe, bậc do tool thêm mà chạm sàn, dầm thì tự nông lại; số người dùng gõ thì giữ đúng.
- Trần ở đây là nét của hình đó: không vào phòng, mặt bằng trần, bộ Triển khai phòng. Ở mặt bằng, ba nút giữ nguyên cách vẽ cũ.
- Kéo cả một đầu trần lên xuống nhiều hơn kéo ngang = muốn trần dốc. Chỉ kéo một đỉnh, một cạnh thì tấm tự đều lại.

## Biết trước
- Hình tự do: dây LED giữ nguyên chỗ; chép riêng nét bao của hình đó thì bản chép không có đèn. Cạnh cong: khung xương, ty treo đứng yên, chỉ đi theo khi dời, xoay cả nét bao.
- Xóa riêng một mảng ty treo rồi đổi hình trần thì mảng bị tắt có thể thành mảng khác.
- Sàn vẽ sau, phía trên trần có sẵn: ty treo có sau lần sửa trần kế tiếp, hoặc bấm icon khít hai tường.
- Trần phẳng không có nút riêng trên tab, chỉ có ô Phẳng trên bảng nhỏ.

## Kiểm tra
KIEMTRA

## Việc tiếp
Hết chặng VH3. Việc kế trong `docs/HANDOFF.md`: TD (robot rà "tự do" mọi loại đối tượng), rồi BH2, BH3.
