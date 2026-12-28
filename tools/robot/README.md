# Người máy thử

Chạy TP-Arch trong một AutoCAD riêng bằng chuột + phím ảo ở nửa phải màn hình chính, hoặc chỗ người dùng nhường (`-Cho`), người dùng vẫn làm việc được; chụp ảnh, chấm đạt / không đạt. Vì sao và luật an toàn: `docs/adr/0034-ai-self-test-robot.md`.

```powershell
./tools/robot/thu-that.ps1 dat-do                       # build rồi chạy kich-ban/dat-do.txt
./tools/robot/thu-that.ps1 dat-do -SkipBuild             # dùng bản vừa build
./tools/robot/thu-that.ps1 dat-do -ThatChuot -WaitMinutes 120   # chuột thật (kéo thả trong bảng): chờ người dùng rời máy tối đa 2 giờ
./tools/robot/thu-that.ps1 dat-do -Dwg D:\Thu\A.dwg      # trên bản chép của A.dwg
./tools/robot/thu-that.ps1 dat-do -Cho duoi              # AutoCAD thử ở nửa dưới màn hình chính (màn hình dọc); nhớ trên máy cho các lần sau
```

`-Cho`: `phai` · `trai` · `tren` · `duoi` (nửa màn hình chính) hoặc `x,y,rộng,cao` (điểm ảnh, màn hình nào cũng được). Bảng của tool cũng nằm trong chỗ đó. Lần đầu trên máy mới: chỉ có một AutoCAD thì thêm
`-AcadVersion 2021`.

Mã thoát: 0 đạt hết · 1 có mục không đạt · 2 kịch bản / AutoCAD hỏng · 3 người dùng đang dùng máy.
Kết quả: `%LOCALAPPDATA%\TP-Arch\robot\<giờ>-<tên>\ketqua.md` + ảnh đánh số.

## Kịch bản

Mỗi dòng một bước; `#` ghi chú, `##` tên đoạn. Có dấu cách → để trong ngoặc kép.

| Bước | Việc |
| --- | --- |
| `lenh TPA_…` | gửi lệnh qua hàng đợi AutoCAD |
| `lam _.MOVE …` | như `lenh` rồi chờ xong hẳn: lệnh còn hỏi thêm thì Enter, chờ cả việc tool tự làm theo sau |
| `go chữ` · `phim ESC` · `giu SHIFT` / `nha SHIFT` | gõ chữ (phím chữ của lệnh viết thường: `go e`, robot gửi như người gõ; chữ hoa gửi dạng chữ, Enter ngay sau thì có thể mất) · bấm phím (`CTRL+Z`) · giữ / nhả |
| `re x,y` · `bam x,y` · `keo x,y x,y` | rê · bấm · quét khung chọn bằng hai lần bấm (toạ độ bản vẽ) |
| `vay x,y x,y …` | giữ chuột trái rê qua các điểm rồi nhả. Chuột ảo: AutoCAD nhận là khung chữ nhật từ chỗ nhấn tới chỗ nhả, không ra vùng khoanh tự do; chọn theo đa giác thì gõ `go _CP`, `bam` từng góc, Enter |
| `nut "nhãn"` · `re_nut "nhãn"` | bấm / rê lên nút theo chú thích, chữ, hoặc `#TenTrongXaml` |
| `nhap "nhãn" "chữ"` | gõ vào ô rồi Enter |
| `"nhãn[2]"` | ô / nút thứ hai trong các ô cùng nhãn (từ trên xuống), dùng ở mọi bước có nhãn |
| `keo_nut "ô" "ô đích" [trước\|sau] [tên ảnh]` | kéo ô trong bảng |
| `rung co` · `rung khong` | tay run: cứ Enter là chuột nhích một điểm ảnh, đúng lúc số vừa gõ đang tới lệnh |
| `cho 500` · `xong` · `bamgio` | chờ mili giây · chờ hết lệnh · bấm giờ tới lần `xong` kế tiếp (xem `giay`) |
| `anh tên` · `in <câu hỏi>` | chụp ảnh · in giá trị vào kết quả |
| `nho TEN <câu hỏi>` | nhớ giá trị, dùng lại bằng `$TEN` |
| `mong "điều đúng" <câu hỏi> <so sánh> <giá trị>` | chấm; tự hỏi lại tới 3 giây |
| `tudo "nhãn" tung\|het\|!bien [trừ lệnh nào] [lệnh vẽ lại] [dời bao xa]` | rà "tự do" (AGENTS mục 37): lần lượt MOVE, COPY, ROTATE, MIRROR, SCALE, STRETCH, đổi màu, đổi layer, ERASE + OOPS, ERASE + một Ctrl+Z, EXPLODE trên mỗi loại món một cái (`tung`), cả bản vẽ (`het`) hoặc bộ chọn trong biến LISP (`!bien`). Hình ngay sau lệnh phải giống hình khi tool chạy xong; Ctrl+Z một lần phải về như trước. Có lệnh vẽ lại (vd. `TPA_THU_VE_LUOI`) → bắt tool vẽ lại thêm lần nữa, hình vẫn phải y nguyên. `dời bao xa` = `x,y` của MOVE / COPY (mặc định `1370,730`): món to như cả bức tường thì đặt xa hẳn, không thì bản chép đè lên bản gốc. Bỏ trống ô giữa thì ghi `""` |
| `kem <tên>` | chạy kịch bản khác cùng thư mục tại chỗ này (hàm LISP, hình dùng chung; tên bắt đầu bằng `_` là mảnh dùng chung, không chạy riêng) |

