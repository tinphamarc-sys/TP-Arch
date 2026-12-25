# Quy hoạch lại tool: vẽ tự do, vẽ nhanh (chặng V)

Trạng thái: **Đã chốt hướng** (05–06/12/2026, người dùng trả lời 9 câu). ADR-0025. Thay bố trí tab của `docs/specs/ui/README.md` mục 2 (ADR-0007) khi các chặng
V2–V9 xong; tới lúc đó tab cũ vẫn chạy.

## Người dùng yêu cầu (05/12, tóm ý, giữ lời gốc chỗ quan trọng)

- "định hình lại tool theo hướng vẽ tự do và đa dụng hơn … bộ công cụ vẽ nhanh, tinh gọn workflow … tool không được phép ràng buộc bất cứ thao tác nào của người
  dùng, tool chỉ là công cụ để vẽ".
- "đặt việc cấp cho người dùng các nút vẽ nhanh cho mọi thao tác vẽ từ các cấu kiện cho tới triển khai, việc vẽ nhanh ra được là ưu tiên hàng đầu, sau đó tool hỗ trợ
  thêm thông số ẩn … để có thể điều chỉnh nhanh".
- "kiểu vẽ tự do, kiểu vẽ trước, định nghĩa sau, nếu không định nghĩa thì vẫn vẽ tiếp được, chứ không phải cấm, undo, hủy thao tác của người dùng".
- "không muốn tool bị vấn đề tab chính hoặc minitab có các nút chức năng y hệt nhau nhưng lại nằm lung tung … nút chức năng nào nằm ngay cạnh thao tác đó".
- "các công cụ điều chỉnh theo hướng vẽ cái nào, tác động cái nào có liên quan cần thì mới thay đổi … không phải làm gì cũng vẽ lại toàn bộ".
- "Tool từ giờ không nên tạo ra các chức năng vô giá trị cho việc vẽ nhanh, ví dụ như quy trình".
- "tạm thời vẫn phải đảm bảo các chức năng của tool vẫn chạy ổn, không được làm hỏng"; "bắt buộc là phải ưu tiên tận dụng lại các công cụ đã làm trước đó"; "Thuật toán
  công cụ triển khai phòng đang tốt tôi muốn khi sửa không được làm hỏng chức năng này, các chức năng tương tự yêu cầu kế thừa nó".

## 1. Bốn định lý (AGENTS.md mục 34 — áp cho MỌI tính năng mới và khi sửa tính năng cũ)

1. **Vẽ trước, định nghĩa sau.** Mọi nút vẽ chạy được trên bản vẽ TRỐNG — không tầng, không lưới, không kiểu, không khung bản vẽ, đối tượng chưa chuẩn tool. Thiếu thông
   tin → dùng mặc định / số lần trước (mục 22) + cho gõ tay trong lệnh. KHÔNG bao giờ "phải tạo … trước", không từ chối, không tự hoàn tác. Đối tượng chưa chuẩn tool
   (nét CAD, block, xref) → tool vẫn cố vẽ ra (có thể thiếu thông số), người dùng chuẩn hóa sau nếu muốn.
2. **Thông tin dự án chỉ là nguồn gợi ý / đồng bộ tùy chọn.** Tầng, cos, lưới, thông tin dự án KHÔNG ràng buộc đối tượng. Đối tượng chỉ theo chúng khi người dùng bật
   **Đồng bộ** trên mini panel của nó (23/12: không còn nút gạt — sửa là chỉ nét đó, nút "Áp cho …" mới ghi vào dữ liệu chung, ADR-0033; lưới trục còn gạt); tắt → sửa tự do. Không có thông tin → dùng số người dùng nhập.
3. **Mỗi chức năng một chỗ.** Tab = nút TẠO (vẽ / tạo nhanh). Mini panel = mọi chỉnh SỬA của đối tượng được chọn. Dòng lệnh = tùy chọn trong lúc vẽ. Không nút nào có ở
   hai nơi; thứ "không mang lại giá trị cho việc vẽ nhanh" (vd. Quy trình) thì bỏ.
4. **Đổi gì vẽ lại nấy** (mục 33): thao tác chỉ đụng đối tượng nó tác động và cái thật sự liên quan.

## 2. Các câu đã chốt (05–06/12)

| # | Câu hỏi | Người dùng chọn |
| --- | --- | --- |
| 1 | Thanh icon | **7 ô**: Dự án · Trục & Cos · Vẽ · Triển khai (gộp Khung nhìn + Chú thích) · Thống kê · Xuất bản · Đối tác; đáy giữ ⚙ Tiêu chuẩn · Trợ giúp |
| 2 | Nút sửa (F1, CHA1, TR1, EX1, BR1, J1, X1…) trên tab Vẽ | **Một hàng Sửa chung** cho cả tab, mặc định đóng (nút ▾), nhớ đóng / mở |
| 3 | Lựa chọn dưới dòng lệnh | **Chỉ tên 1–2 chữ, chữ cái đầu = phím**: `[Lưới/Nét/Cao]`; trùng chữ đầu → đổi từ khác. Thử gõ phím + bấm menu cạnh con trỏ với chữ có dấu trong AutoCAD TRƯỚC khi đổi đại trà |
| 4 | Ô Tầng đang vẽ + khung mặt bằng tầng | **Gán tầng khi cần**: bỏ ô tầng đầu palette và khung tầng bắt buộc; đối tượng mới tự do (cao = số gõ / lần trước); tầng gán khi quét mặt bằng lúc triển khai (cả mặt bằng = tầng X, cos gõ tay hoặc lấy bảng cao độ) hoặc bật Đồng bộ trên mini panel. Đối tượng cũ đã có tầng giữ nguyên |
| 5 | Nạp template dự án A vào B | **Tick nhóm rồi đè**: bảng nhỏ liệt kê nhóm (mặc định tick hết), nhóm tick thay bằng template, nhóm bỏ tick giữ của B; tự sao lưu trước (nút Gốc); hình đã vẽ chỉ đổi khi bấm ⟳ |
| 6 | Đổi khoảng trục bằng dim ảo | **Trục độc lập** như Revit; nút **Cả dãy** trên mini panel (nhớ) để các trục phía sau dời theo. MOVE / grip chỉ đổi trục bị đụng |
| 7 | Nút Mặt bằng (thay kịch bản) | **Quét → tick loại → đặt**: quét vùng mặt bằng (nét / block / xref) → mini panel tick loại (kiến trúc, kích thước, nội thất, lát sàn, trần — tick nhiều, mỗi loại một bản xếp cạnh nhau) → điểm đặt. CỘNG: bấm bản chép → mini panel đổi loại, tỉ lệ, **+ Khung tên**, ▸ nâng cao |
| 8 | Triển khai phòng | **Bấm là ra, bỏ bảng**: bấm trong phòng (tool tự nhận phòng tool / tường tool / nét CAD / xref — bỏ từ khóa "Nền đối tác") hoặc polyline kín → bộ theo mẫu đang chọn; mọi ô bảng thiết lập chuyển vào mini panel của hình (ô hay dùng ngoài, cấu tạo sàn / trần trong ▸); Thêm cửa + Lưu mẫu vào mini panel; dòng lệnh chỉ còn `[Chọn]`. CỘNG: **mặt bằng chưa chuẩn tool vẫn triển khai được mặt bằng + mặt cắt** — thêm bước quét mặt bằng + pick layer gán cho tường / cột / cửa…; mặt bằng là xref / block thì bản chép là chính xref / block đó (giữ chức năng đã làm); vẽ ra được là được, chuẩn hóa sau tùy người dùng |
| 9 | Thứ tự | **Gỡ ràng buộc trước**: V1 → V2 → V3 → V4 → V6 → V5 → V7 → V8 → V9 |

Tự chốt (theo định lý, ghi để AI sau làm đúng): lưới đã lưu nhớ TRÊN MÁY (danh sách gần đây, `ToolState`) + trong bản vẽ → dùng được ở bản vẽ khác; ▸ của mini panel mở
phần mở rộng ngay trong panel, bảng lớn (kiểu tường, kiểu cửa…) vẫn là bảng giữa màn hình mở từ nút trong panel; mặt cắt / mặt đứng không có lưới chuẩn → vẫn vẽ, chỉ
không có trục + dim trục.

## 3. Bố cục mới

> **24/12:** tab và nút hiện hành ở `picture-tabs.md` (ADR-0035): Vẽ tách thành Kiến trúc + Nội thất, Triển khai thành Bản vẽ + Ghi chú, Xuất bản đổi tên Hồ sơ, nhóm Chuẩn hóa về cạnh công cụ vẽ
> cùng loại. Hình dưới đây là bố cục 06/12.

```
 THANH ICON            NỘI DUNG
 ⌂ Dự án               Thông tin dự án (tùy chọn) · [Lưu template] [Nạp template] [Gốc]
 # Trục & Cos          [Vẽ lưới] [Trục đơn] [Quét lưới] · thẻ Lưới đã lưu · [Vẽ cao độ] [Cos đơn] [Quét cao độ] · thẻ Cao độ đã lưu · hình Bảng cao độ
 ✎ Vẽ                  SỬA ▾ (một hàng chung: F1 CHA1 TR1 EX1 O1 CO1 AR1 BR1 J1 X1 — mặc định đóng)
                       TƯỜNG  [Vẽ]  (Từ nét / Theo lưới = phím N / L trong lệnh — 17/12)
                       CỬA    [Đặt] [Thư viện]
                       KẾT CẤU [Cột] [Dầm] [Sàn]
                       NỘI THẤT [Phòng] [Đồ] [Trần]
                       CHUẨN HÓA [Xref] [Block] [Nét CAD]
 ▣ Triển khai          BẢN VẼ [Mặt bằng] [Mặt cắt] [Mặt đứng] [Trích đoạn] [Phòng] [3D] · Mẫu phòng (danh sách)
                       CHÚ THÍCH [Cos] [Dim] [Tag] [Ký hiệu]
 ☰ Thống kê            [Tường] [Cửa] [Cấu kiện] [Phòng] [Đồ]
 ⎙ Xuất bản            [Khung tên] [Danh mục] [In] · danh sách khung
 ⇄ Đối tác             giữ nguyên (quy hoạch sau)
 ⚙ Tiêu chuẩn · ? Trợ giúp (đáy)
```

- Tab: chỉ icon nhỏ + tên nhóm; tooltip "Tên lệnh · gõ tắt" (mục 21); KHÔNG đoạn mô tả, KHÔNG chữ nhắc dài; không cần lăn chuột trên màn hình 1080p.
- Nút vẽ = MỘT icon mỗi việc; biến thể của cùng việc nằm ở dòng lệnh / mini panel (vd. vẽ trần: một nút, giật cấp / khe rèm / khe LED là tùy chọn trong lệnh).
- **Mini panel hai lớp** (mọi đối tượng): lớp ngoài = ô dùng liên tục (kiểu, số đo, nút "Áp cho N … khác"); nút ▸ = chỉnh chuyên sâu; bảng lớn mở từ nút trong panel. Mọi ô nhớ
  lần trước (mục 22). Mini panel lúc VẼ và lúc CHỌN đối tượng cùng bố cục.
- **Dòng lệnh**: `[Lưới/Nét/Cao]` (câu 3) — từ khóa khai qua `PromptKeywords` (Core `KeywordLabels`), đổi một chỗ cho mọi lệnh.

## 4. Chuyển chức năng (hiện có → chỗ mới)

