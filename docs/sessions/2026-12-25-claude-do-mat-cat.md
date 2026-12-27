# 2026-12-25 — Claude Code (Claude 1) — đồ nội thất đặt thẳng trên mặt cắt / mặt đứng (VH3 phần 2)

Nhánh: `claude1/do-mat-cat` (nền PR #174) → `thu-nghiem`. Spec: `docs/specs/ui/draw-any-view.md` mục 11, `docs/specs/interior/furniture-free-place.md` câu 6. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 36: công cụ vẽ nào cũng phải vẽ tự do được trên mặt bằng, mặt cắt, mặt đứng. Người dùng đã chốt ngày 23/12 (câu 6): đổi mặt ngay trong lệnh bằng phím hoặc ba ô hình, đứng trên nét sàn, hút mép tường, chỉ mặt bằng được đếm.
- Mặt cắt, mặt đứng nội thất trước đây phải chép block đồ từ file khác rồi tự căn xuống sàn.

## Đã làm
- **Đặt đồ** ở Cắt / Đứng: món tự đứng trên mặt sàn (tủ bếp trên treo đúng cách sàn), áp sát tường, má cửa, món cùng cao độ; giữa khoảng trống thì hút giữa.
- Đầu bảng nhỏ có **ba ô hình Bằng · Đứng · Bên** của chính món đó. Bấm ô nào vẽ mặt đó, kể cả đi từ mặt bằng sang mặt cắt, vẫn trong lệnh. R (hoặc gõ E) đổi mặt đứng ↔ mặt bên; mặt bên tự quay lưng vào tường gần hơn, F quay lưng ra phía kia.
- **Tab** gõ số trên dim: trái → rộng → phải → cách sàn.
- Món đã đặt: đổi cỡ thì cạnh đang chạm tường, sàn đứng yên; đổi mặt, đổi món, cách sàn ngay trên bảng nhỏ; tay nắm giữa giữ món trên sàn (hoặc giữ đúng cách sàn cũ), hút tường; MOVE bằng lệnh AutoCAD thì đứng đúng chỗ thả, bảng nhỏ ghi cách sàn đo thật.
- **S** lấy mẫu ngay trên mặt cắt, mặt đứng: hình quét được là mặt đang vẽ của món mới.
- Ô món, hàng "vẽ ngay" trên tab hiện hình nhìn từ trước khi đang ở mặt cắt, mặt đứng.
- Sửa lỗi có sẵn: hình nhỏ của tường, cửa, đồ trên tab và bảng nhỏ bị cắt mất mép phải / đáy.

## Tự chốt (người dùng đổi lại được)
- Hình trên mặt cắt, mặt đứng là hình vẽ, không phải món được đếm: không vào Bảng đồ nội thất, không thuộc phòng, không vào Triển khai phòng và đối chiếu file đối tác. Không nối với món trên mặt bằng.
- Con trỏ trong bề dày tường: đứng ở phòng gần hơn. Bản vẽ chỉ có nét sàn: đứng trên nét dài ngay dưới con trỏ. Không thấy sàn hoặc đang gạt **Tự do**: giữa đáy món đúng con trỏ.
- F ở mặt bên chỉ áp cho món đang cầm; món kế lại tự quay lưng vào tường gần hơn.
- Kéo tay nắm giữa: lệch cao dưới 24 điểm ảnh (tối đa 300 mm) thì món vẫn đứng sàn / giữ cách sàn cũ; giữ Ctrl thì đi đúng con trỏ.
- Block của người dùng trên mặt cắt: ô Cao ghi đúng cao của hình và khóa lại (block chỉ co được bề ngang), đầu bảng ghi rộng × cao.
- Mặt đang vẽ nhớ riêng cho mặt cắt và mặt đứng. E là chữ gõ rồi Enter, không phải phím một chạm (chữ E đứng đầu END).
- Block thường của người dùng chỉ có một hình nên không có ô Bên.
- Bấm lại đúng chỗ đã có đúng món đó: không vẽ trùng, báo một dòng.
- **Áp cho N món** gồm cả hình trên mặt cắt, mặt đứng, hình nào giữ mặt nấy.

## Biết trước
- Chưa che khuất: món đứng trước món khác thì nét hai món chồng lên nhau.
- Mẫu chưa có hình mặt đứng, mặt bên thì vẽ khung bao; quét thêm mặt đó ở NÂNG CAO.

## Kiểm tra
- Core: 3511 test đạt. Build 2021 và 2025: 0 lỗi.
- Người máy trong AutoCAD 2021 thật, kịch bản mới: `do-mat-cat` 13/13, `do-mat-dung` 14/14, `sua-do-mat-cat` 10/10, `sua-do-mat-cat-2` 10/10. Chạy lại phần mặt bằng: `dat-do` 11/11, `dat-do-hut` 5/5, `dat-do-thu-vien` 9/9, `tab-bang-hinh` 22/22.
- Lỗi người máy tìm ra, đã sửa: kéo món treo sang phòng khác bị rơi xuống sàn; chọn lại block của người dùng thì ô Cao trống, đầu bảng ghi "800×0"; chọn món khác thì ô Cách sàn có lúc còn ghi số của món chọn trước.
- Một lượt `sua-do-mat-cat-2` trượt vì cú bấm cuối rơi đúng con trỏ (như đang giữ Ctrl). Thử lại ba lần kéo liên tiếp và chạy lại cả kịch bản đều đúng, nên coi là lượt chạy bị chen ngang; chưa có bằng chứng chắc chắn.
- Chưa thử: AutoCAD 2025 thật (máy này không có), chuột thật, bản vẽ thật của người dùng.

## Việc tiếp
VH3 còn trần giật cấp, khe rèm, khe LED trên mặt cắt (`docs/plan.md` dòng VH).