Điểm: `x,y`, `cuoi.tam`, `cuoi.goc+500,0` (đối tượng mới nhất), `block:TEN.tam`.

Câu hỏi:
- đối tượng mới nhất: `vitri`, `goc`, `tyle`, `khung`, `block`, `thuoctinh:TAG`; nét có `thuoctinh:DAI` (chiều dài), `thuoctinh:KIN` (1 = khép kín). Thêm `@TEN` để hỏi block tên chứa TEN: `vitri@_CUA_`;
- đếm: `so:TEN` (tên block / loại, vd. `so:Line`), `lop:LAYER` (số đối tượng trên layer), `dailop:LAYER` (tổng chiều dài nét), `khunglop:LAYER` (khung bao cả layer);
- giao diện: `nut:NHÃN` (số nút đang thấy), `chu:NHÃN`, `dong` (dòng lệnh, không gồm lời nhắc đang chờ), `chon` (số đối tượng đang chọn), `bang`;
- khác: `bien:TEN`, `giay` (số giây từ `bamgio` tới `xong`), `file:*.dwg` (trong thư mục giả), `tatca`, `robot` (trạng thái chuột ảo, để dò lỗi robot).

So sánh: `=` (sai số 0,01) · `~` (5 mm) · `!=` · `>=` · `<=` · `co` · `khong`.