| Hiện có (tab › mục) | Chỗ mới |
| --- | --- |
| Dự án › Quy trình | **Bỏ** (không giá trị cho vẽ nhanh) |
| Dự án › Thông tin dự án | Dự án (tùy chọn; dùng cho khung tên qua nút pick trên mini panel khung tên — câu V9) |
| Dự án › Hồ sơ dự án (Xuất / Nạp .tpaproj, Gốc) | Dự án › **Template dự án** (Lưu / Nạp tick nhóm / Gốc) — dùng lại `ProjectPackage` |
| Trục & Cos › Bảng tầng, Vẽ ở tầng này, Sửa tầng | Trục & Cos › Bảng cao độ (không còn "vẽ ở tầng") |
| Trục & Cos › Thiết lập lưới, Vẽ trục, Sửa lưới, Kiểm tra lưới | Trục & Cos › Vẽ lưới (bảng gọn, bỏ "gắn tại đâu / phương"); sửa → mini panel lưới / trục |
| Trục & Cos › Trục từ nét CAD | Trục & Cos › Quét lưới |
| Trục & Cos › Mặt bằng các tầng (khung tầng) | **Bỏ bắt buộc**; vùng mặt bằng ghi nhận khi quét lúc triển khai (câu 4) |
| Ô tầng đang vẽ đầu palette, `TPA_LEVEL_UP / _DOWN` | **Bỏ** ô; lệnh giữ (ẩn) cho tới V4 |
| Tường › Vẽ, Theo lưới, Từ nét CAD | Vẽ › Tường |
| Tường › Tự trim giao (tick) | Mini panel tường (một chỗ) |
| Tường › danh sách Kiểu tường, Thêm / sửa kiểu | Mini panel tường (kiểu) + nút mở bảng kiểu trong panel |
| Tường › SỬA (F1, CHA1…) | Vẽ › hàng Sửa chung |
| Cửa › Đặt, Thư viện | Vẽ › Cửa |
| Cửa › Thay cửa, Dời / Lật / Xóa | Mini panel cửa |
| Cửa › Kiểu cửa, Loại cửa | Mini panel cửa (kiểu) + bảng mở từ panel |
| Cấu kiện › Cột / Dầm / Sàn (đặt, theo lưới) | Vẽ › Kết cấu (theo lưới = tùy chọn dòng lệnh) |
| Cấu kiện › Bảng kiểu cột / dầm / sàn, Lanh tô | Mini panel cấu kiện (kiểu, ▸ lanh tô) |
| Cấu kiện › Bảng thống kê | Thống kê |
| Nội thất › Đặt phòng, Cập nhật theo tường | Vẽ › Nội thất (cập nhật = mini panel phòng / tự chạy) |
| Nội thất › Đặt đồ, Thư mục thư viện | Vẽ › Nội thất; thư viện trong mini panel đồ |
| Nội thất › Bảng thống kê phòng / đồ | Thống kê |
| Khung nhìn › Kịch bản bản vẽ | Triển khai › Mặt bằng (câu 7) |
| Khung nhìn › Trích đoạn, Mặt cắt, Mặt đứng, 3D | Triển khai |
| Khung nhìn › Ký hiệu cắt… | Mini panel ký hiệu cắt |
| Triển khai › Triển khai phòng, Mẫu | Triển khai › Phòng + danh sách mẫu (câu 8) |
| Triển khai › Mặt bằng xref (Chuẩn hóa, Phạm vi, Tường, Cửa, Nét thấy, Cột, Trục, Xong, Hủy, Cập nhật xref) | Vẽ › **Chuẩn hóa** (mở rộng cho block / nét CAD — V7); Xong / Hủy / bước pick hiện trong mini panel phiên chuẩn hóa |
| Triển khai › Vẽ trần (Giật cấp, Khe rèm, Khe LED, Cập nhật trần) | Vẽ › Trần (một nút, tùy chọn dòng lệnh); Cập nhật trần → mini panel |
| Chú thích › Ghi cos, Dim tự động, Tag tường / cửa | Triển khai › Chú thích |
| Chú thích › Ký hiệu cos / tag (thiết kế, thư viện) | Mini panel ký hiệu → Thư viện → pick mẫu trong CAD (như kiểu cửa — V8) |
| Thống kê › bảng tường / cửa | Thống kê |
| Xuất bản › Khung bản vẽ, Danh mục, Đánh số lại, In | Xuất bản; sửa khung → mini panel khung |
| Đối tác › mọi mục | Giữ (V9) |

Lệnh `TPA_*` GIỮ NGUYÊN TÊN (gõ tắt / phím tắt người dùng không mất) — chỉ dời NÚT. Lệnh không còn nút (vd. Quy trình) gỡ hẳn trong cùng PR, không để mồ côi.

**Kết quả V2 (06/12, nhánh `claude/v2-thanh-icon`):**

| Phần | Đã làm |
| --- | --- |
| Thanh icon | 7 ô: Dự án · Trục & Cos · **Vẽ** · **Triển khai** · **Thống kê** · Xuất bản · Đối tác + ⚙ / Trợ giúp. Tab cũ Tường / Cửa / Cấu kiện / Nội thất → Vẽ; Khung nhìn / Chú thích → Triển khai (`CommandPlacements.CurrentTab` — tab nhớ lần trước vẫn mở đúng tab mới). Bỏ dòng mô tả dưới tên tab |
| Bảng lệnh → chỗ bấm | Core `TPArch.Core.Palette.CommandPlacements`: nhóm (tab, tên, thứ tự, thu gọn được, mở sẵn) + nút (lệnh, nhóm, tên, icon) + `Elsewhere` (lệnh không có nút → chỗ của nó: tab Dự án, mini panel, tự chạy, chỉ gõ…). Test repo đọc MỌI `[CommandMethod]` (160 lệnh): thiếu chỗ / hai chỗ / lệnh không còn / icon thiếu → đỏ |
| Hàng nút | UI `TPArch.UI.Shell.CommandBar` dựng từ bảng: chữ nhóm bên trái + hàng icon; rê chuột "Tên · gõ tắt" (theo ⌨ Phím tắt đang dùng) + trạng thái; nút chỉ sáng khi có việc qua `ITpaHost.AddCommandState` (Áp trần khi có thay đổi chờ, Ghi xref khi có cửa chờ, Giật cấp / Khe rèm / Khe LED tô màu nhấn khi đang vẽ) |
| Tab Vẽ | **Sửa ▸** (mặc định đóng, nhớ `palette.group.draw.edit.open`): Fillet, Chamfer, Cắt, Extend, Offset, Copy, Array, Tách, Gộp, Tách rời, Trim giao, Xóa · Tường · Cửa · Cột · Dầm (+ lanh tô) · Sàn · Nội thất · Trần · Chuẩn hóa (xref) |
| Tab Triển khai | Nút: Bản vẽ (triển khai phòng, mặt cắt, mặt đứng, trích đoạn, ký hiệu mặt cắt) · 3D · Chú thích (cos, dim, tag tường / cửa). Khối có danh sách (`ITpaHost.AddPaletteSection`): Mẫu phòng · Mặt bằng theo kịch bản (đóng sẵn) · Ký hiệu cos / tag (đóng sẵn) |
| Tab Thống kê | Bảng (tường, cửa, cấu kiện, phòng, đồ) · Cập nhật |
| Bỏ | Ô "tầng đang vẽ" đầu palette + thanh trạng thái (lệnh LT / XT còn tới V4, tầng vẫn tự theo khung mặt bằng đang xem); khối Quy trình tab Dự án; view cũ của các tab đã gộp |
| Chuyển | Nút mở thư mục thư viện đồ (tab Nội thất cũ) → icon cạnh ô Đồ trên mini panel đồ |
| AI tự chọn (không hỏi — câu hỏi mở mục 9) | Tên nhóm ngắn như trên; Kết cấu tách 3 hàng Cột / Dầm / Sàn (một hàng thì 3 icon bánh răng giống nhau); nhóm Chú thích KHÔNG thu gọn (chỉ 4 nút); 15 icon mới trong Dark.xaml |
| Để chặng sau | Từ khóa `[Lưới/Nét]`: chưa đổi — chờ AI thử menu cạnh con trỏ với chữ có dấu trong AutoCAD (`KeywordLabels`: menu chỉ gửi phần chữ ASCII đầu) → V2b. Xuất bản / Đối tác / ⚙ còn giao diện cũ → V9. Trần còn 3 nút Giật cấp / Khe rèm / Khe LED (mục 3 muốn MỘT nút, tùy chọn trong lệnh) → V6 (vẽ trần đi cùng triển khai phòng). Khối Kịch bản chưa nhớ ô tick / tầng / "Đặt vào khung" trên máy (có từ trước) → V6 thay bằng Mặt bằng quét. Khối Ký hiệu còn icon Lưu riêng (lưu ký hiệu cos đang chọn) → V8 |

**Kết quả V3 (06/12, nhánh `claude/v3-mini-panel`, nền V2):**

Người dùng chốt 06/12 (hỏi từng câu):

| # | Câu hỏi | Người dùng chọn |
| --- | --- | --- |
| V3-1 | Mini panel tường có 6 nút sửa trùng hàng Sửa của tab (Tách, Gộp, Tách rời, Bo, Chép, Mảng) — giữ ở đâu? | **Tab giữ, panel bỏ**: hàng Sửa = mọi lệnh kiểu AutoCAD (F1 … X1, Trim giao); mini panel chỉ giữ thứ của RIÊNG đối tượng đang chọn (kiểu, số đo, Lật, Xóa). Xóa tường bỏ khỏi hàng Sửa (panel đã có) |
| V3-2 | Chia hai lớp thế nào? | **Ngoài = ô hay đổi**: Kiểu ⚙, số đo chính, Đồng bộ \| Riêng, hàng Lật / Xóa. "▸ Nâng cao" = ô ít đổi (bước kéo, trim giao, vữa đầu / má, bo đặc, lanh tô, loại cửa, mẫu cửa 3 mặt, vị trí trong tường; phòng: hoàn thiện, hạ cos, cao trần). Ô chỉ hiện khi có (Bo đặc…) giữ luật đó trong ▸ |

| Phần | Đã làm |
| --- | --- |
| Khối "▸ Nâng cao" | UI `TPArch.UI.QuickPanel.PanelMore` (XAML: `<qp:PanelMore Key="wall">…</qp:PanelMore>`), mặc định đóng, nhớ đóng / mở theo loại panel (`panel.<Key>.more`). Tiêu đề ▸ / ▾ dùng chung với hàng Sửa của tab (`TPArch.UI.Controls.Collapse`) |
| ⚙ lúc vẽ | Kiểu tường / cửa / cột / dầm / sàn mở được cả lúc VẼ (trước chỉ khi chọn): lệnh vẽ dừng, bảng mở, đóng bảng (OK / Hủy) là lệnh vẽ tự chạy lại — Cad `CommandResume` (bảng gọi `Run` trong `finally`). Tường đang vẽ dở (≥ 2 điểm) được TẠO trước khi mở bảng (không mất phần đã vẽ); vẽ tiếp bắt đầu đoạn mới. Yêu cầu chờ gắn với bản vẽ, hết hạn sau 30 phút — tự gõ lệnh bảng không làm lệnh vẽ tự chạy. Loại cửa cũng vậy lúc đặt cửa. Mở ▸ làm đáy bảng ra ngoài màn hình → bảng đẩy lên vừa đủ |
| Tường | Ngoài: Kiểu ⚙, Đường vẽ, Cao, Lệch tim, Lật · Xóa. ▸: Bước kéo, Trim giao (Tự động — chung, trước ở tab Tường; Bỏ ở tường này), Vữa đầu, Bo đặc. Bỏ 6 nút trùng hàng Sửa |
| Cửa | Ngoài: Kiểu ⚙, thông tin, Lật bản lề · Mở vào / ra · Dời · Xóa. ▸: Bước kéo, Vữa má, Lanh tô (+ ⚙ thiết lập lanh tô), Loại cửa, Mẫu cửa 3 mặt (+ Thay nhiều cửa), Trong tường |
| Phòng | Ngoài: Tên / số, diện tích, cos (ẩn / hiện), ⟳ Cập nhật theo tường (trước ở tab), Xóa (icon). ▸: Sàn / Tường / Trần hoàn thiện, Hạ cos, Cao trần |
| Cột / dầm / sàn | ⚙ Kiểu hiện cả lúc đặt / vẽ / tạo (panel ít ô — không cần ▸) |
| Tab Vẽ còn lại | Sửa ▸ · Tường [Vẽ] (Từ nét / Theo lưới = phím N / L ở lượt điểm đầu — 17/12) · Cửa [Đặt, Thư viện] · **Kết cấu [Cột, Dầm, Sàn]** (theo lưới = phím T trong lệnh) · Nội thất [Phòng, Đồ] · Trần · Chuẩn hóa |
| Bảng lệnh | `CommandPlacements`: 15 lệnh chuyển từ nút tab sang `Elsewhere` "Mini panel …" / "Dòng lệnh … (T Trục)"; test `Edits_Of_One_Object_Live_In_Its_Mini_Panel`, `Draw_Tab_Has_Only_Create_Buttons_Except_The_Edit_Row` |
| Để chặng sau | Panel cột / dầm / sàn / đồ còn nút chữ "Xóa …" đỏ (đổi icon khi làm lại các panel đó); panel lưới / trục → V4; panel hình triển khai / ký hiệu cắt / trần → V6; phiên chuẩn hóa (Xong / Hủy trong panel) → V7; khung tên → V9 |

