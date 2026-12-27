# 2026-12-24 — Claude Code (Claude 1) — thêm kịch bản thử, robot bấm chắc hơn

Nhánh: `claude1/kich-ban-2` → `thu-nghiem` (nền PR #161).

## Người dùng yêu cầu
- Hai AI tự làm, tự thử trong AutoCAD thật; robot ở nửa phải màn hình (23/12).

## Đã làm
- Sửa hai lỗi robot. (a) AutoCAD thử nằm trước cửa sổ khác thì bỏ qua cú bấm ảo → robot luôn nhường, kể cả khi người dùng vắng mặt. (b) Gõ vào ô của bảng nhỏ xong, bàn phím còn ở bảng, bảng đóng thì khung nhìn bỏ qua cú bấm → trả bàn phím về bản vẽ.
- Câu hỏi mới trong kịch bản: `@TEN`, `lop`, `dailop`, `khunglop`, `thuoctinh:DAI` / `KIN`, `bamgio` + `giay`, `robot`.
- Kịch bản mới: `dat-cua-tuong`, `dat-do-thu-vien`, `chi-tran`, `len-tuong`, `cua-net-cad`, `trien-khai-phong`.

## Kiểm tra
- AutoCAD 2021 thật, chạy lại cả 9 kịch bản: 98/98 mục đạt. Không đổi file trong `src` / `tests` so với #161.
- Chưa kiểm: `-ThatChuot` sau khi sửa, kéo thả trong bảng.

## Tìm ra (sửa ở nhánh sau)
- Bốn lỗi phòng / len / chỉ trần với cửa — danh sách ở HANDOFF.

## Ghi nhớ
- Ctrl+Z trong AutoCAD bỏ chọn → bảng nhỏ đóng; kịch bản phải bấm chọn lại.
- Khung chọn `_C` phải cắt qua nét; bấm giữa cung cửa không trúng gì.