Lưu ý:
- Phóng hình trước khi bấm: bấm trúng nét cần đúng khoảng 3 điểm ảnh. `cuoi` là đối tượng tạo SAU CÙNG, có thể là nét phụ; muốn chắc thì dùng `block:TEN`.
- Bấm vào khoảng trống giữa hình (tâm bồn cầu, trong cung cửa) thì AutoCAD không chọn được gì: bấm lên nét. Khung `_C` cũng phải cắt qua nét.
- Điểm bấm lệch tới 2 điểm ảnh so với toạ độ ghi: so chiều dài / vị trí thì chừa sai số, hoặc phóng gần hơn.
- Ctrl+Z bỏ chọn nên bảng nhỏ đóng (như AutoCAD): muốn sửa tiếp thì bấm chọn lại.
- Lệnh để lại đối tượng đang chọn (Triển khai phòng…): `phim ESC` trước khi gửi `_.MOVE _C …`, không thì AutoCAD dời luôn đối tượng đó.
- Ô vuông chọn của AutoCAD theo cài đặt của người dùng (có máy to 9 điểm ảnh mỗi bên): hai nét gần nhau hơn thế thì AutoCAD lấy nét vẽ SAU. `_.ZOOM _W` lại gần rồi mới `bam`.
- Bảng (AutoCAD Table) không nhận MỘT cú bấm của chuột ảo, AutoCAD coi là bấm chỗ trống: `bam` hai lần cùng một chỗ = chọn cả bảng, `bam` lần thứ ba trong một ô = chọn ô đó. Chèn, xóa hàng cột thì khỏi bấm: `lam _.EditTableCell 9000,8130 B3 _O _BE _Q` (điểm nào trong bảng cũng được, rồi tên ô; `_BE` dưới, `_AB` trên, `_LE`, `_RI` hai bên, `_RO`, `_CO` xóa).
- Khung nhìn hẹp (bảng khác của người dùng chiếm chỗ) thì một điểm ảnh ứng với nhiều mm: số tính từ con trỏ sẽ tròn khác đi. Cần đúng toạ độ thì `go x,y`. Đừng `bam` sát mép phải khung nhìn: ở đó có thanh điều hướng của AutoCAD. Điểm nằm sát mép hay ngoài khung nhìn thì cú bấm mất, lệnh vẫn chờ: chừa mép ít nhất 10 điểm ảnh.
- Tắt ép AutoCAD khi nó đang mở một tệp bản vẽ thì lần mở AutoCAD kế tiếp (có khi là của người dùng) hiện hộp "Drawing Recovery" rồi đứng chờ: người máy đóng bản vẽ thử, không lưu, trước khi tắt; lượt nào bị ngắt ngang thì lượt sau tự bấm đóng hộp đó và ghi một dòng vào kết quả.
- AutoCAD thử có lúc tự nhảy lên trước rồi bị trả về sau; từ đó nó có thể bỏ ngoài tai chuột ảo. Người máy tự đánh thức nó và rê lại tới khi lệnh thấy con trỏ, không phải thêm `cho` vào kịch bản. Ngay trước mỗi cú bấm nó xem lại lần nữa: cửa sổ vừa nhảy lên thì trả chỗ rồi mới bấm.
- Đo hình phức tạp hơn các câu hỏi có sẵn: viết hàm LISP trong kịch bản, in một dòng rồi chấm bằng `dong co` (mẫu: `kiem` trong `len-theo-cua.txt`).
- Ctrl+Z lùi cả REGEN, ZOOM, lệnh vừa bấm ESC: đừng để ngay trước bước thử Ctrl+Z. Sửa bản vẽ bằng LISP `(command …)` thì Ctrl+Z lùi từng bước: chỗ thử Ctrl+Z phải gõ lệnh thật.
- Hỏi `dong` xem mấy dòng lệnh gần nhất: chữ ở bước trước vẫn còn đó. Hàm đo in kèm một nhãn riêng (`(mon "dam2" …)`) rồi chấm theo nhãn.
- `dong` chỉ thấy 12 dòng lệnh gần nhất: đặt `mong … dong` ngay sau lệnh cần chấm.
- Thử nhiều bước rồi quay lại: `lam _.UNDO _M` trước, `lam _.UNDO _B` sau, đừng đếm số lần U.
- Kéo bằng chuột thì chỗ thả lệch vài mm: `kem _luoi` rồi `lam (setq tron 50)` để số in ra làm tròn tới 50.
- Lớp trát dày 15 mm: phóng tới dưới 2 mm một điểm ảnh mới bấm tách được khỏi nét tường. Bắt đầu kéo khung `keo` cách nét xa hơn ô vuông chọn (tới 9 điểm ảnh), không thì AutoCAD hiểu là bấm vào nét đó.
- Đang kéo tay nắm GIỮA CẠNH thì gõ khoảng dời: `go @100,0` (gõ toạ độ tuyệt đối là sai). Kéo tay nắm Ở ĐỈNH thì dấu @ bị ô số của AutoCAD nuốt mất: phóng thật gần rồi `bam` chỗ thả.
- Không dùng CUTCLIP / PASTECLIP: bảng tạm của Windows là của người dùng.
- AutoCAD bỏ qua chuột ảo tới khi cửa sổ của nó được kích hoạt một lần (mở máy lúc người dùng đang ở ứng dụng khác thì Windows không cho lên trước). Robot tự đánh thức bằng tin nhắn gửi trong chính AutoCAD thử, không đụng cửa sổ của người dùng.
- Người dùng đang gõ, giữ Ctrl / Shift hay bật Caps Lock ở ứng dụng khác thì lượt thử vẫn đúng: mỗi phím ảo mang theo trạng thái phím của kịch bản, đặt lại đúng lúc AutoCAD nhận phím.
- Dòng lệnh của AutoCAD có lúc giữ con trỏ gõ chữ (nhất là sau khi được đánh thức): phím ảo vẫn đi vào bản vẽ. Chỉ ô gõ của bảng TP-Arch mới nhận phím riêng.
- Cách thật: tắt bộ gõ tiếng Việt, không thì chữ gõ vào bị đổi.
- Chép kết quả vào PR: chỉ dòng ĐẠT / KHÔNG ĐẠT, không chép bảng `in` (có thể có tên dự án, đường dẫn).

Mỗi chức năng mới viết kèm một kịch bản: đường chính, Esc giữa chừng, Ctrl+Z một lần, MOVE rồi đồng bộ.

## Kịch bản đang có

