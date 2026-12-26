# 2026-12-25 — Claude Code (Claude 1) — chỉ trần, len vẽ thẳng trên mặt cắt / mặt đứng (VH3 phần 1)

Nhánh: `claude1/chi-len-mat-cat` (nền `claude1/than-cua-mat-cat`) → `thu-nghiem`. Spec: `docs/specs/ui/draw-any-view.md` mục 10, `docs/specs/interior/ceiling-molding.md`, `docs/specs/interior/skirting.md`. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 36: công cụ vẽ nào cũng phải vẽ tự do được trên mặt bằng, mặt cắt, mặt đứng. Chỉ trần, len trước đây chỉ có cách bấm nhiều điểm trên mặt cắt (người dùng duyệt 21/12) và phải tự bấm đúng góc tường, đúng mặt vữa.
- Việc hay gặp nhất là "cả phòng một dải" nên phải xong trong một lần bấm.

## Đã làm
- Bấm **một lần giữa phòng** là xong cả dải, từ mặt tường hoàn thiện này sang mặt tường kia; chỉ sát đáy trần, len trên mặt sàn. Gần tường thì bắt đầu từ góc rồi bấm tiếp như cách đã duyệt.
- **Mặt đứng**: len tự dừng ở má cửa, hông tủ; gạt **Liền** thì chạy suốt. Chỉ trần chạy suốt trên cửa.
- **Bảng nhỏ có hình của dải** theo đúng biên dạng đang chọn: bấm vào đầu nào thì đổi kiểu đầu đó (cắt → thấy → cụt).
- Đọc được cả bản vẽ chỉ có nét CAD: phòng là khoảng giữa hai nét đứng lên tới trần; mặt bàn, tủ, cửa ở tường sau không bị nhầm.
- Hàng "vẽ ngay" trên tab Nội thất dùng chung công tắc Bằng · Cắt · Đứng.

## Tự chốt (người dùng đổi lại được)
- Con trỏ cách tường 24 điểm ảnh (không quá 1/4 phòng) hoặc nằm trong bề dày tường thì là **góc** ở mặt gần nhất; ngoài khoảng đó là **cả dải**.
- Số gõ tay và điểm bắt đúng một chỗ (đầu nét, giao nét, tâm) giữ nguyên. Bắt giữa chừng một nét hoặc trúng nét trong lòng tường thì chỉ, len vẫn nằm vào mặt vữa.
- Mặt cắt đi qua cửa: phía đó không có mặt tường bị cắt nên đầu dải là đầu **thấy**.
- Hình dải bấm được thay hai ô chữ "Đầu" của demo 21/12. Đầu trái, đầu phải nhớ riêng, mặt cắt và mặt đứng cũng nhớ riêng.
- Bấm lại chỗ đã có đúng dải đó thì không vẽ trùng, báo một dòng.
- [Tự do | Phòng] ẩn khi vẽ trên mặt cắt, mặt đứng.

## Biết trước
- Dời cửa trên mặt đứng thì len đã vẽ không tự hở theo (mặt bằng thì có): kéo đầu len, hoặc xóa rồi bấm lại.

## Kiểm tra
- Core: 3467 test đạt. Build 2021 và 2025: 0 lỗi.
- Người máy trong AutoCAD 2021 thật: kịch bản mới `chi-len-mat-cat` 13/13, `chi-len-mat-dung` 10/10. Chạy lại: `chi-tran` 17/17, `len-tuong` 15/15, `len-theo-cua` 18/18, `len-theo-cua-2` 23/23, `len-theo-cua-3` 21/21,
  `tab-bang-hinh` 22/22, `phong-net-cad` 23/23.
- Kịch bản `len-tuong` đổi một dòng chữ mong đợi: dòng nhắc của lệnh nay có thêm "D Mặt đứng".
- Chưa thử: AutoCAD 2025 thật (máy này không có), chuột thật, bản vẽ thật của người dùng.

## Việc tiếp
VH3 còn: đồ nội thất trên mặt cắt / mặt đứng, rồi trần giật cấp, khe rèm, khe LED (`docs/plan.md` dòng VH).