**V4 — Trục & Cos (người dùng chốt 06/12, hỏi từng câu):**

| # | Câu hỏi | Người dùng chọn |
| --- | --- | --- |
| V4-1 | Nhiều lưới trên một bản vẽ | **Mỗi lưới độc lập**: mỗi lần vẽ / quét là một lưới riêng; sửa lưới này không đổi lưới khác. Mini panel lưới có **Đồng bộ | Riêng** (Đồng bộ = theo lưới chung của dự án như trước). Lưới trong bản vẽ cũ giữ Đồng bộ |
| V4-2 | Bảng vẽ lưới | **Bảng gọn + bảng đủ ở panel**: bảng gọn chỉ Trục dọc (khoảng + tên đầu), Trục ngang (khoảng + tên đầu), Mẫu ★, xem trước → Vẽ → bấm điểm gốc. Bỏ Gắn tại / Góc. Đoạn thò, bóng tên, Đồng bộ ở mini panel lưới; ▸ Nâng cao: Cấu kiện đi theo, [Bảng đầy đủ…] (bảng lưới cũ cho xiên / quạt / cung / trục phụ) |
| V4-3 | Lưới đã lưu | **Chỉ lưu khi bấm Lưu** (không tự ghi mọi lưới vẽ / quét): lưới người dùng bấm ★ Lưu mới thành thẻ trên tab, xếp theo tên (như Mẫu lưới hiện có) |
| V4-4 | Trục cos MC / MĐ | **Bấm 2 điểm**: điểm 1 = cos ±0.000 (đầu trái), điểm 2 = đầu phải (dài); mỗi tầng một nét cos + ký hiệu cos (cùng block cos của tool) theo tỷ lệ đang dùng; gõ T trước điểm 1 để chọn tầng (mặc định tất cả). Chọn nét → mini panel: tên, cos, Đồng bộ | Riêng với Bảng cao độ (23/12 bỏ nút gạt, ADR-0033: sửa tên / cos → chỉ nét này, tách khỏi tầng; nút "Áp cho cả tầng …" ghi Bảng cao độ; "Theo bảng" = theo lại). Chưa có tầng → tầng mặc định ở ⚙ |
| V4-5 | Chia chặng | **Một PR** cho cả V4 |
| V4-4b | Ký hiệu trục cos (06/12, sau ảnh thử) | **Dùng chung** ký hiệu cos của triển khai (block COS + TEN, Tam giác / Tròn chia 4, cỡ theo tỷ lệ bản vẽ, tên nằm dưới vạch TRONG ký hiệu — bỏ chữ tên rời; trục cũ tự chuyển khi sửa / ⟳). **Hai đầu**: mặc định bật / tắt = mọi trục cos cùng phía (như bóng trục), lựa chọn phụ "Riêng" từng trục; thêm **kéo đầu + gióng / khóa gióng** như trục mặt bằng. Trục mới: ký hiệu **đầu trái** |

**Kết quả V4 (06/12, nhánh `claude/v4-truc-cos`, nền V3):**

| Phần | Đã làm |
| --- | --- |
| Trục độc lập (câu 6) | Đổi khoảng / kéo grip một trục → CHỈ trục đó dời (như Revit); ô **Cả dãy** trên mini panel (nhớ trên máy) → các trục sau dời theo. Chọn trục → dim ảo tới trục trước / sau (Core `GridAxisDims`), Tab / gõ số trên dim = sửa khoảng. Trục phụ ("2a", 11/12) cũng có dim ảo tới trục song song gần nhất mỗi bên; gõ số = chỉ trục phụ dời (`GridAxisEdits.SetDistance`) |
| Lưới riêng (V4-1) | `PlacedGrid.Own` (lưới mang hệ trục của chính nó). Mỗi lần Vẽ lưới / đặt lưới đã lưu = một lưới Riêng; lưới cũ giữ Đồng bộ. Mini panel lưới: **Đồng bộ \| Riêng** — Riêng → chép hệ trục chung thành của riêng; Đồng bộ → hệ trục theo lưới chung (lưới chung trống → lưới này thành lưới chung). Lưới riêng không bao giờ chồng với lưới khác (`GridStacking.SamePlace`) |
| Bảng vẽ lưới gọn (V4-2) | `TPA_GRID_QUICK` (UI `GridQuickDialog`, Core `GridQuick`): Mẫu (Nhập số / lưới ★), Trục dọc khoảng + tên đầu, Trục ngang khoảng + tên đầu, hình xem trước → **Vẽ** → bấm điểm gốc (giao trục đầu, hình tạm cam theo con trỏ, theo UCS). Số gõ nhớ trên máy. Bảng đầy đủ (xiên / quạt / cung / trục phụ) ở ▸ Nâng cao của panel lưới |
| Mini panel lưới | Ngoài: tên trục + Giảm dần + Đánh tiếp (một hàng), khoảng + Cả dãy, Lưới Đồng bộ \| Riêng + ★ Lưu, Đoạn thò, Bóng hai đầu, thêm trục phụ / xóa. ▸: bóng tên trục này, khóa gióng, Cấu kiện đi theo, Vẽ trục / Kiểm tra / Bảng đầy đủ |
| Lưới đã lưu ★ (V4-3) | `TPA_GRID_SAVE` (★ Lưu trên panel) ghi vào thư viện lưới trên máy (`%AppData%\TPArch\Grids`, chung với mẫu lưới G7) — dùng mọi bản vẽ. Tab: thẻ hình + tên + tóm tắt, sắp theo tên; bấm thẻ = `TPA_GRID_PLACE` (bấm điểm gốc); thùng rác = xóa khỏi thư viện (lưới trên bản vẽ giữ nguyên) |
| Quét lưới | Nút tab = `TPA_GRID_FROM_CURVES` có sẵn (13/12: chọn layer trước, xuyên block / xref — xem "Trục đơn, tỷ lệ lưới, quét lưới theo layer") |
| Trục cos (V4-4) | `TPA_LEVEL_AXIS`: bấm điểm ±0.000 (trái) → đầu phải; gõ T trước điểm 1 chọn tầng ("1,3-5", Enter = tất cả, nhớ trên máy). Mỗi tầng một nét polyline + ký hiệu cos của tool (cùng block `LevelMark`) + tên. Chưa có tầng → tầng mặc định ⚙. Dữ liệu `tpa.levelaxis` trên nét, sổ `TPA_LEVEL_AXES` trong NOD, vân tay `levelaxis` |
| Panel trục cos | Chọn MỘT nét trục cos → panel: Tên, Cos, **Đồng bộ \| Riêng**, icon Bảng cao độ. Đồng bộ: đổi tên / cos = đổi tầng trong Bảng cao độ (mọi trục cos Đồng bộ + bản vẽ cập nhật); Riêng: chỉ nét này dời. Bảng cao độ đổi cos → mọi trục cos Đồng bộ dời theo khi lưu bảng / ⟳ (`LevelAxes.FollowAll`). Tầng bị xóa → trục cos thành Riêng. COPY nét → bản chép thành trục cos mới (lần sửa đầu) |
| Tab Trục & Cos | Lưới trục: [Vẽ lưới] (chính) · [Trục đơn] (13/12) · [Quét lưới] · LƯỚI ĐÃ LƯU. Cao độ (13/12, như lưới trục): [Vẽ cao độ] (chính) · [Cos đơn] · [Quét cao độ] · CAO ĐỘ ĐÃ LƯU · BẢNG CAO ĐỘ (tóm tắt + hình — bấm hình = mở bảng; bỏ nút Bảng cao độ riêng). Bỏ khối "Mặt bằng các tầng" + bảng lưới trên tab (sửa lưới = bấm trục) |
| Bỏ | `TPA_LEVEL_UP / _DOWN` (LT / XT) — `ShortcutSet` v9 xóa gõ tắt cũ; nút "Mặt bằng tầng" trên ribbon → "Vẽ lưới" + "Trục cos" |
| Để chặng sau | Đối tác đổi tên trục của lưới Riêng vẫn ghi vào lưới chung (`GridPartnerApplier`); khớp đoạn thò theo dim tự động chỉ cho lưới chung; trục cos COPY chỉ theo Bảng cao độ sau lần sửa đầu; kéo grip khi có nhiều lưới Riêng chậm hơn (mỗi lưới một lần ghi) |