| Tên | Thử gì | Mục F |
| --- | --- | --- |
| `dat-do` | lấy mẫu từ bản vẽ, dời bằng tay nắm giữa | 2125, 2141, 2143 |
| `dat-do-hut` | hút tường, góc, xoay, lật, gõ số | 2071, 2074–2076 |
| `dat-do-thu-vien` | phòng, chủ đề, tìm không dấu, áp cho món khác | 2087, 2089, 2099, 2100 |
| `dat-cua` | cửa trên hai nét CAD, ở chỗ trống, tường vẽ qua | 2051, 2052, 2055, 2061–2063 |
| `dat-cua-tuong` | hút nách, lật, Tab ba ô, W hai mép | 2040–2046, 2050 |
| `cua-net-cad` | polyline kín, tường có trát, MOVE, COPY, xóa ngược thứ tự | 2053, 2054, 2056, 2057 |
| `chi-tran` | vẽ, lật, sửa bằng bảng, MOVE, COPY, xóa | 1979–1981, 1986, 1987, 1989, 1990 |
| `len-tuong` | quanh phòng hở cửa, Liền / Cắt cửa, nhớ cách vẽ | 2021, 2022, 2024, 2025, 2028 |
| `phong-net-cad` | phòng nét CAD có cửa: chỉ trần, len, tag; chỉ / len vẽ trước tag; COPY cả phòng; triển khai | 2147–2151 |
| `len-theo-cua` | dời, đổi rộng, xóa, thêm cửa: len theo; Ctrl+Z một lần; đầu len kéo tay giữ nguyên | 2153, 2154, 2156 |
| `len-theo-cua-2` | cửa trên nét CAD, chép cả phòng, len Liền, phòng đã triển khai | 2155–2157 |
| `len-theo-cua-3` | tường chung hai phòng, cửa sát góc phòng, hai cửa sát nhau, Enter lặp lại MOVE | 2158 |
| `cua-roi-tuong` | dời sang tường khác, đè cửa khác, quá đầu tường, kéo ra ngoài, xoay, COPY: vẫn là cửa, tự gắn lại | 2159–2164 |
| `cua-roi-tuong-2` | cửa sổ, SCALE quá chỗ, dời mảnh tường cạnh cửa, OOPS, cắt ra file rồi chèn lại, cửa trên nét CAD | 2165, 2166 |
| `keo-cua` | kéo cửa bằng tay nắm: trượt dọc tường, sát cửa bên cạnh, sang tường khác, ra chỗ trống rồi vào lại, Esc giữa chừng | 2167–2171 |
| `trien-khai-phong` | hai lần bấm ra mặt bằng + 4 mặt cắt (đo giây), dời một mặt cắt, dời cửa rồi tự cập nhật | 1995, 2029 |
| `thiet-lap-bo` | bảng Thiết lập bộ: tắt / bật ô, đổi tên, đổi chỗ tên, đổi rộng cửa, Ctrl+Z một lần | 2172–2175, 2177 |
| `tab-cong-cu` | đi hết các tab, ba giao diện, hiện / ẩn tên tab, bấm nút = chạy lệnh, thu nhóm, khung tên dự án, chọn kiểu trên bảng nhỏ, C / D / M đổi hình rồi lệnh sau vẽ tiếp | 2181–2186, 2190, 2328–2332 |
| `mat-bang-noi-dung` | mặt bằng lát sàn, trần, nội thất từ nút trên tab; đổi nội dung trong lệnh | 2187 |
| `the-mau` | lưu mẫu phòng, nhân bản, xóa, hoàn tác, triển khai theo mẫu; mẫu dự án | 2188, 2189 |
| `tuong-khep-goc` | vẽ tường về điểm đầu, hụt 60, chừa lối 1000, kéo đầu tường về điểm đầu | 2178–2180 |
| `ve-mat-cat` | vẽ sàn, dầm, tường, cột trên mặt cắt; tự chạm, tự treo; Tab gõ số; Esc, U | 2191–2195 |
| `ve-mat-cat-2` | tường trước sàn sau, sàn trên nét CAD, N Từ nét, dầm nhìn dọc, mặt đứng | 2196, 2201, 2202 |
| `mat-bang-cau-kien` | mặt bằng như cũ: tường, sàn, dầm, cột, tường từ nét như cũ; M / C / D đổi hình giữa lệnh; dời dầm thì giữ | 2191, 2202 |
| `ve-mat-cat-3` | đổi hình giữa lệnh, sàn giật cấp, điểm bắt giữ đúng, bản vẽ 20 000 nét, giao diện sáng | 2192, 2193, 2202 |
| `sua-mat-cat` | gõ số trên hình bảng nhỏ; MOVE, grip, ROTATE, MIRROR, SCALE, STRETCH, đổi màu / layer | 2197, 2198 |
| `sua-mat-cat-2` | ERASE, OOPS, Ctrl+Z một lần, EXPLODE, BREAK, chép riêng nét viền, dời riêng hatch / lớp trát | 2199, 2200 |
| `sua-mat-cat-3` | ô kiểu, cao, Tự chạm, nét thấy, vật liệu, tỷ lệ, chọn lẫn nhiều loại, xóa, Bảng kiểu rồi vẽ tiếp | 2197 |
| `cua-mat-cat` | cửa đi, cửa sổ trên tường mặt cắt: một lần bấm, cao đáy từ sàn, tường tự hở, lanh tô, vữa bọc; bật / tắt lanh tô, gõ cao, U | 2203, 2204, 2206 |
| `cua-mat-cat-2` | hốc trên mặt cắt: miệng theo con trỏ, Đổi phía, sâu, hai hốc đối lưng, Tab gõ cao đáy, Esc | 2205, 2206 |
| `cua-mat-cat-3` | cửa, cửa sổ, hốc trên mặt đứng; ô kiểu trên tab đổi giữa lệnh; đổi rộng; M / C / D | 2211, 2212 |
| `sua-cua-mat-cat` | bảng nhỏ: cao, cao đáy, lanh tô, khung, đổi mã, xóa, sâu hốc, đổi phía; Ctrl+Z một lần | 2207 |
| `sua-cua-mat-cat-2` | MOVE dọc tường, sang tường khác, ra ngoài rồi vào lại, COPY, ERASE, OOPS | 2208, 2209 |
| `sua-cua-mat-cat-3` | cả cụm tường + cửa: MOVE, MIRROR, ROTATE, SCALE; sửa bản lật thì bản gốc để yên | 2210 |
| `sua-cua-mat-cat-4` | cửa trước tường sau, sàn vẽ sau, N Từ nét, đổi bề dày tường đang có cửa | 2206, 2207 |
| `sua-cua-mat-cat-5` | tay nắm, STRETCH, hai cửa sổ dời cùng lúc, đổi màu, xóa riêng lanh tô, EXPLODE | 2208, 2210 |
| `than-cua` | bấm vào kính là cả cửa: MOVE, COPY, DEL, OOPS; dời ngang trong tường, ba nút chỗ trong tường; Ctrl+Z một lần | 2213, 2214 |
| `than-cua-2` | ra ngoài tường, ROTATE, MIRROR, SCALE, tay nắm, vào lại, đổi màu, EXPLODE riêng thân | 2213, 2217 |
| `go-so-rung-tay` | gõ toạ độ mà chuột nhích đúng lúc Enter: số giữ đúng; rê tay thì vẫn nắn | 2333 |
| `mau-cua-mat-cat` | quét mẫu ở cửa mặt bằng: cửa đang có đổi theo; V, ba nút, mẫu mặt đứng | 2215, 2217 |
| `mau-cua-mat-cat-2` | thêm nét trong Block Editor: khối mặc định giữ nét đó cho cửa vẽ sau; khối mẫu thì cửa cùng mã đổi theo, kể cả khác cỡ | 2216 |
| `chi-len-mat-cat` | chỉ trần, len trên mặt cắt: một lần bấm cả phòng, góc sát tường, giữa bề dày tường, bấm lại không trùng, đổi đầu và cao trên bảng nhỏ, phòng chỉ có nét CAD | 2218, 2219, 2221 |
| `chi-len-mat-dung` | len dừng ở má cửa, Liền, đầu cụt nhớ lần sau; chỉ chạy suốt trên cửa; đổi hình trong lệnh | 2220, 2221 |
| `do-mat-cat` | đồ trên mặt cắt: đứng trên sàn, sát tường, sát món bên cạnh, mặt bên quay lưng vào tường, gõ số trên dim, cách sàn, đổi Bằng · Đứng · Bên trong lệnh | 2222–2224 |
| `do-mat-dung` | đồ trên mặt đứng: dừng sát má cửa, lấy mẫu từ hình có sẵn, block thường (ô Cao = cao của hình), nhớ mặt riêng từng hình | 2225 |
| `sua-do-mat-cat` | sửa món trên mặt cắt: đổi rộng giữ cạnh sát tường, đổi mặt, đổi cao, MOVE giữ đúng chỗ thả, áp cho món cùng loại | 2226 |
| `sua-do-mat-cat-2` | ô Cách sàn ghi số đo thật, tay nắm giữa sang phòng khác (món đứng sàn, món treo), đổi món, áp từ mặt bằng sang hình trên mặt cắt, bảng đồ chỉ đếm mặt bằng | 2226, 2227 |
| `tran-mat-cat` | trần trên mặt cắt: giật cấp một lần bấm, khe rèm và khe LED thêm vào trần đang có, khe tự nông lại dưới sàn, U, Ctrl+Z một lần | 2228, 2229 |
| `tran-mat-cat-2` | F gờ hắt, R giữa thấp, Tab gõ số, gõ cao trần, tắt khung xương, nhớ lựa chọn, bấm hai đầu ở chỗ trống, N Từ nét | 2230 |
| `tran-mat-dung` | trần trên mặt đứng, phòng chỉ có nét CAD, C / D đổi hình trong lệnh, chỉ trần chạy ngay dưới trần, mặt bằng vẫn là cách vẽ cũ | 2234 |
| `sua-tran-mat-cat` | bảng nhỏ: gõ số trên hình, gờ hắt, khung xương, thêm / bỏ từng khe, lật, giữa thấp, khít hai tường, NÂNG CAO, xóa; Ctrl+Z từng bước | 2231 |
| `sua-tran-mat-cat-2` | dời riêng nét bao, tay nắm, STRETCH, đổi màu và xóa riêng một mảng ty treo, ERASE, OOPS | 2232 |
| `sua-tran-mat-cat-3` | cả cụm: MOVE sang phòng bên, COPY, chép riêng nét bao, MIRROR, ROTATE, SCALE, EXPLODE; gõ số sau khi lật, xoay | 2232 |
| `sua-tran-mat-cat-4` | hình tự do: trần dốc, thêm đỉnh, cong một cạnh; dời, chép, OOPS; bấm ô hình là dựng lại | 2233 |
| `sua-tran-mat-cat-5` | trần vòm: khung xương, ty treo cong theo; dời, chép, lật, vòm chạm sàn; công cụ trần nhắc dựng lại; N Từ nét với đường kín cong, LINE xiên, ARC | 2233, 2235 |
| `thiet-lap-bo-2` | như trên ở tầng có lưới trục (tường mặt cắt trong block): lấy tên của mặt cắt đang tắt, cao trần, Vẽ lại một lần, sửa chữ trên ký hiệu | 2173–2177 |
| `tu-do-luoi` · `-2` · `-3` | lưới trục: từng nét, từng bóng, rồi cả lưới qua mọi lệnh sửa của AutoCAD; tool vẽ lại vẫn y nguyên | 2236–2238, 2240 |
| `tu-do-luoi-4` | lưới Đồng bộ ở hai chỗ: sửa một chỗ chỗ kia theo, bóng chỉ đổi đúng món, lật một chỗ thì tách ra | 2236, 2241 |
| `tu-do-luoi-5` | sửa nối tiếp: dời, xóa, tô màu, bảng nhỏ, cắt dán, chép, BREAK, JOIN, EXPLODE | 2237–2241 |
| `tu-do-luoi-6` · `-7` | nét trục bị cắt thành nhiều khúc; tay nắm ở chỗ cắt, bảng nhỏ, JOIN | 2239 |
| `tu-do-luoi-8` | khối "Hệ trục" đang đóng: mọi lệnh sửa, EXPLODE, mở ra đóng lại | 2242 |
| `tu-do-luoi-9` | lưới khít có đường gãy; layer trục, ký hiệu đang khóa | 2243 |
| `tu-do-luoi-10` | kéo tay nắm thân, đầu trục, bóng bằng chuột; thu nhỏ cả lưới | 2236, 2237 |
| `tu-do-cos` · `-2` | trục cos: từng nét, từng ký hiệu; TRIM, BREAK, EXPLODE, xóa ký hiệu, OOPS | 2244 |
| `tu-do-cos-3` | trục cos: lật, xoay, phóng riêng nét hoặc cả bộ, cắt dán; rồi đổi mẫu, tỷ lệ, chép thêm tầng | 2245 |
| `tu-do-tuong` · `-2` · `-5` | một phòng có cửa, tên phòng: từng món rồi cả phòng qua mọi lệnh sửa của AutoCAD; `-5` là tường có lớp trát | 2246–2248 |
| `tu-do-tuong-3` | STRETCH, kéo góc, kéo cửa, kéo khúc tường giữa hai cửa | 2246, 2247 |
| `tu-do-tuong-4` | EXPLODE, đóng block tường / cửa, cắt hở, xóa nét trong, OOPS; màu, mẫu hatch, dim của người dùng | 2248–2250 |
| `tu-do-tuong-6` · `-9` | hai phòng chung vách: bấm vách rồi Delete, OOPS, chép, xoay chép; chép đè lên phòng cũ | 2249, 2251 |
| `tu-do-tuong-7` | BREAK rồi JOIN, TRIM, PEDIT, GROUP, sửa riêng hatch, tách một khúc của tường thẳng | 2248, 2250 |
| `tu-do-tuong-8` | layer hatch, cửa, tường đang khóa hoặc đóng băng; cửa trên nét CAD bị tách | 2252 |
| `tu-do-tuong-10` | phòng trát có hai cửa: dời, xóa, tách riêng một nét trát; OOPS; kéo xiên góc má cửa | 2256 |
| `tu-do-tuong-11` | nét tường, nét trát người dùng cắt hở, kéo một góc, xóa nét trong; rồi sửa tường khác của nhà: chỗ sửa tay còn nguyên | 2261 |
| `tu-do-tuong-12` | phòng trát có hai cửa: kéo xiên một má, hai má, kéo lấn vào cửa | 2262 |
| `tu-do-tuong-13` · `-14` | hai phòng chung vách: chép sát, lật, kéo tới, vẽ theo mép; cửa ở vách; xóa, OOPS, chép riêng, gõ dim từng phòng | 2257–2259 |
| `tu-do-tuong-15` | tắt "Trim giao: Tự động": chép sát, chép đè, vẽ đè; bật lại | 2260 |
| `tu-do-tuong-16` | cửa có layer, màu, nhóm riêng: kéo tường, phóng, chép, cắt dán, rời tường, xóa phòng, tách tường, nổ hết tường, đổi rộng | 2263 |
| `tu-do-tuong-17` | người dùng đổi khối cửa thành block động, tô đỏ: vẽ lại, dời dọc tường, kéo ra khỏi tường, đưa về | 2263 |
| `tu-do-tuong-18` | xóa một tường trong vòng bốn tường (không cửa, có cửa): đầu hai tường bên cạnh đúng chỗ ngay; OOPS, một Ctrl+Z | 2249 |
| `tu-do-ten-phong` · `-2` | tên phòng, cos: dời, xoay, phóng, chép, xóa, OOPS, EXPLODE, cắt dán; phòng trên nét CAD | 2253, 2254 |
| `tu-do-dien-tich` | kéo, xóa, thêm vách: diện tích phòng cạnh đó đổi theo, một lần Ctrl+Z về như cũ | 2255 |
| `tu-do-cau-kien` | cột, dầm, sàn: từng lệnh AutoCAD (`tudo`) rồi ⟳, hình phải y nguyên | 2264–2270 |
| `tu-do-cau-kien-2` | cột trong tường, dầm chữ T: xóa, OOPS, dời, chép, cắt ra file, EXPLODE, mở khối, cắt dán | 2264, 2266, 2267 |
| `tu-do-cau-kien-3` | kéo cột, dầm, sàn bằng STRETCH và tay nắm; hủy giữa chừng | 2265, 2267, 2268 |
| `tu-do-cau-kien-4` | thêm nét trong khối dầm, sàn cạnh cong, layer + màu riêng | 2269, 2270 |
| `tach-gop-tuong` | tách phòng thành bốn tường, dời cửa qua lại, gộp lại | 2271 |
| `chon-nhieu-tuong` | bấm lần lượt, quét khung, giữ chuột kéo khung nhiều tường chung một nét: bảng nhỏ, Delete, ERASE, đổi kiểu, lệnh xóa (CP, Shift + quét) / gộp / sửa của tool | 2272 |
| `chon-nhieu-tuong-2` | như trên với tường có lớp trát, khung nhỏ lọt trong thân tường, khung chỉ trúng nét trát, hai nhà đứng cạnh nhau | 2272 |
| `chon-nhieu-tuong-3` | bấm / quét trúng mẫu tô trong thân tường rồi Delete: đúng tường đó mất, mẫu tô tường khác giữ màu và mẫu riêng; xóa cửa ngay sau đó; OOPS; xóa riêng mẫu tô; Select Similar | 2272 |
| `chon-nhieu-tuong-4` | chip "Chỉ chọn" sau khi quét hai tường và cửa; tường nằm trong nhóm (GROUP); Ctrl + A sau khi bấm một tường | 2272 |
| `tu-do-khoi` | khối Tường, khối Vật dụng đang đóng: dời, xoay, lật, phóng, chép, cắt dán, EXPLODE; mở ra thì đúng chỗ đang thấy | 2273, 2274 |
| `tu-do-khoi-2` | như trên có bảng thống kê tường: xóa, OOPS, EXPLODE rồi xóa một tường, EXPLODE bản chép, kéo méo | 2274, 2275 |
| `tu-do-khoi-3` | bộ triển khai phòng đang có: dời riêng khối Tường, xoay / lật / dời cả mặt bằng, hình trong bộ vẫn đúng phòng | 2276 |
| `tu-do-chi-tran` | chỉ trần cả phòng: dời, xóa, tô màu riêng một nét; phóng, lật, nổ, chép, cắt dán cả dải hoặc riêng mép | 2279, 2281 |
| `tu-do-chi-tran-2` | chỉ trần hở: TRIM thẳng, TRIM chéo, BREAK rồi JOIN, STRETCH một đầu, kéo góc, đảo chiều | 2280 |
| `tu-do-chi-tran-3` | bấm một nét là cả dải: Delete, MOVE, Shift + bấm, quét khung, tay nắm; bấm cùng một tường | 2278, 2280 |
| `tu-do-chi-mat-cat` | dải chỉ trên mặt cắt: dời, xoay, lật, phóng, kéo, cắt, chép, bẻ gãy, nổ; nét tường phía sau che, hiện đúng | 2282 |
| `tu-do-tag-tuong` | tag tường: mọi lệnh AutoCAD rồi ⟳; dời, xoay, gõ chữ, xóa; kéo dài phòng, dời cả phòng, hoàn tác, bấm Tag tường lại | 2284 |
| `tu-do-tag-tuong-2` | tag tường: đổi kiểu tường, chép thêm tag, lật, gõ chữ dài, đổi màu | 2285 |
| `tu-do-tag-tuong-3` | tag tường: tách tường, xóa một tường, lật và chép cả mặt bằng | 2286 |
| `tu-do-tag-tuong-4` | tag tường: cắt ngang tường, đóng mở khối tầng, xóa lưới rồi vẽ lại | 2286 |
| `tu-do-ten-cos` | tên bản vẽ, ký hiệu cos: mọi lệnh AutoCAD rồi ⟳; cos phóng, lật, gõ số; tạo lại bảng tầng | 2287, 2290 |
| `tu-do-ten-cos-2` | tên bản vẽ dời tay đi theo lưới, dời cả mặt bằng, hoàn tác; mở khối cos vẽ thêm; đổi tỷ lệ | 2288, 2289 |
| `tu-do-bang` | bảng thống kê: chèn, xóa hàng cột, đổi cỡ, màu, nét, gộp ô; tường thêm kiểu mới thì bảng thêm dòng | 2291 |
| `tu-do-bang-2` | bảng phòng: gõ tên, số, sàn trong ô; gõ đè số tính sẵn, công thức, ô trống | 2293, 2294 |
| `tu-do-bang-3` | cả bảng: mọi lệnh AutoCAD; ba bảng chép, xoay, phóng, lật cùng theo mô hình; EXPLODE, OOPS | 2295 |
| `tu-do-bang-4` | mini panel của bảng: ẩn, hiện cột và dòng, lấy lại chữ của tool, Ctrl+Z | 2292, 2293 |
| `tu-do-bang-5` | dòng TỔNG cộng số bạn gõ; chèn hàng, cột sát mép; gộp ô rồi tách; tự tay xóa cột đầu | 2297 |
| `tu-do-bang-6` | bảng chỉ trần, len: gõ đơn giá, mã nhà cung cấp trong ô → hai bảng cùng theo | 2297 |
| `tu-do-bang-7` | ô gộp đi theo hàng, cột của nó: đổi chỗ, thêm phòng, ẩn cột rồi hiện lại; gộp dòng TỔNG | 2298 |
| `mat-cat-tuong` | mặt cắt, mặt đứng công trình, 3D có đủ tường; tách thành bốn tường, kéo dài phòng rồi ⟳ | 2299–2301 |
| `tu-do-mat-cat` | đường cắt: dời, xoay, lật, phóng, gõ chữ, chép cả cặp, kéo ra chỗ trống → mặt cắt vẽ lại ngay | 2302, 2305, 2306, 2309 |
| `tu-do-mat-cat-2` | kéo đầu, kéo giữa, kéo chỗ gãy bằng tay nắm, STRETCH: tường trong hình đứng yên trên giấy | 2303 |
| `tu-do-mat-cat-3` | mở khối khung mặt cắt, đường cắt mà sửa tay: nét thêm, nét xóa, nét tô màu còn nguyên qua mọi lần vẽ lại | 2307 |
| `tu-do-mat-cat-4` | sửa, chép riêng khung hoặc đường cắt; ba cặp trong một lệnh; màu, layer, ERASE, OOPS, EXPLODE | 2306, 2308 |
| `tu-do-mat-cat-5` | mặt cắt theo mặt bằng đã quét: dời, chép cả nhà cùng đường cắt | 2309 |
| `tu-do-mat-cat-6` | dời, xoay, lật, phóng, chép cả bản vẽ có mặt cắt, trích đoạn | 2309 |
| `tu-do-mat-cat-7` | ký hiệu cắt là khối động riêng của công ty: đổi qua lại với ký hiệu của tool, dời, kéo dài, lật, gõ chữ → mặt cắt theo | 2302, 2303 |
| `tu-do-trich-doan` | vùng trích: kéo góc, cạnh, dời, lật, phóng, xoay, gõ tên, chép → trích đoạn theo ngay | 2304, 2305 |
| `bang-khung-nhin` | bảng nhỏ "Khung nhìn" của mặt cắt: gõ chữ, chiều dài trên hình, tỷ lệ, bật tắt lớp, lật, đến hình và về, xóa cả cặp | 2310–2312 |
| `bang-khung-nhin-2` | vẽ xong bảng mở sẵn, áp cho mặt cắt khác bằng nút, chọn hai hình, tên riêng, chữ gõ tay, vẽ lại đường cắt đã xóa | 2310, 2313–2315 |
| `bang-khung-nhin-3` | vẽ lại từ đầu, vẽ hình đã xóa, Esc giữa chừng; bảng của vùng trích, trích đoạn | 2314–2316 |
| `bang-khung-nhin-4` | mặt cắt theo mặt bằng đã quét (bật tắt tầng), mặt đứng, chọn lẫn thứ khác thì không mở bảng | 2316 |
| `bang-khung-nhin-5` | đường cắt bằng khối động của công ty: gõ dài, gõ chữ, lật, xóa từ bảng nhỏ | 2311, 2312 |
| `bang-ky-hieu-cua` | bảng nhỏ Ký hiệu cửa: đổi tỷ lệ, ẩn dòng chỉ cái đang chọn, nút áp cho cái khác, xóa; mỗi lần một Ctrl+Z | 1585, 2107 |
