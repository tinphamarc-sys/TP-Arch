# 02/12 — Claude — chuẩn hóa xref lượt 3: lưới 1 mm, tường sau bước Cửa, cửa sổ thiếu nét, tim luôn ẩn

Sau bản 0.3.6. Người dùng gửi 4 ảnh + yêu cầu: (1) tường chỗ gãy khúc lỗi SAU bước Cửa; (2) cửa sổ chuẩn xong thiếu nét; (3) dim tạm 2599,9 / cửa 382,2 → tự làm tròn về số nguyên
mm; (4) nét tim luôn ẩn kể cả khi LAYON, chỉ hiện tim của tường đang chọn.

Tìm gốc (AutoCAD thử riêng trên bản chép, Tường → Cửa, liệt kê đối tượng quanh chỗ lỗi): (1) sau bước Cửa có HAI nét tim chồng nhau ở chỗ gãy khúc — `XrefDoors.BridgeGap` duyệt
gặp tường trên (lệch tim 100, khe 2700) trước đoạn ngay sau khe (khe 1900) → chỉ kéo dài tường dưới tới 112449,7, chồng lên đoạn gãy khúc; (2) nét mặt trong tường (đối tác kẻ qua
ô cửa sổ 100 đặt ở nửa ngoài tường 200) bị `InsideOpening` coi là khung cửa → xóa; (3) toạ độ đối tác lẻ khác nhau (…,887 / …,749) → khoảng cách lẻ; (4) nét tim chỉ nằm trên
layer tắt.

Làm: Core `UnitGrid` (gốc lưới = phần lẻ chung theo độ dài), `LineSnap` bước 2b (nét thẳng trục về lưới, `OriginX/Y`), `XrefDoors` (BridgeGap lấy tường gần nhất, `OnFace`,
`GridOrigin`, `RoundToGrid`), `SeenLineRules` nhận gốc lưới; lệnh Cửa: mép ô cửa về lưới, nét mặt tường qua ô cửa → nét thấy; `WallRenderer`: nét tim `Visible = false` (vẽ /
vẽ lại + bản vẽ cũ khi dựng tầng). Bề dày làm tròn bội 5 chỉ khi lệch ≤ 0,75 mm (số lẻ nguyên mm giữ). Test: 1730 Core (lưới, BridgeGap gần nhất, OnFace, RoundToGrid, tường
file thật nằm trên lưới).

AI thử AutoCAD 2021: Tường → Cửa: gộp đúng 1 khe, chỗ gãy khúc liền, không nét tim chồng; 9 cửa, toạ độ cửa đúng lưới; 3 nét mặt tường thành nét thấy (có nét mặt trong cửa sổ góc
phải, layer A_Seen); 29 / 29 nét tim ẩn, LAYON vẫn ẩn. Chưa kiểm (giao diện): số dim tạm hiện trên màn hình, glow tim khi chọn — F 1257–1262.
