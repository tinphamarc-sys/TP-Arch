# Dùng block động ký hiệu mặt cắt của công ty (chặng I8d)

Đường cắt trên mặt bằng có thể vẽ bằng **block động ký hiệu mặt cắt của công ty** (vd. `NT_Ky hieu cat doi`) thay cho ký hiệu của tool. Đối
tác KHÔNG cài TP-Arch kéo tay nắm để dài / ngắn đường cắt, bấm lật để đổi phía nhìn, bấm đúp sửa ký hiệu (A → B) — người có TP-Arch mở lại file,
tool đọc lại và cắt lại khung mặt cắt theo.

TP-Arch **không tự tạo được** tham số động — dùng block có sẵn của công ty, hoặc vẽ một lần bằng Block Editor theo quy ước dưới.

## 1. Quy ước bắt buộc

| Mục | Quy ước |
| --- | --- |
| Gốc block (điểm chèn) | **điểm ĐẦU** đường cắt |
| Trục X | dọc đường cắt, từ điểm đầu về điểm cuối |
| Tham số dài (Linear) | kéo về phía **+X** (điểm đầu đứng yên) — có tham số này thì tool đặt đúng chiều dài bạn bấm |
| Tham số lật (Flip, tùy chọn) | lật phía nhìn (mũi tên sang phía kia) |
| Thuộc tính ký hiệu | 1 thuộc tính (dùng cho cả hai đầu) hoặc 2 thuộc tính (đầu / đầu kia) — vd. `KY_HIEU` |
| Thuộc tính khác (vd. `BANVE` số bản vẽ) | tool KHÔNG ghi đè — bạn / đối tác tự ghi |

Block công ty vẽ khác quy ước (gốc ở giữa đường cắt…) → mở Block Editor, dời hình cho điểm đầu về (0,0) hoặc đặt lại gốc bằng **BASE**.

## 2. Gắn block vào công trình

1. Chèn block động của công ty vào bản vẽ một lần (INSERT) — chỗ nào cũng được.
2. Tab **Khung nhìn** › **✎ Ký hiệu cắt…** (lệnh `TPA_SECTION_SYMBOL`) → bấm block vừa chèn.
3. Dòng lệnh hiện bảng ánh xạ tool tự dò, vd. `dài = Distance1, lật phía nhìn = Flip state1, ký hiệu = ky hieu, chưa lật nhìn bên trái`:
   - **Enter** = đồng ý;
   - **Dai / Lat / Kyhieu / Cuoi** (ký hiệu đầu cuối) = gõ tên tham số / thuộc tính khác (Enter trống = không dùng);
   - **Phianhin** = đổi "block chưa lật nhìn bên trái / phải" (xem mũi tên của block khi chưa bấm lật: chỉ sang trái chiều đầu → cuối = trái).
4. Đồng ý → mọi đường cắt trong bản vẽ đổi sang block công ty, khung mặt cắt cắt lại. Mặt cắt mới tạo sau đó dùng luôn block này.
5. Muốn về ký hiệu của tool: **✎ Ký hiệu cắt…** → gõ **Bo**.

Bảng ánh xạ lưu trong bản vẽ (khung công trình) — mở bản vẽ ở máy khác vẫn dùng được, miễn là block có trong bản vẽ (không có → tool dùng ký hiệu
của tool + báo).
