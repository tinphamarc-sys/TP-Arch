# Người máy thử

Chạy TP-Arch trong một AutoCAD riêng bằng chuột + phím ảo ở nửa phải màn hình (người dùng vẫn làm việc được), chụp ảnh, chấm đạt / không đạt. Vì sao và luật an toàn: `docs/adr/0034-ai-self-test-robot.md`.

```powershell
./tools/robot/thu-that.ps1 dat-do                       # build rồi chạy kich-ban/dat-do.txt
./tools/robot/thu-that.ps1 dat-do -SkipBuild             # dùng bản vừa build
./tools/robot/thu-that.ps1 dat-do -ThatChuot -WaitMinutes 120   # chuột thật (kéo thả trong bảng): chờ người dùng rời máy tối đa 2 giờ
./tools/robot/thu-that.ps1 dat-do -Dwg D:\Thu\A.dwg      # trên bản chép của A.dwg
```

Mã thoát: 0 đạt hết · 1 có mục không đạt · 2 kịch bản / AutoCAD hỏng · 3 người dùng đang dùng máy.
Kết quả: `%LOCALAPPDATA%\TP-Arch\robot\<giờ>-<tên>\ketqua.md` + ảnh đánh số.

## Kịch bản

Mỗi dòng một bước; `#` ghi chú, `##` tên đoạn. Có dấu cách → để trong ngoặc kép.

| Bước | Việc |
| --- | --- |
| `lenh TPA_…` | gửi lệnh qua hàng đợi AutoCAD |
| `go chữ` · `phim ESC` · `giu SHIFT` / `nha SHIFT` | gõ chữ · bấm phím (`CTRL+Z`) · giữ / nhả |
| `re x,y` · `bam x,y` · `keo x,y x,y` | rê · bấm · kéo khung chọn (toạ độ bản vẽ) |
| `nut "nhãn"` · `re_nut "nhãn"` | bấm / rê lên nút theo chú thích, chữ, hoặc `#TenTrongXaml` |
| `nhap "nhãn" "chữ"` | gõ vào ô rồi Enter |
| `keo_nut "ô" "ô đích" [trước\|sau] [tên ảnh]` | kéo ô trong bảng |
| `cho 500` · `xong` | chờ mili giây · chờ hết lệnh |
| `anh tên` · `in <câu hỏi>` | chụp ảnh · in giá trị vào kết quả |
| `nho TEN <câu hỏi>` | nhớ giá trị, dùng lại bằng `$TEN` |
| `mong "điều đúng" <câu hỏi> <so sánh> <giá trị>` | chấm; tự hỏi lại tới 3 giây |

Điểm: `x,y`, `cuoi.tam`, `cuoi.goc+500,0` (đối tượng mới nhất), `block:TEN.tam`.

Câu hỏi: `so:TEN` (đếm theo tên block / loại), `vitri`, `goc`, `tyle`, `khung`, `block`, `thuoctinh:TAG` (đối tượng mới nhất), `bien:TEN`, `nut:NHÃN` (số nút đang thấy), `chu:NHÃN`, `dong` (dòng lệnh),
`chon`, `file:*.dwg` (trong thư mục giả), `tatca`, `bang`.

So sánh: `=` (sai số 0,01) · `~` (5 mm) · `!=` · `>=` · `<=` · `co` · `khong`.

Lưu ý:
- Phóng hình trước khi bấm: bấm trúng nét cần đúng khoảng 3 điểm ảnh. `cuoi` là đối tượng tạo SAU CÙNG, có thể là nét phụ; muốn chắc thì dùng `block:TEN`.
- Ctrl+Z lùi cả REGEN, ZOOM: đừng để hai lệnh đó ngay trước bước thử Ctrl+Z.
- Cách thật: tắt bộ gõ tiếng Việt, không thì chữ gõ vào bị đổi.
- Chép kết quả vào PR: chỉ dòng ĐẠT / KHÔNG ĐẠT, không chép bảng `in` (có thể có tên dự án, đường dẫn).

Mỗi chức năng mới viết kèm một kịch bản: đường chính, Esc giữa chừng, Ctrl+Z một lần, MOVE rồi đồng bộ.
