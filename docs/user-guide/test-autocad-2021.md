# Hướng dẫn test TP-Arch trên AutoCAD 2021 (P1)

Làm lần lượt từ A đến G. Bước nào ra kết quả khác với "Kết quả đúng" → dừng lại, gửi Claude kết quả / lỗi (mục G).

## A. Chuẩn bị (một lần)

1. Cài phần mềm (PowerShell):
   ```powershell
   winget install Microsoft.DotNet.SDK.8
   winget install Git.Git
   ```
   Đóng PowerShell, mở lại, kiểm tra: `dotnet --list-sdks` (có dòng `8.0.xxx`) và `git --version`.
2. Kiểm tra AutoCAD 2021 nằm ở `C:\Program Files\Autodesk\AutoCAD 2021\` (có `acad.exe`, `accoremgd.dll`).
3. Mở PowerShell trong thư mục dự án và cho phép chạy script trong cửa sổ này:
   ```powershell
   cd "D:\Vide code\TP-Arch"
   Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
   ```
   (Mỗi lần mở PowerShell mới phải chạy lại dòng `Set-ExecutionPolicy` này.)
4. Cài cấu hình Claude Code + tạo git:
   ```powershell
   .\setup\install-claude-config.ps1
   git init
   git add .
   git commit -m "P0 + P1: khung TP-Arch, tab Cài đặt, Shop Tường"
   ```
5. Chọn bản build mặc định là 2021: tạo file `AcadVersion.local.props` ở thư mục gốc dự án (Notepad → Save As, chọn
   "All files"), nội dung:
   ```xml
   <Project>
     <PropertyGroup>
       <AcadVersion>2021</AcadVersion>
       <!-- Chỉ thêm dòng dưới nếu AutoCAD 2021 KHÔNG cài ở C:\Program Files\Autodesk\AutoCAD 2021\ -->
       <!-- <AcadInstallDir>D:\Autodesk\AutoCAD 2021\</AcadInstallDir> -->
     </PropertyGroup>
   </Project>
   ```

## B. Test phần tính toán (không cần AutoCAD)

```powershell
dotnet test tests\TPArch.Core.Tests
```

Lần đầu mất 1–3 phút để tải thư viện (cần mạng). **Kết quả đúng:** dòng cuối `Passed! - Failed: 0, Passed: …`.

## C. Build bản cho AutoCAD 2021

AutoCAD phải ĐÓNG khi build (AutoCAD khóa file DLL đã nạp).

```powershell
.\tools\build.ps1 -AcadVersion 2021
```

**Kết quả đúng:** `Build succeeded` / `0 Error(s)`, và thư mục `artifacts\bin\Debug\acad2021\` có:
`TPArch.Plugin.dll`, `TPArch.Module.Settings.dll`, `TPArch.Module.Project.dll`, `TPArch.Module.Walls.dll`, `TPArch.Module.Components.dll`,
`TPArch.Module.Interior.dll`, `TPArch.Module.Sheets.dll`, `TPArch.Standards.dll`,
`TPArch.Core.dll`, `TPArch.Cad.AutoCAD.dll`, `TPArch.UI.dll`, thư mục `standards\`, file `load.scr`.

Có lỗi → lưu toàn bộ thông báo ra file rồi gửi file đó:
```powershell
.\tools\build.ps1 -AcadVersion 2021 *> build-log.txt
```

## D. Cho AutoCAD tin thư mục plugin (một lần)

1. Mở AutoCAD 2021 bình thường → gõ `OPTIONS` → tab **Files** → **Trusted Locations** → **Add…**
2. Chọn thư mục `D:\Vide code\TP-Arch\artifacts\bin`, rồi sửa đường dẫn thêm `\...` ở cuối:
   `D:\Vide code\TP-Arch\artifacts\bin\...` (gồm cả thư mục con) → OK → đóng AutoCAD.

Bỏ qua bước này thì mỗi lần nạp AutoCAD sẽ hỏi "Load / Do not load" — chọn **Load**.

## E. Mở AutoCAD và nạp TP-Arch

```powershell
.\tools\start-acad.ps1 -AcadVersion 2021
```

AutoCAD mở và tự chạy NETLOAD. Cách tay (nếu script không chạy): trong AutoCAD gõ `NETLOAD` → chọn
`artifacts\bin\Debug\acad2021\TPArch.Plugin.dll`.

**Kết quả đúng:** dòng lệnh hiện `TP-Arch 0.1.0 đã nạp 2 module. Gõ TPA_PALETTE để mở bảng công cụ.`

## F. Danh sách kiểm tra

Dùng một bản vẽ mới (`NEW`, mẫu acadiso.dwt, đơn vị mm).

| # | Làm gì | Kết quả đúng |
| --- | --- | --- |
| 1 | Gõ `TPA_DIAG` | Có dòng "Build cho: AutoCAD 2021–2024 (net48)", danh sách module có "Cài đặt" và "Shop Tường" |
| 2 | Gõ `TPA_PALETTE` | Bảng có các tab Shop Tường, Cài đặt, Tổng quan; ribbon có tab "TP-Arch" (panel Tường, Cài đặt) |
| 3 | Tab Cài đặt: đổi Tỷ lệ 1:50 → 100 | "Cao chữ" đổi 125 → 250; dòng trạng thái báo "Có thay đổi chưa lưu" |
| 4 | Bảng vật liệu: bấm đúp ô Hatch của "Gạch đất sét nung" → chọn mẫu khác; bảng Layer: bấm ô màu → chọn màu | Ô đổi đúng; hộp màu là hộp màu AutoCAD |
| 5 | Bấm **Lưu vào bản vẽ** | Dòng lệnh "đã lưu cài đặt vào bản vẽ"; gõ `LAYER` → có các layer TPA_* đúng màu |
| 6 | Tab Shop Tường: Bề dày 200, Vẽ từ **Tim**, bỏ chọn "Nhập trực tiếp chiều cao" | Dòng ghi chú "cao 3200 theo Cài đặt" (3600 − 0 − 400) |
| 7 | Bấm **Vẽ tường** → bấm 3–4 điểm | Khi bấm có hai mép tường màu xanh hiện trước; gõ `L` + Enter bỏ điểm cuối; Enter kết thúc |
| 8 | Xem tường vừa vẽ | Có 2 mép, nét tim ở giữa, nắp 2 đầu, hatch theo vật liệu, nét trát trái (hết) / phải; dòng lệnh "đã vẽ tường T dày 200, cao 3200, dài … m" |
| 9 | Vẽ tường lần nữa, bấm 4 điểm rồi gõ `D` + Enter | Tường kín, hatch chỉ nằm trong thân tường |
| 10 | Vẽ `RECTANG` 4000×3000 và một `LINE` → bấm **Line/pline → Tường** → chọn cả hai | "đã tạo 2 tường"; line / hình chữ nhật gốc vẫn còn |
| 11 | Bấm **Chọn tường Sửa** → chọn 2 tường | Tab hiện "Đang sửa 2 tường" (chữ vàng), thông số tường đầu nạp lên tab |
| 12 | Đổi Bề dày 110 → bấm **Cập nhật tường (lưu)** | Cả 2 tường dày 110; tên mỗi tường giữ nguyên; dòng "Đang sửa…" biến mất |
| 13 | Bấm **Ctrl+Z** một lần | Hai tường trở lại dày 200 (một bước UNDO) |
| 14 | `MOVE` / `ROTATE` / `MIRROR` một tường → Chọn tường Sửa → chọn nó → Cập nhật | Tường vẫn đúng chỗ mới, mép trái / phải không bị đảo |
| 15 | `COPY` một tường → sửa bản copy (dày khác) → Cập nhật | Chỉ bản copy đổi, tường gốc giữ nguyên |
| 16 | Tab Cài đặt: Cao độ sàn trên 3900 → Lưu → **Áp dụng lại cho tường** | "đã vẽ lại N tường"; Chọn tường Sửa một tường → ô cạnh "Nhập trực tiếp chiều cao" hiện 3500 |
| 17 | Bấm **Xóa tường** → chọn 1 tường | "đã xóa 1 tường" |
| 18 | Lưu bản vẽ, đóng AutoCAD, chạy lại bước E, mở lại bản vẽ | Tab Cài đặt báo "Đang dùng: cài đặt của bản vẽ" với tỷ lệ 100; Chọn tường Sửa vẫn nạp được thông số |
| 19 | Gõ `TPA_WALL_DRAW` rồi bấm ESC ngay | Không tạo gì, không báo lỗi |
| 20 | Trim giao (spec wall-joins.md): vẽ 2 tường dày 200 tim gặp nhau thành góc L | Góc liền: mép ngoài chạy thẳng tới góc, không có nét ngang ở chỗ nối, hatch không chồng |
| 21 | Vẽ tường dày 100 từ giữa một tường dày 200 đi ra (chữ T) | Mép tường dày 200 hở đúng 100 mm chỗ chân chữ T; tường 100 bắt đầu ở mặt tường 200 |
| 22 | Vẽ tường cắt ngang qua giữa một tường khác (chữ X) | Mép hai tường hở ở chỗ cắt; tường mỏng hơn không có hatch ở chỗ chồng |
| 23 | `MOVE` tường chữ T ra xa → bấm **Trim giao tường** → Enter (Tất cả) | Tường lớn liền mép lại; tường nhỏ có lại nắp đầu |
| 24 | **Trim giao tường** → `B` (Bỏ trim) → chọn một tường | Tường đó về đầu vuông, nét liền; tường bên cạnh liền mép |
| 25 | Bỏ tick "Tự trim giao khi vẽ / sửa / xóa tường" → vẽ chữ T | Không tự nối; bấm Trim giao tường thì nối |
| 26 | `MIRROR` một tường có cửa → Chọn tường Sửa → Cập nhật | Cửa nằm đúng chỗ ảnh đối xứng, bản lề lật theo |
| 27 | Không có lệnh nào, bấm chọn một tường | Tab Shop Tường hiện thông số tường đó + "Đang sửa 1 tường đang chọn (ESC = thôi)"; đổi Bề dày → Cập nhật tường → tường đổi |
| 28 | Chọn tường rồi bấm ESC | Dòng "Đang sửa…" mất, tab trở lại thông số trước khi chọn |
| 29 | Hàng nút nhanh → **Lưới trục** → trục dọc gõ `2x7000` Enter, trục ngang `2x4500` Enter → OK → bấm điểm gốc | Lưới 3 × 3 trục, bóng tên 1 2 3 / A B C hai đầu; ảnh xem trước giống bản vẽ |
| 30 | Bấm lại **Lưới trục** → đổi nhịp → Cập nhật lưới (không phải chọn lưới — lưới chung của công trình) | Lưới vẽ lại tại chỗ cũ |
| 31 | Bề dày chọn 200 → **Áp tường** → quét chọn lưới | "đã áp 12 tường dày 200 lên mặt bằng (giữa tim)"; nút chữ T / chữ thập liền mép, không chồng hatch |
| 32 | Áp tường lần nữa trên cùng lưới | "bỏ qua 12 đoạn đã có tường", không tạo trùng |
| 33 | Bấm chọn một tường áp từ lưới → nhóm 4: Khoảng lệch 100 → **◀ Lệch trái** → Cập nhật | Thân tường dời sang trái 100 so với trục; dòng chữ báo "lệch trái 100 mm" |
| 34 | Chọn tường vẽ từ mép trái dày 110 → Bề dày 200 → Cập nhật | Tim tường giữ nguyên, tường dày ra đều hai bên |
| 35 | Mở tab: chỉ còn MỘT tab Shop Tường (không còn MB Tường); hàng nút nhanh ở đầu; nhóm 2, 4, 6, 7 thu gọn lần đầu | Đúng như mô tả |
| 36 | Form lưới trục: bấm vào dòng trục 3 ở bảng trục dọc → gõ khoảng cách mới | Ảnh xem trước có dim từng nhịp + dim tổng; nhịp 2–3 và trục 3 sáng vàng; số trên dim đổi ngay khi gõ. Bấm bảng trục ngang → bảng dọc bỏ chọn |
| 37 | Mở palette | Tab **Công trình** đứng đầu, gọn: ô "Tầng đang vẽ", 1 Thông tin chung, 2 Tầng & cao độ (tóm tắt + nút ⚙), 3 Lưới trục chung (tóm tắt + nút ⚙) |
| 38 | Nhóm 2 → **⚙ Thiết lập tầng & cao độ…** | Bảng mở GIỮA màn hình: trái = gõ nhanh + bảng tầng, phải = hình mặt đứng lớn. Gõ nhanh cos 0, Nền −450, `3600 3x3300` Enter → Mái +13.500, Tầng 4…1, Nền −0.450; cột Cao tầng / Cao tường (Tầng 1: 3600 / 3200) |
| 39 | Trong bảng: bấm một dòng; đổi "Tầng 4" → "Tum"; chọn Tầng đang vẽ = Tầng 2 → **Lưu cao độ** | Dòng chọn sáng vàng trên hình; bảng đóng, dòng lệnh "đã lưu 6 tầng, đang vẽ Tầng 2"; tab hiện danh sách mới; đóng / mở bản vẽ vẫn còn |
| 40 | Tầng đang vẽ = Tầng 2 → tab Shop Tường → Vẽ tường | Dòng chiều cao báo "theo tầng đang vẽ Tầng 2"; tường mới chân +3.600, cao 3300 − 400 = 2900 |
| 41 | Nhóm 3 → **⚙ Thiết lập lưới trục…** khi đã có 2 lưới (COPY block lưới) → đổi nhịp → Cập nhật | Form mở giữa màn hình; cả 2 lưới vẽ lại, mỗi lưới giữ vị trí / góc riêng; ảnh lưới trên tab đổi theo |
| 42 | Tab Cài đặt → nhóm 3 | Không còn ô cao độ sàn / dầm, chỉ còn ghi chú "nằm ở tab Công trình" + chiều cao nhập tay |
| 43 | Gõ tên công trình (chưa lưu) rồi mở bảng tầng, OK | Tầng cập nhật; tên đang gõ KHÔNG mất (vẫn báo "Thông tin chung chưa lưu") → Lưu thông tin |
| 44 | Tab Công trình nhóm 4 → **▦ Mặt bằng tầng** → gõ `M` → bấm điểm gốc | Mỗi tầng một lưới + "MẶT BẰNG TẦNG n" gạch chân + "TL 1:50" dưới lưới + ▽ cos sàn ở ô đầu, xếp sang phải |
| 45 | Bấm chọn khung tên "MẶT BẰNG TẦNG 2" (không trong lệnh) | Dòng lệnh "tầng đang vẽ = Tầng 2"; ô Tầng đang vẽ trên tab đổi; Vẽ tường → tường chân +3.600 |
| 46 | **▽ Ghi cos** → bấm trong mặt bằng tầng 2 → gõ `L` −50 → bấm chỗ WC | Cos +3.600 rồi +3.550 (chữ trên nét ngang của ▽) |
| 47 | Thiết lập tầng: Tầng 2 cos 3900, đổi tên "Lửng" → Lưu cao độ | Tự cập nhật: tên "MẶT BẰNG LỬNG", cos +3.900 / +3.850; dòng lệnh "đã cập nhật … khung mặt bằng, … ký hiệu cos" |
| 48 | **⟳ Cập nhật tất cả** | Tường vẽ ở tầng 2 lên chân +3.900, cao 2600; tường tầng 1 không đổi (dù tầng đang vẽ là tầng khác) |
| 49 | MOVE lưới tầng 3 sang chỗ khác → Cập nhật tất cả | Khung tên tầng 3 dời theo lưới |
| 50 | Vẽ ký hiệu cos riêng (tam giác + ATTDEF tag COS) → **+ Tạo từ nét vẽ…** → chọn nét → điểm mũi → tên | Mọi cos trong bản vẽ đổi sang ký hiệu mới, chữ cos đúng; ô Ký hiệu cos hiện tên vừa tạo; file .dwg nằm trong %AppData%\TPArch\Symbols |
| 51 | Ô Ký hiệu cos chọn "Mẫu của tool" → Lưu | Mọi cos trở lại ▽ mẫu |
| 52 | Trên mặt bằng tầng 1 đã có tường + cửa: **⬚ Trích đoạn** → kéo khung quanh một phòng → tỷ lệ 25 → Enter (TĐ1) → bấm chỗ trống | Mặt bằng: khung chữ nhật + bóng "TĐ1". Bản phóng 4 lần: tường / cửa trong khung, bị CẮT gọn theo khung; trục đi qua phòng có bóng tên + dim số THẬT (vd. 3600, không phải 14400); "TRÍCH ĐOẠN TĐ1" + "TL 1:25" |
| 53 | Sửa tường trong phòng (dày 200 → 110) hoặc thêm cửa → **⟳ Cập nhật tất cả** | Trích đoạn vẽ lại đúng như mặt bằng mới |
| 54 | MOVE khung vùng TĐ1 sang phòng khác → Cập nhật tất cả | Trích đoạn hiện phòng mới |
| 55 | Sửa nhịp lưới trục (form lưới) → OK | Trích đoạn tự cập nhật: trục + dim theo nhịp mới |
| 56 | **⊟ Mặt cắt** → bấm 2 điểm cắt ngang qua mặt bằng (qua các trục 1–3) → bấm phía trên → Enter (A) → bấm chỗ trống | Mặt bằng: đường cắt, hai đầu đậm, mũi tên chỉ phía trên + chữ "A". Khung mặt cắt: vạch cos mọi tầng + ký hiệu cos + tên tầng bên phải; trục 1, 2, 3 bị cắt có bóng tên + dim số thật; dim cao tầng bên trái; "MẶT CẮT A-A" |
| 57 | Làm lại bước 56 nhưng bấm phía DƯỚI | Thứ tự trục trong khung lật lại (3, 2, 1 từ trái sang phải) |
| 58 | Thiết lập tầng: đổi cos Tầng 2 → Lưu cao độ | Khung mặt cắt tự cập nhật: vạch cos + dim cao tầng đúng số mới |
| 59 | ROTATE đường cắt 90° quanh tâm mặt bằng → ⟳ Cập nhật tất cả | Khung mặt cắt hiện các trục A, B (trục ngang) bị cắt |
| 60 | Mở palette (TPA_PALETTE) | MỘT khung: đầu khung (logo dầm–cột, TP-Arch, ⟳, ☾, nút gạt) + thanh icon dọc trái + trang tab có tên + mô tả. Icon từ trên xuống: Dự án, Trục & Cos │ Tường, Cửa, Cấu kiện, Nội thất │ Khung nhìn, Chú thích, Thống kê │ Xuất bản; đáy: Tiêu chuẩn, Trợ giúp |
| 61 | Rê chuột lên từng icon | Hiện tên; không còn ô mờ trong chặng DỰNG HÌNH, mở ra trang "SẮP CÓ" + danh sách việc sẽ làm |
| 62 | Bấm nút gạt (góc trên phải) | Thanh tên trượt ra ĐÈ lên nội dung, có tên chặng THIẾT LẬP / DỰNG HÌNH / BẢN VẼ / XUẤT BẢN; bấm một tên → mở tab + thanh thu lại; bấm ra ngoài / ESC → thu lại |
| 63 | Tab Trục & Cos: đổi tầng đang vẽ; sang tab Tường rồi quay lại | Giá trị giữ nguyên (trang không tạo lại) |
| 64 | Bấm ☾ | Cả palette chuyển sáng (nền trắng xám, nhấn cam đậm); bảng tầng / lưới / cửa mở sau đó cũng sáng; bấm lại → tối. Đóng / mở AutoCAD: nhớ chế độ + tab đang mở |
| 65 | Tab Tường / Cửa / Tiêu chuẩn / Trợ giúp | Tường: hàng nút Vẽ, Áp lên lưới, Line → Tường, Trim giao, Chọn sửa, ✔ Cập nhật + Thông số / Trát / Sửa tường. Cửa: Chèn / Sửa / Lật / Xóa + Thư viện cửa. Tiêu chuẩn = tab Cài đặt cũ. Trợ giúp = Tổng quan cũ |
| 66 | Bấm ⟳ ở đầu khung | Dòng lệnh chạy TPA_VIEW_UPDATE, TPA_WALL_REGEN, TPA_COMPONENT_REGEN, TPA_ROOM_UPDATE rồi TPA_SHEET_UPDATE |
| 67 | Tab Dự án: điền Tên công trình, Chủ đầu tư, Địa điểm, Đơn vị thiết kế, Người vẽ → Lưu thông tin | Lưu được; đóng / mở bản vẽ vẫn còn |
| 68 | Tab **Xuất bản** khi chưa có khung | Nút + Khung bản vẽ, Danh mục, Đánh số lại, In / PDF (mờ, "R7"); dòng hướng dẫn "Chưa có khung bản vẽ…" |
| 69 | **+ Khung bản vẽ** → tên "MẶT BẰNG TẦNG 1", Kiến trúc, A1 Ngang, 100 → Đặt khung → rê, bấm bao quanh mặt bằng tầng 1 | Bảng mở giữa màn hình, dòng "Khung trên Model: 84100 × 59400"; khi rê có bóng chữ nhật theo chuột (chuột ở tâm). Sau khi bấm: viền giấy + khung trong đậm + khung tên góc phải dưới có đủ chữ từ tab Dự án, SỐ HIỆU KT-01, TỶ LỆ 1:100, NGÀY hôm nay |
| 70 | Tạo thêm 2 khung (Mặt bằng tầng 2 — Kiến trúc; Bố trí nội thất T1 — Nội thất) | Tab chia nhóm KIẾN TRÚC (KT-01, KT-02) và NỘI THẤT (NT-01); mỗi dòng có khổ · tỷ lệ |
| 71 | Thu nhỏ màn hình / sang layout → bấm dòng KT-02 trên tab | Về Model, màn hình zoom vừa đúng khung KT-02 (có lề nhỏ); số KT-02 tô cam + vạch nhấn bên trái |
| 72 | Trên bản vẽ bấm chọn khung KT-01 | Dòng KT-01 trên tab sáng lên |
| 73 | Rê chuột lên dòng KT-02 → ↑ | KT-02 thành KT-01 và ngược lại (cả trên tab và trong khung tên) |
| 74 | Nhấp đúp dòng NT-01 (hoặc ✎) → đổi khổ A2, nhóm Kiến trúc → Lưu | Khung nhỏ lại (giữ góc trái dưới), chuyển sang nhóm KIẾN TRÚC thành KT-03; nhóm NỘI THẤT biến mất |
| 75 | **▤ Danh mục** → bấm một điểm trong khung KT-01 | Bảng STT / SỐ HIỆU / TÊN BẢN VẼ / KHỔ / TỶ LỆ đủ 3 bản vẽ, cỡ chữ theo tỷ lệ 1:100 |
| 76 | ERASE khung KT-02 → **# Đánh số lại** | Tab còn 2 dòng KT-01, KT-02; bảng danh mục còn 2 dòng |
| 77 | Tab Dự án: đổi Người vẽ → Lưu → bấm ⟳ ở đầu palette | Mọi khung tên đổi Người vẽ; dòng lệnh có TPA_SHEET_UPDATE |
| 78 | UNDO sau bước 73 | Thứ tự + số hiệu về như trước; tab cập nhật theo |
| 79 | Bản vẽ mới → tab **Tường** | Nhóm "Kiểu tường" có T100, T110, T200, T220 (mã + "dày … · mô tả"); kiểu chọn sẵn có vạch cam; KHÔNG còn nhóm Thông số / Trát / Đặt tường / Sửa tường (từ R2b) |
| 80 | Chọn T220 → **Vẽ tường** 2 đoạn | Tường dày 220, trát trong bên trái, ngoài bên phải (Thống kê / dòng lệnh "dày 220") |
| 81 | Nhấp đúp T110 | Bảng "Kiểu tường" giữa màn hình, T110 đang chọn; bên phải mã, bề dày, mô tả, vật liệu, hatch, bảng trát, hình xem trước lõi + 2 lớp trát có ghi 15 / 110 / 15 |
| 82 | Trong bảng: đổi trát Phải → Không trát | Hình xem trước mất lớp dưới, dòng "dày 110 · tổng 125" |
| 83 | **+ Kiểu mới** → đổi mã "T150", bề dày 150 → Lưu & cập nhật tường | Lúc bấm: thêm "T110-2" (chép T110) đang chọn. Sau Lưu: đóng bảng; tab có T150; dòng lệnh "đã lưu 5 kiểu tường" |
| 84 | Vẽ vài tường T110 → mở bảng → T110 đổi bề dày 200 → Lưu | Mọi tường T110 dày 200, TIM giữ nguyên (dày đều 2 bên), chỗ giao trim lại; dòng lệnh "vẽ lại N tường"; tab ghi T110 "dày 200" |
| 85 | UNDO | Tường về dày 110; mở lại bảng: T110 dày 110 |
| 86 | Bảng kiểu: chọn T110 (đang có tường) → − Xóa | Nút mờ + dòng "Kiểu này đang dùng cho N tường…". Đặt mã trùng "T220" → Lưu: báo "Mã T220 bị trùng", bảng không đóng |
| 87 | Bấm chọn một tường T220 (không lệnh) → trên bảng nhỏ chọn T110 | Tường đó thành T110 ngay (dày, trát theo T110), giữ tim |
| 88 | Mở bản vẽ cũ (tường vẽ trước R2a) → bấm chọn tường | Bảng nhỏ ghi "Tường (chưa có kiểu)", ô kiểu trống; trên bảng nhỏ chọn T110 → tường có kiểu |
| 89 | **Vẽ tường** | Bảng nhỏ hiện cạnh con trỏ: "Vẽ tường" + tên tầng, ô kiểu, "Đường vẽ là [Tab]" Mép trái / Tim / Mép phải, Cao theo tầng + ô số, Lệch tim; dòng phím Tab · Space · gõ số = dài · Enter · Esc |
| 90 | Bấm 1 điểm, rê, bấm điểm 2 → nhấn **Tab** vài lần | Ô đường vẽ chuyển Trái → Tim → Phải; hình xem trước 2 mép tường đổi phía ngay |
| 91 | Nhấn **Space** | Thân tường lật sang phía kia đường vẽ (Trái ↔ Phải); lệnh KHÔNG kết thúc |
| 92 | Trên bảng chọn kiểu T220 → bấm tiếp điểm 3 → Enter | Phím quay lại bản vẽ ngay sau khi chọn; tường cả 3 điểm dày 220; bảng ẩn khi lệnh xong. Tab Tường chọn T220 theo |
| 93 | Rê con trỏ hướng ngang, gõ `3000` Enter khi đang vẽ | Đoạn dài đúng 3000 (gõ chiều dài của AutoCAD vẫn chạy) |
| 94 | Kéo đầu bảng sang góc màn hình → Esc → Vẽ tường lại | Bảng hiện ở chỗ vừa kéo tới |
| 95 | Bấm chọn 2 tường (không lệnh) | Bảng nhỏ "Tường T…" · "2 tường", có thêm Không trim, ⇄ Lật phía, Xóa tường, nút ⚙ |
| 96 | Bảng: chọn Tim; gõ Lệch tim 50 Enter; bỏ "Cao theo tầng", gõ 2700 Enter | Mỗi lần đổi tường cập nhật ngay, 2 tường vẫn đang chọn; UNDO 3 lần về như cũ từng bước |
| 97 | Bảng: ⇄ Lật phía; tick Không trim | Thân tường lật; chỗ giao của tường đó không trim nữa |
| 98 | Bảng: Xóa tường | 2 tường biến mất, bảng ẩn, tường còn lại liền chỗ giao |
| 99 | Chọn tường → Esc trên bản vẽ; chọn tường → bấm × trên bảng | Cả 2 cách: bảng ẩn |
| 100 | Chọn tường → MOVE nó đi | Sau MOVE bảng ẩn (lựa chọn đã mất) hoặc vẫn đúng tường nếu còn chọn |
| 101 | Bấm ☾ khi bảng đang hiện | Bảng đổi sáng / tối theo palette |
| 102 | Tab **Cửa** | Nhóm "Kiểu cửa": D1, D2, DT, S1, L1 (mã + "900×2200 · mô tả"); một kiểu có vạch cam |
| 103 | Chọn S1 → **Chèn cửa / lỗ mở** | KHÔNG mở bảng Thông tin cửa; bảng nhỏ "Đặt cửa" cạnh con trỏ: ô kiểu S1, dòng "1200×1400, đáy 900", phím Space · ↑↓ · K · G · T · Enter. Rê lên tường thấy cửa sổ + dim tới nách |
| 104 | Đang rê: trên bảng nhỏ đổi sang D2 | Cửa đang rê đổi ngay thành cửa 2 cánh 1400 (rê chuột lại vào bản vẽ); bấm đặt → cửa D2, tên "D2" |
| 105 | Gõ T khi đang rê → đổi B = 1000 → OK | Bảng nhỏ ghi "1000×2200 — thông số riêng (không theo kiểu)"; ô kiểu trống |
| 106 | Nhấp đúp D1 trên tab | Bảng "Kiểu cửa": D1 chọn sẵn, "đang dùng N cửa"; ô Mã, Mô tả; ô lớn "900×2200" + tóm tắt; nút "Thông số cửa…" |
| 107 | Bảng kiểu: Thông số cửa… → B = 800 → Áp dụng → Lưu & cập nhật cửa | Mọi cửa D1 hẹp lại 800, giữ khoảng cách tới nách gần; dòng lệnh "cập nhật N cửa". UNDO → về 900 |
| 108 | Bảng kiểu: + Kiểu mới (khi chọn D1) → mã D3 → Lưu | Tab có D3; không xóa được D1 (đang dùng) — nút mờ + dòng giải thích |
| 109 | Bấm chọn MỘT cửa trên bản vẽ (không lệnh) — bấm lên ô cửa / cánh | Bảng nhỏ "Cửa D1 · 900×2200": ô kiểu, ⇆ Lật bản lề, ⇅ Mở vào / ra, ✥ Dời cửa, Xóa cửa, ⚙. Bấm chỗ thân tường xa cửa → bảng tường như cũ |
| 110 | Bảng cửa: đổi kiểu sang D2; ⇆; ⇅ | Mỗi lần cửa đổi ngay, vẫn đang chọn; UNDO từng bước |
| 111 | Bảng cửa: ✥ Dời cửa | Vào chế độ rê đúng cửa đó (không hỏi bấm), vị trí cũ màu xám; bấm chỗ mới → cửa dời |
| 112 | Bảng cửa: Xóa cửa | Cửa mất, tường liền lại, bảng ẩn |
| 113 | Bấm icon **Thống kê** (không còn trang "sắp có") | Nhóm Tường: ▤ Bảng thống kê tường, ⟳ Cập nhật bảng + dòng giải thích |
| 114 | Vẽ vài tường T110 + T220 (có cửa) → ▤ Bảng thống kê tường → bấm chỗ trống | Bảng "THỐNG KÊ TƯỜNG": dòng T110, T220 (mô tả, số tường, dài m, xây m³, trát m²) + hàng TỔNG; chữ cỡ theo tỷ lệ |
| 115 | Vẽ thêm 1 tường T110 | Bảng tự cập nhật: T110 tăng 1 tường, dài tăng |
| 116 | Bấm chọn 1 tường T220 → bảng nhỏ đổi sang T110 | Bảng: T220 giảm, T110 tăng ngay |
| 117 | Bảng kiểu tường: đổi mã T110 → "TG110", mô tả khác → Lưu | Bảng thống kê đổi mã + mô tả ngay |
| 118 | ▤ Bảng thống kê tường → gõ T → bấm chỗ khác | Bảng thứ 2 tiêu đề "THỐNG KÊ TƯỜNG — TẦNG …", chỉ tường của tầng đang vẽ |
| 119 | Mở bản vẽ cũ có tường chưa kiểu → đặt bảng | Có dòng "T110?" (chưa có kiểu) |
| 120 | Bấm chọn một tường có 1 cửa | Grip vuông ở 2 đầu tường (và mỗi góc nếu tường gấp khúc) + 1 grip ở tâm cửa; KHÔNG còn grip chèn block |
| 121 | Bấm grip đầu tường → rê | Hai mép tường màu cyan chạy theo con trỏ (cửa vẫn hiện đúng chỗ) |
| 122 | Bấm điểm mới (có thể bật F8 / bắt điểm / gõ 1500 Enter) | Đầu tường dời tới đó, tường vẽ lại đủ hatch / trát; cửa KHÔNG trượt theo; chỗ giao trim lại; bảng thống kê đổi dài |
| 123 | Bấm grip tâm cửa → rê dọc tường → bấm | Cửa trượt tới chỗ mới; rê quá đầu tường thì dừng ở sát đầu |
| 124 | Kéo cửa chồng lên cửa khác → bấm | Dòng lệnh "chưa kéo được — …", cửa giữ nguyên |
| 125 | Kéo grip rồi ESC | Không đổi gì, hình cyan mất |
| 126 | UNDO sau bước 122 | Đầu tường về chỗ cũ |
| 127 | Tường gấp khúc (3 đoạn): kéo grip góc giữa | Hai đoạn kề đổi theo góc mới |
| 128 | Vẽ 3 tường ngang song song cách nhau 3000 và 4000 + 1 tường dọc chữ T nối vào tường giữa → bấm chọn tường giữa | Dim tạm NÉT ĐỨT CAM, số cam sáng, các số cùng nằm phía trên nét: khoảng THÔNG THỦY mặt lõi → mặt lõi (tường 200: 3800 và 2800); bảng nhỏ thẳng hàng 2 cột (Kiểu, Đường vẽ, Cao, Lệch tim, Bước kéo), KHÔNG có ô khoảng cách |
| 129 | Bấm trúng số 3000 trên bản vẽ | Tường KHÔNG bị bỏ chọn; dim đó thành nét liền vàng, ô gõ số viền cam hiện ĐÚNG đè lên chỗ số, số bôi sẵn |
| 130 | Gõ 3100 vào dim 2800 Enter | Tường giữa dời 300, dim mới 3100 / 3500; tường dọc chữ T kéo dài theo (không hở); UNDO một lần về như cũ |
| 131 | Chọn lại tường giữa → nhấn Tab (con trỏ ở vùng vẽ) | Ô số mở ở dim đầu; trong ô nhấn Tab → sang dim sau; Esc / bấm ra ngoài → ô đóng, dim về nét đứt |
| 132 | Ô Bước = 50 → kéo grip DỜI (grip gần giữa tường) lên xuống | Tường + dim tạm chạy theo, nhảy từng 50 mm; bấm → tường ở đó, tường nối vào kéo theo |
| 133 | Bấm chọn một cửa | 2 dim nét đứt dọc tường: nách đầu → mép cửa, mép cửa → nách cuối; bảng cửa có ô Bước |
| 134 | Bấm số dim nách đầu → gõ 600 Enter | Cửa dời, mép cửa cách nách đúng 600 |
| 135 | Bước = 10 → kéo grip cửa | Cửa trượt từng 10 mm |
| 136 | Chèn cửa mới với Bước = 50 | Dim tạm tới nách khi rê làm tròn 50 |
| 137 | Chọn tường gấp khúc / chọn 2 tường | Không có dim tạm |
| 138 | Ô chọn kiểu trên bảng nhỏ (tường / cửa) | Thấy rõ mã kiểu (T200, D1) + mô tả — không bị mất chữ mã |
| 139 | Tab **Cấu kiện** (icon không còn mờ) | Mục Cột: nút Đặt cột, Cột theo lưới trục; danh sách Kiểu cột C220, C220x300, C300, D300; nút ⚙ Kiểu cột… |
| 140 | Có lưới trục 1–4 × A–C → Đặt cột → rê gần giao 2-B | Cột C220 tô cyan nhảy đúng tâm giao trục + chữ "2-B"; rê xa giao trục → viền vàng theo con trỏ; bảng nhỏ "Đặt cột" cạnh con trỏ (Kiểu, Góc, ⟲ 90°) |
| 141 | Bấm đặt 2-B, 3-B → Enter | 2 cột tô đặc trên layer cột; dòng lệnh "đã đặt 2 cột"; UNDO một lần → mất cả 2 |
| 142 | Đặt cột → trên bảng nhỏ đổi kiểu C220x300 → gõ X → bấm 1-A | Cột 220×300 xoay 90° (cạnh 300 nằm ngang) |
| 143 | Đặt cột lại đúng 2-B | Dòng lệnh "đã có cột tại 2-B — bỏ qua" |
| 144 | Nút **Cột theo lưới trục** → quét khung bao cả lưới | Cột tại mọi giao trục còn trống; báo "bỏ qua … giao trục đã có cột" |
| 145 | Xoay lưới 30° (ROTATE) → Đặt cột gần một giao trục | Cột hút vào giao trục và xoay 30° theo lưới |
| 146 | Bấm chọn 1 cột | Bảng nhỏ "Cột 2-B", phụ đề 220×220; dòng "220×220 · 2-B · BT … m³"; Góc 0; Cao = cao tầng, ô "theo tầng" tích. KHÔNG hiện bảng tường |
| 147 | Đổi kiểu sang D300 trên bảng | Cột thành tròn D300 ngay; UNDO một lần → về vuông |
| 148 | Gõ Góc 45 Enter; bấm ⟲ 90° | Cột xoay 45° rồi 135° |
| 149 | Gõ Cao 3000 Enter | Ô "theo tầng" bỏ tích; thông tin BT đổi; tích lại → cao về theo tầng |
| 150 | Chọn 3 cột → Xóa cột | Cả 3 mất, bảng nhỏ ẩn; chọn cột + tường cùng lúc → chỉ hiện bảng tường |
| 151 | ⚙ Kiểu cột… → sửa C220 thành B 250 × H 250 → Lưu | Mọi cột C220 vẽ lại 250×250, giữ tâm + góc; kiểu đang dùng không xóa được (nút − Xóa mờ + dòng giải thích) |
| 152 | MOVE / COPY / ROTATE một cột bằng lệnh AutoCAD → bấm chọn cột | Bảng nhỏ đúng góc mới; ⟳ đầu khung vẽ lại mọi cột không lỗi; đổi cos tầng ở Trục & Cos → ⟳ → cao cột theo tầng đổi theo |
| 153 | Tab Cấu kiện | Có mục **Dầm**: Vẽ dầm, Dầm theo lưới trục, danh sách DM220x300 / DM220x400 / DM220x500 / DM300x600, ⚙ Kiểu dầm… |
| 154 | Lưới 1–4 × A–C có cột tại giao trục → Vẽ dầm → bấm gần 1-A, rê gần 2-A | Bảng nhỏ "Vẽ dầm" (Kiểu, Lệch tim, ⇄, ⊏); thân dầm theo con trỏ, gần 2-A thì nhảy vào giao trục (cyan) + chữ "2-A" |
| 155 | Bấm 2-A, 3-A, 4-A → Enter | 3 dầm NÉT ĐỨT trên layer dầm, dài nét ~3 mm khi in 1:100; KHÔNG có nét ngang ở chỗ nối hai nhịp; mép dầm dừng ở mặt cột (không vẽ trong cột) |
| 156 | Bấm chọn dầm thứ nhất | Bảng nhỏ "Dầm A/1-2", phụ đề 220×400; dòng "thông thủy … · đỉnh <cos sàn trên>, đáy … · BT … m³"; KHÔNG hiện bảng cột / tường |
| 157 | Nút **Dầm theo lưới trục** → quét cả lưới | Dầm trên mọi nhịp còn trống; chỗ giao chữ T / chữ X sạch nét (mép dầm này hở đúng bề rộng dầm kia), báo "bỏ qua … đoạn đã có dầm" |
| 158 | Vẽ lại đúng đoạn 1-A → 2-A | Dòng lệnh "đã có dầm trên đoạn A/1-2 — bỏ qua" |
| 159 | Chọn dầm biên trục A → ⊏ | Thân dầm nằm hẳn một phía trục (mép dầm trùng trục); ⇄ → sang phía kia; gõ Lệch tim 50 Enter → dời 50 |
| 160 | Đổi kiểu sang DM300x600 trên bảng | Dầm rộng ra ngay, các dầm giao với nó trim lại theo bề rộng mới; UNDO một lần → về như cũ |
| 161 | Gõ Dài 2000 Enter | Dầm ngắn lại từ điểm đầu, nét các dầm khác đổi theo |
| 162 | Chọn 2 dầm → Xóa dầm | 2 dầm mất; dầm còn lại liền nét lại chỗ trước đây bị dầm đã xóa che |
| 163 | Xóa một cột (bảng cột → Xóa cột) | Dầm đi qua chỗ cột đó vẽ liền qua (nét đứt không còn hở) |
| 164 | Vẽ dầm với L → 110 | Dầm lệch sang trái chiều vẽ 110 mm (bằng mặt khi b = 220) |
| 165 | ⚙ Kiểu dầm… → sửa DM220x400 thành h 450 → Lưu | Thông tin đáy dầm đổi theo; kiểu đang dùng không xóa được |
| 166 | MOVE một dầm bằng lệnh AutoCAD → ⟳ đầu khung | Sau ⟳: dầm trim lại đúng chỗ mới; dòng lệnh "đã vẽ lại … cột, … dầm" |
| 167 | Tab Cấu kiện | Có mục **Sàn**: nút "Tạo sàn (bấm trong vùng tường)", danh sách S100 / S120 / S150, ⚙ Kiểu sàn… |
| 168 | Vẽ 2 phòng bằng tường (khép kín, có 1 tường ngăn) → Tạo sàn → bấm trong phòng trái | Bảng nhỏ "Tạo sàn"; sàn S1 = đúng ô phòng trái theo TIM tường, layer TPA_SAN, nhãn giữa "S1 · S120 · +<cos sàn trên>"; dòng lệnh "sàn S1 — … m²" |
| 169 | Bấm tiếp phòng phải → Enter | Sàn S2 đúng phòng phải; hai sàn chung cạnh ở tim tường ngăn |
| 170 | Tạo sàn → bấm lại trong phòng trái | "chỗ này đã có sàn S1" — không tạo trùng |
| 171 | Tường vẽ theo MÉP (tường ngăn chạm mặt trong tường bao) → bấm trong phòng | Vẫn ra đúng ô (tim tường ngăn kéo tới tim tường bao) |
| 172 | Phòng có một tường thò cụt vào giữa → bấm trong phòng | Sàn là cả phòng (tường cụt không chia ô) |
| 173 | Bấm ngoài nhà / trong vùng tường hở | "không thấy vùng kín quanh điểm này…" |
| 174 | Dầm khép kín một ô (không có tường) → bấm trong ô | Sàn theo trục dầm |
| 175 | Vẽ polyline kín → Tạo sàn → P → chọn polyline | Sàn theo polyline, nhãn ở trọng tâm |
| 176 | Bấm chọn sàn S1 | Bảng nhỏ "Sàn S1", phụ đề "dày 120"; dòng "… m² · BT … m³"; Cos mặt = cos tầng, ô "theo tầng" tích |
| 177 | Đổi kiểu S150; gõ Cos mặt 3550 Enter | Nhãn đổi "S1 · S150 · +3.550", BT đổi; "theo tầng" bỏ tích; UNDO từng bước về như cũ |
| 178 | MOVE sàn bằng lệnh AutoCAD → bấm chọn → Xóa sàn | Bảng nhỏ đúng diện tích; xóa được; ⟳ đầu khung báo "… cột, … dầm, … sàn" |
| 179 | Tab Cấu kiện | Có mục **Lanh tô & thống kê**: Bảng thống kê, Lanh tô… |
| 180 | Có cột C220 × 4, dầm DM220x400 trên lưới, sàn S120, tường 220 có cửa D1 900×2200 (tường cao 3300) → Bảng thống kê → bấm chỗ trống | Bảng "THỐNG KÊ CẤU KIỆN": dòng Cột C220 (SL 4, dài = 4 × cao cột), Dầm DM220x400 (dài thông thủy, đã trừ cột), Sàn S120 (m²), Lanh tô LT220 (220×150, dài 1,30 m mỗi cửa); hàng TỔNG BT / VK |
| 181 | Kiểm tay một dầm: b × (h − 0,12) × thông thủy | BT trên bảng khớp (dầm có sàn đè trừ dày sàn) |
| 182 | Đặt thêm 1 cột → Enter | Bảng tự cập nhật SL cột ngay sau lệnh (UNDO một lần → bảng về như cũ cùng lúc mất cột) |
| 183 | Chèn thêm một cửa vào tường (lệnh Cửa) | Ngay sau lệnh: dòng Lanh tô tăng 1 (dòng lệnh không hiện gì thêm) |
| 184 | Cửa cao 3200 trong tường 3300 | Không có lanh tô cho cửa đó |
| 185 | Lanh tô… → cao 200, gối 250 → Lưu | Dòng lệnh "lanh tô 200 cao, gối 250 — hiện có … lanh tô"; bảng đổi kích thước 220×200, dài = rộng + 500 |
| 186 | Lanh tô… → bỏ tích "Tính lanh tô" | Dòng Lanh tô biến mất khỏi bảng |
| 187 | Bảng thống kê → gõ T → đặt bảng thứ 2 | Tiêu đề "THỐNG KÊ CẤU KIỆN — TẦNG …", chỉ cấu kiện tầng đang vẽ |
| 188 | ⟳ đầu khung | Bảng cập nhật, dòng lệnh "đã vẽ lại … cột, … dầm, … sàn" |
| 189 | Mở palette | Icon **Nội thất** không còn mờ; tab có mục Phòng: Đặt phòng, Bảng thống kê phòng, Cập nhật theo tường |
| 190 | Nhà 2 phòng (tường 220 bao, tường ngăn 110, có cửa) → Đặt phòng → bấm giữa phòng trái | Bảng nhỏ "Đặt phòng" (Tên, Sàn, Tường, Trần); tag 3 dòng tại điểm bấm: "PHÒNG NGỦ" / "P1 · … m²" / "+0.000"; diện tích = thông thủy mặt trong tường (cửa không làm hở) |
| 191 | Trên bảng nhỏ đổi Tên = "WC" → bấm phòng phải → Enter | Phòng P2 tên WC |
| 192 | Bấm lại trong P1 khi đang đặt | "chỗ này đã có phòng P1 …" |
| 193 | Bấm tag P2 (không có lệnh) | Bảng nhỏ "P2 · WC": Tên + ô số, dòng "S = … · chu vi … · tường … m²"; viền phòng P2 sáng xanh; bấm ra ngoài → viền mất, bảng ẩn |
| 194 | Hạ cos −20 Enter; Sàn chọn "Gạch chống trơn 300×300" | Tag dòng 3 thành "−0.020"; UNDO từng bước về như cũ |
| 195 | Chọn tag P1 + một tường | Chỉ hiện bảng tường (không hiện bảng phòng) |
| 196 | Bảng thống kê phòng → bấm chỗ trống | Bảng "THỐNG KÊ PHÒNG": P1, P2 với DT, chu vi, sàn / tường / trần, cos; hàng TỔNG (2 phòng) |
| 197 | Dời tường ngăn 500 (grip / dim tạm) | Ngay sau lệnh: diện tích 2 phòng trên tag + bảng đổi theo (dòng lệnh không hiện gì thêm) |
| 198 | Xóa tường ngăn | Hai tag cùng ra diện tích cả nhà (hai phòng chồng nhau — xóa bớt một tag) |
| 199 | Bấm chỗ không khép kín (ngoài nhà) khi đặt phòng | "không thấy vùng kín quanh điểm này…" |
| 200 | ⟳ đầu khung | Dòng lệnh chạy cả TPA_ROOM_UPDATE; tag / bảng đúng |
| 201 | Tab Nội thất | Mục **Đồ nội thất**: Đặt đồ (áp tường), Bảng thống kê đồ, Thư mục thư viện + đường dẫn thư viện |
| 202 | Đặt đồ → bảng nhỏ chọn "Giường đôi" → rê trong phòng ngủ gần tường | Giường (1600×2000) áp sát mặt trong tường, đầu giường quay vào tường, thân vào phòng; rê dọc tường giường chạy theo; sang tường khác tự xoay |
| 203 | Rê ra giữa phòng (xa tường) → gõ X | Giường theo con trỏ, X xoay 90° |
| 204 | Gõ L khi đang áp tường | Giường quay 180° nhưng vẫn chiếm đúng chỗ (mặt trước áp tường) |
| 205 | Bấm đặt 2 giường → đổi đồ "Tủ áo" trên bảng → đặt → Enter | 3 đồ trên layer TPA_NOITHAT; tủ áo 1800×600 áp tường |
| 206 | Đặt đồ → chọn "Bồn cầu" trong WC; đổi B × S 380 × 650 Enter | Hình bồn cầu đổi kích thước ngay khi rê |
| 207 | Bỏ tích "Áp tường" | Đồ theo con trỏ cả khi gần tường |
| 208 | Bấm chọn một giường (không có lệnh) | Bảng nhỏ "Giường đôi", phụ đề 1600×2000; ⟲ Xoay 90° / ⇅ Lật / Xóa; đổi B × S 1800 × 2000 Enter → giường rộng ra, giữ chỗ; đổi đồ sang "Giường đơn" → thay tại chỗ |
| 209 | Chép một file .dwg (vd. SofaGoc.dwg, gốc ở giữa cạnh sau) vào thư mục thư viện (nút Thư mục thư viện) → Đặt đồ | Bảng nhỏ có "SofaGoc · Thư viện cá nhân"; đặt được, áp tường theo gốc block |
| 210 | Bảng thống kê đồ → bấm chỗ trống | Bảng "THỐNG KÊ ĐỒ NỘI THẤT": Giường đôi SL 2, phòng "P1, P2"…; hàng TỔNG |
| 211 | MOVE một giường sang phòng khác → bấm ⟳ | Cột PHÒNG của bảng đổi theo |
| 212 | Chọn giường + tag phòng cùng lúc | Không hiện bảng nhỏ nào (lẫn hai loại) |
| 213 | (Chuẩn bị) Bản vẽ có mặt bằng Tầng 1 + Tầng 2 (tab Trục & Cos → Mặt bằng tầng), tường, cột, dầm, 2 phòng (sàn "Gạch 600x600" / "Sàn gỗ", trần "Trần thả 600x600" / "Thạch cao"), vài đồ nội thất, vài dim | — |
| 214 | Tab Khung nhìn | Mục **Bản vẽ theo kịch bản**: 6 kịch bản có ô tích (chỉ "Mặt bằng kiến trúc" được tích), ô Tầng "Mọi tầng đã có mặt bằng", ô "Đặt sẵn vào khung bản vẽ" bật, nút ▦ Tạo bản vẽ + ⚙ Kịch bản… |
| 215 | Bỏ tích hết | Nút ▦ Tạo bản vẽ mờ |
| 216 | Tích Kiến trúc + Bố trí nội thất → Tạo bản vẽ → bấm 1 điểm trống bên phải các mặt bằng | 4 khung giấy (2 kịch bản × 2 tầng: tầng sang phải, kịch bản xuống dưới), khổ vừa đủ (vd. A3 / A2) ở tỷ lệ Cài đặt; mỗi khung có bản vẽ ở giữa vùng vẽ, tên "MẶT BẰNG KIẾN TRÚC TẦNG 1" + "TL 1:100" |
| 217 | Nhìn bản kiến trúc | Có lưới, tường + cửa, cột, tag phòng, dim; KHÔNG có đồ nội thất, KHÔNG có khung tên "MẶT BẰNG TẦNG 1" của mặt bằng gốc, không có bảng thống kê |
| 218 | Nhìn bản nội thất | Có đồ nội thất + tag phòng; không có dim |
| 219 | Tab Xuất bản | 4 khung mới: nhóm Kiến trúc "Mặt bằng kiến trúc tầng 1 / 2" (KT-…), nhóm Nội thất (NT-…); bấm tên → zoom đúng khung |
| 220 | Tích Lát sàn + Trần, Tầng = Tầng 1, bỏ "Đặt sẵn vào khung" → Tạo bản vẽ → bấm điểm | 2 bản vẽ không khung xếp dọc; lát sàn: phòng gạch có lưới ô 600, phòng gỗ có nét song song, ghi chú "P1. …" / vật liệu / cos sàn; trần: phòng trần thả có lưới ô, phòng thạch cao không hatch, ghi chú "TRẦN +…" |
| 221 | Trên MẶT BẰNG TẦNG 1 gốc: dời một tường 500, thêm một giường → bấm ⟳ | Mọi bản vẽ kịch bản Tầng 1 chép lại: tường dời; giường mới chỉ có ở bản nội thất |
| 222 | MOVE cả mặt bằng Tầng 1 (lưới + khung tên + mô hình) sang chỗ khác → ⟳ | Bản vẽ kịch bản vẫn đúng nội dung, không dịch chỗ |
| 223 | Bấm thử chọn một tường trên bản chép | Chọn cả block bản vẽ (không hiện bảng nhỏ tường) — bản chép không sửa được |
| 224 | ⚙ Kịch bản… → chọn "Mặt bằng kiến trúc" → bỏ tích "Kích thước" → Lưu & cập nhật | Bảng đóng; dòng lệnh "đã lưu 6 kịch bản, vẽ lại …"; các bản kiến trúc mất dim |
| 225 | ⚙ Kịch bản… → + Chép thành mới → đổi tên "Mặt bằng điện", tên bản vẽ "MẶT BẰNG ĐIỆN", nhóm Điện nước → Lưu | Tab Khung nhìn có thêm "Mặt bằng điện"; nút − Xóa mờ với kịch bản đang có bản vẽ ("n bản vẽ"), bấm được với kịch bản "chưa dùng" |
| 226 | ⚙ Kịch bản… → xóa tên một kịch bản → Lưu | Chữ đỏ "Có kịch bản chưa có tên." — bảng không đóng |
| 227 | (Chuẩn bị) Bản vẽ 2 tầng có mặt bằng Tầng 1 + Tầng 2, mỗi tầng có tường bao + tường ngăn, cửa đi + cửa sổ, cột, dầm, sàn (như mục F 139–188) | — |
| 228 | Tab Khung nhìn | Có nút ▭ Mặt đứng cạnh ⊟ Mặt cắt; chữ ghi chú nói "một đường cắt trên mặt bằng tầng 1 cắt qua mọi tầng" |
| 229 | ⊟ Mặt cắt: cắt ngang qua một cửa sổ và một tường ngăn trên MẶT BẰNG TẦNG 1 → phía nhìn → A → điểm đặt | Khung MẶT CẮT A-A: tường bị cắt tô đặc + viền đậm cho CẢ Tầng 1 và Tầng 2 (đúng cos); chỗ cửa sổ còn phần dưới bậu + trên đầu cửa; sàn + dầm bị cắt tô đặc ở cos sàn; tường / cột phía sau nét mảnh, cửa phía sau có viền ô |
| 230 | Nhìn kỹ chỗ tường phía sau bị tường cắt che | Nét phía sau đứt đúng mép vùng tô, không vẽ xuyên qua; hai đoạn tường thẳng hàng không có vạch nối |
| 231 | Dời một tường ngăn 500 trên mặt bằng tầng 1 → ⟳ | Mặt cắt A-A vẽ lại: tường bị cắt dời theo |
| 232 | ROTATE đường cắt A-A trên mặt bằng 90° → ⟳ | Mặt cắt vẽ lại theo hướng mới (trục, cấu kiện đổi theo) |
| 233 | ▭ Mặt đứng: bấm 2 điểm song song mặt trước nhà, cách nhà ~3 m (ngoài lưới) → bấm về phía nhà → Enter (MĐ1) → điểm đặt | Khung "MẶT ĐỨNG TRỤC 1-…" (trục đầu → cuối theo chiều nhìn); không có vùng tô; tường mặt tiền 2 tầng + viền cửa đi / cửa sổ; tường bên trong bị mặt tiền che; đường mặt đất đậm; trên mặt bằng: đường nhìn mảnh + mũi tên + MĐ1 (không có nét đậm hai đầu) |
| 234 | Mặt đứng thứ hai ở mặt bên | Gợi ý ký hiệu MĐ2; tên theo trục chữ (vd. MẶT ĐỨNG TRỤC A-D) |
| 235 | Bật lineweight (LWDISPLAY = 1) | Viền cắt đậm (0,50), nét phía sau mảnh (0,18), mặt đất đậm nhất (0,70) |
| 236 | Mặt cắt có đường cắt ngoài mọi lưới (bản vẽ không có lưới) | Vẫn vẽ cấu kiện theo toạ độ thật; cảnh báo "không đi qua lưới trục nào" |
| 237 | (Bản vẽ 2 tầng như F 227) Tab Khung nhìn | Mục **Mô hình 3D**: nút ◈ Dựng 3D + ⟲ Xem 3D / mặt bằng |
| 238 | ◈ Dựng 3D → bấm điểm trống bên phải các mặt bằng | Dòng lệnh "đã dựng mô hình 3D — tường n khối, cột n khối, dầm n khối, sàn n khối"; hỏi "Xem 3D ngay?" |
| 239 | Enter (Có) | Màn hình nhìn ISO Tây Nam, kiểu Conceptual: Tầng 2 nằm đúng trên Tầng 1 (ghép theo lưới); tường có lỗ cửa đi / cửa sổ đúng bậu + cao; cột, dầm dưới sàn, sàn đúng cos |
| 240 | Giữ Shift + con lăn chuột xoay mô hình; chọn mô hình | Cả mô hình là MỘT block (chọn một lần là cả khối) |
| 241 | ⟲ Xem 3D / mặt bằng | Về đúng mặt bằng đang xem trước đó, kiểu 2D Wireframe |
| 242 | Dời một tường / thêm một cửa sổ trên mặt bằng tầng 1 → ⟳ → ⟲ Xem 3D | Mô hình 3D dựng lại đúng thay đổi |
| 243 | ◈ Dựng 3D lần nữa | Không hỏi điểm — dựng lại mô hình đã có tại chỗ |
| 244 | Tạo bản vẽ kịch bản / trích đoạn có vùng chứa mô hình 3D | Bản chép không có khối 3D |
| 245 | Tab Thống kê | Mục **Cửa**: ▤ Bảng thống kê cửa + ⟳ Cập nhật bảng; ghi chú mục Tường nói "xây đã trừ lỗ cửa và lanh tô" |
| 246 | (Bản vẽ có cửa D1, S1… và vài cửa sửa tay kích thước) ▤ Bảng thống kê cửa → bấm chỗ trống | Bảng "THỐNG KÊ CỬA": D1, D2…, S1… theo thứ tự; cột LOẠI đúng Cài đặt; cửa sửa tay kích thước có dòng riêng; hàng TỔNG = tổng số cửa |
| 247 | Đặt thêm 1 cửa D1 (không bấm ⟳) | Ngay sau lệnh: bảng cửa SL D1 + 1; bảng tường cột XÂY giảm (lỗ mới) |
| 248 | Bấm cửa → mini panel đổi sang kiểu S1 | Bảng cửa chuyển 1 từ D1 sang S1 |
| 249 | Xóa một cửa | Bảng cửa + bảng tường đổi theo |
| 250 | Tab Cấu kiện → Thiết lập lanh tô → tắt lanh tô → OK | Bảng tường cột XÂY tăng đúng bằng BT lanh tô cũ ở bảng cấu kiện |
| 251 | Bảng thống kê cửa → gõ T → bấm điểm | Tên bảng "THỐNG KÊ CỬA — TẦNG …", chỉ cửa của tầng đang vẽ |
| 252 | Bấm tag phòng có 1 cửa đi 900×2100 (cao trần 2700) | Dòng "tường … m²" nhỏ hơn trước R6a đúng 1,89 m² |
| 253 | Tab Chú thích | Mục **Dim + tag tự động**: ⊢ Dim tự động + ⌗ Tag tường + cửa |
| 254 | ⊢ Dim tự động → bấm vào trong MẶT BẰNG TẦNG 1 | 4 phía, mỗi phía 3 lớp dim ngoài bóng tên trục: lớp trong = mép ngoài tường + mép cửa trên tường mặt ngoài, lớp giữa = trục, lớp ngoài = tổng mép ngoài → mép ngoài; số nguyên mm, gạch chéo, chữ cao như chữ bản vẽ |
| 255 | Chọn một dim, xem Properties | Kiểu dim "TPA_DIM_100" (theo tỷ lệ); layer dim. Cả bộ là một block (chọn một lần cả bộ) |
| 256 | ⊢ Dim tự động lại trên cùng mặt bằng → gõ P → bấm | Chỉ còn dim phía dưới + trái (bộ cũ cập nhật, không thêm bộ mới) |
| 257 | ⊢ Dim tự động → gõ M | Mọi mặt bằng có dim; dòng lệnh "tạo n, cập nhật m mặt bằng" |
| 258 | ⌗ Tag tường + cửa → bấm vào mặt bằng | Mã kiểu tường (vd. T220) trong khung giữa đoạn tường dài nhất, chữ theo phương tường (không lộn ngược); mã cửa (D1, S1…) cạnh mỗi cửa phía không có cánh mở |
| 259 | Thêm một cửa sổ ở tường mặt tiền, dời một tường → ⟳ | Dim lớp chi tiết có thêm mép cửa sổ mới; tag cửa mới xuất hiện; dim / tag theo tường dời |
| 260 | MOVE cả mặt bằng (lưới + tường) → ⟳ | Dim + tag đi theo mặt bằng |
| 261 | Tạo bản vẽ kịch bản "Mặt bằng kích thước" + "Bố trí nội thất" | Bản kích thước có dim; bản nội thất có tag, không có dim |
| 262 | Xóa lưới của một mặt bằng → ⟳ | Cảnh báo "lưới trục của mặt bằng đã bị xóa" cho bộ dim / tag đó |
| 263 | (sửa 24/10 lần 4) ⊢ Dim tự động trên MẶT BẰNG TẦNG 1 (TL 1:50 → dimspace 350; 1:100 → 700) | Lớp trong cách tường 1,5 × dimspace; các lớp cách nhau 1 × dimspace; trên / dưới (4 trục) 3 lớp, tổng TRỤC → TRỤC 10800; trái / phải (2 trục) 2 lớp |
| 264 | Dòng lệnh + nhìn 4 phía | "đã chỉnh đoạn thò trục … dưới …, trên …, trái …, phải … mm"; bóng trục cách lớp dim ngoài cùng ĐỀU 0,5 × dimspace ở cả 4 phía; U một lần → trả lại |
| 265 | Nhìn số dim, nhất là "1118 · 200" phía dưới trục 2 và các đoạn 100 | Số nằm GIỮA đoạn (kể cả đoạn 100 / 200); chỉ khi hai số chạm nhau mới dãn nhẹ hoặc một số nhích lên; không còn "50 · 50" ở trục 3 |
| 266 | (T1) Bảng Chú thích có 3 nút: ⊢ Dim tự động · ⌗ Tag tường · ⌗ Tag cửa | ⌗ Tag tường → mỗi mặt tường liền một tag, tag tường ngoài nằm TRONG nhà; ⌗ Tag cửa → chỉ tag cửa; không còn lựa chọn K / kiểu gọn |
| 267 | Cửa sổ S1 ở tường ngoài phía dưới | Tag S1 nằm TRONG nhà, không đè số dim (ảnh 24/10 lần 5) |
| 268 | Bản vẽ cũ đã có tag (tường + cửa) → ⌗ Tag tường → bấm | Tag cửa vẫn còn (tách sang bộ riêng); tag tường vẽ lại; ⌗ Tag cửa lại → cập nhật, không nhân đôi |
| 269 | Đổi kiểu một đoạn T200 thành T100 → ⟳ | Tag đổi theo |
| 270 | MOVE bản vẽ kịch bản "Mặt bằng kích thước" → ⟳ (vài lần) | Dim vẫn còn đủ (ảnh 24/10 lần 5: mất dim); có tag; KHÔNG có viền chữ nhật quanh bản chép (XCLIPFRAME = 0) |
| 271 | Chân dim (đường gióng) + số dim | Đường gióng mỗi lớp dài 1 × dimspace (1:100 → 700); số đoạn 100 / 200 nằm giữa đoạn, không bị AutoCAD đẩy ra |
| 272 | Zoom sát vào khung tên của bản vẽ kịch bản | Nhãn ô (Công trình, Chủ đầu tư…) đọc được — ĐẠT 24/10 (vạch trắng khi zoom xa chỉ là AutoCAD vẽ chữ nhỏ thành hình chữ nhật) |
| 273 | (T2) Nhà 4 tường ngoài T110 + 1 tường trong T110 → bấm tường ngoài phía dưới → mini panel đổi kiểu T220 → ✔ | Mặt NGOÀI tường đứng yên (cạnh ngoài vẫn trùng chỗ cũ), tường dày thêm vào TRONG nhà; góc nối tự tính lại; U một lần → trả lại |
| 274 | Bấm tường TRONG → đổi kiểu T220 | Giữ TIM tường như cũ (dày đều hai bên) |
| 275 | Tab Tường → bảng Kiểu tường → sửa bề dày T110 → 150 → Lưu | Mọi tường ngoài T110 giữ mặt ngoài, tường trong T110 giữ tim |
| 276 | (T3) Tab ⚙ Tiêu chuẩn → mục "6. Ký hiệu tag" | 3 dòng Tường / Cửa đi / Cửa sổ ghi ký hiệu đang dùng (mặc định: tường khung chữ nhật, cửa chỉ mã); nút ✎ Thiết kế ký hiệu tag… |
| 277 | ✎ Thiết kế… → Tường → chọn mẫu "viên thuốc mã + kích thước" → Dùng mẫu này | (sửa 25/10) Xem trước: hai đầu nửa tròn LỒI ra ngoài, không cắt chéo nhau |
| 278 | Hình → Tam giác | Tam giác đều đỉnh lên, chữ nằm trong, không chạm cạnh |
| 279 | Cửa đi → mẫu "tròn 3 dòng…" → Dùng mẫu này → cỡ × dòng 1 = 1.5, dòng 2 và 3 = 0.8 | Xem trước: D1 to, hai dòng dưới nhỏ; vòng tròn vẫn ôm đủ chữ; số 1200x1500 không chạm vòng tròn. Ô Tên tự đổi thành "Ký hiệu cửa đi của tôi" |
| 280 | Lưu & vẽ lại tag | Tự ⟳; mọi tag cửa thành vòng tròn 3 dòng mã / rộng x cao / cao độ đáy cửa đúng từng cửa; cửa sổ vẫn chỉ mã; tag không đè tường |
| 281 | (block thuộc tính, ADR-0010) Bấm vào 1 tag cửa | Chọn được RIÊNG tag đó (không chọn cả bộ); Properties ghi Block Reference tên `TPA_TAG_…` |
| 282 | Bấm đúp vào tag cửa | Hiện bảng sửa thuộc tính của AutoCAD (Enhanced Attribute Editor) với các dòng MA / KICHTHUOC / CAODO, lời nhắc tiếng Việt; sửa chữ → tag đổi theo |
| 283 | Lưu file → mở bằng AutoCAD KHÔNG cài TP-Arch (hoặc NETLOAD không chạy) → bấm đúp tag | Vẫn sửa được chữ như mục 282 |
| 284 | Có TP-Arch: ⟳ sau khi sửa tay ở mục 282; tạo bản vẽ kịch bản "Bố trí nội thất" → ⟳ | Tag về đúng theo mô hình (chữ sửa tay bị ghi đè — như Revit); bản vẽ kịch bản có tag; mở bản vẽ cũ có tag 24/10 → ⟳ → tag cũ thành block riêng, không nhân đôi |
| 285 | (T4) Cửa sổ → Hình Lục giác, Dòng 1 `{ma}`, Dòng 2 `{rong}x{cao}`, tick Kẻ ngang, Tên "Cửa sổ công ty" → ★ Lưu vào thư viện | Xem trước đổi NGAY khi gõ; ô mẫu có thêm "★ Cửa sổ công ty"; bản vẽ khác mở bảng cũng thấy mẫu ★ này |
| 286 | Chọn mẫu ★ → − Xóa khỏi thư viện; Hủy bảng | Mẫu biến khỏi danh sách; Hủy → tag trong bản vẽ không đổi. Bảng KHÔNG còn mục "Block công ty" |
| 287 | (I1 đối tác) File có mặt bằng + tag tường / cửa → ⟳ → **Lưu** (Ctrl+S) | Lưu bình thường, không báo lỗi (tool ghi mục lục ngầm) |
| 288 | Chép file vừa lưu sang máy KHÔNG có TP-Arch (hoặc mở bằng AutoCAD chưa NETLOAD) → bấm đúp 1 tag cửa đổi D1 → D9; MOVE 1 tag tường; COPY 1 tag; xóa 1 tag → Lưu | Sửa được bình thường bằng AutoCAD thường |
| 289 | Máy có TP-Arch, mở file GỐC (bản chưa sửa) → ribbon Đối tác › Quét file đối tác (hoặc gõ `TPA_PARTNER_SCAN`) → chọn file đối tác vừa sửa → File | Dòng lệnh: "4 thay đổi (4 áp được, 0 xung đột)": Tag — Chữ MA: D1 → D9; Tag — Vị trí … (dời … mm); Tag — bản sao mới; Tag — đã xóa (hoặc EXPLODE); "(Mục lục lúc gửi: …)" |
| 290 | Ở file gốc, đổi kiểu chính cửa đó sang D2 → ⟳ → quét lại cùng file đối tác | Dòng tag D1 → D9 thành ⚠ xung đột: "Bạn cũng đã sửa sau khi gửi: Chữ MA" |
| 291 | Chọn một file trong thư mục có nhiều DWG → trả lời Thumuc | Quét từng file; bỏ qua file đang mở; file không có dữ liệu TP-Arch → "không thấy thay đổi nào" |
| 292 | (I2) Thanh icon có ô **Đối tác** (cuối chặng Xuất bản) | Tab có hai nút "Quét file đối tác…", "Mở bảng thay đổi"; tóm tắt "Chưa quét…"; "Nhật ký áp thay đổi" trống |
| 293 | Làm lại F 288 (đối tác sửa chữ, dời, copy, xóa tag) → Quét file đối tác → chọn file | Sau khi quét, **bảng thay đổi** mở giữa màn hình: 4 dòng, dòng "Áp được" màu xanh có sẵn dấu chọn; rê chuột lên cột Thay đổi → chi tiết cũ → mới |
| 294 | Chọn dòng dời tag → Zoom tới | Bảng đóng, màn hình zoom tới tag đó trong file của bạn; Enter → bảng mở lại |
| 295 | Áp hết | Tag sửa chữ hiện chữ mới (D9); tag dời nằm đúng chỗ đối tác dời; tag bị xóa biến mất; dòng bản sao → "Chưa hỗ trợ" (ghi chú: thêm tag bằng ⌗ Tag); dòng lệnh "đã áp 3 thay đổi, 1 không áp được" |
| 296 | Bấm ⟳ (cập nhật tất cả) | Ba tag ở mục 295 GIỮ nguyên như đã áp (không quay về chỗ cũ / chữ cũ) |
| 297 | U (UNDO) một lần | Mọi thay đổi vừa áp trong lần mở bảng đó trở lại như trước |
| 298 | Làm F 290 (xung đột) → quét → bảng | Dòng xung đột màu cam "⚠ Xung đột", không chọn được; Áp hết bỏ qua dòng đó; tab Đối tác › Nhật ký có các mục vừa áp (thời gian, file, kết quả) |
| 299 | (I3 cửa là block riêng) Bản vẽ cũ có tường + cửa → `TPA_WALL_REGEN` (hoặc sửa tường đó) | Cửa vẫn đúng chỗ, tường khoét như cũ; bấm vào cửa → Properties ghi Block Reference tên `TPA_CUA_D1_…` (mã kiểu cửa) |
| 300 | Đặt cửa mới bằng tool | Cửa hiện ngay, là block riêng; bấm đúp cửa → bảng thuộc tính có MA_KIEU / RONG / CAO / CAO_DO (lời nhắc tiếng Việt) |
| 301 | Bấm 1 lần vào cửa | Panel cửa giữa màn hình hiện như trước (sửa nhanh được); grip trên cửa kéo dọc tường được |
| 302 | MOVE cửa dọc tường 500 mm | Lúc buông chuột, tường khoét lại theo chỗ mới (tự đồng bộ, dòng lệnh "cập nhật … trên tường …") |
| 303 | MOVE cửa ra xa khỏi tường | Cửa nhảy về chỗ cũ + báo "Cửa bị dời ra khỏi tường…" |
| 304 | MIRROR cửa qua trục tim tường (xóa bản gốc: Yes); ROTATE cửa 180° | Hướng mở / bản lề đổi đúng; tường giữ nguyên lỗ |
| 305 | ROTATE cửa 30° | Cửa về như cũ + báo "Cửa phải song song tường…" |
| 306 | Bấm đúp cửa → RONG 900 → 1200; CAO_DO 0 → 900 | Lỗ tường rộng ra 1200 (giữ khoảng cách tới nách gần); bảng thống kê cửa cập nhật |
| 307 | Bấm đúp → MA_KIEU gõ mã có trong bảng Kiểu cửa; rồi gõ mã KHÔNG có | Mã có: cửa đổi kiểu + kích thước theo kiểu. Mã không có: cửa về như cũ + báo tạo kiểu đó trước |
| 308 | COPY cửa sang chỗ trống trên cùng tường; COPY sang chỗ chồng cửa khác | Chỗ trống: thêm cửa mới, tường khoét thêm lỗ. Chồng: bản sao bị bỏ + báo "không đủ chỗ" |
| 309 | ERASE cửa | Lỗ tường được lấp lại (tường liền) |
| 310 | MOVE / ROTATE cả tường (chỉ chọn tường); COPY tường kèm cửa | Cửa đi theo tường đúng chỗ; tường copy có cửa riêng, không thừa cửa |
| 311 | Làm 302 → U (một lần) → U (lần nữa) | Lần 1: lùi bước đồng bộ (cửa ở chỗ mới, tường chưa khoét lại), KHÔNG tự đồng bộ lại; lần 2: cửa về chỗ cũ |
| 312 | (đối tác) Lưu → mở trên máy không có TP-Arch: dời 1 cửa dọc tường, bấm đúp 1 cửa đổi RONG, xóa 1 cửa → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác. Rồi mở THẲNG file đối tác → tab Đối tác › **Quét file đang mở** | Cả hai cách: bảng có 3 dòng Cửa (vị trí / RONG / đã xóa) "Áp được" → Áp hết → tường khoét đúng như đối tác sửa; mở thẳng file đối tác thì KHÔNG tự áp trước khi bấm quét |
| 313 | (đối tác CÓ TP-Arch — như ảnh thử 25/10) File gốc → Lưu → Save As thành file đối tác → trong file đối tác dùng tool xóa 1 cửa, dời 1 cửa dọc tường → Lưu → mở lại file gốc → Quét file đối tác → chọn file đó | Bảng có: Cửa — đã xóa (áp được), Cửa — Vị trí (áp được), ghi chú "File đối tác đã được TP-Arch ghi lại…"; tag KHÔNG hiện thành dòng thay đổi. Áp hết → file gốc giống file đối tác (phần cửa). Dời tường: chưa hiện (chờ I4) |
| 314 | (I4 tường là block có tên) Bản vẽ cũ → `TPA_WALL_REGEN` → bấm vào 1 tường | Properties: Block Reference tên `TPA_TUONG_T220_…` (mã kiểu tường); tường vẽ đúng như cũ, cửa đúng chỗ |
| 315 | Bấm đúp vào tường | Bảng thuộc tính có MA_KIEU / DAY / CAO / CAO_DO_CHAN (lời nhắc tiếng Việt), số đúng như tab Tường |
| 316 | Đổi DAY 220 → 300 (tường trong) rồi một tường NGOÀI 220 → 300 | Tường trong dày ra đều hai bên; tường ngoài giữ mặt ngoài, dày vào trong; dòng lệnh "cập nhật tường …" (+ "không khớp kiểu…" nếu không có kiểu 300) |
| 317 | Đổi MA_KIEU sang mã có trong bảng Kiểu tường; gõ mã không có; gõ DAY = "abc" | Mã có: tường đổi kiểu. Mã không có / chữ: tường về như cũ + báo lỗi |
| 318 | Đổi CAO 3000 → 3300, CAO_DO_CHAN 0 → -150 | Tab Tường hiện cao 3300 (nhập tay), cao độ chân -150; bảng thống kê tường cập nhật |
| 319 | MOVE / ROTATE 90° / MIRROR một tường | Tường vẽ lại đúng chỗ mới, cửa đi theo, chỗ nối với tường khác tự nối lại; bấm vào tường → Position = 0,0 (đã về gốc) |
| 320 | COPY một tường (kèm cửa) sang chỗ khác | Tường bản sao có cửa riêng, sửa tường bản sao KHÔNG đổi tường gốc |
| 321 | (đối tác, máy KHÔNG có TP-Arch) Lưu → mở bằng AutoCAD thường: MOVE 1 tường (chọn cả cửa của nó), bấm đúp 1 tường đổi DAY, COPY 1 tường, xóa 1 tường → Lưu → máy có TP-Arch mở file GỐC → Quét file đối tác | Bảng có: Tường — Vị trí; Tường — DAY; Tường — bản sao; Tường — đã xóa; KHÔNG có dòng "Cửa — Vị trí" cho cửa đi theo tường. Áp hết → file gốc giống file đối tác; cửa đúng chỗ trên tường đã dời |
| 322 | Mở THẲNG file đối tác ở 321 → Quét file đang mở → Áp hết | Như 321; xong không còn block cửa thừa / tường thừa |
| 323 | (I5 cấu kiện) Bản vẽ cũ có cột / dầm / sàn → ⟳ Vẽ lại cấu kiện (`TPA_COMPONENT_REGEN`) → bấm 1 cột, 1 dầm, 1 sàn | Properties: Block Reference tên `TPA_COT_C220_…`, `TPA_DAM_DM220X400_…`, `TPA_SAN_S120_…`; vẽ y như cũ; các cột cùng tiết diện dùng CHUNG một block |
| 324 | Bấm đúp 1 cột, 1 dầm, 1 sàn | Cột: MA_KIEU / KY_HIEU / RONG / SAU / CAO / CAO_DO_CHAN; dầm: MA_KIEU / KY_HIEU / RONG / CAO / CAO_DO_DINH; sàn: MA_KIEU / KY_HIEU / DAY / CAO_DO_DINH (lời nhắc tiếng Việt) |
| 325 | Cột 220×220: SAU 220 → 300 | Cột thành 220×300, MA_KIEU tự đổi theo kiểu 220×300 (nếu có); dầm chạm cột trim lại theo tiết diện mới; bảng thống kê cấu kiện cập nhật |
| 326 | Dầm: CAO 400 → 600, CAO_DO_DINH sửa; sàn: DAY 120 → 150; gõ chữ vào RONG | Dầm / sàn đổi theo (tab hiện số mới, cao độ nhập tay); gõ chữ → về như cũ + báo |
| 327 | MOVE / ROTATE 1 cột; MIRROR 1 dầm có lệch tim | Cột đúng chỗ, dầm trim lại; dầm lật đúng bên lệch tim |
| 328 | COPY 1 cột, 1 dầm, 1 sàn; sửa bản sao | Bản sao là đối tượng mới (sửa bản sao không đổi bản gốc); cột sao vẫn dùng chung block tiết diện |
| 329 | (đối tác, máy KHÔNG có TP-Arch) Dời 1 cột, đổi SAU 1 cột, xóa 1 dầm, COPY 1 sàn → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Bảng có 4 dòng Cột / Dầm / Sàn "Áp được"; áp xong file gốc giống file đối tác, dầm trim đúng |
| 330 | Mở THẲNG file đối tác ở 329 → Quét file đang mở → Áp hết | Như 329; không còn bản sao thừa |
| 331 | (I6 phòng) Bản vẽ cũ có phòng → nút cập nhật phòng (`TPA_ROOM_UPDATE`) → bấm 1 tag phòng | Properties: Block Reference `TPA_PHONG_250_…` (cỡ chữ); tag 3 dòng y như cũ, nằm đúng chỗ |
| 332 | Bấm đúp tag phòng | Bảng thuộc tính: TEN_PHONG, DIEN_TICH, COS (hiện) + SO_PHONG, VAT_LIEU_SAN / TUONG / TRAN, CAO_TRAN (ẩn); đổi TEN_PHONG → tag đổi chữ, tab Nội thất / bảng thống kê phòng đổi theo |
| 333 | Sửa DIEN_TICH thành số khác; CAO_TRAN = "abc" | DIEN_TICH về như cũ (tool tự tính); CAO_TRAN sai → về như cũ + báo |
| 334 | MOVE tag phòng sang phòng bên cạnh; COPY tag vào 1 phòng chưa có tag | Phòng dời: biên + diện tích theo phòng mới; bản sao thành phòng mới (diện tích đúng phòng đó) |
| 335 | (đồ) Đặt 1 giường dựng sẵn → bấm đúp → RONG 1600 → 1800; MOVE / ROTATE / MIRROR 1 đồ thư viện | Giường rộng ra; đồ thư viện dời / xoay / lật bình thường; bảng thống kê đồ đúng |
| 336 | (đối tác, máy KHÔNG có TP-Arch) Đổi TEN_PHONG 1 phòng, dời 1 đồ, xóa 1 đồ, COPY 1 đồ → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Bảng có 4 dòng Phòng / Đồ "Áp được"; áp xong file gốc giống file đối tác |
| 337 | Mở THẲNG file đối tác ở 336 → bấm 1 lệnh tường bất kỳ (phòng tự cập nhật) | Dòng lệnh báo "phòng có sửa chưa quét — giữ nguyên"; tên phòng đối tác sửa KHÔNG bị mất; Quét file đang mở → Áp hết → đúng |
| 338 | (I7a) Bản vẽ cũ có khung mặt bằng + ký hiệu cos + khung bản vẽ → ⟳ Cập nhật (`TPA_VIEW_UPDATE`, `TPA_SHEET_UPDATE`) | Nhìn y như cũ; bấm vào tên bản vẽ → Block Reference `TPA_TEN_BV_…`; ký hiệu cos → `TPA_KHCOS_…` (hoặc tên block cos tự vẽ của bạn); khung → `TPA_KHUNG_A1N_100`… |
| 339 | Bấm đúp tên bản vẽ → TEN_BAN_VE = "MẶT BẰNG BỐ TRÍ NỘI THẤT", TY_LE = "TL 1:50" | Tên đổi; tỷ lệ dưới tên đổi; tab Khung nhìn hiện tên mới; ⟳ không mất tên. Gõ lại đúng tên tự đặt → về tên tự đặt |
| 340 | Bấm đúp ký hiệu cos → COS = cos của tầng 2 (vd. +3.600); rồi COS = -0.050; rồi "abc" | Lần 1: ký hiệu gắn sang tầng 2 (đổi cos tầng 2 → ⟳ → ký hiệu đổi theo); lần 2: lệch −50 so với tầng; "abc" → về như cũ + báo |
| 341 | Dùng block cos tự vẽ (Khung nhìn › ký hiệu cos của bạn, có thuộc tính COS) → ⟳ | Ký hiệu cos trong bản vẽ CHÍNH LÀ block của bạn (Properties ghi tên block đó), chữ cos điền đúng |
| 342 | Bấm đúp khung tên → TEN_BAN_VE, NGAY | Khung tên + bảng danh mục đổi theo; sửa SO_HIEU / CHU_DAU_TU → dòng lệnh báo "tool tự đánh" / "sửa ở tab Dự án", chữ về như cũ |
| 343 | (đối tác, máy KHÔNG có TP-Arch) Sửa TEN_BAN_VE tên mặt bằng, COS 1 ký hiệu, NGAY khung tên, dời 1 ký hiệu cos → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Bảng có các dòng Tên bản vẽ / Ký hiệu cos / Khung tên "Áp được"; áp xong đúng như đối tác sửa |
| 344 | Mở THẲNG file đối tác ở 343 → bấm ⟳ trước khi quét | Dòng lệnh báo "có sửa chưa quét — giữ nguyên"; chữ đối tác sửa KHÔNG mất; Quét file đang mở → Áp hết → đúng |
| 345 | (I7b) Bản vẽ cũ có mặt cắt + trích đoạn → ⟳ Cập nhật (`TPA_VIEW_UPDATE`) → bấm đường cắt, khung mặt cắt, khung vùng trích, khung trích đoạn | Nhìn y như cũ; Properties ghi Block Reference `TPA_DUONG_CAT_…`, `TPA_MAT_CAT_…`, `TPA_VUNG_TD_…`, `TPA_TRICH_DOAN_…` |
| 346 | Bấm đúp đường cắt → TEN_MAT_CAT = "B" | Cả hai đầu đường cắt thành B; tên dưới khung mặt cắt thành "MẶT CẮT B-B". Hai đầu gõ khác nhau (B / C) → về như cũ + dòng lệnh báo |
| 347 | Bấm đúp khung mặt cắt → TEN_BAN_VE = "MẶT CẮT QUA CẦU THANG", TY_LE = "TL 1:50"; rồi gõ lại "MẶT CẮT B-B" | Tên + tỷ lệ đổi, ⟳ không mất; gõ lại tên tự đặt → về tên tự đặt (đổi tên đường cắt thì tên đổi theo) |
| 348 | Bấm đúp khung vùng trích → TEN_TRICH_DOAN = "TĐ9"; bấm đúp khung trích đoạn → TY_LE = "TL 1:10" | Vòng tròn ghi TĐ9, tên dưới khung trích đoạn "TRÍCH ĐOẠN TĐ9"; tỷ lệ 1:10 → nét chép phóng to hơn |
| 349 | MOVE / ROTATE / MIRROR đường cắt → ⟳; COPY khung mặt cắt | Khung mặt cắt cắt theo chỗ mới (MIRROR = nhìn phía ngược lại); bản COPY bị bỏ + dòng lệnh báo |
| 350 | (đối tác, máy KHÔNG có TP-Arch) Sửa TEN_MAT_CAT, TY_LE khung trích đoạn, dời đường cắt, xóa 1 khung vùng trích → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Bảng có các dòng Đường cắt / Khung trích đoạn / Khung vùng trích "Áp được"; áp xong tên, tỷ lệ, vị trí đúng; khung vùng trích bị xóa |
| 351 | Mở THẲNG file đối tác ở 350 → bấm ⟳ trước khi quét | Dòng lệnh báo "có sửa chưa quét — giữ nguyên"; chữ đối tác sửa KHÔNG mất; Quét file đang mở → Áp hết → đúng |
| 352 | (sửa review I7b) Khóa layer tường / chữ → ⟳; MIRROR đường cắt có XÓA gốc (Erase source = Yes) → ⟳; MIRROR khung vùng trích → ⟳; ROTATE khung mặt cắt | ⟳ chạy bình thường (không báo lỗi layer khóa); khung mặt cắt nhìn phía ngược lại; nét trong trích đoạn KHÔNG bị lộn ngược; khung mặt cắt tự xoay thẳng lại + dòng lệnh báo "luôn thẳng" |
| 353 | Sau ⟳ ở 345–352: gõ AUDIT; nhìn chữ ký hiệu ở đường cắt đã MIRROR | AUDIT báo 0 lỗi; chữ A / B đọc xuôi (nếu chữ bị ngược → chụp ảnh gửi Claude) |
| 354 | (I7c) Bản vẽ cũ có lưới → Trục & Cos › ⚙ lưới → OK (không đổi gì) → bấm vào lưới | Nhìn y như cũ; Properties ghi Block Reference `TPA_LUOI_…` |
| 355 | Bấm đúp lưới | Bảng thuộc tính liệt kê TRUC_D1, TRUC_D2… / TRUC_N1… (lời nhắc "Tên trục dọc thứ 1"…), giá trị = tên trục |
| 356 | Đổi TRUC_D2 từ "2" thành "2A" | Cả hai bóng trục đó ghi 2A; mở bảng lưới (⚙) thấy trục 2A; tên trục trên khung mặt cắt / trích đoạn đổi theo; các lưới khác (nếu có) cũng đổi |
| 357 | Đổi TRUC_D1 thành tên trục đã có (vd. "3"); để trống TRUC_N1; hai bóng của 1 trục gõ khác nhau | Về như cũ + dòng lệnh báo lỗi (trùng tên / để trống / hai bóng khác nhau) |
| 358 | MOVE + ROTATE lưới; MIRROR lưới; COPY lưới sang chỗ khác | Dời / xoay: lưới ở chỗ mới, ⟳ tên bản vẽ bám theo; MIRROR → dòng lệnh báo "chỉ giữ dời / xoay"; bản COPY thành lưới thứ 2 dùng chung tên trục |
| 359 | (đối tác, máy KHÔNG có TP-Arch) Bấm đúp lưới đổi tên 1 trục, MOVE lưới → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Bảng có dòng "Lưới trục" áp được; áp xong tên trục mới + lưới ở chỗ mới; khung mặt bằng / mặt cắt cập nhật |
| 360 | (I7d) Bản vẽ cũ có bảng thống kê tường / cửa / cấu kiện / phòng / nội thất + danh mục bản vẽ → bấm ⟳ (hoặc sửa 1 tường, đánh số bản vẽ) → bấm vào từng bảng | Bảng ở đúng chỗ cũ, nhìn như cũ (tiêu đề, cột, viền ngoài + dưới đầu cột + trên dòng TỔNG đậm); Properties ghi **Table** |
| 361 | Đặt bảng mới: Thống kê tường, cửa, cấu kiện, phòng, nội thất, Danh mục bản vẽ | Bảng là Table; chữ tiếng Việt có dấu hiện đúng; tiêu đề gộp ô; sửa tường / cửa / phòng → bảng tự cập nhật như trước |
| 362 | Bấm đúp ô tiêu đề bảng thống kê tường → gõ "THỐNG KÊ TƯỜNG TẦNG TRỆT" → Enter; sửa 1 tường; rồi gõ lại "THỐNG KÊ TƯỜNG" | Tiêu đề mới giữ qua các lần cập nhật; gõ lại đúng tiêu đề tool tự đặt → về tiêu đề tự đặt |
| 363 | Bấm đúp ô số liệu (SL, DÀI, XÂY…) gõ số khác → Enter; sửa ô đầu cột | Chữ bạn gõ giữ nguyên, cả khi bảng cập nhật + dòng lệnh báo "giữ … ô bạn gõ"; bấm bảng rồi bấm ô cam là về chữ của tool (đổi 26/12, xem 2293) |
| 364 | Danh mục bản vẽ: sửa ô TÊN BẢN VẼ dòng KT-02 → "MẶT CẮT B-B"; rồi xóa trắng ô đó | Khung tên KT-02 + tab Xuất bản đổi tên; để trống → ô trống, khung tên giữ tên cũ + dòng lệnh báo |
| 365 | Bảng phòng: sửa ô TÊN PHÒNG, ô SÀN của 1 dòng | Tag phòng đổi tên / vật liệu sàn; bảng phòng khác (nếu có) cũng đổi; sửa ô DT → giữ số bạn gõ + báo |
| 366 | MOVE / ROTATE một bảng; COPY bảng sang chỗ khác; sửa tường | Bảng giữ chỗ mới, vẫn tự cập nhật; bản COPY là bảng thứ 2 cũng tự cập nhật |
| 367 | (đối tác, máy KHÔNG có TP-Arch) Sửa tiêu đề bảng cửa, tên bản vẽ trong danh mục, 1 ô số của bảng tường, MOVE bảng phòng, xóa bảng nội thất → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Dòng "Bảng thống kê" / "Danh mục bản vẽ": tiêu đề, tên bản vẽ, dời, xóa áp được; ô số → "Chưa hỗ trợ" kèm ghi chú "tool tự tính" |
| 368 | Mở THẲNG file đối tác ở 367 → sửa 1 tường (bảng tự cập nhật) TRƯỚC khi quét | Dòng lệnh báo "giữ nguyên … bảng có ô sửa tay chưa quét"; chữ đối tác không mất; Đối tác › Quét file đang mở → Áp hết → bảng đúng, tiêu đề / tên bản vẽ giữ |
| 369 | Sau 360–368: gõ AUDIT; lưu, đóng, mở lại file | AUDIT báo 0 lỗi; bảng vẫn là Table, tiêu đề riêng còn |
| 370 | (I8a) Vẽ block động cửa theo `docs/user-guide/block-dong-cua.md` (hoặc dùng block công ty `CUADI - MB - 1C` đã đúng quy ước), chèn 1 lần → Thư viện cửa › chọn model › **Gắn block động…** → bấm block | Dòng lệnh liệt kê tham số + "Ánh xạ: rộng = RCUA, bản lề = Hinge, hướng mở = Swing…"; Enter → thư viện ghi "Block động: …" |
| 371 | Chọn mục **Rong** ở bước ánh xạ → gõ tên tham số khác / tên không có | Đổi được; tên không có → báo "block không có …" |
| 372 | Đặt cửa bằng model block động (rộng 1000, lật bản lề / hướng mở bằng phím khi đặt) | Cửa là CHÍNH block động (Properties ghi tên block), rộng đúng 1000, đúng phía bản lề / hướng mở; tường khoét đúng |
| 373 | Bấm cửa → kéo tay nắm rộng sang 1200 | Tường khoét lại 1200 (mép gần giữ chỗ), bảng thống kê cửa cập nhật; Properties tham số RCUA = 1200 |
| 374 | Bấm tay nắm lật bản lề; bấm lật hướng mở | Cửa lật đúng; tool vẽ lại cửa (tham số lật về 0, block lật) — nhìn giống lúc vừa bấm |
| 375 | Bấm đúp cửa → KICH_THUOC = "800x2000"; TEN_CUA = mã kiểu khác có / không có trong bảng Kiểu cửa | Rộng 800, cao 2000; đổi kiểu đúng; mã không có → về như cũ + báo |
| 376 | MOVE / COPY / MIRROR cửa block động dọc tường | Dời / thêm cửa / lật như cửa thường (cửa bản sao đúng chỗ, không lệch nửa bề rộng) |
| 377 | (đối tác, máy KHÔNG có TP-Arch) Kéo rộng 1 cửa block động, lật 1 cửa, dời 1 cửa → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Dòng "Cửa" ghi "Tham số RCUA: 900 → 1100…" áp được; cửa đúng rộng / phía / chỗ |
| 378 | Mở bản vẽ trên máy khác (thư viện chưa có block) → đặt cửa model block động | Block nạp từ thư viện đúng là block ĐỘNG (vẫn có tay nắm), không nổ thành nét |
| 379 | (I8b) INSERT block của một model cửa (block thường hoặc block động công ty) lên một tường, đúng quy ước (gốc ở mép bản lề, trên mặt tường phía mở) → tab Đối tác › **Nhận nuôi…** → chọn block | Block biến thành cửa của tool trên tường đó: tường khoét, đúng rộng / bản lề / hướng mở; block gốc biến mất |
| 380 | Nhận nuôi block cửa đặt XA tường / chồng lên cửa khác | Báo "không nằm trên tường nào" / "không đủ chỗ"; block giữ nguyên |
| 381 | Vẽ LINE / PLINE (thẳng) trên layer **tim tường** (layer trục tường của ⚙ Tiêu chuẩn) → Nhận nuôi… | Thành tường theo kiểu đang chọn; nét biến mất; bấm ⟳ / Trim giao → nối với tường cũ |
| 382 | PLINE có cung trên layer tim tường; LINE trên layer khác → Nhận nuôi… | Không nhận (báo "không nhận ra" / bỏ qua) |
| 383 | INSERT block đồ dựng sẵn `TPA_NT_…` (chép từ bản vẽ khác) và block đồ thư viện `TPA_NTF_…` → Nhận nuôi… | Thành đồ nội thất của tool (bấm vào → mini panel đồ); bảng thống kê nội thất có thêm dòng |
| 384 | (đối tác, máy KHÔNG có TP-Arch) Chèn 1 block cửa thư viện vào tường, vẽ 1 line trên layer tim tường, chèn 1 đồ `TPA_NT_…` → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Bảng có 3 dòng "… thêm mới, chưa có dữ liệu BIM (áp = nhận nuôi…)"; áp xong: cửa trên tường, tường mới, đồ mới |
| 385 | Mở THẲNG file đối tác ở 384 → Quét file đang mở → Áp hết | Như 384, block / nét của đối tác được thay bằng đối tượng của tool (không bị trùng) |
| 386 | Quét file đối tác khi chính file của bạn đã có sẵn line trên layer tim tường / block thư viện chưa nhận nuôi (từ trước khi gửi) | Những thứ có sẵn ở cả hai file KHÔNG hiện là "thêm mới" |
| 387 | (I8c) Đặt đồ nội thất từ một block ĐỘNG (thư viện cá nhân hoặc block trong bản vẽ, vd. giường có tham số rộng) → kéo tay nắm rộng | Dòng lệnh báo "cỡ theo tham số động …"; bảng thống kê nội thất ghi kích thước mới |
| 388 | Đặt ký hiệu cos bằng block cos ĐỘNG của công ty (tab Trục & Cos › ký hiệu tự vẽ) → kéo tay nắm (vd. dời chữ / lật) → bấm ⟳ | Tham số giữ nguyên sau ⟳ (KHÔNG về mặc định); chữ cos vẫn đúng |
| 389 | Cửa block động (I8a) có tham số ngoài bảng ánh xạ (vd. DT) → đổi DT → sửa tường (tường vẽ lại) | DT giữ giá trị mới sau khi tường vẽ lại; dòng lệnh báo "không đổi thông số cửa" |
| 390 | (đối tác, máy KHÔNG có TP-Arch) Kéo tham số 1 đồ block động + 1 ký hiệu cos block động → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Đồ: kích thước mới ở bảng thống kê, block của bạn kéo theo; ký hiệu cos: tham số như đối tác |
| 391 | (sửa review I7c) Có trích đoạn / bản vẽ kịch bản chứa lưới → MOVE lưới gốc; rồi file đối tác đổi tên 1 trục SAU KHI bạn đã thêm 1 trục vào đầu lưới (bảng lưới) → quét → áp | Trích đoạn không bị lệch nét trục trước khi ⟳; tên đổi đúng trục cũ (không nhầm sang trục bên cạnh) |
| 392 | (I8d) Chèn block động ký hiệu mặt cắt của công ty (vd. `NT_Ky hieu cat doi`) → tab Khung nhìn › ✎ Ký hiệu cắt… → bấm block đó | Dòng lệnh liệt kê tham số + thuộc tính, bảng ánh xạ tự dò (dài, lật, ký hiệu; BANVE không ánh xạ); Enter = đồng ý → mọi đường cắt đổi sang block công ty, khung mặt cắt không đổi |
| 393 | Tạo mặt cắt mới (⊟ Mặt cắt) | Đường cắt là block công ty, dài đúng 2 điểm bấm, mũi tên chỉ đúng phía nhìn đã chọn, ký hiệu = tên mặt cắt (nếu mũi tên ngược → ✎ Ký hiệu cắt… → Phianhin) |
| 394 | Kéo tay nắm dài của đường cắt; bấm tay nắm lật; bấm đúp sửa ký hiệu A → B; sửa BANVE | Khung mặt cắt cắt lại theo chiều dài / phía nhìn mới, tên "MẶT CẮT B-B"; BANVE giữ chữ bạn gõ sau ⟳ |
| 395 | MOVE / ROTATE / MIRROR / COPY đường cắt block công ty → ⟳ | Như đường cắt của tool (MIRROR = nhìn phía ngược lại; bản COPY bị bỏ + báo) |
| 396 | (đối tác, máy KHÔNG có TP-Arch) Kéo dài 1 đường cắt, bấm lật 1 đường cắt, sửa ký hiệu → lưu → máy có TP-Arch mở file GỐC → Quét file đối tác → Áp hết | Bảng có dòng "Đường cắt" áp được; áp xong chiều dài / phía nhìn / tên đúng, khung mặt cắt cắt lại |
| 397 | ✎ Ký hiệu cắt… → gõ Bo; mở bản vẽ không có block công ty | Đường cắt về ký hiệu của tool (dài như cũ); bản vẽ thiếu block → dùng ký hiệu tool + dòng lệnh báo |
| 398 | (G1b — lưới v2 bên trong, giao diện không đổi) Mở bản vẽ CŨ có lưới, mặt bằng tầng, dim / tag tự động, cột, dầm, mặt cắt, trích đoạn, bản vẽ kịch bản → ⟳ Cập nhật tất cả | Không có gì đổi: lưới, bóng tên, dim, khung tên, trích đoạn, mặt cắt đứng nguyên; không có dòng "Lưới trục: …" báo lỗi |
| 399 | Làm lại F 29, 30, 36, 41 (bảng lưới trục) + nhìn tab Trục & Cos mục lưới | Như trước: lưới vẽ đúng, mỗi lưới giữ chỗ / góc riêng; tóm tắt "n trục dọc (1–4) × …" + ảnh lưới như trước |
| 400 | Làm lại F 44, 49 (mặt bằng tầng, MOVE lưới), F 31 (Áp tường lên lưới) | Như trước (cos sàn ở ô đầu, khung tên dời theo lưới, số tường áp như cũ) |
| 401 | Làm lại F 52, 55 (trích đoạn), F 56, 57, 59 (mặt cắt), F 233 (mặt đứng) | Như trước: trục bị cắt + bóng tên + dim số thật, tên "MẶT ĐỨNG TRỤC 1-…" |
| 402 | Làm lại F 140, 144, 145 (cột theo lưới), F 154, 157 (dầm theo lưới) | Như trước: tên giao trục "2-B", cột xoay theo lưới xoay |
| 403 | Làm lại F 254, 263, 264 (dim tự động + tự chỉnh đoạn thò), F 222 (kịch bản sau MOVE), F 239 (3D ghép tầng theo lưới) | Như trước |
| 404 | Làm lại F 354–359 (sửa tên ở bóng trục, MOVE / ROTATE / COPY lưới, đối tác sửa tên trục) | Như trước |
| 405 | Lưu bản vẽ → đóng → mở lại → ⚙ Thiết lập lưới trục… | Lưới đọc lại đúng. Lưu ý: bản vẽ đã lưu bằng bản này KHÔNG mở được lưới bằng bản TP-Arch cũ hơn (dữ liệu lưới v2) |
| 406 | (G2a — bảng lưới v2) Bản vẽ trống → tab Trục & Cos › ⚙ Thiết lập lưới trục… | Bảng mới 3 cột: trái danh sách dòng ("Dọc 1–5", "Ngang A–D"), giữa thông số dòng đang chọn, phải ảnh xem trước + Kiểm tra lưới. Bấm OK → chọn điểm gốc → lưới vẽ như trước |
| 407 | Chọn dòng "Dọc 1–5" → ô Khoảng cách gõ `4x3600 4500` → Enter | Thêm trục 6, ảnh vẽ lại ngay, dim nhịp + dim tổng đúng; tên 1.. đánh tiếp tự động |
| 408 | Bấm "+ Song song" (đã có 2 nhóm) | Dòng mới "Song song 120° 6–8 tại D-5" (cánh chữ L xoay 30° gắn nút góc trên phải); ảnh có cánh xoay + dim xiên vuông góc cánh |
| 409 | Chọn dòng "Dọc …" → đổi Khoảng cách thành `4x4000` → Enter | Khối chính rộng ra, CÁNH ĐI THEO (vẫn gắn tại nút D-5 mới) |
| 410 | Dòng cánh: ô Gắn tại gõ `C-4`, Phương trục `75` → Enter; gõ `Z-9` → Enter | Cánh dời sang nút C-4, nghiêng 75°; `Z-9` → chữ đỏ "Không hiểu điểm gắn…", lưới không đổi |
| 411 | Chọn trục 2 (dòng Dọc) → "+ Trục phụ" → ô Khoảng cách `900` → Enter; sửa khoảng cách nhóm dọc | Trục "2a" cách trục 2 đúng 900 về phía trục 3; dời trục 2 thì 2a đi theo |
| 412 | "+ Quạt" rồi "+ Cung"; "+ Trục lẻ" | Quạt 4 trục bước 15° tại nút góc + 2 cung R6000 R8000 tâm quạt; trục lẻ xoay 45° qua nút góc |
| 413 | Mẫu nhanh: lần lượt chọn Bình hành 75°, Chữ L, Chữ V, Quạt 90°, Tròn, Chữ nhật + góc bo cung → Dùng mẫu | Ảnh đúng hình; Hủy = giữ lưới cũ. Chọn một mẫu → OK → mọi lưới trong bản vẽ đổi theo |
| 414 | Gõ trùng tên (sửa tên nhóm ngang thành `1..`) → Áp → OK | Kiểm tra lưới tự chạy: "Lỗi: Trùng tên trục…" — không lưu được tới khi sửa. Bấm dòng lỗi → chỗ đó khoanh đỏ trên ảnh |
| 415 | Thêm trục phụ cách 30 mm (gần trùng) → OK | Cảnh báo "gần trùng nhau" — bấm OK lần nữa mới lưu |
| 416 | (Nét CAD → trục) Vẽ bằng LINE 5 nét dọc cách ~3600 (lệch vài mm), 4 nét ngang, 1 nét xiên lẻ, 1 ARC → tab Trục & Cos › Nét CAD → trục… → quét chọn hết | Bảng lưới mở sẵn: "Từ 11 nét: 2 nhóm song song, 2 trục lẻ…"; khoảng làm tròn (3600); OK → lưới vẽ ĐÚNG CHỖ các nét; hỏi "Xóa các nét CAD gốc?" (Enter = Không) |
| 417 | Ribbon Công trình › Kiểm tra lưới (khi lưới có lỗi / cảnh báo) | Dòng lệnh liệt kê "1. Lỗi: …"; gõ số → zoom tới chỗ đó; Enter thoát. Lưới sạch → "không có lỗi" |
| 418 | Làm lại F 398–405 (bản vẽ cũ, lưới vuông góc) | Như trước — bảng lưới mới mở lưới cũ đúng 2 dòng Dọc / Ngang, OK không đổi gì (mã trục giữ nguyên) |
| 419 | (G2b — dim xiên) Lưới mẫu "Chữ L cánh xoay 30°" + vẽ vài tường cho khối chính và cánh → tab Chú thích › ⊢ Dim tự động (mọi phía) | Khối chính dim như trước; cánh có chuỗi dim RIÊNG, đường dim vuông góc trục cánh (xiên 30°), chữ đọc xuôi; lớp chi tiết bắt mặt tường cánh |
| 420 | Lưới vuông góc cũ: làm lại F 254, 263, 264 (dim tự động + tự chỉnh đoạn thò) | Y hệt trước (số dim, vị trí chuỗi, bóng trục cách dim đều) |
| 421 | Sau F 419: xem dòng lệnh + bóng trục | "đã chỉnh đoạn thò trục… — Dọc 1–5: đầu …, cuối …; Song song 120° 6–8 …" — bóng trục cánh lùi ra ngoài dim cánh; U trả lại cả dim + đoạn thò |
| 422 | Lưới mẫu "Quạt 90°" (hoặc có trục lẻ) → ⊢ Dim tự động | Chỉ nhóm song song có dim; dòng lệnh báo "nhóm quạt / cung, trục lẻ chưa dim (chặng G4)", không lỗi |
| 423 | Mặt bằng tầng trên lưới chữ L có dim phía dưới cánh | Tên bản vẽ đặt dưới điểm thấp nhất của dim (kể cả dim xiên), không đè |
| 424 | (cột xoay theo trục) Lưới chữ L → Đặt cột, rê tới giao trục của cánh (vd. E-7) → bấm; rồi T (mọi giao trục trong khung) quét cả cánh | Cột ở cánh xoay 30° theo trục cánh; cột khối chính như trước; phím X vẫn xoay thêm 90° |
| 425 | Lưới mẫu "Quạt 90°" → T quét mọi giao trục | Cột tại giao quạt × cung có một cạnh hướng về tâm quạt (cạnh B theo cung) |
| 426 | Đặt cột hút nút, vẽ dầm nút → nút (cả dầm qua nhiều nhịp), dầm T mọi nhịp, Áp tường lên lưới → Lưu → đóng → mở lại → ⟳ | Mọi thứ như trước (dữ liệu "gắn lưới" mới lưu kèm, chưa thấy trên bản vẽ — cấu kiện đi theo lưới ở chặng G6); bản vẽ mở bằng bản TP-Arch cũ hơn vẫn đọc được cột / dầm / tường |
| 427 | (G3 — sửa lưới trên bản vẽ) Ribbon Công trình › Vẽ trục (hoặc tab Trục & Cos › + Vẽ trục…) → Enter (Song song cách) → bấm sát trục 2 → bấm một điểm giữa trục 2 và 3 → Enter (nhận số đo) hoặc gõ 900 → Enter (tên gợi ý "2a") | Có trục 2a cách trục 2 đúng 900 về phía trục 3; mọi lưới trong bản vẽ có trục 2a; U trả lại |
| 428 | Bấm chọn lưới gần trục 2 → mini panel "Trục 2" → ô khoảng gõ 4000 → Enter | Trục 2, 3, 4, 5 dịch theo; trục 2a đi theo trục 2 (vẫn cách 900) |
| 429 | Vẽ trục → Xoay → bấm sát nút D-5 → gõ 30 → Enter; rồi sửa khoảng nhóm dọc (mini panel trục 5 hoặc bảng lưới) | Trục mới qua D-5 nghiêng 30°; sửa khoảng → trục xoay đi theo nút D-5 mới. Bấm xa nút → dòng lệnh báo "không hút nút — điểm cố định" |
| 430 | Vẽ trục → Vuông góc (bấm trục A, bấm nút B-3); → Đường (đầu hút nút / đầu không hút); → Cung (3 điểm) | Trục vuông góc trục A qua B-3; đường từ nút đi theo nút, đường tự do cố định; cung qua đúng 3 điểm, tên chữ tiếp theo |
| 431 | Mini panel trục: đổi tên 2 → 11 + tick "đánh lại sau" → Enter; thử đổi thành tên đã có (vd. A) | 2, 3, 4, 5 → 11, 12, 13, 14 (bóng tên đổi trên mọi lưới); tên trùng → dòng lệnh báo, bảng về tên cũ |
| 432 | Mini panel: Bóng tên = Cuối / Không / Theo lưới; + Trục phụ; Xóa trục (một trục đang làm nút gắn của cánh) | Bóng tên đổi theo; trục phụ mới cách 1200, bảng chuyển sang trục mới; xóa trục gắn → cánh đứng yên tại chỗ + thông báo; U trả lại |
| 433 | Chọn lưới → kéo grip GIỮA một trục sang ngang → thả; kéo grip ĐẦU trục ra xa → thả; mini panel › Dài tự động | Khoảng tới trục trước = chỗ thả (số tròn 10 mm), trục sau dịch theo, lúc kéo có hình xem trước xanh; đầu trục dài theo chỗ thả; Dài tự động trả về như cũ. Grip điểm chèn vẫn dời cả lưới như trước (F 354–359) |
| 434 | Bảng lưới (⚙ Thiết lập lưới trục…): bấm vào một trục trên ảnh xem trước | Dòng chứa trục đó được chọn, sáng vàng |
| 435 | Nét CAD → trục với vài nét song song bị tách lẻ (hoặc lưới có trục cố định X1, X2, X3 song song) → mở bảng lưới | Dòng "3 trục song song … — gộp thành nhóm?" [Gộp] [Bỏ qua]; Gộp → thành một nhóm, giữ tên + hai đầu như cũ; Bỏ qua → ẩn gợi ý |
| 436 | Bản vẽ có 2 mặt bằng tầng (2 lưới) → Vẽ trục trên lưới tầng 2 | Cả hai lưới có trục mới đúng chỗ tương ứng (lưới chung) |
| 437 | (G4 — quạt / cung) Bảng lưới › Mẫu nhanh "Quạt 90°" → OK; rồi sửa bước quạt thành `12x7.5` | Trục quạt chỉ có bóng tên ở đầu ngoài (không chụm ở tâm); bước nhỏ → bóng bị đẩy ra xa có đường gãy ngắn nối tới đầu trục, không chồng nhau |
| 438 | Lưới "Quạt 90°" → tab Chú thích › ⊢ Dim tự động | Dim góc từng bước (15°) trên cung ngoài cung C + dim tổng 90° hàng ngoài; chuỗi dim bán kính dọc trục 1 (6000, 3000, 3000) nằm ngoài góc quét; đoạn thò trục quạt / cung tự chỉnh để bóng tên nằm ngoài dim; U trả lại |
| 439 | Khung nhìn › ⊟ Mặt cắt: vẽ đường cắt ngang qua quạt (cắt các cung + vài trục quạt); rồi mặt đứng nhìn qua cung | Khung mặt cắt có vạch trục A, B, C (cung) + các trục quạt bị cắt, đúng thứ tự trái → phải; mặt đứng: cung bị cắt cả hai phía |
| 440 | ⌗ Trích đoạn một vùng đi qua cung A + vài trục quạt; trích đoạn một vùng trên lưới xoay 30° / cánh chữ L | Khung trích đoạn có khúc cung A (phóng đúng tỷ lệ) + bóng tên; trục cánh xiên có chuỗi dim vuông góc trục (số thật), chữ đọc xuôi |
| 441 | Lưới "Tròn" → Cột T quét mọi giao trục | Cột tại mọi giao trục quạt × cung, một cạnh hướng về tâm |
| 442 | Bảng lưới với mẫu Quạt / Tròn | Ảnh xem trước có dim góc + dim bán kính |
| 443 | Bản vẽ cũ lưới vuông góc: làm lại F 401 (trích đoạn, mặt cắt, mặt đứng) + F 420 (dim tự động) | Y hệt trước |
| 444 | (G5a — tường cong) Vẽ ARC bán kính 5000 góc 90° → tab Tường › Line → Tường (`TPA_WALL_FROMCURVE`) → chọn cung, kiểu tường dày 200 | Tường cong đúng theo cung, mép trong / ngoài / hatch liền mạch (phóng to không thấy gãy khúc); dòng lệnh báo dài ≈ 7,85 m |
| 445 | Vẽ polyline: đoạn thẳng 3000 → cung (A trong lệnh PLINE) → đoạn thẳng → Line → Tường; vẽ thêm CIRCLE R4000 → Line → Tường | Tường liền một khối, chỗ nối thẳng – cong không hở; đường tròn → tường tròn kín |
| 446 | Bảng thống kê tường (`TPA_WALL_SCHEDULE`) cho tường cung ở F 444 (tường giữa tim, cao 3000, có trát hai mặt) | Dài = 7,85 m (= 3,1416 / 2 × 5,0 m); xây = 7,854 × 0,2 × 3,0 = 4,71 m³; trát mặt trong = 3,1416 / 2 × 4,9 × 3,0, mặt ngoài = 3,1416 / 2 × 5,1 × 3,0 (khớp tính tay) |
| 447 | Chèn cửa D1 900 lên giữa tường cong; rê cửa dọc cung tới sát đầu tường | Bóng cửa bám cung, má cửa hướng về tâm cung, ký hiệu cánh đúng; không vượt quá đầu cung (nách); không chồng cửa khác trên cùng cung |
| 448 | Tường cong có cửa → MIRROR (giữ bản gốc / xóa bản gốc); ROTATE 30°; MOVE | Tường lật / xoay đúng, cung không bị lộn chiều, cửa vẫn đúng chỗ, mép trong / ngoài đúng phía |
| 449 | Lưới mẫu "Quạt 90°" (hoặc "Tròn") → Áp tường lên lưới (`TPA_WALL_ASSIGN`) → chọn cả lưới | Tường cong trên mọi nhịp cung A / B / C (tách tại trục quạt), tường thẳng trên trục quạt; tự nối ở giao; chạy lại lần 2 → không tạo trùng |
| 450 | Mặt cắt cắt ngang qua tường cong; mặt đứng nhìn vào mặt cong | Mặt cắt có vùng cắt tường cong đúng bề dày (hai chỗ nếu cắt qua hai lần); mặt đứng là MỘT hình chữ nhật liền (không có vạch đứng dày đặc), lỗ cửa liền |
| 451 | Tag tường (`TPA_TAG_WALL`) + Dim tự động trên mặt bằng có tường cong | Đúng MỘT tag trên mỗi cung, ở giữa cung; dim chi tiết không có điểm lạ do tường cong |
| 452 | Dựng 3D (`TPA_3D_BUILD`) có tường cong + cửa | Khối tường cong liền mạch, lỗ cửa đúng chỗ |
| 453 | Bản vẽ cũ (chỉ tường thẳng): ⟳ cập nhật, thống kê, tag, 3D | Y hệt trước |
| 454 | (G5b) Tường cong ở F 444 → bấm chọn một nét mép tường (LIST hoặc Properties) | Nét mép / trát là polyline có CUNG (vài đỉnh, không phải hàng trăm đỉnh); hatch bám cung |
| 455 | Vẽ tường (`TPA_WALL_DRAW`): bấm 2 điểm (đoạn thẳng) → gõ C (Cung) → rê chuột → bấm điểm | Lúc rê thấy tường cong tiếp tuyến đoạn thẳng chạy theo con trỏ; bấm → cung nối trơn |
| 456 | Tiếp F 455: gõ Q (Qua) → bấm điểm trên cung → bấm điểm cuối; gõ T (Thẳng) → bấm điểm; Enter | Cung qua đúng 3 điểm; đoạn sau thẳng lại; tường liền một khối, dòng lệnh báo dài đúng |
| 457 | Vẽ tường mới: điểm đầu → C (Cung) ngay từ đầu → bấm điểm trên cung → bấm điểm cuối → bấm thêm 1 điểm → Đ (Đóng) | Đoạn đầu cung 3 điểm, đoạn sau cung tiếp tuyến, Đóng khép bằng cung tiếp tuyến về điểm đầu |
| 458 | Bấm chọn tường cong → grip ở GIỮA cung → kéo ra / vào → thả; kéo về đúng giữa dây cung | Cung phồng / dẹt theo chỗ thả, hai đầu đứng yên, cửa trên cung giữ chỗ; về giữa dây cung → thành tường thẳng; U trả lại |
| 459 | Lưới "Quạt 90°" → Dầm › Trục (quét khung cả lưới) | Dầm cong trên mọi nhịp cung A / B / C, dầm thẳng trên trục quạt; nét đứt chạy liền theo cung (không vụn), giao dầm trim sạch |
| 460 | Vẽ dầm (`TPA_BEAM_DRAW`): điểm đầu → gõ Cung → bấm điểm cuối → rê bấm điểm trên cung | Lúc rê thấy dầm cong; tạo dầm cong qua điểm đó; vẽ tiếp từ điểm cuối |
| 461 | Bảng thống kê cấu kiện có dầm cong R = 6 m quét 90°, dầm 220 × 400 | Dài = 9,42 m (= 3,1416 / 2 × 6), bê tông = 0,22 × 0,4 × 9,42 (trừ cột / sàn như dầm thẳng) |
| 462 | MIRROR / ROTATE dầm cong; ⟳ | Dầm lật / xoay đúng, cung không lộn chiều |
| 463 | Mặt cắt cắt qua dầm cong; Dựng 3D | Vùng cắt dầm đúng chỗ; 3D dầm cong liền khối |
| 464 | Tường cong bao quanh một phòng hình quạt 90° bán kính 5 m (đo tới tim / mặt trong) → Sàn (bấm trong vùng) + Phòng (bấm trong vùng) | Biên sàn / phòng là polyline có cung; diện tích khớp tính tay theo công thức hình quạt (π × R² / 4 với R tới mặt biên) — không hụt |
| 465 | Bản vẽ cũ chỉ có dầm / sàn / phòng thẳng: ⟳, thống kê | Y hệt trước (diện tích, chiều dài, nét vẽ) |
| 466 | (G6 — đi theo lưới) Lưới nhà phố → Cột › T (mọi giao trục), Dầm › Trục (mọi nhịp), Áp tường lên lưới; đặt thêm một cột biên lệch tâm (hút nút rồi gõ lệch) | Chuẩn bị cho F 467–475 |
| 467 | Bấm chọn lưới → mini panel trục 2 → khoảng 3600 → 4200 → Enter | Dòng lệnh "Cấu kiện gắn lưới sẽ đi theo: … cột, … dầm, … tường [Dời theo/Bỏ qua lần này]" → Enter: trục 2…5 dịch +600, cột / dầm / tường trên các trục đó dịch theo, cột biên vẫn sát mép (giữ độ lệch), tường nối lại, dầm trim lại |
| 468 | U (một lần) | Lưới + mọi cấu kiện về như trước |
| 469 | Làm lại F 467 nhưng gõ B (Bỏ qua lần này) | Lưới đổi, cấu kiện đứng yên; lần sửa sau vẫn hỏi (vẫn gắn) |
| 470 | Mini panel trục 2: đổi tên 2 → 9 | Dầm "B/1-2" thành "B/1-9" (tên tự đặt), không dời gì thì không hỏi |
| 471 | Xóa trục 3 (mini panel › Xóa trục) | Cột / dầm / tường trên trục 3 đứng yên, dòng lệnh liệt kê "bỏ gắn lưới — … không còn"; sửa lưới lần sau chúng không dời nữa |
| 472 | MOVE tay một cột ra xa nút (giữa nhịp) rồi sửa khoảng trục | Cột đó không dời, dòng lệnh báo "bỏ gắn — đã bị dời khỏi nút"; cột MOVE nhẹ (< 600 mm) vẫn đi theo |
| 473 | Lưới "Quạt 90°" có cột hướng tâm + dầm cong (F 459) → bảng lưới: đổi bước quạt / bán kính cung | Cột dời + xoay theo trục quạt (vẫn hướng tâm), dầm cong theo cung mới |
| 474 | Bảng lưới: bỏ tick "Cột / dầm / tường gắn lưới đi theo khi sửa lưới" → OK; sửa khoảng trục | Không hỏi, cấu kiện đứng yên; tick lại → đi theo như cũ |
| 475 | Bản vẽ có 2 tầng (2 mặt bằng, 2 block lưới) → sửa khoảng trục | Cấu kiện cả hai tầng dời đúng theo lưới của tầng mình |
| 476 | (G7) Khung nhìn › ⊟ Mặt cắt → gõ T (Trục) → bấm sát trục B → bấm phía nhìn → Enter → bấm điểm đặt | Đường cắt chạy hết trục B; ký hiệu "B"; khung "MẶT CẮT DỌC TRỤC B" có cột / dầm / tường trên trục B bị cắt |
| 477 | Như F 476 nhưng bấm sát một trục cung (lưới quạt) | Dòng lệnh báo "trục … là cung — mặt cắt dọc chỉ cho trục thẳng", không tạo gì |
| 478 | Bảng lưới: gõ tên "Nhà phố của tôi" dưới Mẫu nhanh → Lưu mẫu → OK; mở bản vẽ MỚI → bảng lưới | Danh sách mẫu có "★ Nhà phố của tôi"; Dùng mẫu → đúng lưới đã lưu |
| 479 | Chọn mẫu ★ → Xóa mẫu; lưu lại cùng tên với lưới khác | Mẫu biến khỏi danh sách; lưu cùng tên → thay mẫu cũ (không ra 2 mẫu) |
| 480 | Bấm chọn dầm cong (F 459) → bảng nhỏ: ô Dài | Hiện dài CUNG; gõ 6000 → dầm cong dài 6 m theo cung, vẫn cùng góc quét, điểm đầu đứng yên |
| 481 | Lưới quạt có dim tự động (F 438) đặt trong khung mặt bằng | Tên bản vẽ nằm dưới dim quạt / cung, không đè |
| 482 | (I9 — mỗi trục một block) Mở bản vẽ có lưới cũ → bảng lưới → OK | Lưới y hệt; bấm vào một trục chỉ sáng MỘT trục; LIST ra block `TPA_TRUC_…` |
| 483 | Bấm đúp bóng trục 2 → hộp EATTEDIT → sửa thành 9 → OK | Hộp chỉ có TEN (và TEN_2 nếu hai đầu bóng) của trục 2; trục đổi tên 9 ở mọi tầng + khung nhìn; tab Trục & Cos thấy 9 |
| 484 | Sửa TEN trục 3 thành "1" (trùng trục khác) | Dòng lệnh báo trùng tên, bóng về "3" |
| 485 | MOVE trục 2 sang phải 600 (bật Ortho) | Khoảng 1–2 tăng 600, trục 3…5 dịch theo; cột / dầm / tường gắn lưới dời theo NGAY (không hỏi); dòng lệnh báo số cấu kiện |
| 486 | U một lần sau F 485 | Lưới + cấu kiện về như cũ |
| 487 | Chọn cửa sổ CẢ lưới → MOVE 5000 | Cả lưới dời (khung mặt bằng / dim đi theo lưới), khoảng trục không đổi |
| 488 | ROTATE riêng trục B 10° | Dòng lệnh báo không nhận; trục B về như cũ |
| 489 | ERASE trục 3 | Trục 3 biến khỏi lưới chung (mọi tầng); cấu kiện trên trục 3 đứng yên + báo bỏ gắn |
| 490 | COPY trục 2 sang phải 1200 | Thêm trục "2a" song song cách 1200 (tên tự đặt) ở mọi tầng; bấm đúp bóng 2a đổi thành 2B → trục đổi tên 2B |
| 491 | Chọn cửa sổ cả lưới → COPY sang chỗ trống | Thêm một chỗ đặt lưới mới (dùng chung tên + nhịp); sửa khoảng ở lưới gốc → lưới mới đổi theo |
| 492 | Bấm chọn một trục → mini panel; kéo grip giữa trục | Panel đúng trục đó; grip chỉ có 3 điểm (đầu, giữa, cuối) — kéo giữa = đổi khoảng như trước |
| 493 | Tường › Áp tường lên lưới → chọn 2 block trục | Chỉ dựng tường trên 2 trục đó, tường gắn lưới |
| 494 | Gửi file cho máy không có TP-Arch: đổi tên một trục, MOVE một trục, ERASE một trục → lưu → tab Đối tác › Quét → Áp hết | Bảng có 3 dòng "Trục lưới"; áp xong lưới chung đổi đúng 3 việc, cấu kiện đi theo |
| 495 | (G8 — thêm hệ trục từ nét CAD) Bản vẽ có lưới nhà phố (1–4, A–D); vẽ cạnh đó 2 họ LINE xiên 45° / 135° (mỗi họ 3–4 nét) → tab Trục & Cos › ⚙ Thiết lập lưới trục… | Bảng có nút cam "＋ Thêm từ nét CAD…" dưới các nút thêm; ô "Các trục xếp sang PHẢI…" đọc đủ chữ (xuống dòng); nút "+ Song song" không bị cắt |
| 496 | Bấm "＋ Thêm từ nét CAD…" → quét chọn các nét xiên → Enter | Bảng mở lại: ghi chú "Đã thêm … trục từ … nét …", 2 nhóm mới ở cuối danh sách (đang chọn), tên đánh tiếp (không trùng 1–4, A–D); ảnh xem trước có hệ xiên cạnh lưới cũ |
| 497 | Bấm "Cập nhật lưới" | Trục xiên nằm ĐÚNG đè lên nét CAD (block trục có bóng tên), lưới cũ giữ nguyên; dòng lệnh hỏi xóa nét gốc → Enter (Không) giữ nét |
| 498 | Mở lại bảng → "＋ Thêm từ nét CAD…" → chọn lại đúng các nét cũ (đã thành trục) | Dòng lệnh báo "… nét đều trùng trục đã có — không thêm trục nào", bảng mở lại như cũ |
| 499 | Tab › Nét CAD → trục… → chọn vài nét mới → Enter ở câu "[Thêm vào lưới/Thay lưới]" | Như F 496–497 (thêm, không thay); gõ T thay vì Enter = thay cả lưới như trước |
| 500 | Bản vẽ có 2 mặt bằng (2 chỗ đặt lưới) → thêm nét cạnh mặt bằng tầng 2 | Hệ trục mới nằm đúng chỗ nét ở tầng 2; tầng 1 cũng có hệ trục đó ở vị trí tương ứng |
| 501 | (Tầng hầm) Tab Trục & Cos › Thiết lập tầng & cao độ… → Cos tầng 1 = 0, tick Có Nền -450, Cao các tầng "3600 3x3300", Tầng hầm "3000 3300" → Tạo tầng | Bảng: Mái, Tầng 4…1, Nền, Hầm 1 (-3.000), Hầm 2 (-6.300); cột Loại ghi Hầm / Nền / Mái |
| 502 | Nhìn ảnh xem trước | Có vạch nâu "mặt đất" ở -0.450 + gạch đất; vùng dưới tô nâu nhạt; Hầm 1 / Hầm 2 chữ xanh dương, cos -3.000 / -6.300 hiện rõ; dim cao 3000 / 3300 bên trái |
| 503 | Bấm dòng Hầm 1; chọn ô Tầng đang vẽ = Hầm 1 | Dòng Hầm 1 sáng vàng trên ảnh; dòng chữ dưới ô: "Tường mới: chân tường -3.000, cao tường mặc định 2600" (= 3000 − dầm 400, KHÔNG phải 2150); cột Cao tầng của Hầm 1 = 3000 |
| 504 | Bấm "+ Thêm tầng hầm" | Thêm "Hầm 3" ở cuối bảng, cos -9.600 (cao bằng Hầm 2), ảnh xem trước dài xuống |
| 505 | Ô Cos của Hầm 3: gõ "-9" → Enter; rồi gõ "-9500" → Enter; rồi gõ "abc" → Enter | -9.000 → -9.500 → giữ -9.500 (gõ sai không đổi) |
| 506 | Lưu cao độ → tab Trục & Cos | Danh sách có hầm; ảnh nhỏ trên tab cũng có mặt đất + hầm; chọn Tầng đang vẽ = Hầm 1 → vẽ tường: chân -3.000 |
| 507 | Mở lại bảng | Ô Tầng hầm gợi ý "3000 3300 3200" (theo khung đã lưu), không mất hầm |
| 508 | (Tách tường) Vẽ tường kín chữ nhật 10 × 6 m kiểu T100 (Vẽ tường, gõ C để khép) → bấm chọn tường | Mini panel tường có nút "✂ Tách đoạn (đổi kiểu riêng)" |
| 509 | Bấm "✂ Tách đoạn" → gõ C → bấm vào cạnh trên | Cạnh trên thành tường riêng, đang được chọn (sáng), mini panel hiện cho đoạn đó; 3 cạnh còn lại vẫn là một tường; góc nối liền |
| 510 | Trên mini panel đổi Kiểu sang T200 | Chỉ cạnh trên dày 200, nối góc với hai cạnh bên vẫn kín (tự trim) |
| 511 | U (một lần) rồi U nữa | Lần 1: về T100; lần 2: cạnh trên nhập lại thành tường kín như cũ |
| 512 | Tab Tường › ✂ Tách tường → chọn một tường thẳng 6 m có 1 cửa ở giữa → bấm 2 điểm cách đầu 1 m và 2,5 m | Đoạn 1,5 m tách ra được chọn; cửa giữ đúng chỗ (nằm ở đoạn còn lại), không bị mất / nhân đôi |
| 513 | ✂ Tách tường → bấm 1 điểm ngay trên một cửa → Enter | Tường cắt đôi; dòng lệnh báo "Cửa … nằm vắt qua chỗ cắt"; cửa nằm gọn trong một đoạn |
| 514 | Tách một tường cong (vẽ Cung) tại giữa cung → Enter | Hai đoạn vẫn là CUNG trơn (không gãy khúc), nối liền nhau; thống kê tường tổng dài không đổi |
| 515 | (Xem trước tách) ✂ Tách tường → rê chuột dọc tường | Vòng tròn đỏ chạy theo con trỏ, nằm đúng trên đường vẽ tường |
| 516 | Bấm điểm 1 → rê chuột | Đoạn sẽ tách ra (giữa điểm 1 và con trỏ) hiện hai mép màu cam + vòng đỏ hai đầu; gõ C ở bước đầu rồi rê → cả cạnh dưới con trỏ sáng cam |
| 517 | (Gộp) Vẽ 2 tường T100 thẳng hàng nối đầu nhau, 1 cửa ở tường thứ hai → bấm tường 1 → mini panel "⧉ Gộp" → bấm tường 2 | Thành MỘT tường thẳng (bấm chọn sáng cả hai đoạn); cửa đúng chỗ; thống kê tường tổng dài không đổi |
| 518 | Gộp tường T100 với tường T200 | Dòng lệnh: "khác kiểu / khác bề dày — đổi cho cùng kiểu rồi gộp", không đổi gì |
| 519 | Tab Tường › ⧉ Gộp tường → chọn 2 tường tạo góc L (vẽ riêng) | Thành một tường chữ L, góc liền |
| 520 | (Bo góc) Tường chữ L (một tường) dày 200 → ◠ Bo / vát góc → gõ B (Bánkính) 1000 → rê chuột gần góc | Xem trước tường có góc cong; bấm → góc thành cung, mặt trong cong R1000 (đo bằng DIMRADIUS ở mép trong = 1000), như ảnh "tường fillet" |
| 521 | Trong cùng lệnh gõ V (Vát) → 600 → bấm một góc khác | Góc vát chéo, mặt trong vát 600 mỗi phía như ảnh "tường chamfer"; Enter xong; U một lần → cả hai góc về như cũ |
| 522 | Hai tường riêng cùng kiểu tạo góc L → ◠ Bo góc → bấm gần góc | Tự gộp thành một tường rồi bo; dòng lệnh báo "Hai tường ở góc đã gộp…" |
| 523 | Bo R quá lớn (vd. 5000 với cạnh 2 m) | Dòng lệnh báo "Bán kính quá lớn so với cạnh tường", không đổi |
| 524 | (Tab Dự án) Mở bản vẽ cũ có ô "Cos ±0.000 =" đã ghi → tab Dự án | Còn 4 ô: Tên công trình, Chủ đầu tư, Địa điểm, Ghi chú; Ghi chú có dòng "Cos ±0.000 = …" (chuyển từ ô cũ); không còn Đơn vị thiết kế / Người vẽ / Các bước tiếp theo |
| 525 | Gõ Ghi chú 2 dòng (Enter xuống dòng) → Lưu | Lưu được, mở lại bản vẽ vẫn còn đủ 2 dòng |
| 526 | ⚙ Tiêu chuẩn (tab Cài đặt) › 7. Khung tên: gõ Đơn vị thiết kế, Người vẽ → Lưu vào bản vẽ → Khung bản vẽ mới | Ô THIẾT KẾ / NGƯỜI VẼ của khung tên đúng chữ vừa gõ; để trống → lấy chữ cũ của dự án |
| 527 | Tab Dự án › ⤓ Lưu hồ sơ… | Hộp lưu gợi ý "<tên công trình>.tpaproj" cùng thư mục bản vẽ; dòng lệnh liệt kê các mục thiết lập + số file thư viện |
| 528 | Máy khác (hoặc bản vẽ mới trống) → ⤒ Nạp hồ sơ… → chọn file → Enter (Nạp) → Enter (Thêm file chưa có) | Tab Dự án / Trục & Cos / Cài đặt / kiểu tường / kiểu cửa / kịch bản giống máy đã lưu; thư viện cửa / ký hiệu / mẫu lưới ★ có đủ; dòng lệnh báo đường dẫn bản sao lưu |
| 529 | Nạp file không phải hồ sơ (đổi đuôi một file .txt thành .tpaproj) | Báo "File không phải hồ sơ dự án TP-Arch", không đổi gì |
| 530 | ↺ Về mặc định của tool → Enter | Không làm gì (mặc định Không) |
| 531 | ↺ Về mặc định của tool → C (Có) | ⚙ Tiêu chuẩn + kịch bản về mặc định; thông tin dự án, tầng, lưới, kiểu tường / cửa, tường đã vẽ giữ nguyên; báo file sao lưu |
| 532 | ⤒ Nạp hồ sơ… → chọn file sao lưu vừa báo (trong %AppData%\TPArch\Backups) | Thiết lập trở lại như trước khi về mặc định |
| 533 | (Giao diện mới 27/10 lần 2) Mở tab Dự án | Icon Lưu (đĩa mềm) bên phải chữ "Dự án", mờ; đáy tab không còn thanh Lưu / Bỏ thay đổi; thẻ Hồ sơ có 3 nút icon Xuất / Nạp / Gốc |
| 534 | Gõ một chữ vào Tên công trình | Icon Lưu sáng màu cam; rê chuột hiện "Lưu vào bản vẽ"; bấm → lưu, icon mờ lại |
| 535 | Tab Chú thích | Cùng icon Lưu cạnh tên tab, hoạt động như 534 |
| 536 | Xuất → lưu hồ sơ vào một thư mục khác thư mục bản vẽ (vd. D:\HoSo) | Lưu được; dòng lệnh "đã xuất …" |
| 537 | Nạp | Hộp mở ngay thư mục D:\HoSo, ô tên file chọn sẵn hồ sơ mới nhất; Nạp chạy như 528 |
| 538 | Bản vẽ khác chưa xuất / nạp lần nào trên máy mới → Nạp | Hộp mở ở thư mục của bản vẽ |
| 539 | (Tầng đang vẽ 27/10) Mở palette, chọn lần lượt các tab | Đầu khung cạnh logo có ô "▽ Tầng 1 ±0.000 ⌄" ở MỌI tab (chữ "TP-Arch" không còn ở đó) |
| 540 | Bấm ô tầng | Danh sách tầng cao → thấp, tầng đang vẽ có vạch cam; dòng "Theo khung đang xem ✓", "Thiết lập tầng…", dòng "Tường mới: chân …, cao …"; bấm ra ngoài là đóng |
| 541 | Chọn Tầng 2 trong danh sách → vẽ tường | Ô đổi "Tầng 2 +3.600"; tường mới chân +3.600; mini panel vẽ tường ghi Tầng 2 |
| 542 | Tab Trục & Cos | Không còn thẻ "Tầng đang vẽ"; bấm một dòng tầng → dòng đó có vạch cam, ô đầu khung đổi theo |
| 543 | Nhìn thanh trạng thái AutoCAD (đáy màn hình) | Có ô "Tầng 2  +3.600"; ẩn palette vẫn thấy |
| 544 | Bấm ô đó trên thanh trạng thái | Menu: các tầng (tầng đang vẽ có ✓), Theo khung đang xem, Thiết lập tầng…; chọn tầng → ô palette + ô trạng thái cùng đổi |
| 545 | Đặt mặt bằng mọi tầng (Trục & Cos › Đặt mặt bằng… → M) → PAN / ZOOM sang khung "MẶT BẰNG TẦNG 2" | Dòng lệnh "tầng đang vẽ → Tầng 2 (+3.600), theo khung đang xem"; hai ô tầng đổi; vẽ tường ở đó → thuộc Tầng 2 |
| 546 | Đang ở khung Tầng 2, chọn tay Tầng 3 → PAN nhẹ trong khung Tầng 2 | Giữ Tầng 3 (chỉ đổi khi sang khung khác) |
| 547 | Bỏ ✓ "Theo khung đang xem" → PAN sang khung tầng khác | Không tự đổi; đóng mở AutoCAD vẫn nhớ đã tắt |
| 548 | Gõ TPA_LEVEL_UP / TPA_LEVEL_DOWN (hoặc 'TPA_LEVEL_UP giữa lệnh vẽ tường) | Lên / xuống một tầng, dòng lệnh báo tầng mới; ở tầng cao nhất báo "đang ở tầng cao nhất" |
| 549 | Cuộn tab dài (Trục & Cos, Tiêu chuẩn), mở ô chọn kiểu trên mini panel tường / bảng kiểu tường | Thanh cuộn mảnh tối, dày lên khi rê chuột; ô chọn nền tối, danh sách tối bo góc, mục đang chọn chữ cam; ô gõ được (vd. bảng kiểu tường) vẫn gõ được |
| 550 | (Thao tác vẽ 27/10) Mở AutoCAD lần đầu sau khi cài | Dòng lệnh "đã cài gõ tắt (TT vẽ tường, CC cửa…)"; gõ TT + Space → bắt đầu vẽ tường |
| 551 | Bấm ⌨ (đầu palette) | Bảng Phím tắt: danh sách lệnh (Nhóm / Lệnh / Gõ tắt), ô tìm, phần "Trong lúc vẽ" (Tab, F, V, Tab, G, T), Space xong · Esc hủy |
| 552 | Đổi gõ tắt Vẽ tường thành W1 → Lưu → gõ W1 | Vẽ tường; gõ TT không còn |
| 553 | Gõ tắt trùng nhau (hai lệnh cùng AA) | Chữ đỏ báo trùng, nút Lưu mờ; gõ tắt L (trùng LINE) → chữ vàng "đè lệnh AutoCAD LINE", vẫn lưu được |
| 554 | Vẽ tường: bấm điểm đầu → rê | Tường tạm nét đứt cam (hai mép + hai đầu) chạy theo con trỏ ngay đoạn đầu; tường thật vẽ xong mới thành nét liền |
| 555 | Đang rê, bấm Tab (không động chuột) | Nét đứt đổi ngay theo đường vẽ mới (mép trái / tim / mép phải); bấm F → lật phía ngay |
| 556 | Vẽ vài đoạn → bấm Space | Kết thúc, tạo tường (như Enter) |
| 557 | Đặt cửa: rê trên tường | Cửa tạm màu cam; F lật bản lề, V mở vào / ra, G bật / tắt hút giữa — không cần Enter (22/12: bỏ mũi tên — dòng 2047) |
| 558 | Bước kéo 100 → rê cửa gần nách phải | Số dim phía nách GẦN luôn tròn 100 (100, 200, …), không ra 170 |
| 559 | Đang rê cửa → bấm Tab | Ô gõ số hiện ĐÈ lên số dim phía nách gần; gõ 150 → Enter → cửa đặt cách nách 150; Tab trong ô → sang nách bên kia; Esc → thôi |
| 560 | Đặt cửa → Space | Kết thúc lệnh |
| 561 | Bấm chọn tường → mini panel → kéo panel sang góc phải → đổi Kiểu, bấm lật, chọn tường khác | Panel đứng yên ở góc phải, không nhảy |
| 562 | Đóng mở AutoCAD → chọn tường / vẽ cửa | Mọi mini panel (tường, cửa, cột…) hiện ở góc vừa kéo tới |
| 563 | Tab Tường | Nút "Vẽ tường" cam đặc (nút chính); "Theo lưới", "Từ nét CAD" xám có icon; hàng icon SỬA (tách, gộp, bo góc, trim, xóa) có tên khi rê chuột; dòng phím [Tab] đường vẽ [F] lật phía [Space] xong |
| 564 | Danh sách Kiểu tường | Mỗi dòng: hình cấu tạo (gạch chéo + lớp trát, T220 dày gấp đôi T110) + mã + bề dày tổng; rê chuột hiện mô tả; mini panel tường cũng có hình |
| 565 | Tab Cửa | Nút "Đặt cửa" cam đặc; Dời / Lật / icon xóa; dòng phím theo bảng Phím tắt |
| 566 | Đổi phím Lật thành Q ở bảng Phím tắt → vẽ tường | Q lật phía; dòng nhắc + dòng phím trên tab hiện Q |
| 567 | (Sửa lỗi Ctrl+Z 27/10) Bật "Theo khung đang xem" → vẽ một LINE → PAN / ZOOM qua lại nhiều khung mặt bằng → Ctrl+Z một lần | LINE vừa vẽ mất ngay (một lần Ctrl+Z = một thao tác như AutoCAD thường) |
| 568 | Mở tab Trục & Cos / Tường / Dự án, đổi tầng ở ô đầu palette vài lần, bấm qua các tab → vẽ CIRCLE → Ctrl+Z | CIRCLE mất ngay sau một lần; lệnh UNDO › Back không hiện bước lạ |
| 569 | (Chỉnh 27/10 lần 2) Ô tầng đầu palette | Icon ▽ cam thẳng hàng giữa với chữ "Tầng 2" |
| 570 | Tab Tường › Kiểu tường; mini panel tường › ô Kiểu | Mỗi dòng: mã (T100) → hình cấu tạo có khung đủ 4 cạnh → bề dày; trong ô chọn của mini panel các phần thẳng hàng |
| 571 | Bấm chọn tường / cửa / cột → mini panel; vẽ tường | Dòng phím viết hoa chữ đầu: "Tab Sửa kích thước · Esc Bỏ chọn" (không còn "gõ số dim", "đổi ô = áp ngay"); tab Tường: "Đường vẽ · Lật phía · Xong" |
| 572 | (Sửa tường 27/10) Tường ngang liền + vách phòng trên và vách phòng dưới cùng một chỗ (vẽ riêng, chạm tường ngang) → Trim giao | Hai vách dừng ở hai mặt tường ngang; tường ngang hở mép hai bên đúng bề rộng vách; không còn hatch chéo chữ X, không đứt nét |
| 573 | Tường có trát, một đầu để hở (không chạm tường nào) | Đầu tường có lớp vữa bọc: nét trát hai mặt kéo qua đầu lõi bằng lớp trát và nối với nhau; tường trát một mặt cũng bọc kín đầu |
| 574 | (Sửa Tab nhập dim 28/10) Chọn tường A → Tab, Esc → chọn tường B → Tab | Ô số mở ở dim ĐẦU của tường B (không nhảy vào dim giữa chừng); ô không tự tắt ngay khi vừa hiện |
| 575 | Chọn cửa → Tab → gõ số → Enter | Cửa dời đúng khoảng cách; mini panel đứng yên |
| 576 | Đặt cửa: rê gần nách, bật OSNAP (Nearest) → Tab | Ô số nằm ĐÚNG trên số dim phía nách gần (không lệch theo điểm hút) |
| 577 | Vẽ tường, bật Dynamic Input (F12): gõ 3600 → Tab → gõ 90 → Enter | Tab chuyển sang ô góc của AutoCAD như bình thường (không đổi đường vẽ); tường dài 3600, góc 90°. Không gõ gì mà bấm Tab → đổi đường vẽ như cũ |
| 578 | (Sửa 28/10) Đặt cửa: rê cửa lên tường → Tab | Cửa tạm + hai dim tạm VẪN HIỆN đứng yên trong lúc gõ số; dim đang gõ tô cam; trong ô bấm Tab → dim bên kia tô cam; Esc → rê tiếp, hình tạm chạy theo chuột |
| 579 | Tab Tường › Kiểu tường; mini panel tường › ô Kiểu | Hình mỗi kiểu đúng thiết lập: hatch đúng mẫu của vật liệu (Gạch nung ANSI31 gạch chéo, Gạch không nung CROSS dấu cộng, AAC NET3 lưới tam giác, Tấm tường / Panel không hatch), có dải vữa hai mặt khi kiểu có trát (vữa ngoài nét đậm hơn); đổi mẫu hatch vật liệu ở ⚙ → hình đổi theo |
| 580 | Kiểu tường mã dài (vd. 20_T230, 20_T110) | Mã không đè lên hình: hình bám phải cạnh bề dày, mã dài quá thì cắt "…"; rê chuột thấy đủ: dày · vật liệu · trát · mô tả |
| 581 | (Sửa 28/10 lần 2) Đặt cửa → Tab nhiều lần liên tiếp (gõ số, Enter; lại Tab…), cả khi đã dời bảng / đổi màn hình | Ô số LUÔN nằm đè lên số dim đang tô cam (không nhảy lên góc trên trái màn hình) |
| 582 | Mở AutoCAD, palette đang hiện sẵn tab Tường | Hình mẫu mỗi kiểu có đúng hoa văn hatch của vật liệu ngay (không phải mọi kiểu cùng gạch chéo); ⚙ › Vật liệu đổi mẫu (vd. Gạch nung → NET) → hình kiểu dùng vật liệu đó đổi theo |
| 583 | (28/10) Bấm chọn một tường hở có trát (ngang) → mini panel hàng "Vữa đầu": bỏ ô Trái | Đầu trái hết lớp vữa bọc: nét trát dừng bằng đầu tường (khép bằng nét ngắn), đầu phải vẫn bọc; Ctrl+Z một lần là về như cũ |
| 584 | Tường đứng → hàng "Vữa đầu" ghi Dưới / Trên; chọn nhiều tường rồi bỏ ô | Mỗi tường tắt đúng đầu dưới / trái của nó; tường kín hoặc không trát → không có hàng "Vữa đầu" |
| 585 | Bấm chọn tường thẳng | Grip dời tường (ô vuông giữa) nằm ĐÚNG giữa tim tường; tường có cửa ở giữa → grip lùi ra ngoài mép cửa, vẫn trên tim |
| 586 | (28/10) Bấm chọn tường hở có trát → mini panel | Hàng "Vữa đầu": hai ô Trái / Phải cùng một hàng, thẳng nhau và thẳng mép trái với "Không trim giao" + các ô nhập; ô Kiểu hiện đủ mã → hình → bề dày (không bị cắt "1.") |
| 587 | (28/10) Tường có trát → đặt cửa | Hai má cửa có lớp vữa: lõi tường (hatch + mép) lùi vào bằng lớp trát, nét trát quay vào má và nối hai mặt ngay mép cửa; ký hiệu cửa vẫn đúng chỗ |
| 588 | Bấm chọn cửa đó → mini panel "Vữa má cửa" → bỏ "Bọc hai má" | Má cửa cắt thẳng như cũ (lõi tới mép cửa, không nét trát quay vào); chọn lại → có vữa; Ctrl+Z một lần là về |
| 589 | Cửa trên tường KHÔNG trát | Không có ô "Vữa má cửa"; cửa cắt thẳng như cũ |
| 590 | (28/10) Tab Cửa | Bố cục như tab Tường: nút chính "Đặt cửa" → hai nút phụ có icon "Thư viện" / "Thay cửa" → hàng SỬA toàn icon (Dời, Lật bản lề, \| Xóa) → Kiểu cửa; không còn mục "Thư viện cửa" riêng |
| 591 | Tab Cửa › Kiểu cửa | Mỗi dòng: mã → ký hiệu cửa thu nhỏ (1 cánh có cung, 2 cánh, cửa trượt, cửa sổ, lỗ thủng — đúng ký hiệu của kiểu) bám phải → kích thước; mô tả hiện khi rê chuột; mã dài không đè hình |
| 592 | Bấm chọn một cửa → mini panel | Ô Kiểu: mã → ký hiệu → kích thước; hàng icon Lật bản lề / Mở vào / ra / Dời cửa, Xóa ở cuối — thẳng hàng như bảng tường |
| 593 | (Sửa 28/10) Bấm chọn một cửa → mini panel: bấm lần lượt Lật bản lề, Mở vào / ra, đổi Kiểu, bỏ / chọn "Bọc hai má", Tab gõ số dim + Enter | Sau MỖI thao tác cửa đổi ngay và mini panel VẪN MỞ, cửa vẫn được chọn (grip xanh) để sửa tiếp; Ctrl+Z một lần lùi đúng một thao tác |
| 594 | Như 593 trên bản vẽ CÓ bảng thống kê cửa | Bảng cập nhật ngay, mini panel vẫn mở; không thêm bước UNDO thừa |
| 595 | Mini panel cửa → Dời cửa → rê, bấm đặt (hoặc Esc) / kéo grip cửa | Xong là cửa được chọn lại, mini panel hiện lại |
| 596 | (28/10, sửa lần 4) Tường ngang + tường đứng chạm vào (chữ T, có trát) → F1 → gõ T (dòng lệnh đổi "· bo đặc") → gõ R → 300 → bấm tường đứng rồi tường ngang, phía bên trái chân tường đứng | Khi rê tường thứ hai: cung bo tạm màu cam ở góc phía chỗ bấm; bấm → góc trong lấp đặc: mép lõi cung R300, hatch phủ phần lấp, nét trát theo cung, tường ngang hở mép đoạn bị lấp; hai tường VẪN RIÊNG; Ctrl+Z một lần là về |
| 597 | Không còn icon / gõ tắt "Bo góc đặc" (BD) riêng | Tab Tường và mini panel không có icon Bo góc đặc; gõ BD báo lệnh không có (máy cũ: bảng Phím tắt tự bỏ BD) |
| 598 | F1 (đang bo đặc) → bấm 2 tường chữ T CHƯA chạm (tường đứng cách tường ngang 500) | Tường đứng tự kéo tới tường ngang (tường ngang không bị cắt), rồi bo đặc góc đó; Ctrl+Z một lần lùi cả hai bước |
| 599 | CHA1 → T (vát đặc) → bấm đúng góc đã bo đặc ở 596 | Cung thành đoạn vát thẳng (vẫn đặc); F1 R0 (đang bo đặc) bấm góc đó → bỏ bo đặc, góc về như cũ |
| 600 | Bấm chọn tường đứng (thân phụ có bo đặc) → mini panel | Có hàng "Bo đặc": ô Xây rỗng + ô Vỏ (mặc định = dày lõi tường). Bật Xây rỗng → như ảnh: chỉ vỏ theo mép bo có hatch, phần trong để trống, hai mặt tường vẽ tới vỏ; gõ Vỏ 300 + Enter → vỏ dày lên; bỏ Xây rỗng → đặc lại. Dời / kéo grip tường, Gộp / Tách tường ngang, MIRROR: bo vẫn đúng góc |
| 601 | (28/10, nhịp FILLET) Gõ F1 → Enter (hoặc icon Bo tường) → rê chuột qua các tường | Dòng lệnh "Bán kính 0 · uốn tường — chọn tường thứ nhất hoặc [Bán kính (R)/Bo đặc (T)/Nhiều góc (M)]" — cả ba từ khóa đều sáng, bấm chuột vào được (lần đầu = 0 như AutoCAD); tường dưới con trỏ: nét tim đoạn đó sáng cam nét đứt |
| 602 | Bấm tường ngang, rê sang tường đứng CHƯA chạm (cách 1 m) → bấm | KHÔNG hỏi số: với bán kính 0 hai tường kéo dài gặp nhau thành góc vuông (tự trim); khi rê đã thấy hình tạm; Ctrl+Z một lần là về |
| 603 | F1 → gõ R → 500 → Enter → bấm 2 tường | Bo cung R500 mặt trong (hai tường gộp thành một). Gõ F1 lần nữa: dòng lệnh ghi "Bán kính 500", bấm 2 tường là bo R500 luôn, không hỏi lại. Đóng / mở lại AutoCAD vẫn nhớ 500 |
| 604 | F1 → bấm 2 tường chữ thập (tường dài cắt nhau) với bán kính 0; F1 → M → bo liên tiếp nhiều cặp, Enter / Esc thoát | Như FILLET R0: mỗi tường giữ phần có chỗ bấm, cắt bỏ phần thừa; chế độ nhiều bo liên tiếp |
| 605 | Phím tắt cũ: máy đã có bảng ⌨ Phím tắt lưu từ trước (BG) | Mở lại AutoCAD: BG thành F1 (nếu chưa tự đổi); gõ F1 chạy bo tường |
| 606 | (28/10) Tab Tường › hàng SỬA | Hàng đầu 7 icon: Bo, Vát, Cắt, Kéo dài, Offset, Chép, Mảng → vạch → Tách, Gộp, Trim giao → vạch → Xóa; icon tự xuống dòng khi palette hẹp, không đè chữ "SỬA" |
| 607 | Rê chuột lên từng icon | Chú thích "Tên lệnh · gõ tắt": Bo tường · F1, Vát tường · CHA1, Cắt tường · TR1, Kéo dài tường · EX1, Offset tường · O1, Chép tường · CO1, Mảng tường · AR1, Tách tường · BR1, Gộp tường · J1. Đổi gõ tắt ở ⌨ Phím tắt → chú thích đổi theo |
| 608 | CHA1 (hoặc icon Vát) → bấm 2 tường | Lần đầu khoảng vát 0 = góc vuông như F1 R0; gõ D → 600 → bấm 2 tường → vát thẳng 600; lần sau CHA1 vát 600 luôn. Bán kính F1 KHÔNG đổi theo (mỗi lệnh nhớ riêng) |
| 609 | Tường dài 9 m có 2 tường đứng cắt qua (chữ T / chữ thập) → TR1 → rê chuột lên đoạn giữa | Đoạn giữa hai tường đứng tô đỏ (phần sẽ bỏ); bấm → đoạn đó mất, còn hai tường hai bên, chỗ nối tự trim; bấm tiếp đoạn khác; Enter xong; Ctrl+Z một lần lùi cả lệnh |
| 610 | TR1 → bấm phần đầu tường thò ra ngoài tường đứng | Phần thò bị cắt tới tim tường đứng (thành chữ T/L tự trim); tường có cửa trong phần bỏ → cửa mất (dòng lệnh báo) |
| 611 | Tường ngang ngắn, phía trước có tường đứng → EX1 → rê gần đầu tường ngang | Hình tạm cam tường đã kéo dài; bấm → tường kéo tới tim tường đứng, tự trim; cửa trên tường không xê dịch |
| 612 | O1 → dòng lệnh "Offset 1000 — chọn tường hoặc [Khoảng cách (D)]" → gõ D → 1500 → chọn tường → rê sang hai phía → bấm | Hình tạm tường mới theo phía con trỏ; bấm → tường mới cùng kiểu cách tim 1500, không có cửa; lặp chọn tiếp; lần sau O1 dùng luôn 1500 |
| 613 | Chọn 2 tường (có cửa) → CO1 (hoặc icon Chép trên tab / mini panel) → điểm gốc → rê → bấm vài điểm → Enter | Hình tạm theo con trỏ; mỗi lần bấm ra một bộ chép (có cả cửa, cửa sửa riêng được); gõ O ở bước điểm gốc → chuyển "một bản" (nhớ cho lần sau) |
| 614 | Chọn 1 tường → AR1 | Hình tạm mảng 3 cột × 1 hàng cách 3000; gõ C → 4, R → 2, S → 2500 rồi 4000 → hình tạm đổi ngay; Enter → tạo 7 tường mới, tự trim; lần sau AR1 nhớ 4 × 2, 2500 × 4000 |
| 615 | Máy đã có bảng Phím tắt lưu từ trước | Mở lại AutoCAD: có thêm CHA1, TR1, EX1, O1, CO1, AR1 (gõ tắt người dùng đã dùng cho việc khác thì giữ nguyên); gõ từng gõ tắt chạy đúng lệnh |
| 616 | Sau mỗi lệnh 608–614: U, Ctrl+Z, REDO, Esc giữa lệnh | Esc giữa lệnh không đổi gì; U một lần lùi đúng một lệnh |
| 617 | (28/10, lần 4) Gõ BR1 (hoặc icon Tách tường) → rê lên tường | Tim tường sáng cam + vòng tròn đỏ chỗ cắt; dòng lệnh "Chọn tường (chỗ bấm = điểm cắt thứ nhất) hoặc [Cả cạnh (C)]" |
| 618 | Bấm tường (điểm 1) → bấm điểm 2 | Đoạn giữa thành tường riêng, được chọn sẵn + mini panel → đổi Kiểu là áp ngay cho đoạn đó. Ở bước điểm 2: Enter = cắt đôi tại điểm 1; F = bấm lại điểm 1 |
| 619 | BR1 → bấm tường → gõ X (dòng lệnh đổi "đoạn giữa bị xóa") → bấm điểm 2 | Đoạn giữa bị XÓA (tường hở như BREAK), hai đoạn hai bên tự trim; lần sau BR1 vẫn xóa (gõ X lần nữa để giữ đoạn giữa) |
| 620 | Ba tường thẳng hàng nối đầu nhau A–B–C (cùng kiểu) + một tường D ở xa → J1 (hoặc icon Gộp tường) → chọn cả A, C, B, D một lần → Enter | A, B, C thành MỘT tường (giữ mã A, cửa giữ đúng chỗ); dòng lệnh báo 1 tường không chạm đầu giữ nguyên (D). Chọn sẵn một tường → J1 → hỏi "Chọn các tường nối vào tường gốc" |
| 621 | Tường chữ L đã bo cung (F1 R600, uốn tường) → CHA1 (D 600) → bấm hai cạnh hai bên cung | Cung bị bỏ, thay bằng đoạn vát (như CHAMFER trên polyline); F1 R300 bấm lại hai cạnh → đoạn vát thành cung R300; F1 R0 → góc vuông nhọn |
| 622 | Tường bậc thang (3 đoạn: ngang – đứng – ngang) → CHA1 → bấm hai đoạn ngang | Báo không bo / vát được — đoạn đứng ở giữa là cạnh thật, KHÔNG bị bỏ |
| 623 | Máy đã có bảng Phím tắt lưu từ trước (TC, GT, BD) | Mở lại AutoCAD: TC → BR1, GT → J1 (nếu chưa tự đổi và BR1 / J1 còn trống); BD bị bỏ; rê chuột icon Tách / Gộp hiện "Tách tường · BR1", "Gộp tường · J1" |
| 624 | (28/10, lần 5) Tường chữ L là MỘT tường liền (đã gộp) → CHA1 → T (vát đặc) → bấm cạnh ngang rồi cạnh đứng | Khi rê đã thấy đoạn vát tạm; bấm → tường tự tách tại góc thành hai tường nối chữ L, góc trong vát đặc; F1 (bo đặc) cũng vậy; Ctrl+Z một lần là về như cũ |
| 625 | F1 / CHA1 → bấm chuột lên từng chữ trong ngoặc ở dòng lệnh | Mỗi từ khóa (Bán kính / Bo đặc / Nhiều góc) đều sáng và bấm được — bấm "Bo đặc (T)" = gõ T |
| 626 | F1 → M (Nhiều góc) → bo lần lượt 3 góc → Enter | Lệnh không thoát sau mỗi góc (dòng lệnh ghi "· nhiều góc"); Enter / Esc mới thoát; Ctrl+Z một lần lùi cả 3 góc |
| 627 | (29/10) Tab Trục & Cos | Ba nhóm, mỗi nhóm MỘT nút cam đặc có icon: "Thiết lập tầng", "Thiết lập lưới", "Đặt mặt bằng"; dòng tóm tắt chữ xám mờ (không còn chữ cam), vd. "2 tầng · ±0.000 → +3.600 · dầm 400" |
| 628 | Nhóm Tầng & cao độ | Bảng tầng có tiêu đề cột nhỏ TẦNG / COS / CAO, số thẳng hàng; dòng tầng đang vẽ nền cam nhạt + vạch + chữ cam; bấm dòng khác → đổi tầng đang vẽ (ô tầng đầu khung đổi theo); ảnh mặt đứng có khung viền |
| 629 | Nhóm Lưới trục chung | Hàng "SỬA" 3 icon: Vẽ trục / Trục từ nét CAD / Kiểm tra lưới (rê chuột hiện tên); bấm mỗi icon chạy đúng lệnh như nút chữ cũ |
| 630 | Bấm "Thiết lập tầng" | Bảng "Tầng & cao độ": trái thẻ Tạo nhanh — nhãn thẳng cột, ô cao bằng nhau, có "mm", "↑ lên / ↓ xuống"; ví dụ hiện khi rê chuột vào ô; nút "Tạo tầng" (xám, có icon) |
| 631 | Thanh "Danh sách tầng" | Ô Dầm (mặc định) hiện ĐỦ ô nhập + "mm" (trước bị che mất); 3 icon Thêm tầng trên / Thêm tầng hầm / Xóa tầng chọn bên phải; bảng: cột Cos, Cao tầng, Dầm, Cao tường căn phải |
| 632 | Phải: Xem trước | Tiêu đề + tóm tắt cùng một hàng; chú giải màu ở đáy ô bản vẽ (● Đang vẽ / Đang chọn / Mặt đất / Hầm); bấm một dòng → tầng đó sáng vàng |
| 633 | Chân bảng | Dòng nhắc xám "Tường đã vẽ giữ nguyên…"; gõ sai (vd. trùng tên tầng) → chữ đỏ thay chỗ dòng nhắc; nút Hủy + nút cam "Lưu" (Enter = Lưu, Esc = Hủy); không còn ô "Tầng đang vẽ" trong bảng |
| 634 | (29/10) Tab Cấu kiện | Mỗi nhóm một nút cam có icon (Đặt cột / Vẽ dầm / Tạo sàn / Bảng thống kê) + nút xám có icon (Theo lưới, Kiểu cột / dầm / sàn, Lanh tô); không còn đoạn chữ dài dưới danh sách; rê chuột lên nút chính hiện cách thao tác (X xoay, T quét khung…) |
| 635 | Danh sách Kiểu cột / dầm / sàn trên tab | Mỗi dòng: mã → hình tiết diện nhỏ đúng tỷ lệ (cột vuông / chữ nhật / tròn; dầm b × h; sàn dải dày) → kích thước; rê chuột hiện mô tả; bấm = chọn kiểu, nhấp đúp = mở bảng sửa kiểu đó; mã dài tự cắt "…" không đè hình |
| 636 | Bấm "Kiểu cột" | Bảng Kiểu cột: tiêu đề "Kiểu trong bản vẽ" có icon ＋ (kiểu mới) và thùng rác (xóa — mờ khi kiểu đang dùng); mỗi dòng có hình tiết diện + mã + số cột dùng; nhãn ô xám thẳng cột; chân bảng Hủy + nút cam "Lưu" (Enter = Lưu) — Lưu xong cột trên bản vẽ cập nhật như trước |
| 637 | Bảng Kiểu dầm, Kiểu sàn, Lanh tô | Cùng bố cục như 636; bảng sàn có hình mặt cắt bản sàn đổi dày theo ô Dày; bảng Lanh tô có chân bảng Hủy + Lưu |
| 638 | (29/10) Tường gấp khúc (như ảnh: dọc – ngang – dọc, một tường liền) → gõ X1 (hoặc icon Tách rời tường trên tab / mini panel) → chọn tường → Enter | Thành 3 tường riêng (bấm chọn từng đoạn thấy mini panel của riêng đoạn đó); các góc tự trim gọn; Ctrl+Z một lần là về một tường liền |
| 639 | Tường gấp khúc có cửa ở đoạn đầu và đoạn cuối → X1 | Cửa giữ đúng vị trí, mỗi cửa thuộc đúng đoạn chứa nó (bấm cửa → mini panel cửa bình thường) |
| 640 | Quét chọn nhiều tường (có tường thẳng một đoạn) → X1; tường kín (vòng phòng) → X1 | Tường gấp khúc tách rời, tường một đoạn giữ nguyên (dòng lệnh báo); tường kín thành 4 tường hở nối góc |
| 641 | Máy đã có bảng Phím tắt lưu từ trước | Có thêm X1 (nếu X1 chưa dùng cho việc khác); rê chuột icon hiện "Tách rời tường · X1" |
| 642 | (29/10) Tab Trục & Cos — ảnh nhỏ mặt đứng tầng | Ảnh rộng gần hết palette, chữ tên tầng + cos đọc rõ (cỡ như chữ trong tab), nét 1 px rõ; tầng đang vẽ xanh có ●; nhiều tầng sát nhau chữ không chồng; rê chuột viền cam, bấm ảnh = mở bảng Tầng & cao độ |
| 643 | Ảnh nhỏ lưới trục | Bóng tên trục to, chữ đậm đọc rõ, nét trục rõ (không còn số dim li ti — tổng kích thước ở dòng tóm tắt); bấm ảnh = mở bảng lưới |
| 644 | Mở bảng lưới (Thiết lập lưới) | Chân bảng: dòng nhắc xám + Hủy + nút cam **Lưu** có icon (lưới mới: "Đặt lưới"; từ nét CAD: "Vẽ lưới"); bấm Lưu = ghi lưới vào bản vẽ như trước; lỗi / cảnh báo hiện chữ đỏ thay dòng nhắc |
| 645 | Bảng lưới — khu "Mẫu lưới" (dưới danh sách trái) | Nút **Lưu mẫu** luôn bấm được: để trống tên → tự đặt "Lưới 5 × 4 trục" (lưu lần nữa → "(2)"); gõ tên → lưu đúng tên; chọn mẫu ★ vừa lưu sẵn trong ô; mở bản vẽ khác → bảng lưới → chọn mẫu ★ → icon Dùng mẫu → lưới thay theo mẫu; icon thùng rác xóa mẫu ★ |
| 646 | Bảng lưới — thanh icon trên danh sách | Icon thêm nhóm song song / quạt / cung, trục phụ, trục lẻ, từ nét CAD (khi có lưới), xóa — rê chuột hiện tên; giữa: nhãn ngắn thẳng cột (Gắn tại / Phương ° / Nhịp mm / Tên trục), ví dụ cách gõ hiện khi rê chuột; Áp (Enter) + icon Hoàn lại; khung "Chung" (Đoạn thò mm, Bóng tên hai đầu, Cấu kiện đi theo lưới) |
| 647 | Bảng lưới — xem trước | Icon ✓ Kiểm tra lưới cạnh tiêu đề Xem trước; chú giải màu trong ô bản vẽ (Dòng chọn / Lỗi chọn); danh sách lỗi chỉ hiện khi có lỗi |
| 648 | (29/10) Vẽ tường (TT): bấm điểm đầu, rê con trỏ | Mini panel hàng phím: **Tab Khoảng cách · F Đường vẽ** (Tab trước); ô phím cạnh chữ "Đường vẽ" là **F** (không còn Tab); bấm **F** liên tục → đường vẽ Mép trái → Tim → Mép phải, nút sáng trên mini panel và hình tạm đổi phía NGAY lần nào cũng khớp (không cần rê chuột); bấm nút trên mini panel rồi đưa chuột về bản vẽ → hình tạm khớp nút |
| 649 | Đang vẽ đoạn tường giữa hai tường song song (như ảnh: đoạn dọc giữa hai tường dọc) | Đoạn tạm có dim nét đứt **cam** (không còn xanh lơ): khoảng thông thủy tới tường bên trái và bên phải, **số nằm giữa nét dim** (không lệch), không còn số dài chồng lên số dim — chiều dài xem ở ô cạnh con trỏ của AutoCAD |
| 650 | Đang rê đoạn tạm → bấm **Tab** | Hình tạm đứng yên, ô gõ số hiện đè lên dim gần nhất (dim vàng); Tab trong ô → sang dim kia; gõ 1200 + Enter vào dim tới tường bên cạnh → đoạn dời sang đúng 1200 mm thông thủy (điểm đầu trượt dọc tường / đoạn trước), vẽ tiếp từ đó; Esc trong ô = thôi, vẫn đang vẽ |
| 651 | Gõ 3000 + Enter (không bấm Tab) | Đoạn dài 3000 theo hướng con trỏ như AutoCAD (ô chiều dài cạnh con trỏ) |
| 652 | Đang gõ dở số ở dòng lệnh (vd. 25) rồi bấm Tab; vẽ cung (Cung) rồi bấm Tab | Gõ dở: Tab về AutoCAD như cũ (Dynamic Input chuyển ô); chế độ cung: không có dim, Tab không làm gì |
| 653 | Máy đã có bảng Phím tắt lưu từ trước | Đổi đường vẽ tự chuyển sang F, Gõ số trên dim tạm = Tab (dùng cho tường + cửa); bảng Phím tắt không báo trùng |
| 654 | (29/10) Tường gấp khúc (vd. ngang rồi rẽ xuống) + một tường khác chạm vuông góc ĐÚNG góc gấp (như ảnh lỗi) | Mép ngoài nhánh bên kia liền từ góc, không còn khúc bị mất; chỗ tường chạm hở đúng bề dày tường đó. Bản vẽ cũ: bấm Trim giao tường (hoặc sửa / vẽ lại một tường bất kỳ) để tính lại |
| 655 | (29/10) Như ảnh "tường không nối": tường dọc tới góc chữ T, vẽ thêm tường ngang thẳng hàng với tường ngang có sẵn | Hai tường ngang nối liền thành một dải, tường dọc là nhánh chữ T (mép dưới liền, mép trên hở đúng bề dày tường dọc). Nếu vẫn không nối: bấm **Trim giao tường** → dòng lệnh báo lý do (tường lỗi gì / bao nhiêu tường đang tắt trim giao) — chụp gửi lại |
| 656 | Bấm chọn MỘT tường gấp khúc (chữ L) hoặc tường kín (phòng) | Mỗi đoạn có dim ảo tới tường song song hai bên; Tab / bấm số → gõ 1500 + Enter → chỉ đoạn đó dời, góc trượt theo đoạn kề, tường nối vào đoạn đó đi theo |
| 657 | Chọn tường thẳng có tường bên trái ngắn, bên phải dài (như ảnh) | Hai dim ảo nằm trên CÙNG một đường ngang |
| 658 | (02/11) Mở tab ⚙ Tiêu chuẩn | Cạnh tên tab có 2 icon: Gốc (mũi tên vòng) + Lưu; mô tả 1 dòng "Vật liệu, layer, ký hiệu, đặt tên — hồ sơ công ty."; các nhóm không còn đánh số (Tỷ lệ & chữ, Vật liệu, Layer & màu, Ký hiệu cửa, Đặt tên, Ký hiệu tag, Khung tên); không còn hàng nút Lưu / Bỏ thay đổi / Về mặc định / Áp dụng lại cho tường ở đáy, không còn đoạn chữ giải thích trong ngoặc |
| 659 | Tỷ lệ & chữ: gõ 100 | Bên phải hiện chữ mờ "Cao chữ 250" (rê chuột: "2.5 mm giấy × tỷ lệ…"); tỉ lệ hatch vật liệu đổi theo (200 → 400); icon Lưu chuyển cam + dòng mờ "Có thay đổi chưa lưu" ở đầu tab; bấm Lưu → icon về xám, dòng lệnh "đã lưu tiêu chuẩn. Bấm ⟳ để vẽ lại đối tượng đã có." |
| 660 | Vật liệu | Trên bảng: chữ mờ "5 vật liệu" + icon ＋ / thùng rác (rê chuột hiện tên); cột Mã → Tên → Hatch (chỉ ô hình, rê chuột hiện tên mẫu, bấm = bảng chọn mẫu) → Tỉ lệ (số căn phải); tên vật liệu dài đọc đủ hơn trước; rê chuột tiêu đề Tỉ lệ / Hatch hiện giải thích; ＋ thêm dòng, chọn dòng → thùng rác xóa (không chọn thì thùng rác mờ) |
| 661 | Layer & màu; Ký hiệu cửa | Ô màu = ô vuông màu + số, bấm mở bảng màu AutoCAD; Ký hiệu cửa: "6 loại" + icon ＋ / thùng rác, cột Mã / Loại / Vẽ như |
| 662 | Đặt tên | Mỗi loại đối tượng: tên đậm + ô Tiền tố + ô Số bắt đầu cùng hàng; dưới là Nhóm / Thứ tự / Từng cái thẳng cột; ô chọn "Cùng cỡ chung tên" đọc đủ |
| 663 | Ký hiệu tag | Nút cam "Thiết kế ký hiệu" có icon; dưới là 3 ô HÌNH ký hiệu đang dùng (Tường / Cửa đi / Cửa sổ) trên nền tối, rê chuột viền cam + hiện mô tả, bấm ô = mở bảng thiết kế; lưu trong bảng → hình trên tab đổi theo |
| 664 | Khung tên | Nhãn "Đơn vị thiết kế" / "Người vẽ" nằm trên ô nhập (như tab Dự án) |
| 665 | Icon Gốc | Dòng lệnh hỏi "Về tiêu chuẩn gốc (bỏ tiêu chuẩn riêng của bản vẽ)? [Có/Không]"; Có → tab nạp lại, dòng mờ "Đang dùng tiêu chuẩn gốc của tool" |
| 666 | Bản vẽ cũ từng bật "Nhập trực tiếp chiều cao tường" ở tab Cài đặt | Đầu tab hiện thẻ "Cao tường đang cố định 3200" + nút "Theo tầng"; bấm → thẻ ẩn, Lưu → tường mới cao theo tầng (sửa cao từng tường ở mini panel tường). Bản vẽ không bật thì không thấy thẻ này |
| 667 | (02/11) Vẽ tường: chọn kiểu tường khác, F đổi đường vẽ sang Tim, đổi cao (mini panel) và Bước 50 → tắt AutoCAD, mở lại → vẽ tường | Kiểu, đường vẽ Tim, cao, Bước 50 vẫn như lần trước (không về mặc định) |
| 668 | Đặt cửa: chọn kiểu cửa, đổi rộng / bản lề trong bảng cửa, chọn Mép trái → tắt / mở AutoCAD → đặt cửa | Bảng cửa nhớ thông số lần trước; vị trí đặt vẫn Mép trái |
| 669 | Cột / dầm / sàn: chọn kiểu khác ở tab Cấu kiện → tắt / mở AutoCAD | Vẫn chọn đúng kiểu đó (bản vẽ có kiểu đó) |
| 670 | Đặt đồ nội thất (đổi đồ + kích thước) và đặt phòng (đổi tên / hoàn thiện) → tắt / mở AutoCAD → đặt tiếp | Đồ + kích thước, tên / hoàn thiện phòng mới như lần trước |
| 671 | Tắt "Tự trim giao" ở tab Tường → tắt / mở AutoCAD | Vẫn tắt. Hai AutoCAD cùng mở, đổi thiết lập ở mỗi bên → không bên nào làm mất thiết lập của bên kia |
| 672 | Tab Trợ giúp | Dòng "Phiên bản …" + nút Cập nhật (icon mũi tên lên). Bản thử nhánh (THU-NHANH): bấm → dòng lệnh "đây là bản thử nhánh — cập nhật bằng THU-NHANH.bat" |
| 673 | (Cần làm `docs/user-guide/cap-nhat-tu-dong.md` + phát hành 2 bản, vd. 0.2.0 rồi 0.2.1) Cài 0.2.0 bằng CAI-DAT.bat → phát hành 0.2.1 → mở AutoCAD | Vài giây sau: đầu bảng công cụ có nút cam "⬆ 0.2.1" + dòng lệnh "có bản mới 0.2.1" |
| 674 | Bấm nút ⬆ 0.2.1 | Bảng "TP-Arch 0.2.1 · Đang dùng 0.2.0", nội dung = mục Chưa phát hành của CHANGELOG (gạch đầu dòng •, không có dòng hướng dẫn cài); Để sau = đóng |
| 675 | Bấm Cập nhật | Thanh tiến độ cam, Hủy được; xong: "Đã sẵn sàng. Tắt AutoCAD rồi mở lại để dùng bản mới.", nút Đóng; AutoCAD KHÔNG tự tắt; bản vẽ dùng bình thường |
| 676 | Tắt AutoCAD (lưu bản vẽ như thường) → đợi ~10 giây → mở lại | Dòng lệnh "đã cập nhật lên bản 0.2.1 — có gì mới xem ở tab Trợ giúp"; tab Trợ giúp có mục Có gì mới; thiết lập (F 667–671) giữ nguyên; không còn nút ⬆ |
| 677 | Mạng tắt khi mở AutoCAD | Không báo lỗi gì, dùng bình thường; Trợ giúp → Cập nhật: "chưa kiểm tra được bản mới (mạng?)" |
| 678 | (02/11) Tiêu chuẩn → Vật liệu → bấm ô Hatch (máy có acadiso.pat chứa mẫu tên tiếng Việt / Trung như ảnh lỗi) | Tên mẫu đọc đúng chữ (không còn ô vuông); chân bảng: nút Thêm thư viện + chữ mờ "N mẫu" + Hủy + nút cam Chọn |
| 679 | Máy có file mẫu riêng (vd. GACH01.pat chỉ chứa mẫu *GACH01) trong thư mục Support của AutoCAD | Mẫu GACH01 có trong bảng chọn, có hình; chọn làm hatch vật liệu → Lưu → vẽ tường bằng vật liệu đó: hatch đúng mẫu, không báo lỗi |
| 680 | Bấm Thêm thư viện → chọn một file .pat nhiều mẫu (thư viện tải trên mạng) | Hộp chọn file mở ở thư mục lần trước, chọn sẵn file mới nhất; xong: "Đã thêm N mẫu", mẫu mới hiện ngay có hình; tắt / mở AutoCAD vẫn còn; Tùy chọn › Files › Support có thêm %AppData%\TPArch\Hatch |
| 681 | Dùng mẫu vừa thêm làm hatch vật liệu → vẽ tường | Hatch đúng mẫu. Gửi file cho máy KHÔNG có mẫu đó → hatch vẫn hiện (AutoCAD lưu hình hatch trong bản vẽ) |
| 682 | Tab ⚙ Tiêu chuẩn | Chỉ còn: Tỷ lệ & chữ, Vật liệu, Layer & màu, Đặt tên, Khung tên (không còn Ký hiệu cửa, Ký hiệu tag) |
| 683 | Tab Cửa → dưới danh sách Kiểu cửa | Hai nút: **Loại cửa** (icon tag) + Kiểu cửa. Bấm Loại cửa → bảng giữa màn hình: icon ＋ / thùng rác trên bảng, cột Mã / Loại / Vẽ như; xóa trống Mã một dòng → Lưu: chữ đỏ báo lỗi ở chân, bảng không đóng; sửa đúng → Lưu → dòng lệnh "đã lưu loại cửa" |
| 684 | Tab Chú thích | Ba nhóm: Cao độ (nút cam Ghi cos, hàng KÝ HIỆU COS có icon thêm / thư mục / xóa, ô chọn ký hiệu), Kích thước (nút cam Dim tự động + một dòng nhắc), Tag (Tag tường / Tag cửa có icon, hàng KÝ HIỆU TAG + 3 ô hình) — không còn đoạn chữ dài |
| 685 | Chú thích → bấm một ô hình ký hiệu tag (hoặc icon ⚙ cạnh KÝ HIỆU TAG) → đổi hình → Lưu trong bảng | Bảng thiết kế ký hiệu tag mở; lưu xong 3 ô hình trên tab đổi theo, tag trong bản vẽ vẽ lại |
| 686 | (02/11, sửa cập nhật) Máy đang 0.2.1 / 0.2.2: cài tay bản mới nhất bằng CAI-DAT.bat một lần → mở AutoCAD | Tab Trợ giúp ghi đúng phiên bản mới |
| 687 | Có bản mới hơn (phát hành thêm một bản) → mở AutoCAD | Đầu bảng công cụ có nút vuông nhỏ cam mũi tên lên (không còn chữ bị cắt); rê chuột: "Có bản mới x.y.z — bấm để xem" |
| 688 | Bấm nút → Cập nhật → tải xong → tắt AutoCAD → đợi ~10 giây → mở lại | Dòng lệnh "đã cập nhật lên bản x.y.z"; tab Trợ giúp ghi bản mới + mục Có gì mới. Không được: gửi file %LocalAppData%\TPArch\Update\apply.log |
| 689 | (02/11, Triển khai phòng TK1) Vẽ polyline kín chữ nhật 4000 × 3000 → ribbon Nội thất › Phòng từ polyline → chọn | Dòng lệnh "P… — 12.00 m² (biên cố định theo polyline)"; tag phòng ở giữa; bảng thống kê phòng (nếu có) thêm dòng |
| 690 | Polyline chữ L / chữ U / ngũ giác / có một cạnh cung | Tạo được phòng, diện tích đúng (cung tính theo cung), tag nằm TRONG phòng (chữ U: không rơi vào khoảng trống) |
| 691 | Polyline hở; polyline tự cắt (hình nơ); polyline có cạnh 20 mm | Không tạo phòng; dòng lệnh báo đúng lỗi (chưa khép kín / tự cắt gần (x, y) / cạnh n chỉ dài 20 mm) |
| 692 | Phòng từ polyline → vẽ thêm / dời tường gần đó → ⟳ (Cập nhật tất cả) | Biên phòng KHÔNG đổi theo tường (giữ polyline); phòng đặt bằng bấm trong tường (cũ) vẫn tính lại theo tường như trước |
| 693 | Chọn kiểu tường T220 → ribbon Tường › Tường bao phòng → chọn polyline vẽ theo chiều kim đồng hồ, rồi một polyline ngược chiều | Cả hai: tường nằm NGOÀI polyline (mặt trong tường trùng polyline), góc nối kín; polyline có cung → tường cong |
| 694 | Tường bao phòng cạnh một tường có sẵn | Tự nối với tường có sẵn như Line/pline → Tường; U một lần = mất tường vừa dựng |
| 695 | (03/11, Triển khai phòng làm lại TK6–TK12) Phòng chữ nhật 4000 × 3000 (tường T220 có trát, cửa D1 800, cửa sổ S1, có đồ nội thất) → Triển khai phòng → bấm tag phòng → Triển khai → bấm điểm | Bộ KHÔNG còn là một block: bấm từng nét tường / hatch / dim / chữ chọn được RIÊNG nét đó. Layer mới TPA_TK_CAT / NHIN / HATCH / DIM / CHU / VIEN…; tên mặt bằng "MẶT BẰNG PHÒNG … P1", mặt cắt "MẶT CẮT A"… không gạch chân, tỷ lệ dưới tên |
| 696 | Bấm một nét tường / hatch cửa D1 / đồ nội thất trong bộ (không có lệnh) | Mọi nét của cấu kiện đó sáng lên ở MỌI hình; cấu kiện gốc trên mặt bằng tầng được chọn sẵn và panel của nó mở (tường → panel tường, D1 → panel cửa, đồ → panel đồ). Bấm dim / chữ / viền → chọn như nét CAD thường. Ngay sau đó U / Ctrl+Z / Esc / grip như không có TP-Arch |
| 697 | Trên panel cửa D1: rộng 800 → 900 | KHÔNG cần ⟳: sau lệnh, bộ tự vẽ lại (dòng lệnh "đã vẽ lại 1 bộ triển khai phòng") — mặt bằng triển khai + mặt cắt có D1 đều 900. U: lùi bước vẽ lại, U lần nữa: lùi đổi cửa |
| 698 | Sửa tay một dim / một nét trong bộ bằng lệnh CAD (kéo grip, MOVE) → ⟳ | Nét đó giữ nguyên, dòng lệnh báo "giữ 1 nét đã sửa tay". Triển khai phòng → bấm tên mặt bằng (neo) → tick "Vẽ lại cả nét đã sửa tay" → Cập nhật → về như tool vẽ |
| 699 | Xem mặt cắt A–D | Như ảnh mẫu IGCONS: sàn kết cấu BTCT + lớp vữa + gạch (mỗi lớp một hatch đúng vật liệu, không tràn); hai tường bên bị cắt có lõi + trát; trần thạch cao + khoảng trần + sàn trên (+ dầm nếu có); cửa có khuôn, cánh nét khuất, lanh tô; cửa sổ có bậu; len chân tường; dim đứng (sàn → bậu → đỉnh cửa → trần → sàn trên + tổng), dim ngang, cos FFL / trần / sàn trên |
| 700 | Bảng: nhóm Cấu tạo sàn / Cấu tạo trần | Phòng chưa có cấu tạo → điền sẵn từ ⚙ Tiêu chuẩn (chân bảng báo); thêm / bỏ / sửa lớp (tên, vật liệu, dày) → xem trước đổi ngay; Triển khai → mở lại bảng vẫn còn (đã lưu vào phòng). Tắt Dầm / Trần / Cửa / Dim của riêng mặt cắt B → chỉ B đổi |
| 701 | Xem mặt bằng triển khai | Không còn bản sao ngoài khung; tường hai mép + trát + hatch, cửa đúng ký hiệu, cột hatch, đồ nội thất là block (cùng định nghĩa), trục cắt theo khung; tag phòng tách dòng (tên / số · diện tích / cos) không đè đồ, cửa; ký hiệu mặt cắt A–D (vòng + mũi tên) ở mép trong mỗi tường; dim từng đoạn / thông thủy / tổng |
| 702 | Bảng › Khổ giấy: A3 · Ngang · tick Tự → Đặt vào khung bản vẽ → Triển khai → bấm góc khung | Xem trước có tờ giấy + dải khung tên; tỷ lệ tự chọn (1:20…1:100) để vừa A3, chữ dòng dưới báo "vừa khổ"; khung bản vẽ A3 tạo đúng, bộ nằm giữa vùng vẽ, chân sàn các mặt cắt cùng hàng thẳng nhau. Đổi A4 Dọc → báo VƯỢT KHỔ hoặc tỷ lệ nhỏ hơn |
| 703 | Bảng › Viền bao: Bo góc, cách 500, bo 300, chỉ tick Mặt bằng + Mặt cắt A, C | Viền nét đứt bo góc kín quanh từng hình đã chọn (bao cả dim, chữ), layer TPA_TK_VIEN; Không → mất viền. Lưu mẫu, mở lại AutoCAD, chọn mẫu → viền + khổ giấy + cấu tạo theo mẫu |
| 704 | Ô xem trước | Lăn chuột phóng quanh con trỏ, kéo chuột trái / giữa để dời, bấm đúp = vừa khung; bấm D1 → D1 tô cam ở mặt bằng + mặt cắt, dòng dưới "Cửa D1 · 900×2200 · bậu 0"; bấm mặt cắt A → cạnh A trên mặt bằng sáng; bấm cạnh trên mặt bằng → khung mặt cắt nhìn vào cạnh đó sáng |
| 705 | In thử ra PDF (nét theo layer) | Phân cấp rõ: nét cắt đậm (0.50), bao 0.35, nhìn thấy 0.25, hatch / dim / trục mảnh; trục CENTER, nét khuất HIDDEN, viền DASHED |
| 706 | Bộ tạo ở bản trước (cả bộ một block) → ⟳; U / REDO; lưu, đóng, mở lại → ⟳; phòng chữ L / có cạnh cung → Triển khai | Bộ cũ tự chuyển sang neo + nét rời (không còn block cũ); U / REDO đúng; mở lại ⟳ không lỗi, không nét trùng; COPY nét của bộ ra chỗ khác rồi ⟳ → bản copy giữ nguyên, bộ không bị đúp; trích đoạn / bản vẽ kịch bản không chép nét của bộ; phòng chữ L / cung vẫn ra mặt bằng + mặt cắt đúng |
| 707 | (02/11, Tiêu chuẩn) Bản vẽ có tường gạch → ⚙ Tiêu chuẩn › Vật liệu: đổi hatch + tỷ lệ của vật liệu tường đó → icon Lưu (cam) | Dòng lệnh "đã lưu tiêu chuẩn — đang vẽ lại…", tường đổi hatch / tỷ lệ ngay, không phải bấm ⟳. Bấm Lưu lần nữa khi không đổi gì → không vẽ lại |
| 708 | (03/11, ảnh khung A3 đè hình) Phòng 4000 × 3000 → Triển khai phòng → Khổ giấy A3 · Ngang, KHÔNG tick Tự, tỷ lệ 50, Đặt vào khung bản vẽ → Triển khai | Xem trước: tờ giấy viền cam, dòng dưới nhóm Khổ giấy "KHÔNG ĐỦ — khung sẽ dùng A2 ngang". Bấm góc khung → khung bản vẽ A2, bộ nằm gọn giữa vùng vẽ, không đè khung tên; dòng lệnh báo đổi khổ |
| 709 | Như trên nhưng tick Tự | Tỷ lệ tự lên 1:75, bố trí tự đổi sang "Lưới 2 cột" (chân bảng báo), khung A3 chứa hết; ô Bố trí vẫn giữ lựa chọn cũ của bạn |
| 710 | (03/11, tự cập nhật) Có bản mới → Cập nhật → tải xong → tắt AutoCAD rồi mở lại NGAY (dưới 5 giây) | Nếu chưa lên bản mới: dòng lệnh "bản … đã tải nhưng CHƯA cài — … đợi khoảng 15 giây rồi mở lại"; `%LocalAppData%\TPArch\Update\apply.log` có dòng `waiting acad <mã>` và `acad <mã>,<mã>`. Tắt hết, đợi 15 giây, mở lại → lên bản mới |
| 711 | (03/11, review lần 2) Triển khai phòng → nhóm Khổ giấy: A3 · Ngang · tick Tự · tick **Mỗi hình một khung** · Đặt vào khung bản vẽ → Triển khai → bấm góc khung đầu | Xem trước: 5 tờ giấy xếp hàng; dòng dưới "5 khung · MB A3 1:… · A A3 1:…". Bản vẽ: 5 khung bản vẽ A3, mỗi khung một hình nằm giữa, tỷ lệ in dưới tên đúng tỷ lệ khung; bỏ tick → gộp một khung như trước |
| 712 | Bấm tag phòng / ký hiệu mặt cắt / cos / mã cửa D1 trong bộ | Là BLOCK có thuộc tính (Properties: Block Reference `TPA_TK_TAG_…`, `TPA_TK_KHMC_…`, `TPA_TK_COS_…`, `TPA_TK_MA_…`); EATTEDIT sửa được chữ; ⟳ giữ chữ đã sửa. Tag phòng 3 dòng (tên / P1 · diện tích / ▼ cos) không đè nhau |
| 713 | Xem mặt cắt có cửa (vd. B) | Bên trái 2 hàng dim: trong = chi tiết (bậu, đỉnh cửa, trần), ngoài = tổng thể (sàn → trần → sàn trên); không còn dim từng lớp mỏng chồng số; số đoạn ngắn (vd. 115) nằm ra ngoài đoạn. Có ghi chú cấu tạo: đường dẫn + "Gạch lát 10 / Vữa lót 40 / Sàn BTCT 120" ở sàn, "Sàn BTCT … / Khoảng trần … / Trần thạch cao …" ở trần |
| 714 | Viền bao: Bo góc, Cách 4, Bo 4, Dày 0.3 (mm giấy) | Viền bọc CẢ dim và cos (đường gióng không cắt ngang viền), góc bo lồi ra ngoài (cả xem trước), tên hình nằm dưới viền; nét viền dày đều (global width = 0,3 × tỷ lệ); khung 1:20 và 1:50 nhìn dày như nhau khi in |
| 715 | Màu: dim và đồ nội thất trong bộ màu xám (layer TPA_TK_DIM, TPA_TK_NOITHAT), chữ / ký hiệu trắng (TPA_TK_CHU); kiểu dim TPA_TK_DIM_<tỷ lệ> chữ 2 mm | Bộ cũ ⟳ lại: layer còn màu mặc định cũ tự đổi sang màu mới; layer bạn đã tự đổi màu thì giữ |
| 716 | (06/11, Quy chuẩn UI v2) Mở palette, bấm lần lượt MỌI ô trên thanh icon (cả Tiêu chuẩn, Trợ giúp) | Tab nào cũng hiện, không có trang "Không tạo được trang"; đổi tab thấy mờ dần rất nhanh |
| 717 | Mở lần lượt MỌI bảng giữa màn hình: Tầng & cao độ, Lưới trục, Kiểu tường, Kiểu cửa, Thông số cửa (bảng Cửa), Thư viện cửa, Kiểu cột / dầm / sàn, Lanh tô, Kịch bản, Ký hiệu tag, Loại cửa, Khung bản vẽ, Triển khai phòng, Phím tắt, Bảng thay đổi đối tác | Bảng nào cũng mở được, chân bảng: chữ nhắc / lỗi bên trái — Hủy — một nút cam bên phải |
| 718 | Rê chuột lên icon bất kỳ (tab Tường, đầu khung) | Ô chú thích nền xám đậm, chữ sáng, bo góc — không còn ô trắng của Windows; chữ dài tự xuống dòng |
| 719 | Bấm ☾/☀ đổi sáng / tối, xem lại các tab + mini panel + một bảng | Ô tick, chú thích, thông báo, gợi ý đổi màu theo; ô xem trước bản vẽ vẫn nền tối |
| 720 | Ô tick (vd. "Tự trim giao", "Đặt sẵn vào khung bản vẽ") | Ô vuông xám, bấm → nền cam có dấu tích; rê chuột viền cam |
| 721 | Trong một bảng giữa màn hình bấm phím Tab nhiều lần | Ô / nút đang đứng có viền cam rõ; bấm chuột thì không hiện viền |
| 722 | Tab Tường, Cửa, Trục & Cos, Triển khai, Đối tác: dòng gợi ý xanh ở đầu tab → bấm × | Gợi ý ẩn; đóng mở AutoCAD vẫn ẩn. Trợ giúp › Hiện lại gợi ý → hiện lại + thông báo "Đã hiện lại các gợi ý" |
| 723 | Bấm ⟳ đầu khung | Đáy palette hiện thông báo xanh, cuối cùng chỉ còn "Đã cập nhật tất cả" (hoặc một cảnh báo vàng nếu có); tự ẩn sau ~4 giây; rê chuột vào thì đứng lại; × để đóng |
| 724 | Bản vẽ nhiều khung nhìn (≥ 25 khung / cos / dim…) → ⟳ | Thanh trạng thái AutoCAD hiện thanh tiến độ "TP-Arch: cập nhật khung nhìn" rồi tắt; dòng lệnh vẫn in như cũ |
| 725 | Gây một lỗi (vd. Dim tự động khi chưa có lưới / bấm ra ngoài) | Thông báo vàng / đỏ ở đáy palette; lỗi đỏ đứng yên tới khi bấm × |
| 726 | Triển khai một phòng; Dim tự động; Tag tường; áp thay đổi đối tác | Mỗi việc xong có thông báo xanh ngắn ("Đã triển khai …", "Đã áp N thay đổi…") |
| 727 | Tab Xuất bản trên bản vẽ chưa có khung | Hình khung giữa tab + "Chưa có khung bản vẽ" + nút cam Khung bản vẽ (bấm = đặt khung) |
| 728 | Quét file đối tác giống hệt bản gốc → bảng thay đổi | Giữa bảng: "Không có thay đổi" có dấu tích |
| 729 | Bấm chọn một tường (mini panel hiện), rồi vẽ tường | Dưới tên tab (thay dòng mô tả) có ô nhỏ chấm cam ghi tên mini panel (vd. "1 tường …", "Vẽ tường …"); bỏ chọn / Esc → mô tả tab hiện lại |
| 730 | Quét chọn tường + cột (hoặc cột + dầm) | Mini panel có hàng "Chỉ chọn [Tường 5] [Cột 2]"; cột + dầm (trước không có panel) → hiện khung chỉ có chip; bấm một chip → chỉ còn loại đó được chọn, panel của loại đó hiện |
| 731 | Ngay sau F 730 bấm U / Ctrl+Z một lần | Lùi đúng thao tác vẽ / sửa trước đó — việc lọc vùng chọn KHÔNG chiếm một bước U; Space không lặp lại lệnh lọc |
| 732 | Tab Dự án: khối Quy trình | 8 bước, bước đã có dữ liệu có dấu tích xanh, bước kế viền cam; vẽ thêm tường / cột rồi quay lại tab → số đếm đổi; bấm một bước → mở đúng tab |
| 733 | Bản vẽ rất lớn: mở tab Dự án, làm vài lệnh | AutoCAD không chậm đi rõ rệt; tab khác đang mở thì không đếm |
| 734 | Sau khi cập nhật lên bản phát hành tiếp theo (bản có mục này) | Lần mở AutoCAD đầu tiên hiện MỘT lần bảng "Có gì mới · <phiên bản>" (không chặn vẽ), bấm Đã hiểu; mở lại không hiện nữa; tab Trợ giúp vẫn xem được |
| 735 | Windows: Settings › Accessibility › Visual effects › tắt Animation effects, mở lại AutoCAD | Đổi tab / thông báo hiện ngay không chuyển động |
| 736 | Palette tối: nhìn thanh icon bên trái, dòng gợi ý xanh đầu tab Cửa, ô "Đường vẽ" trên mini panel tường | Cả ba nền TỐI (không còn xám trắng); chữ gợi ý đọc rõ; ô Đường vẽ thấy đủ "Mép trái · Tim · Mép phải" |
| 737 | Bấm icon mặt trời / mặt trăng đầu palette 2–3 lần, mở mini panel tường + một bảng giữa màn hình | Mọi phần (thanh icon, gợi ý, thông báo nhỏ, mini panel, bảng) đổi sáng / tối CÙNG lúc, không chỗ nào kẹt màu cũ |
| 738 | Đóng, mở lại AutoCAD | Palette giữ chế độ sáng / tối đã chọn ở F 737, mọi phần đúng một chế độ |
| 739 | Bản vẽ MỚI → ⚙ Tiêu chuẩn › Vật liệu | Danh sách theo bảng công ty (Tường gạch ANSI31 đầu tiên, Tường chịu lửa, MỘT dòng "Tấm tường / panel", BTCT BT-01, BT lót, Đá GRAVEL, Thảm cỏ, Đất, Tôn nền, Gỗ, Gỗ cắt qua, Tôn sóng, Tôn giả ngói, Ngói…); cột "Mật độ" thay "Tỉ lệ" |
| 740 | Vẽ tường 1:50, in thử (hoặc đo trên Model): đổi tỷ lệ 1:100 → Lưu | Nét hatch tường cách nhau ~2 mm trên giấy ở cả hai tỷ lệ (Model: 100 mm ở 1:50, 200 mm ở 1:100) — không dày đặc, không thưa |
| 741 | Mở bản vẽ hệ inch (MEASUREMENT = 0, vd. từ acad.dwt) và bản vẽ hệ mm, vẽ cùng loại tường | Hatch hai bản vẽ cùng mật độ (trước đây chênh 25 lần) |
| 742 | Triển khai phòng có khung 1:20 và 1:50 | Hatch sàn / trần / tường trong mọi khung cùng mật độ khi in |
| 743 | Máy chưa có BT-01 / WOOD7 / WOOD2: vẽ cấu kiện dùng vật liệu đó | Dòng cảnh báo "không có mẫu hatch …"; cài .pat bằng bảng chọn hatch › Thêm thư viện → ⟳ là có hatch đúng mật độ |
| 744 | ⚙ Tiêu chuẩn › Vật liệu: bấm ô Mã / Tên / Mật độ để sửa; làm tương tự ở bảng Layer, bảng Phím tắt | Ô đang sửa nền tối như bảng, chữ sáng — không còn ô trắng |
| 745 | Bảng Vật liệu: tên dài ("BT lót (gạch vỡ, đá)", "Đất tự nhiên (san nền)") | Tên dài có "…" khi bị cắt, rê chuột hiện đủ tên |
| 746 | Máy chưa có một mẫu (vd. BT-01) | Ô hình của vật liệu đó viền cam, rê chuột nhắc cài; trên bảng có dòng cam "Máy chưa có mẫu: BT-01…"; bấm ô › Thêm thư viện → hết viền cam, hết dòng cam |
| 747 | Chọn tường ngang cắt qua tường đứng, phía trên có tường song song bắt đầu ở góc (như ảnh 07/11) | Dim ảo nằm ở khoảng trống, KHÔNG đè lên tường đứng; số cách tường |
| 748 | Chọn tường kín (phòng chữ nhật) | Chỉ một dim ngang + một dim đứng (không trùng); hai số không dính nhau (số trượt dọc nét khi vướng) |
| 749 | Chọn tường chữ U / E, kéo grip dời tường, vẽ tường mới cạnh tường cũ | Các dim cùng phương nằm trên một đường khi được; Tab / bấm số vẫn gõ được đúng dim |
| 750 | Bản vẽ MỚI: vẽ tường, cửa, cột, dầm, dim, tag; mở Layer Properties (LA) | Layer A_Wall, A_Door and Window, A_structure wall, A_Structure slab, A_Dim, A_Symbol… đúng màu / kiểu nét / độ dày / trong suốt như bảng công ty; tường BTCT nằm A_structure wall |
| 751 | ⚙ Tiêu chuẩn › Layer & màu: rê chuột ô Layer; đổi màu một dòng → Lưu | Chú thích hiện kiểu nét · độ dày · trong suốt; sau Lưu kiểu nét / độ dày vẫn giữ, chỉ màu đổi |
| 752 | Bản vẽ CŨ (layer TPA_*): mở, vẽ thêm, Lưu Tiêu chuẩn | Vẫn dùng layer TPA_* cũ, không mất kiểu nét / độ dày đã chỉnh tay; bấm Gốc → chuyển sang bảng A_* |
| 753 | Bản vẽ mới: triển khai phòng + đặt khung bản vẽ | Nét thấy A_Seen, nét khuất A_Hidden Line, trục A_Grid, hatch A_Hatch, dim A_Dim, chữ A_Text; khung bản vẽ A_Khung tên |
| 754 | Bản vẽ MỚI: vẽ tường chữ L dày 220, đặt cột C220 đúng góc (như ảnh 07/11) | Mép tường + hatch tường dừng ở mặt cột, không nét nào chạy xuyên cột; trong cột chỉ có hatch BT-01 đều, không to bất thường |
| 755 | LA: chọn nét cột, chọn hatch cột; rồi ⚙ Tiêu chuẩn › Vật liệu đổi "Mật độ" Bê tông cốt thép → Lưu | Nét cột trên A_Structure slab, hatch cột trên A_Hatch; sau Lưu hatch cột thưa / dày theo mật độ mới |
| 756 | Dời cột (MOVE hoặc kéo) ra giữa tường, rồi xóa cột bằng nút xóa của tool | Tường liền lại ở góc cũ, bị cắt ở chỗ mới; xóa → tường liền lại. U một lần → hoàn tác cả cột + tường |
| 757 | Tab Cấu kiện › Kiểu cột: xem ô Vật liệu; mở bản vẽ cũ có cột chồng tường, bấm ⟳ | Ô Vật liệu mặc định "Bê tông cốt thép", đổi được; bản vẽ cũ sau ⟳ tường dừng ở mặt cột, cột hatch BTCT |
| 758 | Bản vẽ MỚI: tab Tường xem danh sách kiểu; vẽ một tường mỗi kiểu | T100, T110, T200, T230; T110 vẽ ra lõi 80 + trát 15 mỗi mặt (dim tổng 110), T230 lõi 200 + trong / ngoài 15; T100 / T200 không có nét vữa |
| 759 | Bản vẽ MỚI: tab Cấu kiện xem kiểu cột / dầm / sàn; mở bảng Kiểu cột, Kiểu dầm | Cột C200, C200x300, C250, C300, C300x400, D300; dầm DM200x300 … DM300x600; sàn S100, S120, S150, S200; ô kích thước gợi ý bước 50 (200, 250, 300…) |
| 760 | Tab Triển khai: xem nhóm Phòng và Mẫu | Không còn nút Phòng / Tường bao; danh sách Mẫu có dòng đầu "Thiết lập lần trước" + các mẫu (tên phòng mờ bên phải); dưới nút chính có dòng "Mẫu …" / "Theo thiết lập lần trước" |
| 761 | Bấm một mẫu khác trong danh sách, tắt / mở AutoCAD | Dòng bấm sáng cam, chữ dưới nút chính đổi ngay; mở lại AutoCAD vẫn chọn mẫu đó |
| 762 | Có tường khép kín một phòng CHƯA có tag: chọn mẫu → Triển khai phòng → bấm vào giữa phòng → bấm chỗ đặt | Không hiện bảng; tạo tag phòng (tên theo ô Tên phòng mới của mẫu, trống = "Phòng") + bộ triển khai theo mẫu (tỷ lệ, khổ, viền…). U một lần → mất cả phòng lẫn bộ |
| 763 | Như 762 nhưng bấm vào phòng ĐÃ có tag (cao trần khác mẫu) | Dùng phòng đó, giữ tên + cao trần của phòng (không đổi theo mẫu); bộ theo thiết lập mẫu |
| 764 | Triển khai phòng → bấm ra ngoài nhà / chỗ tường hở | Dòng lệnh + thông báo nhỏ "không thấy vùng kín…"; lệnh hỏi lại điểm (không thoát) |
| 765 | Triển khai phòng → gõ B → bấm trong phòng; lần sau chạy lệnh lại | Bảng lớn mở như cũ (đã áp mẫu); lời nhắc hiện "mở bảng"; lần sau vẫn mở bảng tới khi gõ B lần nữa |
| 766 | Triển khai phòng → gõ C → chọn polyline kín / tag / khung có sẵn | Như trước: luôn mở bảng; polyline chưa có tường vẫn hỏi dựng tường bao |
| 767 | Mở bảng (B), ô "Tên phòng mới" trong thẻ Mẫu: gõ "Phòng ngủ" → Lưu mẫu; bấm vào phòng trống mới | Mẫu lưu tên phòng; phòng mới tên "Phòng ngủ". Sau đó dời / sửa tường quanh phòng rồi ⟳ → biên phòng theo tường mới |
| 768 | Triển khai một phòng chữ nhật (không đặt khung bản vẽ); nhìn mặt bằng GỐC | Có nét đứt bo góc ôm phòng, nằm ngoài mặt tường ~300; ký hiệu vòng tròn + mũi tên A/B/C/D dưới tag phòng (không đè tag); ký hiệu trích đoạn ngoài góc trên-phải ghi "01" / "—" có leader gãy chạm nét đứt. Tag phòng chỉ có MỘT (của tab Nội thất) |
| 769 | Triển khai phòng chữ L | Nét đứt chạy theo hình chữ L (không thành chữ nhật), góc lõm cũng bo |
| 770 | Triển khai phòng thứ hai, có tick "Đặt vào khung bản vẽ" (bảng, gõ B) | Ký hiệu trích đoạn ghi "02" và số hiệu khung bản vẽ của mặt bằng triển khai (vd. KT-08) ngay sau lệnh |
| 771 | MOVE ký hiệu trích đoạn sang chỗ khác (hoặc kéo grip) | Leader tự nối lại tới chỗ mới (ngay sau lệnh hoặc sau ⟳); ⟳ lần nữa vẫn giữ chỗ mới |
| 772 | Bấm đúp ký hiệu trích đoạn, đổi số trên thành "5a"; bấm đúp ký hiệu hướng nhìn, đổi "A" thành "A1" | Sau ⟳ giữ "5a"; mặt cắt A của bộ đổi tên thành "MẶT CẮT A1" (khung mặt cắt + ký hiệu trên mặt bằng triển khai) |
| 773 | Kéo grip một đỉnh nét đứt rồi ⟳; sau đó Triển khai › Cập nhật bảng (gõ C chọn neo) tick "Vẽ lại cả nét sửa tay" | ⟳ giữ nét đứt đã kéo; Vẽ lại cả nét sửa tay → nét đứt, ký hiệu về chỗ tự, số về "0x" |
| 774 | Bấm chọn ký hiệu trích đoạn / hướng nhìn / nét đứt (không lệnh) | Chọn đúng đối tượng đó (không nhảy sang tường / phòng), MOVE / grip được; Ctrl+Z, ESC như AutoCAD thường |
| 775 | Mở bản vẽ có bộ triển khai CŨ (trước bản này), bấm ⟳ | Bộ cũ có thêm nét đứt + ký hiệu trên mặt bằng gốc, số trích đoạn đánh tiếp 01, 02… |
| 776 | Mở bản vẽ đã thử bản V3 trước (ký hiệu chỉ còn chữ, như ảnh 08/11), bấm ⟳ | Vòng tròn + mũi tên của ký hiệu hướng nhìn, vòng tròn + vạch chia của trích đoạn hiện lại; tag / ký hiệu mặt cắt / cos trên mặt bằng triển khai đủ nét; ký hiệu hướng nhìn P1 không đè giường |
| 777 | Triển khai một phòng (hoặc ⟳ bản vẽ đã có bộ) — nhìn ký hiệu hướng nhìn trên mặt bằng gốc | Hình thoi + vòng tròn + 2 đường chéo, phần ngoài vòng tròn tô xám đậm; ô trên / phải / dưới / trái ghi tên mặt cắt A / B / C / D (như ảnh mẫu 08/11) |
| 778 | Bấm chọn ký hiệu hướng nhìn (không lệnh) | Hiện mini panel "Ký hiệu hướng nhìn": 4 ô A / B / C / D xếp chữ thập + ô Mẫu; ô phía không có cạnh phòng mờ, không bấm được |
| 779 | Trên panel bỏ tick D | Ô trái của ký hiệu thành trống (hình giữ nguyên), khung MẶT CẮT D trong bộ bỏ đi; tick lại D → mặt cắt D vẽ lại. Bỏ tick ô cuối cùng → báo "Cần ít nhất một mặt cắt". U một lần lùi được |
| 780 | Bấm chọn nét đứt bao phòng | Panel "Nét đứt bao phòng": Cách tường 6, Bo góc 6 (mm giấy), Ẩn nét đứt, Chỉ nét này; chữ mờ "Áp mọi bộ triển khai." |
| 781 | Gõ Cách tường 10 → Enter (không tick Chỉ nét này) | MỌI bộ triển khai trong bản vẽ đổi nét đứt (ở 1:50 cách mặt ngoài tường 500); triển khai phòng mới cũng dùng 10 (nhớ trên máy) |
| 782 | Tick Chỉ nét này, gõ Bo góc 0 → Enter; rồi chọn nét đứt phòng khác, gõ Cách tường 4 | Phòng đầu góc nhọn, giữ riêng; lần đổi chung sau KHÔNG đè phòng đầu. Bỏ tick Chỉ nét này ở phòng đầu → về kiểu chung |
| 783 | Gõ số sai (chữ, số âm) vào ô Cách tường → Enter; gõ Cách tường rồi bấm ngay ô Bo góc gõ tiếp | Báo "Nhập số từ 0 đến 1000", ô trả số cũ. Số vừa gõ ở ô đầu không mất, ô Bo góc gõ tiếp được |
| 784 | Đổi tỷ lệ bản vẽ (⚙ Tiêu chuẩn) 1:50 → 1:100, bấm ⟳ | Nét đứt cách tường / bo góc gấp đôi theo tỷ lệ (cùng mm trên giấy); ký hiệu to theo |
| 785 | Bấm chọn ký hiệu trích đoạn → đổi Số chi tiết "5a" Enter; bấm ↺; đổi Số bản vẽ "NT-01"; bấm ↺ | Ký hiệu đổi theo; ↺ về số tự (01…) / số khung bản vẽ ("—" khi chưa có khung) |
| 786 | Panel trích đoạn → Đánh số lại (bản vẽ có 3 bộ đã xóa bớt / sửa số) | Mọi trích đoạn đánh lại 01, 02, 03 theo thứ tự tạo |
| 787 | Vẽ một block có 4 thuộc tính (trên / phải / dưới / trái) như ảnh mẫu, chèn vào bản vẽ; panel hướng nhìn → Mẫu → "Chọn block trong bản vẽ…" → bấm block đó | Dòng lệnh báo đã thêm mẫu; MỌI ký hiệu hướng nhìn đổi sang block của bạn (đúng chỗ, xoay theo phòng, chữ đúng ô); file `%AppData%\TPArch\Symbols\deploy-symbols.json` + `<tên block>.dwg` có |
| 788 | Chọn block chỉ có 2 / 3 thuộc tính làm mẫu hướng nhìn; chọn block ẩn danh / ký hiệu mẫu của tool | Báo lý do (cần 4 thuộc tính / chọn block có tên), không đổi gì |
| 789 | Mở bản vẽ KHÁC, triển khai phòng; rồi gửi file cho máy không có thư viện (hoặc đổi tên thư mục Symbols), mở, bấm ⟳ | Bản vẽ khác dùng luôn mẫu tự vẽ (chép từ thư viện); máy không có thư viện vẫn vẽ đúng block của bạn (thông tin mẫu lưu trong bản vẽ) |
| 790 | Panel trích đoạn → Mẫu → chọn block trích đoạn tự vẽ (2 thuộc tính trên / dưới); chọn 2 phòng cùng lúc rồi sửa số | Mọi trích đoạn đổi mẫu, leader vẫn chạm nét đứt; sửa số áp cho cả 2 phòng, panel vẫn mở sau khi sửa |
| 791 | Sau khi cài bản có TPArch.Loader (THU-NHANH): mở AutoCAD bình thường | TP-Arch nạp như cũ (palette, lệnh TPA_*); dòng lệnh KHÔNG có chữ "bản thử" |
| 792 | AutoCAD làm việc đang mở → bấm `THU-SONG-SONG.bat` (lần đầu kéo thả file .dwg thử vào) | Mở AutoCAD thứ hai với file thử, dòng lệnh "TP-Arch bản thử: …"; AutoCAD làm việc vẫn chạy |
| 793 | AutoCAD thử đang mở → bấm `THU-SONG-SONG.bat` lần nữa | Chỉ AutoCAD thử bị đóng rồi mở lại; AutoCAD làm việc không đổi |
| 794 | Bộ triển khai đã có ở 1:100 → bấm ⟳; triển khai phòng mới | Ký hiệu hướng nhìn vòng tròn Ø 700 (hình thoi to theo), chữ A–D vẫn nằm giữa 4 ô, không chạm viền / đường chéo |
| 795 | Bản vẽ có lưới cũ → mở bảng Lưới trục, bấm Lưu (hoặc sửa một trục) | Bóng trục đổi sang ký hiệu mới: vòng đậm vàng Ø700 + vòng mảnh Ø800 + 4 vạch (1:100), chữ Arial to; nét trục dừng ở đầu vạch |
| 796 | Bấm vào một bóng trục → Properties | Block TPA_BONG_TRUC_…, Scale X = tỷ lệ bản vẽ (1:100 → 100), Scale Uniformly; mini panel / grip là của trục đó |
| 797 | Bấm đúp bóng → sửa tên A thành A1 → OK | Trục đổi tên A1, bóng đầu kia (nếu có) + mặt cắt / trích đoạn / dim theo tên mới |
| 798 | ERASE riêng một bóng; MOVE riêng một bóng | Sau lệnh, bóng hiện lại / về chỗ cũ (bóng không mang nghĩa BIM riêng) |
| 799 | Mặt cắt, trích đoạn, bộ triển khai phòng có trục → ⟳ | Bóng trục cùng ký hiệu mới, cỡ theo tỷ lệ khung |
| 800 | Chọn một trục + bóng của nó → COPY lên 1500 → bấm đúp bóng bản chép, gõ K5 | Sau lệnh có trục mới K5 song song (nét + bóng), bản chép thừa tự dọn |
| 801 | Mở tab Cửa (hoặc tab bất kỳ) → bấm chọn ký hiệu / cửa / tường rồi Esc bỏ chọn, lặp vài lần | Dòng dưới tên tab đổi giữa mô tả và "đang chọn …" nhưng nút, danh sách bên dưới đứng yên, không nhảy |
| 802 | Bản vẽ có phòng bị mất nét đứt (như P3) → bấm ⟳ | Nét đứt hiện lại; mọi nét đứt dày hơn chút (0,25 mm giấy — 12,5 ở 1:50) |
| 803 | Bấm ký hiệu trích đoạn của một phòng → bấm nút con mắt "Nét đứt" | Nét đứt phòng đó ẩn, icon đổi mắt gạch; bấm lại → hiện; phòng khác không đổi |
| 804 | Bấm nét đứt → panel: nút gạt Mọi phòng / Phòng này; đổi Cách tường ở "Mọi phòng" rồi ở "Phòng này" | Mọi phòng: mọi nét đứt đổi (trừ phòng đặt riêng); Phòng này: chỉ nét đang chọn; bấm lại Mọi phòng = về kiểu chung |
| 805 | Bấm ⚙ cạnh tên panel → đổi Độ dày 0,5, Kiểu nét HIDDEN, Tỉ lệ nét 10, Layer, Màu 3 | Nét đứt đổi ngay theo phạm vi; ⚙ tô cam khi đang mở; mở lại AutoCAD phần Nét vẫn mở / đóng như lần trước |
| 806 | Triển khai một phòng mới | Có nét đứt (không còn bị ẩn theo thiết lập cũ), nét theo kiểu chung (độ dày / kiểu nét đã chọn ở "Mọi phòng") |
| 807 | Bản vẽ có bộ triển khai cũ → chạy một lệnh bất kỳ / bấm ⟳ | Ký hiệu trích đoạn đổi sang mẫu mới: vòng Ø800 + Ø900 (1:100) cùng màu layer ký hiệu, vạch ngang, số chi tiết cao 200, số bản vẽ cao 150, tên "CHI TIẾT …" trên vai leader |
| 808 | Bấm ký hiệu trích đoạn → Properties; EATTEDIT | Block TPA_TK_TRICH_…, Scale X = tỷ lệ bản vẽ, Scale Uniformly; chữ: Arial, Height 2 × tỷ lệ, Width factor 0.8, Justification Center |
| 809 | Bấm leader của trích đoạn → Properties; phòng có nét đứt bo góc | Loại Leader, Dim style TPA_TK_LEADER_<tỷ lệ>, Arrow = Dot; chấm tròn nằm ĐÚNG trên nét đứt (cả khi gần góc bo); MOVE ký hiệu rồi ⟳ → leader nối lại |
| 810 | Bấm ký hiệu trích đoạn → mini panel ô "Tên": gõ "CHI TIẾT WC" Enter; rồi bấm ↺ | Chữ trên vai leader đổi, vai dài theo chữ; ↺ về "CHI TIẾT <tên phòng>". EATTEDIT sửa TEN_CT rồi ⟳ → giữ chữ đã sửa |
| 811 | MOVE ký hiệu trích đoạn sang phía bên kia nét đứt → ⟳ | Tên chi tiết chuyển sang phía nét đứt (luôn nằm giữa ký hiệu và nét đứt), leader nối lại |
| 812 | Bấm ký hiệu trích đoạn (vd. BV-13) → mini panel hiện → nhấn Tab | Màn hình zoom vừa khung BV-13, ký hiệu vẫn đang chọn, dòng nhắc panel đổi "Tab Về trích đoạn"; nhấn Tab lần nữa → về ký hiệu + nét đứt bao phòng; Tab tiếp → lại đến bản vẽ |
| 813 | Panel trích đoạn đang mở: gõ "L" rồi Tab (tự hoàn tất lệnh); Ctrl+Tab; Tab trong ô Properties; bấm icon khung có mũi tên cạnh Số bản vẽ; bộ chưa đặt khung | Tab hoàn tất lệnh / Ctrl+Tab chuyển bản vẽ / Tab trong Properties chạy như AutoCAD bình thường; icon = như Tab; chưa có khung → zoom tới hình của bộ + thông báo. ⌨ Phím tắt có dòng "Đến / về bản vẽ — Tab", không còn gõ tắt BV |
| 814 | Bấm ký hiệu hướng nhìn → rê chuột vào ô B (phải) → Tab; Tab lần nữa; rê vào ô C → Tab | Zoom vừa hình mặt cắt B (cả tên hình); Tab → về ký hiệu hướng nhìn + nét đứt; ô C → mặt cắt C. Ô trống / mặt cắt đang tắt → thông báo, màn hình đứng yên. Phòng xoay: ô theo đúng hướng của ký hiệu |
| 815 | Bản vẽ có tường cũ → tab Cài đặt "Vẽ lại tường" (TPA_WALL_REGEN) | Tường thành polyline kín + hatch; LIST một hatch: Associative; không còn block TPA_TUONG_…; cửa giữ nguyên |
| 816 | Nhìn chỗ các tường gạch nối nhau (góc L, chữ T, vách WC) | Một vùng liền, không có đường nối giữa hai tường; tường khác vật liệu (BTCT) là vùng riêng; tường dừng ở mặt cột |
| 817 | Bấm vào hatch / viền tường (vùng gộp) | Mini panel tường của tường GẦN CHỖ BẤM; đổi Kiểu trên panel → tường đổi, panel vẫn mở (nét tim được chọn lại) |
| 818 | Bấm nét tim tường (bật layer tim nếu tắt) → kéo grip đầu tường / grip dời giữa tường | Như trước: tường dài ra / dời, vùng gộp + hatch vẽ lại đúng, tường nối theo |
| 819 | MOVE / COPY / ERASE một nét tim bằng lệnh AutoCAD | Sau lệnh: tường dời / thêm tường mới / tường mất, vùng gộp + hatch + nét trát vẽ lại đúng; U hoàn tác được |
| 820 | Vẽ tường mới (TT), F1 bo, TR1, O1, BR1 tách, J1 gộp, X1 trên tường đã chuyển | Mọi lệnh chạy như trước; chọn tường bằng bấm vào hatch / viền được |
| 821 | Mặt cắt / trích đoạn / bản vẽ kịch bản / triển khai phòng → ⟳ | Tường vẫn có trong mặt cắt, khối lượng, phòng, sàn; bản vẽ kịch bản chép cả vùng + hatch tường |
| 822 | Lưu file → mở bằng AutoCAD không có TP-Arch, kéo grip polyline tường | Hatch chạy theo polyline (liên kết). Ghi chú: tool CHƯA đọc lại sửa trên vùng gộp (W4) — ⟳ / sửa tường sau đó vẽ lại theo dữ liệu |
| 823 | ERASE nét tim một tường (bật layer tim) → chờ 1 giây → Ctrl+Z MỘT lần | Tường, nét tim, vùng gộp + hatch hiện lại đủ ngay lần đầu (trước đây phải Ctrl+Z hai lần) |
| 824 | MOVE một cửa / cột / nét tim → cuộn chuột phóng to → Ctrl+Z hai lần | Lần 1 chỉ trả lại khung nhìn (như AutoCAD); lần 2 trả lại cả đối tượng + phần tool tự vẽ lại |
| 825 | Vẽ LINE / xóa nét thường → Ctrl+Z, Ctrl+Y; kéo grip tường → Ctrl+Z | Nét thường y như AutoCAD (không lùi thêm bước nào); kéo grip tường: một Ctrl+Z trả tường về chỗ cũ |
| 826 | Vẽ một tường gạch KHÔNG cửa (vd. dày 110). Bấm viền vùng tường (polyline, không phải nét tim) → kéo grip giữa cạnh mặt dài ra ngoài 50 (hoặc STRETCH chỉ bắt một mặt) | Sau khoảng 1 giây: tường dày 160, nét tim nằm giữa hai mặt mới; có kiểu dày 160 → tường lấy kiểu đó, không có → thông báo "chưa có kiểu dày 160 — tường thành thông số riêng"; hatch + nét trát + chỗ nối vẽ lại đúng |
| 827 | Cùng tường: STRETCH bắt cả hai mặt (cửa sổ chọn cắt ngang tường theo chiều dài) kéo vuông góc 300 | Tường dời 300, bề dày giữ nguyên, tường nối theo |
| 828 | STRETCH bắt đầu tường (cửa sổ chọn chỉ chứa cạnh đầu) kéo dọc tường 500 ra ngoài / vào trong | Tường dài / ngắn 500 ở đầu đó; cửa trên tường (nếu có) giữ chỗ tính từ đầu kia |
| 829 | MOVE / ROTATE cả vùng tường (chọn viền vùng) của một tường không cửa | Tường dời / xoay theo; nét tim đi theo |
| 830 | Tường có cửa (vùng bị cửa chia làm hai): MOVE hoặc kéo mặt của MỘT mảnh | Mảnh đó GIỮ hình bạn vừa sửa + thông báo "… còn đoạn khác (cửa / cột chia tường) không sửa cùng — chưa hiểu — giữ hình…"; tường không đổi. ⟳ Vẽ lại tường → vùng về theo tường |
| 831 | Kéo grip một đỉnh vùng lệch xiên (không song song mặt tường) | Giữ hình + thông báo "Có cạnh bị kéo xiên…"; gõ TPA_OPENING_SYNC lần nữa → vẫn giữ hình; sửa tường đó bằng tool / ⟳ → về theo tường |
| 832 | ERASE viền vùng tường; COPY viền vùng tường sang chỗ khác | ERASE: vùng + hatch tự vẽ lại, tường KHÔNG mất (báo "muốn xóa tường thì xóa nét tim"); COPY: bản chép bị bỏ (báo "muốn chép tường thì COPY nét tim") |
| 833 | Sau mỗi dòng 826–832: Ctrl+Z MỘT lần | Tường + vùng về đúng như trước thao tác |
| 834 | Lưu file có tường nét rời (Ctrl+S). Chép file → "doi-tac.dwg". Mở doi-tac.dwg bằng AutoCAD KHÔNG có TP-Arch (hoặc máy khác): kéo grip mặt một tường ra 50, MOVE nét tim một tường khác 300 (bật layer tim), kéo lệch một đỉnh vùng của tường thứ ba; lưu | — (chuẩn bị) |
| 835 | Mở lại file của bạn (bản gốc) → tab Đối tác → Quét file đối tác → chọn doi-tac.dwg | Bảng Thay đổi có: "Tường (tên) — Dày: … → …", "Tường — Vị trí … dời 300 mm", "Vùng tường (tên) — Chưa hiểu: …"; cột Trạng thái "Áp được" |
| 836 | Bấm Áp hết | Tường thứ nhất dày thêm 50, tường thứ hai dời 300, tường thứ ba giữ nguyên; vùng + hatch + chỗ nối vẽ lại đúng; Ctrl+Z một lần trả lại hết |
| 837 | Trước khi quét: tự sửa tường thứ nhất bằng tool (đổi kiểu) → quét lại doi-tac.dwg | Dòng tường thứ nhất là XUNG ĐỘT "Bạn cũng đã sửa tường này sau khi gửi", Áp hết bỏ qua dòng đó |
| 838 | Mở thẳng doi-tac.dwg bằng TP-Arch → tab Đối tác → Quét file đang mở → Áp hết | Như 835–836 nhưng ngay trong file đó; dòng "Vùng tường … Chưa hiểu" áp = vùng lệch vẽ lại theo tường. Bỏ chọn dòng đó rồi "Áp mục đã chọn" → vùng lệch giữ nguyên |
| 839 | Trong doi-tac.dwg (không TP-Arch): ERASE viền vùng một tường → lưu → mở bằng TP-Arch → Quét file đang mở | Dòng "Vùng tường — đã xóa"; áp → vùng + hatch vẽ lại, tường không mất |
| 840 | Bật layer tim tường. Bấm nét tim một tường (không cửa) → Properties: sửa tọa độ đỉnh cuối cho dài thêm 1000 (hoặc PEDIT → Edit vertex) | Sau khoảng 1 giây tường dài thêm 1000, vùng + hatch + trát + chỗ nối vẽ lại đúng; dòng lệnh "cập nhật tường … theo nét tim đã sửa" |
| 841 | PEDIT nét tim → thêm một đỉnh (Insert) kéo ra ngoài | Tường thành gấp khúc theo nét tim mới |
| 842 | Tường có cửa: Properties kéo đỉnh ĐẦU nét tim dài thêm 500 | Tường dài ra phía đầu, cửa ĐỨNG YÊN trên bản vẽ |
| 843 | Tường có cửa: sửa đỉnh làm nét tim xoay đi chỗ khác (cửa không còn trên tường) | Báo "Cửa … không còn nằm trên tường … — trả nét tim về như cũ"; nét tim về như cũ |
| 844 | Đối tác (AutoCAD không TP-Arch) kéo grip đỉnh nét tim một tường, lưu → bạn Quét file đối tác | Dòng "Tường (tên) — Dài: … → …" (hoặc "Đường vẽ: 2 → 3 đỉnh"); Áp hết → tường theo nét tim mới |
| 845 | Bản vẽ cũ còn tường block (chưa ⟳): EATTEDIT sửa DAY của block tường | Báo "thông số tường chỉ sửa bằng tool…"; tường chuyển sang dạng nét rời, bề dày giữ như cũ |
| 846 | Mở bản vẽ có tường trát → ⚙ Vẽ lại tường; zoom góc L, chữ T, cửa, đầu tường tự do | Lớp trát là vùng kín (bấm vào thấy một polyline kín), KHÔNG hatch, hình như trước (góc, chữ T, vữa bọc đầu tường / má cửa liền, không hở / không chồng); nét lõi vẫn rõ |
| 847 | Tường có trát KHÔNG cửa (vd. vẽ tường mới kiểu có trát): bấm vùng trát, kéo grip giữa cạnh mặt trát ra ngoài 10 (cạnh xa tường) | Trát mặt đó dày thêm 10 (dòng lệnh "trát … 15 → 25"), kiểu có trát đó → nhận kiểu, không → "thông số riêng" |
| 848 | Kéo cạnh mặt trát của tường bị cửa chia làm hai (chỉ một đoạn) | Giữ hình + báo "còn đoạn khác… chưa hiểu"; ⟳ → về theo tường |
| 849 | MOVE / kéo mép phía lõi của vùng trát | Giữ hình + báo; ⟳ → về theo tường |
| 850 | STRETCH bắt đầu tường có trát (cả lõi lẫn trát) kéo dài 500 | Tường dài 500, lớp trát vẽ lại theo, KHÔNG báo gì về trát |
| 851 | Đối tác kéo mặt trát rồi gửi file → Quét file đối tác | Dòng "Tường (tên) — Trát trái / phải: … → …"; Áp hết → đúng |
| 852 | Bản vẽ có phòng (và bộ triển khai phòng): bấm một tường → bảng mini; đổi kiểu, bấm Lật phía, sửa Cao… nhiều lần liên tiếp | Bảng mini KHÔNG tắt sau mỗi lần đổi, tường vẫn đang chọn; phòng / bộ triển khai vẫn tự cập nhật theo |
| 853 | Tab Tường: bấm nút Vẽ tường, rê chuột vào bản vẽ (KHÔNG bấm trước) | Hình tạm tường chạy theo chuột ngay, bấm điểm đầu là vẽ được — không khựng, không phải bấm thêm một lần. Tương tự nút Đặt cửa ở tab Cửa |
| 854 | Tab Tường: bấm MỘT LẦN vào kiểu T200 trong danh sách Kiểu tường | Kiểu T200 được chọn và lệnh vẽ tường bắt đầu ngay theo T200 (rê chuột vào bản vẽ là vẽ); ESC hủy. Nhấp đúp vào kiểu → mở bảng sửa kiểu |
| 855 | Tab Cửa: bấm MỘT LẦN vào một kiểu cửa | Chọn kiểu đó và vào lệnh đặt cửa ngay (bóng cửa bám tường); nhấp đúp → bảng sửa kiểu cửa |
| 860 | Tab Dự án: gõ Mã dự án (vd. KIMTON), Lưu. ⚙ Tiêu chuẩn › Đặt tên: ô Block nhóm | Ô Block nhóm hiện {DA}-{VITRI}-{NHOM}, dòng mờ "Vd. KIMTON-MBT1-TUONG"; sửa mẫu → dòng ví dụ đổi theo |
| 861 | Ribbon › Công trình › Đóng block tầng, bấm vào mặt bằng Tầng 1 | Dòng lệnh báo 3 block KIMTON-MBT1-TUONG / -TRUC / -VATDUNG; hình trên màn hình KHÔNG đổi chỗ; bấm vào tường → chọn cả block TUONG (Properties: Block Reference, tên block đúng). BLOCK / INSERT: điểm gốc block = giao trục 1-A |
| 862 | Sau khi đóng: ⟳ Cập nhật, Dim tự động, Vẽ lại tường, cập nhật phòng, thống kê tường / cửa, mặt cắt, 3D | Mọi thứ ra y như trước khi đóng (đủ tường, cửa, đồ, dim, diện tích phòng, số liệu bảng); hatch tường vẫn nằm dưới nét |
| 863 | Không có tool (hoặc tắt TP-Arch): REFEDIT / BEDIT block KIMTON-MBT1-TUONG, dời một vách, lưu | Mặt bằng gốc đổi theo |
| 864 | Ribbon › Trả block tầng, chọn một block tầng | Cả 3 block biến mất, tường / trục / đồ thành đối tượng rời như cũ (bấm tường lại có mini panel) |
| 865 | Đóng block tầng lần 2 sau khi vẽ thêm tường mới (rời) | Tường mới được thêm vào block TUONG đã có (không tạo block mới) |
| 866 | Tầng đã đóng block: bấm một lần vào mặt bằng (chọn block TUONG) | Thông báo nhỏ "Block tầng MBT1" có nút Sửa |
| 867 | Bấm Sửa trên thông báo (hoặc Ribbon › Mở block tầng) | Đầu palette hiện nút Lưu màu cam (rê chuột: "Lưu block tầng MBT1"); bấm tường → mini panel như thường; grip, F1, TR1… dùng được; trích đoạn có block tầng vẫn hiện hình cũ |
| 868 | Đang sửa: vẽ thêm một tường, đặt một cửa, rồi bấm nút Lưu ở đầu palette | Nút Lưu biến mất; tường / cửa mới nằm trong block TUONG; trích đoạn cập nhật hình mới; bấm tường lại chọn cả block |
| 869 | Tầng đã đóng, KHÔNG mở: bấm Vẽ tường ở tab Tường | Tool tự mở block tầng đang vẽ (thông báo + nút Lưu ở đầu palette), vẽ được ngay; xong bấm Lưu |
| 870 | Tầng CHƯA đóng block: Triển khai phòng lần đầu | Sau khi đặt bộ triển khai, dòng lệnh báo đã đóng block tầng (3 block); lần triển khai sau trên cùng tầng không đóng lại |
| 871 | Đang sửa: Ctrl+Z ngay sau Mở để sửa | Về lại trạng thái đã đóng (nút Lưu ở đầu palette tắt) |
| 872 | File có bộ triển khai phòng cũ: Đóng block tầng của tầng đó, bấm ⟳ | Mặt bằng phòng của bộ chỉ còn đúng phòng đó (phòng bên cạnh biến mất), cắt theo đường bao bo góc ôm phòng (không thấy đường bao); bấm vào tường trong mặt bằng triển khai → chọn cả block …-MBT1-TUONG |
| 873 | Như 872: nhìn dim + bóng trục | Hàng dim 1 cách mép cắt 7 mm giấy, hàng 2 cách thêm 7 mm; nét trục từ mép cắt ra, bóng trục ngoài hàng dim ngoài cùng; không còn bóng trục đôi |
| 874 | Mini panel nét đứt (bấm nét đứt ở mặt bằng gốc): đổi Cách tường từ 6 lên 10 | Vùng cắt của mặt bằng triển khai rộng ra theo, dim / bóng trục lùi ra theo |
| 875 | Tầng chưa đóng block: Triển khai phòng mới (bấm trong phòng, bấm chỗ đặt) | Dòng lệnh báo đã đóng block tầng; mặt bằng của bộ mới là bản chèn block cắt theo đường bao (như 872). Thử lại trên tầng khác nhưng Esc ở bước bấm chỗ đặt → tầng KHÔNG bị đóng block |
| 876 | Tầng đã đóng: Mở block tầng (hoặc REFEDIT), dời một vách trong phòng, Lưu | Mặt bằng gốc VÀ mặt bằng triển khai đổi theo (cùng một block) |
| 877 | Ribbon › Trả block tầng, rồi ⟳ | Mặt bằng triển khai vẽ lại bằng nét như trước |
| 879 | Tầng đã đóng block có bộ triển khai phòng: bấm ⟳ | Mỗi mặt cắt A–D thành block …-MCA-P1-TUONG… (bấm nét tường trong mặt cắt → chọn cả block); dim, cos, ghi chú cấu tạo, trục vẫn là nét rời; hình y như trước |
| 880 | REFEDIT block mặt cắt A, kéo nét trần xuống 100, REFCLOSE lưu | Thông báo nhỏ "Mặt cắt A – P1 không khớp mặt bằng" có nút Cho khớp; dòng lệnh ghi "Cao trần … → …"; mặt cắt GIỮ nét đã kéo |
| 881 | Bấm Cho khớp, Enter (Mặt bằng theo mặt cắt) | Cao trần của phòng đổi theo (tab Nội thất / tag phòng); mặt cắt dựng lại khớp; bấm Cho khớp lần nữa → "đang khớp" |
| 882 | REFEDIT block mặt cắt có cửa sổ, kéo mép phải ô cửa ra 100, lưu → Cho khớp → C | Cửa sổ trong mặt bằng rộng thêm 100, mép trái giữ chỗ; mặt cắt + mặt bằng triển khai khớp |
| 883 | Như 880 nhưng Cho khớp → gõ B | Mặt cắt dựng lại theo mặt bằng (bỏ phần kéo tay), cao trần phòng không đổi |
| 884 | Đang REFEDIT block tường của tầng: sửa một vách, bấm ⟳ | Dòng lệnh "đang sửa block (REFEDIT / BEDIT) — đóng xong… rồi chạy lại", không vẽ gì; REFCLOSE lưu → bộ triển khai tự vẽ lại; block tường KHÔNG chứa nét dim / ký hiệu triển khai (BEDIT xem thử) |
| 885 | Mặt cắt đã sửa tay, rồi đổi cao trần ở mặt bằng (tab Nội thất) | Mặt cắt giữ phần sửa tay + báo không khớp; Cho khớp B → mặt cắt theo cao trần mới |
| 886 | Bộ triển khai cũ (mỗi hình một khung): bấm ⟳ | Mọi khung của bộ cùng khổ A3 và cùng một tỷ lệ (vd. mặt cắt trước ở 1:25 nay 1:50 như mặt bằng); khung xếp lại thành hàng, hình nằm giữa khung |
| 887 | Triển khai phòng mới (bảng: khổ "Tự chọn", ô Tự bật) | Các khung A3 ngang, cùng một tỷ lệ chi tiết nhất mà mọi hình vừa |
| 888 | Bấm chọn một khung bản vẽ của bộ | Bảng nhỏ "Khung bản vẽ BV-…" hiện: ô "Tự chọn khổ và tỷ lệ" đang bật, Khổ / Hướng / Tỷ lệ mờ |
| 889 | Bỏ Tự, chọn Tỷ lệ 1:20 | Hình trong khung vẽ lại ở 1:20 (chữ / dim / ký hiệu đúng cỡ), khung đổi cỡ (A3 không vừa → khổ lớn hơn), các khung sau dời ra cho khỏi chồng |
| 890 | Bật lại Tự | Hình và khung về khổ chuẩn + tỷ lệ chung của bộ |
| 891 | Bấm chọn một khung bản vẽ KHÔNG thuộc bộ triển khai (khung đặt tay), đổi Khổ A2 | Khung đổi cỡ, giữ góc trái dưới; không có ô Tự |
| 892 | Ctrl+Z một lần sau khi đổi ở bảng nhỏ | Khung + hình về như trước |
| 893 | Đặt (hoặc chép) một khung bản vẽ bao quanh mặt bằng một tầng, bấm chọn khung | Bảng nhỏ hiện tên "Mặt bằng Tầng …", ô Tỷ lệ = tỷ lệ của tầng; KHÔNG có ô Tự |
| 894 | Đổi Tỷ lệ 1:100 ở bảng nhỏ đó | Tên bản vẽ ghi TL 1:100 và chữ to gấp đôi (nếu trước là 1:50), bóng trục / cos / dim / tag tự động của tầng đó to theo; tầng khác giữ nguyên; khung A3 1:100 nằm giữa mặt bằng (bọc cả tên) |
| 895 | Bấm ⟳ | Tầng đó vẫn 1:100 |
| 896 | Chọn lại khung, chọn Khổ A4 (hoặc tỷ lệ chi tiết hơn) mà hình không vừa | Dòng nhắc vàng có icon "Không vừa khổ — chọn …" dưới các ô (xem cả chế độ sáng / tối); tool không tự đổi khổ / tỷ lệ |
| 897 | Bấm đúp tên bản vẽ của mặt bằng, sửa TY_LE thành TL 1:75 | Tầng đổi tỷ lệ 1:75: bóng trục / dim / cos vẽ lại theo |
| 898 | Mở bảng tầng (⚙ Tầng & cao độ), đổi tên một tầng rồi Lưu | Tỷ lệ riêng của các tầng giữ nguyên |
| 899 | Ctrl+Z một lần sau khi đổi tỷ lệ ở bảng nhỏ | Tầng + khung về như trước |
| 900 | Tầng có tường, cột, dầm, sàn, phòng: đổi tỷ lệ tầng 1:50 → 1:100 ở bảng nhỏ khung mặt bằng | Hatch tường / cột thưa gấp đôi, nét đứt dầm dài gấp đôi, chữ sàn + tag phòng to gấp đôi; tầng khác giữ nguyên |
| 901 | Ctrl+Z một lần | Hatch / nét đứt / chữ về như trước cùng tỷ lệ tầng |
| 902 | Đổi lại 1:100, bấm ⟳ | Hatch / chữ vẫn theo 1:100 |
| 903 | Chọn một tường của tầng 1:100 (đang vẽ ở tầng khác 1:50) | Dim tạm chữ cỡ theo 1:100; vẽ tường / đặt cột mới ở tầng đang vẽ → chữ hình tạm theo 1:50 |
| 904 | Dời một cột bằng MOVE (chưa bấm gì khác) rồi đổi tỷ lệ tầng đó | Thông báo vàng "… cấu kiện có sửa chưa đồng bộ — giữ nguyên"; cột không mất, bấm ⟳ thì cột theo tỷ lệ mới |
| 905 | Tạo bản vẽ kịch bản (vd. Mặt bằng lát sàn) có khung; bấm chọn khung đó | Bảng nhỏ hiện tên bản vẽ kịch bản, Tỷ lệ = tỷ lệ của tầng; không có ô Tự |
| 906 | Đổi Tỷ lệ chi tiết hơn tầng (tầng 1:100 → 1:50) | Chữ tên, dim, bóng trục, tag phòng, ký hiệu cos, hatch tường trong bản vẽ kịch bản nhỏ còn một nửa; tường / cửa giữ đúng cỡ; khung đổi cỡ giữa hình; mặt bằng tầng gốc KHÔNG đổi |
| 907 | Bấm ⟳ | Bản vẽ kịch bản vẫn 1:50 |
| 908 | Ctrl+Z một lần sau khi đổi | Bản vẽ kịch bản + khung về như trước |
| 909 | Chọn lại khung kịch bản, đặt Tỷ lệ bằng đúng tỷ lệ tầng; sau đó đổi tỷ lệ tầng ở khung mặt bằng | Bản vẽ kịch bản đi theo tỷ lệ tầng mới (không còn tỷ lệ riêng) |
| 910 | Tạo mặt cắt (hoặc mặt đứng) công trình, đặt / chép một khung bản vẽ bao quanh nó, bấm chọn khung | Bảng nhỏ hiện tên "Mặt cắt a-a" (hoặc mặt đứng), Tỷ lệ = tỷ lệ mặt cắt (chưa đặt = ⚙ Cài đặt); không có ô Tự |
| 911 | Đổi Tỷ lệ (vd. 1:50 → 1:100) | Tên TL 1:100, chữ cos / tên tầng / dim / bóng trục to gấp đôi; tường / sàn / dầm bị cắt giữ đúng cỡ; khung đổi cỡ quanh mặt cắt |
| 912 | Bấm ⟳ | Mặt cắt vẫn 1:100 |
| 1756 | Mở palette (theme GitHub hoặc Tối), tab Vẽ | Nút chữ nhật 3 cột: ô icon tô nhạt màu nhóm + chữ ngắn (Vẽ tường, Từ nét, Theo lưới…); nút đầu mỗi nhóm nền / viền nhạt; tên nhóm chữ hoa có màu (Tường xanh ngọc, Cửa xanh dương, Kết cấu đỏ, Nội thất xanh lá, Trần tím, Chuẩn hóa vàng); nhóm SỬA ở cuối, nút nhỏ 4 cột, mặc định đóng |
| 1757 | Rê chuột lên một nút; bấm tên nhóm; đóng / mở AutoCAD | Viền nút sáng màu nhóm; chú thích "Tên lệnh · gõ tắt"; bấm tên nhóm thu gọn / mở, lần sau mở AutoCAD giữ nguyên |
| 1758 | Bấm từng nút tab Vẽ / Triển khai / Thống kê | Chạy đúng lệnh như trước (chỉ đổi giao diện); tab Triển khai: Bản vẽ → Chú thích → Mẫu phòng → kịch bản → ký hiệu → 3D dưới cùng |
| 1759 | Đầu palette + thanh icon dọc | Logo compa (gạch T cam, chân bút trắng) + "TP Arch" ("Arch" màu cam); thanh dọc: Dự án, ⚙ Tiêu chuẩn, Trục & Cos, Vẽ, …; tên tab có icon cam đứng trước |
| 1760 | Tab Trục & Cos, Dự án, Xuất bản, Đối tác | Nút cùng kiểu chữ nhật có ô icon cam nhạt (nút đầu nổi bật); tên nhóm chữ cam + vạch + ▾ (không còn khung thẻ) |
| 1761 | Bấm một tường / cửa → mini panel; mở ▸ Nâng cao | Icon panel trong ô cam nhạt, tên đậm; "NÂNG CAO" chữ cam + vạch + mũi tên; ô gạt đang chọn cam đặc |
| 1763 | Kéo palette hẹp nhất rồi kéo rộng dần | Hẹp: nút 2 cột (Sửa 3 cột), chữ không bị cắt cụt (dài quá thì "…"); rộng: 3 cột (Sửa 4 cột) |
| 1762 | Bấm nút theme đổi Tối → GitHub → Sáng khi đang mở tab Vẽ | Màu nhóm, ô icon, viền nút đổi theo theme ngay (theme Sáng màu đậm hơn, chữ đọc rõ) |
| 1764 | Tab ⚙ Tiêu chuẩn: bấm chip 1:50 → bấm 1:100 → bấm "Khác", gõ 75 | Chip đang chọn màu cam; "Chữ thường / Tiêu đề / Chữ dim" hiện "→ N trên bản vẽ" đổi theo tỷ lệ; Khác hiện ô 1: gõ số; icon Lưu sáng |
| 1765 | Đổi "Chữ dim" 2,5 → 3 rồi Lưu; dim đã vẽ | Dim tool vẽ (kiểu M-Dim_1.<tỷ lệ>) chữ to lên ngay; Ctrl+Z một lần về như cũ |
| 1766 | Chọn vài nét trên bản vẽ → bấm ô layer "Wall" trên tab | Nét chuyển sang layer A_Wall; thông báo "Đã đưa N đối tượng vào layer…"; Ctrl+Z một lần trả lại |
| 1767 | Không chọn gì, bấm một ô layer | Không hỏi gì trên dòng lệnh; ô đó viền cam, khung sửa (tên, layer, màu, nét) hiện bên dưới |
| 1768 | Bấm icon hút (ống nhỏ giọt) cạnh LAYER → bấm một bức tường | Tab chọn đúng ô layer của tường; layer chưa có trong bảng → thông báo "chưa có trong bảng — bấm + để thêm" |
| 1769 | Chọn vài hatch → bấm ô vật liệu "Gạch"; bấm icon hút cạnh VẬT LIỆU → bấm một hatch | Hatch đổi mẫu + mật độ theo vật liệu; hút → tab chọn vật liệu cùng mẫu hatch |
| 1770 | Gõ "wall" vào ô lọc | Chỉ còn ô layer / vật liệu có chữ "wall"; số đếm cạnh tên khối đổi; xóa chữ → hiện lại hết |
| 1771 | Mục Đặt tên: bấm {DA} rồi {VITRI}; bấm ⋯ ở một dòng đánh số | Chữ chèn vào ô mẫu tên block nhóm, dòng mẫu bên dưới đổi; ⋯ mở thêm Nhóm, Thứ tự, Từng cái |
| 1772 | Tab Dự án: điền khối Khung tên (Đơn vị TK, Chủ trì, Thiết kế, Kiểm tra, Giai đoạn, Ngày) → Lưu; xem một khung bản vẽ | Khung tên có hàng CHỦ TRÌ / KIỂM TRA / GIAI ĐOẠN và NGÀY đúng chữ vừa nhập; bản vẽ cũ (đã có ⚙ Khung tên trước đây) vẫn hiện đúng đơn vị / người vẽ |
| 1773 | Dự án → Lưu mẫu template; chọn thẻ template → Xuất, Xóa; nạp template ở bản vẽ khác (tick Khung tên) | Danh sách thẻ, thẻ đang chọn viền cam; Xuất / Xóa chạy theo thẻ chọn; bản vẽ khác nhận Đơn vị TK, Chủ trì… (ô trống trong template không xóa ô đang có) |
| 1774 | Tab Trục & Cos: bấm ghim trên một thẻ lưới đã lưu → Vẽ lưới | Thẻ ghim lên đầu, viền + ghim cam; bảng Vẽ lưới mở sẵn mẫu đó; bấm ghim lần nữa = bỏ ghim |
| 1775 | Tab Triển khai | Khối Chú thích có nút Ký hiệu tag + Khung tên; không còn nút Mẫu cắt (gõ TPA_SECTION_SYMBOL vẫn chạy); Mẫu phòng / kịch bản dạng thẻ |
| 1776 | Tab Xuất bản: bấm một dòng bản vẽ, bấm ↑ / ↓ cạnh tên khối | Dòng là thẻ, bản đang xem số màu cam; ↑ ↓ đổi thứ tự; bấm dòng zoom tới khung; In / PDF mờ |
| 1777 | Tab Đối tác (chưa áp thay đổi nào) | 5 ô: … + Nạp lại; NHẬT KÝ ÁP THAY ĐỔI trống có khung nét đứt + nút "Quét file đối tác" |
| 1778 | Tab Thống kê | Dòng nhắc "Bấm vào bảng đã đặt để đổi cột, nhóm, cách tính." — tắt được, mở lại AutoCAD không hiện nữa |
| 1779 | Bấm đồ nội thất → mini panel | Xoay / Lật / Xóa (đỏ) trên đầu panel; hàng "Áp tường" Tự do / Áp tường; bấm từng nút chạy đúng |
| 1780 | Bấm tag phòng → mini panel | Con mắt ẩn / hiện tên, diện tích… đổi trạng thái ngay; Hạ cos / Cao trần có "mm"; nút cập nhật + xóa trên đầu panel |
| 1781 | Bấm khung bản vẽ → mini panel | Khổ = dãy ô A4 … A0; Tự chọn là chip cạnh Tỷ lệ (bật → khổ mờ); Khe có "mm"; dòng nhắc Tự chọn ở đáy |
| 1782 | Bấm trục cos / dim / tag cửa / trục lưới → mini panel | Nút xóa đỏ trên đầu panel (không còn trong thân); hàng "Thông số" Đồng bộ / Riêng có nhãn; trục cos: chip "Tự đánh" cạnh Cos |
| 1783 | Mở bảng Kiểu tường, Kiểu cột / dầm / sàn, Vẽ lưới, Vẽ cao độ, Mã cửa | Thanh tên có ô icon + tên + ×; nhãn bên trái; chân bảng có dòng nhắc (Kiểu tường: "Lưu → mọi tường T… vẽ lại theo kiểu mới.") |
| 1784 | Đổi theme Tối → GitHub → Sáng với từng tab trên | Thẻ, chip, ô gạt, mắt, nút đỏ đổi màu theo theme, chữ đọc rõ |
| 1785 | Sau mỗi thao tác ở trên: Ctrl+Z, U, Esc, Space | Như AutoCAD thường; không có bước UNDO thừa khi chỉ bấm trên tab |
| 1786 | Mở palette, xem tab Vẽ / Triển khai / Thống kê / Dự án / Trục & Cos / Xuất bản / Đối tác | Mọi nút, ô icon, tên nhóm cùng tông cam (không còn xanh, đỏ, tím, vàng); không nút nào sáng sẵn |
| 1787 | Bấm Vẽ tường (hoặc Triển khai, Vẽ lưới…) | Nút đó sáng cam (nền cam nhạt + viền) trong lúc lệnh chạy; Esc / xong lệnh → hết sáng |
| 1788 | Đầu palette | Logo compa giống bản thiết kế (gạch T cam dày, vòng khớp tròn có lỗ, chân bút trắng nhọn) + "TP Arch" |
| 1789 | Thanh icon dọc | Thứ tự: Dự án, Trục & Cos, Vẽ, Triển khai, Thống kê, ⚙ Tiêu chuẩn, Xuất bản, Đối tác, Bộ dữ liệu dự án, Ghi xref; Trợ giúp ở đáy; đầu palette không còn icon Đồng bộ |
| 1790 | Bấm nút Bộ dữ liệu dự án (thanh dọc) | Danh sách bộ mở sang phải như trước; có thay đổi chờ → nút sáng cam, bấm = cập nhật |
| 1791 | Sửa kiểu cửa trên file tổng có xref (cửa từ xref) | Nút Ghi xref (thanh dọc) sáng cam, rê chuột ghi số cửa chờ; bấm → xref cập nhật, nút hết sáng; tab Vẽ không còn nút Ghi xref |
| 1792 | Tab ⚙ Tiêu chuẩn | Thứ tự: Layer → Vật liệu → Tỷ lệ & chữ → Đặt tên; ô layer 3 cột, nét mẫu mảnh, không ô vuông màu; ô vật liệu 3 cột |
| 1793 | Đầu palette (cả khi có bản cập nhật / đang sửa block tầng) | Logo + chữ "TP Arch" luôn hiện; chip cập nhật / thanh sửa block nằm bên phải, trước các icon |
| 1794 | Tab Trục & Cos có lưới đã lưu (lưới vuông, lưới quạt) | Ảnh nhỏ: nét trắng gạch chấm, bóng tròn nhỏ không chữ ở đầu trên / trái (quạt: đầu ngoài); dòng dưới tên một dòng "5 × 4 trục · 1–5, A–D"; rê chuột thấy tóm tắt đủ |
| 1795 | Tab Trục & Cos có cao độ đã lưu | Ảnh nhỏ: nét gạch chấm + tam giác rỗng bên phải mỗi cao độ; dòng dưới "5 cao độ · tầng 3 600"; tên chữ thường 13 |
| 1796 | Tab ⚙ Tiêu chuẩn | Không còn dòng mô tả, "Đang dùng tiêu chuẩn gốc của tool", gợi ý "Chọn đối tượng…"; nét mẫu layer dày hơn, nét đứt vẫn thấy rõ |
| 1797 | Thanh icon dọc | ⚙ Tiêu chuẩn có icon chồng layer; ô đáy (Trợ giúp) là bánh răng; nút Bộ dữ liệu dự án + Ghi xref nằm ở đáy, ngay trên bánh răng, vẫn sáng cam khi có việc chờ |
| 1798 | Theme Tối, palette cạnh nền AutoCAD | Nền palette xám hơi lạnh, không còn cảm giác ám nâu; ô icon trên nút cam nhạt hơn; chữ, chữ mờ vẫn đọc rõ |
| 1799 | Tab Vẽ, Trục & Cos, Xuất bản, ⚙ Tiêu chuẩn; mini panel có ▸ Nâng cao | Tên nhóm (TƯỜNG, CỬA, CHUẨN HÓA, LAYER…) chữ trắng (theme Sáng: chữ đậm màu tối), vạch + ▾ như cũ; nút / icon vẫn cam |
| 1800 | File có nhiều bộ triển khai phòng (vd. Kim Ton tầng 3): gõ `TPA_PERF` | Dòng lệnh in "tìm bộ: … qua block neo … (N bộ)" KHÔNG có chữ "KHÁC"; dòng "đọc mô hình một lần" nhỏ hơn hẳn dòng "đọc mô hình từng bộ" |
| 1801 | Cùng file: dời một tường / sửa một cửa nằm trong phòng đã triển khai | Hình triển khai của phòng đó cập nhật đúng như trước; sau lệnh không khựng lâu (log "Sau lệnh: xét …" thường dưới 0,6 giây) |
| 1802 | Cùng file, không đổi gì: gõ `TPA_ROOM_DEPLOY_SYNC` | Xong dưới 1 giây, không bộ nào bị vẽ lại; Ctrl+Z không lùi thêm bước thừa |
| 1803 | Bấm ký hiệu hướng nhìn / trích đoạn / cos trên hình triển khai | Mini panel hiện ngay, đúng thông số như trước |
| 1804 | Vẽ nét Giật cấp / Khe rèm rồi Áp trần (file nhiều bộ) | Trần cập nhật đúng phòng vừa vẽ, các phòng khác giữ nguyên; nhanh hơn trước (log "Cập nhật trần … timPhong" nhỏ) |
| 1805 | Bản vẽ MỚI có vài tường / cửa / phòng: Thống kê → bảng tường, bảng cửa, bảng phòng | Mỗi lệnh ra một bảng (trước đây báo lỗi, không có bảng) |
| 1806 | Tường từ nét đối tác trên file hatch tường chồng lệch (file từng báo "Không dựng trọn được vùng") | Tường theo nét vẫn dựng; không còn báo lỗi cả lệnh |
| 1807 | Chọn tường có cửa sát mép tường; xóa một tường cạnh bộ triển khai rồi U; đóng AutoCAD | Không lỗi nào mới trong file log (vector độ dài 0, eWasErased, "Lỗi khi dừng module walls") |
| 1798 | Theme Tối, palette cạnh nền AutoCAD | Nền palette xám hơi lạnh, không còn cảm giác ám nâu; ô icon trên nút cam nhạt hơn; chữ, chữ mờ vẫn đọc rõ |
| 1808 | Bấm nút Bảng cửa, quét vài cửa (có cửa đi cao 2,4–2,7 m và cửa sổ) | Hình tạm khung A4 nằm ngang đi theo chuột; dòng lệnh "Bấm góc trái dưới khung bảng 1/50 A4 [T Tỷ lệ 1/100 A3]"; bấm đặt → khung A4 1/50, bảng cách đều mép khung, cửa cao nhất không chạm hàng KÍ HIỆU |
| 1809 | Như 1808 nhưng trước khi bấm đặt gõ `T` (hoặc bấm chữ T trên dòng lệnh / menu cạnh con trỏ) | Hình tạm đổi NGAY sang khung A3 to gấp đôi tại chỗ chuột, dòng lệnh ghi 1/100 A3; gõ T lần nữa → về 1/50 A4; bấm đặt → bảng đúng tỷ lệ đang hiện |
| 1810 | So hai bảng 1/50 A4 và 1/100 A3 của cùng cửa: DIST đo rộng / cao hình cửa; xem chữ, ký hiệu cửa, cos, dim | Hình cửa đo ra đúng kích thước thật ở cả hai bảng; ở bảng 1/50 khung, chữ, ký hiệu, cos, khoảng dim nhỏ bằng nửa bảng 1/100; dim dùng kiểu M-Dim_1.50 |
| 1811 | Chạy lại nút Bảng cửa sau khi đã gõ T ở lần trước | Lần mới vẫn mở sẵn 1/50 A4 (cố ý không nhớ — chỉ gõ T mới đổi) |
| 1812 | Bản vẽ có bảng cửa cũ (vẽ trước bản này, 1/100 A3): sửa một cửa / bấm ⟳ | Bảng cũ vẫn khung A3 1/100, chỉ cột cửa đổi vẽ lại; Esc lúc đặt bảng mới → không vẽ gì, Ctrl+Z một lần bỏ cả bảng vừa vẽ |
| 1823 | Bấm chọn một tường (không lệnh) | Đầu panel "Tường", dòng dưới mờ "T200 · dài 4 250" (chọn nhiều: "T200 · 3 tường"); ô Kiểu thấy đủ mã · hình · bề dày; "Mép trái · Tim · Mép phải" đủ chữ, không chạm mép |
| 1824 | Cùng panel: ô Cao, Lệch tim; ▸ Nâng cao | Số hiện đủ nét (không bị cắt mép), căn phải sát "mm"; gõ số + Enter vẫn áp như cũ; "Bỏ ở tường này" đủ chữ |
| 1825 | Vẽ tường (lệnh), panel cạnh con trỏ; mở panel cột / dầm / phòng có ô số | Ô phím F cạnh "Đường vẽ" vừa cột nhãn; số trong ô của các panel khác cũng không bị cắt mép dưới |
| 1826 | Cài bản này, mở AutoCAD lần đầu; mở Explorer `Documents\TP Arch` | Có thư mục TP Arch với Thư viện / Tiêu chuẩn / Mẫu / Thiết lập + `tparch.json`; Thư viện\Cửa có mẫu cửa cũ, Mẫu\Lưới trục / Cao độ / Dự án có đủ thẻ cũ; phím tắt, lựa chọn lần trước như cũ; `%AppData%\TPArch` cũ còn nguyên |
| 1827 | Bấm bánh răng ở đáy thanh icon | Tên tab "Thiết lập"; khối Thư mục TP Arch (đường dẫn, 📁, ↗, dòng mờ "Cửa N mẫu · …") trên, khối Phiên bản / Có gì mới / Module dưới |
| 1828 | 📁 chọn một thư mục TRỐNG (vd. `G:\My Drive\TP Arch`) | Hỏi "Thư mục trống — chép dữ liệu hiện tại sang?" → Chép: thư mục mới có đủ dữ liệu, thông báo "Đang dùng thư mục …"; Hủy: không đổi gì |
| 1829 | 📁 chọn lại thư mục cũ (đã có dữ liệu) | Đổi ngay, không hỏi; thư viện cửa / thẻ lưới / template trên tab đổi theo thư mục |
| 1830 | ⚙ Tiêu chuẩn: đổi một màu layer | Đầu tab còn 2 icon: Áp chuẩn (con dấu) và Bộ chuẩn (ngoài cùng); Bộ chuẩn sáng màu nhấn; bản vẽ CHƯA đổi gì |
| 1831 | Bấm Áp chuẩn | Thẻ "Còn thay đổi chưa lưu…" với Hủy / Áp bản cũ / Lưu và áp. Hủy → thẻ đóng, không đổi gì. Áp bản cũ → bản vẽ theo bộ đã lưu, tab vẫn giữ màu mới, Bộ chuẩn vẫn sáng |
| 1832 | Bấm Áp chuẩn lần nữa → Lưu và áp | Thông báo "Đã lưu và áp bộ chuẩn "Tiêu chuẩn chung""; có file `TP Arch\Tiêu chuẩn\Tiêu chuẩn chung.json`; layer trong bản vẽ đổi màu; Bộ chuẩn hết sáng; Ctrl+Z một lần lùi màu trên bản vẽ |
| 1833 | Mở bản vẽ khác (cũ), vẽ một tường, đổi tab palette | Bản vẽ KHÔNG tự đổi theo bộ (không thông báo, layer giữ màu cũ). Bấm Áp chuẩn → layer đổi màu + tường / cửa vẽ lại; bấm Áp chuẩn lần hai → chỉ thông báo, không vẽ lại |
| 1834 | Bấm Bộ chuẩn: gõ "Công ty A" vào ô dưới danh sách, Enter; rồi bấm "Tiêu chuẩn chung" | Thẻ có Lưu (mờ khi không có thay đổi) · Gốc · danh sách · Lưu mới. Bộ "Công ty A" có vạch cam; ✎ đổi tên (Enter đổi, Esc thôi), 🗑 bộ đang dùng mờ. Bấm "Tiêu chuẩn chung" → tab nạp bộ đó, bản vẽ KHÔNG đổi, thông báo "… bấm Áp chuẩn để đổi bản vẽ" |
| 1835 | Bộ chuẩn › Gốc | Thông báo "Đã nạp tiêu chuẩn gốc — Bộ chuẩn › Lưu để ghi", Bộ chuẩn sáng, file chưa đổi; Bộ chuẩn › bấm lại bộ đang dùng → về bộ đã lưu |
| 1836 | Đóng AutoCAD, đổi tên thư mục TP Arch trong Explorer (giả ổ Drive chưa chạy), mở lại | Thông báo "Không mở được thư mục TP Arch"; tab Thiết lập dòng đỏ có icon; tool vẫn vẽ được với tiêu chuẩn gốc; trả tên thư mục, mở lại → bình thường |
| 1837 | Thư viện cửa (TPA_DOORLIB) | Không còn nút đổi thư mục; đường dẫn mờ là `…\TP Arch\Thư viện\Cửa`, nút mở thư mục vẫn có |
| 1838 | Tab Dự án: nạp một template có tick nhóm ⚙ Tiêu chuẩn | Bộ tiêu chuẩn đang dùng đổi theo template (⚙ Tiêu chuẩn hiện số mới); "Trước lần nạp" khôi phục được bộ cũ |
| 1839 | ⚙ Tiêu chuẩn › nhóm Layer (bộ chuẩn đang dùng) | Mỗi tên layer chỉ MỘT ô, ghi đủ tên (`A_Dim`, `A_illustrator` chữ i thường); 2 ô cuối "Dim  A_Dim" · "Hatch  A_Hatch"; ô layer hiện hành nền cam nhạt viền cam |
| 1840 | Dưới nhóm Layer có nhóm LAYER HỆ THỐNG (6): bấm tên nhóm thu gọn / mở, đóng mở AutoCAD | Nhóm có A_Wall_Center, A_Len, A_Phao, A_Tran_GiatCap, A_Tran_KheRem, A_Tran_LED; mở lại AutoCAD giữ đúng trạng thái thu gọn / mở lần trước |
| 1841 | Không chọn gì, bấm ô `A_Text` | Dòng lệnh / thông báo "Layer hiện hành: A_Text"; ô layer của AutoCAD đổi sang A_Text; ô A_Text trên tab sáng cam; vẽ LINE → nằm trên A_Text; bấm lại ô A_Text → chỉ báo, không thêm bước U |
| 1842 | Đổi layer hiện hành bằng ô layer của AutoCAD (ribbon / LAYER) | Ô sáng cam trên tab chuyển theo ngay; chuyển sang bản vẽ khác → ô sáng theo layer hiện hành của bản vẽ đó |
| 1843 | Chọn vài nét trước, rồi bấm ô `A_Wall` | Các nét vào A_Wall như trước (không đổi layer hiện hành); U một lần lùi |
| 1844 | Bản vẽ chưa có A_Len: không chọn gì, bấm ô A_Len (nhóm hệ thống) | Tạo A_Len theo bộ chuẩn và thành layer hiện hành; chuột phải ô hệ thống chỉ có Đổi tên… và Màu… |
| 1845 | Chuột phải ô `A_Text` › Làm layer dim; gõ DIMLINEAR vẽ một dim khi layer hiện hành là A_Wall | Ô A_Text có chữ cam **D** bên phải (ô A_Dim mất chữ D), menu có ✓ ở mục đang dùng; dim mới nằm trên A_Text; icon Bộ chuẩn sáng (chưa lưu) |
| 1846 | Chuột phải ô có chữ **H** › bấm lại "Làm layer hatch" (đang ✓); vẽ HATCH | Chữ H mất (không ô nào có H); hatch mới theo layer hiện hành như AutoCAD gốc |
| 1847 | Bộ chuẩn › Lưu sau F 1845–1846; mở bản vẽ MỚI → Áp chuẩn | Bản vẽ mới có đủ layer thường, KHÔNG có A_Len / A_Phao / A_Tran_* / A_Wall_Center; DIMLAYER = A_Text, HPLAYER theo hiện hành (gõ DIMLAYER / HPLAYER kiểm) |
| 1848 | Bản vẽ ĐÃ có A_Len và A_Illustrator (chữ I hoa): đổi màu A_Len trên tab, Lưu, Áp chuẩn | A_Len đổi màu theo bộ chuẩn; layer A_Illustrator đổi tên thành A_illustrator (nét trên đó giữ nguyên); đổi tên ô `A_Seen` thành `A_Wall` → hai ô gộp một |
| 1849 | ⚙ Tiêu chuẩn › nhóm Vật liệu | Ô 2 cột, cao vừa: hình hatch lớn bên trái, tên + chữ mờ tên mẫu; rê chuột: tên, mẫu, layer, "Bấm: vẽ hatch…" |
| 1850 | Không chọn gì, bấm ô Tường gạch | Lệnh HATCH của AutoCAD chạy (tab Hatch Creation / hộp như thường) với mẫu ANSI31, tỉ lệ đúng tỷ lệ bản vẽ; bấm trong vùng kín → hatch vào layer của HPLAYER (A_Hatch theo bộ chuẩn); Enter xong, Esc hủy như AutoCAD |
| 1851 | Chuột phải ô Tường gạch › Layer ▸ A_Wall; không chọn gì, bấm ô | Ô ghi "ANSI31 · A_Wall"; HATCH chạy, hatch mới vào A_Wall; xong lệnh gõ HPLAYER → trả về giá trị cũ (A_Hatch); thử lại rồi Esc giữa lệnh → HPLAYER cũng trả về |
| 1852 | Chọn vài hatch có sẵn (lẫn vài nét), bấm ô Kính / gương | Các hatch đổi sang AR-RROOF xoay 45°, nét khác giữ nguyên, thông báo "Đã đổi N hatch… bỏ qua M"; vật liệu có layer riêng (F 1851) → hatch vào layer đó; U một lần lùi |
| 1853 | Chuột phải một ô: Sửa vật liệu… / Mẫu hatch… / Nhân bản / Xóa | Sửa → khung sửa hiện dưới bảng (bấm trái ô KHÔNG mở khung này); Mẫu hatch → bảng chọn mẫu; Nhân bản → ô "Tên (2)" ngay sau, khung sửa mở; Xóa → ô mất; Bộ chuẩn sáng — Lưu, đóng mở AutoCAD còn layer riêng / bản sao |
| 1854 | Ô Tấm tường (chưa có mẫu): bấm trái | Không chạy HATCH, thông báo "Vật liệu chưa có mẫu hatch — chuột phải › Mẫu hatch…" |
| 1855 | ⚙ Tiêu chuẩn › nhóm Layer | Ô 4 cột một hàng, KHÔNG còn 2 ô Dim / Hatch cuối nhóm, KHÔNG còn khung sửa dưới nhóm; A_Dim có chữ cam D, A_Hatch chữ H; rê chuột: tên đủ + loại đối tượng + "(layer dim)" |
| 1856 | Chuột phải ô A_Wall › Đổi tên…, gõ A_Wall2, Enter; làm lại rồi Esc; làm lại rồi bấm ra ngoài | Enter: ô đổi tên A_Wall2, Bộ chuẩn sáng; Esc / bấm ra ngoài: giữ tên cũ; phím trả về bản vẽ (gõ lệnh được ngay) |
| 1857 | Chuột phải ô › Màu…; bấm ＋ thêm layer | Hộp màu AutoCAD, chọn màu → nét màu trên ô đổi; ＋ → ô A_New hiện ô gõ tên ngay |
| 1858 | Nhìn icon: Áp chuẩn (đầu tab), Hút (nhóm Layer, Vật liệu); ô vật liệu | Áp chuẩn = mũi tên xuống khay; Hút = ống hút thanh; Bộ chuẩn giữ icon đĩa lưu; ô vật liệu thấp hơn (thấy thêm ~1 hàng), chữ dòng 2 không bị cắt (thấy dấu _ trong GOST_GLASS) |
| 1859 | Palette dock bên phải: kéo mép palette rộng ra (vd. gấp rưỡi), đóng AutoCAD, mở lại, mở palette | Palette mở đúng bề rộng vừa kéo, không về cỡ hẹp mặc định |
| 1860 | Kéo palette ra nổi, chỉnh rộng × cao, đóng / mở lại AutoCAD; dock lại bên trái | Lúc nổi: đúng cỡ vừa chỉnh; dock: theo bề rộng dock lần trước (cỡ nổi và cỡ dock nhớ riêng); kéo cỡ không giật, dòng lệnh không in gì |
| 1861 | ⚙ Tiêu chuẩn › Vật liệu: palette cao như thường dùng | Ô vật liệu 2 cột, mỗi ô: hình hatch + tên + chữ nhỏ mẫu hatch; thấy hết các ô vật liệu không lăn chuột (khi nhóm Layer hệ thống thu gọn) |
| 1862 | (Bỏ — ô nhập đã chuyển lên ô, thử 1881–1884) Chuột phải ô vật liệu: bấm vào ô Mật độ, gõ 3, Enter; mở lại, bấm ô Tên, gõ chữ có dấu, bấm ra ngoài menu; mở lại, gõ Góc 45 rồi Esc | Gõ được (chữ không chạy xuống dòng lệnh); Enter: menu đóng, Bộ chuẩn sáng; bấm ra ngoài: tên mới trên ô; Esc: góc giữ số cũ; sau mỗi lần gõ lệnh AutoCAD được ngay |
| 1863 | Chuột phải ô vật liệu › Mẫu hatch…, › Layer ▸, Nhân bản, Xóa | Như trước; bên phải dòng Mẫu hatch có hình + tên mẫu, dòng Layer ghi "Theo hatch" / tên layer riêng |
| 1864 | Chuột phải ô layer A_Hidden › Kiểu nét ▸ DASHED; › Độ dày ▸ 0.35 mm; › Trong suốt gõ 30, Enter | Dấu ✓ đúng mục; ô layer vạch đứt; rê chuột ô thấy "DASHED · 0.35 mm · trong suốt 30%"; Bộ chuẩn sáng |
| 1865 | Tiếp 1864: Bộ chuẩn › Lưu, bấm Áp chuẩn; LAYER (bảng layer AutoCAD) | A_Hidden: Linetype DASHED, Lineweight 0.35, Transparency 30 |
| 1866 | Chuột phải A_Hidden › Kiểu nét ▸ Continuous, Độ dày ▸ Mặc định, Trong suốt 0 → Lưu, Áp chuẩn; layer khác chưa đụng (vd. A_Wall đã tự đặt nét đứt bằng LAYER) | A_Hidden về Continuous / Default / 0; A_Wall vẫn nét đứt bạn tự đặt |
| 1867 | Bản vẽ có cửa đi ~900, cửa trượt ~4 m, cửa xếp ~4,8 m (như ảnh 17/12): [Bảng cửa] quét cả 3, Enter đặt 1/50 A4 | 2 khung A4: khung 1 = cửa đi + cửa trượt, khung 2 = cửa xếp; cột giãn kín bề ngang bảng; hình + dim cao nằm gọn trong cột, không đè đường kẻ; dòng lệnh báo "2 khung" |
| 1868 | [Bảng cửa] với 3 cửa thường (rộng ≤ ~2 m) | Vẫn 3 cột bằng nhau một khung; nét sàn thấp hơn bản cũ: mặt bằng nằm giữa vùng dưới nét sàn (không sát hàng SỐ LƯỢNG), mặt đứng có chỗ trống phía trên |
| 1869 | Trên bảng 1868: đổi cao một cửa thành 3400 (panel cửa) | Bảng tự vẽ lại, nét sàn hạ xuống: cửa 3,4 m vẫn dưới hàng KÍ HIỆU; cánh mở mặt bằng không chạm dim rộng mặt đứng |
| 1870 | MOVE riêng chữ CẤU TẠO của một cột (và một hình mặt đứng) sang chỗ khác; rồi đổi cấu tạo mã đó ở panel cửa ▸ Cấu tạo | Chữ mới hiện ĐÚNG chỗ vừa dời (không về chỗ cũ, không kẹt chữ cũ); Ctrl+Z một lần trả chữ cũ |
| 1871 | Tiếp 1870: MOVE cả khung chứa cột đó, đổi cấu tạo lần nữa | Chữ mới đi theo khung, giữ độ lệch đã dời so với khung |
| 1872 | Gõ đè nội dung chữ cấu tạo trong bảng (MTEDIT / bấm đúp) rồi đổi cấu tạo ở panel | Chữ gõ tay giữ nguyên (tool không ghi đè sửa tay) |
| 1873 | Bảng cửa vẽ từ bản trước, có chữ đã MOVE tay: bấm ⟳ | Bảng xếp lại theo cách mới (có thể thêm khung, nét sàn dời); chữ / hình đã dời tay giữ chỗ dời; đổi cấu tạo sau đó → chữ mới ở chỗ dời |
| 1874 | ⚙ Tiêu chuẩn › nhóm Layer; đổi layer hiện hành (LAYER hoặc bấm ô khi chưa chọn gì) sang A_Border, rồi A_Text | Ô 4 cột, tên trên, nét mẫu dài dưới; ô hiện hành nền cam MỜ (không chói) + viền cam, tên đậm, nét nằm trên dải tối (A_Border cam, A_Text vàng vẫn thấy); rê chuột ô khác chỉ viền cam |
| 1875 | Đầu mọi tab (Dự án, Vẽ, Tiêu chuẩn, Xuất bản, Đối tác) | KHÔNG còn khoảng trống dưới tên tab; Xuất bản / Đối tác: rê chuột lên tên tab thấy mô tả; tab Tiêu chuẩn ô lọc sát dưới tên |
| 1876 | Đang vẽ / chọn đối tượng có mini panel (vd. chọn một tường), nhìn đầu palette; bỏ chọn | Chip "● …" hiện NGAY SAU tên tab cùng hàng; chọn / bỏ chọn nội dung tab KHÔNG nhảy lên xuống |
| 1877 | Chuột phải ô vật liệu Tường gạch | Dòng **Màu…** sau Layer ▸: ô vuông màu layer hatch (vd. xám A_Hatch) + chữ "ByLayer" |
| 1878 | Tiếp 1877: bấm Màu… › chọn đỏ (Index 1) › OK; mở lại menu; bấm Màu… › nút ByLayer › OK | Ô Tường gạch có chấm đỏ bên phải, menu "Màu 1" ô đỏ; Bộ chuẩn sáng (Lưu để giữ); về ByLayer → chấm mất. Chọn True Color → nhắc chỉ dùng màu Index, không đổi |
| 1879 | Tường gạch màu 1: chưa chọn gì, bấm ô → vẽ hatch xong; gõ HPCOLOR; Esc giữa HATCH lần nữa rồi gõ HPCOLOR | Hatch mới màu đỏ (Properties: Color = Red); HPCOLOR trả về như trước khi bấm (thường "."); hủy giữa chừng cũng trả |
| 1880 | Chọn 2 hatch (một màu xanh tự đặt), bấm ô Tường gạch màu 1; đổi vật liệu về ByLayer, chọn lại, bấm ô; Ctrl+Z | Hatch đổi mẫu + màu đỏ; lần sau về ByLayer; Ctrl+Z một lần lùi cả lần đổi |
| 1881 | (Bỏ — ô gõ đã vào trong menu, thử 1885–1891) Chuột phải ô vật liệu Tường gạch | Menu: Tên… / Mã… / Mẫu hatch… / Mật độ… / Góc… (giá trị chữ mờ bên phải, vd. "2 mm", "0°") / Layer ▸ / Màu… / Nhân bản / Xóa — KHÔNG còn ô nhập trong menu |
| 1882 | (Bỏ — ô gõ đã vào trong menu, thử 1885–1891) Tiếp 1881: bấm Mật độ…, gõ 2,5 rồi Enter; mở lại bấm Góc…, gõ 45, bấm ra chỗ khác trong palette; mở lại Tên…, gõ "Gạch đặc", Esc | Ô gõ hiện trên ô Tường gạch (nhãn "Mật độ", số chọn sẵn, "mm"), gõ số nhận ngay (KHÔNG chạy ra dòng lệnh); menu sau thấy "2.5 mm", "45°"; Esc giữ tên cũ; Bộ chuẩn sáng |
| 1883 | (Bỏ — ô gõ đã vào trong menu, thử 1885–1891) Mật độ… gõ "abc" hoặc 0, Enter | Thông báo "Số không hợp lệ — giữ số cũ", mật độ giữ nguyên |
| 1884 | (Bỏ — ô gõ đã vào trong menu, thử 1885–1891) Chuột phải ô layer A_Hidden › Trong suốt…, gõ 30, Enter; rồi gõ lệnh LINE | Ô số + "%" hiện trên ô layer, gõ được; menu sau "30 %"; Enter xong phím trở về bản vẽ (LINE chạy bình thường) |
| 1885 | ⚙ Tiêu chuẩn › nhóm Layer (và Layer hệ thống mở ra) | Ô xếp A–Z theo tên (A_Border, A_Dim, A_Door…, A_Wood); số theo giá trị (A_Layer2 trước A_Layer10) |
| 1886 | Chuột phải ô vật liệu Tường gạch | Menu: Tên [ô] · Mã [ô] · Mật độ [2 mm] · Góc [0 °] · Mẫu hatch… · Layer › · Màu… · Nhân bản · Xóa; mũi tên › đủ hình, không bị cắt |
| 1887 | Tiếp 1886: bấm ô Mật độ, gõ 2,5 rồi Enter; chuột phải lại, bấm ô Góc gõ 45, bấm ô Tên gõ "Gạch đặc", bấm ra ngoài menu (vào bản vẽ) | Gõ số NHẬN NGAY trong menu (không chạy ra dòng lệnh); Enter đóng menu, phím về bản vẽ; mở lại thấy 2.5 / 45 / Gạch đặc; Bộ chuẩn sáng |
| 1888 | Ô Mật độ gõ "abc" hoặc 0, Enter; ô Tên gõ chữ rồi Esc | Thông báo "Số không hợp lệ — giữ số cũ", mật độ giữ nguyên; Esc đóng menu, tên giữ cũ |
| 1889 | Chuột phải ô vật liệu › bấm dòng Layer; chọn A_Wood | Danh sách layer mở bên phải (cuộn được), dòng đang dùng có ✓; chọn xong cả menu đóng, ô vật liệu ghi "· A_Wood" |
| 1890 | Chuột phải ô layer A_Hidden Line: ô Trong suốt gõ 30 Enter; mở lại, ô Tên gõ A_An Enter; mở lại › Kiểu nét › DASHED | Menu sau thấy 30 %; ô đổi tên thành A_An và tự về đầu nhóm (A–Z); kiểu nét đổi, menu đóng |
| 1891 | Mở menu chuột phải rồi: bấm vào bản vẽ / gõ LINE ngay sau Enter / bấm palette nổi (palette không gắn mép) / màn hình thứ hai (nếu có) | Menu đóng khi bấm ra ngoài; LINE chạy bình thường; menu hiện cạnh con trỏ, không ra ngoài màn hình, nằm trên palette nổi |
| 1896 | Tab Vẽ › nhóm Tường | Chỉ còn nút **Vẽ tường** (không còn Từ nét / Theo lưới) |
| 1897 | Bấm Vẽ tường: dòng lệnh "Điểm đầu tường (…) [N Từ nét/L Theo lưới]"; gõ N Enter (hoặc bấm chữ "N Từ nét" ở dòng lệnh / menu chuột phải) | Chuyển sang hỏi "Chọn line / polyline / cung / đường tròn để chuyển thành tường" — chọn nét → thành tường như nút Từ nét cũ; Ctrl+Z một lần lùi hết |
| 1898 | Bấm Vẽ tường, gõ L Enter | Chuyển sang tường theo lưới (chọn nét tim / lưới trục → tường đặt giữa tim) như nút Theo lưới cũ |
| 1899 | Bấm Vẽ tường, bấm điểm đầu rồi vẽ bình thường; F đổi đường vẽ, Tab gõ số dim | Vẽ tường như cũ; ở lượt điểm tiếp theo L vẫn là Lùi |
| 1900 | ⚙ Tiêu chuẩn › Vật liệu, các ô Màu ByLayer (không chấm màu) | Hình hatch trên ô vẽ bằng màu của layer hatch (vd. A_Hatch màu 251 → nét xám); vật liệu có Layer riêng (vd. Thảm cỏ → A_Green) → nét màu layer đó |
| 1901 | Chuột phải ô Tường gạch › Màu… chọn đỏ (1); rồi Màu… chọn ByLayer | Ô hiện chấm đỏ, hình hatch nét đỏ ngay; về ByLayer → hết chấm, nét về màu layer |
| 1902 | Chuột phải ô layer hatch (chữ H) › Màu… đổi màu (vd. 3 xanh lá) | Mọi ô vật liệu ByLayer theo layer hatch đổi nét sang xanh lá ngay; ô có màu riêng giữ màu riêng; bấm ô vật liệu → hatch vẽ ra đúng màu đó (ByLayer) |
| 1903 | Chuột phải ô A_Hidden Line › Độ giãn nét 5 Enter; chọn vài nét LINE / PLINE đang nằm trên A_Hidden Line (Linetype scale 1), bấm ô A_Hidden Line | Properties các nét: Linetype scale 5; thông báo "… · giãn nét ×5"; Ctrl+Z một lần → về 1 |
| 1904 | Không chọn gì, bấm ô A_Hidden Line (×5); xem Properties lúc không chọn gì; vẽ LINE | Linetype scale (CELTSCALE) = 5; nét vừa vẽ độ giãn 5 |
| 1905 | Tiếp 1904: bấm ô A_Wall (×1), vẽ LINE; rồi chọn A_Hidden Line ở hộp layer của AutoCAD (không qua tab), vẽ LINE | Sang A_Wall: CELTSCALE về số cũ (1), nét mới độ giãn 1; về A_Hidden Line bằng hộp layer: CELTSCALE 5 lại (nếu không được — dòng lệnh / log báo — ghi lại để sửa) ; Ctrl+Z / U như không có TP-Arch |
| 1906 | A_Hidden Line đang hiện hành: chuột phải ô › Độ giãn nét gõ 2 Enter | CELTSCALE đổi ngay thành 2 (không cần bấm lại ô) |
| 1907 | Chọn một nét tự vẽ trên A_Wall có Linetype scale 3, bấm ô A_Grid (cả hai ô ×1) | Độ giãn giữ 3 (chỉ đổi layer) |
| 1908 | Mở tab Vẽ, Triển khai, Thống kê (giao diện kiểu D, 18/12) | Tên nhóm chữ nhỏ mờ IN HOA ở cột trái, nút icon trên / chữ dưới xếp ngang; icon xám trung tính, không nút nào cam sẵn; như demo `docs/reference/kieu-d/demo-tabs.html` |
| 1909 | Rê chuột lên một nút; bấm Vẽ tường (lệnh đang chạy) rồi Esc | Rê chuột: nền xám nhạt + icon cam; trong lúc Vẽ tường: nút nền cam nhạt + icon cam; Esc → về xám |
| 1910 | Hàng Sửa (cuối tab Vẽ): rê chuột từng icon; bấm một icon | Chỉ icon, không chữ; chú thích "Tên · gõ tắt" (vd. "Bo tường · F1"); lần đầu nhóm Sửa MỞ sẵn; bấm chạy đúng lệnh như trước |
| 1911 | Bấm ▾ thu nhóm Tường và Sửa; đóng / mở lại AutoCAD | Hai nhóm vẫn thu; bấm ▾ lần nữa mở lại, nhớ tiếp |
| 1912 | Tab Dự án, Trục & Cos, Xuất bản, Đối tác | Cùng kiểu: tên nhóm cột trái, nút icon + chữ; Trục & Cos có khối "Lưới đã lưu" / "Cao độ đã lưu" thu mở được; Đối tác có khối "Nhật ký áp thay đổi" + icon nạp lại ở đầu khối; rê chuột Trục đơn / Cos đơn thấy "Một trục tự do" / "Một cos tự do" |
| 1913 | ⚙ Tiêu chuẩn › Layer: bấm ô A_Wall (không chọn gì) | Ô layer 3 cột; A_Wall nền cam nhạt + vạch cam mảnh bên trái, tên đậm (đang vẽ); đổi layer ở hộp layer AutoCAD → ô cam theo layer đó |
| 1914 | Chọn vài nét, bấm ô A_Door and Window | Nét sang layer đó; thông báo nhỏ như cũ; ô A_Door and Window KHÔNG sáng xanh (đã bỏ 18/12) |
| 1915 | Chọn một hatch, bấm ô vật liệu Bê tông cốt thép | Hatch đổi; ô vật liệu KHÔNG sáng xanh (đã bỏ 18/12); ô vật liệu có tên mẫu hatch chữ mờ dưới tên (không hiện mã); vật liệu không hatch hiện "Không hatch", mẫu chưa cài chữ vàng "· chưa cài" |
| 1916 | (Bỏ 18/12 — không còn hiệu ứng sáng xanh khi gán) | — |
| 1917 | Đổi theme Sáng (và GitHub) ở tab Thiết lập; xem lại 1908–1915; mở mini panel Thiết lập bộ triển khai phòng và bảng Ô cửa | Màu nhóm / nút / ô layer đúng theme; tên khối trong mini panel và bảng giờ chữ mờ nhỏ IN HOA có ▾ bên trái (cùng kiểu tab) — báo lại nếu thấy khó đọc |
| 1918 | ⚙ Tiêu chuẩn › Layer: rê chuột lên số lượng (vd. "20 ▦" cạnh 1/50), bấm | Chú thích "Số ô một hàng"; bảng nhỏ hiện cạnh con trỏ: 2 · 3 · 4 · 5, ô 3 tô cam (mặc định) |
| 1919 | Trong bảng nhỏ bấm 4; mở lại bảng bấm 2; mở lại rồi bấm ra ngoài; mở lại rồi Esc | Bấm 4 → layer xếp 4 ô một hàng ngay, bảng tự đóng; 2 → 2 ô; bấm ra ngoài / Esc → bảng đóng, không đổi. Layer hệ thống (mở khối) xếp cùng số |
| 1920 | Vật liệu: bấm số lượng, lần lượt chọn 3, 4, 5, 2 | 3 = hình nhỏ + tên + mẫu hatch chữ nhỏ; 4 = hình hatch rộng trên, tên dưới; 5 = chỉ hình hatch (rê chuột thấy tên · mẫu · layer); 2 = như cũ. Bấm ô / chuột phải ô vẫn chạy như cũ ở mọi kiểu |
| 1921 | Chọn layer 4 ô, vật liệu 5 ô; đóng / mở lại AutoCAD | Vẫn layer 4 ô, vật liệu 5 ô |
| 1922 | Tab Vẽ › nhóm Tường: nút **Hốc tường** cạnh Vẽ tường; bấm lần ĐẦU | Mini panel "Đặt hốc" hiện (Rộng 600 · Sâu 100 · Bậu 900 · Cao 600 · Đỉnh 1500); dòng lệnh `Đặt hốc [K Kích thước/F Lật mặt/V Vẽ khung/N Từ nét]` |
| 1923 | Rê chuột dọc một tường TP-Arch (và dọc nét LINE / PLINE thường) | Khung hốc cam dính vào mặt tường phía con trỏ, khoét vào trong tường, trượt dọc mặt; gần giữa mặt hiện "EQ"; gõ F → khoét sang phía kia |
| 1924 | Trên panel gõ Rộng 800 + Enter, Sâu 150 + Enter | Khung tạm đổi ngay (không cần rê); bấm đặt → hốc 800 × 150: mép tường hở ở miệng, 2 má + đáy nét tường, polyline kín nét thấy (layer nét thấy) phủ lòng hốc |
| 1925 | Bấm nút Hốc tường lần 2 | KHÔNG hiện panel, vẽ luôn bằng 800 / 150; gõ K → panel hiện lại |
| 1926 | Sâu 250 trên tường dày 200 (tường TP-Arch hoặc 2 nét song song cách 200) | Hốc xuyên: cả hai mặt tường hở trong khoảng hốc, polyline kín phủ hết bề dày |
| 1927 | Gõ V: bấm 2 điểm trên mặt tường cách 450, rồi bấm vào trong tường cách 120 | Hốc 450 × 120 đặt đúng chỗ |
| 1928 | Vẽ hình vòm / gãy khúc bằng PLINE hoặc LINE + ARC, hai đầu chạm mặt tường; trong lệnh gõ N, quét chọn các nét, Enter | Nét gốc thành MỘT polyline hốc đúng hình (nét gốc biến mất); panel: Rộng / Sâu mờ (theo hình) |
| 1929 | Bấm chọn một hốc đã vẽ (không có lệnh) | Mini panel hốc: Rộng · Sâu · Bậu · Cao · Đỉnh, ▸ Nâng cao (Lanh tô Trên / Dưới, Mã), nút Lật + Xóa. Sửa Đỉnh 1800 → Cao = 900, bậu giữ; sửa Rộng → hốc đổi ngay; Ctrl+Z một lần lùi một lần sửa |
| 1930 | Panel: bấm Lật; rồi MOVE / ROTATE / MIRROR hốc bằng lệnh AutoCAD, bấm chọn lại | Lật → hốc sang mặt kia tường; MOVE / ROTATE / MIRROR → hốc giữ chỗ mới, panel vẫn đúng số |
| 1931 | Triển khai phòng có hốc ở một tường (tường TP-Arch) → ⟳ | Mặt bằng phòng: tường khoét + polyline kín nét thấy; mặt cắt nhìn về tường có hốc: khung hốc nét thấy; mặt cắt cắt QUA hốc: tường lõm đúng sâu từ bậu tới đỉnh, **mặt bên hốc = polyline kín nét thấy**, lanh tô trên đỉnh hốc (tắt Lanh tô Trên trên panel → ⟳ → hết lanh tô) |
| 1932 | Như 1931 nhưng phòng trên nền đối tác (tường nét CAD — ảnh WC) | Mặt bằng phòng: nét tường đối tác hở đúng miệng hốc, hốc có nét cắt + nét thấy; mặt cắt có hốc như 1931 |
| 1933 | Lưu file, mở bằng AutoCAD thường (không TP-Arch) | Hốc là polyline kín thường (layer nét thấy), không block; nét tường đã cắt / hatch đã khoét là đối tượng thường |
| 1934 | Bản vẽ thử của bản trước (hốc là block `<mã>_HOC_…`) | Block hốc cũ KHÔNG còn được nhận — xóa và đặt lại bằng nút Hốc tường |
| 1935 | Đặt hốc trên tường TP-Arch, phóng to sát miệng hốc | Mép tường hở đúng miệng, hai má + đáy là nét tường, hatch tường trừ đúng lòng hốc; KHÔNG còn mảng che lòi ra ngoài mặt tường; polyline nét thấy trùng khít lòng hốc |
| 1936 | Tường nét CAD (2 LINE / PLINE song song + hatch tường, kể cả hatch liên kết): đặt hốc | Nét mặt tường bị cắt đúng miệng hốc; hai má + đáy là polyline cùng layer / màu / nét với nét mặt tường; hatch tường khoét đúng hình hốc; polyline hốc layer nét thấy |
| 1937 | Tiếp 1936: MOVE hốc dọc tường 500; rồi ROTATE / MIRROR / kéo grip một đỉnh đáy | Chỗ cũ: nét mặt tường nối liền lại (một nét như trước), hatch lấp lại; chỗ mới: cắt + khoét lại; grip đáy → hốc đổi sâu / thành hình tự do; Ctrl+Z một lần trả lại cả thao tác |
| 1938 | Tiếp 1936: ERASE polyline hốc; U; rồi COPY hốc sang chỗ khác trên tường | ERASE → nét tường + hatch về như cũ, nét cắt quanh hốc mất; U → hốc + chỗ cắt về lại; COPY → bản chép thành hốc riêng ở chỗ mới, hốc gốc giữ nguyên |
| 1939 | Như 1935 trên tường TP-Arch: MOVE / ERASE / COPY hốc | Tường tự lấp chỗ cũ, khoét chỗ mới; xóa hốc → tường liền lại |
| 1940 | Hốc sâu 250 trên tường nét CAD dày 200 | Hốc xuyên: CẢ HAI nét mặt tường bị cắt, hai má là nét tường, hatch khoét hết bề dày; dời hốc → cả hai mặt nối lại |
| 1941 | Mặt tường là nét trong xref / block (chưa chép ra): rê hốc lên đó, đặt | Hốc bám mặt nét xref; vùng che VỪA KHÍT hốc che nét xref ở miệng (không lòi ra); polyline hốc nằm trên vùng che |
| 1942 | Đang rê hốc dọc tường: nhìn dim tạm; nhấn Tab, gõ 300 Enter; lần sau Tab, Tab (sang dim kia), gõ 450 Enter | Hai dim vàng tới hai đầu mặt tường, số nhảy theo bước kéo của tường; Tab mở ô số đè lên dim phía gần con trỏ (dim cam) → hốc đặt cách đầu tường đúng 300; Tab lần hai sang dim bên kia → hốc cách đầu kia 450 |
| 1943 | Gõ HT ở dòng lệnh; nhấn F lúc đang rê | HT chạy lệnh đặt hốc; F lật phía khoét ngay (không phải Enter) |
| 1944 | Bộ triển khai phòng có tường chứa hốc: dời / sửa / xóa hốc (không bấm ⟳) | Hình triển khai tự vẽ lại theo hốc mới |
| 1945 | Mặt cắt công trình (và mặt đứng) có đường cắt đi qua hốc / nhìn về tường có hốc | Mặt cắt: tường lõm từ bậu tới đỉnh, mặt bên hốc nét thấy, không có nét giữa hai khối cắt; mặt đứng: khung hốc chỉ thấy ở phía có hốc |
| 1946 | File tổng KIMTON (xref mặt bằng tầng 3 có hốc đặt TRONG file xref): ⟳ bộ triển khai phòng WC có hốc | Mặt cắt qua hốc: tường lõm + mặt bên hốc nét thấy + lanh tô; mặt đứng nhìn về tường có hốc: khung hốc. Trước đây hốc trong xref không hiện |
| 1947 | Mở file xref, dời / thêm một hốc, lưu; về file tổng tải lại xref (XREF › Reload) | Bộ triển khai báo cần vẽ lại; ⟳ → hốc ở chỗ mới. Mặt cắt / mặt đứng công trình trên file tổng cũng có hốc của xref |
| 1948 | Palette TP-Arch dock phải, kéo hẹp (~350). Mở một block bằng BEDIT (hoặc chọn xref → REFEDIT) | Palette giữ bề rộng đã kéo, không bị nới theo bảng Block Authoring; nếu AutoCAD xếp chung cột thì sau ~0,3 s palette tự về đúng bề rộng |
| 1949 | Tiếp 1948: BCLOSE (REFCLOSE) thoát vùng làm việc block / xref | Palette về đúng bề rộng + chỗ trước khi vào BEDIT (không còn to ra). Đóng / mở AutoCAD → vẫn bề rộng đã kéo |
| 1950 | Ngay sau khi vào / ra BEDIT, kéo mép palette sang cỡ khác rồi thả | Cỡ mới được nhớ (đóng / mở AutoCAD vẫn cỡ đó); tool không kéo palette về cỡ cũ |
| 1951 | Palette thả nổi: đổi workspace (WSCURRENT) / vào ra BEDIT | Palette nổi giữ rộng × cao đã kéo |
| 1952 | ⚙ Tiêu chuẩn › Tỷ lệ & chữ: nhìn dòng **Số lẻ** dưới Chữ dim | Ô chọn 0 … 0.0000, chữ mờ "Không theo tool", nút gạt tắt (lần đầu); bật nút gạt → ô sáng, chữ "VD 1250" |
| 1953 | Bật nút gạt, chọn 0.00, bấm Lưu; gõ UNITS | Precision = 0.00; số dim / Properties hiện 2 số lẻ; Ctrl+Z một lần trả lại cả lần Lưu |
| 1954 | Tiếp 1953: mở một file cũ (Precision 0.0000) và tạo bản vẽ mới (QNEW) | Cả hai tự thành 0.00 (UNITS); không báo lỗi, không in chữ ra dòng lệnh |
| 1955 | Trong file vừa mở, đổi UNITS › Precision về 0; chuyển sang file khác rồi quay lại | Giữ 0 (tool không đặt lại tới lần mở file sau) |
| 1956 | Tắt nút gạt, Lưu; đóng / mở AutoCAD; mở file Precision 0.0000 | File giữ 0.0000; tab: nút gạt tắt, ô vẫn nhớ 0.00; bật lại → ô 0.00 sẵn |
| 1957 | ⚙ Tiêu chuẩn: bấm icon hút cạnh LAYER, bấm liên tiếp vài nét có layer CHƯA có ô (vd. layer của file đối tác), Enter | Mỗi lần bấm thêm một ô layer đúng tên + màu + kiểu nét của layer đó, thông báo "Đã thêm layer … — bấm Lưu để giữ"; icon Lưu chuyển cam |
| 1958 | Tiếp 1957: bấm nét có layer ĐÃ có ô (vd. A_Wall) | Thông báo "Layer A_Wall đã có", không thêm ô trùng |
| 1959 | Bấm icon hút cạnh VẬT LIỆU, bấm hatch có mẫu chưa có vật liệu (vd. AR-PARQ1, GRAVEL), Enter | Thêm ô vật liệu tên = tên mẫu, hình hatch đúng mẫu + góc; mật độ hợp lý theo tỷ lệ đang chọn; hatch mẫu đã có → "đã có vật liệu" |
| 1960 | Hút hatch dùng mẫu riêng của file đối tác (máy chưa có file .pat, vd. YQ13_600_300) | Ô vật liệu hiện đúng hình mẫu (không "chưa cài"), icon Lưu sáng, thông báo "… bấm Lưu"; CHƯA có file trong thư mục TP Arch cho tới khi Lưu (đổi 19/12 lượt 2 — xem 1963) |
| 1961 | Hút vài ô rồi KHÔNG bấm Lưu, đóng / mở lại AutoCAD | Ô vừa hút không còn (chưa Lưu); làm lại rồi bấm Lưu → đóng mở vẫn còn |
| 1962 | ⚙ Tiêu chuẩn (icon Lưu mờ): bấm ＋ vật liệu rồi xóa ô vừa tạo; đổi tỷ lệ rồi chọn lại tỷ lệ cũ; hút một layer rồi xóa ô đó | Sau mỗi lần trả về như cũ, icon Lưu mờ lại (không còn sáng); đổi thật một ô → icon sáng |
| 1963 | Tiếp 1960: bấm Lưu | Thông báo "Đã lưu bộ chuẩn … · chép 1 mẫu hatch vào thư viện TP Arch"; TP Arch › Thư viện › Hatch có YQ13_600_300.pat; bấm ô vẽ hatch được |
| 1964 | Ô vật liệu đang "chưa cài" (đã lưu từ trước): mở bản vẽ có hatch mẫu đó, hút lại hatch | Thông báo "Mẫu … sẽ chép vào thư viện TP Arch — bấm Lưu", icon Lưu sáng; Lưu → hết "chưa cài" |
| 1965 | Máy khác (hoặc đổi thư mục TP Arch sang bản chép) mở AutoCAD, bấm ô vật liệu YQ13_600_300 | Vẽ hatch đúng mẫu, không báo thiếu mẫu |
| 1966 | Tường TP-Arch có trát (vd. dày 100 + vữa 15 hai mặt): đặt hốc (HT) rê dọc mặt tường | Hình tạm dính đúng nét mặt vữa (không lùi vào trong); đặt xong polyline hốc trùng nét mặt vữa, hai bên mép hốc nét tường liền |
| 1967 | Hốc xuyên trên tường đó: gõ Sâu = 130 (bề dày tính cả vữa) | Panel ghi "hốc xuyên · tường 130"; mất nét cả hai mặt (lõi + vữa) trong khoảng hốc; Sâu 100 → hốc không xuyên, còn 30 phía sau |
| 1968 | Bản vẽ có hốc vẽ bằng bản cũ (lệch vào trong như ảnh 19/12): bấm ⟳ (hoặc đổi một ô trên panel hốc) | Polyline hốc tự dời ra đúng mặt vữa, đáy hốc giữ chỗ cũ; hốc xuyên cũ vẫn xuyên; Ctrl+Z một lần trả lại |
| 1969 | Tiếp 1966: mặt cắt triển khai phòng / mặt cắt công trình qua hốc | Tường cắt lõm từ mặt vữa, đúng sâu; không còn dải vữa thừa ở miệng hốc |
| 1970 | ⚙ Tiêu chuẩn: nhìn khối **Kiểu dim** dưới Tỷ lệ & chữ | Có Mẫu (M-Dim (tool)) + icon hút, Tên kiểu M-Dim → "M-Dim_1.100 …", Chữ dim, Mũi tên (4 hình), Gióng cố định "Luôn bật", Khoảng lớp, Số lẻ + Trên / Giữa đường, Màu Nét / Chữ, Tạo cho 1:20 … 1:200, ▸ Nâng cao; Tỷ lệ & chữ không còn dòng Chữ dim |
| 1971 | File có sẵn kiểu M-Dim_1.50 / 1.100 khác thông số (vd. chữ đỏ): bấm Áp chuẩn; mở DIMSTYLE | Có M-Dim_1.20 · 1.25 · 1.50 · 1.100 · 1.200, kiểu cũ trùng tên bị ghi đè (dim đang dùng đổi theo ngay), "Fixed length extension lines" được tích, kiểu theo tỷ lệ bản vẽ là Current; kiểu khác (NCD…) giữ nguyên; Ctrl+Z một lần lùi lại |
| 1972 | Bấm icon hút cạnh Mẫu, bấm một dim của file đối tác (vd. kiểu KT-DIM) | Ô Mẫu thêm "KT-DIM (mới)", các ô lấy đúng chữ, mũi tên, màu, khoảng lớp của dim đó (số mm khi in); icon Lưu sáng; bấm Lưu → thư mục TP Arch › Thư viện › Dim có KT-DIM.json, mở lại AutoCAD ô Mẫu vẫn có |
| 1973 | Đổi Mũi tên sang Chấm tròn + Màu chữ vàng | Nhãn Mũi tên, Màu chuyển cam; icon áp đầu khối sáng (rê chuột: "Áp dim chọn: kiểu mũi tên, màu chữ …") |
| 1974 | Tiếp 1973: bấm icon áp, quét 3 dim, Enter | Chỉ 3 dim đó đổi đầu chấm + chữ vàng (Properties: kiểu vẫn M-Dim_1.xx); dim khác không đổi; các ô trên tab về như chuẩn (nhãn hết cam); Ctrl+Z một lần lùi lại |
| 1975 | Đổi Khoảng lớp 7 → 10, bấm icon áp, quét hai hàng dim chồng nhau phía trên một tường | Hàng trong đứng yên, hàng ngoài dời ra cách hàng trong 10 mm khi in |
| 1976 | Dim tự động / triển khai phòng sau khi Lưu + Áp chuẩn với mẫu KT-DIM | Dim mới vẽ bằng kiểu M-Dim_1.<tỷ lệ> mang hình dáng KT-DIM |
| 1977 | Mở ⚙ Tiêu chuẩn › Kiểu dim ở palette hẹp (~300 px), mở ▸ Nâng cao | Nhãn đủ chữ ("Gióng cố định"); mỗi dòng cao một ô; 4 nút mũi tên nhỏ một hàng; dòng riêng "Vị trí chữ" không bị cắt; Màu = "Nét ▢ Chữ ▢" ô nhỏ; Tạo cho = chip nhỏ "1:20 ×" và ô "1: [ ] ＋" nằm cuối cùng hàng chip; Nâng cao có tên biến mờ (DIMGAP…) |
| 1978 | Trong Tạo cho: gõ 75 vào ô "1:" rồi bấm ＋; bấm × trên chip 1:75 | Chip 1:75 thêm vào đúng thứ tự, ô thêm vẫn ở cuối; × bỏ chip; số trên đầu khối ("N tỷ lệ") không đếm ô thêm |
| 1979 | Tab Vẽ, nhóm Trần: rê chuột nút **Chỉ trần** (cạnh Khe LED), bấm | Bảng nhỏ "Chỉ trần CT1" hiện: [Tự do\|Phòng] · [Vát\|Vuông] · 4 ô hình · ⌖ ▤ · Cao 80 Rộng 60 🔒 Cos +2.700 · ▸ Nâng cao; dòng lệnh `Điểm đầu (theo mặt tường) [N Từ nét/P Phòng/C Mặt cắt/F Lật]` |
| 1980 | Tiếp 1979: bấm 3 điểm dọc mặt trong hai bức tường vuông góc, rê chuột | Hình tạm cam NÉT ĐỨT có đủ gân + nền cam nhạt chạy theo con trỏ; gõ F → chỉ sang phía kia; U → bỏ điểm cuối |
| 1981 | Tiếp 1980: Enter | Polyline mép chỉ + các nét gân mảnh trên layer Phào (A_Phao); hai đầu vát 45°, góc trong có nét vát chéo; KHÔNG có nét trùng nét tường |
| 1982 | Trong lệnh: đổi ô hình sang CT2, gõ Cao 100 Enter (🔒 bật) | Hình tạm đổi ngay (không cần rê chuột); Rộng tự đổi theo tỷ lệ; lần bấm nút sau vẫn nhớ CT2 + cỡ mới |
| 1983 | Gõ P, bấm trong một phòng TP-Arch có cửa đi; Enter | Chỉ chạy kín quanh mặt trong tường, KHÔNG bị cắt ở chỗ cửa |
| 1984 | Gõ N, chọn một polyline hở vẽ dọc tường; F; Enter | Hiện chỉ tạm, F lật phía, Enter ra chỉ theo nét đó; chọn polyline kín → chỉ nằm phía trong |
| 1985 | Gõ C trên một mặt cắt, rê tới góc trần – tường, F, bấm 2 chỗ, Enter | Biên dạng tạm theo con trỏ, F lật trái / phải, mỗi lần bấm một polyline kín biên dạng; Enter về lời nhắc chính |
| 1986 | Không có lệnh: bấm polyline mép chỉ (hoặc một nét gân) | Bảng "Chỉ trần CT… · 80×60 · mặt bằng" hiện, có ⇄ 🗑; Esc đóng bảng và bỏ chọn |
| 1987 | Tiếp 1986: đổi [Vát\|Vuông], đổi ô hình, gõ Rộng 120, bấm ⇄ | Mỗi lần đổi: chỉ vẽ lại tại chỗ (đường tường giữ nguyên), U một lần lùi đúng một thay đổi |
| 1988 | Tiếp 1986: gạt Phòng, bấm trong phòng (trên mặt bằng) | Cos nhảy theo cos trần phòng (sàn + cao thông thủy; trong vùng trần giật cấp cộng phần nâng), tiêu đề thêm tên phòng; gõ Cos 2.85 Enter vẫn đổi tự do; gạt lại Tự do bỏ gắn phòng |
| 1989 | MOVE / ROTATE / grip một đỉnh polyline mép chỉ | Sau lệnh nét gân vẽ lại đúng hình mới; chỉ KHÔNG bị trả về chỗ cũ; Ctrl+Z một lần lùi cả thao tác |
| 1990 | COPY cả chỉ (mép + gân) sang chỗ khác; ERASE polyline mép của bản gốc | Bản chép có ĐÚNG một bộ gân (không chồng 2 lớp nét); xóa mép thì gân của nó mất theo |
| 1991 | (Bỏ — lượt 3 thay bằng F 2012–2015: không còn ⌖ / ▤ / chuột phải) Vẽ một polyline kín hình chỉ trên mặt cắt; bảng chỉ: bấm ⌖ cạnh ô hình, chọn polyline, Enter (góc trên trái) | Khung "Lưu biên dạng" mã CT5: gõ Tên, Vật liệu, Lưu → ô CT5 vào hàng ô; file CT5.json trong TP Arch › Thư viện › Chỉ trần; vẽ tiếp bằng CT5 |
| 1992 | (Bỏ — lượt 3 thay bằng F 2012–2015: không còn ⌖ / ▤ / chuột phải) Bấm ▤, chuột phải ô CT5: Đổi tên (mã CT9), Lật, Nhân bản, Thông tin (Mã NCC, Giá), Xóa | Mỗi việc có thông báo nhỏ; ô / file đổi đúng; chuột phải CT1 (của tool): Đổi tên / Lấy lại hình / Lật / Xóa mờ, Nhân bản được |
| 1993 | (Bỏ — lượt 3 thay bằng F 2012–2015: không còn ⌖ / ▤ / chuột phải) Chuột phải một ô → Chèn ra bản vẽ, bấm một điểm; sửa hình polyline; chuột phải ô đó → Lấy lại hình, chọn polyline | Polyline kín cỡ thật hiện tại điểm bấm; Lấy lại hình thay hình biên dạng (CT của tool: Lấy lại hình mờ) |
| 1994 | ▸ Nâng cao: [Gân\|Viền] đổi Viền; gõ Mã NCC, Giá 85000 | Chỉ mặt bằng chỉ còn mép + đầu chỉ (không gân); giá hiện "85.000"; chọn lại chỉ vẫn giữ Mã / Giá |
| 1995 | Phòng có phào (CorniceHeight) + một chỉ trần gạt **Phòng** quanh phòng đó; triển khai phòng (⟳) | Mặt cắt / mặt đứng: hết dải phào; có biên dạng chỉ (polyline kín) ở hai tường bị cắt, đúng phía (chạy vào trong phòng), đỉnh ở trần; nét ngang mảnh trên tường đối diện ở mỗi bậc chỉ + đáy chỉ, layer Phào |
| 1996 | Như 1995, mặt bằng triển khai: bật mắt "Nét trần" (mặt bằng trần: hiện sẵn) | Mép + gân chỉ hiện trên hình, layer Phào; tắt mắt → mất. Phòng KHÔNG có chỉ vẫn có phào như cũ |
| 1997 | Phòng có tường xiên / vùng giật cấp; chỉ quanh mép vùng giật cấp (cos cao hơn); triển khai | Tường xiên: biên dạng cắt rộng ra theo góc, nét thấy chạy hết đoạn tường xiên nhìn thấy; chỉ ở mép giật cấp vẽ ở cos của chính nó |
| 1998 | Panel triển khai: tắt mắt **Phào** của một hình | Chỉ trên hình đó ẩn (nét thấy + biên dạng), hình khác giữ |
| 1999 | Bấm một nét chỉ (gân / biên dạng) trên hình triển khai (không phải block mặt cắt) | Mini panel của chỉ đó trong mô hình; đổi Cao → chỉ mô hình đổi, ⟳ các hình đổi theo |
| 2000 | Chọn một chỉ → gạt Phòng → ⌖ Nét trần → bấm NÉT TRẦN (tấm trần) trên mặt cắt triển khai | Chỉ theo phòng của mặt cắt đó; cos = cos trần (bấm tấm trần vùng giật cấp → cos vùng đó); toast "Chỉ theo …" |
| 2001 | Lệnh Chỉ trần: rê điểm thứ hai, bấm **F** (không Enter); thử C Mặt cắt → F; đổi phím Lật ở ⌨ Phím tắt rồi thử lại | Chỉ tạm lật phía NGAY; mặt cắt lật trái / phải; phím mới có tác dụng, panel nhắc đúng phím. Gõ số dài đang dở (vd. "12") rồi F → F vào ô gõ, không lật. Vẽ tường / cửa / hốc: F, Tab, V, G, T vẫn như trước |
| 2002 | Tab Thống kê → **Bảng chỉ trần**, bấm góc | Table: mã, tên · vật liệu, Mã NCC, Cao×Rộng, phòng, dài (m, theo mặt tường), đơn giá, thành tiền, dòng TỔNG; chỉ chưa có giá → ô giá trống |
| 2003 | Có bảng chỉ trần: vẽ thêm chỉ; đổi Giá ở ▸ Nâng cao; MOVE một đỉnh chỉ bằng grip; ERASE một chỉ; U | Bảng tự cập nhật mỗi lần (dài / thành tiền / dòng); U trả cả chỉ lẫn bảng một lần |
| 2004 | Quét chọn 3 chỉ (khác biên dạng) | MỘT panel "Chỉ trần · 3 chỉ"; đổi Cao → cả 3 đổi, Ctrl+Z một lần lùi cả 3; Xóa (thùng rác) → xóa cả 3; ⌖ Nét trần → cả 3 theo phòng |
| 2005 | Mặt cắt (nét CAD thường): vẽ tường cắt hai bên + nét trần + nét đứng cạnh trụ (LINE từ dưới lên chạm trần) ở giữa. Chỉ trần → C → bấm góc trần trái, bấm 2 góc trụ, bấm góc trần phải, Enter | Rê chuột: nét đứt cam đi theo, điểm khóa đúng cao độ trần. Ra: 2 biên dạng cắt kín ở hai đầu, nét thấy ngang mỗi bậc dừng ở biên dạng, ở mỗi góc trụ một biên dạng THẤY đúng hình phào (góc 1 quay trái, góc 2 quay phải); nét đứng cạnh trụ dừng ở đáy chỉ |
| 2006 | Như 2005, khi đang bấm: F sau góc 1 (lật góc đó), C (đầu đang kéo: cắt → thấy → cụt), U (lùi), Esc | F đổi phía biên dạng góc vừa bấm; C đổi đầu cuối (thấy = viền ngoài, cụt = nét đứng); U bỏ điểm vừa bấm (lùi hết → bấm lại góc trần); Esc bỏ đoạn đang vẽ, Esc lần nữa về lời nhắc chính |
| 2007 | C Mặt cắt: bấm MỘT điểm rồi Enter | Một biên dạng cắt như trước (F trước khi bấm vẫn lật trái / phải) |
| 2008 | Chọn chỉ của 2005 → ERASE; U; rồi MOVE chỉ sang trái 300; đổi Cao trên panel | Xóa → nét cạnh trụ tự dài lại tới trần; U → chỉ + nét cắt trở lại; MOVE / đổi Cao → nét được trả rồi cắt lại theo chỗ / cao mới; mỗi việc Ctrl+Z một lần |
| 2009 | Chỉ của 2005: tự kéo grip đầu trên nét cạnh trụ (đã bị cắt) lên chỗ khác, rồi xóa chỉ | Nét đó GIỮ như bạn kéo, thông báo "Giữ 1 nét bạn đã tự sửa sau chỉ"; nét khác trở lại bình thường |
| 2010 | Chọn chỉ nhiều điểm: panel có ô Đầu × 2; đổi đầu trái sang Thấy, đầu phải sang Cụt; bấm ⇄ Lật; kéo grip một đầu nét đáy dài ra | Đầu đổi ngay; Lật → mọi góc gấp đổi phía; kéo grip → chỉ dài ra, biên dạng góc trụ đứng yên |
| 2011 | Mặt bằng: polyline tường có cung (PLINE A) → Chỉ trần → N chọn polyline đó; thêm chỉ theo mặt tường cong | Mép + gân là CUNG trơn đồng tâm (Properties: polyline có cung, ít đỉnh), không nét bán kính dọc cung; chỉ có nét vát ở góc thật |
| 2012 | Thư viện: vẽ polyline kín có cung (bán kính) → panel ▸ Thư viện → ＋ Từ bản vẽ → chọn → Enter | Tự lưu CT5 vào Của tôi, dùng ngay, thông báo "đặt tên ở ô Tên"; ô Tên gõ "Cove" Enter → lưu; biên dạng cắt / Chèn ra bản vẽ vẫn là cung tròn (không gãy); CT1 của tool là cung R42 |
| 2013 | Panel: mở ▸ Thư viện; gõ "thach cao"; chọn bộ Mẫu tool; bật chip ★ / PU / Gỗ; bấm một ô | Lọc ngay (không phân biệt dấu); bấm ô = dùng luôn, hàng 5 ô gần đây có ô đó viền cam; đóng / mở AutoCAD → khối Thư viện + bộ đang xem nhớ lại |
| 2014 | Biên dạng CT1 (mẫu tool): Tên / V.liệu mờ; bấm ☆ → ★; ⧉ Nhân bản; 🗑 với bản sao; 📁 | ★ hiện trên ô + chip ★ lọc ra; nhân bản → CT? "(bản sao)" trong Của tôi, dùng ngay, sửa Tên được; Xóa → mất khỏi thư viện (chỉ đã vẽ giữ nguyên); 📁 mở thư mục Chỉ trần |
| 2015 | Ô Bộ → ＋ Bộ mới… → gõ "Catalog A" Enter; nhân bản một mẫu rồi kéo file .json vào thư mục Catalog A | Thư mục con Catalog A tạo trong Chỉ trần; ô Bộ có "Catalog A"; mẫu trong đó hiện khi chọn bộ đó; panel không bị cắt chữ / số (rộng 304) |
| 2016 | Chỉ trần, bấm điểm chữ Z ở chỗ trống (không có nét tường), Enter | Có nét lưng chỉ ở mặt tường; nét vát hai đầu và nét vát góc chạm đúng nét lưng — không nét nào thò ra ngoài (ảnh 21/12) |
| 2017 | C Mặt cắt, bấm góc trần → một góc gấp → điểm cuối, Enter (chỗ trống, không nét trần) | Có nét đỉnh dán trần chạy suốt giữa hai đầu chỉ, nối với cạnh trên của biên dạng đầu cắt / thấy; nét đứng ở đầu cụt |
| 2018 | Vẽ chỉ C Mặt cắt, Esc; bấm lại nút Chỉ trần | Lời nhắc vào thẳng `Góc trần [F Lật/M Mặt bằng/N Từ nét/P Phòng]`, panel ghi "mặt cắt"; gõ M → về bấm điểm mặt bằng; lần sau mở lại ở mặt bằng. Esc / Enter ở lời nhắc đầu là xong lệnh |
| 2019 | Vẽ chỉ nhiều điểm, bấm C tới "Thấy", xong; vẽ chỉ nhiều điểm mới. Thử thêm N Từ nét và P Phòng: chọn / bấm hai lần liền | Đầu cuối mặc định đã là Thấy (nhớ); N / P lặp lại tới khi Enter, gọi lại lệnh vào thẳng N / P |
| 2020 | Tab Vẽ: tìm nhóm **Sàn** (giữa Nội thất và Trần), rê chuột nút **Len tường**; tab Thống kê có nút **Bảng len** | Nhóm Sàn có icon len; tooltip "Len tường"; Bảng len nằm cạnh Bảng chỉ trần |
| 2021 | Phòng có tường + một cửa đi + một cửa sổ. Len tường → bấm các điểm chữ Z theo mặt tường trong phòng qua cửa đi, Enter | Len = MỘT nét polyline nằm ĐÚNG trên nét mặt tường (layer A_Len), không gân, không nét đầu; bị cắt ở hai má cửa đi (2 polyline); cửa sổ KHÔNG cắt |
| 2022 | Len tường → P → bấm trong phòng | Len chạy quanh phòng, hở đúng ở cửa đi; panel có tên phòng; cos = cos sàn hoàn thiện của phòng |
| 2023 | Len tường → N → chọn một polyline / line có sẵn chạy qua cửa đi | Như 2021 — tự cắt ở cửa đi |
| 2024 | Chọn len mặt bằng: panel "Len tường L1 · Gỗ phẳng"; có gạt Cắt cửa / Liền, ô Cao · **Dày** · 🔒 · Cos; KHÔNG có Vát / Vuông, ▸ Nâng cao KHÔNG có Gân / Viền | Đúng bố cục; Cos mặc định ±0.000 khi Tự do |
| 2025 | Chọn hai khúc len hai bên cửa đi → bấm **Liền**; rồi bấm **Cắt cửa** | Liền → hai khúc nối thành một polyline chạy qua cửa (khúc thừa bị xóa); Cắt cửa → cắt lại ở má cửa; Ctrl+Z một lần trả lại mỗi bước |
| 2026 | ▸ Thư viện của panel len: chip Gỗ / Gạch / Nhựa / Nhôm; 📁 mở thư mục; ＋ Từ bản vẽ một polyline biên dạng | Thư mục **TP Arch › Thư viện › Len chân tường**; mẫu L1–L5; biên dạng mới có mã L6…; thư viện Chỉ trần không thấy mẫu len (và ngược lại) |
| 2027 | Len tường → C → bấm góc sàn trên mặt cắt (chỗ trống) → một góc gấp → điểm cuối, Enter | Biên dạng len đứng TRÊN sàn (hướng lên), có nét đỉnh; đầu Cắt / Thấy / Cụt (C); nét thấy của tường phía sau len bị che, xóa len → nét trở lại |
| 2028 | Esc giữa lệnh Len tường ở cách C; bấm lại nút Len tường. Rồi bấm nút Chỉ trần | Len vào thẳng cách C (nhớ riêng); Chỉ trần vẫn vào cách của chỉ trần lần trước — hai lệnh không lẫn thiết lập |
| 2029 | Bộ triển khai phòng có len (vẽ ở 2022): ⟳ cập nhật | Mặt cắt có biên dạng len ở chân tường (layer len); mặt bằng KHÔNG thêm nét len (len trùng nét tường); panel viền có mắt "Len" (ẩn / hiện), KHÔNG còn mắt "Nét len"; bảng thiết lập bộ không còn ô "Len chân tường"; chọn hoàn thiện tường thấy → không còn ô "Len (mm)" |
| 2030 | Bộ triển khai CŨ có len vẽ theo "Cao len" của phòng: ⟳ | Len cũ không còn vẽ (thay hẳn — spec skirting câu 5); vẽ len bằng nút Len tường thì hiện lại |
| 2031 | Bảng len → đặt bảng; rồi sửa / xóa một khúc len, MOVE len, Ctrl+Z | Bảng "THỐNG KÊ LEN CHÂN TƯỜNG", cột CAO×DÀY, dài = dài theo tường trừ khe cửa; tự cập nhật sau mỗi sửa; Bảng chỉ trần không có dòng len |
| 2032 | Mở panel Len tường: nhìn 5 ô gần đây + ô trong ▸ Thư viện; so với panel Chỉ trần | Ô len ĐỨNG trên sàn: chân dày ở dưới, phần vát / bo ở TRÊN, mặt sát tường bên trái (ảnh thử 22/12); ô chỉ trần vẫn chúc xuống như cũ |
| 2033 | Đổi màu hiện hành AutoCAD (thanh Properties → màu Đỏ, kiểu nét / nét in khác ByLayer); vẽ một len mặt bằng, một len mặt cắt, một chỉ trần | Mọi nét len / chỉ (cả nét biên dạng, nét thấy, gân) có Màu = ByLayer, Linetype = ByLayer; nét in ByLayer trừ nét thấy / gân mảnh 0,09; màu theo layer Len / Phào trong ⚙ Tiêu chuẩn |
| 2034 | Vẽ vài nét / block với màu Đỏ (Properties); chọn chúng → bấm một ô layer ở tab ⚙ Tiêu chuẩn. Bỏ chọn, đặt màu hiện hành Xanh, bấm một ô layer khác | Lần 1: đối tượng vào layer đó, Màu = ByLayer (Ctrl+Z một lần trả lại cả layer + màu). Lần 2: layer thành hiện hành, ô màu trên thanh Properties về ByLayer; vẽ nét mới ra màu của layer |
| 2040 | (Đặt cửa tự do 22/12) Bấm Đặt cửa, rê dọc một tường có khoảng trống dài | Mini panel: hàng 5 ô mã (có số 1–5 góc ô) TRÊN ô Kiểu; dưới: Bước kéo, Hút [Giữa] [Bản lề sát nách], ▸ Cách nách = 100. Dim tạm 3 đoạn: nách · rộng cửa · nách, nằm phía KHÔNG có cánh (không đè cung) |
| 2041 | Rê cửa đi lại gần nách đầu rồi sang gần nách cuối | Bản lề luôn phía nách gần (cánh mở áp tường), qua nửa kia tự đổi; F lật sang phía xa; tắt "Bản lề sát nách" → bản lề theo F như cũ, mở lại lệnh vẫn nhớ |
| 2042 | Rê cửa sát nách (khe ~80–150) | Mép cửa hút đúng 100 (dim ghi 100); ▸ Cách nách gõ 200 → hút 200; gõ 0 → tắt, chỉ làm tròn theo Bước kéo |
| 2043 | Hai tường song song, tường trên đã có cửa; rê cửa trên tường dưới ngang qua chỗ đó | Khi lệch tâm ≤ 80: cửa nhảy thẳng tâm cửa trên + nét đứt xanh nối hai tâm; gần giữa khoảng trống thì EQ vẫn ưu tiên |
| 2044 | Đang rê: Tab, Tab, Tab, rồi gõ số + Enter ở từng ô | Tab 1 = ô nách gần (cam), Tab 2 = ô rộng cửa, Tab 3 = nách kia. Enter ở ô nách → đặt cửa đúng khoảng; Enter ở ô rộng (vd. 850) → cửa đang rê rộng 850, chưa đặt, rê tiếp; ô Kiểu trống (cửa Riêng); dòng lệnh "rộng cửa 850 (riêng)" |
| 2045 | Đang rê: bấm W → bấm mép thứ nhất trên mặt tường (OSNAP) → mép thứ hai | Cửa đặt luôn đúng giữa hai mép, rộng = khoảng giữa làm tròn 10; mở về phía con trỏ lúc rê; rê tiếp với mã cũ. Hai mép khác đoạn / vượt nách / trùng cửa → báo, không đặt. Gõ số khi hỏi mép thứ hai (vd. 900) được |
| 2046 | Đang rê: bấm 1, 2, 3 | Cửa đang rê đổi sang mã của ô 1 / 2 / 3, ô đó viền cam, ô Kiểu đổi theo; bấm ô trên panel cũng vậy. Đặt vài cửa mã khác → mở lại lệnh: mã vừa dùng lên ô đầu |
| 2047 | Đang rê: ← → ↑ ↓ | Mũi tên KHÔNG lật cửa nữa (trả lại AutoCAD); F / V vẫn lật / vào–ra; ⌨ Phím tắt có dòng "Hai mép ô cửa — W", "Mã gần đây 1…5 — 1…5" (đổi được) |
| 2048 | Đang rê: G; rồi bỏ tick "Giữa" trên panel; Esc, mở lại lệnh | G bật / tắt hút giữa và ô "Giữa" đổi theo; trạng thái giữ khi mở lại lệnh |
| 2049 | Dời một cửa đã đặt (panel → Dời) rồi Tab | Như cũ (không có W, không có 1–5); Tab vòng 3 ô, Enter ô rộng = đổi rộng cửa đang dời; Enter = giữ chỗ |
| 2050 | Đặt cửa sổ / ô thủng (không cánh) | Dim tạm phía con trỏ như cũ; Ctrl+Z một lần bỏ một cửa vừa đặt |
| 2051 | (Đặt cửa phần 2, 23/12) Bản vẽ TRỐNG: LINE hai nét song song dài 5000 cách 200 (không vẽ tường tool). Bấm Đặt cửa, rê giữa hai nét | Không còn báo "chưa có tường TP-Arch"; cửa dính vào hai nét như tường thật: dim nách tới hai đầu đoạn chung, hút EQ / cách nách 100 / Tab 3 ô / F / V / 1–5 như 2040–2046 |
| 2052 | Bấm đặt cửa ở 2051 | Block cửa (đúng mã, dày khung 200) + hai nét bị cắt hở đúng ô cửa + 2 nét má cửa cùng layer / màu nét tường; dòng lệnh "… — đã cắt nét tường"; rê tiếp: nách mới ở mép cửa vừa đặt, không đặt chồng được |
| 2053 | Tường vẽ bằng POLYLINE: (a) một polyline kín hình chữ nhật 4000 × 220; (b) polyline hở chữ U | Đặt cửa được trên cả hai mặt dài; (a) polyline thành một nét hở chạy vòng qua chỗ hở; (b) tách hai phần. Xóa cửa → hình cũ trở lại (kín vẫn kín) |
| 2054 | Tường có lớp trát: 4 nét song song (−15, 0, 200, 215) | Cửa nhận dày 230 (gồm trát); cắt cả 4 nét, má cửa chạy từ mặt trát này sang mặt trát kia |
| 2055 | Chọn cửa vừa đặt → Delete (hoặc thùng rác trên mini panel) | Hai nét tường liền lại như chưa có cửa, má cửa mất; Ctrl+Z một lần → cửa + chỗ hở trở lại |
| 2056 | MOVE cửa dọc tường 500; rồi ROTATE 180° tại chỗ; rồi COPY sang chỗ khác trên cùng tường | MOVE: chỗ hở cũ liền lại, hở chỗ mới. ROTATE 180°: nét giữ nguyên (chỗ hở không đổi). COPY: bản chép tự cắt chỗ của nó. Mỗi thao tác Ctrl+Z một lần lùi cả việc cắt / nối |
| 2057 | Hai cửa trên cùng một cặp nét; xóa cửa thứ NHẤT trước, rồi cửa thứ hai | Mỗi lần xóa nét liền lại đúng chỗ; cuối cùng còn nguyên 2 nét như ban đầu (không đứt, không nét thừa) |
| 2058 | Trước khi xóa cửa: kéo grip đầu một nét tường ở mép ô cửa lệch đi; rồi xóa cửa | Nét bạn đã sửa GIỮ nguyên; dòng lệnh "giữ 1 nét tường bạn đã sửa (không nối lại)"; nét kia vẫn liền lại |
| 2059 | Chọn cửa trên nét → mini panel đổi mã sang mã rộng hơn (vd. 800 → 900) | Cửa vẽ lại rộng 900 VÀ chỗ hở trên nét rộng theo (trả nét cũ, cắt lại) |
| 2060 | Mặt bằng xref (XATTACH file đối tác có tường nét LINE); đặt cửa lên tường của xref; khóa layer một tường thường rồi đặt cửa lên đó | Cửa dính vào tường xref như 2051 nhưng KHÔNG cắt nét (chỉ block cửa đè, dòng lệnh "… chỉ đặt block cửa"); layer khóa cũng vậy. Tường tool TP-Arch vẫn ưu tiên khi ở gần |
| 2061 | (Đặt cửa phần 3, 23/12) Model TRỐNG: bấm Đặt cửa, rê ở chỗ không có gì; bấm R vài lần; F, V, 1–5 | Không báo "chưa có tường"; cửa đi theo con trỏ (tâm cửa = con trỏ), dim chỉ có rộng cửa; R xoay 90° mỗi lần (vẽ lại ngay), F đổi bản lề, V đổi phía mở, 1–5 đổi mã. Thoát, vào lại lệnh: nhớ hướng xoay |
| 2062 | Bấm đặt ở 2061; chọn cửa vừa đặt | Dòng lệnh "đã đặt … đứng riêng — vẽ tường đi qua là tự gắn"; mini panel cửa hiện, đổi mã / lật / xóa được; bảng thống kê cửa đếm thêm 1; Ctrl+Z bỏ được |
| 2063 | Vẽ tường TP-Arch đi qua cửa đứng riêng (cùng hướng, lệch tim vài chục mm); thử cả vẽ từ trái sang và từ phải sang | Vẽ xong tường: cửa nằm gọn trong tường (ô cửa hở đúng), bản lề và phía mở Y NHƯ trước; dòng lệnh "đã gắn D… vào tường …"; không còn block cửa thừa. Ctrl+Z một lần → bỏ tường VÀ cửa đứng riêng trở lại |
| 2064 | Vẽ tường đi ngang (vuông góc) qua cửa đứng riêng; vẽ tường song song cách cửa 500 | Cửa vẫn đứng riêng, không bị đụng |
| 2065 | Vẽ tường có đầu tường nằm giữa ô cửa đứng riêng | Báo "… nằm trên tường nhưng không đủ chỗ — vẫn đứng riêng" MỘT lần; cửa giữ nguyên; kéo dài tường qua hết cửa → tự gắn |
| 2066 | MOVE cửa đứng riêng lên một tường có sẵn; COPY cửa đứng riêng lên tường đó chỗ khác | Mỗi cửa tự gắn vào tường (bản chép là cửa riêng); Ctrl+Z một lần lùi cả thao tác |
| 2067 | Đang rê ở chỗ trống: Tab → gõ 850 Enter; W → bấm hai điểm xiên cách ~900 | Tab chỉ có một ô (rộng cửa) → cửa đang rê rộng 850 (Riêng); W: cửa đặt giữa hai điểm, hướng theo hai điểm, rộng làm tròn 10, bản lề phía điểm bấm trước |
| 2068 | Cửa đặt trên nét CAD (2052): vẽ tường TP-Arch đè lên đúng hai nét đó | Cửa gắn vào tường tool, hai nét CAD liền lại như ban đầu, má cửa mất |
| 2069 | Kéo một cửa từ ô mẫu trên mini panel ra Model (cửa minh họa), rồi vẽ tường đi qua nó | Cửa kéo từ ô mẫu KHÔNG tự gắn (giữ như trước) |
| 2070 | Rê cửa từ chỗ trống sang tường tool rồi sang hai nét CAD, quay lại chỗ trống; đổi UCS xoay 30° rồi thử lại ở chỗ trống | Cửa dính tường / nét khi ở gần, rời ra thì đi theo con trỏ, không giật; UCS xoay → cửa đứng riêng xoay theo trục X của UCS |
| 2071 | (Đặt đồ phần 1, 23/12) Bấm Đặt đồ (tab Vẽ), rê giữa phòng rồi rê gần một tường có trát | Đồ nét đứt cam dính con trỏ; giữa phòng đi tự do (dim chỉ có bề rộng); gần tường thì áp vào MẶT LỚP VỮA, quay lưng vào tường, có dim hai bên |
| 2072 | Rê dọc tường: sát góc phòng, sát một món đã đặt, vào giữa khoảng trống | Gần góc / gần món kia tự dừng SÁT (không chui vào); gần giữa thì đúng giữa, hai dim ghi EQ; chỗ khác số dim tròn 10 |
| 2073 | Rê con trỏ lên trên một món đã đặt sát tường | Món đang rê đứng ngay cạnh món đó, phía gần con trỏ |
| 2074 | Đang rê ở chỗ trống: bấm R bốn lần; F vài lần (chọn Giường đôi: nét gấp chăn đổi bên) | Mỗi lần R xoay 90° ngay không cần rê; F lật trái ↔ phải, món không xoay 180°, không dời chỗ |
| 2075 | Đang áp tường: bấm R | Mặt kế tiếp của món quay vào tường, vẫn áp sát; đổi sang món khác thì lại quay lưng vào tường |
| 2076 | Đang áp tường: Tab → gõ 300 Enter. Làm lại: Tab, Tab → gõ 1800 Enter. Làm lại: Tab ba lần | Ô số hiện đè lên dim bên TRÁI trước (tường đứng: dim trên), hình đứng yên, dim đang gõ màu cam. 300 = đặt luôn, cách trái đúng 300. 1800 = đổi rộng món đang rê rồi rê tiếp. Tab vòng trái → rộng → phải; Esc = thôi |
| 2077 | Bấm phím 1–5; bấm ô hình; chọn ở danh sách; đổi Rộng × sâu rồi Enter | Món trên con trỏ đổi ngay; ô đang dùng viền cam; ô không nhảy lung tung giữa chừng |
| 2078 | Gạt Tự do rồi rê gần tường; mở ▸ Nâng cao đổi Bước kéo 50 | Tự do: món đứng đúng con trỏ, không áp. Bước 50: số dim tròn 50 |
| 2079 | Mặt bằng chỉ là nét LINE / PLINE (chưa có tường TP-Arch) và mặt bằng xref: Đặt đồ gần tường | Áp vào nét tường như tường thật, dừng ở góc; nét KHÔNG bị cắt |
| 2080 | Khoảng hẹp hơn món (vd. giường 1600 vào hốc 1200): rê vào, bấm đặt | Một dim đỏ = chỗ trống thật; vẫn đặt được |
| 2081 | Đặt 3 món rồi Enter / Space; Ctrl+Z một lần; bấm Đặt đồ lại; tắt mở AutoCAD rồi bấm lại | Ctrl+Z bỏ cả lần đặt; lần sau món, cỡ, gạt, bước, xoay, lật giữ như lần trước |
| 2082 | Bấm chọn MỘT món đã đặt | Mini panel + số đo cam tới tường / đồ xung quanh (phía đang chạm không có số). Chọn hai món: không có số đo |
| 2083 | Đang chọn món: Tab → gõ số → Enter; bấm thẳng vào một số khác; Ctrl+Z | Chỉ món đó dời, đúng khoảng vừa gõ; số đo hiện lại ở chỗ mới; Ctrl+Z một lần là về |
| 2084 | Món đang sát góc trái: đổi Rộng 1600 → 1800 trên panel; đổi sang món khác bằng ô hình | Cạnh trái vẫn sát, nở sang phải; món mới vẫn sát tường |
| 2085 | Icon Xoay, icon Lật khi đang chọn món; MOVE / COPY / MIRROR / ROTATE / kéo grip món; ⟳ | Xoay 90° quanh tâm; lật gương tại chỗ. Lệnh AutoCAD chạy như thường, món ở đúng chỗ bạn để, không bị kéo về |
| 2086 | Triển khai phòng có đồ đã lật (F hoặc MIRROR) → ⟳; mở file lớn, bấm chọn vài món liên tiếp | Đồ trên hình phòng lật đúng như mặt bằng; bấm chọn không khựng (nếu khựng gửi log, dòng "Đọc cảnh đặt đồ") |
| 2087 | (Đặt đồ phần 2a, 23/12) Bấm Đặt đồ → bảng nhỏ: chọn phòng Vệ sinh, bấm lần lượt Tất cả / Bồn cầu / Lavabo / Tắm | Danh sách xổ xuống nền tối, có số món; bấm chủ đề nào thì 5 ô đổi theo và món đầu của chủ đề lên con trỏ ngay |
| 2088 | Rê lên một ô → bấm ngôi sao nhỏ cạnh mã; bấm lại lần nữa | Sao cam, món nhảy lên đầu; bấm lại thì bỏ. Tắt mở AutoCAD vẫn còn |
| 2089 | Mở ▸ Thư viện (hoặc phím T): gõ "bon cau", "gu1", "tu ao" | Tìm ra ở mọi phòng, gõ không dấu được; mở Thư viện thì Nâng cao tự gập. Gõ chữ không bị nhảy lệnh |
| 2090 | Trong Thư viện bấm một món; làm lại với icon ghim bật | Không ghim: bấm xong thư viện gập, món lên con trỏ. Có ghim: thư viện vẫn mở |
| 2091 | Tích góc ô 4 món (bồn cầu, lavabo, gương, sen cây) → Đặt lần lượt 4 món → đặt từng món | Dải tên ở đầu bảng; đặt xong món này tự sang món kế; hết danh sách có thông báo, món cuối vẫn trên con trỏ |
| 2092 | Đang đặt lần lượt: phím N; bấm một tên trong dải; bấm ✕ cuối dải | N bỏ qua; bấm tên nhảy tới món đó; ✕ thôi lần lượt, vẫn đặt tiếp món đang rê |
| 2093 | Đặt lavabo sát tường, rồi rê Gương (GU1) vào đúng chỗ đó; rê Tủ lavabo LV3 vào đúng chỗ lavabo | Gương nằm ngay trên lavabo, thẳng tim; tủ lavabo thì bị lavabo cản, đứng cạnh |
| 2094 | Rê bồn cầu gần góc phòng | Có nấc hút khi tim bồn cầu cách tường bên 400; phía trước có khung nét đứt xanh (chỗ nên chừa) |
| 2095 | Rê bồn cầu vào chỗ hẹp, đồ đối diện cách dưới 600 | Hiện số vàng = khoảng trống thật trước món; vẫn bấm đặt được |
| 2096 | Bản vẽ có tag phòng "WC1" và "Phòng ngủ": đang đặt, để yên con trỏ trong từng phòng; lướt nhanh qua | Đứng yên khoảng nửa giây thì ô phòng tự đổi; lướt qua thì không. Món trên con trỏ không bị đổi |
| 2097 | Mở ▸ Nâng cao: gõ Cao, Cách sàn, Trống trước, Tim – tường; bấm thẳng vào một số trên hình | Ba mặt đổi ngay khi gõ, số đang sửa màu cam; bấm số trên hình thì nhảy vào ô đó |
| 2098 | Trong ô số: Enter; gõ dở rồi Esc; gõ rồi Tab sang ô kế | Enter = áp, bấm phím vẽ tiếp được ngay. Esc = trả số cũ, bảng vẫn mở. Tab = áp ô này và gõ tiếp ô sau |
| 2099 | Đặt 4 bồn cầu BC1. Bấm chọn MỘT cái, đổi Rộng 400 → 450 | CHỈ cái đó đổi. Hiện nút "Áp cho 3 món BC1 khác" |
| 2100 | Rê chuột lên nút đó, rồi bấm; Ctrl+Z một lần | Rê: 3 món kia có khung vàng, rời nút là mất. Bấm: cả 3 đổi đúng Rộng, số khác giữ. Ctrl+Z một lần là về |
| 2101 | Chọn một BC1, bấm ô BC3 | Chỉ món đó đổi; nút thành "Đổi luôn 3 món BC1 khác". Chọn món khác thì nút mất |
| 2102 | Đổi số một món → Lưu vào mẫu → Đặt đồ món đó; rồi ▸ Nâng cao → Mẫu về gốc | Món mới ra theo số vừa lưu, đồ đã đặt không đổi. Về gốc thì ra số ban đầu |
| 2103 | Đổi số một món → icon ↺ cạnh Lưu vào mẫu | Món đó về đúng số của mẫu, cạnh đang sát tường giữ chỗ |
| 2104 | Bấm chọn lần lượt giường, bồn cầu, tủ bếp đã đặt | Bảng tự sang đúng phòng + chủ đề của món; tiêu đề là mã + tên |
| 2105 | Chép file .dwg vào TP Arch › Thư viện › Nội thất › Phòng ngủ › Giường rồi bấm Đặt đồ | File có ngay trong Phòng ngủ, chủ đề Giường (ô hình còn là khung chung — hình thật làm ở đợt sau) |
| 2106 | Mở file cũ có đồ đặt từ trước: chọn, đổi cỡ, ⟳, bảng thống kê đồ | Hình không đổi, tự có mã; sửa bình thường; bảng thống kê vẫn đúng |
| 2107 | (Bỏ nút gạt, 23/12) Bấm một ký hiệu cửa, đổi tỷ lệ 1/100 → 1/50 | CHỈ ký hiệu đó đổi; panel hiện nút "Áp cho N ký hiệu cửa khác" |
| 2108 | Rê chuột lên nút đó, rồi bấm; Ctrl+Z một lần | Rê: các ký hiệu sẽ đổi có khung vàng mảnh. Bấm: tất cả đổi, nút ẩn. Ctrl+Z: các ký hiệu kia trở lại, ký hiệu đầu vẫn 1/50 |
| 2109 | Mặt cắt phòng: bấm một ký hiệu cos, đổi Mẫu; rồi bấm "Áp cho N ký hiệu cos khác" | Lần đầu chỉ ký hiệu đó đổi mẫu (ký hiệu khác trên cùng mặt cắt đứng yên). Sau nút: mọi ký hiệu cos mặt cắt + trục cos + mặt cắt công trình cùng mẫu |
| 2110 | Bấm ký hiệu cos, đổi Phía hoặc gõ Tên / Số cos | Chỉ ký hiệu đó đổi; gõ tên / số thì nút là "Áp cho N ký hiệu cùng cao độ"; ↺ trả về tự động |
| 2111 | Bấm một trục cos đang theo tầng (hàng "Theo tầng" ghi tên tầng), đổi Cos | Chỉ nét đó dời; tầng, mặt cắt, trục khác đứng yên; hàng đổi thành nút "Theo bảng"; có nút "Áp cho cả tầng …" |
| 2112 | Tiếp 2111: bấm "Áp cho cả tầng …" | Bảng cao độ + mọi trục / mặt cắt của tầng đổi theo; nét theo lại tầng. Ctrl+Z trả lại |
| 2113 | Đổi Cos một trục cos rồi bấm "Theo bảng" | Nét về đúng cos của tầng, hàng ghi lại tên tầng |
| 2114 | Đổi cos trùng cos tầng khác rồi bấm "Áp cho cả tầng …" | Báo lỗi ngắn, Bảng cao độ không đổi, nét giữ chỗ vừa sửa |
| 2115 | Đổi Mẫu một trục cos | Chỉ trục đó đổi mẫu; nút "Áp cho N ký hiệu cos khác" đổi hết |
| 2116 | Mặt cắt phòng: bấm ghi chú vật liệu, gõ chữ khác | Chỉ ghi chú đó đổi chữ; mặt cắt khác giữ; ↺ sáng, bấm là về chữ của phòng |
| 2117 | Gõ chữ ghi chú rồi bấm "Áp cho N ghi chú khác của phòng" | Ô hoàn thiện của phòng nhận chữ mới, mọi ghi chú cùng loại của phòng đổi theo |
| 2118 | Đổi Đầu leader / Dáng của một ghi chú | Chỉ ghi chú đó; nút "Áp cho N ghi chú khác" đổi mọi ghi chú |
| 2119 | Có 2 phòng triển khai: bấm nét đứt của một phòng, đổi Cách tường / Bo góc / ⚙ Nét | Chỉ phòng đó; không còn [Mọi phòng / Phòng này]; nút "Áp cho N phòng khác" đổi hết |
| 2120 | Bấm ký hiệu hướng nhìn trên MẶT BẰNG GỐC, đổi Mẫu (cả "Chọn block trong bản vẽ…") | Chỉ ký hiệu đó; ký hiệu trên mặt bằng phòng giữ mẫu cũ. Bấm "Áp cho N ký hiệu khác" → đổi hết, KHÔNG hỏi chọn block lại |
| 2121 | Bấm một dim của bộ dim | Không còn Đồng bộ / Riêng; sửa tường thì dim tự theo. Bộ cũ đang để Riêng: tiêu đề "đang đứng yên", bấm Cập nhật → lại tự theo |
| 2122 | Sau khi sửa một ký hiệu (nút "Áp cho…" đang hiện), chọn ký hiệu khác hoặc Esc | Nút ẩn; chọn lại không còn mời |
| 2123 | Mở file cũ có ký hiệu / trục cos để Riêng và Đồng bộ | Hình không đổi; bấm từng cái sửa bình thường |
| 2124 | Đặt một món đồ, đổi rộng → nút "Áp cho N món … khác" | Như trước (nút dùng chung mới), rê chuột hiện khung, bấm đổi hết |
| 2125 | (Đặt đồ phần 2a đợt 2, 23/12) Đặt đồ → phòng Phòng khách, chủ đề Sofa → bấm **S** (hoặc icon ống hút ở Thư viện) → bấm một block ghế của bạn | Món mới có mã kế tiếp nằm ngay trên con trỏ, đúng hình; đáy bảng ghi "Đã thêm … vào thư viện · Hoàn tác". Block gốc trên bản vẽ không đổi |
| 2126 | Vẽ rời ba hình mặt bằng, mặt đứng (cùng bề rộng), mặt bên → Đặt đồ → S → kéo khung trùm cả ba | Mở ▸ Nâng cao: đúng ba mặt, số Rộng / Sâu / Cao đúng |
| 2127 | S rồi bấm vào chỗ trống; sau đó bấm Esc hoặc Space | Bấm trượt: hỏi lại, không thoát. Esc / Space: thôi lấy mẫu, món cũ vẫn trên con trỏ |
| 2128 | Mở thư mục thư viện (icon thư mục), mở file .dwg vừa tạo bằng AutoCAD | Ba hình có chữ MẶT BẰNG / MẶT ĐỨNG / MẶT BÊN + tên; đóng lại bình thường |
| 2129 | Bấm **Hoàn tác** ngay sau khi lấy mẫu | Món biến khỏi thư viện (file cũng mất); đồ đã đặt trên bản vẽ còn nguyên |
| 2130 | Món vừa lấy: ▸ Nâng cao, chọn **Giãn** (tủ, bàn, kệ… tự chọn sẵn; sofa mặc định Cố định), đổi Rộng | Hình trên con trỏ và ba mặt giãn theo, bề dày khung / ván giữ; đặt ra đúng cỡ |
| 2131 | Đổi sang **Cố định** | Về cỡ của mẫu, ô Rộng / Sâu mờ; rê chuột hiện "Mẫu cố định…" |
| 2132 | ▸ Nâng cao: bấm vào từng hình | Hình đang chọn sáng, hai hình kia xám, vạch cam mảnh dưới hình; tên mặt đổi theo |
| 2133 | Chọn Mặt đứng → icon Quét lại → bấm / kéo khung một hình mặt đứng khác | Chỉ mặt đứng đổi; hiện nút "Lưu vào mẫu". Icon Lật: lật riêng mặt đó |
| 2134 | Mẫu lấy ngược (lưng món quay xuống): chọn Mặt bằng → icon Xoay tới khi lưng ở trên → "Lưu vào mẫu" | Rê gần tường thì lưng áp tường; lần sau lấy món này vẫn đúng |
| 2135 | Thư viện: kéo một ô thả giữa hai ô khác | Ô mờ đi, vạch cam chỉ chỗ thả; thả ra đúng thứ tự; đóng / mở lại AutoCAD vẫn giữ |
| 2136 | Kéo ô thả lên một chủ đề (vd. Bàn, ghế) | Món chuyển sang chủ đề đó |
| 2137 | Kéo ô thả lên một phòng ở hàng "Hiện thêm ở" (hiện lúc đang kéo) | Món có ở cả hai phòng |
| 2138 | Bấm nhanh một ô (không rê); bấm ô tích và ngôi sao | Vẫn chọn món / tích / ★ như trước, không bị hiểu là kéo |
| 2139 | Bấm Hoàn tác nhiều lần sau các việc trên | Lùi từng bước đúng thứ tự; ★ không đổi; bản vẽ không đổi |
| 2140 | Mục "Trong bản vẽ" và món từ file .dwg cũ | Ô hiện hình thật của block (trước là khung chung); block rất nhiều nét thì vẫn khung chung |
| 2141 | Bấm chọn một món đã đặt → bấm **ô vuông ở giữa món** → rê | Món dính con trỏ, giữ hướng, số đo tới tường / đồ chạy theo; gần mép tường / thẳng tim món khác thì hít nhẹ, hiện nét dóng xanh; bấm = đặt |
| 2142 | Như trên: giữ Shift; giữ Ctrl; gõ 500 rồi Enter; phím R, F | Shift đi ngang / dọc; Ctrl không hút; gõ 500 = dời đúng 500 theo hướng con trỏ; R xoay, F lật gương |
| 2143 | Dời xong bấm Ctrl+Z một lần; dời lại rồi bấm Esc giữa chừng | Ctrl+Z trả về chỗ cũ; Esc để nguyên chỗ cũ; món vẫn được chọn |
| 2144 | Dùng grip ở điểm chèn, lệnh MOVE, COPY, ROTATE như thường | Y như AutoCAD, không bị đổi; bấm nhiều món cùng lúc vẫn mượt |
| 2145 | Chọn món đã đặt (lấy từ mẫu Giãn), đổi Rộng trên bảng; đổi tên thư mục thư viện tạm rồi thử lại | Hình giãn đúng cả hai lần (dữ liệu nằm trong bản vẽ). Nhớ đổi lại tên thư mục |
| 2146 | Đặt cửa: Thư viện TP Arch, lưu một mẫu cửa mới, mở lại file mẫu cũ | Như trước (phần ghi / đọc file dùng chung với đồ, đã tách lại) |
| 2147 | (Phòng nét CAD, 24/12 — người máy đã thử bằng `phong-net-cad`) Phòng vẽ bằng LINE có cửa (cánh + cung), Đặt phòng, bấm trong phòng | Diện tích đúng theo mặt tường (4000 × 3000 = 12.00 m²), không trừ cung cửa |
| 2148 | Cùng phòng đó, có trục đi ngang, tủ sát tường, chỉ trần đã vẽ: Len tường → P → bấm trong phòng | Len theo mặt tường, hở đúng ô cửa, không bám vào chỉ trần / tủ / trục |
| 2149 | Vẽ chỉ trần (gạt Phòng) và len khi CHƯA có tag, bấm chọn len; rồi Đặt phòng | Bảng nhỏ ghi "chờ tag phòng"; đặt phòng: dòng lệnh "gắn 2 chỉ / len đã vẽ", bảng nhỏ ghi tên phòng; Ctrl+Z một lần về như trước |
| 2150 | Len quanh phòng tường TP-Arch chưa có tag, rồi Triển khai phòng luôn | Len không đi vòng theo cánh cửa; có len trên mặt bằng và các mặt cắt |
| 2151 | COPY cả phòng (tag, len, chỉ), đổi số phòng của bản chép | Len bản chép thuộc phòng mới; Bảng len ghi cả hai số phòng |
| 2152 | Cửa hai cánh, cửa mở ra ngoài, cửa ở góc phòng, phòng có tường cong (nét CAD) | Đặt phòng vẫn đúng mặt tường; tường cong / quầy bo góc không bị cắt thẳng |
| 2153 | (Len theo cửa, 24/12 — người máy đã thử 2153–2158 bằng `len-theo-cua`, `-2`, `-3`) Phòng có cửa và len quanh phòng: MOVE cửa | Len liền ở chỗ cũ, hở đúng chỗ mới, vẫn một nét; Ctrl+Z một lần lùi cả cửa lẫn len |
| 2154 | Đổi Rộng ô cửa trên bảng nhỏ; xóa cửa; đặt thêm cửa thứ hai | Chỗ hở rộng theo; xóa thì len khép kín; thêm thì len tách ra. Bảng cửa vẫn mở sau khi gõ số |
| 2155 | Như trên với tường chỉ là nét CAD; COPY cả phòng rồi dời cửa của bản chép | Len đi theo cửa; phòng gốc không đổi |
| 2156 | Kéo tay một đầu len ra khỏi má cửa rồi xóa cửa; len gạt Liền rồi dời cửa | Đầu len đã kéo giữ nguyên chỗ; len Liền không bị cắt |
| 2157 | Phòng đã triển khai, dời cửa | Len trên mặt cắt đi theo cửa; các hình vẽ lại một lần (khoảng 0,2 giây) |
| 2158 | Hai phòng chung một tường, cả hai đều có len: dời cửa trên tường chung; cửa sát góc phòng; hai cửa sát nhau | Len cả hai phòng cùng theo; không sót khúc len ngắn ở góc / giữa hai cửa |
| 2159 | (Cửa rời tường, 24/12 — người máy đã thử 2159–2166 bằng `cua-roi-tuong`, `cua-roi-tuong-2`; chưa thử cửa block động và Ctrl+X / Ctrl+V thật) MOVE một cửa sang tường song song khác | Thành cửa của tường kia, giữ mã, bản lề, phía mở; tường cũ liền. Ctrl+Z một lần về như cũ |
| 2160 | MOVE cửa đè lên cửa khác, hoặc quá đầu tường; bấm vào nó; rồi MOVE ra chỗ trống trên tường | Cửa đứng riêng ngay chỗ đó, bấm vẫn hiện bảng Cửa, chỗ cũ trên tường liền lại; ra chỗ trống thì tự gắn vào tường |
| 2161 | MOVE cửa sang tường vuông góc, rồi MOVE về tường cũ | Cửa quay theo tường, tường hở đúng chỗ; về tường cũ thì bản lề, phía mở như lúc đầu |
| 2162 | Kéo cửa hẳn ra khỏi tường, để cạnh tường; vẽ một tường khác; kéo cửa lại vào trong tường | Đứng yên cạnh tường, không bị hút lại; vào trong tường thì tự gắn |
| 2163 | ROTATE cửa 30° ngay trong tường, rồi xoay thẳng lại | Cửa đứng yên ở góc đó (vẫn là cửa), tường liền; xoay thẳng thì tự gắn |
| 2164 | COPY cửa ra chỗ trống rồi vẽ tường qua; COPY cửa đè lên chính nó rồi kéo ra | Bản chép là cửa mới đứng riêng, có tường đi qua / có chỗ trống thì tự gắn, bản lề như đang thấy |
| 2165 | Làm như 2160 với cửa có mẫu mặt bằng (kể cả block động), cửa sổ, cửa vừa SCALE; Ctrl+C rồi Ctrl+V cửa ra chỗ trống | Như 2160 / 2164: hình cửa không đổi, đứng riêng, tự gắn khi có chỗ |
| 2166 | Xóa một cửa rồi gõ OOPS; Ctrl+X một cửa rồi Ctrl+V lên tường, Ctrl+V ra chỗ trống | OOPS: cửa về đúng chỗ, tường hở lại. Dán: cửa mới, kiểu, bản lề, phía mở như cũ; ra chỗ trống thì đứng riêng. Ctrl+Z một lần lùi từng việc |
| 2167 | (Kéo cửa bằng tay nắm, 24/12 — người máy đã thử 2167–2171 bằng `keo-cua`) Bấm cửa, kéo tay nắm giữa dọc tường | Cửa trượt theo, hình tạm có cánh + cung; bảng Cửa vẫn mở |
| 2168 | Kéo tay nắm cửa đè lên cửa bên cạnh | Dừng sát mép cửa kia, không bị trả về chỗ cũ |
| 2169 | Kéo tay nắm cửa sang tường khác (song song, vuông góc) | Hút vào tường đó như lúc Đặt cửa, giữ mã, bản lề, phía mở; tường vuông góc thì cửa quay theo. Ctrl+Z một lần về như cũ |
| 2170 | Kéo tay nắm cửa ra chỗ trống; bấm lại vào nó, kéo về tường | Cửa đứng riêng theo con trỏ, bảng Cửa vẫn mở; kéo về trong tường thì tự gắn |
| 2171 | Đang kéo thì Esc; kéo ra xa rồi đưa con trỏ về gần tường cũ | Esc: không đổi gì. Về gần tường cũ: trượt dọc tường như thường |
| 2172 | (Thiết lập bộ, 24/12 — người máy đã thử 2172–2177 bằng `thiet-lap-bo`, `thiet-lap-bo-2`) Triển khai một phòng | Đặt xong là bảng nhỏ ký hiệu hướng nhìn hiện ngay, bấm Thiết lập bộ |
| 2173 | Trong Thiết lập bộ: tắt rồi bật Kích thước, Tên hình, Cos; đổi cao trần, đổi rộng cửa rồi sửa ô khác | Hình về đủ như cũ; cao trần, rộng cửa giữ số mới |
| 2174 | Dời mặt cắt A, kéo riêng chữ tên hình, rồi đổi tên A thành 1 (ô tên, hoặc sửa chữ trên ký hiệu) | Mặt cắt ở yên chỗ đã dời, chữ thành "MẶT CẮT 1" tại chỗ, ký hiệu trên mặt bằng thành 1 |
| 2175 | Gõ B thành C, rồi C thành B; tắt mặt cắt D rồi đổi 1 thành D | Lần đầu báo trùng tên; gõ xong ô thứ hai thì hai tên đổi chỗ, hình ở yên. Mặt cắt đang tắt nhận tên 1 |
| 2176 | Kéo tay tên hình, bấm **Vẽ lại cả nét sửa tay**; kéo tay lần nữa rồi sửa ô khác | Bấm nút: về chỗ cũ. Lần sau: nét kéo tay còn nguyên |
| 2177 | Ctrl+Z sau khi đổi một ô | Một lần là về như trước, bảng Thiết lập bộ đóng |
| 2178 | (Tường khép góc, 24/12 — người máy đã thử 2178–2180 bằng `tuong-khep-goc`) Vẽ tường 4 điểm, bấm lại điểm đầu, Space | Tường kín, bốn góc liền, hatch chạy hết góc |
| 2179 | Vẽ như trên nhưng điểm cuối hụt 60 mm; vẽ lần nữa chừa 1000 mm | Hụt 60: hai đầu tự gặp nhau ở góc. Chừa 1000: tường vẫn hở |
| 2180 | Bấm tường hở, kéo đầu tường về điểm đầu; Ctrl+Z | Thành tường kín, góc liền; một lần Ctrl+Z là hở lại |
| 2181 | (Tab công cụ, 24/12, nút làm lại 28/12 — người máy đã thử 2181–2190 bằng `tab-cong-cu`, `mat-bang-noi-dung`, `the-mau`; còn đóng mở lại AutoCAD ở 2183, triển khai phòng khác bằng mẫu ở 2188 thì chưa) Mở palette, bấm lần lượt các tab bên trái | Mỗi nút một icon + 1–2 chữ; tab Vẽ thấy hết khi palette cao từ 660 px |
| 2182 | Rê chuột lên nút; bấm nút; Esc | Rê: icon thành cam, hiện tên + gõ tắt. Lệnh chạy: nút sáng cam; Esc: hết sáng |
| 2183 | Bấm tên nhóm (vd. Kết cấu) hai lần; đóng mở lại AutoCAD | Thu gọn rồi mở lại; nhớ như lần trước |
| 2184 | Bấm **Vẽ tường**, chọn **T200** ở ô kiểu của bảng nhỏ, bấm hai điểm, đổi sang **T110**, bấm tiếp | Tường vẽ bằng T200; đổi T110 thì tường đang vẽ đổi kiểu, không phải vẽ lại |
| 2185 | Bấm **Đặt cửa**, bấm ô **D2** trên bảng nhỏ; Esc; bấm **Đặt đồ**, bấm ô cái giường | Cửa trên con trỏ thành D2; giường G1 trên con trỏ |
| 2186 | Tab Dự án: gõ vào các ô khung tên, Enter sang ô kế, bấm **Lưu** | Nút Lưu sáng khi có thay đổi; khung tên trong bản vẽ ghi theo |
| 2187 | Tab Bản vẽ: bấm nút **Lát sàn**, quét mặt bằng, đặt; bấm nội dung khác trong bảng nhỏ | Mặt bằng lát sàn có ô gạch; đổi nội dung thì hình trên con trỏ đổi theo |
| 2188 | Triển khai một phòng → Thiết lập bộ → gõ tên mẫu → **Lưu mẫu** | Tên mẫu hiện ngay ở khối Mẫu phòng của tab Bản vẽ; bấm tên là triển khai phòng khác theo mẫu đó |
| 2189 | Rê lên tên mẫu phòng: **Nhân bản**, **Xóa mẫu**, rồi **Hoàn tác** ở thông báo | Có mẫu "(2)"; xóa thì mất; Hoàn tác thì về đúng chỗ |
| 2190 | Đổi giao diện Tối / GitHub / Sáng (nút góc trên) | Hình, chữ đọc rõ ở cả ba, nền quanh nút không lệch màu |
| 2191 | (Vẽ ở mọi hình, 24/12 — người máy đã thử 2191–2202 bằng `ve-mat-cat`, `ve-mat-cat-2`, `ve-mat-cat-3`, `sua-mat-cat`, `sua-mat-cat-2`, `sua-mat-cat-3`) Bản vẽ trống, bấm **Vẽ tường**, gõ **C** rồi Space | Đầu tab và bảng nhỏ ghi "Vẽ tường · Mặt cắt"; Esc rồi bấm Dầm, Sàn, Cột thì vẽ tiếp trên mặt cắt |
| 2192 | Bấm **Sàn**, bấm hai điểm gần ngang, Enter | Hình rê tự ngang, số đo tròn; ra sàn S100 một nét kín có hatch bê tông |
| 2193 | Bấm **Sàn**, bấm 4 điểm lên một bậc, Enter | Sàn giật cấp một nét kín, dày đều |
| 2194 | Vẽ hai sàn trên dưới. Bấm **Dầm**, rê dưới sàn trên rồi bấm; bấm dầm thứ hai: **Tab** gõ 3000 | Dầm treo sát đáy sàn, thấy trước khi bấm; Tab gõ số thì dầm cách dầm kia đúng 3000 |
| 2195 | Bấm **Tường**, rê giữa hai sàn dưới dầm, bấm một lần; **Cột** cũng vậy | Tường đầy từ mặt sàn tới đáy dầm, có trát hai bên, hatch vật liệu; cột đầy tới đáy sàn |
| 2196 | Vẽ tường ở chỗ trống, rồi vẽ sàn ngang qua đầu tường; gõ **U** | Tường tự ngắn lại dưới sàn; U lùi cả sàn lẫn chỗ ngắn |
| 2197 | Esc, bấm dầm vừa vẽ: gõ số lên dim của hình trong bảng nhỏ; bấm ô kiểu khác; Ctrl+Z | Dầm đổi ngay, vẫn treo dưới sàn; Ctrl+Z một lần là về |
| 2198 | MOVE, kéo grip, ROTATE, MIRROR, STRETCH một tường có trát; đổi màu bằng Properties | Hatch, lớp trát theo hình mới, số trong bảng nhỏ đúng; không bị trả về; màu giữ nguyên |
| 2199 | COPY tường; ERASE rồi OOPS; ERASE rồi Ctrl+Z một lần | Bản chép đủ hatch, trát; xóa thì mất cả, OOPS / Ctrl+Z trả đủ |
| 2200 | Bấm riêng hatch hoặc một nét trát của tường rồi MOVE ra chỗ khác; sau đó dời tường | Nét đã dời ở yên chỗ mới, không bị kéo về, không đi theo tường |
| 2201 | Vẽ một PLINE kín (chữ nhật) và một LINE; bấm **Sàn**, gõ **N**, chọn cả hai, Enter | PLINE thành sàn tại chỗ; LINE thành mặt sàn, dày xuống dưới |
| 2202 | Đang vẽ tường mặt cắt gõ **D**, bấm hai mép tường; gõ **M** | D: mảng tường mặt đứng, nét mảnh, không hatch. M: về vẽ tường mặt bằng như cũ |
| 2203 | (Cửa, hốc trên mặt cắt / mặt đứng, 25/12 — người máy đã thử 2203–2212 bằng `cua-mat-cat`, `cua-mat-cat-2`, `cua-mat-cat-3`, `sua-cua-mat-cat`, `sua-cua-mat-cat-2` … `-5`) Gõ **C** trong lệnh vẽ, vẽ hai sàn trên dưới và một tường giữa hai sàn. Bấm **Đặt cửa**, ô **D1**, bấm một lần vào tường | Cửa đứng trên sàn; tường tự hở, có lanh tô, vữa bọc, khuôn và cánh |
| 2204 | Đang Đặt cửa, bấm ô **S1**, bấm vào tường khác; bấm icon **Đà dưới bậu** trong bảng nhỏ rồi bấm tường nữa; gõ **U** | Cửa sổ đáy cao 900, có khung kính, lanh tô trên, đà dưới; tắt icon thì ô sau không có đà; U lùi từng ô, tường liền lại |
| 2205 | Bấm **Hốc tường**, rê hai bên tường, gõ **F**, bấm một lần | Hốc khoét vào từ phía con trỏ; F đổi sang mặt kia; tường khoét đúng bề sâu |
| 2206 | Đang Đặt cửa: **Tab** gõ 1000, Enter, bấm tường. Đặt một cửa sổ ở chỗ trống rồi vẽ tường ngang qua nó | Đáy cửa cao đúng 1000. Tường vẽ sau tự hở, cửa rộng ra bằng bề dày tường |
| 2207 | Esc, bấm một cửa sổ: gõ số lên hình trong bảng nhỏ (cao, cao đáy, lanh tô), bấm icon **Khung, cánh cửa**, bấm ô **D1**, bấm thùng rác; Ctrl+Z | Cửa và tường đổi theo ngay từng số; mỗi lần Ctrl+Z lùi đúng một việc |
| 2208 | MOVE hoặc kéo tay nắm cửa lên xuống dọc tường; MOVE sang tường khác; MOVE ra ngoài tường rồi đưa vào lại | Chỗ cũ tường liền, chỗ mới hở; ra ngoài vẫn là cửa; đưa vào lại thì hở lại |
| 2209 | COPY cửa sang tường khác; ERASE; OOPS; Ctrl+Z | Bản chép là cửa riêng, tường ở đó tự hở; xóa thì tường liền; OOPS / Ctrl+Z về như cũ |
| 2210 | Quét cả tường lẫn cửa rồi MOVE, MIRROR, ROTATE, SCALE; đổi màu nét cửa; xóa riêng lanh tô | Cả cụm giữ nguyên hình; màu giữ; lanh tô đã xóa không tự vẽ lại |
| 2211 | Gõ **D** trong lệnh Vẽ tường, vẽ một mảng tường, đặt cửa đi, cửa sổ, hốc lên đó; bấm một cửa, đổi rộng | Ô cửa đúng cỡ, cửa đi đứng trên sàn, cửa sổ cao 900; đổi rộng thì nở đều hai bên |
| 2212 | Đang Đặt cửa gõ **C**, **D**, **M** | Đổi hình ngay trong lệnh; M về đặt cửa trên mặt bằng như cũ |
| 2213 | (Thân cửa một khối, 25/12 — người máy đã thử bằng `than-cua`, `than-cua-2`, `mau-cua-mat-cat`, `mau-cua-mat-cat-2`) Trên mặt cắt, MOVE / COPY / DEL / kéo tay nắm mà chỉ bấm vào **kính** hoặc cánh cửa | Cả cửa đi, chép, xóa; tường chỗ cũ liền, chỗ mới hở; Ctrl+Z một lần |
| 2214 | Dời riêng thân cửa ngang 50 trong bề dày tường; rồi bấm ba nút **Sát mặt trái · Giữa · Sát mặt phải** trên bảng nhỏ | Ô đứng yên, thân lệch đúng 50; bấm nút thì thân về đúng chỗ đó |
| 2215 | Bấm cửa S1 trên **mặt bằng**, bấm ô mẫu **Mặt cắt**, quét nét mẫu của bạn. Đặt cửa S1, gõ **C**: rê hai bên tường, bấm **V**, bấm **F** | Cửa S1 đang có trên mặt cắt đổi theo mẫu ngay. Mẫu quay theo phía con trỏ; V đổi phía mở, F đổi chỗ trong tường |
| 2216 | Bấm đúp cửa có mẫu trên mặt cắt để mở block, thêm một nét, đóng và lưu | Mọi cửa cùng mã trên các hình có nét mới, kể cả cửa khác cỡ |
| 2217 | Quét mẫu **Mặt đứng** cho S1, Đặt cửa S1, gõ **D**, bấm vào mảng tường; bấm nút lật; EXPLODE thân cửa | Ô cửa có đúng mẫu; lật trái – phải; EXPLODE thì mẫu thành nét thường, ô còn |
| 2218 | Bấm **Chỉ trần**, gõ **C**, rê vào giữa một phòng trên mặt cắt rồi bấm một lần; bấm tiếp phòng bên cạnh, Enter | Hình tạm là cả dải từ mặt vữa này sang mặt vữa kia, bấm là xong; mỗi phòng một dải; bấm lại phòng đã có thì không vẽ trùng; Ctrl+Z một lần lùi cả lệnh |
| 2219 | Chỉ trần trên mặt cắt: rê sát tường (hoặc vào giữa bề dày tường), bấm; bấm một góc gấp; bấm vào tường đối diện, Enter | Biên dạng tự quay vào phòng; điểm cuối tự nằm ở mặt vữa, không lấn vào tường; U lùi từng dải |
| 2220 | Bấm **Len tường**, gõ **D**, bấm vào một mảng tường có cửa đi; gạt **Liền** rồi bấm lại ở mảng khác; bấm Chỉ trần trên mảng đó | Len là hai khúc dừng đúng hai má cửa; Liền thì chạy suốt; chỉ trần chạy suốt trên cửa |
| 2221 | Trong lệnh Len hoặc khi chọn một dải đã vẽ: bấm nửa trái, nửa phải của hình dải trên bảng nhỏ | Đầu đó đổi cắt → thấy → cụt, hình trên bảng và nét trên bản vẽ đổi ngay; lần vẽ sau vẫn nhớ |
| 2222 | (Đồ trên mặt cắt / mặt đứng, 25/12 — người máy đã thử bằng `do-mat-cat`, `do-mat-dung`, `sua-do-mat-cat`, `sua-do-mat-cat-2`) Đang vẽ mặt cắt (đã gõ **C**), bấm hình cái giường dưới nút Đặt đồ, rê vào một phòng trên mặt cắt rồi bấm; bấm **TD1**, đặt hai bên giường | Giường đứng đúng mặt sàn, hút giữa phòng; tab áp sát hai bên giường; bấm lại đúng chỗ thì không vẽ trùng; Ctrl+Z một lần lùi cả lệnh |
| 2223 | Trong lệnh Đặt đồ trên mặt cắt: bấm **R**, rê sang nửa trái rồi nửa phải của phòng; bấm **F**; bấm ba ô hình ở đầu bảng nhỏ | R đổi sang mặt bên, lưng tự quay vào tường gần hơn và áp sát tường; F quay ngược; ô **Bằng** thì sang mặt bằng ngay trong lệnh, ô **Đứng** thì quay lại mặt cắt |
| 2224 | Đặt tủ bếp trên (**TB2**) thẳng trên tủ bếp dưới; rê giường rồi bấm **Tab** đi hết bốn ô, gõ số | Tủ trên treo đúng cách sàn 1500, thẳng tim tủ dưới; Tab đi trái → rộng → phải → cách sàn, món đứng đúng số vừa gõ |
| 2225 | Đang vẽ mặt đứng (đã gõ **D**), đặt tủ áo cạnh cửa đi; bấm **S**, kéo khung quanh một hình tủ có sẵn trên mặt đứng | Tủ dừng sát má cửa; hình vừa quét thành món mới, đúng hình đó là mặt đứng của món |
| 2226 | Bấm một món trên mặt cắt: đổi rộng, cao, cách sàn, bấm ô **Bên**; MOVE bằng lệnh AutoCAD; kéo tay nắm giữa sang phòng khác; bấm **Áp cho N món** | Cạnh đang chạm tường, sàn đứng yên; MOVE thì đứng đúng chỗ thả, bảng ghi cách sàn thật; kéo tay nắm giữa hơi lệch lên xuống thì món vẫn đứng đúng sàn; các hình cùng món đổi theo, hình nào giữ mặt nấy |
| 2227 | Đặt vài món trên mặt bằng rồi đặt cùng món đó trên mặt cắt, mở Bảng đồ nội thất | Bảng chỉ đếm món ở mặt bằng |
| 2228 | (Trần trên mặt cắt / mặt đứng, 25/12 — người máy đã thử bằng `tran-mat-cat`, `-2`, `tran-mat-dung`, `sua-tran-mat-cat`, `-2` … `-5`) Bấm **Giật cấp**, gõ **C**, bấm một lần vào giữa phòng trên mặt cắt | Cả tấm trần từ mặt tường này sang mặt tường kia, có gờ hắt, đèn LED, khung xương, ty treo tới đáy sàn |
| 2229 | Vẫn trong lệnh: bấm ô **Khe rèm** trên bảng nhỏ, bấm gần một bên tường của phòng vừa vẽ; bấm ô **Khe LED**, bấm giữa phần trần thấp; Enter; Ctrl+Z | Khe rèm, khe LED thêm vào chính trần đó, không chọc vào sàn; Ctrl+Z một lần lùi cả lệnh |
| 2230 | Vẽ trần ở phòng khác: bấm **F**, bấm **R**, bấm **Tab** gõ số; vẽ lại lần nữa | F tắt / bật gờ hắt, R đổi giữa cao ↔ giữa thấp, hình tạm đổi ngay; lần sau nhớ đúng lựa chọn đó |
| 2231 | Bấm chọn một trần đã vẽ: gõ rộng, cao bậc, cao trần ngay trên hình; gõ 0 vào một số; bấm các ô hình; mở **NÂNG CAO** | Trần đổi ngay, hai đầu đứng yên; gõ 0 là bỏ khoảng đó; bấm ô hình là thêm / bỏ khe; NÂNG CAO có hình phóng to máng, gõ rộng máng, cao gờ, dày tấm |
| 2232 | Kéo tay nắm một mép trần; STRETCH đầu trần; dời, chép, lật, xoay cả trần bằng lệnh AutoCAD | Tấm trần vẫn dày đều, khung xương, đèn, ty treo theo đúng chỗ mới; bảng nhỏ ghi số mới |
| 2233 | STRETCH cả một đầu trần phẳng lên 100–200; thêm một đỉnh vào nét trần; rê vào tay nắm giữa cạnh, chọn **Convert to Arc** để uốn cong; rồi bấm một ô hình trên bảng nhỏ | Thành trần dốc, trần vòm, giữ đúng hình bạn sửa; khung xương dốc theo, cong theo, ty treo vẫn tới đáy sàn; bảng ghi "hình tự do"; bấm ô hình là dựng lại hình đó ngay tại chỗ |
| 2234 | Bấm **Khe LED**, gõ **D**, bấm vào một mảng tường; bấm lại nút đó, gõ **M** | Mặt đứng có trần từ mép này sang mép kia; mặt bằng vẫn là cách vẽ cũ trên bộ triển khai phòng |
| 2235 | Trên mặt cắt, vẽ sẵn bằng lệnh AutoCAD một LINE xiên ở phòng này, một ARC ở phòng kia, đều từ mặt tường này sang mặt tường kia; bấm **Giật cấp**, gõ **N**, bấm hai nét đó, Enter; làm lại rồi gõ **U** | Nét xiên thành trần dốc, nét cong thành trần vòm, dày đều, đủ khung xương, ty treo tới đáy sàn; U trả lại đúng nét đã vẽ |
| 2236 | Vẽ một lưới trục nhanh, rồi bằng lệnh AutoCAD: dời, xoay, lật, phóng cả lưới; dời, xoay riêng một trục; STRETCH một đầu trục | Hình đứng đúng như bạn vừa sửa, không nhảy về; Ctrl+Z một lần là về như trước; chữ trong bóng luôn đọc xuôi |
| 2237 | Kéo một bóng tên trục ra chỗ khác, xoay hoặc phóng nó; rồi dời trục đó | Bóng nằm đúng chỗ vừa thả, đúng cỡ; trục dời thì bóng đi theo, vẫn lệch như bạn đã đặt |
| 2238 | Xóa một bóng; dời trục đó; gõ OOPS. Xóa cả lưới rồi OOPS | Bóng đã xóa không tự hiện lại; OOPS thì về đủ, đúng tên trục |
| 2239 | BREAK (hoặc TRIM) một nét trục thành hai khúc; bấm chọn một khúc, kéo tay nắm; xóa khúc ngoài cùng; OOPS | Vẫn là một trục: bảng nhỏ ghi một tên, kéo thì cả hai khúc cùng đi, có thêm tay nắm ở chỗ cắt; xóa khúc ngoài thì trục ngắn lại, bóng về đầu còn lại; OOPS trả về |
| 2240 | Đổi màu, đổi layer một nét trục, một bóng; rồi dời trục, đổi đoạn thò | Màu, layer bạn đặt còn nguyên |
| 2241 | COPY cả lưới sang bên cạnh; COPY một trục; COPY riêng một bóng; cắt rồi dán lưới sang bản vẽ khác | Lưới chép là lưới riêng, sửa được; trục chép thành trục mới, tự có tên; bóng chép là block thường; lưới dán vẫn sửa được |
| 2242 | Đóng khối "Hệ trục" của một tầng; xoay, lật, phóng, dời cả khối; EXPLODE khối | Khối đứng đúng như vừa sửa, tường và cột đứng yên; EXPLODE xong từng trục vẫn chọn, sửa được, không có nét trùng |
| 2243 | Vẽ lưới có trục sát nhau (khoảng 600): bóng được đẩy ra xa, có đường gãy. Kéo đường gãy, dời trục, phóng cả lưới; khóa layer trục và layer ký hiệu rồi dời một bóng | Đường gãy giữ hình bạn kéo và đi theo trục; phóng to thì to theo; layer khóa vẫn chạy, không báo lỗi |
| 2244 | Trục cos: TRIM một nét; BREAK giữa một nét; EXPLODE một nét; xóa ký hiệu rồi dời nét; xóa nét rồi OOPS | Chỉ nét đó đổi, các nét khác đứng yên; ký hiệu ở đúng chỗ, ký hiệu đã xóa không hiện lại; OOPS về đủ |
| 2245 | Trục cos: chọn cả bộ (nét + ký hiệu) rồi MIRROR, ROTATE, SCALE 1.5; bấm một nét đổi Tỷ lệ, đổi Mẫu; COPY một nét lên một tầng | Ký hiệu ở đúng đầu, đúng cỡ như vừa sửa, số cos giữ nguyên; Tỷ lệ ăn cả bộ, chữ không bị ngược; nét chép có số cos đúng theo khoảng đã phóng |
| 2246 | Vẽ một phòng có cửa, có tên phòng. Bằng lệnh AutoCAD: dời, xoay, lật, phóng, chép cả phòng; rồi chỉ dời hoặc xoay riêng nét tường | Hình đứng đúng chỗ bạn vừa để; cửa, hatch, tên phòng đi theo; không có nét chồng; Ctrl+Z một lần là về như trước |
| 2247 | STRETCH một bên phòng; kéo một góc tường bằng tay nắm; STRETCH qua một má cửa; dời khúc tường ngắn giữa hai cửa | Tường theo đúng chỗ kéo, góc vẫn liền; cửa rộng hẹp theo hai má; hatch phủ đúng tường |
| 2248 | EXPLODE nét tường; EXPLODE hoặc đóng block một cửa; BREAK một nét tường rồi JOIN lại | Nét nằm nguyên chỗ, thành nét của bạn, không có tường vẽ chồng lên; cửa còn lại đứng nguyên chỗ; chỗ cắt hở tới khi bạn nối lại |
| 2249 | Hai phòng chung vách: bấm vào vách rồi Delete; gõ OOPS; gõ E, rê chuột ngang qua vài tường khác rồi mới bấm vách, Enter; gõ OOPS; quét xóa cả phòng rồi OOPS; phóng gần, bấm một nét gạch của mẫu tô, Delete, rồi xóa một cửa | Chỉ vách đó mất, hai phòng bên vẫn đúng hình; OOPS về đủ tường, cửa, hatch, đúng màu cũ; xóa cửa sau khi xóa mẫu tô thì chỉ cửa mất, tường không mất theo |
| 2250 | Đổi màu, layer nét tường; đổi mẫu, tỷ lệ hatch; đặt một dim bám góc tường, gom GROUP; rồi kéo tường, bấm ⟳ | Màu, layer, mẫu hatch bạn đặt còn nguyên; dim vẫn bám đúng góc; nhóm vẫn đủ món |
| 2251 | Chép một phòng đè một phần lên phòng cũ; xoay chép, phóng chép cả phòng | Bản chép là tường mới, sửa được; phòng cũ đứng yên |
| 2252 | Khóa (LAYLCK) hoặc đóng băng layer hatch, layer cửa rồi kéo tường, dời cửa; mở khóa | Tường, cửa sửa bình thường, không báo lỗi; hatch theo kịp tường |
| 2253 | Tên phòng: dời, xoay, phóng, đổi màu; xóa mốc cos của phòng; rồi dời tên lần nữa | Tên đứng đúng chỗ vừa để, dời trong phòng không đổi diện tích; mốc cos đi theo tên, đã xóa thì không tự hiện lại |
| 2254 | Kéo tên phòng sang một phòng chưa có tên; chép tên sang phòng bên cạnh; cắt rồi dán tên; xóa tên rồi OOPS | Tên nhận phòng mới, diện tích đổi theo; bản chép là phòng mới; OOPS về đủ tên và mốc cos |
| 2255 | Kéo tường, xóa vách, vẽ thêm vách ở phòng đã có tên | Diện tích hai phòng bên cạnh đổi ngay, không phải bấm ⟳; Ctrl+Z một lần về cả tường lẫn diện tích |
| 2256 | Phòng tường có trát (T110), hai cửa: dời riêng một nét trát ra ngoài; Ctrl+Z; quét xóa một nét trát rồi OOPS; STRETCH xiên một góc má cửa | Nét trát nằm đúng chỗ vừa để và là nét của bạn, tường đó thôi trát, nét trát kia đứng yên; OOPS về đủ, không có nét trùng; góc xiên đúng như vừa kéo |
| 2257 | Chép một phòng đặt sát phòng cũ cho hai vách trùng khít (hoặc vẽ phòng bên bằng cách bấm theo mép vách); đặt một cửa vào vách đó; kéo vách | Vách chỉ có một nét, một hatch; cửa thông cả hai phòng; kéo vách thì cả hai phòng theo |
| 2258 | Tiếp 2257: bấm tường ngoài của một phòng rồi Delete; gõ OOPS; bấm **Chép tường**, chọn một phòng, đặt ra chỗ trống | Phòng còn lại đủ bốn mặt, còn cửa ở vách; OOPS về đủ hai phòng, không nét trùng; bản chép đủ bốn mặt, có cả cửa |
| 2259 | Tiếp 2257: bấm chọn một phòng, bấm **Tab**, gõ số, Enter: lần lượt cạnh dưới, rồi vách giữa | Chỉ cạnh đó dời, phòng bên đứng yên; dời vách giữa thì cả hai phòng theo, cửa đi thẳng cùng vách |
| 2260 | Chép một phòng đè chéo lên phòng cũ. Rồi bấm một tường, bỏ chọn ô **Trim giao: Tự động** trên bảng nhỏ, chép đè lần nữa | Đang bật: hai phòng liền một đường bao, không có nét nằm trong thân tường. Đang tắt: mỗi phòng giữ nguyên nét và hatch của nó |
| 2261 | Nhà có vách ngăn: BREAK một khúc nét ngoài (hoặc kéo riêng một góc, xóa nét trong); rồi thêm cửa ở tường khác, bấm ⟳ | Chỗ bạn cắt, kéo, xóa còn nguyên; tường khác đổi bình thường, không có nét trùng |
| 2262 | STRETCH xiên một góc má cửa; làm lại với cả hai má; làm lại, kéo góc má vào trong lỗ cửa | Hình đúng như vừa kéo. Một má: cửa vẫn nằm trong tường. Hai má hoặc lấn vào cửa: cửa đứng riêng, nguyên chỗ, vẫn là cửa |
| 2263 | Đổi màu một cửa, chuyển nó sang layer của bạn. Rồi kéo tường có cửa, đổi rộng cửa trên bảng nhỏ, kéo cửa ra khỏi tường rồi kéo lại, chép cả phòng, bấm ⟳ | Cửa giữ màu và layer của bạn ở mọi bước, bản chép cũng vậy; bấm Properties thấy vẫn đúng khối đó |
| 2264 | (Cột, dầm, sàn sửa tự do, 26/12 — người máy đã thử bằng `tu-do-cau-kien`, `-2`, `-3`, `-4`) Vẽ một phòng, đặt một cột vào giữa tường. Bằng lệnh AutoCAD: dời, chép, xóa cột, gõ OOPS | Tường chừa chỗ mới, liền lại chỗ cũ ngay, không phải bấm ⟳; mỗi thao tác một lần Ctrl+Z |
| 2265 | Zoom gần, bấm chọn cột, kéo một trong bốn ô ở giữa cạnh; làm lại, bắt vào một điểm có sẵn; làm lại, gõ số | Chỉ mặt đó dời, mặt đối diện đứng yên, tường chừa theo. Rê tự do thì cỡ tròn 10; bắt điểm, gõ số thì đúng số đó. Bảng nhỏ ghi kiểu theo cỡ mới |
| 2266 | EXPLODE cột nằm trong tường, bấm ⟳; xóa nét cột, bấm ⟳ lần nữa | Nét cột thành của bạn, tường vẫn chừa đúng chỗ, không có nét chạy xuyên qua; xóa nét cột rồi thì tường liền |
| 2267 | Hai dầm chữ T: xóa dầm nhánh, gõ OOPS; kéo một đầu dầm chính; dời dầm nhánh | Dầm chính liền lại rồi cắt lại đúng chỗ; đầu dầm kia đứng yên |
| 2268 | Bấm chọn một sàn: kéo một góc, giữa một cạnh, nhãn; STRETCH một phần sàn; bấm ESC giữa chừng | Đúng chỗ đó đi theo, diện tích trên bảng nhỏ đổi; ESC thì sàn như cũ, không còn nét tạm |
| 2269 | Vẽ một polyline kín có cạnh cong, bấm **Tạo sàn**, gõ **P**, chọn nó; kéo một góc sàn, bấm ⟳ | Cạnh cong vẫn là cung tròn |
| 2270 | Đổi màu, layer cột, dầm, sàn; sửa chữ nhãn sàn; mở khối dầm vẽ thêm một nét; rồi dời, bấm ⟳ | Màu, layer, chữ, nét bạn thêm còn nguyên |
| 2271 | Gõ **X1** tách một phòng thành bốn tường, dời cửa từ tường này sang tường đối diện, chọn cả bốn tường, gõ **J1** | Về lại một phòng kín, cửa nằm ở chỗ mới |
| 2272 | Phòng đã tách bằng **X1**: bấm lần lượt hai tường liền nhau rồi Delete; Ctrl+Z; quét khung chạm một góc phòng rồi Delete; Ctrl+Z; phóng gần, bấm vào mẫu tô trong thân một tường rồi Delete; Ctrl+Z; bấm một tường, gõ **J1**, bấm lần lượt ba tường kia, Enter; gom cả phòng vào một nhóm (GROUP), bấm một tường, Delete | Bảng nhỏ ghi đúng số tường bạn chỉ, tim của đúng các tường đó sáng cam; Delete chỉ mất đúng các tường đó, mẫu tô các tường còn lại không đổi; J1 ra lại một phòng; phòng trong nhóm thì mất cả nhóm |
| 2273 | (Khối Tường, khối Vật dụng đang đóng, 26/12 — người máy đã thử bằng `tu-do-khoi`, `-2`, `-3`) Mặt bằng có lưới trục, phòng có cửa, cột, giường: bấm **Đóng block tầng**. MOVE khối Tường xuống 6 m, bấm khối → **Sửa** (mở ra); Ctrl+Z; làm lại với ROTATE 30°, MIRROR, SCALE 1.5 | Khối nằm đúng chỗ vừa để. Mở ra: tường, cửa, cột đúng chỗ đang thấy, không thêm cửa; ⟳ không đổi gì; giường đứng yên. Một lần Ctrl+Z là về |
| 2274 | EXPLODE khối Tường; bấm một tường rồi Delete; dời cửa sang chỗ khác | Tường, cửa vẫn là của tool: chỉ tường đã bấm mất, cửa đi tới đâu tường mở lỗ tới đó |
| 2275 | Có bảng thống kê tường: xóa khối Tường, rồi gõ OOPS | Bảng về 0 rồi đếm lại đủ, không phải bấm cập nhật |
| 2276 | Có bộ triển khai phòng: dời, xoay 90°, MIRROR cả mặt bằng (quét chọn hết mặt bằng, không chọn bộ) | Hình trong bộ vẫn đúng phòng, đứng yên tại chỗ; xoay thì hình trong bộ vẫn thẳng; lật thì hình lật theo, không lộn ngược |
| 2277 | Lưới có trục cung: kéo một đầu trục cung bằng tay, rồi ROTATE cả lưới, bấm ⟳ | Đầu trục cung vẫn ở đúng chỗ đã kéo |
| 2278 | (Chỉ trần, len sửa tự do, 26/12 — người máy đã thử bằng `tu-do-chi-tran`, `-2`, `-3`, `tu-do-chi-mat-cat`) Phòng có chỉ trần: bấm vào một nét gân bất kỳ, Delete; Ctrl+Z; bấm lại, MOVE; Ctrl+Z | Cả dải sáng lên, bảng nhỏ của chỉ hiện ra, tay nắm chỉ ở mép. Delete, MOVE làm trên cả dải, không sót nét. Một lần Ctrl+Z là về |
| 2279 | Quét chọn cả phòng có chỉ trần: MIRROR, ROTATE 30°, SCALE 1.5 | Chỉ trần vẫn sát mặt tường, gân đúng bên; phóng 1.5 thì bảng nhỏ ghi 90 × 120 |
| 2280 | Bấm chỉ trần, kéo tay nắm một góc, Ctrl+Z một lần; TRIM bỏ một khúc giữa của cả dải rồi dời một bên; BREAK một dải tại một điểm, bấm cả hai dải, gõ JOIN | Các nét theo góc vừa kéo; một lần Ctrl+Z là về. Cắt xong là hai dải, đầu cắt đúng chỗ, dải nào dời riêng dải đó. JOIN xong lại là một dải, không sót nét giữa |
| 2281 | Quét khung trúng một gân rồi Delete; đổi Rộng chỉ trên bảng nhỏ; gạt [Gân \| Viền] hai lần; quét ngang giữa dải (trúng cả mép) rồi Delete | Gân đã xóa không hiện lại; gạt hai lần thì đủ gân; quét trúng mép thì cả dải đi, không sót nét góc |
| 2282 | Chỉ trần trên mặt cắt có nét tường thấy phía sau: MOVE cả dải xuống, ROTATE 30°, xóa dải, OOPS | Dải giữ đúng chỗ, đúng góc vừa để; nét tường phía sau hiện lại đủ dài khi dải đi, bị che khi dải về |
| 2283 | Bấm một tường, kéo tay nắm góc nhà sang chỗ khác, kéo thêm lần nữa, rồi Ctrl+Z từng lần | Mỗi lần Ctrl+Z lùi đúng một lần kéo |
| 2284 | (Tag tường, tên bản vẽ, ký hiệu cos sửa tự do, 26/12 — người máy đã thử bằng `tu-do-tag-tuong`, `-2`, `-3`, `-4`, `tu-do-ten-cos`, `-2`) Bấm Tag tường vào mặt bằng; dời và xoay một tag, gõ chữ khác vào một tag, xóa một tag; bấm ⟳ hai lần | Tag đã dời, xoay, gõ chữ ở nguyên như vậy; tag đã xóa không hiện lại; tag chưa đụng vẫn đúng giữa tường. Bấm Tag tường lần nữa thì tag đã xóa hiện lại |
| 2285 | Đổi kiểu tường T100 sang T200; chép thêm một tag đặt cạnh cùng tường ấy; MIRROR một tag; đổi màu một tag; ⟳ | Tag tự động đổi chữ T200, lùi theo mặt tường; chữ gõ tay giữ; tag chép thêm vẫn còn; tag lật chữ đọc xuôi; đổi màu thì cả khung lẫn chữ đổi |
| 2286 | Tách tường, cắt ngang một tường, xóa một tường; lật rồi chép cả mặt bằng; đóng khối tầng rồi mở ra; xóa lưới rồi vẽ lại đúng chỗ; mỗi việc bấm ⟳ một lần | Tường nào đúng tag tường nấy, tag của tường đã xóa đi theo; bản chép giữ chỗ và chữ đã sửa; không lúc nào có hai tag chồng nhau |
| 2287 | Ký hiệu cos trên mặt bằng: SCALE 1,5 lần, MIRROR, dời ra ngoài mặt bằng; bấm đúp gõ cos dài hơn, ngắn hơn; ⟳ | Cỡ, chiều lật, chỗ đặt giữ nguyên; chữ luôn đọc xuôi; nét ngang dài ngắn theo chữ |
| 2288 | Dời và xoay tên bản vẽ dưới mặt bằng, ⟳; dời riêng lưới trục; dời cả mặt bằng; Ctrl+Z từng lần | Tên ở đúng chỗ vừa đặt; lưới dời thì tên đi theo, giữ đúng khoảng đã đặt, không nhảy về giữa; dời cả mặt bằng thì tên chỉ dời một lần |
| 2289 | Mở khối ký hiệu cos (BEDIT) vẽ thêm một vòng tròn, lưu; gõ số cos khác; gõ TL 1:100 vào tên bản vẽ đang 1:50 | Vòng tròn còn nguyên, chữ đổi; cả tầng sang 1:100, ký hiệu cos phóng theo, tên đặt tay ở yên chỗ |
| 2290 | Vẽ vài bức tường, đặt mặt bằng tầng 1 rồi mới mở bảng Tầng & cao độ: gõ cos tầng 1, cao các tầng khác đi, bấm Tạo tầng, Lưu | Tên bản vẽ vẫn là MẶT BẰNG TẦNG 1, ký hiệu cos đổi số theo; tường, cửa vẫn thuộc tầng 1; không có chữ "TẦNG ĐÃ XÓA" |
| 2291 | (Bảng thống kê sửa tự do, 26/12 — người máy đã thử bằng `tu-do-bang`, `-2`, `-3`, `-4`) Đặt bảng thống kê tường. Kéo rộng cột MÔ TẢ, kéo cao một hàng, đổi cỡ chữ và màu vài ô; bấm vào một ô, dùng ribbon Table Cell chèn một hàng, một cột rồi gõ ghi chú. Vẽ thêm tường kiểu khác | Bảng thêm dòng kiểu mới, giống dáng các dòng kia; hàng, cột ghi chú, cỡ, màu của bạn còn nguyên |
| 2292 | Bấm vào nét kẻ của bảng | Bảng nhỏ hiện hình thu nhỏ của chính bảng đó. Bấm mắt trên một cột hay bên trái một dòng là ẩn, bấm lại là hiện đúng chỗ cũ; dòng TỔNG tính theo các dòng đang thấy; một lần Ctrl+Z là về |
| 2293 | Gõ số khác vào ô SL, sửa tiêu đề, sửa đầu cột; chèn một hàng rồi gõ số vào cột SL, DÀI; sửa một tường | Chữ bạn gõ còn nguyên, dòng lệnh báo ngắn; dòng TỔNG cộng đúng các số đang thấy, cả số bạn gõ; trên bảng nhỏ các ô đó màu cam, bấm vào là về chữ của tool |
| 2294 | Bảng phòng: gõ tên phòng, số phòng, sàn ngay trong ô; xóa trắng ô tên | Tên phòng trên mặt bằng đổi theo; ô xóa trắng thì để trống, phòng vẫn giữ tên, dòng lệnh báo |
| 2295 | Chép bảng, SCALE 2 lần, xoay, lật; vẽ thêm tường; EXPLODE một bản | Mọi bảng ở yên chỗ, đúng cỡ, cùng thêm dòng; bản đã nổ là nét và chữ thường, tool không vẽ lại |
| 2296 | Mở bản vẽ cũ có bảng thống kê, sửa một tường | Nét trong bảng mảnh lại, chỉ khung ngoài, đầu cột, dòng TỔNG đậm; chữ lùi khỏi nét kẻ; chỗ đặt và rộng cột như cũ |
| 2297 | (Người máy đã thử bằng `tu-do-bang-5`, `-6`) Bảng chỉ trần: gõ đơn giá, mã NCC vào ô. Bảng tường: chèn một hàng ở dưới dòng cuối, một cột bên phải cột cuối; gộp vài ô rồi tách ra; tự tay xóa cột đầu | Mọi chỉ của dòng đó nhận giá, THÀNH TIỀN và TỔNG tự tính; giữa bảng không có vạch đậm, khung ngoài vẫn đậm; ô tách ra có chữ lại |
| 2298 | (Người máy đã thử bằng `tu-do-bang-7`) Bảng phòng: gộp SÀN–TRẦN của một phòng, gộp COS của hai phòng, gộp ba ô đầu dòng TỔNG. Đổi số phòng cho hai dòng đổi chỗ; thêm một phòng; bấm mắt ẩn cột TƯỜNG rồi hiện lại | Ô gộp đi theo dòng của nó, chữ TỔNG vẫn còn; dòng chen vào giữa mà khác chữ thì ô gộp tự tách, ô nào cũng có chữ |
| 2299 | (Mặt cắt có tường, 26/12 — người máy đã thử bằng `mat-cat-tuong`) Mở bản vẽ cũ có mặt cắt hoặc mặt đứng công trình, bấm ⟳ | Mặt cắt có tường bị cắt tô đặc và tường phía sau; mặt đứng có tường, ô cửa, đủ nét hai góc nhà, một nét đậm ở chân |
| 2300 | Vẽ một phòng bằng bốn bức tường rời (hoặc chọn phòng rồi bấm Tách tường), tạo mặt cắt và mặt đứng; kéo dài phòng rồi bấm ⟳ | Góc nhà kín, không có vạch thừa ở bề dày tường; hình rộng theo phòng |
| 2301 | Dựng 3D của bản vẽ đó | Có đủ tường, góc nhà kín, ô cửa khoét đúng chỗ |
| 2302 | (Đường cắt, vùng trích là tay cầm của hình, 27/12 — người máy đã thử bằng `tu-do-mat-cat`, `-2` … `-6`, `tu-do-trich-doan`) Có một mặt cắt: dời đường cắt sang chỗ khác trong nhà, lật nó (MIRROR), xoay 90°; Ctrl+Z từng lần | Mặt cắt vẽ lại ngay sau mỗi lệnh, khung đứng yên; lật thì nhìn phía kia; mỗi lần Ctrl+Z lùi cả đường cắt lẫn hình |
| 2303 | Bấm đường cắt, kéo tay nắm ở một đầu cho dài ra, chếch đi; kéo tay nắm giữa. Đường cắt gãy: kéo tay nắm giữa đoạn đứng; STRETCH một đầu | Khung dài ra đúng phía vừa kéo, tường trong hình đứng yên trên giấy; chữ, mũi tên không méo; chỗ gãy trượt mà các đoạn vẫn vuông |
| 2304 | Bấm khung vùng trích: kéo một góc, kéo một cạnh; rồi dời cả khung | Trích đoạn lấy đúng vùng mới, khung dài ra phía vừa kéo, hình đang có đứng yên; dời thì hình là chỗ mới |
| 2305 | Bấm đúp chữ A ở một đầu đường cắt, gõ B; bấm đúp chữ TĐ1 ở vùng trích, gõ TĐ5 | Hai đầu đường cắt và tên mặt cắt cùng thành B; tên trích đoạn đổi theo |
| 2306 | Chép cả đường cắt lẫn khung mặt cắt sang chỗ khác, dời đường cắt mới; chép riêng khung rồi dời đường cắt | Cặp mới riêng, hình cũ không đổi; chép riêng khung thì cả hai hình cùng đổi |
| 2307 | Mở khối khung mặt cắt (BEDIT): vẽ thêm một nét, xóa một vạch cos, tô màu một nét tường, lưu. Kéo dài đường cắt, kéo dài phòng, bấm ⟳ | Nét thêm còn, nét xóa không hiện lại, nét tô màu dài theo tường mà vẫn giữ màu |
| 2308 | Dời, xoay, phóng, lật riêng khung mặt cắt; đổi màu, layer của đường cắt và khung; ⟳; dời đường cắt | Khung đứng đúng như vừa để, màu và layer giữ; hình vẫn vẽ lại theo đường cắt |
| 2309 | Kéo đường cắt ra hẳn ngoài nhà rồi kéo về. Chọn cả bản vẽ: dời, xoay, lật, phóng 2 lần, chép | Ra chỗ trống thì hình giữ nguyên, dòng lệnh báo, kéo về là vẽ lại. Cả bản vẽ đổi thì chữ không ngược, hình không to gấp đôi, bản chép là cặp riêng |
| 2310 | (Bảng nhỏ "Khung nhìn", 27/12 — người máy đã thử bằng `bang-khung-nhin`, `-2` … `-5`) Vẽ một mặt cắt | Không hỏi tên, tự ra A-A; vẽ xong bảng nhỏ mở sẵn, có hình đường cắt đúng hướng, đúng phía nhìn |
| 2311 | Trên hình trong bảng: bấm chữ A gõ B, bấm số 6000 gõ 8000; bấm tỷ lệ 100; tắt Dim, tắt vạch cos; bấm Lật hướng nhìn; Ctrl+Z từng lần | Mỗi lần một Ctrl+Z; đường cắt và mặt cắt đổi ngay, bảng ở yên chỗ |
| 2312 | Bấm nút Đến mặt cắt, rồi Đến đường cắt; bấm nút xóa, Ctrl+Z | Màn hình nhảy tới hình rồi về lại đường cắt, bảng đi theo; xóa là mất cả đường cắt lẫn hình, Ctrl+Z có lại cả hai |
| 2313 | Vẽ mặt cắt thứ hai, đổi tỷ lệ trên bảng rồi rê lên nút Áp cho 1 mặt cắt khác, bấm; bấm chọn cả hai đường cắt, đổi tỷ lệ | Rê lên thì mặt cắt sắp đổi viền vàng; bấm mới đổi. Chọn cả hai thì bảng còn tỷ lệ và bốn nút bật tắt, đổi là đổi cả hai |
| 2314 | Xóa riêng khung mặt cắt rồi bấm đường cắt; làm lại, lần này xóa riêng đường cắt rồi bấm khung | Bảng có nút Vẽ mặt cắt (bấm chỗ đặt) và Vẽ lại đường cắt (đúng chỗ cũ, không hỏi); sau đó dời đường cắt thì hình theo |
| 2315 | ▸ Nâng cao: gõ tên riêng; xóa trắng ô tên; mở khối khung vẽ thêm một nét rồi bấm Vẽ lại từ đầu | Tên dưới hình đổi, xóa trắng thì về tên tự đặt; nét vẽ thêm mất, hình như mới |
| 2316 | Vẽ trích đoạn; trên bảng gõ rộng, cao, tên, bấm tỷ lệ 1/20. Vẽ mặt đứng, xem bảng | Vùng trích và trích đoạn đổi theo, tâm vùng đứng yên; trích đoạn đầu tiên ra tỷ lệ chẵn; mặt đứng cũng có bảng như mặt cắt |
| 2328 | (Nút nét mảnh, bỏ hàng Bằng · Cắt · Đứng, 28/12 — người máy đã thử bằng `tab-cong-cu` và mọi kịch bản vẽ trên mặt cắt, mặt đứng) Mở palette, tab **Vẽ** | Tám nhóm: Tường, Cửa, Kết cấu, Nội thất, Sàn, Trần, Chuẩn hóa, Sửa; đầu tab không còn ba nút Bằng · Cắt · Đứng; dưới nút không còn hàng kiểu T110, D1… |
| 2329 | Bấm **Vẽ tường**, gõ **C** Space, bấm một điểm; Esc; bấm **Vẽ dầm**; gõ **M** Space | Tường mặt cắt; dầm tiếp trên mặt cắt; M thì về dầm mặt bằng. Đầu tab ghi đúng hình đang vẽ |
| 2330 | Đang ở mặt cắt thì đóng AutoCAD, mở lại, bấm **Vẽ tường** | Vẽ mặt bằng |
| 2331 | Bấm nút ngoài cùng bên phải ở đầu palette | Tên tab hiện dưới icon; bấm lần nữa thì ẩn; mở lại AutoCAD vẫn như lần trước |
| 2332 | Kéo palette hẹp rồi rộng, thấp rồi cao | Nút tự xuống hàng, không cụt chữ; thanh cuộn hiện ở lề phải, không đẩy nút |
| 2333 | Vẽ tường trên mặt cắt (gõ **C**): gõ 4000,1500 rồi Enter, tay vẫn đang nhích chuột (người máy đã thử bằng `go-so-rung-tay`) | Tường đứng đúng 4000, không lệch vài mm |
| 1892 | Chuột phải ô layer A_Hidden Line: ô **Độ giãn nét** (dưới Kiểu nét) gõ 0,5 Enter; mở lại menu; gõ 0 Enter | Gõ được ngay trong menu; mở lại thấy "0.5 ×"; gõ 0 → "Số không hợp lệ — giữ số cũ"; rê chuột ô thấy "giãn ×0.5" |
| 1893 | Bản vẽ có mặt cắt / mặt bằng phòng triển khai (nét khuất A_Hidden Line) + lưới trục: sau 1892 bấm Lưu bộ chuẩn rồi **Áp chuẩn** | Nét khuất tool vẽ gạch dày gấp đôi (độ giãn mỗi nét ×0,5 — Properties › Linetype scale); nét LINE bạn tự vẽ trên A_Hidden Line giữ nguyên; Ctrl+Z một lần trả lại hết |
| 1894 | Tiếp 1893: vẽ thêm (⟳ cập nhật bộ triển khai, đặt cửa mới, vẽ trục cos mới); rồi đặt lại độ giãn 1 + Áp chuẩn | Nét tool vẽ mới cũng theo hệ số 0,5 (không bị nhân hai lần sau ⟳); về 1 → mọi nét tool về độ giãn cũ |
| 1895 | Khóa layer A_Hidden Line (LAYLCK) rồi đổi độ giãn + Áp chuẩn | Không báo lỗi; nét tool trên layer khóa vẫn đổi độ giãn, layer vẫn khóa |
| 1813 | Bản vẽ có bộ triển khai phòng vẽ từ bản cũ (như T3): bấm ⟳ cập nhật bộ (hoặc dời neo 1 mm rồi đồng bộ) | Thông báo một lần "bỏ N nét sửa tay cũ (… Ctrl+Z để lấy lại)"; mặt cắt không còn nét thấy / dim cũ lệch chồng nét mới; ⟳ lần hai không báo gì thêm |
| 1814 | Mặt cắt có hàng dim người dùng tự tách (kéo grip dim tool + chép ra, vd. 5546 → 2700 · 600 · 1500 · 300 · 446,6): ⟳ | Hàng dim tách tay giữ nguyên, tool KHÔNG vẽ thêm dim 5546 đè lên; dim tổng / hàng khác vẫn đủ |
| 1815 | Kéo grip một dim tool trên mặt cắt nối sang hết dim bên cạnh (gộp hai đoạn), rồi ⟳ (hoặc đổi mô hình để bộ vẽ lại) | Dim bên cạnh KHÔNG hiện lại; dim đã kéo giữ đúng chỗ |
| 1816 | Xóa một dim (hoặc nét thấy) tool vẽ trên mặt cắt, ⟳ hai lần; lưu, đóng, mở lại, ⟳ | Thứ đã xóa không hiện lại; "Vẽ lại cả nét sửa tay" trên panel → hiện lại |
| 1817 | COPY một dim tool ra chỗ khác trong hình (có thể kéo grip thêm), ⟳; rồi COPY một dim dán trùng khít chỗ cũ (điểm gốc = điểm đích), ⟳ | Bản chép ra chỗ khác giữ nguyên (là dim của người dùng, tool không vẽ dim đè lên nó); bản dán trùng khít bị tự dọn (không còn hai dim chồng) |
| 1818 | Mặt cắt có cửa đi trên tường 200, mẫu mặt cắt cửa quét sâu 200,3 (hoặc 99,5 trên tường 100) | Khung / cánh cửa trên mặt cắt khít đúng bề dày tường, không lòi / hụt vài mm |
| 1819 | Mặt cắt qua tường đối tác vẽ lệch (hai nét cách nhau ≤ 4 mm, nét thấy song song gần nhau) | Chỉ còn MỘT nét, không có dim lẻ 1–4 mm, không có nét thấy kép |
| 1820 | Chuẩn hóa xref: bấm bước Tường trên mặt bằng có tường dày 98 / 197 / 113 | Tường ra 100 / 200 / 110; tường nối tiếp tường khác giữ mặt thẳng hàng (mặt chung không lệch); tường vùng tự do (hình chữ T, khấc) giữ hình |
| 1821 | File xref ĐÃ chuẩn hóa từ bản cũ còn tường dày lẻ / cửa lệch đầu tường 1–4 mm: bấm lại bước Tường, Enter dùng layer cũ, T Enter | Dòng lệnh hỏi "Chuẩn hóa lại: N tường dày lẻ (… → …), cửa lệch trên M tường [Vẽ/Hủy]" → Enter: tường tròn số, cửa khít đầu tường, góc nối lại; bấm lại lần nữa → không hỏi gì; Ctrl+Z một lần lùi hết |
| 1822 | Cửa xref chèn cách đầu tường 3 mm (bắt điểm lệch) → bước Cửa | Ô cửa khít đầu tường, rộng 800 / 900 tròn (không 803 / 897) |
| 913 | Ctrl+Z một lần sau khi đổi | Mặt cắt + khung về như trước |
| 914 | Bấm đúp tên mặt cắt, sửa TY_LE thành TL 1:75 | Chữ / dim / bóng trục của mặt cắt vẽ lại theo 1:75 |
| 915 | Tạo trích đoạn 1:25 trên mặt bằng tầng 1:50 | Hình phóng ×2; chữ tên, bóng trục, tag phòng trong trích đoạn cỡ NHƯ mặt bằng (không to gấp đôi); dim trục là dim AutoCAD thật kiểu M-Dim_1.50, số = kích thước thật |
| 916 | Chọn một dim trong trích đoạn, xem Properties | Kiểu dim của khung (M-Dim_1.50), Dim scale linear (DIMLFAC) = 0,5 |
| 917 | Đặt / chép một khung bản vẽ chỉ bao trích đoạn, bấm chọn khung, đổi Tỷ lệ 1:100 | Trích đoạn phóng ×4 (vẫn ghi TL 1:25), chữ / bóng / dim theo cỡ 1:100, dim kiểu M-Dim_1.100, DIMLFAC 0,25, số dim không đổi; khung đổi cỡ quanh trích đoạn |
| 918 | Bấm ⟳ rồi Ctrl+Z một lần | ⟳ giữ độ phóng; Ctrl+Z về như trước ⟳ |
| 919 | Khung có mặt bằng tầng + trích đoạn cạnh nhau: đổi Tỷ lệ khung ở bảng nhỏ | Mặt bằng đổi tỷ lệ tầng; trích đoạn trong khung tính lại độ phóng theo tỷ lệ mới (vẫn TL 1:25) |
| 920 | Trích đoạn cũ (tạo trước bản này): bấm ⟳ | Chữ / tag trong trích đoạn nhỏ lại bằng cỡ mặt bằng, trục không còn vẽ hai lần, dim thành dim AutoCAD thật |
| 921 | Bộ triển khai mỗi hình một khung: chọn khung một hình, bỏ Tự, chọn khổ nhỏ (vd. A4 1:20) mà hình không vừa | Khung đổi ĐÚNG A4 1:20 (hình tràn khung), bảng nhắc vàng "không vừa khổ … nên chọn …"; tool không tự đổi sang khổ khác |
| 922 | Bấm đúp khung tên đó, sửa Tên bản vẽ bằng tay; rồi đổi khổ / tỷ lệ ở bảng nhỏ | Đổi được ngay (không còn câu "chạy TPA_SHEET_SYNC trước"); thông báo "đã nhận chữ sửa tay trên khung tên"; tên vừa sửa giữ nguyên |
| 923 | Bấm đúp tên mặt cắt (hoặc trích đoạn), sửa TL; rồi chọn khung của nó, đổi tỷ lệ | Đổi được, thông báo "đã nhận sửa tay trên mặt cắt / trích đoạn trước khi đổi" |
| 924 | Mở file đối tác đã sửa chữ trên khung tên, bấm ⟳ (không đổi gì ở bảng nhỏ) | Tool KHÔNG tự nhận — khung đó vẫn hiện ở tab Thay đổi để bạn xem / áp |
| 925 | File cũ có khung bản vẽ: bấm ⟳ rồi chọn một khung, xem Properties | Name `TPA_KHUNG_A3N` (không còn `_25`), Scale X = tỷ lệ (vd. 25), Scale Y / Z mờ theo X; khung cỡ, chữ khung tên như cũ |
| 926 | Khung mới (Xuất bản › Khung bản vẽ, hoặc triển khai phòng) | Scale X = tỷ lệ của khung; block khung vẽ cỡ giấy |
| 927 | Sửa Scale X của một khung trong Properties (vd. 25 → 50) | Khung thành 1:50 (TY_LE đổi theo); khung của mặt bằng / bộ triển khai: hình bên trong vẽ lại theo 1:50 |
| 928 | Lệnh SCALE một khung hệ số 2 (điểm gốc bất kỳ); rồi Ctrl+Z một lần | Khung + hình theo tỷ lệ gấp đôi; Ctrl+Z về như cũ |
| 929 | Bộ triển khai có sẵn: bấm ⟳, xem mặt bằng phòng | Viền nét đứt nằm sát tường như nét đứt trên mặt bằng gốc (cùng màu / kiểu nét / bo góc); dim ở ngoài viền, bóng trục ngoài cùng; không còn viền bao ngoài cả dim |
| 930 | Phòng nằm giữa 2 trục mỗi phía | Mỗi phía 2 hàng dim: chi tiết (tường, cửa) rồi trục; không có hàng tổng trùng hàng trục |
| 931 | Bấm chọn viền nét đứt của mặt bằng phòng | Bảng nhỏ khổ / tỷ lệ của khung chứa nó hiện ra; đổi 1:50 → 1:100: viền, dim, bóng vẽ lại theo, bảng vẫn mở |
| 932 | Chọn nét đứt trên mặt bằng gốc, đổi "Cách tường" / bo góc / màu ở mini panel; rồi bấm con mắt ẩn | Viền ở mặt bằng phòng đổi theo ngay; ẩn nét đứt gốc → viền cũng ẩn |
| 933 | Tầng đã đóng block (mặt bằng phòng là bản chèn block cắt XCLIP) | Như 929–931; đường cắt trùng viền |
| 934 | Bấm ⟳, xem dim mặt bằng phòng | Đường gióng hàng dim 1 kéo tới viền, hàng 2 kéo tới hàng 1 (như dim tự động); mặt cắt: hàng đầu chạm mép hình |
| 935 | MOVE khung bản vẽ chứa mặt bằng phòng sang phải; bấm ⟳; rồi đổi tỷ lệ khung ở bảng nhỏ | Khung không nhảy về; đổi tỷ lệ xong khung vẫn lệch đúng như bạn đã dời |
| 936 | Chọn khung, kéo grip ô "Tên bản vẽ" (hoặc ô khác) của khung tên sang chỗ khác; bấm ⟳ / đổi tỷ lệ | Ô kéo được riêng; giữ chỗ bạn kéo (đổi tỷ lệ vẫn đúng chỗ trong khung tên) |
| 937 | MOVE một dim / viền / chữ trong mặt bằng phòng; bấm ⟳ | Giữ nguyên chỗ bạn dời |
| 938 | Quét chọn CẢ mặt bằng phòng (tên hình, viền, dim, bóng trục) — không chọn khung — MOVE sang chỗ khác; đợi tool tự đồng bộ, bấm ⟳ | Mặt bằng ở chỗ mới, khung bản vẽ ĐỨNG YÊN |
| 939 | Bấm ⟳, xem bóng trục mặt bằng phòng | Đầu nét trục (chỗ gắn bóng) cách hàng dim ngoài cùng ½ khoảng giữa hai hàng dim |
| 940 | MOVE cả mặt bằng phòng (gồm tên hình) sang chỗ khác | Các mặt cắt A–D ĐỨNG YÊN |
| 941 | Quét chọn nguyên một mặt cắt, MOVE sang chỗ khác; rồi sửa tường / cao trần làm bộ vẽ lại (hoặc ⟳ sau khi dời neo) | Mặt cắt vẽ lại theo mô hình mới NGAY CHỖ bạn đã dời, không nhảy về |
| 942 | ROTATE nguyên một mặt cắt; ⟳ | Mặt cắt giữ nguyên như bạn xoay (không bị tool coi là dời rồi vẽ lại thẳng) |
| 943 | Bộ triển khai mỗi hình một khung: chọn khung MẶT BẰNG, đổi tỷ lệ (vd. 1:50 → 1:100) hoặc khổ ở bảng nhỏ | Chỉ khung mặt bằng + mặt bằng đổi; khung + hình mặt cắt giữ nguyên chỗ và tỷ lệ |
| 944 | Tường có lớp vữa: bấm ⟳, xem dim mặt bằng phòng + mặt cắt | Dày tường = vữa + lõi + vữa (vd. 230), thông thủy giữa hai mặt vữa (vd. 4470) — không còn số tới mặt lõi |
| 945 | ⊢ Dim tự động trên mặt bằng gốc có tường trát | Dim tới mặt lớp vữa (chi tiết, tổng mặt ngoài) |
| 946 | Bấm ⟳, so ký hiệu hướng nhìn + tag phòng trên mặt bằng phòng với mặt bằng gốc | Giống hệt (cùng hình thoi 4 ô, cùng 3 dòng tag, cùng cỡ chữ ở cùng tỷ lệ) |
| 947 | Bấm ký hiệu hướng nhìn trên mặt bằng phòng | Hiện CÙNG mini panel như bấm ký hiệu trên mặt bằng gốc, có thêm nút gạt [Đồng bộ \| Riêng] dưới ô Mẫu |
| 948 | Trên ký hiệu của mặt bằng phòng: sửa chữ A thành A1 (bấm đúp); hoặc đổi Mẫu ở mini panel (đang Đồng bộ) | Mặt cắt đổi tên A1, ký hiệu trên mặt bằng gốc cũng A1 / đổi mẫu theo |
| 949 | Mini panel từ mặt bằng phòng: bấm Riêng rồi đổi Mẫu | Chỉ ký hiệu trên mặt bằng phòng đổi mẫu; mặt bằng gốc giữ mẫu cũ. Bấm Đồng bộ → về cùng mẫu |
| 950 | Rê chuột vào ô A của ký hiệu trên mặt bằng phòng, Tab | Zoom tới mặt cắt A (như ký hiệu gốc); Tab lần nữa → về ký hiệu |
| 951 | Mở bộ triển khai cũ, bấm ⟳; xem mặt cắt có viền bo góc | Viền chỉ bao phần hình (+ ghi chú lớp); dim, bóng trục, cos nằm NGOÀI viền; hàng dim đầu cách viền 7 mm giấy, chân đường gióng chạm viền |
| 952 | Mặt cắt có 2 trục: đếm hàng dim phía dưới | 2 hàng: chi tiết (dày tường tới mặt vữa · thông thủy · cửa) rồi trục 1 → 2; không còn hàng tổng mặt ngoài → mặt ngoài |
| 953 | Xem bóng trục mặt cắt, bấm vào bóng | Bóng giống hệt bóng lưới trên mặt bằng (block `TPA_BONG_TRUC_`); đầu nét trục cách hàng dim ngoài cùng ½ khoảng hàng (3,5 mm giấy) |
| 954 | Xem dim đứng bên trái | Hàng trong: sàn · bậu · đầu cửa · trần · sàn trên; hàng ngoài: sàn → sàn tầng trên; các hàng cách đều 7 mm giấy |
| 955 | Xem ghi chú cấu tạo sàn / trần | Chữ cỡ như số dim, các dòng thẳng mép trái, chữ nằm TRÊN gạch ngang (cả ghi chú trần), không đè cửa / mã cửa khi đoạn tường trống đủ rộng |
| 956 | Bấm ⟳ bộ triển khai; chọn nét sàn / dầm / tường / cửa / viền / cos của mặt cắt, xem layer | Sàn, dầm, lanh tô → layer kết cấu (A_Structure slab); tường → A_Wall; cửa → A_Door and Window; viền → layer nét đứt bao phòng (hoặc A_Border); cos, bóng → A_Symbol; dim → A_Dim; trục → A_Grid |
| 957 | So viền mặt cắt với viền mặt bằng phòng | Cùng kiểu nét, màu, độ dày, bo góc; viền cách mặt ngoài tường / đáy sàn đúng "cách tường"; không nét nào thò ra ngoài viền |
| 958 | Xem tường / sàn / trần trong mặt cắt | Chỉ lõi tường, sàn BTCT, dầm, lanh tô có hatch; lớp vữa, gạch lát, vữa lót, tấm trần không hatch |
| 959 | Mặt bằng không có sàn ngoài tường | Sàn kết cấu trong mặt cắt dừng ở mặt ngoài tường, không chạy quá trục |
| 960 | Tầng chưa có dầm nào: triển khai phòng mới (hoặc bấm ⟳ bộ cũ lần đầu) | Dòng lệnh báo đã thêm N dầm 200×400; mặt bằng tầng có dầm (nét đứt) trên các trục qua phòng; mặt cắt có dầm cắt / dầm nhìn thấy dưới sàn trên |
| 961 | Xóa một dầm vừa thêm, bấm ⟳ | Dầm KHÔNG bị thêm lại |
| 962 | Xem mặt cắt | Có nét trục cao độ (gạch chấm) ở ±0.000 và sàn tầng trên, chạy tới mũi ký hiệu cos |
| 963 | Đặt đường cắt (ký hiệu hướng nhìn) để mặt cắt đi qua một cửa trên tường bên | Tường cắt hở đúng chỗ cửa, có lanh tô hatch bê tông trên đỉnh cửa |
| 964 | Mặt cắt nhìn vào tường có cửa / cửa sổ | Thấy ô cửa (layer cửa), cánh mở nét khuất, lanh tô nét khuất trên đỉnh, mã cửa nằm trên lanh tô |
| 965 | Phòng có trần thạch cao: xem phần trần | Tấm trần, nét khung xương cách 30 phía trên tấm, vùng trên tới đáy sàn là hatch nét đứng (ANSI31 góc 45°, ở 1:25 tỉ lệ 50), không đè lên dầm |
| 966 | Bấm ⟳ bộ triển khai có mặt cắt | Hatch hiện lại: lõi tường, sàn BTCT, dầm, lanh tô có hatch; trần thạch cao có hatch ty treo nét đứng; dòng lệnh không báo "Không hatch được vật liệu" |
| 967 | Mặt cắt có đường cắt đi qua cửa sổ trên tường bên (vd. mặt cắt A, tường trục 1) | Chỗ tường hở có khung cửa sổ cắt (2 nét giữa tường) + nét kính ở giữa, layer cửa (A_Door and Window) |
| 968 | Mặt cắt đi qua cửa đi / lỗ thủng | Cửa đi: khuôn trên + cánh đóng dày 40 giữa tường, layer cửa; lỗ thủng (L1) để trống |
| 969 | Xem dim đứng bên trái của mặt cắt qua cửa sổ | Hàng chi tiết có thêm bậu và đầu cửa sổ (vd. 900 · 1400 · 500 …) |
| 970 | Chọn nét đáy dầm nhìn thấy phía sau (nét ngang dưới sàn trên) | Layer nét thấy (A_Seen), nét mảnh; chỉ dầm bị cắt mới ở layer kết cấu |
| 971 | Xem góc mặt cắt chỗ tường trục 1 + dầm + sàn trên | Sàn dừng bằng mặt dầm / trục (không lòi ra); vữa ngoài chạy liền từ tường lên mặt dầm tới mặt sàn trên; vữa trong lên tới đáy dầm |
| 972 | Mặt cắt qua cửa sổ trên tường có vữa | Có lớp vữa dưới lanh tô và trên bậu; khung + kính nằm giữa hai lớp vữa; dim bậu / đầu cửa tới mặt vữa |
| 973 | Bản vẽ chưa lưu thiết lập lanh tô: xem lanh tô trong mặt cắt / bảng thống kê | Lanh tô cao 100 |
| 974 | Trần thạch cao trong mặt cắt | Tấm trần, khung xương, hatch ty treo chạy giữa hai mặt vữa trong (không chồng lên lớp vữa) |
| 975 | Phòng có ô hoàn thiện sàn / tường / trần (vd. Gạch ceramic, Sơn nước, Trần thạch cao): bấm ⟳, xem mặt cắt | 3 ghi chú leader một dòng: sàn ra cột TRÁI (ngoài các hàng dim đứng, chữ căn phải), trần + tường ra cột PHẢI (ngoài ký hiệu cos, chữ căn trái); không còn chữ cấu tạo nhiều dòng trong hình |
| 976 | Bấm chọn một ghi chú | Là Multileader (Properties: kiểu TPA_TK_GHICHU_<tỷ lệ>, layer chữ), đầu chấm nằm trên trần / mặt tường / lớp sàn; chữ đứng giữa vai ngang |
| 977 | Kéo grip chữ của ghi chú trần ra chỗ khác, bấm ⟳ | Chữ ở NGUYÊN chỗ bạn kéo; đầu chấm vẫn trên trần; dòng lệnh không báo "giữ N nét đã sửa tay" |
| 978 | Đổi cao trần của phòng (bảng Triển khai), bấm ⟳ | Ghi chú trần bạn đã dời: chữ đứng yên, đầu chấm nhảy theo trần mới |
| 979 | Kéo đầu chấm ghi chú tường sang chỗ khác + sửa chữ (bấm đúp), bấm ⟳ | Giữ cả chỗ chấm lẫn chữ bạn sửa |
| 980 | Chọn các ghi chú bên phải → lệnh MLEADERALIGN | Thẳng hàng được như Multileader vẽ tay |
| 981 | Mặt bằng phòng + mặt cắt: bấm ⟳ | Dim đủ 4 phía (trên / phải giống dưới / trái); nét trục chạy qua hàng dim trên / phải; cos mặt cắt nằm ngoài hàng dim phải |
| 982 | Mặt cắt qua cửa sổ tường có vữa | Dim bậu = 900, cao cửa = 1400 (đúng số của cửa); vữa bọc nằm ngoài ô cửa, lanh tô trên lớp vữa |
| 983 | Zoom chỗ sàn / dầm / tường / vữa chồng nhau | Nét bê tông nằm trên nét gạch, nét gạch nằm trên nét vữa |
| 984 | Tường bên phải (110, không dầm) | Vẽ lên tới đáy sàn trên, vữa kéo theo; mô hình tường không đổi chiều cao |
| 985 | Phòng chưa nhập ô hoàn thiện tường | Vẫn có ghi chú tường thấy "Sơn nước hoàn thiện" (leader thẳng ngang) |
| 986 | Xem ghi chú trần / sàn | Leader gãy vuông góc: trần đi xuống rồi ngang, sàn đi lên rồi ngang; chữ NẰM TRÊN vai (gạch chân) như ký hiệu trích đoạn |
| 987 | Bản vẽ đã có ghi chú kiểu cũ (chữ giữa vai): bấm ⟳ | Kiểu TPA_TK_GHICHU_<tỷ lệ> tự đổi sang chữ trên vai |
| 988 | Mặt cắt nhìn vào tường có cửa | Không còn lanh tô nét đứt; mã cửa ngay trên ô cửa |
| 989 | Bấm chọn một ghi chú | Có grip ở chấm, điểm gãy, vai, chữ — kéo từng cái được; ⟳ giữ chỗ bạn kéo |
| 990 | Bấm chọn ghi chú trần trên mặt cắt (không lệnh) | Mini panel "Ghi chú trần" hiện (Nội dung, Mẫu, Đầu leader, Dáng, Đồng bộ / Riêng); vùng chọn VẪN là ghi chú (không nhảy sang tag phòng) |
| 991 | Đồng bộ: gõ "Trần thạch cao chống ẩm" + Enter | Ghi chú đổi; ô hoàn thiện trần của phòng đổi theo; các mặt cắt khác của phòng cũng đổi sau khi vẽ lại; Ctrl+Z một lần về như cũ |
| 992 | Bấm "Riêng" rồi gõ chữ khác | Chỉ ghi chú này đổi; phòng và mặt cắt khác giữ chữ cũ; bấm "Đồng bộ" → về chữ ô hoàn thiện |
| 993 | Gõ chữ, bấm icon Lưu; mở ghi chú sàn | Mẫu vừa lưu có trong ô Mẫu của TRẦN (không có ở sàn); đóng / mở AutoCAD vẫn còn; icon thùng rác bỏ được |
| 994 | Chọn một mẫu trong ô Mẫu | Áp ngay; focus về bản vẽ (gõ lệnh được luôn) |
| 995 | Đổi Đầu leader = Mũi tên / Gạch chéo / Không đầu | Đầu leader đổi ngay; bấm ⟳ vẫn giữ |
| 996 | Ghi chú tường: Dáng = Vuông góc; ghi chú trần: Dáng = Thẳng | Leader đổi dáng tại chỗ (chữ không nhảy); ⟳ giữ |
| 997 | Mặt cắt sau ⟳ | Không còn cos +2.800; hàng dim đứng không còn mốc đáy dầm (400 / 400 → 800) |
| 998 | Phóng chỗ tường cắt qua cửa sổ | Có 2 nét thấy dọc ở hai mặt tường (má cửa) từ bậu tới đầu cửa, layer nét thấy |
| 999 | Xem ghi chú | Leader màu layer ký hiệu (đầu chấm), chữ màu layer chữ nằm TRÊN vai sát đầu ngoài; đầu ngoài các ghi chú cùng bên thẳng hàng; trần gãy xuống, sàn gãy lên, tường thẳng — như hình mẫu |
| 1000 | Bản vẽ có ghi chú Multileader từ bản trước: bấm ⟳ | Multileader cũ biến mất, thay bằng leader + chữ |
| 1001 | Kéo grip chữ ghi chú trần (hoặc MOVE) | Ngay sau lệnh, đầu ngoài leader tự nối tới chữ; chữ ở nguyên chỗ bạn kéo; Ctrl+Z một lần về như cũ |
| 1002 | Kéo đỉnh gãy của leader sàn, bấm ⟳ | Giữ chỗ bạn kéo; đổi cao trần → đầu chấm trần đi theo |
| 1003 | Mini panel: Đầu leader = Mũi tên → rồi lại Chấm tròn | Mũi tên đặc đúng; về chấm thì chấm cỡ như cũ (không to ra) |
| 1004 | Kéo chữ ghi chú trần (cột phải) sang bên trái của điểm chấm, nhả chuột | Ngay sau lệnh: chữ đổi sang canh trái, đầu ngoài gióng thẳng với các ghi chú cột trái (không đè hàng dim), cao độ chữ giữ chỗ bạn kéo, leader nối lại; kéo trong cùng phía thì chữ ở nguyên chỗ |
| 1005 | Mặt cắt phòng sau ⟳ | Cos là tam giác ▽ tô nửa, số cos trên vạch, tên tầng (TẦNG 1 / TẦNG 2) dưới vạch, nằm ngoài hàng dim phải |
| 1006 | Bấm một ký hiệu cos (không lệnh) | Mini panel "Ký hiệu cao độ" (Mẫu, Số cos, Tên + mắt + ↺, Phía, Đồng bộ / Riêng); vùng chọn vẫn là ký hiệu |
| 1007 | Mẫu = Tròn chia 4 (Đồng bộ) | Mọi cos ở mọi mặt cắt của mọi phòng đổi sang tròn; Ctrl+Z một lần về như cũ |
| 1008 | Phía = Trái | Cos ra ngoài hàng dim trái (lật gương, chữ canh phải); ghi chú cột trái lùi ra ngoài cos |
| 1009 | Gõ số cos "+3.550 (TCN)" + Enter; rồi ↺ | Số đổi ở cos cùng cao độ mọi mặt cắt; ↺ về số theo mô hình |
| 1010 | Bấm "Riêng", đổi mẫu / ẩn tên | Chỉ ký hiệu này đổi; bấm "Đồng bộ" → về như các mặt cắt khác; bật Riêng lại → giữ cách riêng cũ |
| 1011 | Sửa chữ cos bằng bấm đúp (EATTEDIT), rồi đổi một ô ở panel | Chữ bạn gõ được giữ (đọc vào panel) và áp theo; ký hiệu đã dời chỗ thì giữ nguyên chỗ |
| 1012 | ⟳ mặt cắt phòng 1/25 rồi đặt level_sec1 của bạn (Scale 1,736 như bản đang có) chồng lên cos của tool; đổi Mẫu = Tròn chia 4 để so với level_elev (1/100: Scale 10) | Tam giác cùng cỡ mẫu, chữ cos 62,5 / tên 50 (1/25) hệ số rộng 0,8, vùng tô màu xám như mẫu (không vàng); ở 1/50, 1/100 ký hiệu vẫn đúng cỡ trên giấy |
| 1013 | Đổi Mẫu cos = Tròn chia 4 (mini panel cos) trên mặt cắt phòng 1/25 và 1/100 | Hai ô tô xám nằm GỌN trong vòng trong (ô trên-trái + dưới-phải, mép là cung tròn thật), không tràn ra ngoài vòng |
| 1014 | Mở bản vẽ có phòng cũ, gõ TPA_ROOM_UPDATE (hoặc ⟳) | Tag phòng còn 2 dòng: tên CHỮ HOA ĐẬM (250 ở 1/100), dưới là "20.70 m²" (200 ở 1/100); không còn dòng "P1 ·" và dòng cos trên tag |
| 1015 | Bấm tag phòng → mini panel phòng: bấm nút mắt cạnh ô tên, rồi nút mắt ở dòng diện tích | Dòng tên / diện tích ẩn ngay trên mặt bằng gốc VÀ trên mặt bằng phòng của bộ triển khai; bấm lại hiện lại; Ctrl+Z một lần lùi một lần bấm |
| 1016 | Dời tay tag phòng trên mặt bằng triển khai (MOVE), rồi bấm nút mắt ẩn diện tích ở tag gốc | Tag đã dời vẫn ở chỗ mới nhưng cũng ẩn dòng diện tích |
| 1017 | Chọn tag phòng gốc → Properties → thuộc tính DIEN_TICH đặt Invisible = Yes (hoặc kéo grip dòng tên sang chỗ khác), rồi TPA_ROOM_UPDATE | Tool giữ nguyên dòng đã ẩn / chỗ đã kéo; mở mini panel thấy nút mắt diện tích ở trạng thái ẩn |
| 1018 | Mở file trên AutoCAD không cài TP-Arch (hoặc EATTEDIT) | Tag là block có thuộc tính TEN_PHONG / DIEN_TICH hiện, COS / SO_PHONG / vật liệu ẩn — sửa được chữ |
| 1019 | Mặt bằng gốc: TPA_ROOM_UPDATE (hoặc đặt phòng mới) | Dưới dòng diện tích có ký hiệu cos tròn chia 4 (±0.000…), căn giữa tag; ô tô xám gọn trong vòng; ở 1/50 và 1/100 cỡ đúng mm giấy |
| 1020 | MOVE riêng tag phòng; rồi MOVE cả tag + cos cùng lúc; rồi MOVE riêng cos; mỗi lần sau đó TPA_ROOM_UPDATE | Dời tag → cos đi theo; dời cả hai → không bị dời thêm; dời riêng cos → cos giữ đúng chỗ bạn đặt, lần dời tag sau cos đi theo giữ độ lệch đó |
| 1021 | Xóa ký hiệu cos (ERASE), rồi TPA_ROOM_UPDATE; bấm tag → nút mắt Cos | Cos không tự hiện lại; nút mắt Cos ở trạng thái ẩn, bấm → cos hiện lại dưới tag |
| 1022 | COPY tag + cos sang chỗ khác; CUT tag + cos rồi PASTE; ERASE chỉ tag | Bản chép có đúng một cos của nó (không chồng hai cos); dán lại vẫn giữ cos; xóa tag → lần cập nhật sau cos mồ côi được dọn |
| 1023 | EATTEDIT sửa số cos thành "+0.020 (TCN)", rồi TPA_ROOM_UPDATE / ⟳; bấm vào ký hiệu cos | Chữ bạn sửa được giữ; bấm cos → mini panel của phòng đó |
| 1024 | Mặt bằng phòng của bộ triển khai (⟳) | Dưới tag có cos tròn chia 4 căn giữa; bấm cos → mini panel cos ("· Mặt bằng"): đổi Mẫu = Tam giác → chỉ cos mặt bằng đổi, mặt cắt A–D giữ tam giác như cũ |
| 1025 | Tắt nút mắt Cos của phòng | Cos dưới tag mất ở cả mặt bằng gốc và mặt bằng triển khai |
| 1026 | TPA_ROOM_UPDATE rồi ⟳ bộ triển khai; so tag phòng trên mặt bằng gốc và mặt bằng triển khai | Cả hai tag: chữ cùng layer chữ (A_Text — cùng màu), hệ số rộng 0,8; dòng diện tích cách tên rõ hơn trước |
| 1027 | Bấm ký hiệu cos trên mặt cắt phòng, EATTEDIT thuộc tính TEN | Tên tầng dưới vạch cao bằng số cos (62,5 ở 1/25, 250 ở 1/100), hệ số rộng 0,8 |
| 1028 | Bấm viền nét đứt của mặt bằng phòng (bộ triển khai) | Bảng khung bản vẽ hiện thêm hai hàng "Tag phòng" và "Cos", mỗi hàng chữ mờ "Đang hiện" + nút mắt bên phải |
| 1029 | Bấm mắt "Tag phòng", rồi mắt "Cos" thật nhanh liền tay | Chỉ mặt bằng của bộ này mất tag và cos (mặt bằng gốc, bộ khác giữ nguyên); một lần Ctrl+Z lùi cả hai lần bấm; bấm lại → hiện lại |
| 1030 | MOVE tag phòng trên mặt bằng triển khai sang chỗ khác, rồi bấm mắt ẩn tag, bấm lại hiện | Tag ẩn đi rồi hiện lại ĐÚNG chỗ bạn đã dời |
| 1031 | Trên mặt bằng gốc, MOVE ký hiệu hướng nhìn (hình thoi A/B/C/D) sát cửa sổ một bên phòng | Sau lệnh, mặt cắt A–D của bộ vẽ lại: mặt cắt song song cạnh đó cắt qua đúng chỗ ký hiệu (thấy cửa sổ khi đường cắt đi qua cửa, không thấy khi không qua) |
| 1032 | Kéo ký hiệu hướng nhìn ra ngoài phòng | Mặt cắt vẫn cắt trong phòng (sát mép, không lỗi) |
| 1033 | Bấm nét đứt bao phòng → mini panel → "Vẽ lại cả nét sửa tay" | Ký hiệu về chỗ tự đặt, mặt cắt về cắt giữa phòng |
| 1034 | Bấm viền mặt bằng phòng → bảng khung: Tỷ lệ = 1:50, Tỷ lệ hình = 1:25 | Mặt bằng phòng to gấp đôi trong khung 1:50; tên hình ghi TL 1:25; chữ / ký hiệu / bóng trục cỡ như hình 1:25 in ra; số dim vẫn đúng kích thước thật (vd. 4000, không phải 8000) |
| 1035 | Tầng đã Đóng block (mặt bằng theo block nhóm), làm như 1034 | Tường / cửa / đồ trong bản chèn cũng phóng gấp đôi, phần cắt (XCLIP) vẫn đúng đường bao phòng; nét đứt viền in ra đúng nhịp |
| 1036 | Đổi Tỷ lệ hình về "Theo khung" | Mặt bằng về cỡ thường; khung các mặt cắt A–D không đổi khổ / tỷ lệ / chỗ |
| 1037 | Mặt cắt phòng có cửa sổ: bấm vào lanh tô (khối bê tông trên cửa) | Mini panel "Lanh tô": Vẽ (mắt, chữ "Đang vẽ"), Cao 100, Gối … |
| 1038 | Gõ Cao = 150, Enter | Mọi mặt cắt của mọi bộ vẽ lại lanh tô cao 150; bảng thống kê cấu kiện cập nhật; panel vẫn mở; Ctrl+Z một lần lùi |
| 1039 | Bấm mắt tắt lanh tô, rồi bấm lại; gõ Cao = abc | Lanh tô mất khỏi mọi mặt cắt (tường lấp lên tới đỉnh lỗ), panel vẫn mở, bấm lại thì có lại; gõ abc → báo vàng, ô trả về số cũ |
| 1040 | Tầng CHƯA đóng block: bấm nét cửa trên mặt bằng triển khai hoặc mặt cắt | Cửa gốc được chọn sẵn, mini panel cửa hiện như trên mặt bằng gốc; đổi kiểu cửa → mọi hình triển khai vẽ lại |
| 1041 | Tầng ĐÃ đóng block: bấm vào cửa trên mặt bằng triển khai (bản chèn block nhóm) | Bản chèn vẫn được chọn (MOVE được); hiện thông báo "Cửa trên hình triển khai" với nút Sửa; bấm Sửa → block tầng mở để sửa (thanh "Đang sửa"), cửa được chọn sẵn, mini panel cửa hiện |
| 1042 | Chọn bản chèn bằng khung chọn (crossing) hoặc từ Properties | Không hiện thông báo nhầm cấu kiện (chỉ bấm trực tiếp mới đoán theo con trỏ) |
| 1043 | Tab Triển khai: chọn mẫu → Triển khai phòng → bấm vào trong phòng (phòng chưa có tag); bấm ⟳ / TPA_ROOM_UPDATE trên bản vẽ có phòng cũ | Không còn thông báo đỏ "Lỗi khi triển khai phòng / cập nhật phòng"; dưới tag phòng có ký hiệu cos tròn |
| 1044 | Tầng ĐÃ đóng block: bấm cửa trên mặt cắt / mặt bằng triển khai → bấm Sửa trên thông báo | Không còn "Lỗi khi mở cấu kiện"; block tầng mở (thanh "Đang sửa"), cửa được chọn sẵn |
| 1045 | Mặt bằng gốc (lưới KHÔNG đặt ở 0,0): MOVE ký hiệu hướng nhìn hình thoi sang sát tường trái, qua cửa sổ | Mặt cắt nhìn về các cạnh cắt lại qua đúng tâm ký hiệu (mặt cắt thấy / không thấy cửa đúng như đường cắt trên mặt bằng), không kẹp sát mép |
| 1046 | Mặt bằng TRIỂN KHAI (trong khung bản vẽ): MOVE ký hiệu hướng nhìn tới chỗ khác trong phòng | Mặt cắt cắt lại qua chỗ mới; ký hiệu trên mặt bằng gốc cũng dời về đúng chỗ đó trong phòng; Ctrl+Z một lần về như cũ. MOVE cả mặt bằng triển khai (kèm ký hiệu) → mặt cắt KHÔNG đổi |
| 1047 | Bấm cạnh khung bản vẽ (khung tên) | Panel "Khung bản vẽ …": chỉ Khổ, Hướng, Tỷ lệ (không còn Tỷ lệ hình, Tag phòng, Cos) |
| 1048 | Bấm viền nét đứt của mặt bằng triển khai | Panel riêng "Viền trích đoạn": Tỷ lệ hình + Tag phòng + Cos (nút mắt); bấm mắt / đổi tỷ lệ hình → panel vẫn là "Viền trích đoạn", không nhảy sang panel khung; panel nhớ chỗ kéo riêng |
| 1049 | Tầng CHƯA đóng block: bấm nét tường trên mặt bằng triển khai | Tường gốc được chọn sẵn, mini panel tường hiện; đổi kiểu tường → mặt bằng + mặt cắt triển khai vẽ lại |
| 1050 | Bấm sàn bê tông (dải hatch dưới chân) trên mặt cắt phòng → bấm Sửa trên thông báo "Sàn trên hình triển khai" | Sàn gốc được chọn, mini panel sàn hiện; đổi dày sàn → mặt cắt vẽ lại đúng dày mới. Phòng chưa vẽ sàn thật → bấm sàn mở mini panel phòng |
| 1051 | Bấm dầm trên mặt cắt → Sửa | Dầm gốc được chọn, mini panel dầm hiện; đổi cao dầm → mặt cắt vẽ lại |
| 1053 | Bộ triển khai đã vẽ TRƯỚC bản này: bấm ⟳ một lần, rồi MOVE ký hiệu hướng nhìn trên mặt bằng triển khai | Mặt cắt cắt lại theo chỗ mới (bộ cũ chưa nhớ chỗ ký hiệu — cần ⟳ một lần trước) |
| 1054 | Bấm viền nét đứt của MẶT CẮT A (khung riêng hoặc cả bộ chung một khung) | Panel "Viền hình" + "MẶT CẮT A": Cos + Ghi chú (nút mắt), không còn Khổ / Hướng / Tỷ lệ; bấm khung tên → panel "Khung bản vẽ" |
| 1055 | Trên panel đó bấm mắt Cos, rồi Ghi chú | Mặt cắt A mất ký hiệu cos / ghi chú vật liệu (cả cái đã dời tay); mặt cắt B, C, D giữ nguyên; panel vẫn mở, bấm lại hiện lại |
| 1056 | Phòng có LỖ THỦNG (kiểu L1) trên tường bị cắt → ⟳ | Mặt cắt qua lỗ: dim đứng phía đó có bậu (vd. 900) + cao lỗ (vd. 1500); hai nét má lỗ nhìn thấy; không vẽ khung / cánh trong lỗ; tổng các dim chi tiết = dim sàn → sàn trên |
| 1057 | Tab Cửa › Kiểu cửa › sửa S1: gõ Cao độ bậu 900, Chiều cao 1500 | Ô "Cao độ đỉnh cửa" tự thành 2400 |
| 1059 | Tắt nét đứt bao phòng (mini panel nét đứt — mắt) rồi bấm khung bản vẽ của mặt bằng phòng | Panel khung có thêm Tỷ lệ hình + Tag phòng + Cos dưới các ô khung (không còn viền để bấm) — bật lại được tag / cos đã ẩn |
| 1058 | Gõ Cao độ đỉnh cửa = 2300, bấm ra ô khác | Chiều cao cửa thành 1400, bậu giữ 900; gõ đỉnh ≤ bậu → ô trả về số cũ |
| 1060 | Bản vẽ có block tầng đã đóng (vd. DA-MBT1-TRUC): ⟳ một lần, rồi bấm một trục → MOVE cả block Hệ trục đi 5000 | Lưới ở chỗ mới, không mất; tường / cột đứng yên; khung nhìn, bộ triển khai, dim tự động theo lưới mới; Ctrl+Z một lần về như cũ |
| 1061 | Sau 1060: chọn block Hệ trục | Grip điểm chèn nằm đúng nút 1-A; có grip thân + hai đầu của mọi trục ngay trên block |
| 1062 | Lưới rời (không trong block tầng): Ctrl+A → MOVE | Lưới đi đúng khoảng đã dời (trước đây văng gấp đôi, tưởng bị xóa) |
| 1063 | Bấm chọn trục 2 | Mini panel trục có hàng "Khóa gióng" (Đầu / Cuối đều chọn); nét đứt cam nối các đầu trục thẳng hàng ở hai đầu trục |
| 1064 | Kéo grip đầu trên của trục 2 lên 1000 | Lúc kéo: hình tạm cả 1–5 cùng dài ra + nét đứt gióng; thả: mọi trục dọc dài ra, bóng trục đi theo; trục ngang không đổi |
| 1065 | Bỏ chọn "Cuối" của trục 3, kéo đầu trên trục 2 xuống 500 | Trục 3 đứng yên, các trục khác chạy theo; kéo đầu trục 3 → chỉ trục 3 đổi |
| 1066 | Chọn lại "Cuối" của trục 3 (nay không thẳng hàng), kéo trục 1 | Trục 3 KHÔNG chạy theo (chỉ đầu đang thẳng hàng mới gióng); nét đứt không qua trục 3 |
| 1067 | Kéo đầu trục trên block Hệ trục đang đóng (không bấm Sửa) | Trục trong block đổi ngay, không mở block tầng; trích đoạn / bộ triển khai cập nhật; Ctrl+Z một lần về như cũ |
| 1068 | Mở bản vẽ có lưới, bấm ⟳ rồi chọn một trục, xem Properties | Loại đối tượng của nét trục trong block (BEDIT hoặc chọn trong block) là Polyline, không còn Line; lưới tròn / trục cong cũng là Polyline có cung |
| 1069 | Sau 1068: chọn lần lượt trục 1, trục 3, trục B → xem Position X / Y trong Properties | Mọi trục (và block neo lưới) cùng một toạ độ = giao trục 1 × A; lưới xoay → Rotation của block trục = góc lưới |
| 1070 | Sau 1069: MOVE một trục / kéo grip đầu trục / Ctrl+Z | Như trước: trục dời đúng chỗ, gióng đầu trục vẫn chạy, Ctrl+Z một lần về như cũ (đổi điểm chèn không làm hỏng sửa trục) |
| 1071 | Tab Dự án: gõ Mã dự án KIMTON → Lưu; bấm ⟳; chọn một trục, một bóng trục, một cửa, một cột → xem tên block (Properties / BEDIT) | Tên bắt đầu KIMTON_ (KIMTON_TRUC_…, KIMTON_BONG_TRUC_…, KIMTON_CUA_…, KIMTON_COT_…), không còn TPA_; Ctrl+Z một lần trả tên cũ |
| 1072 | Vẽ sẵn vài block riêng tên CAY_TRUC_DAO, GACH_SAN_01 (không chèn), rồi ⟳ | Hai block vẫn còn, tên giữ nguyên |
| 1073 | Đổi Mã dự án thành KT2 → Lưu | Mọi block tool đổi sang KT2_… ngay; vẽ thêm trục / cửa → block mới mang KT2_; tab Thay đổi không hiện dòng "Block" vì đổi tên |
| 1074 | Chèn cửa block động / đồ nội thất từ thư viện, ký hiệu cos tự vẽ | Block nạp vào mang mã dự án; chèn lần hai dùng lại đúng block đó (không tạo bản thứ hai) |
| 1075 | Mở bản vẽ đã có lưới (trục còn là block …_TRUC_…), bấm ⟳, chọn một trục → Properties | Trục là Polyline (không còn block, BEDIT không còn …_TRUC_…); bóng trục vẫn là block có chữ; lưới đúng chỗ, dim / khung giữ nguyên |
| 1076 | Bấm chọn một trục Polyline | Hiện 3 grip của tool (thân + hai đầu) và mini panel trục; kéo grip đầu → các đầu thẳng hàng chạy theo như trước; Ctrl+Z một lần về như cũ |
| 1077 | STRETCH đầu trên của trục 2 lên 1000 (quét khung qua đầu trục); MOVE riêng trục 3 sang phải 300 | Trục 2 dài ra, bóng theo; trục 3 dời, khoảng 2–3 / 3–4 đổi, dim tự động cập nhật |
| 1078 | STRETCH đầu trên trục 4 lệch ngang 600 (nét thành xiên) | Nét giữ đúng hình xiên; lưới lấy trung bình hai đầu (trục 4 dời 300); tab Thay đổi (quét file đang mở) có dòng "Hình" — Áp → nét thẳng lại |
| 1079 | Sau 1078 (chưa Áp): MOVE cả block Hệ trục / dời lưới 2000 | Nét xiên đi theo lưới, không đứng lại chỗ cũ |
| 1080 | Bản vẽ đã đóng block tầng (vd. DA-MBT1-TRUC): tab Dự án đổi Mã dự án thành KT2 → Lưu | Block nhóm thành KT2-MBT1-TRUC / -TUONG / -VATDUNG; block tool thành KT2_…; trích đoạn / triển khai vẫn hiện đúng |
| 1081 | Mặt bằng gốc có phòng WC tường hai bên dày khác nhau (vd. P3: tường ngăn 110 và tường bao nhà 230): ⟳ | Nét đứt bao phòng cách mặt ngoài MỖI tường cùng một khoảng (không cắt vào tường dày, không xa tường mỏng); mặt bằng phòng triển khai có đường bao giống hệt |
| 1082 | Triển khai một phòng MỚI (lần đầu, chưa dời ký hiệu hướng nhìn), tường đối diện có cửa nằm ngay chỗ ký hiệu | Mặt cắt cắt qua đúng tâm ký hiệu ngay lần đầu: thấy cửa; dời ký hiệu → mặt cắt cắt lại theo chỗ mới như trước |
| 1083 | Phòng có đoạn tường ngắn / tường ngăn đứng trong tầm nhìn của một mặt cắt (vd. tường cạnh cửa D1) → xem mặt cắt đó | Có hai nét đứng (nét thấy, layer nét thấy) ở hai mép đoạn tường, từ sàn tới trần; tường đối diện chạy hết phòng không thêm nét |
| 1084 | Bộ triển khai phòng mỗi hình một khung (hàng 5–6 khung): bấm khung thứ 2 → mini panel đổi Khổ từ A3 sang A4 | Khung 2 nhỏ lại; cả hàng xếp lại: đáy mọi khung thẳng với khung đầu, khe giữa các khung bằng nhau; hình trong mỗi khung đi theo khung; Ctrl+Z một lần về như cũ |
| 1085 | Sau 1084: MOVE một khung (kèm hoặc không kèm hình) ra chỗ khác, rồi đổi tỷ lệ một khung khác của bộ | MOVE tay vẫn giữ (hình đứng yên khi chỉ dời khung); đổi tỷ lệ → cả hàng xếp lại, khung vừa dời cũng về hàng; bấm ⟳ sau đó: khung / hình không nhảy |
| 1086 | Quét chọn 3–4 khung (kèm hình bên trong), có cả một khung mặt bằng tầng | Hiện bảng nhỏ "Sắp xếp khung" (ô Khe, nút Sắp xếp); bấm → hàng thẳng đáy, cách đều; khung mặt bằng tầng giữ nguyên chỗ + thông báo vàng; quét chọn một khung → bảng khung tên như cũ |
| 1087 | Gõ Khoảng cách 3000 → Enter (bảng Sắp xếp hoặc ô Khoảng cách trên bảng khung tên của bộ) | Khe giữa các khung = 3000; mở lại AutoCAD, quét chọn lại → ô vẫn 3000 |
| 1088 | Mở bản chép của "File doi tac test.dwg" (Lưu thành tên khác trước). Tab Triển khai → Triển khai phòng → bấm vào giữa phòng ngủ bên trái | Dòng lệnh hỏi chỉ layer: bấm một nét tường (bấm được nét nằm trong block) → Enter; bấm một nét cột → Enter; bấm một cửa đi, rồi một cửa sổ → Enter. Dòng lệnh in lại các layer đã chỉ |
| 1089 | Sau 1088 | Đường bao phòng hiện nét tạm màu cam theo mép trong tường, khép qua cửa đi và cửa sổ (không lọt sang phòng bên); Enter = nhận |
| 1090 | Sau 1089 (lần đầu trong file) | Hiện bảng "Chiều cao nền đối tác" (Cos sàn, Cao tầng, Cao trần, Lớp sàn — có số sẵn); gõ chữ vào ô → ô đó viền đỏ + câu lỗi; Lưu → bấm chỗ đặt bộ. Triển khai phòng thứ 2: KHÔNG hỏi lại bảng này |
| 1091 | Sau 1090: xem mặt bằng phòng của bộ | Mặt bằng = nét của đối tác cắt theo nét đứt bao phòng: tường / cửa / đồ đạc đúng chỗ, nét in theo layer chuẩn của bạn (tường, cửa, nội thất mảnh); KHÔNG có chữ / dim / trục của đối tác; có dim chi tiết + tổng, tên, tag phòng; nét đứt bao phòng cách đều mặt ngoài tường. Mặt bằng gốc của đối tác không bị đổi gì (chỉ thêm tag phòng, nét đứt, ký hiệu hướng nhìn) |
| 1092 | Bấm vào khu giữa (thông với phòng ngủ phải, không có tường ngăn) | Nét tạm cam bao vùng lớn → gõ G → bấm lần lượt các góc phòng (nét cam theo từng góc) → Enter → triển khai theo các góc đã bấm |
| 1093 | Sau 1091: xem mặt cắt của bộ | Có tường hai bên bị cắt + tường thấy, dày theo nét đối tác (vd. 200), sàn / trần theo bảng chiều cao. CHƯA có cửa trên mặt cắt (đợt 2) |
| 1094 | Dùng lệnh AutoCAD dời / sửa một nét tường của đối tác trong phòng đã triển khai, rồi bấm ⟳ | Mặt bằng phòng cập nhật nét mới; bộ của phòng khác không bị vẽ lại. Gõ N khi bấm phòng → chỉ lại layer |
| 1095 | Bản chép file đối tác: Triển khai phòng → gõ N → bấm một nét tường | Mọi nét của layer tường sáng lên màu vàng, đậm; dòng lệnh báo "layer … — N nét sáng lên". Bấm nét cột → sáng tím; bấm cửa → khung các ô cửa sáng xanh lá. Enter từng bước → hết sáng |
| 1096 | Bấm vào khu giữa (thông với phòng ngủ phải) | Vùng phòng hiện NÉT ĐỨT màu cam sáng, đậm, rõ trên nền bản vẽ (không còn nét mảnh / theo layer hiện hành) |
| 1097 | Sau 1096: Enter → bấm chỗ đặt; xem nét đứt bao phòng trên mặt bằng gốc và viền trên mặt bằng triển khai | Nét bao thẳng, BAO TRỌN tường ngoài + cột (không cắt qua cột / tường), không còn bậc gấp khúc nhỏ; cạnh dưới thẳng ngang dưới tường xiên; quanh khối WC / buồng thang vẫn có bậc lớn (như ảnh mẫu 2) |
| 1098 | Sau 1097: ZOOM E | Bản vẽ không có nét văng xa (khung bản vẽ của phòng có hình, không trống, không báo "lớn hơn khổ A0") |
| 1099 | Bản chép file đối tác (đã chỉ layer): Triển khai phòng → bấm phòng ngủ trái → Enter | Ô cửa của mẫu chưa hỏi sáng xanh lá; dòng lệnh hỏi "Mẫu cửa "D1_plan" … [Cửa đi (D)/Cửa sổ (S)/Không phải cửa (K)]" → Enter; Cao <2200> Enter; Bậu <0> Enter → báo "= D1 (cửa đi …)". Mẫu cửa sổ: gõ S → Cao <1400>, Bậu <900> |
| 1100 | Sau 1099: bấm chỗ đặt bộ | Mặt cắt tường có cửa sổ: thấy ô cửa sổ đúng rộng (theo khe tường), bậu 900, cao 1400, mã S1 + dim bậu / đỉnh; mặt cắt tường có cửa đi: cửa D1 cao 2200. Mặt bằng phòng có mã cửa |
| 1101 | Triển khai phòng thứ hai có cùng mẫu cửa | KHÔNG hỏi lại mẫu đã trả lời (mỗi mẫu một lần cho cả file) |
| 1102 | Sau 1100: xem cả hàng khung | Mỗi khung ôm đúng hình của nó (không còn hình tràn ra ngoài / lấn sang khung bên cạnh) |
| 1103 | Bản chép file đối tác đã triển khai một phòng: bấm khung một cửa trên MẶT CẮT (không có lệnh đang chạy) | Bảng nhỏ "Cửa" hiện, góc phải ghi "Mẫu <tên block>": Loại Cửa đi / Cửa sổ / Bỏ, Cao, Bậu, Đồng bộ / Riêng, dòng mờ "Mã D1" |
| 1104 | Sau 1103, đang Đồng bộ: đổi Cao 2400 → Enter | MỌI cửa cùng mẫu block cao 2400 ở mọi mặt cắt; bảng vẫn mở; Ctrl+Z MỘT lần lùi cả bước, bảng tự đóng |
| 1105 | Sau 1103: bấm Riêng → đổi Cao 2400 → Enter; rồi bấm Đồng bộ | Chỉ cửa vừa bấm cao 2400, cửa khác cùng mẫu giữ nguyên; bấm Đồng bộ → cửa đó về lại số của mẫu |
| 1106 | Bảng cửa của mẫu cửa đi: bấm Cửa sổ | Mọi cửa cùng mẫu thành cửa sổ, mã đổi D… → S… (không trùng mã đã có) |
| 1107 | Ô cửa KHÔNG có block (phòng hở): Triển khai phòng → gõ T → bấm 2 mép ô cửa (bắt điểm cuối nét tường) → S → Enter → Enter; rồi bấm vào phòng | Báo "Đã thêm S… — bấm vào phòng"; phòng dò được kín qua ô đó; mặt cắt có cửa sổ đúng rộng / bậu 900 / cao 1400. Bấm mép chỗ không có nét tường → báo "Bấm mép trên nét tường đối tác" |
| 1108 | Bấm cửa tự thêm trên mặt cắt | Bảng "Cửa · Ô cửa tự thêm": chỉ Cửa đi / Cửa sổ + nút thùng rác (không có Đồng bộ / Riêng); bấm thùng rác → ô cửa mất khỏi mặt cắt, dim gộp lại, bảng đóng |
| 1109 | Bản chép file đối tác: Triển khai phòng → N → chỉ layer tường, cột và CHỈ MỘT layer cửa (vd. DPG_A_Cửa đi) → bấm vào phòng ngủ trái | Tool vẫn dò được phòng (không còn báo "không thấy vùng kín"): phòng chữ L 24,48 m² như trước; cửa sổ tường trái (layer NH-CUA DI) được nhận là cửa (hỏi mẫu một lần nếu chưa hỏi) |
| 1110 | Sau 1109: Triển khai | Mặt cắt nhìn tường trái có 2 ô cửa sổ; lối vào khu tủ áo KHÔNG bị cắt ngang thành tường |
| 1111 | Phòng có lối đi trống (không có block cửa) chỉ một nét tường hở | Tool chỉ khép đúng chỗ hở cần thiết để phòng kín; vùng sai thì vẫn bấm G để bấm góc |
| 1112 | Triển khai phòng trên file đối tác, tới câu hỏi "Mẫu cửa …": rê chuột vào bản vẽ, bấm ↓ (hoặc bấm chuột phải) để mở menu cạnh con trỏ → bấm "S Cửa sổ" | Tool nhận ngay, hỏi "Cao ô cửa (mm) <1400>" (không còn ⚠ hỏi lại); dòng lệnh hiện `[D Cửa đi/S Cửa sổ/K Không phải cửa]` |
| 1113 | Vài lệnh khác có từ khóa (vẽ tường: Cung / Đóng; F1 bo góc: R Bán kính; dầm: T Trục; đặt cửa: K Khoảng cách) — bấm mục trong menu cạnh con trỏ, rồi thử gõ chữ tắt | Bấm menu và gõ chữ đều chọn đúng mục |
| 1114 | Triển khai phòng (nền đối tác hoặc mô hình) có cửa đi + cửa sổ nhìn thấy trên mặt cắt; bấm nét ô cửa | Ô cửa là MỘT polyline kín (Properties: Polyline, Closed = Yes); cánh mở là một polyline gãy nét khuất; cửa sổ KHÔNG còn nét bậu bên dưới |
| 1115 | Mặt cắt (bộ mô hình, block mặt cắt): grip kéo cạnh phải ô cửa sổ sang 100 rồi ⟳ / Cho khớp | Tool đọc được ô cửa rộng thêm 100 (như trước khi đổi sang polyline) |
| 1116 | File đối tác: triển khai phòng, xem mặt cắt có tường bị cắt hai bên | Tường cắt có hatch gạch (ANSI31) |
| 1117 | File đối tác phòng chữ L (mặt cắt D ảnh 28/11): xem nét đứng cạnh cửa D1 | Không còn nét từ mép cửa D1 kéo lên trần; chỉ còn nét góc phòng (cách mép cửa 200) |
| 1118 | Bấm chọn một đối tượng của tool có mini panel (tường, cửa, ký hiệu cos, khung tên…) | Mini panel hiện + đối tượng có nét CAM dày đè lên, nhìn rõ; Esc / bấm ra ngoài → panel ẩn, hết nét cam |
| 1119 | Bấm ô cửa trên mặt cắt triển khai của file đối tác | Chỉ ô cửa đó (khung + cánh + mã cửa, ở mọi hình) sáng cam — không sáng cả bộ; đổi Cao / Loại trên panel → nét cam theo hình mới |
| 1120 | Đang có nét cam: lăn chuột phóng / thu, rồi MOVE / grip đối tượng | Nét cam dày đều theo màn hình; lúc MOVE / grip nét cam tắt, xong lệnh hiện lại đúng chỗ mới; Ctrl+Z bình thường (nét cam không tạo bước UNDO) |
| 1121 | File đối tác: triển khai phòng P1, xem mặt cắt B (tường có cửa D1) | Chỉ MỘT cửa D1 (900, đúng chỗ trên mặt bằng), một mã "D1" |
| 1122 | Mặt cắt bất kỳ: bấm khối tường cắt / sàn / lớp gạch lát | Mỗi khối là MỘT polyline kín (Properties: Closed = Yes); hatch nằm dưới, nét sàn bê tông nằm trên nét tường |
| 1123 | Mặt cắt có tường lửng / nét thấy: chọn một nét đứng rồi xem có nét khác chồng lên (Ctrl+click / SELECTIONCYCLING) | Không có nét trùng chồng lên nhau |
| 1124 | Triển khai phòng trên file chưa có layer TPA_TK_VIEN | Không còn thông báo "không có layer TPA_TK_VIEN"; nét đứt bao phòng nằm trên layer viền của bảng ⚙ Tiêu chuẩn |
| 1125 | Tag phòng có cos (mặt bằng gốc + mặt bằng triển khai) | Chữ ±0.000 căn giữa dưới tên phòng / diện tích, ký hiệu tròn nằm bên trái chữ |
| 1126 | Bấm chọn đối tượng có mini panel (cửa, ký hiệu hướng nhìn, cos…) | Nét cam MẢNH (khoảng 2 điểm ảnh), không còn dày che hình |
| 1127 | Triển khai phòng nền đối tác với kiểu tường khác nhau ở bảng triển khai (vd. T100 / T230) | Tường cắt trên mặt cắt dùng vật liệu + hatch của kiểu tường đã chọn, giống phòng mô hình |
| 1128 | Phòng chữ L / phòng có tường giữa (như ảnh mặt cắt B, D 28/11): xem mặt cắt | Mặt cắt chỉ gồm phần phòng trên đường cắt + tường hai đầu — không còn phần phòng bên, trần không vắt qua tường, không thấy cửa phòng bên |
| 1129 | Mặt bằng phòng trên file đối tác có cột ở góc | Cột có hatch bê tông; mặt cắt qua cột thấy cột cắt có hatch |
| 1130 | Bấm lanh tô → đổi Cao trên panel → bấm vào bản vẽ → Esc | Panel đóng, hết nét sáng; Esc không làm hỏng lệnh khác (thử Esc giữa lệnh vẽ tường: chỉ hủy lệnh như thường) |
| 1131 | Bấm cửa / ký hiệu / tường có mini panel | Nét sáng là NÉT ĐỨT cam mảnh theo khung (block = khung bao), không dày, không sáng cánh / mã cửa |
| 1132 | Chọn 1 đối tượng rồi lăn chuột phóng / thu, kéo dời màn hình liên tục | Không giật, nét đứt giữ mảnh đều |
| 1133 | Quét chọn nhiều (> 30 đối tượng) khi có mini panel | Không vẽ nét sáng (AutoCAD tô vùng chọn như thường), không chậm |
| 1134 | Mặt cắt phòng file đối tác có cột ở góc (ảnh "nét này lỗi") | Không còn nét đứng cách mặt tường ~50 chạy lên vùng ty treo / đáy sàn |
| 1135 | Mặt bằng phòng file đối tác: cửa sổ trên layer chưa chỉ (2 cửa sổ liền nhau) | Cả hai cửa sổ trên layer cửa (A_Door and Window), không còn layer đồ đạc |
| 1136 | Mặt bằng phòng có cột: bấm vào cột / mở block nền (REFEDIT hoặc BEDIT TPA_TK_NEN_DOI_TAC) | Hatch cột (bê tông) nằm TRONG block nền, không còn hatch rời bên ngoài |
| 1137 | Bấm sàn / trần / lớp sàn trên mặt cắt | Không còn cả loạt nét cùng sáng xanh; chỉ nét đứt cam mảnh của đối tượng được chọn |
| 1138 | Mặt bằng phòng file đối tác: REFEDIT / BEDIT block nền | Hai block: TPA_TK_NEN_DOI_TAC (tường, cột + hatch, cửa) và TPA_TK_NEN_VATDUNG (đồ đạc); cả hai cùng cắt theo đường bao |
| 1139 | Mặt cắt phòng: bấm nét trần / ty treo | Mini panel "Trần" hiện ngay (Thạch cao / Không trần, Cao, Dày tấm, Ty treo) — không còn panel Phòng |
| 1140 | Panel Trần: đổi Cao 2800 → 2700, Enter | Trần mọi mặt cắt của phòng hạ xuống; Ctrl+Z một lần là lùi |
| 1141 | Panel Trần: bấm mắt Ty treo; chọn "Không trần" | Ty treo + nét khung xương ẩn (chỉ bộ đang bấm); không trần → mất tấm trần ở mọi mặt cắt của phòng |
| 1142 | Mặt cắt: bấm sàn (khi mô hình chưa có sàn) → panel "Sàn", đổi dày | Sàn trên / dưới dày theo số mới |
| 1143 | Mặt cắt: bấm lớp sàn → panel "Lớp sàn": sửa dày, Thêm lớp, xóa lớp | Lớp sàn mặt cắt + dày hoàn thiện đổi theo (mọi hình của phòng) |
| 1144 | Mặt cắt file đối tác: bấm tường cắt → panel "Tường", đổi Kiểu tường | Hatch / vật liệu tường nền đổi theo kiểu, mọi bộ nền đối tác |
| 1145 | Mặt cắt cắt qua cửa sổ (mô hình hoặc nền đối tác) | Có đà lanh tô DƯỚI bậu (bê tông, cao như lanh tô) + đà trên; cửa đi chỉ đà trên |
| 1146 | Panel cửa (mô hình / nền đối tác): bỏ tick "Đà dưới" / "Đà trên" | Mặt cắt bỏ đà tương ứng của cửa đó; nền đối tác theo Đồng bộ (cả mẫu) / Riêng (ô này) |
| 1147 | Panel Sàn / Trần (Cao, Dày tấm, Không trần) / Lớp sàn: đổi số rồi Enter, bấm lại cấu kiện | Hình đổi theo VÀ panel giữ số mới (trước: báo đã đổi nhưng số quay về cũ) |
| 1148 | Lớp sàn Gạch lát 10 + Vữa lót 40: đổi Gạch lát → 20 | Vữa lót tự còn 30, sàn kết cấu đứng yên; đổi Vữa lót → 60 thì sàn kết cấu hạ xuống; Thêm lớp chèn trên vữa lót, vữa lót bù |
| 1149 | Panel Trần: Không trần → Thạch cao | Không trần: mất tấm trần, ty treo, ghi chú trần ở mọi mặt cắt; bật lại: trần như cũ |
| 1150 | Mặt cắt: bấm nét len chân tường | Panel "Hoàn thiện tường": Len / Phào (mm) + nút mắt; đổi số → mọi mặt cắt của phòng; mắt → ẩn trên bộ đang bấm |
| 1151 | Panel Trần: "Không trần" | Mặt cắt không còn nét đứng dừng ở cao trần — nét thấy tường / cửa lên tới đáy sàn trên; không dim tới cao trần, không phào |
| 1152 | Bấm nét đứt bao mặt cắt (panel "Viền hình") | Có thêm nút mắt Trần · Ty treo · Len · Phào; bấm Trần khi đang không trần → trần hiện lại ở mọi mặt cắt của phòng; Len / Phào / Ty treo ẩn-hiện riêng hình đó |
| 1153 | Bấm viền mặt bằng phòng → mắt "Nét len" (và "Nét phào" nếu phòng có phào) | Hiện polyline len sát mặt tường (layer A_Len), liền quanh phòng, đứt ở cửa đi, cửa sổ không đứt |
| 1154 | BREAK / TRIM / kéo grip / xóa polyline len (vd. chỗ tủ áp tường) | Sau lệnh, len ở mọi mặt cắt của phòng ngắn lại / bỏ đúng đoạn đó; polyline vẽ lại gọn theo đoạn còn |
| 1155 | Tự vẽ PLINE / LINE trên layer A_Len (hoặc A_Phao) sát mặt tường trong mặt bằng phòng | Tool nhận thành len / phào (thay bằng nét của tool), mặt cắt có thêm đoạn đó |
| 1156 | Panel Hoàn thiện tường: nút "Đủ quanh phòng"; tắt mắt Nét len | Len / phào chạy đủ lại (cắt ở cửa đi); tắt mắt → nét ẩn nhưng mặt cắt vẫn giữ đoạn đã sửa |
| 1157 | Bấm tấm trần trên mặt cắt → panel Trần: "+ Giật cấp" | Mặt cắt có phần trần giữa cao +100 (tấm đứng ở mép, gờ hắt LED rộng 150 cao 60, ty treo theo từng cấp), dim chi tiết thêm cao cấp mới; bấm lần nữa → cấp lồng trong +200 |
| 1158 | Panel Trần: gõ số vào ô "Cấp 1" (vd. 250, hoặc -100); nút đảo / bóng đèn (hắt) / thùng rác của cấp | Mặt cắt + mặt bằng đổi theo ngay; số âm = giữa thấp hơn rìa; tắt hắt → mất gờ hắt; thùng rác → bỏ cấp |
| 1159 | Viền mặt bằng phòng → mắt "Nét trần"; mặt bằng trần (kịch bản Mặt bằng trần) hiện sẵn | Polyline giật cấp (layer A_Tran_GiatCap), nét khuất dải hắt, chữ cao trần từng vùng (+2.900…) + phần rìa |
| 1160 | Sửa polyline giật cấp bằng grip / STRETCH / vẽ polyline kín mới trên layer A_Tran_GiatCap; xóa polyline | Mặt cắt khớp hình mới, cao cấp giữ nguyên; polyline mới = cấp lồng +100; xóa = bỏ cấp |
| 1161 | Panel Trần: "+" Khe rèm (phòng có cửa sổ / không có → bấm mặt tường); sửa cỡ rộng × sâu; thùng rác | Khe rèm dọc tường cửa sổ trên mặt bằng (A_Tran_KheRem), mặt cắt có hốc 200 × 150; BREAK / TRIM nét khe → khe ngắn lại theo |
| 1162 | Panel Trần: "+" Khe LED → bấm các điểm trên mặt bằng của bộ, Enter; thùng rác xóa hết | Polyline khe LED (A_Tran_LED) = mép gờ; mặt cắt ra máng hắt (F 1190); tự vẽ PLINE trên layer A_Tran_LED trong phòng cũng nhận |
| 1163 | Panel Trần có khe rèm: gõ rộng khe nhỏ hơn (vd. 200 → 100), rồi lớn hơn (300); đổi sâu | Khe rèm vẫn còn, nét khe trên mặt bằng dời theo rộng mới, hốc trên mặt cắt hẹp / rộng theo; panel vẫn hiện thùng rác của khe rèm |
| 1164 | Bật mắt "Nét len" / "Nét trần" rồi đổi số trên panel (cao giật cấp, rộng hắt, rộng khe LED, nút "Len / phào chạy đủ quanh phòng") | Số mới giữ đúng sau khi vẽ lại (nét cũ trên mặt bằng không đè lại); sửa / xóa nét bằng lệnh CAD vẫn được đọc lại như trước |
| 1165 | Xem mặt cắt có giật cấp + khe rèm (phóng to chỗ hốc khe rèm, tấm đứng, gờ hắt) | Nét khung xương mảnh chạy liền theo cả hốc khe rèm và đi đứng sau tấm đứng giật cấp; ty treo phía trên mọi đoạn; dưới gờ hắt không còn nét trùng |
| 1166 | Mặt cắt cắt qua gờ hắt LED | Có dây LED nhỏ (20 × 10) nằm trên máng sát gờ, layer thiết bị điện (A_Elec, theo ⚙ Tiêu chuẩn) |
| 1167 | Bấm trần → panel Trần khi phòng có giật cấp / hắt / khe rèm / khe LED; bản vẽ MỚI: layer khe rèm | Nhãn chức năng đang dùng màu cam đậm, ô số chức năng chưa dùng mờ; layer A_Tran_KheRem màu 161 (bản vẽ cũ giữ màu đã có — đổi ở ⚙ Tiêu chuẩn) |
| 1168 | Bấm MỘT nét giật cấp trên mặt bằng (nét trần đang hiện) | Hiện ngay, không giật: panel Trần + mỗi cạnh một dim ảo cam tới nét song song gần nhất (tường / cấp khác / khe); polyline giữ nguyên (grip giữa cạnh kéo từng cạnh), không nét sáng cam |
| 1169 | Đang sửa: Tab (hoặc bấm số dim) → gõ số → Enter; Tab trong ô sang dim kế | Cạnh dời song song đúng số, hai cạnh kề kéo dài / cắt ngắn (vẫn kín góc); dim cập nhật; mặt cắt CHƯA đổi |
| 1170 | Đang sửa: kéo grip giữa một cạnh / MOVE; rồi Esc (hoặc bấm ra ngoài) | Sau lệnh nét vẫn được chọn + dim mới; Esc → mặt cắt cập nhật MỘT lần, nét đứt hắt về chỗ mới; Ctrl+Z lùi được |
| 1171 | Bấm nét khe LED trên mặt bằng → Tab gõ số → Esc | Khe tách thành đoạn rời có dim tới nét song song gần nhất; gõ số dời đoạn; Esc → ghép lại một khe liền, mặt cắt theo |
| 1172 | Bấm nét khe rèm trên mặt bằng → Tab → gõ rộng mới | Dim từ nét khe tới mặt tường = rộng khe; gõ số → rộng khe rèm đổi (như ô Khe rèm của panel), mặt cắt hốc theo |
| 1173 | Bấm nét giật cấp / khe LED / khe rèm rồi Esc NGAY (không sửa gì); lặp vài lần | Không vẽ lại gì (dòng lệnh không có "đã vẽ lại…"), không giật lag; panel + dim tắt |
| 1174 | Tab Triển khai → "Vẽ trần" → Giật cấp: bấm vào mặt bằng (nhiều mặt bằng), gõ cao; rồi vẽ bằng REC / PLINE / CIRCLE bất kỳ | Layer hiện hành = A_Tran_GiatCap, vẽ như AutoCAD thường (nhiều hình liên tiếp được); không vẽ lại gì giữa chừng; tab hiện "Đang vẽ: Giật cấp …", nút ✓ sáng |
| 1175 | Khe rèm (vẽ REC quanh vùng khe), Khe LED (vẽ REC từ mép gờ tới tường) → ✓ Cập nhật trần | Mặt cắt có đúng vùng giật cấp (cao đã gõ), hốc khe rèm theo khung, khe LED ra máng có dây LED; layer hiện hành trả về như cũ; nút ✓ mờ lại; vòng tròn vẫn tròn |
| 1176 | Vẽ vùng giật cấp để HỞ (PLINE không khép) rồi ✓ | Báo số nét chưa nhận; nét hở còn trên mặt bằng |
| 1177 | Mặt bằng đang ẩn nét trần → bấm Giật cấp | Tool tự bật hiện nét trần (nét cũ hiện ra) rồi mới đặt layer |
| 1178 | Đang vẽ: bấm lại đúng nút đang vẽ | Thôi vẽ, layer hiện hành trả về; nét đã vẽ còn đó, nút ✓ vẫn sáng |
| 1179 | Sửa nét trần bằng grip / MOVE / ERASE / TRIM, hoặc gõ số trên dim ảo | Không tự vẽ lại (không giật); nút ✓ sáng; bấm ✓ mặt cắt mới đổi |
| 1180 | Mở lại bản vẽ còn nét trần vẽ tay chưa cập nhật | Nút ✓ sáng sẵn; bản vẽ không có gì chờ → nút ✓ mờ |
| 1181 | (Đã thay bằng F 1190–1192) | — |
| 1182 | Khe rèm vẽ tay (REC): panel Trần hiện ô rộng = rộng khung; gõ số khác | Khung đổi rộng theo, cạnh sát tường đứng yên, mặt cắt theo; bấm cập nhật thấy nhanh hơn trước |
| 1183 | Bản vẽ triển khai thật của bạn: vẽ một nét trần → ✓ Cập nhật trần (hai lần liên tiếp) | Lần đầu sau khi cài bản mới vẽ lại cả bộ; các lần sau nhanh (khoảng 1 giây), hình không chớp lại toàn bộ |
| 1184 | Đang có TP-Arch: chọn nhiều nét (hàng trăm / nghìn) → MOVE, COPY, dán | Mượt như AutoCAD thường, không khựng |
| 1185 | MOVE một nét của mặt cắt → ✓ Cập nhật trần hoặc cập nhật khung | Nét giữ chỗ mới, không mọc thêm nét trùng |
| 1186 | Mặt cắt phòng có giật cấp / khe rèm phía sau đường cắt | Không còn nét chạy ngang trong khoảng trần ngoài hốc |
| 1187 | Mặt cắt có trần giật cấp: xem hàng dim phía trên | Dim tới các mép đổi cao của trần (không lặp dim cửa của phía dưới) |
| 1188 | Cửa đi / cửa sổ nhìn thấy trên mặt cắt; bảng Triển khai phòng tick "Mã cửa" → vẽ lại | Chỉ khung ô cửa đúng kích thước, không nét cánh / khuôn / mã; tick thì mã hiện lại |
| 1189 | Bản vẽ cũ có layer A_Tran_KheRem / A_Tran_LED: bấm nút Khe rèm hoặc ✓ | Hai layer đổi sang cùng màu A_Tran_GiatCap (vẫn là layer riêng); màu bạn tự đổi thì giữ |
| 1190 | Mặt bằng trần: bấm nút Khe LED, REC từ chỗ muốn đặt mép gờ tới tường (vẽ lố vào tường cũng được) → ✓ Cập nhật trần | Mặt cắt cắt ngang: trần trong khe cao hơn 200, tấm máng chạy vào 150, gờ cao 60 ở mép bạn vẽ, một dây LED sát gờ |
| 1191 | Khe LED chỉ vẽ MỘT đường (PLINE song song tường, hoặc chữ L quanh góc) → ✓ | Phần hở = từ đường vẽ tới tường; máng như F 1190 |
| 1192 | REC khe LED nằm giữa phòng (không chạm tường); đổi "Rộng máng LED" / "Cao khe LED" ở panel Trần | Máng chạy đủ bốn phía; mặt cắt đổi theo số; mặt bằng có dải LED nét khuất quanh khe |
| 1193 | Bản vẽ có khe LED vẽ theo kiểu cũ (đường tim) | Xóa nét cũ, vẽ lại theo F 1190; nét cũ nằm trên mặt tường không làm đổi trần |
| 1194 | Vẽ sẵn nét mẫu mặt đứng một cửa (PLINE / REC, có thể thêm hatch) ở chỗ trống. Bấm cửa nền đối tác trên mặt cắt → mini panel Cửa → ô **Mặt đứng** → quét nét mẫu | Cửa trên mọi mặt cắt nhìn thấy nó đổi thành hình mẫu, giãn đúng rộng × cao cửa; ảnh nhỏ trong ô hiện hình mẫu |
| 1195 | Như F 1194 nhưng mẫu có hatch mẫu lạ (vd. ANSI32) | Dòng lệnh hỏi vật liệu cho hatch → chọn (vd. DA) → hatch vẽ theo vật liệu; lần sau cùng mẫu hatch không hỏi lại |
| 1196 | Ô **Mặt cắt** → quét mẫu mặt cắt (bên trái nét mẫu = phía cửa mở); đổi **Trong tường** Phía mở / Giữa / Phía kia | Mặt cắt qua cửa hiện mẫu, giữ chiều sâu mẫu, sát mặt tường phía mở rồi dời theo lựa chọn; lanh tô vẫn còn |
| 1197 | Panel cửa gạt **Riêng** rồi chọn mẫu khác / bấm thùng rác ở một ô mẫu | Chỉ ô cửa đó đổi; gạt Đồng bộ lại → theo mẫu chung. Thùng rác → mặt đó về hình mặc định |
| 1198 | Gõ `TPA_DOOR_SAMPLE` → bấm cửa trên hình triển khai → B / D / C → quét nét | Như bấm ô trên panel |
| 1199 | Mở BEDIT block `<Mã>_CUA_D1_MD`, sửa nét, đóng lưu → ⟳ | Mọi cửa D1 hiện hình đã sửa; tool không vẽ đè (tới khi chọn mẫu khác) |
| 1200 | Bấm cửa nền đối tác → ô **Mặt bằng** → quét nét mẫu mặt bằng (khuôn, cánh, cung) → bấm gần góc bản lề phía cửa mở | Mặt bằng phòng triển khai: mọi ô cùng mẫu block vẽ cửa theo mẫu, đúng bản lề / hướng mở / rộng ô; mặt bằng GỐC của đối tác không đổi |
| 1201 | Bấm một cửa do tool vẽ (mặt bằng tầng) → mini panel Cửa có hàng Mẫu cửa → ô Mặt bằng → quét mẫu + bấm góc bản lề | Ký hiệu mọi cửa cùng kiểu trên mặt bằng tầng đổi theo mẫu (giãn đúng rộng từng cửa, lật theo bản lề / hướng mở) |
| 1202 | Như F 1201 với ô Mặt đứng / Mặt cắt, rồi xem mặt cắt triển khai phòng có cửa đó | Mặt cắt hiện block mẫu như cửa nền đối tác (F 1194, F 1196) |
| 1203 | Cửa tool vẽ: bấm thùng rác ở ô mẫu; đổi Trong tường Phía mở / Giữa / Phía kia | Mặt đó về hình mặc định; mẫu mặt bằng / mặt cắt dời trong bề dày tường |
| 1204 | Chọn mẫu một mặt cửa (F 1194) → nhìn ô mẫu trên mini panel | Ô hiện hình thu nhỏ của mẫu (không còn ô trống có thùng rác) |
| 1205 | Mẫu cửa sổ nhiều cánh có khung giữa / đố 80 → cửa trên bản vẽ rộng hơn mẫu | Khuôn, khung giữa, đố vẫn 80; chỉ ô kính / pano rộng ra |
| 1206 | Mẫu có hatch kính (vd. GOST_GLASS góc 45°) | Hatch trên mặt cắt giữ đúng mẫu, góc, mật độ như mẫu vẽ; nét mảnh (layer hatch); không còn hỏi vật liệu |
| 1207 | Nền đối tác có 2 ô cùng block cửa nhưng rộng 800 và 900 → triển khai | Hai mã khác nhau (D1, D2) trên mặt bằng / mặt cắt / mini panel; block mẫu `<Mã>_CUA_D2_…` riêng |
| 1208 | Trên MẶT BẰNG phòng triển khai (nền đối tác) bấm vào nét cửa | Mini panel Cửa hiện (đúng mã); ô Mặt bằng chọn mẫu được ngay từ đây |
| 1209 | Bấm chọn tường / cửa / sàn / dầm… bất kỳ do tool vẽ | KHÔNG còn nét đứt cam quanh đối tượng; mini panel hiện như cũ, không giật |
| 1210 | ⚙ Tiêu chuẩn › Vật liệu (bản vẽ cũ) | Có thêm "Kính / gương" hatch AR-RROOF; xóa đi, mở lại bản vẽ → không tự thêm lại |
| 1211 | Bấm cửa (nền đối tác hoặc tool vẽ) → nhìn đầu mini panel | Cạnh chữ "Cửa" là MÃ cửa (D1, S1…) chữ cam, không còn "Mẫu D1_plan" |
| 1212 | Ô mẫu đã có hình → bấm ↔ / ↕ / ⟲ dưới ô | Hình trong ô + cửa trên bản vẽ lật / xoay ngay, không phải chọn lại mẫu |
| 1213 | Mẫu mặt bằng CỬA SỔ (không có cung): ô Mặt bằng → quét → bấm góc ở mặt tường | Mặt bằng phòng: cửa sổ nằm trong bề dày tường, đúng rộng ô, khớp mặt cắt (không phóng to / lệch ra ngoài) |
| 1214 | Bấm ô mẫu → quét nét / bấm góc bản lề | Dòng chữ nhắc màu cam chạy ngay cạnh con trỏ (cả khi tắt F12) |
| 1215 | Panel cửa có mẫu → bấm nút Lưu (đĩa) cạnh "Mẫu cửa" | Báo "Đã lưu vào thư viện: D1 900×2200"; ô chọn bên cạnh có mẫu đó |
| 1216 | Bấm cửa KHÁC (cùng hoặc khác bản vẽ) → ô thư viện → chọn mẫu đã lưu | Cửa đó nhận đủ 3 mặt mẫu + vị trí trong tường (Đồng bộ: mọi cửa cùng kiểu) |
| 1217 | Ô Mặt đứng → quét MỘT block động cửa (vd. block mặt đứng cửa có tham số rộng / cao) | Dòng lệnh báo "mẫu là block động … (rộng = …, cao = …)"; mặt đứng mọi cửa cùng kiểu dùng chính block đó, đúng rộng / cao từng cửa |
| 1218 | Như 1217 nhưng cửa khác cỡ (D1 / D2) | Mỗi cỡ một block, khuôn / cánh / bản lề kéo theo tham số của block (không méo nét) |
| 1219 | BEDIT block `<Mã>_CUA_D1_MD` (hoặc _MC) → thêm / sửa nét → đóng Block Editor, Lưu | Tool tự báo "đọc lại block cửa sửa tay: D1 …", mọi cửa D1 (và D2, D3 cùng kiểu) đổi theo |
| 1220 | Ngay sau 1219 bấm Ctrl+Z một lần | Lùi cả lần sửa block lẫn lần tool đọc lại |
| 1221 | Cửa do tool vẽ (module Tường) có mẫu mặt đứng → BEDIT block mặt đứng của nó trên bộ triển khai → đóng | Kiểu cửa đó nhận mẫu mới, mọi cửa cùng kiểu đổi |
| 1222 | File đối tác (kiểu chữ SHX) → bấm ô mẫu, rê chuột | Chữ nhắc cam đọc đủ tiếng Việt, nằm PHÍA TRÊN con trỏ, không bị ô nhắc của AutoCAD che |
| 1223 | Ô Mặt đứng → quét một block động như thường (không gõ gì) | Mẫu bung thành nét như trước, KHÔNG báo "mẫu là block động" |
| 1224 | Ô Mặt đứng → gõ D (hoặc bấm "D Block động" ở dòng lệnh) → chọn block động → Enter | Báo "mẫu là block động … (rộng = …, cao = …)", cửa dùng chính block đó; gõ D lần nữa trước khi chọn = về nét thường |
| 1225 | File tổng có xref mặt bằng → tab Triển khai › Mặt bằng xref › Chuẩn hóa xref → bấm vào xref | Hỏi tầng (Enter = tầng đang vẽ), báo đã sao lưu vào Documents\TPArch\Ban goc xref, file xref mở thành tab mới |
| 1226 | Bấm block thường (không phải xref) / xref đang mở ở máy khác | Báo rõ, không mở, không ghi |
| 1227 | Trong tab xref → Tường → bấm 1 nét tường + 1 hatch tường (thêm layer tường khác nếu có) → Enter | Hình tạm cam đúng các tường, đỏ ở chỗ tường hình đặc biệt; dòng lệnh báo số tường + bề dày |
| 1228 | Bấm V (Vẽ) | Tường chuẩn đúng bề dày (cả số lẻ), góc nối kín, hatch theo vật liệu tool; nét + hatch gốc đã chuyển thành tường bị xóa; chỗ tường vát giữ nguyên nét gốc |
| 1229 | Bấm Xong | Tab xref đóng (đã lưu, giữ tên file), về file tổng, xref tự tải lại thấy tường mới; mở lại Chuẩn hóa xref không hỏi tầng nữa, không sao lưu lần hai |
| 1230 | Chuẩn hóa xref → Hủy | Tab đóng, file xref không đổi |
| 1231 | Trong tab xref (đã bấm Tường) → Cửa → bấm một block cửa đi | Hỏi "Block … là [D Cửa đi / S Cửa sổ / L Ô trống / B Bỏ qua]" → Enter → hỏi Cao ô cửa → Enter |
| 1232 | Bấm tiếp một cửa sổ (kể cả cửa sổ nằm trọn trong tường) → S → Enter → Enter → Enter (xong) | Hình tạm cam đúng các ô cửa, đỏ ở block không nằm trên tường; dòng lệnh báo số cửa |
| 1233 | Bấm V (Vẽ) | Tường khoét đúng ô cửa, hình cửa trên mặt bằng giống hình block cũ, block cũ bị xóa; cửa cùng mẫu cùng bề rộng cùng mã (D…, S…), khác bề rộng khác mã |
| 1234 | Bấm vào một cửa vừa đặt | Mini panel cửa hiện mã, kích thước, loại; đổi bề rộng / lật bản lề chạy như cửa tool vẽ |
| 1235 | Bấm Cửa lần nữa → Enter (không bấm gì) → V | Dùng các mẫu đã nhớ; không đặt chồng cửa đã có |
| 1236 | Bấm Xong → trên file tổng mở bảng kiểu cửa | Có các mã cửa mới (D…, S…); chuẩn hóa xref tầng khác có cùng block cùng cỡ → ra đúng mã cũ, không trùng mã khác kiểu |
| 1237 | File xref mẫu (ABC_MB_T1_XREF) → Chuẩn hóa xref → Tường → Enter → V | Tường mặt tiền vát + hộp trong tường sau + gờ góc phải thành tường tool đúng hình nét gốc (hatch tool); KHÔNG còn hatch / nét tường đối tác (trừ nét gãy cầu thang) |
| 1238 | Soi các góc: góc phải dưới (tường ngắn chữ L), góc trái dưới (tường biên + hộp kỹ thuật), mặt tiền chạm các vách | Đủ hai nhánh chữ L, tường biên chạy tới mặt tiền, vách và mặt tiền liền một vùng (không nét chia) |
| 1239 | Bấm tường mặt tiền vát | Mini panel tường hiện; tim nét đứt cam mảnh dọc tường; mặt cắt qua mặt tiền (Triển khai) cắt đúng bề dày tại chỗ cắt |
| 1240 | Gõ TR1 / F1 / BR1 lên tường mặt tiền vát | Báo "Tường vùng tự do … chưa sửa được bằng lệnh này", tường không đổi; MOVE / COPY vùng tường vẫn được |
| 1241 | Cửa → bấm D1_plan, Vach kinh_sec (S), 2C ACTION, D2b_acd (S) → Enter → V | Đặt đủ cửa kể cả cửa sổ góc trên phải (giữa tường 200 và vách 100) và 2 cửa sổ tường trái; nét khung cửa sổ rời bị xóa |
| 1242 | Nhìn bản vẽ sau khi vẽ tường (bản vẽ mới hoặc bản vẽ cũ có tường) | KHÔNG thấy nét tim tường; layer A_Wall_Center tắt; lưới trục A_Grid vẫn hiện bình thường |
| 1243 | Bấm vào một tường → Delete | Chỉ tường đó bị xóa (cùng cửa của nó), các tường cùng vùng còn nguyên, vùng hatch vẽ lại liền; Ctrl+Z một lần → tường trở lại |
| 1244 | Bật layer A_Wall_Center | Nét tim hiện lại (đối tác sửa bằng nét tim như trước); tool không tự tắt lại |
| 1245 | File xref mẫu (bản gốc) → Chuẩn hóa xref → Tường → Enter → V; soi cột trục 2/B (chỗ ảnh 2 có mẩu răng) | Không còn mẩu tường mỏng; dòng lệnh báo "nắn … nét hở / lệch / xiên dưới 2 mm"; nét mặt trong tường sau (xiên) bị xóa |
| 1246 | Soi chỗ tường gãy khúc góc phải (ảnh 1) | Vách 100 chạy tới mặt ngoài tường trên, tường dưới chạm vách: hatch liền kín, không mẩu hở, không nét chia ngang qua tường |
| 1247 | Bấm vài tường bất kỳ → xem mini panel | Bề dày đúng số tròn (100 / 150 / 200), không còn 199,8 / 201,4 / 100,6 |
| 1248 | Nét thấy → bấm gờ bệ cửa sổ ngoài tường trục 1 → P → bấm thêm một nét ở layer khác → Enter → Enter → V | Hình tạm cam trước khi vẽ; nét thấy thành polyline liền trên layer A_Seen, hai đầu chạm đúng mặt tường; nét gốc bị xóa |
| 1249 | Bấm vào một nét thấy vừa vẽ | Mini panel "Nét thấy" hiện ô Loại nét; đổi sang Nét khuất → nét sang layer A_Hidden Line (nét đứt) ngay; Ctrl+Z một lần → về như cũ |
| 1250 | Bấm Nét thấy lần nữa → Enter (không bấm gì) | Dùng layer đã nhớ, không hỏi lại |
| 1251 | Chọn một tường có trát cạnh tường khác có trát | Dim ảo đo từ mặt lớp vữa tới mặt lớp vữa (nhỏ hơn trước 2 × 15); gõ số trên dim → khoảng thông thủy giữa hai lớp vữa đúng số gõ |
| 1252 | Vẽ tường (kiểu có trát) → trên mini panel bỏ tích "Đầu" ở hàng Vữa đầu → vẽ xong → vẽ tường khác | Tường thứ hai vẫn không có vữa bọc đầu (ô Đầu vẫn bỏ tích); đóng / mở AutoCAD vẫn nhớ |
| 1253 | Bấm một tường T100 → nút Kiểu trên mini panel | Bảng kiểu tường mở, chọn sẵn đúng T100 (danh sách cuộn tới T100); tương tự cửa D1 → bảng kiểu cửa chọn sẵn D1 |
| 1254 | Vẽ một tường cắt qua cột / đặt cạnh đồ nội thất | Tường (hatch + nét) nằm DƯỚI cột, cửa, đồ, chữ (không che) |
| 1255 | Bản vẽ có nhiều nhóm tường rời nhau → sửa / xóa một tường của một nhóm | Chỉ vùng tường của nhóm đó vẽ lại; các nhóm khác giữ nguyên (chọn thử: handle / hatch không đổi, không nháy) |
| 1256 | Sau 1245–1255: U / Ctrl+Z từng bước, Esc, Space | Mỗi lệnh lùi một lần đúng như trước, không lỗi |
| 1257 | File xref gốc → Tường → V → Cửa (đủ mẫu) → V; soi chỗ tường gãy khúc góc phải (ảnh 1 ngày 02/12) | Tường vẫn liền như sau bước Tường: không vùng thủng, không hai tường chồng; dòng lệnh báo "nối 1 khe tường" |
| 1258 | Soi cửa sổ góc phải (Vach kinh_sec, ảnh 2) | Có nét mặt trong tường chạy qua ô cửa (layer A_Seen); bấm vào nét → mini panel Loại nét |
| 1259 | Bấm một tường → xem dim tạm tới tường bên cạnh | Số dim là số nguyên (vd. 2600, không còn 2599,9) |
| 1260 | Bấm một cửa vừa chuẩn hóa → dim tạm tới nách | Số nguyên (vd. 382, không còn 382,2) |
| 1261 | Lệnh LAYON (hoặc bật layer A_Wall_Center) | Nét tim tường KHÔNG hiện; bấm một tường → chỉ tim của tường đó hiện nét đứt cam; bỏ chọn → mất |
| 1262 | Mở bản vẽ cũ có nét tim đang hiện → sửa / vẽ một tường | Nét tim cả tầng đó ẩn; tường vẫn bấm, sửa, xóa (Delete), CO1 chép như trước |
| 1263 | File xref gốc → Chuẩn hóa xref → Tường → V → Cột → bấm một nét cột (nằm trong block cột) → Enter → V | 10 cột tool đúng chỗ, đúng tiết diện; tường dừng ở mặt cột; hatch + nét cột cũ (cả block) biến mất |
| 1264 | Bấm một cột vừa tạo | Mini panel cột: kiểu C… đúng tiết diện, tầng đang vẽ, cao theo tầng; đổi kiểu áp ngay |
| 1265 | Bấm Cột lần nữa → Enter → V | Báo không có cột mới (chỗ đã có cột), không đặt chồng |
| 1266 | Trục → bấm một nét trục → bấm một bóng trục → Enter → V | Lưới tool 7 trục tên 1–5, A, B đúng như bóng cũ; trục A xiên đúng chỗ; bóng trục 1–5 nằm ngoài nhà; nét trục + bóng cũ biến mất |
| 1267 | Bấm một trục → mini panel trục | Tên, khoảng cách tới trục trước là số nguyên (vd. 3600, không 3599,9) |
| 1268 | Bấm Xong → trên file tổng mở bảng lưới (Lưới trục) | Lưới chung dự án là lưới vừa dựng trong xref (cùng tên trục) |
| 1269 | Sau 1263–1268: U / Ctrl+Z từng lệnh | Mỗi lệnh lùi một lần, cột / lưới / nét cũ trở lại đúng |
| 1270 | File xref có nét / layer rác ở xa → Chuẩn hóa xref → Phạm vi → kéo khung quanh mặt bằng → V | Hình tạm cam khung phạm vi + khung các vật ngoài; dòng nhắc kể số + layer; V xóa hết phần nằm trọn ngoài, vật vắt qua ranh còn; U lấy lại |
| 1271 | Phạm vi → gõ D → bấm 4–6 điểm quanh mặt bằng lệch → Enter → V; bấm Phạm vi lần nữa | Xóa theo đa giác; lần sau mở thẳng kiểu đa giác (K về khung) |
| 1272 | Phạm vi → Tường → V (file mẫu, chỗ hộp gen + cột trên tường sau) | Không còn hộp lồi dưới tường cạnh hộp gen |
| 1273 | Chỗ gờ chữ L cạnh cột góc phải dưới (sau Tường + Cột) | Hốc nhỏ giữa gờ và cột vẫn TRỐNG; gờ trên đỉnh cột có hatch |
| 1274 | Vách mỏng có gờ nhỏ bên trái + chân vách chạm mặt tiền | Vách, gờ, mặt tiền liền một khối (không nét chia ở chỗ giáp) |
| 1275 | Cửa D4 trên vách mỏng: MOVE / grip dời cửa dọc vách | Ô cửa trên tường đi theo cửa; không còn hatch đè lên cửa / khe hở ở chỗ cũ |
| 1276 | Cửa sổ S2 (cửa sổ đối tác đặt giữa tường): bấm → mini panel → Trong tường: Phía mở / Giữa / Phía kia | Mặc định "Giữa" đúng như hình gốc; bấm Phía mở / Phía kia → cửa sổ dời sát mặt tường tương ứng |
| 1277 | File KIMTON (mở lại BẢN GỐC trong Tài liệu\TPArch\Ban goc xref) → Chuẩn hóa xref → Tường → V | Góc tường 200 → 100 cạnh cửa (ảnh 1–2) kín, không hở góc; tường xiên trái liền một dải qua chỗ vách cửa chạm (ảnh 5–6) |
| 1278 | Sau 1277: Cửa → bấm một cửa đi + một cửa sổ mẫu → Enter → V | Dòng nhắc "Tìm được … cửa" không còn block đỏ trên tường xiên; cả 3 cửa sổ trên tường xiên phía trên (ảnh 7) thành cửa sổ tool |
| 1279 | Cửa đi có khuôn sát mặt kia tường 200 (ảnh 3, cửa dưới) | Khuôn nằm TRONG tường, sát mặt kia như hình gốc; cánh mở đúng phía |
| 1280 | Cửa đi khuôn đầy tường 100 cùng cỡ 920 (ảnh 1) | Khuôn nằm trong tường, không lệch ra ngoài; mã kiểu khác cửa ở 1279 (D5 / D6) |
| 1281 | Cửa cạnh tường dọc 200 → vách 100 (ảnh 3–4, cửa phải) | Không còn hở góc dưới khuôn cửa |
| 1282 | Bấm tường xiên có cửa sổ → kéo grip / MOVE cửa sổ dọc tường | Ô cửa đi theo, tường xiên không gãy thêm |
| 1283 | Sau 1277–1282: U / Ctrl+Z từng lệnh | Mỗi lệnh lùi một lần, nét / block đối tác trở lại |
| 1284 | File tổng có xref đã chuẩn hóa (Tường + Cửa + Cột, bấm Xong) → Triển khai phòng → bấm vào trong một phòng của xref | Dò được phòng (không hỏi "Nền đối tác"), ra bộ: mặt bằng + mặt cắt + khung như phòng thường |
| 1285 | Mặt bằng phòng của bộ ở 1284 | Là xref cắt theo nét đứt bao phòng: tường + hatch, cửa, cột đúng chỗ, không có nét tường vẽ chồng; dim + tên phòng như cũ |
| 1286 | Mặt cắt của bộ ở 1284 | Tường cắt có hatch, cửa đi / cửa sổ đúng chỗ, sàn / trần / cos / ghi chú như phòng thường |
| 1287 | Phòng có cột ở giữa cạnh tường (tường đối tác dừng hai bên cột) | Vẫn dò được phòng kín (khe cột tự khép) |
| 1288 | Mở tab xref (Chuẩn hóa xref) → dời / xóa một vách → Xong → về file tổng → ⟳ bộ ở 1284 | Mặt bằng + mặt cắt đổi theo vách mới |
| 1289 | File tổng có đồ nội thất trong phòng (không nằm trong xref) → triển khai | Đồ vẫn hiện trên mặt bằng phòng như phòng thường |
| 1290 | Bấm vào chỗ trống của hình xref trên mặt bằng triển khai | Chọn như block thường (MOVE / grip được), không lỗi; U lùi bộ triển khai một lần |
| 1291 | Bấm nét tường → kéo một GÓC (grip đỉnh) lệch ra | Tường thành đúng hình đó (tường tự do), tường nối bên cạnh giữ nguyên; không bị trả về; U một lần về như cũ |
| 1292 | Tường T200: kéo grip GIỮA cạnh cho dày 300 | Tường chuẩn dày 300, có kiểu mới tên đúng (vd. T300, có vữa thì cộng vữa) trong danh sách kiểu; kéo tường khác cùng dày → dùng lại kiểu đó |
| 1293 | Tường gấp khúc / tường kín: kéo một cạnh | Chỉ đoạn đó đổi; các đoạn khác giữ |
| 1294 | Thêm đỉnh vào cạnh tường rồi kéo (PEDIT / Ctrl trên grip) | Tường theo hình mới |
| 1295 | Tường tự do có cửa: kéo tiếp, rồi dời cửa | Cửa vẫn cắt thân tường, vữa bám theo hình |
| 1296 | MOVE, ROTATE, MIRROR (xóa gốc và giữ gốc) vùng tường; COPY, ARRAY; Ctrl+X rồi Ctrl+V | Tường đi theo / có tường mới thật (bấm vào hiện mini panel), cửa đi kèm; không báo "bỏ bản sao" |
| 1297 | Bấm nét tường rồi Delete; gõ E rồi bấm nét tường; quét khung rồi Delete | Bấm: mất đúng tường đó. Quét khung: mất mọi tường của các nét nằm trong vùng chọn |
| 1298 | EXPLODE nét tường | Tường không mất (vùng vẽ lại) |
| 1299 | Đầu tường có vữa hai loại (trong / ngoài) | Vữa là MỘT nét liền, không còn nét chia đôi ở giữa; không vẽ lại nét lõi |
| 1300 | Kéo cửa ra hẳn ngoài tường; kéo cửa sang tường khác; SCALE cửa | Ngoài tường: ô cửa khép, cửa đứng riêng đúng chỗ đặt (vẫn bấm ra bảng Cửa). Tường khác: thành cửa của tường đó. SCALE: đổi bề rộng |
| 1301 | Cột tool: BEDIT thêm tham số Stretch (block động) → kéo tay nắm → ⟳ Cập nhật tất cả | Vẫn là block động, kích thước giữ, kiểu cột mới đúng cỡ; tường quanh cột theo |
| 1302 | SCALE cột, SCALE dầm, SCALE sàn | Kích thước nhận theo, không bị trả về |
| 1303 | COPY tên bản vẽ / khung mặt cắt; ROTATE khung trích đoạn | Bản chép còn nguyên (block thường); khung xoay giữ nguyên |
| 1304 | Bấm ⟳ khi không sửa gì | Cửa, cột, vùng tường, block khác không đổi; U về một lần |
| 1305 | File tổng có xref đã chuẩn hóa + bộ triển khai: bấm cửa trên MẶT CẮT (như ảnh 02/12) | Hiện mini panel Cửa (mã, Cửa đi / Cửa sổ / Ô trống, cao, bậu, lanh tô, 3 mẫu, thư viện, Trong tường, nút Sửa trong xref) |
| 1306 | Trên panel: đổi cao 2050 | Mọi cửa cùng mã trên mặt cắt / mặt đứng đổi ngay; nút Cập nhật xref (tab Triển khai) sáng, có số; U một lần → về như cũ, nút tối |
| 1307 | Bấm Riêng rồi đổi bậu; sau đó bấm Đồng bộ | Riêng: chỉ cửa đó đổi. Đồng bộ: về số của kiểu |
| 1308 | Đổi Cửa đi → Cửa sổ | Mặt cắt ra khung + kính, mã D… thành S… (mọi cửa cùng mã) |
| 1309 | Bấm ô Mặt cắt / Mặt đứng → quét nét mẫu; bấm mẫu thư viện; Trong tường Giữa / Phía kia | Cửa trên hình theo mẫu như cửa nền đối tác |
| 1310 | Bấm cửa trên MẶT BẰNG triển khai (hình xref), và bấm cửa trên xref gốc ở file tổng | Cùng panel Cửa, đúng mã cửa dưới con trỏ |
| 1311 | Bấm nút Cập nhật xref khi sáng | File xref tự mở, ghi, lưu, đóng, tải lại; nút tối; mở xref ra xem: cửa đúng số vừa sửa; hình triển khai giữ nguyên |
| 1312 | Đang mở file xref ở tab khác (tự mở) rồi bấm Cập nhật xref | Báo file đang mở, không ghi, nút vẫn sáng |
| 1313 | Panel cửa → Sửa trong xref | Mở tab xref, zoom tới và chọn sẵn đúng cửa, hiện mini panel cửa gốc + dim; đổi rộng / dời; Xong → về file tổng, hình triển khai đổi theo |
| 1314 | Bấm tường / cột trên mặt cắt hoặc mặt bằng triển khai → thông báo Sửa trong xref | Mở tab xref, chọn sẵn tường / cột, mini panel của nó; sửa → Xong → hình đổi theo |
| 1315 | Có sửa chờ → bấm Chuẩn hóa xref (hoặc Sửa trong xref) → Hủy; rồi lại mở → Xong | Hủy: file xref không đổi, nút vẫn sáng. Xong: đã ghi, nút tối |
| 1316 | Bộ triển khai có mặt bằng trần / lát sàn trên xref | Không còn đồ, chữ, dim của đối tác: chỉ tường / cửa / cột / trần vẽ theo dữ liệu. Mặt bằng chính vẫn là xref cắt |
| 1317 | File tổng có xref đã chuẩn hóa, bản vẽ có bộ triển khai CŨ: mở, sửa gì đó hoặc bấm ⟳ | Mặt bằng trích đoạn nhìn như cũ (đúng chỗ, cắt đúng đường bao); bấm vào → Properties ghi External Reference đúng tên xref, không còn block TK_XREF_ |
| 1318 | Triển khai phòng MỚI trên xref (cả xref dời / xoay) | Mặt bằng trích đoạn là chính xref, đúng vị trí so với dim / viền; mặt cắt, dò phòng không đổi (không thành hai lớp tường) |
| 1319 | Bấm cửa trên mặt bằng trích đoạn đó; bấm tường / cột | Cửa: panel Cửa đúng mã; tường / cột: thông báo Sửa trong xref |
| 1320 | Quét chọn cả cụm mặt bằng (hình + dim + viền, KHÔNG tên) → COPY ra chỗ trống | Chép được, hình gốc còn nguyên; báo "Hình vừa chép: độc lập với hình gốc"; Ctrl+Z một lần mất cả cụm chép |
| 1321 | COPY cả cụm kèm tên mặt bằng; COPY nhiều bản một lệnh (kết thúc bằng Enter và bằng Esc) | Như 1320, mỗi bản độc lập, hình gốc không mất nét |
| 1322 | Bấm VIỀN cụm chép (ngoài khung tên): tắt / mở Tag phòng, Cos, Nét len, đổi Tỷ lệ hình | Panel Viền hình hiện; chỉ cụm chép đổi, hình gốc đứng yên. Bấm viền hình gốc: chỉ hình gốc đổi |
| 1323 | Trên cụm chép: bấm cửa, dim, ký hiệu hướng nhìn; MOVE cả cụm, MOVE riêng một dim rồi ⟳ | Panel như hình gốc; chỗ đã dời giữ nguyên |
| 1324 | Đổi cao cửa trên mặt cắt (hoặc sửa xref → Xong) | Cả hình gốc lẫn cụm chép đổi theo |
| 1325 | Xóa cụm chép rồi ⟳; CẮT (Ctrl+X) cụm gốc → dán chỗ khác rồi ⟳; COPY riêng vài dim | Cụm xóa không hiện lại; cụm dán vẫn điều khiển được; dim chép là dim thường, không bị xóa |
| 1326 | File tổng MỚI (chưa từng mở tab xref): XATTACH mặt bằng xref đã chuẩn hóa → Triển khai phòng, bấm vào một phòng trong xref | Dò được phòng ngay, bộ triển khai có mặt bằng xref + mặt cắt tường / cửa — không cần mở tab xref trước |
| 1327 | File KIMTON_T3: XÓA bộ triển khai P1 cũ + tường tool bao P1 (hình chữ nhật 6420 × 2100 tool tự dựng ở file tổng), rồi Triển khai phòng lại P1 và một phòng khác trong xref | Mặt bằng phòng hiện CHÍNH nét xref cắt theo đường bao + dim tường; mặt cắt có tường / cửa của xref; phòng mới cũng vậy |
| 1328 | File tổng có xref đã chuẩn hóa: Triển khai phòng bấm vào phòng trong xref (kể cả khi đã đổi / nhận lại tầng ở file tổng) | KHÔNG hiện bảng hỏi dựng tường bao, không có tường tool mới ở file tổng — bộ dùng tường của xref |
| 1330 | Mở KIMTON_T3_MB (lưới đã vẽ A–D, 1'–4 nhưng palette Lưới trục chung hiện 1–4 · A–C) | Icon Đồng bộ (hai mũi tên vòng, cạnh ô tầng) SÁNG; rê chuột: "Lưới trục: nhận lưới đã vẽ trong bản vẽ (9 trục…)"; bấm → palette hiện đúng 9 trục; bản vẽ KHÔNG đổi gì; Ctrl+Z một lần lùi lại |
| 1331 | Ở MB vừa nhận lưới: Ctrl+S, sang tab KIMTON_T3 (file tổng) | Icon file tổng sáng: "Lưới: thêm trục …" (từ KIMTON_T3_MB.dwg); chưa bấm → không có gì đổi; bấm → palette file tổng có lưới 9 trục, bản vẽ file tổng giữ nguyên, dòng lệnh nhắc "bấm ⟳ nếu muốn vẽ lại" |
| 1332 | Ở file tổng đổi cos một tầng (Thiết lập tầng) → Ctrl+S → sang tab MB | Icon MB sáng "Tầng …: cos … → …" (từ KIMTON_T3.dwg); bấm → palette MB có cos mới; tường / lưới / ký hiệu trong MB KHÔNG vẽ lại |
| 1333 | Ngược lại: ở MB đổi lưới (thêm trục bằng bảng lưới / grip trục) → Ctrl+S → sang file tổng | File tổng báo đúng thay đổi lưới, bấm nhận được — cập nhật cả hai chiều |
| 1334 | Ở file tổng đổi màu layer / vật liệu trong ⚙ Tiêu chuẩn → sang tab MB | Không còn tự đồng bộ ngầm: icon MB sáng "⚙ Tiêu chuẩn"; bấm → ⚙ của MB giống file tổng, nét đã vẽ giữ nguyên |
| 1335 | Đang vẽ / sửa / dời đối tượng (MOVE, grip, xóa, U, Ctrl+Z, REDO) trong file có bộ | Như không có TP-Arch: không lệnh nào tự chạy, Ctrl+Z một lần lùi đúng một thao tác, REDO chạy được |
| 1336 | Đóng hết; mở RIÊNG MB (file tổng không mở) sau khi đã sửa + lưu file tổng | MB vẫn báo thay đổi của file tổng (tool đọc file tổng trên ổ đĩa, không mở tab) |
| 1337 | Chuẩn hóa xref (mở tab) trên xref ĐÃ có lưới / tầng riêng | Lưới / tầng của xref giữ nguyên (không bị file tổng đè); chỉ mục xref chưa có được điền; khác nhau → icon báo |
| 1338 | Mở các file trên bằng AutoCAD KHÔNG cài tool (hoặc DWG TrueView); AUDIT; Save As 2013 rồi mở lại bằng tool | Không thông báo proxy / lỗi; AUDIT 0 lỗi; mở lại vẫn cùng bộ |
| 1339 | Triển khai phòng (bấm nhanh, mẫu có chọn "Mặt bằng lát sàn") vào một phòng mới; rồi chạy lại, gõ B mở bảng | Bấm nhanh: bộ KHÔNG có tờ lát sàn. Bảng: dòng lát sàn hiện nhưng bỏ chọn sẵn; tích → bộ có tờ lát sàn; ⟳ bộ đó vẫn giữ tờ lát sàn |
| 1340 | ABC_HOUSE: xóa bộ P2 (phòng chữ L) rồi Triển khai phòng lại P2; thử thêm một phòng nhiều góc khác | Không còn dòng "Chưa chèn được xref … (InvalidInput)"; mặt bằng phòng có nét xref cắt theo đường bao, nét đứt bao phòng không gãy vụn |
| 1341 | ABC_HOUSE: triển khai lại P2 (phòng chữ L có tường ngoài hơi xiên) | Nét đứt bao phòng / đường cắt xref: cạnh theo tường xiên là MỘT nét thẳng song song tường, không gãy khúc ngang + xiên |
| 1342 | Cùng bộ P2: xem dim mặt bằng phòng + dim mặt cắt | Dim thẳng theo phương chính của phòng (ngang / đứng), không xiên |
| 1344 | KIMTON_T3: ⟳ bộ có Mặt cắt B (tường 100 bị cắt giữa phòng, cửa 2800 phía sau) | Cửa, nét thấy, lớp sàn, tấm trần, hatch ty treo DỪNG ở hai mặt tường cắt, không vẽ xuyên tường; không nét trùng |
| 1345 | Bấm viền Mặt cắt B → panel viền → bật "Nét khuất"; rồi tắt | Bật: phần cửa / nét thấy bị tường che + cột / dầm sau tường hiện nét đứt (layer nét khuất); tắt: mất hẳn. Ctrl+Z lùi một bước |
| 1346 | KIMTON_T3: triển khai lại phòng có cột 900 × 300 nhô vào từ tường trái | Nét đứt bao phòng / viền mặt bằng thẳng, không còn "ngón" thọc vào cột |
| 1347 | Mở xref KIMTON_T3_MB → ⟳ Tường (vẽ lại tường) → lưu → về file tổng, tải lại xref | Hatch / nét tường dừng ở mặt cột (cột 600 × 200 trong tường, cột 300 × 500 nhô) — không còn chạy xuyên cột |
| 1351 | Phòng chữ L (như P1) → ⟳ triển khai → MẶT BẰNG | Hàng dim ngoài viền có mép gấp khúc (góc trong chữ L) và cửa ở cạnh thụt vào, ở phía gần hơn; không có dim trong lòng phòng |
| 1352 | Cùng bộ → MẶT CẮT có nét thấy (mép tường / cột phía sau) + cửa lệch phải (như MẶT CẮT D) | Hàng dim dưới có mép nét thấy; cao cửa (2400 / 400…) ở cột dim BÊN PHẢI; cửa sổ treo cao dim ở hàng trên |
| 1353 | File tổng ABC (xref ABC_MB_T1_XREF cùng thư mục) — để AutoCAD lưu tự động (hoặc đặt SAVETIME = 1, chờ 1 phút) → Triển khai › Chuẩn hóa xref / Cập nhật xref / sửa cửa trên hình triển khai | Mở đúng file xref cạnh file tổng; KHÔNG còn báo "không thấy file xref …\Temp\…" |
| 1350 | Bản vẽ ABC: Nội thất → Cập nhật phòng → ⟳ bộ triển khai phòng lớn phía đông (góc cột 652f38a8) → xem MẶT CẮT B | Sàn, lớp sàn, trần chạy sát mặt tường bị cắt (không còn khe ~130 mm); nét thấy đoạn tường nhỏ ở góc vẫn hiện; dim chi tiết = mặt tường thật |
| 1349 | Bản vẽ ABC: triển khai phòng có cột nhô khỏi tường xiên (đầu tường) → xem mặt cắt nhìn về tường đó | Cột nhô ra hiện nét thấy đủ cao (tới trần); cột nằm hẳn trong / sau tường vẫn không hiện |
| 1348 | Mặt bằng / mặt cắt bất kỳ sau ⟳ | Nét thấy thẳng hàng của cùng một tường là MỘT nét (không chồng nhiều đoạn); bấm nét vẫn ra đúng mini panel |
| 1343 | Mặt cắt của phòng có cột nằm SAU tường (trên mặt bằng); phòng có trần thạch cao | Không có nét thấy của cột bị tường che; nét thấy tường / cột dừng ở đáy trần, không đâm qua khoảng trần tới sàn trên. Phòng không trần → dừng ở đáy sàn trên |
| 1360 | Bản vẽ NEW trống (chưa tầng, lưới, tường) → Khung nhìn › Mặt cắt: bấm 2 điểm, phía nhìn, điểm đặt | Ra mặt cắt có 2 vạch cos (±0.000, +3.600 theo ⚙), không báo "chưa có tầng" |
| 1361 | Bản vẽ trống → Chú thích › Ghi cos: gõ C → 1200 → bấm điểm | Ký hiệu cos +1.200; bấm đúp sửa chữ thành +2.000 → ⟳ vẫn giữ +2.000 |
| 1362 | Bản vẽ trống → Cấu kiện › Cột theo lưới / Dầm theo lưới | Báo "chưa có lưới trục — đặt cột / vẽ dầm tự do" rồi vào luôn lệnh đặt cột / vẽ dầm |
| 1363 | Bản vẽ trống → Trục & Cos › Vẽ trục | Mở bảng vẽ lưới (lưới mới) thay vì báo lỗi |
| 1364 | Vẽ hình chữ nhật bằng LINE (không tường tool) → Nội thất › Đặt phòng → bấm trong hình | Tạo phòng theo nét CAD, diện tích đúng; ⟳ không làm mất biên |
| 1365 | Lưới tool: ROTATE riêng một trục 10°, MIRROR một trục | Trục GIỮ đúng chỗ bạn xoay / lật, dòng lệnh báo "giữ hình bạn sửa, lưới không đổi"; Ctrl+Z một lần là về như trước |
| 1366 | File tổng KHÔNG có tầng, có xref → Chuẩn hóa xref | Mở tab xref không hỏi tầng, báo "(chưa gán tầng)"; Tường / Cửa / Xong chạy như cũ |
| 1367 | Mở palette TP-Arch | Thanh icon bên trái còn 7 ô: Dự án · Trục & Cos · Vẽ · Triển khai · Thống kê · Xuất bản · Đối tác (+ ⚙ / Trợ giúp ở dưới); đầu palette KHÔNG còn ô "tầng đang vẽ", thanh trạng thái AutoCAD không còn ô tầng |
| 1368 | Tab Vẽ | Các hàng: Sửa ▸ (đóng) · Tường · Cửa · Cột · Dầm · Sàn · Nội thất · Trần · Chuẩn hóa; không phải lăn chuột (palette cao bình thường) |
| 1369 | Bấm "Sửa ▸" → mở; đóng AutoCAD, mở lại | Hàng Sửa hiện 12 icon; mở lại AutoCAD hàng Sửa vẫn mở (nhớ trên máy) |
| 1370 | Rê chuột lên từng icon tab Vẽ, bấm thử vài nút (Vẽ tường, Đặt cửa, Đặt cột, Fillet) | Chú thích "Tên lệnh · gõ tắt" (vd. "Bo tường · F1"); bấm = chạy đúng lệnh như nút cũ |
| 1371 | Tab Triển khai | Hàng Bản vẽ (triển khai phòng, mặt cắt, mặt đứng, trích đoạn, ký hiệu mặt cắt) · 3D · Chú thích (cos, dim, tag tường, tag cửa); khối Mẫu phòng mở, Mặt bằng theo kịch bản / Ký hiệu cos / tag đóng — bấm tên khối mở / đóng, nhớ lại |
| 1372 | Tab Thống kê | Hàng Bảng (tường, cửa, cấu kiện, phòng, đồ) + Cập nhật; bấm từng nút ra bảng như trước |
| 1373 | Hàng Trần: bấm Giật cấp → vẽ; nhìn lại palette | Nút Giật cấp tô màu nhấn khi đang vẽ; nút ✓ Áp trần mờ khi chưa có gì chờ, sáng khi có thay đổi chờ áp |
| 1374 | Chuẩn hóa xref có cửa chờ ghi | Nút ⇧ Ghi xref sáng, rê chuột thấy "n cửa chờ ghi"; không có cửa chờ → mờ |
| 1375 | Bấm Đặt đồ → mini panel đồ | Cạnh ô "Đồ" có icon thư viện; bấm → mở thư mục thư viện đồ trong File Explorer |
| 1376 | Lần trước đóng AutoCAD khi đang ở tab Tường / Khung nhìn (bản cũ) → cài bản này, mở lại | Palette mở tab Vẽ / Triển khai (không trống); gõ LT / XT vẫn đổi tầng (từ V4 đã bỏ LT / XT — F 1402) |
| 1377 | Tab Vẽ | Hàng Kết cấu có 3 nút Cột · Dầm · Sàn; tab KHÔNG còn nút Kiểu tường / cửa / cột…, Loại cửa, Lanh tô, Thay / Dời / Lật / Xóa cửa, Cập nhật phòng; hàng Sửa không còn nút Xóa |
| 1378 | Bấm chọn một tường | Mini panel: Kiểu ⚙, Đường vẽ, Cao, Lệch tim, hàng Lật · Xóa, dòng "▸ NÂNG CAO" đóng; KHÔNG còn nút Tách / Gộp / Bo / Chép / Mảng / Tách rời (dùng hàng Sửa) |
| 1379 | Bấm "▸ NÂNG CAO" trên panel tường → bỏ chọn, chọn tường khác; đóng / mở AutoCAD | Hiện Bước kéo, Trim giao (Tự động / Bỏ ở tường này), Vữa đầu, Bo đặc (khi có); chọn tường khác vẫn mở; mở lại AutoCAD vẫn nhớ |
| 1380 | Panel tường › Nâng cao: bỏ tick "Tự động" → vẽ 2 tường chữ L | Góc không tự trim; tick lại → vẽ tiếp thì tự trim như cũ |
| 1381 | Đang vẽ tường (đã bấm 1–2 điểm) → bấm ⚙ cạnh Kiểu trên panel | Các đoạn tường đã bấm được tạo ngay (không mất), bảng kiểu tường mở; bấm OK hoặc Hủy → lệnh vẽ tường tự chạy lại (bấm điểm đầu mới); gõ TPA_WALLTYPES lần sau KHÔNG tự chạy vẽ tường |
| 1382 | Đặt cửa → bấm ⚙ kiểu cửa; làm lại với cột (Đặt cột), dầm (Vẽ dầm), sàn (Tạo sàn) | Bảng kiểu mở; đóng bảng → lệnh đặt / vẽ tự chạy lại |
| 1383 | Bấm chọn một cửa → Nâng cao | Bước kéo, Vữa má, Lanh tô (+ ⚙ mở bảng lanh tô), Loại cửa (icon mở bảng Loại cửa), Mẫu cửa 3 mặt (+ icon Thay nhiều cửa), Trong tường |
| 1384 | Panel cửa: bấm icon Thay nhiều cửa | Lệnh Thay cửa chạy như nút cũ (chọn model → bấm các cửa) |
| 1385 | Bấm chọn một phòng | Ngoài: Tên / số, diện tích, Cos, nút ⟳ (Cập nhật phòng theo tường) + 🗑; Nâng cao: Sàn / Tường / Trần, Hạ cos, Cao trần. Bấm ⟳ → mọi phòng tính lại theo tường |
| 1386 | Đặt cột → gõ T; Vẽ dầm → gõ T | Quét khung → cột tại mọi giao trục / dầm mọi nhịp (thay nút "theo lưới" đã bỏ khỏi tab) |
| 1387 | Mở tab Trục & Cos | Lưới trục: nút Vẽ lưới (cam) · Quét lưới, dòng "LƯỚI ĐÃ LƯU" (chưa có thì một câu nhắc); Cao độ: Bảng cao độ (cam) · Trục cos, tóm tắt + hình cao độ. KHÔNG còn khối "Mặt bằng các tầng" / bảng lưới trên tab |
| 1388 | Bản vẽ trống → Vẽ lưới → gõ Trục dọc 4x3600, tên 1; Trục ngang 3x3000, tên A → Vẽ | Hình xem trước đổi theo số; bấm Vẽ → lưới cam đi theo chuột, bấm điểm → lưới 5 × 4 trục, giao 1-A ở điểm bấm. Gõ sai (vd. "abc") → viền đỏ + câu lỗi dưới ô, nút Vẽ không vẽ |
| 1389 | Vẽ lưới lần hai ở chỗ khác (số khác) → bấm một trục của lưới 1, đổi khoảng | Lưới 2 không đổi (mỗi lưới độc lập). Mở lại Vẽ lưới → ô còn số gõ lần trước |
| 1390 | Bấm một trục giữa → mini panel | Tên + Giảm dần + Đánh tiếp (một hàng), Khoảng + Cả dãy, Lưới Đồng bộ \| Riêng + ★ Lưu, Đoạn thò, Bóng hai đầu; dim tạm tới trục trước / sau |
| 1391 | Bỏ tích Cả dãy → đổi khoảng 3600 → 4000 | CHỈ trục này dời, các trục sau đứng yên. Tích Cả dãy → đổi lại → các trục sau dời theo. Đóng / mở AutoCAD → Cả dãy còn nhớ |
| 1392 | Chọn trục → bấm Tab → gõ 4200 → Enter; Tab lần nữa | Ô số đè lên dim tới trục trước, khoảng thành 4200; Tab chuyển sang dim tới trục sau |
| 1393 | Kéo grip giữa một trục sang ngang | Chỉ trục đó dời (Cả dãy tắt) / các trục sau dời theo (Cả dãy bật) |
| 1394 | Panel lưới: Riêng ↔ Đồng bộ trên lưới vẽ ở 1388; lưới trong bản vẽ cũ | Lưới cũ mặc định Đồng bộ; chuyển Đồng bộ → lưới theo lưới chung (hỏi cấu kiện đi theo khi cần); Riêng → sửa không ảnh hưởng lưới khác |
| 1395 | Panel lưới → ★ Lưu → gõ tên "Nhà phố 5x4" | Thông báo đã lưu; tab hiện thẻ hình + tên + tóm tắt, sắp theo tên. Mở bản vẽ khác → thẻ vẫn có |
| 1396 | Bấm thẻ lưới đã lưu → bấm điểm; bấm thùng rác trên thẻ | Lưới y như lưới đã lưu ở điểm bấm; thùng rác → thẻ biến mất, lưới trên bản vẽ giữ nguyên. Vẽ lưới → ô Mẫu chọn được lưới ★ |
| 1397 | Trục cos → bấm điểm trái → bấm điểm phải | Mỗi tầng một nét ngang + ký hiệu cos (±0.000, +3.300…) + tên tầng, đúng khoảng cao theo tỷ lệ. Bản vẽ chưa có tầng → dùng tầng mặc định ⚙ |
| 1398 | Trục cos → gõ T → "1,3" → bấm 2 điểm; lần sau gõ T | Chỉ tầng 1 và 3; lần sau ô gợi ý "1,3". Esc ở bước chọn tầng → thoát lệnh, không vẽ gì |
| 1399 | Bấm một nét trục cos | Mini panel Trục cos: Tên, Cos, Đồng bộ \| Riêng, icon Bảng cao độ. Esc → đóng panel |
| 1400 | Panel trục cos Đồng bộ: đổi Cos +3.300 → +3.600; mở Bảng cao độ | Bảng cao độ có tầng đó +3.600; mọi trục cos Đồng bộ của tầng đó dời theo. Chuyển Riêng → đổi cos chỉ nét này dời, Bảng cao độ không đổi |
| 1401 | MOVE / COPY một nét trục cos → bấm bản chép, đổi cos; Ctrl+Z | MOVE: tool giữ chỗ mới. COPY: bản chép là trục cos riêng, sửa không đổi nét gốc. Ctrl+Z một lần lùi cả thao tác |
| 1402 | Gõ LT, XT; nhìn ribbon | LT / XT không còn là lệnh của tool; ribbon có "Vẽ lưới" + "Trục cos", không còn "Mặt bằng tầng" |
| 1403 | (V6 — nhánh `claude/v6-trien-khai`) Bản vẽ có 2 mặt bằng tầng vẽ rời nhau (Tầng 1, Tầng 2) → Mặt cắt → bấm 2 điểm qua Tầng 1 → Space → bấm phía nhìn | Dòng lệnh báo chưa có mặt bằng đã quét → hỏi góc vùng; quét Tầng 1: 2 góc → gợi ý tầng 1 → bấm điểm gốc (giao trục 1-A) |
| 1404 | Tiếp: lệnh hỏi mặt bằng → Q → quét Tầng 2 (tầng gợi ý = tầng 2), điểm gốc cũng ở giao trục 1-A → gõ `*` → tên → đặt | Mặt cắt có cấu kiện cả 2 tầng chồng đúng cao độ dù 2 mặt bằng nằm xa nhau; vạch cos = 2 tầng đã quét |
| 1405 | Mặt cắt lần 2: Enter ở câu chọn mặt bằng | Dùng lại lựa chọn lần trước (`*`), không quét lại; tắt AutoCAD mở lại vẫn nhớ |
| 1406 | Quét mặt bằng gõ cos `+3300` thay số tầng | Mặt bằng tên "Cos +3.300"; cấu kiện vẽ tự do (không tầng) trên mặt bằng đó đứng ở cos 3300 trong mặt cắt |
| 1407 | Mặt cắt bấm 4 điểm (đoạn 1 ngang, đoạn 2 dọc lên, đoạn 3 ngang) → Space | Hình tạm cam theo các điểm đã bấm, còn tới lúc bấm phía nhìn; đoạn 2 tự thẳng đứng; ký hiệu cắt là đường gãy có đoạn đậm hai bên chỗ gãy; trên mặt cắt có nét chấm gạch mảnh ở chỗ gãy, hai đoạn ngang ghép liền |
| 1408 | MOVE / ROTATE ký hiệu cắt gãy rồi ⟳ | Mặt cắt cắt lại theo chỗ mới (đường gãy đi theo); SCALE ×2 → đường gãy dài gấp đôi |
| 1409 | Bản vẽ cũ đã có mặt bằng tầng (khung `tpa.planview`) → Mặt cắt | Danh sách mặt bằng có sẵn các tầng cũ (không phải quét); mặt cắt cũ (tạo trước V6) ⟳ vẫn như trước |
| 1410 | File đối tác (layer tường / cột đã chỉ khi triển khai phòng) → quét mặt bằng → Mặt cắt qua phòng có cửa | Tường cắt tô đặc, cửa có lanh tô trên đầu cửa (cao theo mẫu cửa đã hỏi), cột đối tác có khối |
| 1411 | Tab Triển khai → nút **Mặt bằng** → chọn 2 mặt bằng | Bảng nhỏ "Mặt bằng" hiện cạnh con trỏ: danh sách kịch bản (tick lần trước), dòng mờ "n kịch bản × 2 mặt bằng = … bản vẽ", icon ⚙; bảng không lấy focus (gõ phím vẫn vào dòng lệnh) |
| 1412 | Tick Kiến trúc + Nội thất → bấm góc trái dưới | 4 bản chép: 2 cột (mặt bằng thấp → cao), 2 hàng (kịch bản); mỗi bản cắt đúng khung quét, tên + tỷ lệ dưới; ⟳ sau khi sửa tường → bản chép đổi theo |
| 1413 | Trong lúc hỏi điểm: bấm ⚙ (hoặc gõ K) | Bảng Kịch bản mở; đóng → bảng nhỏ hiện lại với danh sách mới, vẫn hỏi điểm |
| 1414 | Trích đoạn → 2 góc | Không hỏi tỷ lệ / ký hiệu: dòng lệnh hiện "Điểm đặt trích đoạn TĐn 1:x" → bấm là xong; tỷ lệ = trích đoạn gần nhất |
| 1415 | Triển khai phòng → bấm trong phòng | Dòng lệnh chỉ có `[C Chọn]`; ra bộ ngay, không bảng; sau khi đặt, ký hiệu hướng nhìn ĐANG ĐƯỢC CHỌN và mini panel của nó hiện (4 ô + Thiết lập bộ + icon cửa) |
| 1416 | Mini panel hướng nhìn → **Thiết lập bộ** | Panel "Thiết lập bộ" thay chỗ: Mẫu, Phòng, Cấu tạo sàn / trần, Mặt cắt, Mặt bằng thêm, Kích thước / bố trí, Khổ giấy, Cửa… (cuộn được); không có bảng giữa màn hình |
| 1417 | Trong Thiết lập bộ: đổi Cao trần 2800 → 3000 (Enter); bỏ tick Dầm của mặt cắt B; tick Lát sàn ở Mặt bằng thêm | Mỗi lần đổi bộ vẽ lại ngay + thông báo "Đã cập nhật bộ triển khai"; Ctrl+Z lùi đúng một lần đổi |
| 1418 | Thiết lập bộ → chọn mẫu khác; gõ tên mẫu mới → icon Lưu | Chọn mẫu = áp ngay lên bộ; lưu → mẫu mới có trong danh sách Mẫu phòng trên tab |
| 1419 | Tab Triển khai › Mẫu phòng: icon nhân bản trên một dòng, Xuất, Nhập, thùng rác | Nhân bản ra "… (2)"; xuất ra file .json; nhập lại thêm mẫu; xóa đúng mẫu — mỗi việc có thông báo nhỏ |
| 1420 | Nền đối tác: Triển khai phòng gõ N / T (không hiện trên dòng lệnh); mini panel hướng nhìn → icon cửa | N chỉ lại layer đối tác, T thêm ô cửa như trước; icon cửa = Thêm ô cửa (bấm 2 mép) |
| 1421 | Bản vẽ trống: Trục & Cos › Vẽ lưới → bấm điểm gốc; bấm một trục, rồi một bóng trục; gạt Đồng bộ ↔ Riêng | Mini panel trục hiện (tiêu đề "lưới riêng"), có dim tạm; gạt Riêng giữ được sau khi bấm lại. Lưới vẽ bằng bản cũ trước sửa này: xóa, vẽ lại |
| 1422 | Lưới A–E × 1–4 + vẽ 3 LINE đứng bên phải; Quét lưới, quét chọn cả lưới lẫn 3 nét; rồi thử lại chỉ quét 3 nét; thêm 1 nét giữa B–C | Lần 1: không hiện bảng, thêm trục F, G, H cùng dãy, bóng thẳng hàng, trục 1–4 dài ôm tới H, hỏi xóa nét gốc; U một lần lùi hết. Lần 2: bảng gợi ý → lưới riêng mới. Nét giữa B–C → trục "Ba" |
| 1423 | Lưới A–E × 1–4 + 3 LINE xiên (~70°) bên phải, thử thêm 1 LINE xiên đơn; Quét lưới, quét cả lưới lẫn nét xiên | Trục xiên tên F, G, H (trái → phải), dài cắt qua 1–4, bóng trên / dưới thẳng hàng bóng A–E; trục 1–4 kéo dài ôm tới trục xiên cuối; nét xiên đơn cũng vậy |
| 1424 | (nhánh `claude/bong-truc-theo-phia`) Lưới A–E × 1–4: bấm trục C → ▸ Nâng cao → bỏ tick Khóa gióng "Cuối" → kéo grip đầu trên của C lên cao hơn hàng; tick lại "Cuối" | Đầu trên C tự về thẳng hàng các trục A, B, D, E + thông báo "Đã khóa gióng — đầu trục về hàng"; kéo đầu trên trục A → C chạy theo cả hàng; Ctrl+Z một lần lùi |
| 1425 | Kéo đầu trên trục A lên (cả hàng lên theo); bỏ khóa C, kéo C xuống; tick lại | C về đúng hàng mới (cao hơn), không về chỗ tự động cũ |
| 1426 | Lưới như ảnh (trục dọc A–E bóng trên, trục ngang 1–4): bấm trục B → hàng "Bóng" ở lớp ngoài: bỏ tick "Trên" | Bóng phía trên của MỌI trục dọc A–E tắt; trục ngang giữ nguyên; tick lại → hiện lại hết. Bấm trục ngang: hai ô là "Trái / Phải" |
| 1427 | Sau F 1426 (bóng trên đang tắt): mini panel → Vẽ trục → thêm trục song song giữa B–C; Quét lưới thêm 1 LINE dọc bên phải | Trục mới cũng không có bóng trên |
| 1428 | Bấm trục C → ▸ Nâng cao → gạt "Riêng" → bỏ tick "Dưới"; rồi bấm trục B bỏ tick "Dưới"; bấm lại trục C gạt "Cùng phía" | Lần 1: chỉ trục C mất bóng dưới. Lần 2: các trục dọc khác mất bóng dưới, trục C (Riêng) không đổi. Lần 3: trục C theo phía lại. ROTATE lưới 30° rồi bấm trục → tên phía vẫn đúng hướng nhìn |
| 1429 | (nhánh `claude/truc-cos-ky-hieu`) Bản vẽ trống: Trục & Cos → Trục cos → bấm 2 điểm | Mỗi tầng một nét + ký hiệu cos tam giác ở ĐẦU TRÁI (giống ký hiệu cos mặt cắt triển khai, cùng cỡ theo tỷ lệ), số cos trên vạch, tên tầng NẰM DƯỚI vạch trong ký hiệu — không còn chữ tên rời; đầu phải không có ký hiệu |
| 1430 | Bấm một nét → mini panel: Mẫu "Tròn chia 4"; bấm icon mắt cạnh Tên; sửa Cos / Tên như trước | Mọi trục cos đổi sang ký hiệu tròn chia 4; tên dưới vạch của nét đó ẩn / hiện lại; Đồng bộ: đổi tên / cos = đổi tầng ở mọi nơi |
| 1431 | Panel hàng "Ký hiệu": tick "Phải"; rồi bỏ tick "Trái" | Lần 1: mọi trục cos có thêm ký hiệu đầu phải (vạch chạy ra ngoài bên phải); lần 2: mọi trục mất ký hiệu đầu trái. Vẽ thêm trục cos mới → cũng chỉ có ký hiệu phải |
| 1432 | Bấm trục tầng 2 → ▸ Nâng cao → Ký hiệu gạt "Riêng" → tick lại "Trái"; bấm trục khác bỏ tick "Phải"; bấm lại trục tầng 2 gạt "Cùng phía" | Lần 1: chỉ trục tầng 2 có lại ký hiệu trái; lần 2: các trục khác mất ký hiệu phải, trục tầng 2 (Riêng) giữ; lần 3: trục tầng 2 theo phía lại |
| 1433 | Chọn một nét trục cos | Nét đứt cam gióng qua các đầu trái thẳng hàng (và các đầu phải) như trục mặt bằng. Kéo grip đầu trái của nét sang trái 1 m → MỌI đầu trái thẳng hàng chạy theo (giữ cos), ký hiệu đi theo đầu; Ctrl+Z một lần lùi cả thao tác |
| 1434 | ▸ Nâng cao → bỏ tick Khóa gióng "Trái" → kéo grip đầu trái nét đó; rồi tick lại "Trái" | Lần kéo: chỉ nét đó dài ra, các nét khác đứng yên. Tick lại: đầu trái về thẳng hàng các đầu trái khác + thông báo "Đã khóa gióng — đầu trục về hàng" |
| 1435 | COPY một nét trục cos (chọn cả ký hiệu) sang chỗ khác; ERASE một nét khác; MIRROR một nét qua trục đứng | COPY: bản chép thành trục cos riêng, ký hiệu chép cùng được nhận (không bị nhân đôi); ERASE: ký hiệu của nét bị xóa cũng mất; MIRROR: ký hiệu nằm ở đầu theo luật phía (đầu trái) |
| 1436 | Bản vẽ có trục cos vẽ TRƯỚC bản này (ký hiệu cos ở đầu phải + chữ tên dưới nét): bấm ⟳ Cập nhật (hoặc bấm nét, đổi gì đó) | Trục cũ chuyển sang ký hiệu mới, vẫn ở ĐẦU PHẢI như cũ, chữ tên rời biến mất (tên vào trong ký hiệu); không nhảy sang đầu trái |
| 1437 | ERASE riêng ký hiệu trái của một trục cos, rồi kéo grip đầu phải của nét đó / bấm ⟳; sau đó bấm nét → tick lại "Trái" | Ký hiệu đã xóa KHÔNG tự hiện lại khi kéo / ⟳ (ô "Trái" của trục đó bỏ tick, ▸ Nâng cao thành "Riêng"); tick lại → ký hiệu hiện lại |
| 1438 | Mở KIMTON_T3 → bấm ⟳ (hoặc bấm Triển khai phòng lại cho phòng P4) → xem MẶT BẰNG PHÒNG P4, góc dưới trái | Viền nét đứt bên trái là MỘT nét thẳng song song tường xiên, chạy tới đáy; cột tím + phần tường vát cạnh cột nằm gọn trong viền (không còn chỗ viền bẻ vào cắt ngang cột) |
| 1439 | Cùng file, xem MẶT BẰNG PHÒNG P2 (cột ở góc trên trái nhô khỏi tường) và nét đứt bao phòng P2 / P4 trên mặt bằng tổng | Cột nằm trọn trong viền, cách viền bằng "Cách tường"; viền vẫn là tứ giác bo góc (không bướu); nét đứt trên mặt bằng tổng trùng hình với viền của hình triển khai |
| 1440 | Phòng P1 / P3 (không có cột bị viền cắt) sau ⟳ | Viền gần như cũ (lệch nhiều nhất ~2 cm ở cạnh giáp tường vát — nay cách đúng mặt tường thật); dim, bóng trục, khung tên không xô lệch |
| 1441 | Kéo grip một đỉnh viền P4 cho méo đi → bấm ⟳; rồi phòng mới bất kỳ có cột ở góc nhô vào phòng → Triển khai phòng | Viền đã sửa tay GIỮ nguyên chỗ bạn kéo (mục 29); phòng mới: góc viền vuông sạch, không khoét vào cột |
| 1442 | (nhánh `claude/truc-cos-dong-bo`) Bản vẽ trống: Trục & Cos → Trục cos → bấm 2 điểm → bấm một nét → mini panel: đổi Mẫu "Tròn chia 4" → tick "Phải" → bỏ tick "Phải" → đổi lại "Tam giác" → kéo grip một đầu nét | KHÔNG còn thông báo đỏ "Lỗi khi sửa trục cos" / "Lỗi khi đồng bộ trục cos"; ký hiệu đổi mẫu, bật / tắt, chạy theo đầu nét đúng như bấm |
| 1443 | Chọn nét ±0.000 vừa vẽ, xem ô Layer (Properties) rồi so với nét tầng 2 | Hai nét CÙNG layer trục (mặc định A_Grid, nét chấm gạch) — ±0.000 không còn nằm trên layer chữ nét liền |
| 1444 | Mở bản vẽ có trục cos vẽ TRƯỚC bản này (nét ±0.000 nét liền trên layer chữ) → bấm ⟳ Cập nhật | Nét ±0.000 chuyển sang layer trục như các tầng khác; ký hiệu, chỗ nét giữ nguyên. Sau đó bạn tự đổi nét sang layer khác rồi ⟳ → tool giữ layer bạn đặt |
| 1445 | Bản vẽ có trục cos + một bộ triển khai phòng (có mặt cắt A / B / C / D): bấm nét trục cos → Mẫu "Tròn chia 4" | Ký hiệu cos trên MỌI mặt cắt của bộ triển khai đổi sang tròn chia 4 cùng lúc; cos tròn dưới tên phòng (mặt bằng) không đổi; Ctrl+Z một lần trả cả hai nơi về tam giác |
| 1446 | Bấm một ký hiệu cos trên mặt cắt phòng (đang "Đồng bộ") → mini panel: đổi Mẫu "Tam giác" | Mọi bộ triển khai + mọi trục cos tab Trục & Cos về tam giác. Gạt ký hiệu đó sang "Riêng" rồi đổi mẫu → chỉ ký hiệu đó đổi, trục cos không đổi |
| 1447 | Đặt Mẫu trục cos "Tròn chia 4" rồi Triển khai phòng một phòng MỚI | Mặt cắt của bộ mới ra ký hiệu cos tròn chia 4 ngay (không phải tam giác rồi mới đổi) |
| 1448 | Triển khai → Mặt cắt (hoặc Mặt đứng) công trình: vẽ đường cắt → đặt hình; rồi đổi Mẫu ở trục cos | Vạch cos ±0.000 và các tầng cùng layer trục; ký hiệu cos trên mặt cắt công trình là CÙNG ký hiệu với trục cos (có tên tầng dưới vạch), đổi mẫu ở trục cos thì mặt cắt công trình đổi theo ngay |
| 1449 | Sau các bước trên: U / Ctrl+Z nhiều lần, Ctrl+Y, chọn + kéo grip ký hiệu cos của trục cos / của mặt cắt phòng, ⟳ | Lùi / làm lại bình thường; ký hiệu bạn đã dời giữ chỗ sau ⟳; không có thông báo lỗi |
| 1450 | (nhánh `claude/v5-template-du-an`) Bản vẽ A có thiết lập riêng (đổi tên một layer ở ⚙ Tiêu chuẩn, thêm kiểu tường T150): tab Dự án → **Lưu** → Enter | Dòng lệnh hỏi "Tên template <tên dự án hoặc tên file>"; Enter → thông báo "Đã lưu template …"; tên hiện trong TEMPLATE ĐÃ LƯU kèm ngày. Lưu lần hai cùng tên → thay (bản cũ nằm trong Thùng rác Windows) |
| 1451 | Mở bản vẽ B MỚI (trống) → tab Dự án → bấm tên template vừa lưu | Bảng "Nạp template …" giữa màn hình: 7 nhóm tick sẵn, mỗi nhóm một dòng tóm tắt ("… layer", "… kiểu"…); nếu A có tầng thì thêm "Bảng cao độ" KHÔNG tick. Bấm Nạp → thông báo "Đã nạp template … — bấm ⟳ để vẽ lại"; ⚙ Tiêu chuẩn của B có layer đã đổi, bảng kiểu tường có T150 |
| 1452 | Bản vẽ B có kiểu tường tự thêm (vd. T200) và một kiểu trùng mã với template nhưng khác số (vd. T110 dày khác): nạp template, CHỈ tick "Kiểu tường, cửa, cấu kiện" | T110 theo số của template; T200 của B còn nguyên; tường đã vẽ chưa đổi hình cho tới khi bấm ⟳; layer / vật liệu của B giữ nguyên (nhóm không tick) |
| 1453 | Mở bảng nạp: bỏ tick hết → Nạp; rồi chỉ bỏ tick "Khung tên" → Nạp; bấm tên template lần nữa | Lần 1: dòng đỏ "Tick ít nhất một nhóm", bảng không đóng. Lần mở sau: "Khung tên" vẫn bỏ tick (nhớ trên máy, tắt mở AutoCAD vẫn nhớ) |
| 1454 | B có Tầng 1 / Tầng 2 (có tường gắn tầng), template có Tầng 1 / Tầng 2 / Tầng 3: nạp, tick thêm "Bảng cao độ" | Bảng cao độ của B thành 3 tầng theo cos của template; tường đang gắn Tầng 1 / Tầng 2 vẫn ở tầng đó |
| 1455 | Ngay sau một lần nạp: tab Dự án → bấm dòng "Trước lần nạp · ngày giờ" → Khôi phục | Thiết lập của B về đúng như trước lần nạp (kiểu template vừa thêm biến mất, tầng như cũ); tên dự án, lưới, hình đã vẽ không đổi |
| 1456 | Sau một lần nạp: Ctrl+Z một lần, rồi Ctrl+Y | Một lần lùi là hết việc nạp, làm lại được; không thông báo lỗi; các lệnh vẽ sau đó chạy bình thường |
| 1457 | Bấm **Gốc** | Cùng bảng tick, tiêu đề "Thiết lập gốc của tool", nút "Về gốc"; nhóm tick về mặc định của tool, kiểu bạn tự thêm vẫn còn; có dòng "Trước lần nạp" mới để trả lại |
| 1458 | Trên dòng template: icon Xuất → lưu ra Desktop; icon thùng rác; rồi **Nhập** → chọn file vừa xuất; Nhập file đó lần nữa | File .tpaproj ra Desktop; template mất khỏi danh sách (file vào Thùng rác Windows); Nhập → có lại trong danh sách và bảng nạp hiện ngay; lần hai → thêm dòng "Tên (2)", không ghi đè |
| 1459 | Máy có ký hiệu cos tự vẽ / cửa thư viện: Lưu template → đổi tên tạm một file .dwg trong %AppData%\TPArch\Symbols → nạp template (tick "Ký hiệu, tag, đặt tên") | File thiếu được thêm lại ("thêm 1 file thư viện"); các file đang có không bị ghi đè (ngày sửa giữ nguyên) |
| 1460 | File .tpaproj hồ sơ dự án CŨ (xuất trước bản này): **Nhập** | Nhập được, qua bảng tick nhóm; tên dự án, lưới của bản vẽ đang mở không đổi |
| 1461 | Đang gõ dở Tên công trình trên tab Dự án (icon Lưu sáng) → nạp một template | Chữ đang gõ còn nguyên, icon Lưu vẫn sáng |
| 1462 | Bản vẽ trống, không điền gì ở tab Dự án, không nạp template: vẽ lưới, tường, Triển khai phòng | Vẽ bình thường (thẻ Thông tin dự án có chữ mờ "Tùy chọn"); danh sách template trống hiện "Chưa có — bấm Lưu để giữ thiết lập của bản vẽ này." |
| 1463 | **V7a — chuẩn hóa nét CAD trong bản vẽ.** Bản vẽ thường có HAI mặt bằng nét rời của đối tác nằm cạnh nhau (cùng layer): tab Vẽ › Chuẩn hóa › **Tường** → bấm một nét tường mẫu → Enter → quét chọn MỘT mặt bằng → Enter → V | Dòng lệnh ghi "hút layer …"; chỉ mặt bằng vừa quét ra tường tool, mặt bằng bên cạnh còn nguyên nét; Ctrl+Z MỘT lần trả lại như cũ |
| 1464 | Chạy lại **Tường** | Lời nhắc ghi sẵn "đã hút nét: <layer>" → Enter ngay không phải bấm lại; gõ X (Xóa layer) = bỏ các layer đã hút, hút lại từ đầu |
| 1465 | Ở lượt "Quét chọn vùng chuẩn hóa": gõ T rồi Enter | Lấy mọi đối tượng đúng layer đã hút (dùng trong tab xref) |
| 1466 | Ở lượt quét chọn: Enter khi chưa quét gì | "Chưa quét chọn gì — không chuẩn hóa", bản vẽ không đổi |
| 1467 | **Cột**, **Trục**, **Nét thấy** trên bản vẽ thường | Cùng nhịp: bấm mẫu hút layer → quét chọn → xem trước cam → V; ngoài vùng quét không đổi |
| 1468 | Nhìn nhóm Chuẩn hóa trên tab Vẽ | 7 icon: Tường, Cửa, Nét thấy, Cột, Trục, Mở xref / block, Ghi cửa vào xref — không còn Phạm vi / Lưu xref / Hủy xref |
| 1469 | File tổng có xref: **Mở xref** → bấm xref | Mở tab xref; ĐẦU palette hiện 3 icon: ✓ (cam), khung phạm vi, ✕; rê chuột ✓ ra "Xong · lưu <tên xref>"; đổi tab palette (Dự án, Triển khai…) vẫn thấy |
| 1470 | Trong tab xref: Tường (lượt quét gõ T Enter) → Cửa → bấm ✓ ở đầu palette | Lưu, về file tổng, xref tải lại có tường / cửa tool; 3 icon biến mất |
| 1471 | Mở xref → bấm ✕ | Tab xref đóng không lưu; 3 icon biến mất |
| 1472 | Đang mở tab xref, chuyển sang tab bản vẽ của FILE TỔNG, bấm icon khung phạm vi (Dọn ngoài vùng) | Báo "Dọn ngoài vùng chỉ chạy trong tab xref…"; file tổng KHÔNG mất nét nào |
| 1473 | Trong tab xref: bấm icon khung phạm vi → kéo khung quanh mặt bằng | Như nút Phạm vi cũ: nét ngoài khung sáng đỏ, hỏi xóa, U lấy lại |
| 1474 | **Mở xref / block** → bấm vào một block thường (không phải xref) | Block mở tại chỗ (xem F 1489) — không còn báo "EXPLODE block" |
| 1475 | **V7b — bước Cửa mới.** Mặt bằng đã có tường tool; cửa đối tác vừa là BLOCK vừa là NÉT RỜI (cánh + cung), cùng layer có vài bàn ghế: **Cửa** → bấm một block cửa + một nét cửa rời (hút layer) → Enter → quét vùng → Enter | Dòng lệnh "tìm được N cửa, G nhóm"; mini panel **Nhóm cửa** hiện; nhóm đầu có viền NÉT ĐỨT CAM quanh từng cửa + nhãn cam kiểu "D1 · 900×2200"; cửa nhóm khác có ô xám + nhãn xám; bàn ghế không có nhãn; block cửa không nằm trên tường có khung đỏ |
| 1476 | Bấm vào một cửa của nhóm khác | Nhóm đó thành cam; tiêu đề panel "Nhóm cửa <mã>", dòng mờ "n cửa · <tên block / Nét layer>" |
| 1477 | Panel: Loại → Cửa sổ; gõ Cao 1500 Enter; gõ Bậu 800 Enter | Ô Bậu chỉ hiện khi là Cửa sổ; nhãn đổi NGAY (mã thành S…, "×1500"); gõ xong phím trở lại bản vẽ |
| 1478 | Panel: gõ Mã "DK1" Enter | Nhãn cả nhóm thành "DK1 · …" |
| 1479 | Bấm vào CHỖ TRỐNG rồi kéo khung trái → phải bao trọn 2 cửa của nhóm đang chọn | 2 cửa đó ra khỏi nhóm thành nhóm mới (xám, mã kế tiếp); dòng lệnh "bỏ ra 2 cửa (thành nhóm …)" |
| 1480 | Bấm chỗ trống rồi kéo khung bao một cửa NGOÀI nhóm đang chọn | Cửa đó vào nhóm (thành cam, nhãn theo mã nhóm, bề rộng vẫn là của nó); dòng lệnh "thêm 1 cửa" |
| 1481 | Gõ vào ô Mã đúng mã của một nhóm khác | Hai nhóm gộp làm một (cùng cam) |
| 1482 | Bản vẽ đã có kiểu cửa D1 rộng 900: chọn nhóm cửa rộng 800, gõ Mã "D1" | Dòng đỏ "Mã D1 đang là kiểu 900×…", mã nhóm giữ nguyên |
| 1483 | Chọn một nhóm không phải cửa → gõ B (hoặc Loại = Bỏ qua); gõ B lần nữa | Nhãn "Bỏ qua" / nhận lại, nhãn về mã cũ |
| 1484 | Enter (hoặc nút **Nhận** trên panel) | Ô cửa khoét đúng chỗ trên tường, mỗi nhóm một kiểu cửa đúng mã; block / nét gốc của cửa đã nhận bị xóa; nhóm Bỏ qua + nét không nằm trên tường còn nguyên; thông báo "Đã đặt N cửa (D1, DK1…)"; Ctrl+Z MỘT lần trả lại hết |
| 1485 | Bấm một cửa vừa tạo từ nét rời | Mini panel cửa bình thường; ký hiệu mặt bằng của cửa = hình nét gốc |
| 1486 | Chạy lại **Cửa** trên mặt bằng khác có cùng mẫu cửa | Nhóm có sẵn loại / cao / mã như lần trước (không hỏi lại); mẫu đã Bỏ qua hiện "Bỏ qua" sẵn |
| 1487 | Đang duyệt nhóm: Esc | Lệnh thoát, bản vẽ không đổi; panel + viền + nhãn biến mất |
| 1488 | Đang duyệt nhóm: đóng mini panel (✕ trên panel) → bấm một cửa; lăn chuột zoom rồi bấm một cửa | Panel hiện lại, Enter vẫn nhận; nhãn vẽ lại vừa mắt theo mức zoom mới |
| 1489 | **V7c — block mở tại chỗ.** Bản vẽ có mặt bằng đối tác là MỘT block (chèn 2–3 chỗ, góc 0, tỷ lệ 1): tab Vẽ › Chuẩn hóa › **Mở xref / block** → bấm một bản chèn | Nét trong block hiện ra đúng chỗ như nét thường (bấm chọn được từng nét); các bản chèn khác vẫn nhìn như cũ; dòng lệnh "đã mở block <tên> tại chỗ (n đối tượng)"; ĐẦU palette hiện ✓ (cam), rê chuột ra "Xong · đóng lại block <tên>" — không có icon phạm vi / ✕ |
| 1490 | Ngay sau F 1489: Ctrl+Z MỘT lần; rồi Ctrl+Y | Block về y như trước khi mở (✓ ở đầu palette biến mất); Ctrl+Y mở lại |
| 1491 | Mở block → **Tường** (bấm nét tường mẫu → Enter → gõ T Enter → V) → **Cửa** (như F 1475–1484) | Tường / cửa tool hiện đúng chỗ như chuẩn hóa nét CAD; nét gốc đã nhận bị xóa |
| 1492 | Đang mở block: vẽ thêm vài nét LINE trong lòng mặt bằng + một nét ở XA mặt bằng (cách hơn 1 m) → bấm ✓ ở đầu palette | Dòng lệnh "đã đóng lại block <tên> (n đối tượng, giữ tên)"; bấm vào mặt bằng = chọn được CẢ block như trước; tên block không đổi; nét vẽ trong lòng nằm trong block, nét ở xa còn ở ngoài; mọi bản chèn khác của block cũng có tường / cửa mới; ✓ biến mất |
| 1493 | Ngay sau F 1492: Ctrl+Z MỘT lần | Block mở lại như trước lúc bấm ✓ (tường / cửa nằm ngoài như nét thường) |
| 1494 | Sau khi Xong: nhìn chỗ tường có hatch / nét đè nhau, so với trước khi mở | Thứ tự trên / dưới như cũ (hatch không nổi lên che nét) |
| 1495 | Bấm chọn block vừa chuẩn hóa (không lệnh nào đang chạy) | Thông báo nhỏ "Block <tên> đã chuẩn hóa" + nút **Mở** → bấm Mở: block mở lại, tường / cửa bấm vào ra mini panel sửa được; ✓ để đóng |
| 1496 | Đang mở block: bấm ✕… (không có) → gõ `TPA_XREF_CANCEL` | Chỉ nhắc "muốn bỏ thì bấm Ctrl+Z…", bản vẽ không đổi |
| 1497 | Đang mở block: bấm **Mở xref / block** → bấm block khác; rồi bấm chính block đang mở (bản chụp) | Block khác mở thêm (✓ ghi "<tên> +1"); bấm bản chụp → báo đang mở / không mở được, bản vẽ không đổi; ✓ đóng lại MỌI block đang mở |
| 1498 | **Mở xref / block** → bấm một bản chèn đang XOAY (hoặc tỷ lệ khác 1, hoặc lật) | Báo "…xoay về 0°, tỷ lệ 1 hoặc EXPLODE rồi chuẩn hóa như nét CAD", bản vẽ không đổi |
| 1499 | **Mở xref / block** → bấm block động / block có thuộc tính / đối tượng của tool (cửa, tag…) / block tầng | Mỗi thứ một dòng báo lý do, bản vẽ không đổi |
| 1500 | Block đã chuẩn hóa (có tường tool) chèn 2 chỗ: MOVE bản chèn đã dùng lúc chuẩn hóa sang chỗ khác → Mở xref / block → bấm nó; rồi bấm bản chèn kia | Báo block đã có đối tượng tool, mở ở bản chèn đúng chỗ cũ (đưa bản chèn về chỗ cũ rồi mở); bản vẽ không đổi |
| 1501 | Mở block → ERASE bản chèn vừa bấm (ô rỗng) → ✓ | Block đóng lại và được chèn lại đúng chỗ cũ |
| 1502 | Đang mở block đối tác: bấm **Mở block tầng** / **Lưu block tầng** (nếu bản vẽ có block tầng) | Block tầng làm việc như thường, block đối tác không bị đóng / đổi tên / gom vào tầng |
| 1503 | Block đã chuẩn hóa + Xong: **Triển khai phòng** → quét chọn vùng trong block | Ra mặt bằng phòng + mặt cắt từ tường / cửa tool trong block (nét đối tác chưa chuẩn hóa không lên hình — để sau) |
| 1504 | Hình triển khai của F 1503: bấm một tường trên hình | Tool tự mở block (thông báo "Đã mở block đối tác để sửa — ✓ Xong khi xong"), mini panel tường sửa được |
| 1505 | Mở block → **Nét thấy**, **Cột**, **Trục** (cùng nhịp hút layer → quét / T → V) → ✓ | Nét thấy + cột vào block; lưới trục chuẩn hóa nằm ở Model (như lưới của tool), không vào block |
| 1506 | File có block đã chuẩn hóa: lưu, đóng, mở lại bằng AutoCAD KHÔNG có tool (hoặc gỡ tool tạm) | Block là block thường, tên cũ; EXPLODE / BEDIT / MOVE / COPY bình thường, tường là polyline + hatch trên layer A_Wall… |
| 1507 | **V8a — Dim quét chọn** (AI đã chạy trong AutoCAD 2021 thử: 1507 không cửa, 1509, 1510, 1512–1516, 1523 với 2 trục, 1524, 1525, 1529; còn lại CHƯA). Bản vẽ TRỐNG (không lưới, không tầng): vẽ 4 tường khép kín + 1 tường ngăn + 2 cửa → tab Triển khai › Chú thích › **Dim** → quét cả vùng → Enter | Dim đủ 4 phía: hàng trong = mép tường / mép ô cửa (tới mặt lớp vữa), hàng ngoài = tổng; chân đường gióng hở khỏi tường một khoảng hàng; kiểu dim `M-Dim_1.<tỷ lệ>`, layer dim; thông báo "Đã dim N đoạn" |
| 1508 | Quét chọn sẵn tường rồi mới bấm **Dim** | Dim ngay, không hỏi quét lại |
| 1509 | Bấm **Dim**, quét lại đúng vùng vừa dim | Số dim không đổi, không có dim trùng |
| 1510 | MOVE hoặc kéo grip MỘT tường | Dim liên quan tự đổi số + chỗ, dim khác đứng yên, không giật; Ctrl+Z MỘT lần về như trước khi dời (tường lẫn dim) |
| 1511 | Đổi bề rộng một cửa (mini panel cửa); thêm một cửa; xóa một cửa | Hàng chi tiết của phía gần cửa theo ngay sau mỗi việc |
| 1512 | Kéo một dim ra xa (grip đường dim) hoặc kéo chữ dim; rồi dời một tường KHÁC | Dim đã kéo giữ nguyên chỗ người dùng để; dim còn lại theo tường |
| 1513 | Xóa một dim; rồi dời một tường khác | Dim đã xóa KHÔNG được vẽ lại |
| 1514 | MOVE cả tường lẫn dim sang chỗ khác | Không dim nào bị vẽ lại / nhân đôi |
| 1515 | ROTATE cả tường + dim 30°; rồi dời một tường | Dim giữ nguyên, xoay theo hình (không có bộ dim thứ hai nằm ngang); dim sau khi dời tường vẫn theo phương đã xoay |
| 1516 | MIRROR (xóa hình gốc) hoặc SCALE cả tường + dim | Dim giữ nguyên như vừa lật / phóng; thông báo "Bộ dim không còn khớp hình — đã chuyển Riêng"; KHÔNG có bộ dim mới vẽ đè |
| 1517 | Sau F 1516: bấm một dim → nút ⟳ **Cập nhật** trên panel | Dim vẽ lại khớp hình mới, chỉ một bộ |
| 1518 | Bấm một dim của bộ (không có lệnh đang chạy) | Mini panel **Bộ dim**: 4 ô Phía (Trên · Dưới / Trái · Phải), Đồng bộ ǀ Riêng, ⟳, thùng rác, dòng mờ "N dim · M sửa tay"; Esc đóng; bấm dim AutoCAD thường thì không hiện |
| 1519 | Bỏ tick **Trên**; tick lại; bỏ tick tới khi còn một phía rồi bỏ tiếp | Dim phía trên biến mất / hiện lại ngay; ô cuối cùng không bỏ được (tự tick lại) |
| 1520 | Chọn **Riêng** → dời tường; bấm ⟳; chọn lại **Đồng bộ** | Riêng: dim không theo; ⟳: theo; về Đồng bộ: theo ngay |
| 1521 | ▸ Nâng cao → **Gốc** | Dim đã kéo tay / đã xóa được vẽ lại như mới; dòng tóm tắt hết "sửa tay" |
| 1522 | Thùng rác trên panel | Cả bộ dim bị xóa, panel đóng; Ctrl+Z một lần trả lại |
| 1523 | Có lưới trục đi qua vùng (từ 3 trục mỗi phương): **Dim** → quét | 3 hàng mỗi phía: chi tiết → trục → tổng (trục đầu → trục cuối); chỉ 2 trục → 2 hàng (chi tiết + trục); lưới KHÔNG bị tool tự kéo dài |
| 1524 | Mặt bằng vẽ xiên: UCS › Object theo một tường → **Dim** → quét | Dim song song / vuông góc với tường xiên |
| 1525 | Nét CAD thường chưa chuẩn hóa (LINE, PLINE, block): **Dim** → quét | Dim các đầu nét / đỉnh / khung block ở phía gần nó + hàng tổng; sửa nét → dim theo |
| 1526 | Vùng quét có cột tool | Mép cột vào hàng chi tiết của phía gần nó |
| 1527 | Mặt bằng nằm trong block tầng: **Dim** → quét bản chèn block; rồi Mở block tầng → dời một tường → Lưu | Dim ra quanh tường trong block; mở block dim còn nguyên, dời tường dim theo, lưu xong dim còn nguyên |
| 1528 | Bản vẽ cũ có bộ dim theo lưới (trước V8): **Dim** → quét tường của mặt bằng đó | Bộ dim cũ được thay (dòng lệnh "Bộ dim cũ theo lưới đã được thay"), không có hai bộ đè nhau |
| 1529 | Khóa layer dim → dời một tường | Dim vẫn theo (không báo lỗi) |
| 1530 | Chọn một nét CAD đã dim → sửa toạ độ đầu nét trong bảng Properties | Dim theo sau khi nhả ô |
| 1531 | REFEDIT một block bất kỳ → bấm **Dim** | Báo "đang sửa block (REFEDIT / BEDIT)…", không vẽ; REFCLOSE xong Dim chạy bình thường |
| 1532 | Sau Ctrl+Z ở F 1510: Ctrl+Y | Tường + dim làm lại đúng, không có dim trùng |
| 1533 | Lưu, đóng, mở lại file → bấm một dim; dời một tường | Panel báo đúng số dim, không báo "sửa tay" oan; dim vẫn theo |
| 1534 | Mở file bằng AutoCAD KHÔNG có tool | Dim là dim AutoCAD thường: sửa, dời, xóa bình thường |
| 1535 | Không sửa gì, bấm ⟳ Cập nhật tất cả (đầu palette) | Không dim nào bị vẽ lại, không chậm thêm |
| 1560 | (nhánh `claude/chep-trien-khai`) File có bộ triển khai phòng trên mặt bằng xref (vd. KIMTON): bấm ⟳ một lần → quét chọn cả hàng khung tên + hình của 1–2 bộ → Ctrl+C → mở file KHÁC (hoặc file mới) → Ctrl+V bấm chỗ trống | Mặt bằng xref trong khung vẫn bị cắt đúng như file gốc (không bung cả tầng); mọi hình nằm đúng chỗ vừa dán, không cụm nào văng về gốc toạ độ, không nét cam dài; thông báo "Đã nhận bộ triển khai vừa dán" |
| 1561 | Ở file đích sau 1560: bấm ⟳; bấm một khung tên vừa dán đổi khổ / tỷ lệ | ⟳ không làm hình / khung nhảy; đổi khung → hàng khung của bộ đó xếp lại như ở file gốc; khung tên CÓ SẴN của file đích không bị dời |
| 1562 | File đích đã có bộ triển khai + khung tên riêng: dán bộ từ file khác vào chỗ trống | Khung tên và hình có sẵn của file đích đứng yên (trước bản này có thể bị kéo đi) |
| 1563 | File cũ (mở lại, CHƯA bấm ⟳ hay vẽ gì): Ctrl+C cả bộ → Ctrl+V sang file khác | Sau một nhịp, bộ vừa dán tự vẽ lại tại chỗ dán → mặt bằng xref có lại khung cắt (bản trước: bung XCLIP) |
| 1564 | Chỉ quét chọn mặt bằng + mặt cắt A của một bộ (không chọn mặt cắt khác) → Ctrl+C → Ctrl+V sang file khác → bấm ⟳ | Chỉ hai hình đã dán; ⟳ không tự thêm mặt cắt B / C / D |
| 1565 | Sau khi dán: Ctrl+Z một lần | Lùi cả lần dán lẫn bước tool nhận bộ (như không dán) |
| 1566 | File đích sau 1560: bấm mặt cắt / dim / ký hiệu hướng nhìn của bộ vừa dán; đổi một ô ở mini panel | Mini panel hiện như ở file gốc; đổi ô áp ngay, hình không nhảy chỗ |
| 1567 | File gốc có phòng đã vẽ len / phào / trần (vùng trần, khe rèm, đèn LED): quét chọn cả mặt bằng (tag phòng) + bộ triển khai → Ctrl+C → file khác Ctrl+V chỗ xa → sửa một tường / cửa của phòng (hoặc ⟳) | Bộ vẽ lại ngay tại chỗ dán; nét len / phào / trần nằm đúng trong phòng mới, không văng về chỗ cũ |
| 1568 | File A (KIMTON_T3): quét chọn mặt bằng xref + MỘT hàng khung của một bộ → Ctrl+C → file B đã có sẵn xref cùng tên ở chỗ khác → Ctrl+V chỗ trống | Bộ dán nằm đúng chỗ dán; KHÔNG có hình thừa ở chỗ cũ / dưới mặt bằng của B, không có nét chú thích kéo dài; thông báo "Đã nhận bộ triển khai vừa dán" |
| 1569 | Sau 1568: Ctrl+Z một lần, rồi Ctrl+V lại chỗ khác | Ctrl+Z lùi cả lần dán; dán lại vẫn đúng chỗ, không hình thừa |
| 1570 | Sau 1568: bấm mặt bằng phòng / mặt đứng của bộ vừa dán; sửa một tường của phòng trên mặt bằng đã dán (hoặc ⟳) | Mini panel hiện; bộ vẽ lại ngay trong các khung đã dán, không nhảy về toạ độ file A |
| 1571 | Bấm một cửa trên mặt cắt / mặt bằng triển khai (cửa xref hoặc nền đối tác) → mini panel Cửa | Có ô **Đỉnh (mm)** = bậu + cao (cửa 2400 bậu 0 → 2400; cửa sổ 1400 bậu 900 → 2300); KHÔNG còn dòng chữ "Mã D7" dưới Đồng bộ / Riêng |
| 1572 | Gõ Đỉnh = 2600 → Enter | Cao thành 2600 − bậu, bậu giữ nguyên; mặt cắt vẽ lại cửa cao mới; Ctrl+Z một lần lùi lại |
| 1573 | Gõ Đỉnh ≤ bậu (vd. cửa sổ bậu 900, gõ 800) → Enter | Báo "Đỉnh phải cao hơn bậu", ô trả về số cũ, bản vẽ không đổi. Đổi Bậu → Cao giữ, Đỉnh tự đổi theo |
| 1574 | Bấm vào mã cam (vd. D7) góc trên bên phải panel → gõ tên mới (vd. DV-01) → Enter | Mã đổi trên panel + mọi bản vẽ: Đồng bộ = mọi cửa cùng mã đổi; Riêng = chỉ cửa này. Esc khi đang gõ = thôi (panel vẫn mở); bấm ra ngoài = đổi |
| 1575 | Cửa xref, Đồng bộ: đổi mã thành mã của KIỂU cửa khác (vd. D2) | Báo "Mã D2 đã có ở kiểu cửa khác…", mã giữ nguyên. Chọn Riêng rồi đặt D2 thì được (chỉ cửa đó) |
| 1576 | Sau 1574 (cửa xref): bấm Cập nhật xref → mở file xref | Cửa trong xref (và kiểu cửa) mang mã mới |
| 1577 | Bấm một cửa xref trên hình triển khai → mini panel Cửa | Có ô **Rộng (mm)** đúng rộng cửa. Cửa nền đối tác: ô Rộng mờ, không gõ được (rộng theo nét đối tác) |
| 1578 | Đồng bộ: gõ Rộng = 1000 → Enter | Mọi cửa cùng mã đổi rộng 1000 trên các hình triển khai; Ctrl+Z một lần lùi lại. Riêng: chỉ cửa đang chọn đổi. Gõ 50 → báo "Rộng là số ≥ 100 (mm)", không đổi |
| 1579 | Sau 1578: bấm Cập nhật xref → mở file xref | Cửa trong xref (kiểu cửa nếu Đồng bộ) rộng mới |
| 1580 | Mặt bằng có xref đã chuẩn hóa: tab Triển khai › Chú thích › **Tag cửa** → quét qua nhiều cửa → Enter | Mỗi cửa một ký hiệu tròn giống block mẫu "Ky hieu cua": mã · rộng x cao · cos bậu (cửa đi ±0.000, cửa sổ bậu 900 → +0.900); nằm phía không có cánh mở / phía trong nhà; mặc định tỷ lệ 1/100: chữ mã cao 200, dòng kích thước và cos cao 150, tròn đường kính 960 |
| 1581 | Sau 1580: chọn một ký hiệu xem Properties / LIST | Block `<mã dự án>_TAG_CUA_…`, vòng tròn trên layer ký hiệu, chữ trên layer chữ (theo ⚙ Tiêu chuẩn); vòng tròn che nét bên dưới (wipeout) |
| 1582 | Tag cửa lần nữa, quét qua các cửa đã có ký hiệu | Không tạo thêm; báo "Các cửa đã có ký hiệu". Quét vùng không có cửa → báo "Vùng quét không có cửa" |
| 1583 | Tag cửa, quét trúng đúng MỘT cửa | Ký hiệu cam đi theo con trỏ; bấm = đặt chỗ đó; Enter = chỗ mặc định; Esc = thôi, không vẽ gì |
| 1584 | Bản vẽ trống: vẽ vài tường + cửa của tool → Tag cửa quét qua | Ra ký hiệu như 1580 (không cần lưới, tầng) |
| 1585 | Bấm một ký hiệu cửa → mini panel **Ký hiệu cửa** | Tên D…, ô Tỷ lệ (vd. 1/100) + hàng nút 10 · 20 · 25 · 50 · 100 · 200 (nút đúng tỷ lệ đang dùng sáng), Hiện: Kích thước / Cao độ, Đồng bộ ǀ Riêng, thùng rác; ▸ Nâng cao: ô Mẫu. Esc đóng panel |
| 1586 | Đồng bộ: bấm nút 50 (hoặc gõ 75 / 1/75 → Enter) | MỌI ký hiệu cửa đang Đồng bộ đổi cỡ theo tỷ lệ mới, đứng tại chỗ; ô Tỷ lệ hiện 1/50, nút 50 sáng; Ctrl+Z một lần lùi. Gõ chữ linh tinh → báo "Tỷ lệ dạng 1/100 hoặc 100" |
| 1591 | File đã tag cửa bằng bản trước (ký hiệu to, chữ 250 / 180 ở 1/100): bấm ⟳ | Ký hiệu đổi sang bản nhỏ (chữ 200 / 150 ở 1/100), đứng tại chỗ, chữ gõ tay giữ |
| 1592 | Cửa có mã / kích thước dài (vd. rộng 12000 → "12000x3150") → Tag cửa | Dòng chữ dài tự co ngang cho nằm trong vòng tròn; sửa cửa ngắn lại → chữ giãn về như cũ |
| 1587 | Chọn một ký hiệu → Riêng → Tỷ lệ 100; bỏ tick Kích thước | Chỉ ký hiệu đó nhỏ lại và còn 2 dòng (mã + cos); các ký hiệu khác giữ nguyên. Bấm lại Đồng bộ → về như các ký hiệu khác |
| 1588 | ▸ Nâng cao → Mẫu chọn mẫu khác | Ký hiệu đổi hình theo mẫu (Đồng bộ: mọi ký hiệu đồng bộ), chữ giữ |
| 1589 | MOVE một ký hiệu, kéo grip chữ MA, gõ tay chữ KICHTHUOC (ATTEDIT / bấm đúp) → sửa cửa (đổi Cao ở panel cửa, hoặc kéo cửa tool) → ⟳ | Chữ mã / cos tự theo cửa mới; ký hiệu ở chỗ đã dời; chữ đã kéo giữ chỗ; chữ gõ tay giữ nguyên |
| 1590 | Xóa cửa (cửa tool) có ký hiệu → ⟳; chọn nhiều ký hiệu → thùng rác | Ký hiệu của cửa đã xóa giữ nguyên chữ cũ. Thùng rác xóa các ký hiệu đã chọn; Ctrl+Z trả lại |
| 1593 | Mặt bằng có cửa (tool vẽ hoặc xref đã chuẩn hóa): tab Thống kê → **Bảng thống kê cửa** → quét qua 3 cửa (2 cửa cùng mã) → bấm chỗ trống | Hình khung A3 đi theo chuột; bấm xong ra khung + bảng 2 cột (mỗi mã một cột), SỐ LƯỢNG 02 BỘ / 01 BỘ, ký hiệu cửa giống Tag cửa, tên CỬA ĐI / CỬA SỔ |
| 1594 | Xem hình trong bảng (sau 1593) | Cửa chưa có mẫu: khung chữ nhật + dim rộng (dưới) + dim cao (trái); cửa sổ thêm dim bậu + tổng. Mặt bằng: dải tường + cánh mở (cửa đi) / nét kính (cửa sổ) + dim rộng. Nét sàn ngang + ký hiệu cos ±0.000 SÀN HOÀN THIỆN ở cột đầu |
| 1595 | Quét 4 mã trở lên | Khung thứ hai bên phải (mỗi khung tối đa 3 cột), cùng đáy |
| 1596 | Gán mẫu mặt đứng / mặt bằng cho một cửa trong bảng (mini panel cửa → ô Mẫu) | Ô hình của mã đó trong bảng đổi sang đúng hình mẫu (block _MD / _MB như hình triển khai); các cột khác không vẽ lại |
| 1597 | Đổi rộng / cao / bậu của một cửa trong bảng (mini panel cửa, hoặc kéo cửa tool) | Hình + dim + chữ kích thước trên ký hiệu của mã đó tự đổi (cửa tool: ngay sau thao tác; cửa xref: ngay khi đổi ô) |
| 1598 | MOVE một chữ / dim trong bảng, xóa một nét khác → đổi cửa (1597) hoặc bấm ⟳ | Chữ / dim đã dời giữ chỗ dời, nét đã xóa không hiện lại; phần khác vẫn theo cửa. Ctrl+Z một lần lùi cả lệnh tạo bảng |
| 1599 | Bảng ở layer: Properties chọn khung, đường kẻ, chữ, dim, cửa | Khung trên layer khung bản vẽ; đường kẻ + chữ layer chữ; dim layer dim (kiểu M-Dim_1.100); cửa layer cửa; nét sàn layer kết cấu |
| 1600 | File tổng có xref chứa cửa sổ bục (mẫu mặt bằng nhô ra ngoài tường, vd. W303): bấm vào nét phần nhô ra; rồi bấm nét cửa trong tường; rồi bấm khoảng trống giữa bục | Hai lần đầu hiện mini panel Cửa đúng mã W303; bấm khoảng trống thì chọn xref như thường (không panel) |
| 1601 | File có tường tool + cửa lùa vẽ bằng nét nằm trong KHE giữa hai đoạn tường (như ảnh 10/12): tab Vẽ › Chuẩn hóa › Cửa → bấm nét cửa → Enter → quét qua → Enter | Dòng lệnh "tìm được N cửa (x trên tường, y cửa tự do)"; nhận xong: cửa thành block cửa đúng chỗ nét cũ; HAI đoạn tường giữ nguyên (không nối, không mất đoạn nào) |
| 1602 | Cửa "CỬA TRƯỢT + XẾP" dài trong khe (ảnh 10/12) + cửa đi vẽ đứng riêng (không có tường) → Chuẩn hóa › Cửa | Cả hai thành cửa tự do, không còn báo "không cửa nào nằm trên tường tool"; hình block trùng nét cũ (cánh, cung, ray) |
| 1603 | Cửa nằm TRỌN trong một đoạn tường → Chuẩn hóa › Cửa | Như cũ: tường được khoét ô cửa (cửa trên tường), chỉ đoạn tường đó vẽ lại |
| 1604 | Bấm một cửa tự do | Mini panel Cửa: đổi kiểu, lật bản lề / phía mở, khuôn / lanh tô, mẫu, thùng rác. Đổi ô → block vẽ lại ngay tại chỗ; không có kéo grip dọc tường |
| 1605 | MOVE / ROTATE / MIRROR một cửa tự do → ⟳ | Cửa đứng đúng chỗ / góc bạn đặt (AI đã thử MOVE + ROTATE + ⟳ trên AutoCAD thử); MIRROR → hình lật theo |
| 1606 | Tag cửa quét qua cửa tự do; COPY một cửa tự do rồi Tag cửa quét bản chép | Mỗi cửa (cả bản chép) một ký hiệu đúng mã · rộng x cao · cos (AI đã thử); đổi kiểu cửa tự do ở panel → chữ ký hiệu tự theo |
| 1607 | Bảng thống kê cửa (hình) và bảng thống kê cửa dạng bảng có cửa tự do | Cửa tự do có trong bảng như cửa trên tường (dày tường = bề dày khung cửa) |
| 1608 | Chuẩn hóa › Cửa quét trúng bàn ghế cùng layer cửa | Bàn ghế hiện thành một nhóm trong bước xem nhóm → chọn Loại "Bỏ qua" → Nhận: bàn ghế giữ nguyên nét |
| 1609 | File tổng gắn CÙNG một file xref dưới hai tên block (như file KIMTON T1: `MB_KT_T1_v2` + `KIMTON_T1_MB`): bấm ⟳ ở bộ triển khai có cửa đã gán mẫu mặt đứng (D3) | Block mẫu cửa nằm đúng ô cửa trên mặt cắt (không lệch ra ngoài hình); AI đã thử Tag cửa trên ca dựng lại: 2 bản chèn → 2 ký hiệu đúng chỗ (code cũ chỉ ra 1) |
| 1610 | Sau 1609: chọn mẫu / đổi kiểu cửa ở bản chèn của tên block này, xem cửa cùng vị trí ở bản chèn của tên block kia | Cả hai hiện cùng mẫu / kiểu mới |
| 1611 | File tổng có xref đã chuẩn hóa cửa tự do (cửa trong khe tường / cửa đứng riêng): bấm vào nét cửa tự do đó (kể cả cánh mở, cung) | Mini panel Cửa (xref) hiện đúng mã / rộng / cao của cửa đó; bấm phần tường bên cạnh không ra cửa |
| 1612 | Tag cửa quét qua vùng có cửa tự do trong xref; rồi bấm thẳng một cửa tự do của xref | Mỗi cửa tự do một ký hiệu đúng chỗ, đúng mã · rộng x cao (AI đã thử: 2 bản chèn xref × 2 cửa tự do → 4 ký hiệu; bấm một cửa ở bản chèn thứ hai → đúng cửa đó) |
| 1613 | Ở panel cửa xref (1611) đổi cao / kiểu / mẫu, xem Tag cửa + bảng thống kê cửa; rồi bấm **Cập nhật xref**, mở file xref | Đổi Rộng to hơn vẫn được (không báo "không nằm gọn trong tường"); ký hiệu + bảng đổi theo ngay; file xref: block cửa tự do đổi thông số, vẫn đúng chỗ / góc / lật cũ |
| 1614 | Panel cửa xref của cửa tự do (1611): bấm nút **Sửa vị trí, bản lề** (mở tab xref chọn sẵn cửa) | Tab xref mở, cửa tự do được chọn sẵn, mini panel Cửa hiện |
| 1615 | File có cửa tự do đã đóng vào block tầng (Đóng tầng): đổi kiểu cửa ở bảng kiểu cửa, gán mẫu cửa Đồng bộ, cập nhật bảng thống kê cửa | Cửa tự do trong block tầng đổi hình ngay (không cần REGEN), bảng đếm cả cửa đó |
| 1616 | File tổng có sửa cửa xref chờ ghi (nút Cập nhật xref sáng) rồi gỡ xref đó (hoặc chuyển bản chèn sang tên block khác cùng file, như `MB_KT_T1_v2` → `KIMTON_T1_MB`); bấm Cập nhật xref | Không còn thông báo "không còn xref này trong bản vẽ tổng"; cùng file → sửa ghi vào xref còn lại (AI đã thử: cửa tự do nhận cao mới, đúng chỗ); gỡ hẳn → nút không sáng vì nó |
| 1617 | File tổng KIMTON: bấm Bảng thống kê cửa → quét TỪ TRÁI SANG PHẢI (khung xanh) qua vài cửa của mặt bằng xref → Enter → đặt bảng | Bảng vẽ đủ các cửa có tâm trong khung (AI đã thử trên bản sao: 10 mã, 11 cửa); trước đây báo "vùng quét không có cửa" |
| 1618 | Như 1617 nhưng quét từ phải sang trái (khung xanh lá), và bấm chọn một cửa xref | Vẫn như cũ: lấy cửa xref trong khung / dưới điểm bấm |
| 1619 | Tag cửa: quét trái → phải qua cửa xref chưa có ký hiệu; rồi Bảng thống kê cửa: chỉ quét qua các ký hiệu cửa (không quét tới cửa) | Tag cửa gắn ký hiệu cho cửa trong khung; bảng nhận cửa của các ký hiệu được quét |
| 1620 | Tab Thống kê › Bảng thống kê cửa: quét 3 cửa trên mặt bằng, bấm góc → bảng A3 1/100 | Bảng cách đều 4 cạnh khung A3 3000 (đo bằng DIST); ký hiệu cos "SÀN HOÀN THIỆN" nằm trong cột nhãn bên trái, chân cos trên nét sàn, chữ không đè đường kẻ |
| 1621 | Sau F 1620: chọn nét sàn ngang trong bảng | Layer `A_Grid` (nét trục, chấm gạch); in / xem thấy gạch đều như nét trục mặt cắt |
| 1622 | Sau F 1620: cửa có mẫu mặt đứng (cánh mở có nét đứt hướng mở) | Nét đứt hướng mở gạch dày đều (không còn thưa), liền mạch qua góc. Mặt cắt / triển khai phòng dùng cùng mẫu cũng đổi theo |
| 1623 | Bấm một cửa tool vẽ trên mặt bằng → mini panel Cửa → mở ▸ Cấu tạo → chọn một mẫu (vd. "Nhôm hệ 55 kính 8 ly") | Chữ mẫu vào ô; rời ô / Enter → thông báo đã ghi; bảng cửa có cửa đó tự đổi hàng CẤU TẠO; mọi cửa cùng mã cùng cấu tạo |
| 1624 | Sau F 1623: sửa chữ trong ô (chữ dài tự xuống dòng trong bảng), bấm ☆ | Lưu thành "mẫu của tôi" (icon đổi thành thùng rác); đóng / mở AutoCAD → mẫu vẫn ở ĐẦU danh sách; bấm thùng rác → bỏ mẫu |
| 1625 | Ở file tổng có xref: bấm cửa xref (hoặc cửa nền đối tác) → mini panel Cửa → ▸ Cấu tạo → gõ chữ | Ghi được (không cần Cập nhật xref — cấu tạo lưu ở file đang mở); bảng cửa có mã đó đổi theo |
| 1626 | Sau F 1623: gõ U (Ctrl+Z) một lần | Cấu tạo về như trước, bảng cửa cũng về |
| 1627 | Mở ▸ Cấu tạo, đóng mini panel, bấm cửa khác | Khối Cấu tạo nhớ đang mở / đóng; ô hiện đúng cấu tạo của mã cửa mới bấm (trống nếu chưa có) |
| 1628 | Sau F 1620: xem ký hiệu cos "SÀN HOÀN THIỆN" trong bảng; bấm đúp chữ (Enhanced Attribute Editor) | Mũi ký hiệu đúng nét sàn, chữ không cắt nét sàn (mẫu cos mới — F 1630); TEN cao 200, Width Factor 0.7. Cỡ chữ cos ở mặt cắt / trục cos KHÔNG đổi |
| 1629 | Mini panel Cửa ▸ Cấu tạo: mở ô chọn mẫu | Danh sách ~65 mẫu theo nhóm ("Gỗ tự nhiên · …", "Nhôm hệ slim · …", "Cửa sổ · …"), cuộn được; mẫu của tôi đứng đầu |
| 1630 | Bảng cửa cũ: bấm ⟳; xem ký hiệu cos "SÀN HOÀN THIỆN" | Mũi tam giác ĐÚNG trên nét sàn (không còn hở); vạch ngang cao hơn, chữ tên nằm giữa vạch và nét sàn như hình mẫu; mặt cắt / trục cos vẽ lại cũng theo mẫu mới |
| 1631 | Cửa CÓ mẫu mặt bằng (ô Mặt bằng có hình), khuôn nằm lệch trong tường: ▸ Nâng cao › Trong tường bấm lần lượt Phía mở / Giữa / Phía kia | Mỗi lần bấm cả cửa (khuôn + cánh + cung) dời sát mặt phía mở / giữa / sát mặt kia; U lùi từng bước |
| 1632 | MOVE cửa vuông góc tường một đoạn nhỏ (vd. 40) — vẫn trong / sát tường | Cửa nằm đúng chỗ đã dời, không bị kéo về; bấm cửa → hàng Trong tường không nút nào sáng; bấm Giữa → cửa về giữa |
| 1633 | MOVE cửa ra hẳn ngoài tường (xa hơn nửa bề dày) | Không báo cấm, không kéo về: cửa thành **cửa tự do** đúng chỗ thả (bấm ra mini panel Cửa, mã giữ nguyên), ô cửa trên tường khép lại; U một lần → trả cửa về tường |
| 1634 | Cửa không mẫu mặt bằng (ký hiệu tool vẽ) bấm vào | Không có hàng Trong tường (khuôn choán đủ bề dày); MOVE ngang vẫn dời được như F 1632 |
| 1635 | Cửa đối tác đã chuẩn hóa (mẫu mặt bằng có khoảng trống, khuôn lùi vào tường): bấm cửa → ▸ Nâng cao › Trong tường | Chưa nút nào sáng (cửa đứng đúng như mẫu); bấm Phía mở → khuôn sát mặt tường phía mở; Giữa → giữa tường; Phía kia → sát mặt kia; cánh + cung đi theo khuôn; mọi cửa cùng mã cùng đổi |
| 1636 | Sau F 1635: bấm ⇕ dưới ô Mặt bằng (cửa có khuôn gờ lệch) | Khuôn lật tại chỗ, vẫn NẰM TRONG tường; cánh + cung giữ nguyên phía mở; bấm ⇕ lần nữa → về như cũ |
| 1637 | Chuẩn hóa cửa đối tác có cung mở cửa nét đứt (TPA_XREF_DOORS) | Block cửa vẽ cung NÉT ĐỨT, gạch dày đều như cửa trong bảng thống kê cửa; cung nét liền của đối tác vẫn nét liền |
| 1638 | Mặt bằng định vị cửa (cửa có Tag / cửa xref): Bảng thống kê cửa quét trái → phải và phải → trái qua các cửa | Bảng vẽ đủ các cửa (không còn "Vùng quét không có cửa") |
| 1639 | Bảng thống kê cửa nhiều khung: MOVE riêng một khung (rồi thử MOVE cả bảng), sau đó chọn cấu tạo cho một cửa ở khung đã dời (mini panel Cửa ▸ Cấu tạo) | Chữ cấu tạo hiện ĐÚNG trong ô CẤU TẠO của khung ở chỗ mới; khung không dời giữ nguyên; U lùi được |
| 1640 | Bảng cửa đã dời (khung / cả bảng) bằng bản cũ, có chữ cấu tạo nằm lạc ở chỗ cũ: bấm cửa xref D102 → mini panel Cửa → gán / đổi mẫu Mặt đứng (Đồng bộ) | Bảng vẽ lại hình mặt đứng D102 theo mẫu ở đúng khung; chữ cấu tạo lạc tự về ô CẤU TẠO của khung |
| 1641 | Mini panel Cửa → ô Mặt đứng → Chọn mẫu → quét cửa lùa có chữ "FIT", mũi tên ↔ (tô đặc / leader / PLINE có bề rộng), hatch kính phủ qua đố → Enter | Ô xem trước có chữ; mặt đứng / bảng cửa / mặt cắt: chữ và mũi tên còn, đúng chỗ; dim đo nếu có quét vào thì bỏ |
| 1642 | Cùng mẫu 1641: nhìn hatch kính trên mặt đứng triển khai / bảng cửa | Hatch KHÔNG đè lên đố / khung / nẹp kính; mỗi ô kính một vùng hatch, mẫu / góc hatch như mẫu vẽ |
| 1643 | Cửa có mẫu 1641 nhưng rộng hơn mẫu (cỡ khác) | Cửa giãn, chữ dời theo ô kính, cỡ chữ KHÔNG to ra |
| 1644 | Nút lật ⇔ / ⇕ / xoay dưới ô Mặt đứng của cửa có chữ; cửa nhìn từ phía kia trên mặt đứng triển khai | Chữ dời chỗ nhưng luôn đọc xuôi (không ngược / không soi gương) |
| 1647 | File có nhiều xref (vd. KIMTON T4) → bấm một cửa trên mặt cắt / mặt đứng triển khai, rồi bấm lần lượt vài cửa khác | Mini panel cửa hiện ngay, không khựng (lần bấm đầu sau mở file có thể chậm hơn chút) |
| 1648 | File có mặt cắt triển khai đã dời nguyên khối, cửa trên mặt cắt đang khác mẫu trên mini panel → mở file, sửa bất kỳ (hoặc gõ TPA_ROOM_DEPLOY_SYNC) | Cửa trên mặt cắt vẽ lại đúng mẫu đang thấy trên mini panel; bảng thống kê cửa cũng đúng mẫu; mặt cắt vẫn ở chỗ đã dời |
| 1649 | Dời nguyên một mặt cắt triển khai, rồi sửa riêng 1 dim trong đó → đổi mẫu mặt đứng của một cửa trên mini panel | Mặt cắt vẽ lại ở chỗ mới với cửa theo mẫu mới; dim sửa tay giữ nguyên |
| 1652 | Bấm một cửa tool vẽ trong file (vd. D4), rồi mở file tổng bấm một cửa xref (vd. D305) | Hai mini panel CÙNG bố cục: Loại · Kiểu ⚙ (chỉ cửa trong file) · Kích thước R × C · Bậu / Đỉnh · Lanh tô ⚙ · một hàng [Đồng bộ \| Riêng] + icon … 🗑 · Mẫu cửa · 3 ô mẫu |
| 1653 | Cửa D4 (Đồng bộ) trong file: gõ Rộng 1000 → Enter | Mọi cửa kiểu D4 rộng 1000 (giữ khoảng tới nách gần); bảng kiểu cửa cũng ra 1000; Ctrl+Z một lần lùi hết |
| 1654 | Cửa D4: bấm Riêng → gõ Cao 2400, rồi Bậu 200 | Chỉ cửa này đổi, ô Đỉnh hiện 2600; cửa D4 khác giữ nguyên; bấm lại Đồng bộ → cửa về đúng số của kiểu D4 |
| 1655 | Cửa D4: bấm Loại → Cửa sổ | Mã kiểu đổi thành S… (mọi cửa cùng kiểu thành cửa sổ); mặt cắt / bảng cửa theo cửa sổ |
| 1656 | Cửa tự do (block cửa đứng riêng): đổi Rộng / Bậu, Riêng / Đồng bộ | Như cửa trên tường; cửa giữ chỗ / góc người dùng đặt |
| 1657 | Ô mẫu: chọn mẫu Mặt bằng, Mặt đứng, Mặt cắt lần lượt | Ba ô GIỮ NGUYÊN cỡ trước và sau khi chọn mẫu; icon thùng rác, lật, xoay vừa cỡ (nhỏ hơn icon thường một chút), xếp dọc mép phải TRONG ô; chữ Mặt bằng / Mặt đứng / Mặt cắt giữa ô; bấm từng icon vẫn chạy |
| 1658 | Cửa tool trong file: bấm mã cửa trên đầu panel (vd. D4) → gõ D10 → Enter (Đồng bộ), rồi một cửa khác bấm Riêng → đổi mã | Đồng bộ: kiểu D4 đổi tên D10, mọi cửa cùng kiểu đổi theo; Riêng: chỉ cửa đó đổi mã; gõ mã trùng một kiểu khác (Đồng bộ) → báo, không đổi — như cửa xref ở file tổng |
| 1659 | Bấm cửa tool trong file / cửa xref ở file tổng, mở ▸ Nâng cao | Không còn ô Bước kéo; cửa trong tường có trát còn ô Vữa má cửa |
| 1660 | Bấm một cửa (cửa đang chọn, có grip) → bấm ô Mặt đứng (trống) rồi ô Mặt bằng (đã có mẫu) | Mỗi lần bấm: dòng lệnh hỏi "Quét chọn nét mẫu …", chờ bạn quét (KHÔNG tự lấy block cửa đang chọn); quét xong → ô đó thêm / thay mẫu mới; Esc giữa chừng → cửa vẫn được chọn, panel vẫn mở. Thử cả cửa xref ở file tổng |
| 1661 | Bản vẽ có bộ triển khai phòng (mặt cắt có hatch, dim, ghi chú vật liệu): kéo grip / MOVE một chữ ghi chú vật liệu trên mặt cắt | Chữ đứng đúng chỗ thả, leader nối theo chữ gần như tức thì; hatch / dim / nét mặt cắt KHÔNG nháy vẽ lại |
| 1662 | Quét chọn NGUYÊN một mặt cắt (hoặc mặt đứng) triển khai → MOVE sang chỗ khác | Dời xong mượt (không khựng ~1 giây như trước); hatch, dim, cửa, ghi chú giữ nguyên; leader vẫn nối đúng chữ |
| 1663 | Sau 1661 / 1662: Ctrl+Z một lần, rồi Ctrl+Y | Một lần Ctrl+Z lùi cả thao tác dời (chữ / mặt cắt về chỗ cũ, leader theo); Ctrl+Y làm lại đúng |
| 1664 | Sau 1662: MOVE riêng mặt bằng phòng của bộ đó (khối neo) | Mặt bằng vẽ lại ở chỗ mới; mặt cắt đã dời đứng yên ở chỗ của nó |
| 1665 | Sửa tường / cửa của mô hình (mini panel hoặc grip) có trong bộ triển khai | Hình triển khai vẫn cập nhật theo như trước (không bị bỏ sót) |
| 1666 | Dời một chữ ghi chú sang phía bên kia mặt cắt (qua giữa hình) | Bộ vẽ lại ghi chú phía mới đúng như trước (leader đổi phía) |
| 1667 | Mặt bằng có phòng (tag tên phòng): MOVE / kéo grip tag tên phòng sang chỗ khác TRONG phòng, làm vài lần | Tag dời ngay, không khựng; diện tích giữ nguyên; bộ triển khai của phòng KHÔNG vẽ lại (hatch, dim không nháy) |
| 1668 | Dời tag tên phòng sang một phòng khác (ra ngoài biên phòng cũ) | Phòng tìm lại biên theo chỗ mới như trước (diện tích đổi theo phòng mới) |
| 1669 | Sau khi cài bản này: mở file có bộ triển khai, sửa bất kỳ (hoặc gõ TPA_ROOM_DEPLOY_SYNC) | Mọi bộ vẽ lại MỘT lần (lâu hơn chút); các lần sau bình thường |
| 1670 | Bộ triển khai có cột nằm trong tường / sát tường lệch vài mm (vd. WC P1 — MẶT CẮT C) | Mặt cắt không còn nét thấy đứng ở mép cột; cột nhô hẳn ra phòng (≥ 30 mm) vẫn có nét thấy; dim chi tiết không còn ô 100 thừa |
| 1646 | Mini panel Cửa → ô Mặt đứng / Mặt cắt → Chọn mẫu → quét cửa nhôm có khung / đố vẽ NHIỀU nét song song + hatch kính (+ hatch nhôm trong khung) → Enter | Xong ngay (dưới 1 giây, không treo AutoCAD); hatch kính khoét theo đố; hatch nhôm trong khung vẫn còn |
| 1650 | Bấm một trục của dãy A–E (hoặc 1–5) → mini panel → bật ô **Giảm dần** cạnh Tên (ô tên ngắn, Giảm dần + Đánh tiếp cùng hàng); rồi tắt lại; thử U | Bật: chữ trong bóng đảo thành E…A (5…1), trục / dim / khoảng giữ nguyên chỗ, trục phụ "2a" đổi theo trục gốc; tắt: về A…E; U lùi một lần. Trục phụ / nhóm 1 trục: không có ô này |
| 1651 | Mini panel trục → nút thêm trục phụ (hoặc bấm một trục phụ có sẵn, vd. Aa / 2a) | Hiện dim ảo cam tới hai trục song song gần nhất (trục gốc + trục kế) như trục chính; Tab / gõ số trên một dim → chỉ trục phụ dời cho đúng khoảng đó, trục kia đứng yên; U lùi một lần |
| 1671 | Bản vẽ TRỐNG: tab Trục & Cos → [Trục đơn] → bấm 2 điểm dọc, 2 điểm dọc khác, 2 điểm ngang → Enter | Ba trục đúng chỗ bấm, tên 1, 2, A; bóng tên cỡ 1/100; không bảng nào hiện |
| 1672 | Sau 1671: [Trục đơn] bấm điểm đầu sát lưới đó (trong vùng bóng) → điểm cuối | Trục mới vào CÙNG lưới (tên 3), bấm trục → mini panel cùng lưới; trục bấm xa mọi lưới → lưới riêng mới |
| 1673 | [Trục đơn] bấm từ trên xuống / phải sang trái; bật Ortho, bắt điểm (Endpoint) | Trục vẫn đúng hai điểm; bóng tên ở cùng phía như trục vẽ từ dưới lên / trái sang phải |
| 1674 | Bấm một trục → mini panel: hàng Tỷ lệ hiện 1/100; mở ô chọn → 1/200; rồi gõ 150 + Enter; rồi Ctrl+Z | Bóng tên + nét đứt to theo 1/200, rồi 1/150; Ctrl+Z một lần về tỷ lệ trước; lưới khác không đổi |
| 1675 | Sau 1674 chọn 1/200: vẽ lưới mới (Vẽ lưới / Trục đơn) | Lưới mới cỡ 1/200 (nhớ lần trước); đóng mở AutoCAD vẫn nhớ |
| 1676 | File có xref mặt bằng đối tác (lưới trục nằm trong xref, có bóng tròn): [Quét lưới] → bấm một nét trục của xref → Enter → quét khung qua phần lưới cần lấy | Dòng lệnh báo layer "xref\|…"; bảng lưới gợi ý chỉ các nét trục (không nét tường, không vòng tròn bóng); trục nằm đúng chỗ nét xref; nét xref ngoài khung quét không lấy |
| 1677 | Quét lưới: Enter ngay ở bước chọn layer (lần đầu) | Như trước: mọi layer, chỉ nét ở Model (block / xref bỏ qua). Lần sau Enter ngay = dùng layer đã chọn lần trước; gõ X = bỏ hết |
| 1678 | Quét khung qua một lưới tool đang có + nhiều nét trục xref bên phải | Trục mới nối tên 7, 8, 9… theo thứ tự trái → phải (không thành 6a, 6aa) |
| 1679 | Tab Trục & Cos, phần Cao độ | Ba nút [Vẽ cao độ] (cam) · [Cos đơn] · [Quét cao độ] giống hàng Lưới trục; dưới là CAO ĐỘ ĐÃ LƯU (trống: một dòng nhắc) và BẢNG CAO ĐỘ (tóm tắt + hình); bấm hình → mở Bảng cao độ |
| 1680 | [Vẽ cao độ] → Mẫu Nhập số, Cao tầng `3600 3x3300`, Cos đầu ±0.000, Tên đầu Tầng 1 → Vẽ → bấm điểm ±0.000 → bấm đầu phải | Hình xem trước 5 nét (Tầng 1–4, Mái); vẽ ra 5 trục cos ±0.000 → +13.500 đúng tên; Bảng cao độ KHÔNG đổi; mở lại bảng thì số vừa gõ còn nguyên |
| 1681 | [Vẽ cao độ] → Mẫu Bảng cao độ → Vẽ (gõ T trước điểm đầu để chọn tầng) | Như trục cos cũ: theo Bảng cao độ (Đồng bộ), ô số khóa; sửa Bảng cao độ → các trục này dời theo |
| 1682 | [Cos đơn] bấm 2 điểm ngang cạnh bộ cos ở 1680 (cao hơn ±0.000 khoảng 3 m) → bấm thêm 2 điểm dưới ±0.000 → Enter | Không hỏi cos: nét 1 hiện cos đúng theo vị trí (vd. +3.000), nét 2 cos âm; bấm xa mọi bộ cos → hỏi "Cos của nét" (Enter = ±0.000) |
| 1683 | File có nét cao độ đối tác (nét ngang, có thể trong block / xref): [Quét cao độ] → bấm một nét cao độ → Enter → quét khung → bấm nét ±0.000 (hoặc Enter = nét thấp nhất) | Mỗi nét ngang thành một trục cos có ký hiệu, cos tính từ nét ±0.000; nét khác layer không lấy; hai phần bản vẽ cạnh nhau cùng cao độ = hai trục riêng; nét ở Model được hỏi xóa |
| 1684 | Bấm một trục cos → mini panel: hàng Tỷ lệ 1/100 → chọn 1/200 → Ctrl+Z | Ký hiệu cos cả BỘ to theo 1/200 (bộ khác không đổi); Ctrl+Z một lần về 1/100. Sau đó vẽ cao độ mới → mặc định 1/200 (nhớ lần trước) |
| 1685 | Panel trục cos → ★ → gõ tên "Nhà phố" → Enter | Thẻ "Nhà phố" hiện trong CAO ĐỘ ĐÃ LƯU (hình + tóm tắt); mở bản vẽ khác → bấm thẻ → bấm 2 điểm → ra cùng bộ cos; thùng rác xóa thẻ, trục trên bản vẽ giữ nguyên |
| 1686 | [Vẽ cao độ] → Mẫu chọn "Nhà phố" (★) → Vẽ; rồi đặt UCS xoay 30° → [Cos đơn] | Ra bộ cos như mẫu đã lưu; với UCS xoay, nét theo phương UCS |
| 1687 | File có mặt bằng đã ĐÓNG BLOCK tầng (tường / cửa nằm trong block): [Tag cửa] → quét qua vài cửa (thử cả quét trái → phải và phải → trái) | Mỗi cửa trong vùng quét một ký hiệu, đúng chỗ |
| 1688 | Như 1687 nhưng [Tag cửa] → bấm MỘT điểm sát một cửa trên block → Enter | Rê ký hiệu của đúng cửa đó (như bấm cửa rời) |
| 1689 | File tổng có xref mặt bằng nằm TRONG một block (hoặc file tổng xref file A, file A lại xref mặt bằng B): [Tag cửa] quét qua cửa | Ký hiệu đúng chỗ, đúng mã; block chèn 2 chỗ → quét chỗ thứ hai cũng ra ký hiệu (không báo "đã có ký hiệu") |
| 1690 | Như 1689: [Bảng cửa] quét qua cửa của xref trong block | Bảng ra đủ mã cửa |
| 1691 | Quét [Tag cửa] qua xref bị AutoCAD tự phóng to / thu nhỏ (đơn vị file xref khác file tổng) | Dòng lệnh báo tên xref + tỷ lệ (vd. ×25,4) và lý do đơn vị, không chỉ "không có cửa" |
| 1692 | Tab Trục & Cos: [Vẽ cao độ] vài tầng (hoặc mở bản vẽ có trục cos cũ), phóng vừa | Nét trục cos là nét gạch chấm như nét lưới trục (không còn như nét liền); đổi ô Tỷ lệ trên panel → gạch to / nhỏ theo |
| 1693 | Bấm chọn một trục cos có ký hiệu ở đầu trái | Ô vuông kéo (grip) đầu trái nằm ở MÉP NGOÀI ký hiệu (ngoài chữ cos / vạch), đầu phải không ký hiệu thì ở đầu nét; nét đứt cam gióng cũng nằm ở mép ngoài ký hiệu |
| 1694 | Như 1693: kéo grip đầu trái sang trái 2 m rồi thả | Nét dài thêm đúng 2 m, ký hiệu đi theo đầu nét; các trục cos thẳng hàng (đầu đang khóa) chạy theo; Ctrl+Z một lần lùi hết |
| 1695 | Như 1693: kéo grip GIỮA lên 500 | Cả nét + ký hiệu dời lên 500; trục Riêng trong bộ: chữ cos đổi theo (+500 — sửa 14/12, trước đó cos giữ số cũ) |
| 1696 | Bấm chọn trục cos "Tầng 2" (giữa hai trục khác) | Hiện 2 dim ảo nét đứt cam: xuống trục dưới (vd. 3600) và lên trục trên (vd. 3300) |
| 1697 | Như 1696: Tab (hoặc gõ số) trên dim xuống, gõ 3900, Enter | Trục Tầng 2 lên +3.900 (ký hiệu, chữ cos đổi theo); trục Đồng bộ → Bảng cao độ đổi cos tầng, trục khác giữ nguyên; dim ảo cập nhật 3900 / 3000; Ctrl+Z một lần trả lại |
| 1698 | Chọn một trục cos Riêng (bộ vừa Vẽ cao độ bằng Nhập số) | Cạnh ô Tên có ô "Tự đánh" đã tick; trục Đồng bộ thì ô này ẩn |
| 1699 | Như 1698: COPY trục "Tầng 2" lên 1650 (bấm chọn đúng nét, không cần chọn ký hiệu) | Bản chép có chữ cos mới (vd. +5.250, không còn +3.600), ký hiệu ở đầu nét; tên nhảy lại: bản chép "Tầng 3", các tầng trên đánh tiếp, trục trên cùng vẫn "Mái"; Ctrl+Z một lần lùi hết |
| 1700 | Như 1699: ERASE một trục giữa dãy | Ký hiệu của trục xóa mất theo; tên các tầng trên nhảy xuống cho liền số |
| 1701 | Như 1698: bỏ tick "Tự đánh", COPY thêm một trục | Bản chép có cos theo chỗ chép nhưng KHÔNG đổi tên trục nào; tick lại → tên cả bộ đánh lại ngay |
| 1702 | Như 1698: gõ tên "Lầu 1" cho trục DƯỚI CÙNG, Enter | Các trục trên thành Lầu 2, Lầu 3…; trục trên cùng giữ "Mái". Gõ tên có số cho trục giữa dãy → tên trả về theo dãy + báo "bỏ ô Tự đánh để đặt tên riêng" |
| 1703 | Như 1698: kéo ô giữa (grip giữa) một trục lên 500, hoặc MOVE riêng nét đó | Chữ cos đổi theo chỗ mới (+500), tên đánh lại nếu vượt trục khác; MOVE CẢ bộ (chọn hết nét + ký hiệu) → cos giữ nguyên |
| 1704 | Như 1698: bấm icon Bảng cao độ trên mini panel | Bảng tên "Bảng cao độ — bộ trục cos này", chỉ có các cao độ của bộ đang chọn (không có cột Dầm / Cao tường); đổi cos một dòng, xóa một dòng, ＋ thêm tầng trên, Lưu → các trục của bộ đổi / mất / thêm đúng, Bảng cao độ dự án không đổi; Ctrl+Z một lần trả lại |
| 1705 | Chọn một trục cos Đồng bộ (vẽ theo mẫu Bảng cao độ), bấm icon Bảng cao độ | Mở Bảng cao độ dự án như trước |
| 1706 | Bấm chọn một cửa trên tường (vd. D1). Trên mini panel, NHẤN GIỮ ô hình Mặt bằng rồi kéo chuột ra bản vẽ, nhả chuột | Con trỏ thành mũi tên 4 chiều lúc kéo; nhả ra → cửa D1 bám theo con trỏ, dòng lệnh "Bấm chỗ đặt cửa, Space xong [X Xoay 90°/L Lật]" |
| 1707 | Như 1706: bấm 2 chỗ, gõ X rồi bấm chỗ thứ 3, gõ L rồi bấm chỗ thứ 4, Space | 4 cửa D1 cùng hình cửa gốc; cửa 3 xoay 90°, cửa 4 lật; cửa cuối đang được chọn + mini panel Cửa của nó (mã D1, Đồng bộ) |
| 1708 | Như 1707: Ctrl+Z một lần | Mất cả 4 cửa vừa đặt (một lệnh = một bước) |
| 1709 | Bấm (không kéo) ô Mặt bằng / Mặt đứng trên panel | Vẫn như cũ: mở chọn mẫu (kéo dưới vài điểm ảnh không tính là kéo) |
| 1710 | Cửa đã có mẫu Mặt đứng: nhấn giữ ô Mặt đứng kéo ra, bấm 2 chỗ (L ở chỗ thứ 2), Space | 2 hình mặt đứng cửa đứng thẳng, cái thứ 2 lật; [Tag cửa] / [Bảng cửa] KHÔNG đếm 2 hình này. Ô Mặt cắt trống → kéo không được |
| 1711 | Bấm chọn một hình mặt đứng vừa đặt | Mini panel Cửa của mã đó; nút lật → hình lật tại chỗ (không bị úp ngược / biến mất) |
| 1712 | BEDIT block cửa mặt bằng của một cửa trên tường (vd. vẽ thêm một nét trong vùng cánh mở), BCLOSE lưu | Dòng lệnh "đọc lại block cửa sửa tay: D1 mặt bằng"; mọi cửa D1 (trên tường + cửa kéo ra, cả cửa xoay / lật) có nét mới đúng chỗ tương ứng |
| 1713 | BEDIT block `…_CUA_D1_MD` (hình mặt đứng), thêm một nét, BCLOSE lưu | Mọi hình mặt đứng D1 (kéo ra + hình triển khai / bảng cửa) đổi theo; ô Mặt đứng trên panel hiện hình mới |
| 1714 | Cửa D1 có thông số Riêng (panel gạt Riêng) rồi làm như 1712 | Cửa Riêng giữ hình cũ, cửa Đồng bộ đổi |
| 1715 | Xóa cửa trên tường đã dùng để kéo ra, rồi BEDIT block mặt bằng / mặt đứng của các cửa còn lại | Vẫn đọc lại được (không báo "không còn cửa nguồn") |
| 1716 | Đóng BLOCK một đoạn tường có cửa D1 (BLOCK, chọn tường + cửa), chèn block xoay 90°. Bấm block ngay chỗ cửa (thân tường cạnh ô cửa hoặc vùng cánh mở) | Mini panel Cửa D1 hiện (không phải panel block thường); bấm chỗ khác của block xa cửa → không hiện panel cửa |
| 1717 | Như 1716: nhấn giữ ô Mặt bằng kéo ra, bấm 2 chỗ, Space | 2 cửa D1 cùng hình với cửa trong block (LIST: cùng tên block `…_CUA_D1_…`), xoay theo block (90°) |
| 1718 | Như 1716: trên panel bấm lật bản lề / đổi Cao | Cửa TRONG block đổi; panel vẫn mở; nút Dời → thông báo "Cửa nằm trong block — mở block để dời" |
| 1719 | Bấm một cửa trên mặt bằng phòng / mặt cắt triển khai (cửa gốc nằm trong file) | Mini panel Cửa của cửa gốc; kéo ô Mặt bằng ra → cùng block cửa gốc |
| 1720 | File tổng gắn xref có cửa D1 đã chuẩn hóa: bấm cửa xref, nhấn giữ ô Mặt bằng kéo ra, bấm 2 chỗ | 2 cửa D1 trong file tổng; tab Kiểu cửa của file tổng có D1 (cùng Rộng / Cao như xref) |
| 1721 | Như 1720: chọn cửa vừa kéo ra (Đồng bộ), đổi Cao 2300 | Mọi cửa D1 file tổng đổi; thông báo có nút "Cập nhật xref"; bấm cửa xref → panel hiện Cao 2300; bấm "Cập nhật xref" → mở file xref thấy D1 cao 2300 |
| 1722 | Như 1720: bấm cửa xref, đổi Cao 2450 trên panel cửa xref | Cửa D1 kéo ra trong file tổng (mặt bằng + mặt đứng) đổi theo 2450 |
| 1723 | Như 1716 (block có cửa D1) + một cửa D1 ở Model: chọn cửa ở Model (Đồng bộ), đổi Cao | Cửa D1 TRONG block cũng đổi cao, bản chèn block hiện ngay (không cần REGEN) |
| 1724 | Như 1716: bấm block chỗ cửa → trên panel bấm xóa mẫu Mặt đứng (hoặc chọn mẫu khác) | Đổi được, panel vẫn mở (không báo "cửa đang chọn không còn") |
| 1725 | Bấm một block thư viện lớn (nội thất, không có cửa tool) và một hình trích đoạn | Không hiện panel Cửa, không khựng |
| 1726 | Tab Vẽ › nhóm Cửa: nút **Mã cửa** (icon bảng) ngay sau Đặt cửa. Bấm; rồi bấm một cửa → ⚙ trên mini panel cửa | Cả hai mở CÙNG bảng "Mã cửa": trái danh sách mã, phải chi tiết mã đang chọn |
| 1727 | Bản vẽ có: 1 cửa D1 trên tường ở Model, 1 cửa D1 kéo ra (+ 1 hình mặt đứng D1 kéo ra), một block chứa 2 cửa D1 chèn 2 lần, một xref có 2 cửa D1. Mở Mã cửa | D1 số **9**; khung phải "File 3 · Block 4 · Xref 2 · Tổng 9" (hình mặt đứng không đếm). Mã chưa dùng (DT, S1…) chữ mờ, số 0 |
| 1728 | Gõ "S" vào ô Tìm mã…; rồi gõ "zzz"; rồi xóa chữ | Chỉ còn mã / mô tả có S; "zzz" → "Không có mã khớp"; xóa chữ → đủ lại |
| 1729 | Đổi ô Mã D1 → DX, Lưu. Rồi Ctrl+Z một lần | Mọi cửa D1 (tường, cửa kéo ra, trong block, hình mặt đứng) thành DX; tag cửa / bảng cửa đổi theo; Ctrl+Z một lần trả lại D1 |
| 1730 | Đổi Mã D2 thành "d1" (trùng D1) | Ô Mã viền đỏ + "Trùng mã khác"; bấm Lưu → chân bảng đỏ, bảng không đóng; sửa lại D2 → hết đỏ |
| 1731 | Gõ "abc" vào ô Rộng; rồi gõ 1000; Lưu | "abc" → "Nhập số lớn hơn 0"; 1000 → hết lỗi; Lưu → mọi cửa của mã rộng 1000 (giữ khoảng tới nách gần) |
| 1732 | Chọn D2 (đang có cửa), bấm thùng rác | Khung vàng "D2 đang có n cửa trong file / block." + Chuyển sang [D1 ▾] · Chuyển · Thôi · Xóa n cửa. Bấm Thôi → khung tắt, D2 còn |
| 1733 | Như 1732: chọn D1, bấm Chuyển, Lưu | D2 biến khỏi danh sách; cửa D2 thành D1 tại chỗ (rộng theo D1); số của D1 tăng đúng |
| 1734 | Như 1732: bấm "Xóa n cửa", Lưu. Rồi Ctrl+Z một lần | Cửa D2 mất, ô tường khép lại; cửa D2 kéo ra + hình mặt đứng D2 bị xóa; Ctrl+Z một lần trả hết |
| 1735 | Chọn D1, bấm icon chép (Nhân bản), Lưu | Thêm mã mới (vd. D3, chép từ D1), số 0 |
| 1736 | Bấm Dọn (icon chổi), Lưu; rồi PURGE (chỉ xem danh sách) | Mã số 0 bỏ khỏi danh sách (mã có trong block chưa chèn thì giữ); block `…_CUA_…` của mã đã bỏ / tên cũ không còn trong bản vẽ; nút Dọn mờ khi hết mã thừa |
| 1737 | File tổng gắn xref có mã chỉ có trong xref (file tổng chưa có kiểu đó); mặt bằng đã đóng block tầng có cửa | Mã xref hiện cuối danh sách, mờ, không sửa / xóa được; cửa trong block tầng tính cột File (không phải Block) |
| 1738 | Tab Vẽ → Thư viện cửa (lần đầu trên máy có thư viện cũ) | Thư mục `Documents\TP_Doors` tự tạo: 1 Mat bang / 2 Mat dung / 3 Mat cat / 4 Bo cua, mỗi phần có Cửa đi / Cửa sổ / Ô trống; model cũ hiện ở thẻ **Bộ cửa** (thông báo "đã chuyển n model cũ"); thư viện cũ vẫn còn nguyên |
| 1739 | Thẻ **Mặt đứng** → nhóm Cửa đi → **+ Thêm** → bấm một nét / kéo khung quanh hình mặt đứng một cửa trên bản vẽ | Cửa sổ Thư viện ẩn trong lúc chọn rồi hiện lại; mẫu mới có hình demo + "Số đo khi quét"; trong Explorer (icon ⇥) có file `.dwg` mới trong `2 Mat dung\Cửa đi` |
| 1740 | Như 1739 với thẻ **Mặt bằng** (bấm thêm góc bản lề như quét mẫu trên panel) và **Mặt cắt** | Mỗi thẻ có 1 mẫu, số trên thẻ tăng |
| 1741 | Mở file `.dwg` vừa tạo bằng AutoCAD (File → Open) | Hình mẫu nằm trong Model kèm tên; INSERT được block `TPA_LIB_…_MD` |
| 1742 | Thẻ **Bộ cửa** → + Thêm → đặt tên; ở 3 ô Mặt bằng / Mặt đứng / Mặt cắt chọn "Từ mẫu rời…" một mẫu; Lưu | 3 hình hiện trong 3 ô; danh sách có bộ mới với hình nhỏ; ô chọn về chữ "Từ mẫu rời…" (chọn lại được) |
| 1743 | Trong Bộ cửa: bấm icon ⌖ dưới ô Mặt cắt → quét nét mặt cắt trên bản vẽ | Ô Mặt cắt đổi theo nét vừa quét; Lưu → giữ |
| 1744 | Nhóm: + thêm "Cửa nhôm", đổi tên (gõ trong ô, Enter), kéo mẫu sang nhóm đó (ô Nhóm bên phải), xóa nhóm trống | Thư mục con trong TP_Doors đổi đúng như vậy |
| 1745 | Icon thư mục cạnh đường dẫn → chọn một thư mục trong Google Drive | Thư mục mới tự có 4 phần + 3 nhóm; mở AutoCAD lần sau vẫn nhớ đường dẫn. Máy khác chọn cùng thư mục → thấy đủ mẫu |
| 1746 | Bấm một cửa → mini panel Cửa → bấm ô **Mặt đứng** | Ô chọn nhanh hiện cạnh panel (nhóm ▾ + hình); dòng lệnh đồng thời "Bấm / quét nét mẫu…". Bấm một hình → mẫu áp ngay cho mã cửa, lời nhắc dòng lệnh tự hủy |
| 1747 | Như 1746 nhưng KHÔNG bấm hình — bấm / quét nét trên bản vẽ | Ô chọn nhanh đóng, mẫu lấy từ nét như trước (Mặt bằng: hỏi tiếp góc bản lề) |
| 1748 | Mini panel Cửa → nút **Bộ cửa** → bấm một bộ | Cả 3 mặt + vị trí trong tường của mã đổi theo bộ; rộng × cao, bậu giữ nguyên |
| 1749 | Mini panel Cửa → **Lưu vào thư viện** → gõ tên, chọn nhóm, Enter | Bộ cửa mới trong thẻ Bộ cửa đúng nhóm, có đủ 3 mặt của cửa |
| 1750 | Nút **Mã cửa** → chọn D1 → bấm ô Mặt đứng (viền cam khi rê chuột) → bấm một hình; nút **Bộ cửa** → bấm một bộ; Lưu | Ô chọn nhanh mở cạnh ô bấm, hình áp vào dòng D1; Lưu → mọi cửa D1 đổi hình. Mở mini panel cửa đối tác (nền đối tác) → bấm ô mẫu cũng ra ô chọn nhanh |
| 1751 | Đầu palette: bấm nút theme (icon trăng) một lần | Palette đổi sang nền xanh xám giống ribbon AutoCAD (thanh icon trái đậm hơn, ô nhập xanh xám), nút chính vẫn cam; icon thành hình tròn kẻ, rê chuột: "Giao diện: AutoCAD · bấm → Sáng" |
| 1752 | Ở theme AutoCAD: mở một mini panel (bấm một tường), một bảng giữa màn hình (Kiểu tường), rê chuột lên nút cho hiện chú thích, làm một việc cho hiện thông báo nhỏ | Mọi phần cùng tông xanh xám, chữ đọc rõ, không ô nào còn nền xám cũ / trắng |
| 1753 | Bấm nút theme tiếp → Sáng → bấm tiếp → Tối; đặt lại AutoCAD rồi đóng / mở AutoCAD | Vòng đổi Tối → AutoCAD → Sáng → Tối; mở lại vẫn đúng theme AutoCAD đã chọn |
| 1754 | Đầu palette: bấm nút theme cho tới khi chú thích ghi "Giao diện: GitHub" | Palette nền tối gần đen như trang GitHub, thanh icon trái đen hơn, khung / ô xám xanh, viền mảnh, nút chính vẫn cam; mini panel, bảng giữa màn hình, chú thích rê chuột cùng tông, chữ đọc rõ |
| 1755 | Máy đã chọn giao diện AutoCAD ở bản 0.4.4: cập nhật bản này, mở AutoCAD | Palette mở thẳng giao diện GitHub (không về Tối); vòng nút theme: Tối → GitHub → Sáng |
| 1645 | Mini panel Cửa ▸ Cấu tạo: chọn một mẫu trong danh sách, rồi bấm sang cửa khác | Ô chọn trở lại chữ mờ "Chọn mẫu" (không đè chữ); chữ cấu tạo vào ô bên dưới; chọn lại được cùng mẫu |
| 1052 | Panel "Viền hình" (bấm viền nét đứt mặt bằng triển khai) / panel "Khung bản vẽ" (bấm khung tên): kéo mỗi panel tới một chỗ, bấm qua lại | Mỗi panel hiện ở chỗ riêng đã kéo; tiêu đề "Viền hình" + tên hình; ô Khổ cách đều các ô dưới |
| 878 | Không có tool: INSERT block …-MBT1-TUONG tỷ lệ 1 vào chỗ trống | Hình đúng cỡ thật (không bị phóng 25,4 lần) — block đóng trước bản này: Mở block tầng → Lưu một lần trước |
| 856 | Bản vẽ có bộ triển khai phòng / bộ dim tự động cũ: bấm ⟳ Cập nhật | Dim chuyển sang kiểu M-Dim_1.<tỷ lệ> (chữ Arial vàng 2,5 mm, gạch ArchTick, đường xám); danh sách kiểu dim (DIMSTYLE) không còn TPA_DIM_… / TPA_TK_DIM_… |
| 857 | Mặt bằng 1/100: ⊢ Dim tự động; chọn một dim xem Properties | Kiểu dim M-Dim_1.100, nhìn giống hệt dim vẽ tay bằng kiểu M-Dim_1.100 của bạn |
| 858 | File MỚI (chưa có kiểu M-Dim): Triển khai phòng tỷ lệ 1/50 | Tool tự tạo kiểu M-Dim_1.50 cùng mẫu (in ra dim cùng cỡ với 1/100); số dim phía dưới không chạm mép sàn |
| 859 | File có sẵn kiểu M-Dim_1.100 bạn đã chỉnh (vd. đổi màu chữ): ⊢ Dim tự động | Tool dùng nguyên kiểu của bạn, KHÔNG sửa lại thông số |
| 910 | Bản vẽ có lưới trục bị chồng (chọn một trục ra "Block Reference (16)" như ảnh 23/11): bấm ⟳ Cập nhật | Dòng lệnh / thông báo "Đã gộp … lưới trục nằm chồng"; chọn lại một trục → chỉ còn 1 block trục + mỗi đầu 1 bóng; khung mặt bằng, dim, tag vẫn đúng chỗ, không còn dim / tag chồng |
| 911 | Sau F 910: COPY một trục rồi dán ĐÚNG CHỖ (điểm gốc = điểm đích), hoặc COPY cả lưới (neo + trục) không dời | Tool bỏ bản chép thừa, KHÔNG sinh thêm lưới; số block trục giữ nguyên |
| 912 | COPY cả lưới (neo + mọi trục + bóng) sang chỗ khác cách 30 m | Ra đúng MỘT lưới mới ở chỗ dán (không phải hai lưới chồng nhau); U một lần hoàn tác |

## G. Gửi kết quả cho Claude

- Ghi số thứ tự các dòng sai ở mục F + mô tả ngắn / ảnh chụp màn hình.
- Lỗi build: file `build-log.txt` (mục C).
- Lỗi khi chạy trong AutoCAD: file log mới nhất trong `%LocalAppData%\TP-Arch\logs\` (dán đường dẫn này vào thanh địa chỉ
  File Explorer) + chữ trên dòng lệnh (F2 để mở cửa sổ dòng lệnh lớn, copy).

Sau mỗi lần Claude sửa code: **đóng AutoCAD** → làm lại C → E → các dòng F bị sai.
