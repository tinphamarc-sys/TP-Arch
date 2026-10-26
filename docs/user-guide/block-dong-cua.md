# Vẽ block động cửa cho TP-Arch (chặng I8a)

Block động = block có "tay nắm": kéo để đổi rộng cửa, bấm để lật bản lề / hướng mở. Đối tác KHÔNG cài TP-Arch vẫn kéo được; người có TP-Arch
mở lại file → tool đọc lại rộng / lật / góc mở và cập nhật cửa trong tường.

TP-Arch **không tự tạo được** tham số động (AutoCAD không cho .NET làm việc đó) — bạn vẽ một lần bằng Block Editor, rồi gắn vào model cửa. Dùng
được cả block có sẵn của công ty (vd. `CUADI - MB - 1C`) nếu đúng quy ước ở mục 1.

## 1. Quy ước bắt buộc (giống block cửa tự vẽ)

| Mục | Quy ước |
| --- | --- |
| Gốc block (điểm chèn) | **mép ô cửa phía BẢN LỀ**, nằm trên **mặt tường phía cửa MỞ** |
| Trục X | dọc ô cửa, từ mép bản lề về mép bên kia |
| Trục Y | ra phía cửa mở (cánh + cung nằm ở Y dương) |
| Tham số rộng | kéo về phía **+X** (mép bản lề đứng yên) |

Block công ty vẽ khác quy ước (vd. gốc ở giữa cửa) → mở Block Editor, dời hình cho mép bản lề về (0,0) hoặc đặt lại gốc bằng lệnh **BASE**
trong Block Editor.

## 2. Vẽ block cửa đi 1 cánh (ví dụ 900)

1. Gõ `BEDIT` → ô "Block to create or edit" gõ tên, vd. `CUA_DI_1C` → OK.
2. Vẽ (đơn vị mm, gốc (0,0) như mục 1):
   - cánh: `LINE` từ `0,0` tới `0,900`;
   - cung mở: `ARC` → `C` (tâm) `0,0` → điểm đầu `900,0` → điểm cuối `0,900`;
   - (tùy chọn) khuôn: hai hình chữ nhật nhỏ ở hai má `0,0` và `900,0`.
3. **Tham số rộng**: bảng Block Authoring Palettes › tab Parameters › **Linear** → bấm `0,0` → bấm `900,0` → đặt nhãn. Chọn tham số vừa tạo →
   Properties: **Distance Name** = `RCUA` (hoặc `RONG`), **Dist type** = Increment, **Dist increment** = `50`, **Dist minimum** = `500`, **Dist maximum**
   = `2400`, **Number of Grips** = `1` (chỉ grip ở mép bên kia).
4. **Hành động co giãn**: tab Actions › **Scale** → chọn tham số `RCUA` → chọn cánh + cung → Enter. Properties của action: **Base type** = Independent,
   **Base X** = `0`, **Base Y** = `0`.
5. (Tùy chọn) **Lật bản lề**: tab Parameters › **Flip** → đường lật dọc qua giữa cửa (`450,0` → `450,900`) → Properties: **Flip label** = `Hinge`.
   Actions › **Flip** → chọn tham số → chọn mọi nét → Enter.
6. (Tùy chọn) **Lật hướng mở**: Flip thứ hai, đường lật ngang theo trục X (`0,0` → `900,0`), nhãn `Swing`, action Flip chọn mọi nét.
7. (Tùy chọn) **Thuộc tính**: `ATTDEF` → Tag `TEN_CUA` (mã kiểu cửa, vd. D1) và `KICH_THUOC` (vd. 900x2200).
8. Bấm **Close Block Editor** → **Save the changes**.

Lật bản lề / hướng mở là tùy chọn: TP-Arch tự lật cửa bằng cách lật cả block; tham số lật chỉ để đối tác bấm lật cho nhanh. Đường lật vẽ ở
bề rộng 900 nên cửa rộng khác bấm lật có thể lệch một chút — không sao: lần đồng bộ sau tool vẽ lại cửa đúng chỗ.

## 3. Gắn vào model cửa

1. Chèn block vừa vẽ một lần ở đâu đó trong bản vẽ (`INSERT`).
2. Tab **Cửa** › **Thư viện cửa** → chọn (hoặc **Thêm**) một model → nút **Gắn block động…** → cửa sổ đóng lại.
3. Bấm lên block vừa chèn → dòng lệnh hiện tham số tool dò được, vd. `Ánh xạ: rộng = RCUA, bản lề = Hinge, hướng mở = Swing, tên = TEN_CUA,
   kích thước = KICH_THUOC` → **Enter** để đồng ý (hoặc chọn mục để gõ tên khác).
4. Thư viện ghi "Block động: …". Block được chép NGUYÊN vào thư viện (`%AppData%\TPArch\DoorLibrary\`) — bản vẽ khác dùng được.
5. Đặt cửa bằng model đó như thường (hoặc **Thay cửa theo model**). Xóa block mẫu đã chèn ở bước 1 nếu không cần.

## 4. Dùng

- Cửa trong bản vẽ là CHÍNH block động (Properties ghi tên block của bạn): bấm vào cửa → thấy tay nắm của block. Kéo tay nắm rộng / bấm lật →
  TP-Arch tự cập nhật cửa trong tường (khoét lại tường, bảng thống kê).
- Bấm đúp sửa `KICH_THUOC` = `1000x2200` → rộng 1000, cao 2200; sửa `TEN_CUA` = mã kiểu cửa khác (phải có trong bảng Kiểu cửa).
- Đối tác không có TP-Arch làm y như vậy → bạn nhận file → tab **Đối tác** › Quét → Áp.