**Trục đơn, tỷ lệ lưới, quét lưới theo layer (13/12, người dùng: "thêm nút vẽ lưới đơn bên cạnh nút vẽ lưới, nút này bấm điểm đầu và điểm cuối sẽ ra 1 trục tự do, khi
bấm vào hệ trục trong minitab thêm chỗ thay đổi tự do tỉ lệ trục (hiện sẵn các tỷ lệ phổ thông, mặc định tỷ lệ 1/100), nâng cấp phần quét lưới có thể quét nhận nét xuyên
block, xref, trước khi quét sẽ pick để chọn layer trước, sau đó quét chọn thì chỉ lấy layer đã chọn làm trục"):**

| Phần | Cách làm (AI chọn, ghi lại để AI sau theo) |
| --- | --- |
| Trục đơn | Nút [Trục đơn] cạnh [Vẽ lưới] (+ ribbon) = `TPA_GRID_SINGLE`: bấm điểm đầu → điểm cuối (bắt điểm / Ortho như LINE) = MỘT trục cố định đúng hai điểm; lặp tới Enter / Esc như LINE. Trục đầu có điểm đầu hoặc cuối nằm trong khung bao một lưới đang có (nới 3 × tầm bóng theo tỷ lệ lưới đó) → vào lưới đó (Đồng bộ: lưới chung + mọi lưới Đồng bộ; Riêng: chỉ lưới đó); xa mọi lưới → lưới Riêng mới chỉ có trục này (gốc = điểm đầu, phương UCS, đoạn thò / bóng như lưới chung). Các trục sau cùng lệnh vào cùng lưới. Không hỏi tên: đánh tiếp như Revit — cùng phương với trục đã có → theo kiểu tên trục đó (số / chữ), không có → gần đứng = số, gần ngang = chữ; chiều trục luôn sang phải / lên trên. Core `GridSingleAxis` |
| Tỷ lệ lưới | Mini panel lưới, lớp ngoài, hàng "Tỷ lệ" dưới Đoạn thò: ô chọn sửa được, sẵn 1/20 · 1/25 · 1/50 · 1/75 · 1/100 · 1/150 · 1/200 · 1/250 · 1/500, gõ "200", "1/200", "1:200" + Enter cũng được. Chỉ LƯỚI đang chọn đổi (`PlacedGrid.Scale` — bóng tên, nét đứt trục), một bước UNDO. Lưới MỚI (vẽ lưới, trục đơn, quét, lưới đã lưu) lấy tỷ lệ chọn lần trước trên máy (`grid.scale`), chưa chọn = **1/100**; lưới cũ chưa đặt tỷ lệ giữ tỷ lệ bản vẽ như trước. Core `GridScales` |
| Quét lưới theo layer | Trước khi quét: "Bấm nét trục để chọn layer (…), Enter = quét" — bấm nét ở Model hoặc NÉT TRONG block / xref (layer của chính nét; nét layer "0" → layer bản chèn chứa nó), bấm nhiều lần = nhiều layer, `X Mọi layer` = bỏ hết; Enter ngay = dùng layer nhớ lần trước (còn trong bản vẽ). Quét chọn → chỉ nét trên layer đã chọn: nét ở Model + nét trong bản chèn được chọn (đọc lồng tới 8 cấp, xref đã nạp, toạ độ thật, chỉ nét chạm khung quét đã chọn bản chèn đó — bấm chọn bản chèn = cả bản chèn), bỏ vòng tròn kín bán kính < 1500 (bóng trục đối tác). Không chọn layer = như cũ (mọi layer, chỉ nét Model). Nét trong block / xref không bị hỏi xóa. Nhiều nét cùng dãy nhập vào lưới theo VỊ TRÍ (trái → phải, dưới → trên — `GridCurves.InOrder`), tên nối 7, 8, 9 chứ không chen thành 6a, 6aa. Core `GridScan` |
| Để sau | Nét trục nhập vào lưới có sẵn lấy độ dài tự động theo các trục cắt (như quét lưới cũ), không giữ đúng độ dài nét gốc; hình tạm khi bấm trục đơn chỉ là đường kéo của AutoCAD (chưa có bóng tạm) |

**Cao độ như lưới trục (13/12, người dùng: "đồng bộ bố trí giao diện và các nút chức năng vẽ nhanh và quét của cao độ giống như lưới trục" — hỏi 5 câu):**

| Câu | Người dùng chọn |
| --- | --- |
| 1 Bố cục | 3 nút như lưới: [Vẽ cao độ] (chính) · [Cos đơn] · [Quét cao độ]; Bảng cao độ mở bằng bấm hình cao độ (bỏ nút riêng) |
| 2 Vẽ cao độ | Bảng gọn (Cao tầng "3600 3x3300", Cos đầu, Tên đầu, hình xem trước) → Vẽ → bấm ±0.000 → đầu phải; tạo bộ cos **Riêng**, không đổi Bảng cao độ |
| 3 Cos đơn | Bấm điểm đầu → điểm cuối = một trục cos Riêng; cos TỰ TÍNH theo bộ trục cos gần; xa mọi bộ → hỏi gõ cos (Enter = ±0.000); tên để trống |
| 4 Quét cao độ | Như Quét lưới mới: bấm nét chọn layer, xuyên block / xref → quét chọn → mỗi nét ngang = một trục cos Riêng; LUÔN bấm nét ±0.000 (Enter = nét thấp nhất); không đọc chữ đối tác |
| 5 Làm thêm | Ô Tỷ lệ trên panel trục cos (tỷ lệ phổ thông, mặc định 1/100, nhớ lần trước) + Cao độ đã lưu ★ (★ Lưu trên panel → thẻ trên tab, bấm thẻ = bấm 2 điểm; bảng Vẽ cao độ có Mẫu ★) |

| Phần | Cách làm (AI chọn, ghi lại để AI sau theo) |
| --- | --- |
| Vẽ cao độ | `TPA_LEVEL_AXIS` mở `LevelQuickDialog` (Core `LevelQuick`): Mẫu = Nhập số / **Bảng cao độ** (trục Đồng bộ như cũ, ô số khóa, gõ T chọn tầng) / ★ đã lưu. Cao tầng gõ như khoảng lưới ("3600 3x3300"), tên tự đánh tiếp (`GridNameSequence`, tầng trên cùng "Mái"); số gõ nhớ `levels.quick.*`. Bộ mới lấy tỷ lệ nhớ `levels.scale` (chưa chọn = 1/100) |
| Bộ cao độ | Core `LevelSets`: các trục cos cùng phương (UCS lúc vẽ), cùng "mốc 0" (Y − cos lệch ≤ 1 mm) và chồng / gần nhau theo phương ngang (tầm 2000 × tỷ lệ / 100) = MỘT bộ. Cos đơn tìm bộ trong tầm đứng 12000 rồi nội / ngoại suy cos (làm tròn 1 mm) |
| Cos đơn | `TPA_LEVEL_SINGLE` (tab + ribbon): như LINE, lặp tới Enter / Esc. Nét đầu xa mọi bộ → hỏi cos; các nét sau cùng lệnh theo bộ đó |
| Quét cao độ | `TPA_LEVEL_SCAN` (tab + ribbon): hỏi layer bằng `AskScanLayers` ("nét cao độ", nhớ `levels.scan.layers`), đọc lồng block / xref như quét lưới. Core `LevelScan`: nét ngang (lệch ≤ 1°, dài ≥ 300) theo UCS; cùng cao độ ±1 mm gộp một hàng khi các đoạn cách nhau ≤ 1000 (hai phần bản vẽ cạnh nhau cùng cao = hai hàng). Hàng đã có trục cos nằm trùng → bỏ. Xong hỏi xóa nét Model đã thành trục cos (như quét lưới) |
| Tỷ lệ trục cos | Mini panel trục cos, hàng "Tỷ lệ" (như panel lưới, `GridScales`): đổi = cả BỘ của trục đang chọn (`LevelAxis.Scale`, 0 = tỷ lệ bản vẽ — trục cũ giữ như trước), một bước UNDO. **25/12:** ký hiệu người dùng tự phóng / thu thì giữ cỡ khi vẽ lại (`LevelAxis.MarkScale` nhớ tỷ lệ lần vẽ trước), đổi tỷ lệ bản vẽ thì nhân theo; chọn tỷ lệ ở panel = đúng cỡ tỷ lệ đó |
| Cao độ đã lưu ★ | `TPA_LEVEL_SAVE` (★ trên panel trục cos) lưu cả bộ vào `%AppData%\TPArch\Levels\level-templates.json` (Core `PersonalLevelLibrary`) — dùng mọi bản vẽ. Tab: thẻ hình + tên + tóm tắt; bấm thẻ = `TPA_LEVEL_PLACE` (bấm ±0.000 → đầu phải, bộ Riêng); thùng rác = xóa khỏi thư viện |
| Để sau | Cos đơn chưa có hình tạm ký hiệu cos (chỉ đường kéo AutoCAD); quét cao độ không đọc chữ cos của đối tác (tính từ nét ±0.000); bộ Riêng chưa có nút đưa ngược vào Bảng cao độ |


**Ký hiệu trục cos hai đầu + gióng (06/12, câu V4-4b — nhánh `claude/truc-cos-ky-hieu`):**

| Phần | Đã làm |
| --- | --- |
| Ký hiệu dùng chung | Ký hiệu ở đầu trục cos = block của `LevelMarkTemplates.Build` (CÙNG block với cos mặt cắt triển khai — AGENTS mục 31), chèn `SymbolBlocks.Ensure` (Cad), Scale = tỷ lệ bản vẽ, xoay theo UCS lúc vẽ; mũi ở đầu nét, vạch cos chạy RA NGOÀI (đầu trái lật trái). Thuộc tính COS + TEN (tên dưới vạch, ẩn = TEN rỗng). Layer ký hiệu / chữ như ký hiệu triển khai (`DeployLayers.Symbol / Text` → bảng ⚙ Tiêu chuẩn) |
| Bật / tắt hai đầu | Core `LevelAxisMarks`: luật theo phía (`LevelAxisLook.Sides`, hướng ra ngoài của đầu trục, sai lệch ≤ ~3°) — bỏ tick "Trái" / "Phải" = mọi trục cos cùng phía, cả trục vẽ sau. Chưa có luật → chỉ **đầu trái** (theo UCS lúc vẽ). ▸ Nâng cao: Ký hiệu **Cùng phía \| Riêng** (Riêng giữ đúng hai đầu đang hiện, từ đó chỉ trục này) |
| Mẫu ký hiệu | Ô Mẫu (Tam giác / Tròn chia 4) = chung mọi trục cos của bản vẽ (`LevelAxisLook.Template`, NOD `TPA_LEVEL_AXIS_LOOK`) |
| Kéo / gióng | Grip đầu nét / STRETCH / MOVE (lệnh AutoCAD) → EditSync gửi `TPA_LEVEL_AXIS_SYNC_AUTO` (Ctrl+Z một lần lùi cả thao tác): kéo MỘT đầu đang khóa → các đầu cùng phía thẳng hàng (cùng đường vuông góc) của trục cos khác trượt theo dọc nét, giữ cos (Core `LevelAxisAlignment.Follow`; trục bị kéo quá đầu kia thì bỏ); ký hiệu đi theo đầu nét nếu còn ở chỗ đầu cũ (người dùng đã dời ký hiệu đi chỗ khác → giữ). Chọn nét → nét đứt gióng như trục mặt bằng. ▸ Nâng cao: **Khóa gióng** hai đầu — bỏ = kéo riêng; tick lại = về hàng gần nhất của các đầu cùng phía đang khóa (`LevelAxisAlignment.Realign`) |
| Sửa bằng lệnh AutoCAD | Nét mang dấu XData `TPA_TRUC_COS` (kèm handle ký hiệu) → `EditSync.TrackCurves`. COPY → trục riêng mới, ký hiệu chép cùng được nhận; ERASE nét → xóa ký hiệu đi kèm. **MIRROR, ROTATE, SCALE (đổi 25/12, AGENTS mục 37):** chọn cả nét lẫn ký hiệu → ký hiệu giữ đúng chỗ, đúng đầu, đúng cỡ vừa thấy; luật phía cho kết quả khác thì trục thành Riêng (`LevelAxisMarks.Keep`). Chỉ chọn nét → ký hiệu ở đầu không dời đứng yên, đầu dời thì đi theo và xoay theo nét; nét quay ngược thì ký hiệu vẫn ở phía cũ. Không trả nét về như cũ (mục 29) |
| Xoay, lật, phóng cả bộ | 25/12 (AGENTS mục 37): số cos giữ nguyên như đang thấy. Bộ nhớ hướng "lên" và 1 mm cos đang vẽ dài mấy mm (`LevelAxis.Turn`, `HeightScale`; Core `LevelFrames`) nên vẫn là một bộ: đổi tỷ lệ cả bộ, tự đánh tên, gõ cos, COPY thêm tầng, Cos đơn đều tính theo khoảng đã phóng; dim ảo ghi số cos. Phóng một nét lẻ = nét dài ra, ký hiệu to ra, không tính là phóng bộ |
| Trục bản cũ | Ký hiệu KHCOS ở đầu phải + chữ tên rời → lần sửa / ⟳ đầu: thêm luật phía giữ ký hiệu ở đầu cũ (`LevelAxisMarks.AdoptLegacy`), xóa KHCOS + chữ, vẽ ký hiệu mới. Dữ liệu thêm trường mặc định, không tăng phiên bản `tpa.levelaxis` (V4 chưa phát hành; bản cũ nhận ra qua `LevelAxis.Legacy` = chưa có hai đầu) |
| Tự do (mục 29) | Người dùng ERASE một ký hiệu → đầu đó thành tắt RIÊNG trục này (đồng bộ / ⟳ không vẽ lại); bấm bật trên panel mới vẽ lại. Thay ký hiệu bằng block khác (block động / công ty) → tool chỉ đổi chữ, không thay block. Xóa nét chỉ dọn ký hiệu có vân tay trục cos của CHÍNH nét đó (bản chép / dán từ bản vẽ khác không xóa nhầm). **25/12 (AGENTS mục 37):** OOPS đưa lại đủ nét + ký hiệu; TRIM, EXTEND, BREAK, LENGTHEN chỉ đổi đúng nét đó, không kéo các đầu thẳng hàng theo; BREAK giữa nét → khúc kia thành nét thường, ký hiệu ở yên; EXPLODE, JOIN → ký hiệu ở lại thành block thường |
| Để sau | Cos sửa tay bằng EATTEDIT trên ký hiệu bị ghi đè khi trục được vẽ lại (Bảng cao độ là nguồn); đầu trục kéo bằng grip AutoCAD (không có grip riêng như trục mặt bằng — 14/12 đã có grip riêng ở mép ngoài ký hiệu, xem dưới) |

**Trục cos như lưới trục — nét, điểm kéo, dim ảo (14/12 — nhánh `claude/cos-dim-ao`; ảnh panel trục cos "Tầng 2"):**

Lời người dùng: "đồng bộ quy chuẩn nét của cote giống hệ trục, dời nét đứt cam cũng như điểm kéo của 2 đầu trục ra bằng mép ngoài của kí hiệu, thêm dim ảo nhập số giữa các cao độ".
Sửa theo ảnh (không hỏi thêm); AI chốt theo cách lưới trục đã được duyệt.

| Phần | Đã làm |
| --- | --- |
| Nét | Nét trục cos (đã cùng layer lưới trục `A_Grid`, gạch chấm) nay đặt **tỷ lệ kiểu nét như nét lưới**: Core `GridScales.LinetypeScale(tỷ lệ, LTSCALE)` dùng chung (trước nét trục cos để 1 → gạch chấm hiện như nét liền). Đặt lúc vẽ, lúc đổi ô Tỷ lệ, và MỘT lần cho trục cũ (bản luật nét `LevelAxisRules.LayerVersion = 2`, `NeedsLinetypeFix`); sau đó người dùng tự đổi tỷ lệ nét thì tool giữ (mục 29) |
| Điểm kéo | Grip riêng của nét trục cos (`LevelGripOverrule`, lọc XData `TPA_TRUC_COS`): hai đầu ở **mép ngoài ký hiệu cos** (khung bao thật của bản chèn — kể cả chữ COS / TEN, block công ty; đầu không ký hiệu / ký hiệu đã bị dời khỏi đầu nét = đầu nét) + grip giữa. Kéo grip đầu = kéo đỉnh đầu đó đúng khoảng kéo; grip giữa = dời cả nét. Sau lệnh grip, đồng bộ cũ (`LevelAxisSync`: đầu thẳng hàng chạy theo, ký hiệu theo đầu nét) giữ nguyên |
| Nét đứt gióng | Nét đứt cam khi chọn trục cos đặt ở điểm kéo (mép ngoài ký hiệu) — Core `LevelAxisEnds.Grip`, `LevelAxisAlignment.Guide`; luật thẳng hàng vẫn theo đầu nét |
| Dim ảo | Chọn một trục cos → dim ảo (nét đứt cam, bộ dim ảo dùng chung của tường) từ giữa nét tới trục cos song song gần nhất phía dưới và phía trên — Core `LevelAxisDims.For`. Tab / gõ số = khoảng mới → cos mới của trục đang chọn (`LevelAxisDims.NewCos`), áp như ô Cos: Đồng bộ → đổi tầng trong Bảng cao độ (mọi trục cùng tầng theo), Riêng → chỉ nét này; chỉ trục đang chọn dời (như Revit). Một bước UNDO |
| Để sau | Nét gióng khi các đầu thẳng hàng có ký hiệu rộng khác nhau (vd. "+10.200" dài hơn) đi qua điểm kéo của trục đang chọn, không qua từng điểm kéo; chưa có hình tạm gióng trong lúc rê grip trục cos (lưới có) |

**Trục cos: Tự đánh tên + Bảng cao độ theo bộ đang chọn (14/12 — cùng nhánh `claude/cos-dim-ao`; ảnh panel trục cos Riêng "Tầng 2"):**

Lời người dùng: "bên cạnh ô tên có nút kiểm để tên tầng tự động nhảy lại, ví dụ thêm tầng tự do bằng cách copy, tên tầng nhảy lại, bảng cao độ trong minitab chưa đồng bộ với hệ đang chọn".
Hỏi 2 câu (14/12): luật đánh tên → **"Như Bảng cao độ"**; bộ mới có bật sẵn không → **"Luôn bật sẵn"**. Bảng cao độ của bộ: theo cách bảng đầy đủ của lưới Riêng đã có (không hỏi).

| Phần | Đã làm |
| --- | --- |
| Ô "Tự đánh" | Cạnh ô Tên trên mini panel trục cos (chỉ hiện khi Riêng — Đồng bộ thì tên theo Bảng cao độ). Bật / tắt = cả BỘ (các trục Riêng cùng ±0.000, cùng cột — `LevelSets`); bật → đánh lại ngay. Lưu trong dữ liệu trục (`LevelAxis.AutoName`, trường thêm, trục cũ = tắt). Bộ mới của Vẽ cao độ (Nhập số / ★) và Quét cao độ bật sẵn; Cos đơn / Quét thêm vào bộ có sẵn theo bộ đó; Cos đơn đứng riêng = tắt (tên trống như trước) |
| Luật tên | Core `LevelAutoNames` (như Bảng cao độ): trên mặt đất (Nền nếu cos ≤ 0, không thì ±0.000) tầng thấp nhất giữ tên có số đang dùng (trống / trùng → "Tầng 1"), các tầng trên đánh tiếp đuôi số (`GridNameSequence.Next` — "Lầu 1" → Lầu 2…); bộ có "Mái" → Mái luôn là tầng đánh số trên cùng; dưới mặt đất "Hầm 1, 2…" từ trên xuống; "Nền" giữ; tên tự đặt không số ở đuôi (Tầng lửng, Tum) giữ, không chiếm số. Trục cùng cos chung một tên |
| Khi nào đánh lại | Sau COPY / ERASE / grip / MOVE (lệnh đồng bộ theo sau `TPA_LEVEL_AXIS_SYNC_AUTO`), Cos đơn / Quét / Vẽ cao độ, đổi cos (ô Cos, dim ảo), đổi tên, lưu bảng của bộ. Gõ tên có số cho trục giữa dãy khi đang Tự đánh → tên bị đánh lại + báo "bỏ ô Tự đánh để đặt tên riêng" (đổi tên trục DƯỚI CÙNG = đổi cả dãy). Chỉ ghi trục đổi tên |
| COPY thêm tầng | Bản COPY một trục dời lên / xuống trong CỘT của bộ gốc → cos = cos gốc + phần dời (Core `LevelSets.CopyShift`; trước 14/12 bản chép giữ chữ cos của bản gốc và rơi khỏi bộ); bản chép Đồng bộ dời cos → Riêng. Giữ cos khi: chép ngang, chép ra ngoài cột, chép CẢ bộ (từ 2 trục cùng một vectơ — bộ mới ở chỗ khác), không thấy nét gốc |
| Bảng cao độ của bộ | Nút Bảng cao độ trên panel trục cos **Riêng** → Bảng cao độ (cùng bảng, chế độ bộ: tiêu đề "Bảng cao độ — bộ trục cos này", bỏ cột dầm / cao tường / tầng đang vẽ) với các cao độ của BỘ đang chọn. Lưu: đổi tên / cos từng trục, dòng xóa → xóa trục + ký hiệu, dòng thêm → trục mới chép từ trục gần nhất của bộ (cùng dài, cùng ký hiệu); Bảng cao độ dự án giữ nguyên; một bước UNDO. Trục Đồng bộ → Bảng cao độ dự án như cũ |
| Dời trục | MOVE / grip giữa dời NGUYÊN một trục RIÊNG lên / xuống mà vẫn trong cột của bộ (còn trục đứng yên cùng bộ) → cos = cos + phần dời (như Revit; trước 14/12 chữ cos giữ số cũ và trục rơi khỏi bộ). Dời cả bộ, kéo một đầu, xoay / lật → giữ cos |
| Để sau | Dời trục ĐỒNG BỘ lên xuống chưa đổi cos tầng trong Bảng cao độ (giữ cos như cũ); "Tạo nhanh" trong bảng của bộ thay cả bảng = xóa + vẽ lại mọi trục của bộ (ký hiệu đã dời tay về chỗ mặc định); bộ Riêng chưa có nút đưa ngược vào Bảng cao độ dự án |

**Trục cos đồng bộ mọi nơi (07/12 — nhánh `claude/truc-cos-dong-bo`; ảnh thử: đổi Mẫu → "Lỗi khi sửa trục cos" / "Lỗi khi đồng bộ trục cos", nét ±0.000 "chưa chuẩn hóa layer"):**

Lời người dùng: "fix lỗi sau đó đồng bộ về mọi mặt trục cote này với trục cote triển khai phòng nhanh và toàn bộ tool liên quan tới trục cote". Sửa theo ảnh thử → không hỏi
từng câu; AI tự chốt theo AGENTS mục 31 (ký hiệu đồng bộ + cùng chức năng) và "tận dụng cái đã làm" — mặt cắt triển khai phòng là bản CHUẨN, các nơi khác theo nó:

| Mặt | Mặt cắt triển khai phòng (chuẩn) | Trục cos tab Trục & Cos — trước | Mặt cắt / mặt đứng công trình — trước | Từ 07/12 (cả ba nơi) |
| --- | --- | --- | --- | --- |
| Layer nét trục cos | Vai trò nét trục (`DeployStroke.Axis` → layer lưới trục ⚙, nét chấm gạch) | ±0.000 trên layer CHỮ (nét liền), tầng khác layer trục | ±0.000 trên layer chữ | MỌI nét (kể cả ±0.000) một layer trục — Core `LevelAxisRules.LineRole` |
| Ký hiệu cos | Block `LevelMarkTemplates` (COS + TEN) | Cùng block (V4-4b) | ▽ đặc cũ + chữ cos + chữ tên RỜI | Cùng block; mặt cắt công trình: block lồng trong khung, tên trong ô TEN (block ký hiệu riêng của công trình `LevelMarkerBlock` vẫn ưu tiên như cũ) |
| Layer ký hiệu / chữ | `DeployLayers.Symbol` / `Text` | như chuẩn | layer chữ | như chuẩn |
| Mẫu (Tam giác / Tròn chia 4) | Mục chung "*" của từng bộ (`RoomDeploy.LevelMarks`), Đồng bộ = mọi bộ | `LevelAxisLook.Template` (riêng trục cos) | cố định ▽ | **MỘT mẫu cho cả bản vẽ, hai chiều**: đổi ở mini panel trục cos HOẶC mini panel cos của bộ (đang Đồng bộ) → trục cos + mọi bộ triển khai + mặt cắt / mặt đứng công trình cùng đổi, trong cùng lệnh (một bước UNDO) |
| Bộ / trục MỚI | mẫu mặc định tam giác | mẫu mặc định tam giác | — | Bộ triển khai mới lấy mẫu đang dùng của bản vẽ; trục cos đầu tiên (bản vẽ chưa lưu thiết lập) lấy mẫu chung của bộ triển khai đang có |

- Không theo mẫu chung: ký hiệu cos đang **Riêng** của bộ triển khai; cos MẶT BẰNG dưới tag phòng (mục chung riêng "*mb", mặc định tròn chia 4).
- Bản vẽ cũ: nét ±0.000 còn trên layer chữ do tool đặt → lần sửa / ⟳ kế chuyển về layer trục MỘT lần (`LevelAxis.LayerVersion`, Core `LevelAxisRules.NeedsLayerFix`); nét người
  dùng đã tự đổi sang layer khác, và mọi nét sau lần chuyển, tool GIỮ đúng layer người dùng đặt (mục 29). Không tăng phiên bản `tpa.levelaxis` (trường thêm, mặc định 0).
- Bản vẽ đang lệch mẫu từ trước (trục cos tròn, bộ triển khai tam giác): tool KHÔNG tự chọn bên nào — lần đổi mẫu kế tiếp ở bất kỳ panel nào đưa cả bản vẽ về một mẫu.
- Lỗi gốc của ảnh thử: thuộc tính đã xóa còn trong `AttributeCollection` (bài học 07/12 ở `docs/api-cheatsheet/pitfalls.md`).
- Module: `Services/LevelMarkSharing` (`ToDrawings`, `ToAxes`, `LookForNewAxes`, `Seed`); Core `LevelMarkRules.SharedSectionTemplate / SetSharedSectionTemplate / SharedSectionTemplateOf`.
- Để sau: `TPA_LEVELMARK` (Ghi cos trên mặt bằng tầng, block `KHCOS`) chưa đổi sang block mẫu chung (C2 phần mặt bằng); ký hiệu cos trong khung mặt cắt công trình chưa có mini
  panel riêng (nằm trong block khung — đổi mẫu qua trục cos / bộ triển khai, tên + cos theo Bảng cao độ).

**V6 — Triển khai tự do (người dùng chốt 06/12, hỏi từng câu):**

| # | Câu hỏi | Người dùng chọn |
| --- | --- | --- |
| V6-1 | Chia chặng (A triển khai phòng / B mặt cắt – mặt đứng – trích đoạn nhanh / C nút Mặt bằng) | **Một PR** cho cả V6 |
| V6-2 | Đường cắt mặt cắt nhanh | **Bấm nhiều điểm, Space xong**: 2 điểm = cắt thẳng như cũ; thêm điểm = cắt GÃY kiểu bậc thang (đoạn sau song song / vuông góc đoạn đầu — tool tự nắn); đoạn vuông góc chỉ để đổi chỗ, không ra hình; chỗ gãy trên mặt cắt có nét chấm gạch mảnh |
| V6-3 | Khớp nhiều mặt bằng (mỗi mặt bằng = một tầng, rời nhau trên Model) | **Luôn bấm điểm gốc**: mỗi mặt bằng quét xong bấm một điểm gốc ở cùng chỗ (vd. góc nhà, giao trục 1-A), kể cả khi có lưới |
| V6-4 | Mặt bằng quét thuộc tầng / cos nào | **Hỏi tầng mỗi lần quét** (dòng lệnh: số tầng trong Bảng cao độ hoặc gõ cos) |
| V6-5 | Mặt bằng chưa chuẩn tool (nét CAD, xref đối tác) | **Dùng lại pick layer** của triển khai phòng nền đối tác (layer tường / cột / cửa nhớ theo bản vẽ; chưa có thì hỏi một lần) |
| V6-6 | Loại của nút Mặt bằng | **Dùng lại kịch bản** (6 kịch bản mặc định + kịch bản người dùng; ⚙ trên mini panel mở bảng Kịch bản) |
| V6-7 | Nhớ mặt bằng đã quét | **Nhớ trong bản vẽ, dùng lại**: vùng + tầng + gốc lưu trong bản vẽ (không vẽ khung); lần sau lệnh liệt kê mặt bằng đã quét để chọn (Enter = dùng hết), Q quét thêm; ⟳ biết lấy hình ở đâu |
| V6-8 | Bảng triển khai phòng | **Bỏ hẳn bảng**: mọi ô chuyển vào mini panel; dòng lệnh chỉ còn `[C Chọn]` |

**Thiết kế V6 (AI, theo các câu trên — làm theo đúng thứ tự này):**

- **Mặt bằng đã quét** (`PlanScan`, Core `Project/PlanScans.cs`, NOD `TPA_PLAN_SCANS` — envelope `tpa.planscans`): { Id, Name (vd. "Tầng 2"), LevelId (rỗng = tự do), Cos, MinX/MinY/MaxX/MaxY
  (khung chữ nhật quét, toạ độ thật), OriginX/OriginY (điểm gốc) }. Lệnh dùng chung `AskPlans` (module Project, `Commands/ProjectCommands.PlanScan.cs`): liệt kê mặt bằng đã quét ("1. Tầng 1 ±0.000 …"), hỏi
  `Chọn mặt bằng (vd. 1,3) <tất cả> [Q Quét thêm]`; Q = 2 góc vùng → `Tầng của mặt bằng này (1–N, hoặc gõ cos vd. +3300) <kế tiếp>` → điểm gốc. Khung mặt bằng tầng cũ
  (`tpa.planview`) tự thành mặt bằng đã quét (gốc = gốc lưới) — bản vẽ cũ không phải quét lại.
- **Mặt cắt / mặt đứng nhanh** (`TPA_SECTION_VIEW` / `TPA_ELEVATION_VIEW` giữ tên): điểm đầu `[T Trục]` → điểm kế … Space (mặt đứng: 2 điểm) → phía nhìn → chọn mặt bằng → tên → điểm
  đặt. Mặt cắt nhớ `SectionView.Path` (đỉnh đường cắt gãy, rỗng = thẳng) + `PlanIds`. Cấu kiện: mỗi mặt bằng chọn → đối tượng tool có tâm trong vùng (+ cấu kiện xref đã
  chuẩn hóa) + nét CAD theo layer đã pick (tường → khối theo cặp nét song song của Core `PartnerWalls`), dời theo (gốc mặt bằng cắt − gốc mặt bằng đó); cao độ: cấu kiện có tầng giữ
  cos tầng, cấu kiện tự do cộng cos mặt bằng. Không chọn mặt bằng nào (bản vẽ cũ) → cách cũ theo lưới. Vạch cos = tầng của các mặt bằng đã chọn (rỗng → như cũ).
  Đường cắt gãy: Core `SectionPaths` (nắn song song / vuông góc, chặng của mỗi đoạn dọc phương đầu); `SectionPaths.Build` dựng từng đoạn song song rồi ghép theo chặng; ký
  hiệu cắt trên mặt bằng vẽ cả đường gãy (polyline trong block đường cắt).
- **Mặt bằng** (`TPA_SCENARIO_VIEW` giữ tên, nút "Mặt bằng"): chọn mặt bằng (như trên) → mini panel tick kịch bản (nhớ trên máy, ⚙ = bảng Kịch bản) hiện trong lúc hỏi điểm → bấm
  điểm đặt → mỗi (mặt bằng × kịch bản) một bản chép xếp lưới như cũ (cột = mặt bằng, hàng = kịch bản). `ScenarioView.PlanScanId` (mới) thay `planHandle` khi nguồn là mặt bằng
  đã quét: vùng chép = khung quét, gốc = điểm gốc. Không đặt sẵn vào khung (khung tên thêm ở mini panel khung / bộ bản vẽ sau — V9).
- **Triển khai phòng không bảng** (`TPA_ROOM_DEPLOY`): bấm trong phòng (tự nhận: phòng tool / tường tool / xref / nét đối tác theo layer đã pick — bỏ từ khóa N) hoặc `C` chọn
  tag / polyline / khung → ra bộ ngay theo mẫu đang chọn (tường bao cho polyline trống: kiểu tường lần trước). Sửa bộ = **mini panel ký hiệu hướng nhìn** (tay cầm của bộ):
  lớp ngoài 4 ô hướng (như cũ) · Mẫu (chọn = áp, ★ lưu mẫu từ bộ này) · Mặt bằng thêm (tick kịch bản) · Thêm cửa (icon); "▸ Nâng cao": kích thước / cos / tên hình / mã cửa,
  bố trí + khoảng cách, mỗi hình một khung, đặt vào khung, cấu tạo sàn / trần (lớp, dày) + sàn KC + len + phào, Dim / Cửa / Dầm / Trần từng mặt cắt, mẫu ký hiệu, "Vẽ lại cả
  nét đã sửa tay". Bộ vừa tạo tự chọn ký hiệu hướng nhìn → panel hiện ngay. Bảng `RoomDeployDialog` + từ khóa B / N xóa; quản lý mẫu (nhân bản, mặc định, nhập, xuất, xóa) ở
  danh sách Mẫu phòng trên tab Triển khai.
- Trích đoạn nhanh (`TPA_CALLOUT`): 2 góc → điểm đặt; tỷ lệ / ký hiệu = lần trước (đổi ở mini panel khung / viền như B6c) — không hỏi tỷ lệ, ký hiệu mỗi lần.

**Kết quả V6 (06/12, nhánh `claude/v6-trien-khai`, nền V4 PR #79):**

| Phần | Đã làm |
| --- | --- |
| Mặt bằng đã quét (V6-3 / 4 / 7) | Core `PlanScans` (NOD `TPA_PLAN_SCANS`, `tpa.planscans` v1): quét = 2 góc → "Tầng của mặt bằng này (1–N hoặc cos)" gợi ý tầng chưa quét thấp nhất → điểm gốc. Lệnh mặt cắt / mặt đứng / Mặt bằng liệt kê mặt bằng đã quét: gõ "1,3", `*` = tất cả, Enter = như lần trước (nhớ trên máy), Q = quét thêm; chưa có mặt bằng nào → quét luôn (Enter = bỏ, cách cũ theo lưới). Khung mặt bằng tầng cũ tự là mặt bằng đã quét (gốc = gốc lưới). Dữ liệu không đọc được → báo, KHÔNG ghi đè |
| Mặt cắt nhanh (V6-2) | Bấm nhiều điểm, Space = xong (mặt đứng 2 điểm); `SectionPaths.Orthogonalize` nắn đoạn sau song song / vuông góc đoạn đầu; hình tạm cam giữ tới khi bấm phía nhìn. `SectionView.Path` / `PlanIds`; ký hiệu cắt vẽ cả đường gãy (polyline trong block tool, đoạn đậm hai bên mỗi chỗ gãy); MOVE / ROTATE / SCALE / MIRROR ký hiệu → đường cắt đi theo (đỉnh cục bộ qua `BlockTransform`). Đường gãy luôn dùng ký hiệu tool (block động công ty không vẽ được chỗ gãy) |
| Cấu kiện theo mặt bằng (V6-3 / 5) | Mỗi mặt bằng chọn: cấu kiện tool / xref có tâm trong khung, dời theo (gốc mặt bằng chứa đường cắt − gốc mặt bằng đó); cấu kiện tự do (không tầng) đứng ở cos mặt bằng; nét CAD theo layer đã pick của nền đối tác → khối tường (`RawPlanSolids`: vùng kín giữa nét, dày 40–600, cửa theo mẫu block đã hỏi: trên đầu cửa / dưới bậu) + cột. Vạch cos = tầng của các mặt bằng chọn. Đọc một lần mỗi lượt vẽ |
| Mặt bằng (V6-6) | Nút **Mặt bằng** (tab Triển khai, ribbon) = `TPA_SCENARIO_VIEW`: chọn mặt bằng → mini panel tick kịch bản (nhớ trên máy; ⚙ hoặc gõ K = bảng Kịch bản rồi hỏi lại) hiện trong lúc hỏi góc trái dưới → mỗi (kịch bản × mặt bằng) một bản chép, cột = mặt bằng (thấp → cao), hàng = kịch bản. `ScenarioView.PlanScanId`: vùng chép = khung quét, gốc = điểm gốc, tên theo mặt bằng ("Cos +3.300" nếu cos tự do). Không đặt sẵn khung (V9). Mở từ khối kịch bản trên tab (chọn tầng + khung) vẫn như cũ |
| Triển khai phòng không bảng (V6-8) | Xóa `RoomDeployDialog` + `RoomDeployPreview` + từ khóa B; dòng lệnh chỉ hiện `[C Chọn]` (N chỉ lại layer đối tác, T thêm ô cửa vẫn gõ được — ẩn). Phòng trống → tường bao theo kiểu lần trước, không hỏi. Bộ vừa tạo tự chọn ký hiệu hướng nhìn → mini panel hiện ngay. C chọn khung có sẵn → panel Thiết lập bộ |
| Panel Thiết lập bộ | Mini panel ký hiệu hướng nhìn: 4 ô hướng + mẫu ký hiệu như cũ + nút **Thiết lập bộ** + icon **Thêm ô cửa**. Thiết lập bộ (`TPA_ROOM_DEPLOY_SETTINGS`) = panel đọc mô hình như bảng cũ (cùng ViewModel): Mẫu (chọn = áp, icon Lưu = lưu mẫu, tên phòng mới) · Phòng · Cấu tạo sàn / trần · Mặt cắt (Dim / Cửa / Dầm / Trần từng hình) · Mặt bằng thêm · Kích thước, cos, bố trí · Khổ giấy · Cửa trong phòng · Vẽ lại cả nét đã sửa tay. Đổi ô / Enter = áp ngay (`TPA_ROOM_DEPLOY_APPLY`, một bước UNDO). AI chọn: Mẫu + Mặt bằng thêm nằm trong Thiết lập bộ (không ở lớp ngoài) vì áp mẫu cần đọc mô hình trong lệnh |
| Mẫu phòng trên tab | Nhân bản (icon trên dòng), Nhập / Xuất (icon cạnh danh sách), xóa, chọn = mẫu dùng — chuyển từ bảng cũ |
| Trích đoạn nhanh | 2 góc → điểm đặt; tỷ lệ = trích đoạn gần nhất trong bản vẽ (chưa có: mặt bằng ÷ 4), ký hiệu tự đánh số; đổi ở mini panel khung tên |
| Để chặng sau | Gõ Q / số mặt bằng là chữ (không bấm chuột được như từ khóa); mặt bằng quét xoay góc (chỉ khung thẳng theo WCS); nét CAD đối tác chỉ có tường + cột (dầm / sàn chưa); đường cắt gãy qua nhiều mặt bằng khác gốc lấy gốc của mặt bằng chứa điểm đầu; panel Thiết lập bộ chưa có xem trước hình (xem thẳng trên bản vẽ) |

### V5 — Dự án: thông tin tùy chọn + Template dự án (07/12)

Người dùng chốt thêm 4 câu (07/12, hỏi từng câu):

| # | Câu hỏi | Người dùng chọn |
| --- | --- | --- |
| V5-1 | Template lưu ở đâu, nạp thế nào | **Danh sách trên tab Dự án**: template nằm TRÊN MÁY (`%AppData%\TPArch\Templates\<tên>.tpaproj`), bản vẽ nào cũng thấy; bấm tên → bảng tick nhóm → Nạp (2 click, như Lưới đã lưu). Icon Nhập / Xuất file để mang sang máy khác |
| V5-2 | Bảng cao độ có theo template không | **Có, nhóm riêng thứ 8, BỎ TICK sẵn**. Lưới không theo template (đã có Lưới đã lưu) |
| V5-3 | Kiểu (tường, cửa, cấu kiện) của B khi nạp | **Giữ hết kiểu của B**: kiểu TRÙNG MÃ lấy số của template; mọi kiểu khác của B giữ nguyên; kiểu mới của template thêm vào cuối |
| V5-4 | Thư viện trên máy (ký hiệu tự vẽ, block cửa, đồ nội thất, mẫu phòng) | **Đi theo nhóm, chỉ THÊM**: file / mục máy chưa có thì thêm, file / mục trùng tên trên máy giữ nguyên — không ghi đè, không hỏi thêm |

AI tự chốt (theo định lý + "tận dụng cái đã làm"; người dùng đổi ý → sửa Core `ProjectTemplates`):

- **Cùng định dạng file `.tpaproj`** của Hồ sơ dự án cũ (`ProjectPackage`) — file hồ sơ xuất trước bản này vẫn nhập được (chỉ phần thuộc 8 nhóm được nạp). Lệnh giữ tên
  `TPA_PROJECT_EXPORT / _IMPORT / _RESET`, thêm `TPA_TEMPLATE_SAVE`.
- **Danh sách bản ghi ĐÓNG** (`ProjectTemplates.RecordKeys`): template chỉ mang ⚙ Tiêu chuẩn, 5 bộ kiểu, lanh tô, kịch bản, bảng cao độ. Bản ghi riêng từng file (mặt bằng
  đã quét, trục cos, chuẩn hóa xref, bộ dữ liệu chung, nền đối tác, block nhóm…), thông tin dự án, lưới, hình đã vẽ KHÔNG BAO GIỜ vào template.
- **8 nhóm → thứ nằm trong nhóm**:

  | Nhóm (chữ trên bảng) | Trong ⚙ Tiêu chuẩn / bản vẽ | Thư viện trên máy (chỉ thêm) |
  | --- | --- | --- |
  | Layer, nét | bảng layer | — |
  | Vật liệu, hatch | bảng vật liệu (+ vật liệu đã thấy) | — |
  | Chữ, dim, tỷ lệ | tỷ lệ bản vẽ, cao chữ, kiểu dim, sai số lưới | — |
  | Ký hiệu, tag, đặt tên | ký hiệu tag, quy tắc đặt tên | `Symbols\` (ký hiệu cos, tag, ký hiệu triển khai tự vẽ) |
  | Kiểu tường, cửa, cấu kiện | loại cửa + kiểu tường / cửa / cột / dầm / sàn + lanh tô | `DoorLibrary\`, `Furniture\` |
  | Mẫu triển khai | kịch bản mặt bằng (trùng TÊN lấy template) + cấu tạo sàn / trần mặc định | `RoomDeploy\` (mẫu phòng, mẫu ghi chú) |
  | Khung tên | đơn vị thiết kế, người vẽ, logo… | — |
  | Bảng cao độ (bỏ tick sẵn) | tầng + cao tường mặc định, cao dầm mặc định | — |

- Mọi danh sách theo CÙNG luật V5-3: mục trùng mã (layer, vật liệu, kiểu…) lấy template, mục khác của bản vẽ giữ, mục mới thêm cuối. Nạp nhóm Kiểu mà KHÔNG tick Vật liệu →
  vật liệu kiểu cần mà bản vẽ chưa có vẫn được thêm (không ghi đè vật liệu đang có) — kiểu không bị thiếu vật liệu.
- **Bảng cao độ**: tầng trùng TÊN giữ mã + tỷ lệ riêng của bản vẽ (đối tượng đang gắn tầng đó không rời tầng); tầng bản vẽ có mà template không có → bỏ (đối tượng thành tự do,
  như xóa tầng ở Bảng cao độ) — vì vậy nhóm này bỏ tick sẵn.
- **Lưu template tự đủ**: bản vẽ đang dùng mặc định (chưa lưu ⚙ Tiêu chuẩn / kiểu) → template vẫn ghi đủ thứ đang thấy, nạp ở máy khác ra đúng như lúc lưu.
- **Gốc** = cùng bảng tick nhóm với "template dựng sẵn" là thiết lập gốc của tool (`ProjectTemplates.Defaults`) — trước đây Gốc xóa cả ⚙ Tiêu chuẩn + kịch bản, nay chọn được nhóm.
- **Tự sao lưu trước mỗi lần ghi** → `%AppData%\TPArch\Backups`; tab có dòng **"Trước lần nạp · ngày giờ"**: bấm = khôi phục ĐÚNG thiết lập lúc đó (không gộp — kiểu / tầng
  template vừa thêm biến mất). Bản sao lưu của BẢN VẼ KHÁC (so tên file) thì nạp như template thường, không xóa gì.
- **Tick nhớ trên máy** (mục 22) theo nhóm BỎ tick (`project.template.off`; lần đầu: tick hết trừ Bảng cao độ); khôi phục bản sao lưu luôn tick hết, không nhớ.
- Nạp KHÔNG vẽ lại gì (câu 5, mục 33): chỉ ghi các bản ghi thật sự đổi trong MỘT giao dịch (một bước UNDO); nhóm tick mà bản vẽ đã đúng → "không có gì đổi". Thông tin dự án
  đang gõ dở trên tab giữ nguyên.
- Lưu trùng tên = thay (bản cũ vào Thùng rác Windows); xóa template = vào Thùng rác; nhập file trùng tên template đang có → "Tên (2)", không ghi đè.
- Thẻ Thông tin dự án ghi chữ mờ "Tùy chọn" (không điền vẫn vẽ được — mục 34).

**Kết quả V5 (07/12, nhánh `claude/v5-template-du-an`, nền PR #84):**

| Phần | Đã làm |
| --- | --- |
| Luật (Core) | `Project/ProjectTemplates.cs`: `TemplateGroups`, `Create` (template / bản sao lưu từ bản vẽ), `Defaults` (Gốc), `Describe` (nhóm + tóm tắt cho bảng), `Apply` (→ các bản ghi phải ghi), `MergeLevels`, `MergeLibraryFile` (chỉ thêm), `UniqueName`, `Ticked`. Test `ProjectTemplatesTests` |
| Tab Dự án | Thẻ **Template dự án**: nút chính **Lưu**, **Nhập**, **Gốc**; danh sách TEMPLATE ĐÃ LƯU (bấm thẻ = nạp; icon Xuất, icon Xóa); dòng "Trước lần nạp". `TemplateLibraryViewModel`, `Services/ProjectTemplateLibrary` (chỉ đọc tên + ngày file) |
| Bảng tick nhóm | `Views/TemplateGroupsDialog` (bảng giữa màn hình, chân bảng chuẩn): mỗi nhóm một ô tick + tóm tắt ("12 layer", "9 kiểu · 3 block thư viện", "3 tầng · ±0.000 → +6.600"…); chưa tick nhóm nào → "Tick ít nhất một nhóm" |
| Lệnh | `TPA_TEMPLATE_SAVE` (hỏi tên, Enter = tên dự án / tên file), `TPA_PROJECT_IMPORT` (dòng vừa bấm; gõ lệnh / Nhập → chọn file, thêm vào danh sách rồi nạp), `TPA_PROJECT_EXPORT` (dòng vừa bấm → file; gõ lệnh → template của bản vẽ đang mở), `TPA_PROJECT_RESET` |
| Để sau | Phím tắt / thói quen cá nhân (`shortcuts.json`, `commands.json`, `state.json`) không còn đi theo file — muốn chuyển máy thì chép thư mục `%AppData%\TPArch`; mẫu ký hiệu cos / ký hiệu cắt gắn với dự án (`ProjectModel.LevelMarkerBlock`, `SectionCutBlock`) chưa theo template; chưa có xem trước nội dung từng nhóm; bản sao lưu cũ không tự dọn |

## 5. Ràng buộc phải gỡ (V1) — đã tìm 06/12

| Chỗ (module) | Đang chặn | Sau V1 |
| --- | --- | --- |
| Components `BeamCommands.cs:368`, `ColumnCommands.cs:134 / 290` | "chưa có lưới trục có cả trục dọc và trục ngang" (theo lưới) | Không lưới → báo nhẹ, chuyển sang đặt tự do |
| Interior `RoomCommands.cs:39`, `RoomBuilderService.cs:135` | "chưa có tường — vẽ tường khép kín trước" | Nhận nét CAD / polyline / xref làm biên (dùng `RegionFinder`, FaceLines nét) |
| Project `ProjectCommands.GridAxis.cs:46` | "chưa có lưới trục — tạo lưới trước" | Thêm trục tự do → tạo lưới mới |
| Project `ProjectCommands.Views.cs:38 / 145 / 343` | "chưa có tầng" (mặt cắt, mặt đứng, trích đoạn) | Vẽ theo cos gõ tay / mặc định |
| Project `ProjectCommands.Scenarios.cs:92 / 103`, `ScenarioRenderer.cs:84` | "chưa có mặt bằng tầng" | Quét vùng (câu 7) |
| Project `ProjectCommands.XrefNormalize.cs:323` | "file tổng chưa có tầng" | Chuẩn hóa không cần tầng; tầng gán khi cần |
| Project `ProjectCommands.CeilingDraw.cs:267` | "Chưa có mặt bằng phòng — Triển khai phòng trước" | Vẽ trần trên mặt bằng bất kỳ |
| Project `ProjectCommands.Annotations.cs:183` | "chưa có lưới trục / mặt bằng" (dim tự động) | Dim theo hình quét được, không trục thì bỏ hàng trục |
| Walls `CadEdits.cs:485`, `Corner.cs:107`, `Openings.cs:51`, `Split.cs:37`, `FromPartnerDoors.cs:108` | "chưa có tường TP-Arch" | Lệnh sửa tường chạy được trên nét CAD (như lệnh AutoCAD gốc) hoặc báo nhẹ, không chặn việc khác |
| Sheets `SheetsCommands.cs:226` | "chưa có khung bản vẽ nào" | Tạo khung ngay trong lệnh |
| Grid `GridAxisSync` (`GridAxisSyncResult.Refused` → vẽ thẳng lại) | Sửa trục bị từ chối → tool tự kéo về | Giữ đúng hình người sửa (mục 29 "Tự do tuyệt đối") |
| Đối tượng mới luôn gắn tầng đang vẽ (`CurrentLevel`) | Cao / cos theo tầng bắt buộc | Tầng trống = tự do (câu 4); renderer chấp nhận `LevelId` rỗng |

**Kết quả V1 (06/12, nhánh `claude/v1-go-rang-buoc`):**

| Chỗ | Đã làm |
| --- | --- |
| Lưới (`GridAxisEditSync.MarkHandShapes`) | Sửa trục lưới không nhận (xoay riêng, lật, dời trục cung…) → nét GIỮ đúng hình người sửa (cờ Hand), lưới không đổi; câu báo "giữ hình bạn sửa, lưới không đổi" |
| Mặt cắt / mặt đứng (`CreateVerticalView`) | Bỏ chặn "chưa có tầng"; vạch cos theo ⚙ (`ProjectRules.EffectiveLevels` — chỉ vẽ, không ghi tầng) |
| Ghi cos (`LevelMarkCommand`) | Chưa có tầng → cos tự do: `LevelMark.LevelId` rỗng, `Offset` = cos tuyệt đối, phím C gõ số; sửa chữ cos của ký hiệu tầng đã xóa / tự do → giữ số người sửa |
| Cột / dầm theo lưới | Không lưới → đặt cột / vẽ dầm tự do |
| Vẽ trục | Không lưới → mở bảng vẽ lưới |
| Đặt phòng | Không có / chưa khép tường tool → biên theo nét CAD quanh điểm bấm (`Editor.TraceBoundary`, biên cố định), khép ô cửa vẽ bằng nét, bỏ qua trục / đồ / chỉ (24/12, spec rooms.md) |
| Chuẩn hóa xref | File tổng chưa có tầng → không hỏi tầng, xref "chưa gán tầng" |
| Để chặng sau (không vá tạm): kịch bản bản vẽ + khung mặt bằng tầng (`Scenarios`, `PlanView`) → V6 Mặt bằng quét / V2 bỏ khung tầng; vẽ trần cần bộ triển khai, dim tự động cần lưới / khung tầng → V6 / V8; danh mục bản vẽ rỗng → V9; lệnh sửa tường khi bản vẽ chưa có tường tool chỉ báo "chưa có tường" (không có gì để sửa — không phải ràng buộc) | |

Danh sách này là điểm bắt đầu — V1 grep lại toàn bộ thông báo "chưa có / trước" + chỗ tự hoàn tác trước khi sửa (AGENTS "sửa lỗi = tìm gốc", "một lỗi sửa lần hai → liệt kê hết").

## 6. Chức năng sẽ làm (mô tả của người dùng — giữ để làm đúng ý)

- **Vẽ lưới nhanh** (V4): bảng giữa màn hình gọn (dùng lại `GridDialog`) chỉ để nhập số → vẽ ra lưới thật; bóng trục, đoạn thò… chuyển ra mini panel khi chọn lưới / trục;
  bỏ "gắn tại đâu, phương". Vẽ xong là của người dùng — tool không can thiệp. Chọn trục → dim ảo gõ số như vẽ tường (câu 6).
- **Quét lưới** (V4): quét lưới CAD có sẵn → thành chuẩn tool (dùng lại "Trục từ nét CAD" / chuẩn hóa trục xref) → thao tác được bằng mini panel.
  - **Nhập vào lưới cạnh** (người dùng chốt 06/12): vùng quét có CẢ trục / bóng của một lưới tool đang có + nét CAD mới → nét mới nhập chung vào lưới đó, không qua bảng:
    nét song song một dãy → trục tiếp của dãy (sau trục cuối: tên đánh tiếp E → F; trước trục đầu: tên tiếp + dời điểm gắn; giữa hai trục: trục phụ "Ba"), trục cắt
    tự kéo dài ôm tới; nét trùng trục đã có bỏ qua; nét cung → nhóm mới trong lưới đó. Nét XIÊN (ảnh 06/12) → nhóm mới (một nét cũng thành nhóm) cùng khối với
    các nhóm lệch ≥ 45°: trục xiên kéo dài cắt qua chúng, chúng kéo dài ôm tới trục xiên; đoạn thò = đoạn thò chung / sin góc cắt → bóng thẳng hàng bóng trục vuông góc; tên
    theo dãy gần cùng phương nhất (A–E → F, G, H theo chiều tăng tên). Lưới Riêng → chỉ lưới đó; Đồng bộ → lưới chung + mọi lưới Đồng bộ.
    Quét CHỈ nét mới → lưới riêng mới như trước (bảng gợi ý nhóm). Core `GridCurves.Absorb`.
- **Lưới đã lưu** (V4): quét / vẽ lưới → tool ghi lại; tab hiện thẻ xem trước nhỏ; 2 click (thẻ → điểm trên bản vẽ) vẽ lại ở bản vẽ này hoặc bản vẽ khác.
- **Bảng cao độ** (V4): như lưới — vẽ nhanh trục cos trên mặt cắt / mặt đứng, hoặc làm nguồn cho nút gạt Đồng bộ của mặt bằng / mặt cắt.
- **Mặt cắt nhanh** (V6): bấm nút → bấm các điểm đường cắt (thẳng / gãy) → chọn hướng nhìn → Space → mini panel: quét 1 hay nhiều mặt bằng (mỗi mặt bằng = một tầng),
  trục + cos gõ tay hoặc **Nạp từ Trục & Cos** → bấm đặt → ra mặt cắt; ký hiệu cắt hiện trên mặt bằng; chỉnh sâu (ký hiệu, cos…) trên mini panel ký hiệu cắt. Dùng lại
  `SectionCutter`, luật mặt cắt phòng (mục 30), ký hiệu cắt I7b / I8d. Mặt đứng, trích đoạn (mặt bằng / mặt đứng / mặt cắt) theo cùng nhịp.
- **Mặt bằng** (V6): câu 7. Không cần tầng, không cần khung; bản chép ghim chỗ người dùng dời (mục 29).
- **Triển khai phòng** (V6): câu 8. Thuật toán giữ nguyên (`RoomDeployLayout`, `RoomDeployRules`, `SectionCutter`…); chỉ đổi đường vào + chuyển bảng vào mini panel.
- **Template dự án** (V5): câu 5. Nhóm: layer + nét, vật liệu + hatch, chữ + dim, ký hiệu + tag, kiểu tường / cửa / cấu kiện, mẫu triển khai, khung tên. Không gồm thông tin
  dự án, hình đã vẽ. Không nạp → không ảnh hưởng gì.
- **Khung tên** (V9): khung tool tạo → mini panel có nút **Lấy thông tin dự án** (Riêng / Đồng bộ); mỗi khung sửa độc lập; thông tin dự án trống không ảnh hưởng.
- **Chuẩn hóa** (V7): kế thừa chuẩn hóa xref (mở → pick nét / hatch / block mẫu → ghi dữ liệu) cho xref, block (mở bằng BEDIT / REFEDIT) và nét CAD ngay trong bản vẽ. Không
  bắt buộc; đối tượng chưa chuẩn vẫn dùng được mọi công cụ.
- **Tag / ký hiệu** (V8): mỗi nút một chức năng; mẫu ký hiệu chọn như kiểu cửa của triển khai phòng (mini panel → Thư viện → pick mẫu là đối tượng trong CAD, lưu vào tool).
- **Thống kê, Xuất bản, Đối tác** (V9): quy hoạch lại theo cùng định lý, chức năng làm sau.

## 7. Giữ chức năng cũ không hỏng

- Mỗi chặng một PR; người dùng thử (mục F) xong mới qua chặng sau. Chặng dời giao diện KHÔNG đổi logic lệnh.
- **Bảng lệnh → chỗ bấm** (V2): Core `CommandPlacements` (lệnh → tab / nhóm / mini panel) + test: lệnh có nút ribbon / phím tắt mà không có chỗ bấm → đỏ; một lệnh hai chỗ
  bấm cùng loại → đỏ (chặn nút trùng, nằm lung tung).
- Không xóa dữ liệu cũ: bản vẽ cũ (tầng, khung tầng, kịch bản…) vẫn đọc được; thứ không còn nút vẫn ⟳ được.
- Tốc độ (mục 33) đo ở mỗi chặng có đụng vẽ.

## 8. Lộ trình

| Chặng | Nội dung | Nghiệm thu |
| --- | --- | --- |
| V0 | Spec này, ADR-0025, AGENTS mục 34, plan, glossary | Người dùng duyệt PR |
| V1 | Gỡ ràng buộc mục 5: vẽ được trên bản vẽ trống; không tự hoàn tác lưới; tầng tùy chọn | Bản vẽ NEW trống: mọi nút vẽ / triển khai chạy, không câu "phải … trước" |
| V2 | Thanh icon 7 ô, gom tab Vẽ / Triển khai / Thống kê, hàng Sửa chung, bỏ Quy trình + ô tầng; bảng lệnh → chỗ bấm + test; từ khóa `[Lưới/Nét]` (sau khi thử chữ có dấu) | Mọi lệnh cũ có đúng một chỗ bấm; không lăn chuột |
| V3 | Mini panel hai lớp cho mọi đối tượng; chuyển kiểu / tick / nút sửa từ tab vào panel; nhớ lần trước | Không nút trùng tab ↔ panel |
| V4 | Trục & Cos mới (vẽ lưới gọn, quét lưới, lưới đã lưu 2 click, dim ảo trục, mini panel lưới, bảng cao độ + trục cos MC / MĐ) | Lưới vẽ xong sửa tự do bằng AutoCAD, tool không kéo về |
| V6 | Triển khai tự do: Mặt bằng (câu 7), Mặt cắt / Mặt đứng / Trích đoạn nhanh, Triển khai phòng (câu 8, kể cả mặt bằng chưa chuẩn) | Triển khai phòng cũ cho kết quả y như trước |
| V5 | Dự án: thông tin tùy chọn + Template dự án (câu 5) | Nạp template vào bản vẽ khác đúng nhóm tick |
| V7 | Chuẩn hóa mở rộng: xref / block / nét CAD — spec `docs/specs/project/normalize.md` (V7a + V7b + V7c đã code 07/12) | Chuẩn hóa xref cũ vẫn ra cùng kết quả (thêm lượt quét chọn) |
| V8 | Chú thích: Cos / Dim / Tag / Ký hiệu, thư viện pick mẫu CAD | **V8a xong 08/12** (Dim quét chọn — spec `docs/specs/project/annotate-free.md`, F 1507–1535; chờ người dùng thử); còn V8b (Tag quét chọn + bấm từng cái + gõ mã tay), V8c (mẫu ký hiệu bấm từ CAD + Ghi cos block mẫu chung) |
| V9 | Thống kê, Xuất bản (khung tên lấy thông tin dự án), Đối tác | |

## 9. Câu hỏi còn mở (hỏi khi tới chặng)

- ~~V2: tên ngắn cho từng nhóm / icon mới; tab Triển khai có thu gọn nhóm Chú thích không~~ — AI tự chọn, xem "Kết quả V2" (người dùng đổi ý → sửa bảng `CommandPlacements`).
- ~~V4: bảng vẽ lưới giữ những ô nào; nhiều lưới đã lưu thì sắp xếp ra sao~~ — đã chốt V4-2, V4-3 (mục 4).
- ~~V6: mặt cắt nhanh — đường cắt gãy nhiều đoạn; quét nhiều mặt bằng thì thứ tự tầng theo thứ tự quét hay theo cos~~ — đã chốt V6-2, V6-4 (mục 4).
- ~~V7: block chuẩn hóa — sửa trong BEDIT hay REFEDIT tại chỗ~~ — đã chốt V7-1: tool tự mở tại chỗ (spec `project/normalize.md`).
