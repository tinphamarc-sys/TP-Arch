# Giao diện theo quy trình (ADR-0007) — thanh icon, bố trí chức năng, nguyên tắc thao tác

Trạng thái: **Đã duyệt** (19/10): bố trí tab như bảng mục 2; thanh tên mở rộng ĐÈ lên nội dung (tự thu khi chọn tab); có nút sáng / tối.
Màu (chốt 19/10, hình mẫu canvas "TP-Arch — Giao diện mới"): xám trung tính + nhấn cam đỏ — tối: nền #232323, thanh icon #1C1C1C,
thẻ #2E2E2E, viền #474747, chữ #EDEDED / #A8A8A8, nhấn **#F2603D**; sáng: nền #F5F5F4, thanh #EBEBEA, thẻ #FFFFFF, viền #D6D6D4,
chữ #1A1A1A / #5E5E5E, nhấn **#BF4426**. Logo: dầm + cột (chữ T) nét mảnh, khối vuông nhỏ màu nhấn, đường nền ±0.000 mờ.
**R1 đã viết code (chờ build)**: `TPArch.UI/Shell` (TpaShell, ShellViewModel, ShellIcons, ShellPreferences), `Themes/TpaPalette`,
PaletteHost dùng khung; module đăng ký tab theo `PaletteTabIds`; ô chưa có module → trang "sắp có".

> **24/12:** thanh tab và nút hiện hành ở **`docs/specs/ui/picture-tabs.md`** (ADR-0035); vẽ trên mặt cắt / mặt đứng ở **`draw-any-view.md`**. Bố trí mục 2 dưới đây (19/10) và thanh icon 7 ô của `free-drawing.md` (06/12) chỉ còn là lịch sử.

## 1. Khung chung (palette TP-Arch)

```
 Thu gọn ≈44 px            Mở rộng ≈156 px (đè lên nội dung, chọn tab xong tự thu)
┌────┬────────────────┐   ┌───────────────┬────────────────┐
│ ◆ ⇥│ Trục & Cos  ⟳ ☾│   │ ◆ TP-Arch   ⇤ │                │
│────│ Tầng, lưới,…   │   │ THIẾT LẬP     │                │
│ ⌂  │                │   │ ⌂ Dự án       │                │
│▌#  │  nội dung tab  │   │▌# Trục & Cos  │                │
│────│                │   │ DỰNG HÌNH     │                │
│ ▦  │                │   │ ▦ Tường       │                │
│ ⌧  │                │   │ ⌧ Cửa         │                │
│ ⊓  │                │   │ ⊓ Cấu kiện    │                │
│ ⛶  │                │   │ ⛶ Nội thất    │                │
│────│                │   │ BẢN VẼ        │                │
│ ▣  │                │   │ ▣ Khung nhìn  │                │
│ ✎  │                │   │ ✎ Chú thích   │                │
│ ☰  │                │   │ ☰ Thống kê    │                │
│────│                │   │ XUẤT BẢN      │                │
│ ⎙  │                │   │ ⎙ Xuất bản    │                │
│    │                │   │               │                │
│ ⚙  │                │   │ ⚙ Tiêu chuẩn  │                │
│ ?  │                │   │ ? Trợ giúp    │                │
└────┴────────────────┘   └───────────────┴────────────────┘
```

- Đầu khung: tên tab + mô tả 1 dòng; nút **⟳ Cập nhật tất cả** (khung nhìn + tường theo tầng) và **☾ / ☀ sáng / tối**
  (mặc định theo theme AutoCAD, bấm để đổi, nhớ theo người dùng).
- Thu gọn: chỉ icon, rê chuột hiện tên. Mở rộng: icon + tên ngắn + tên chặng. Nhớ trạng thái + tab đang mở.
- Icon tự vẽ (nét 1,5 px, lưới 20 × 20, bo nhẹ, theo màu theme). Tab chưa có (đang làm) hiện mờ + "sắp có".
- Mỗi tab tạo một lần, giữ lại khi chuyển (không mất dữ liệu đang nhập).
- Thao tác chính của tab (vd. **Lưu**) là icon bên phải tên tab: view gán `shell:TabHeader.Actions` (xmlns
  `clr-namespace:TPArch.UI.Shell;assembly=TPArch.UI`); khung tự đặt cạnh tiêu đề, DataContext = DataContext của view. Phần tử này nằm trong
  cây của khung → style / icon phải `DynamicResource`. Không đặt thanh nút Lưu ở đáy tab (chốt 27/10).
- Cạnh logo đầu khung: phần tử module gắn qua `ITpaHost.AddPaletteHeaderItem` (`ShellViewModel.HeaderItems`; có thì ẩn chữ "TP-Arch") —
  hiện tại: ô **tầng đang vẽ** (spec `docs/specs/project/working-level.md`).
- Thanh cuộn mảnh (style ngầm `ScrollBar` trong `Dark.xaml`) + ComboBox tối (`Tpa.ComboBox`) — 27/10.
- Đầu khung có nút ⌨ **Phím tắt** (`TPA_SHORTCUTS`) — gõ tắt lệnh + phím trong lúc vẽ; thứ bậc nút `Tpa.Button.Primary` / `Tpa.Button` /
  `Tpa.IconButton`; icon `Tpa.Icon.Wall / Grid / LineToWall / Split / Merge / Fillet / Trim / Delete / Settings / Keyboard / Door / Flip`.
  Chi tiết: `docs/specs/ui/shortcuts.md`.
- Nút icon: `Tpa.IconButton` (28 × 28, `Tag=True` → màu nhấn, vd. `Tag="{Binding IsDirty}"`), `Tpa.IconButton.Accent`; icon `Path`
  style `Tpa.Icon` + hình `Tpa.Icon.Save / Export / Import / Reset` (lưới 20 × 20, nét 1,5). Thêm icon mới vào `Dark.xaml` cùng lưới.
- Chữ (chốt 27/10): nhãn nút ≤ 2 chữ, tooltip 2–5 chữ, mô tả 1 dòng; viết lại cho gọn, chuyên nghiệp — không chép nguyên văn yêu cầu.
- Hộp chọn file: mở ở thư mục dùng lần trước → thư mục bản vẽ; khi mở file chọn sẵn file mới nhất (mẫu: `ProjectPackages.PickFolder /
  NewestPackage`, lệnh `TPA_PROJECT_IMPORT`).

## 2. Bố trí chức năng theo quy trình

| # | Icon | Tab | Chặng | Trong tab (thiết lập lớn) | Thao tác vẽ / sửa (chuột + phím + mini panel) | Nguồn hiện có |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | ⌂ | **Dự án** | Thiết lập | Thông tin công trình (tên, chủ đầu tư, địa điểm, đơn vị TK, người vẽ — dùng cho khung tên), tỷ lệ chính, hồ sơ tiêu chuẩn đang dùng, **danh sách bước quy trình** (✔ đã xong / ◻ chưa — bấm để nhảy tới tab), xuất / nhập khung dự án (.json) | — | tab Công trình nhóm 1 |
| 2 | # | **Trục & Cos** | Thiết lập | ⚙ Tầng & cao độ (bảng giữa màn hình), ⚙ Lưới trục, tầng đang vẽ, **Đặt mặt bằng các tầng** (vùng làm việc mỗi tầng) | Bấm khung tên mặt bằng → tầng đang vẽ | tab Công trình nhóm 2–4 (phần mặt bằng tầng) |
| 3 | ▦ | **Tường** | Dựng hình | **Kiểu tường** (tên, dày, vật liệu, trát 4 mặt, cao: theo tầng / nhập tay) — thư viện kiểu; nút Vẽ, Line→Tường, Áp lên lưới | Vẽ: mini panel chọn kiểu + Vẽ từ (trái / tim / phải) + cao; Space lật phía, Tab đổi Vẽ từ. Click tường → mini panel sửa (kiểu, lệch, cao, không trim); tự trim giao; grip | Shop Tường nhóm 1–4 |
| 4 | ⌧ | **Cửa** | Dựng hình | **Kiểu cửa / thư viện cửa** (tham số + block tự vẽ), quy tắc ký hiệu D / W / VK, lỗ mở | Đặt cửa kiểu Revit (đã có: rê theo tường, Space / ←→ ↑↓ lật, K / T / G); click cửa → sửa; thay hàng loạt | Shop Tường nhóm 5, thư viện cửa |
| 5 | ⊓ | **Cấu kiện** | Dựng hình | Kiểu cột, dầm, vách, sàn, lanh tô, giằng, móng; thư viện cấu kiện; (sau) cầu thang, mái | Đặt cột tại giao trục (bấm / quét vùng), dầm theo trục, sàn theo vùng tường; mini panel kiểu + cao độ | (P3 cũ) |
| 6 | ⛶ | **Nội thất** | Dựng hình | **Phòng** (tên, chức năng, cos sàn, sàn / trần / tường hoàn thiện), thư viện đồ nội thất, kiểu trần | Bấm trong vùng tường → tạo phòng (diện tích tự tính); đặt đồ nội thất bám tường | (mới) |
| 7 | ▣ | **Khung nhìn** | Bản vẽ | **Kịch bản bản vẽ** (chọn nhiều → Tạo): Mặt bằng kiến trúc / kích thước / bố trí nội thất / lát sàn / trần / điện…; Mặt cắt, Mặt đứng; Trích đoạn (WC, thang…); 3D. Trên MODEL: mỗi kịch bản = bản chép tự cập nhật của mô hình theo bộ layer của kịch bản (cách trích đoạn P2c-4) + chú thích tự động, đặt sẵn trong khung bản vẽ | Đường cắt, khung trích đoạn kéo trên mặt bằng | Trích đoạn, Mặt cắt (P2c-4/5), 3D (P5 cũ) |
| 8 | ✎ | **Chú thích** | Bản vẽ | Kiểu tag (tường, cửa, phòng, vật liệu), quy tắc dim tự động (tường bao, theo trục, chi tiết), ghi cos | Tag hàng loạt / bấm từng cái; dim tự động cả mặt bằng; ghi cos (đã có); xoay tag | Ghi cos (P2c-3), P4 cũ |
| 9 | ☰ | **Thống kê** | Bản vẽ | Bảng thống kê: cửa, tường (T1..Tn), phòng (diện tích), vật liệu / khối lượng (xây, trát, bê tông, ván khuôn) → bảng CAD / Excel / dự toán | Bảng CAD tự cập nhật; soi / bám Excel | Thống kê tường (P2b), Khối lượng CK (P3 / P4 cũ) |
| 10 | ⎙ | **Xuất bản** | Xuất bản | **Bảng bộ bản vẽ trên Model** (kiểu Sheet Set Manager): cây theo nhóm (Kiến trúc / Nội thất / …) → số hiệu, tên, khổ, tỷ lệ; **bấm → zoom vừa khung**; tạo khung bản vẽ (khung tên khổ A0–A4 × tỷ lệ, ô tự điền từ Dự án); đánh số KT-01…; **danh mục bản vẽ** tự sinh; **In** hàng loạt PDF / máy in (cửa sổ in = khung); xuất DWG sạch. Layout: sau bản 1 | Bấm khung trên bản vẽ → dòng sáng lên; kéo thả trong cây → đánh số lại; double-click đổi tên | (mới) |
| ⚙ | ⚙ | **Tiêu chuẩn** | Đáy | Hồ sơ tiêu chuẩn (cá nhân / công ty, %AppData%) → áp cho dự án: layer + màu + nét, vật liệu + hatch, kiểu chữ, kiểu dim, ký hiệu (cos, trục, mũi tên cắt, khung tên mẫu), quy tắc đặt tên / đánh số, cao chữ giấy; xuất / nhập hồ sơ | — | tab Cài đặt (layer, vật liệu, đặt tên, cao chữ), thư viện ký hiệu cos |
| ? | ? | **Trợ giúp** | Đáy | Phiên bản, module đã nạp, phím tắt / thao tác chuột, nhật ký lỗi, hướng dẫn nhanh | — | tab Tổng quan |

### Chuyển chức năng hiện có

| Hiện có | Chuyển tới |
| --- | --- |
| Công trình › Thông tin chung | Dự án |
| Công trình › Tầng & cao độ, Lưới trục, Tầng đang vẽ, Mặt bằng tầng | Trục & Cos |
| Công trình › Ghi cos | Chú thích (ký hiệu cos tự vẽ → Tiêu chuẩn › Ký hiệu) |
| Công trình › Trích đoạn, Mặt cắt | Khung nhìn |
| Công trình › ⟳ Cập nhật tất cả | Nút ⟳ đầu khung (mọi tab) |
| Shop Tường › Thông số + Trát | Tường › Kiểu tường |
| Shop Tường › Dựng tường (Vẽ, Line→Tường, Lưới, Áp lên lưới) | Tường (nút) — Lưới trục sang Trục & Cos |
| Shop Tường › Sửa tường (lệch, cập nhật, trim, tự trim) | Mini panel khi click tường; Trim giao: tự động + nút trong Tường |
| Shop Tường › Lỗ mở – Cửa, Thư viện cửa | Cửa |
| Shop Tường › Thống kê / Ghi chú; Mặt cắt / 3D | Thống kê, Chú thích; Khung nhìn |
| Cài đặt › Tỷ lệ | Dự án (tỷ lệ chính) + Tiêu chuẩn (cao chữ giấy) |
| Cài đặt › Vật liệu + hatch, Layer & màu, Quy tắc đặt tên | Tiêu chuẩn |
| Cài đặt › Loại cửa (ký hiệu D / W) | Cửa › nút Loại cửa → bảng `TPA_DOOR_CATEGORIES` (đã chuyển 02/11) |
| Tiêu chuẩn › Ký hiệu tag | Chú thích › nhóm Tag (ô hình + `TPA_TAG_SYMBOLS`, đã chuyển 02/11) |
| Cài đặt › Chiều cao tường nhập tay | Tường › Kiểu tường / mini panel |
| Tổng quan | Trợ giúp |

## 3. Mini panel (bảng nhỏ giữa màn hình) — thành phần dùng chung

- Hiện cạnh con trỏ / giữa vùng vẽ khi đang vẽ hoặc khi click đối tượng; nền mờ, nhỏ gọn, theo theme.
- Điều khiển bằng phím: Tab qua ô, ↑↓ đổi giá trị trong danh sách, Enter áp dụng, ESC thoát; chuột vẫn bấm được.
- Ghi nhớ lựa chọn lần trước theo từng lệnh (như bảng cửa hiện tại `OpeningDialog`).
- Đã có mẫu: bảng thông tin cửa + đặt cửa kiểu Revit → chuẩn hóa thành `TPArch.UI.QuickPanel`.
- **R2b (đã viết code, chờ build):** khung chung `TPArch.UI.QuickPanel.QuickPanelWindow` — cửa sổ không viền, không lấy focus khi hiện,
  chủ = cửa sổ AutoCAD, đặt cạnh con trỏ (kéo đầu bảng để dời, nhớ vị trí theo loại bảng trong phiên), đầu bảng icon + tên + phụ đề + ×,
  dòng phím tắt kiểu `<kbd>`; Esc / × đóng. Chọn xong một ô → `ReturnFocus` (SetFocusToDwgView) để phím trở lại bản vẽ.
  Style dùng chung trong Dark.xaml: `Tpa.Segment` (RadioButton phân đoạn), `Tpa.SegmentBar`, `Tpa.Kbd`.
- Bảng tường (module Walls, `Services/WallQuickPanelHost`): khi VẼ — kiểu, đường vẽ là mép trái / tim / mép phải, cao theo tầng / tay,
  lệch tim; Tab đổi đường vẽ, Space lật phía, gõ số = chiều dài (`Services/KeyHook`, không chặn khi đang gõ trong ô). Khi BẤM CHỌN
  tường — thêm Không trim, ⇄ Lật phía, Xóa; đổi ô = lệnh `TPA_WALL_QUICKEDIT` áp ngay cho mọi tường đang chọn (một bước UNDO, giữ
  lựa chọn). Tab Tường bỏ nhóm Đặt tường + Sửa tường.

## 4. Bảng bộ bản vẽ trên Model (tab Xuất bản) — làm sớm ở R1b

```
┌ Xuất bản ─────────────────────────────┐
│ [+ Khung bản vẽ] [⇅ Đánh số] [⎙ In…]   │
│ ▾ KIẾN TRÚC                           │
│   KT-01  Mặt bằng tầng 1   A1  1:100 ◉ │  ← bấm: zoom vừa khung
│   KT-02  Mặt bằng tầng 2   A1  1:100   │
│   KT-03  Mặt cắt A-A       A1  1:100   │
│ ▾ NỘI THẤT                            │
│   NT-01  Bố trí nội thất T1 A1 1:100   │
│ ▸ DANH MỤC                            │
│   00     Danh mục bản vẽ   A3          │
└───────────────────────────────────────┘
```

- **Khung bản vẽ** (BlockReference + dữ liệu `tpa.sheet`): khổ (A0–A4, ngang / dọc), tỷ lệ 1:n → kích thước khung = khổ × n;
  khung tên mẫu theo Tiêu chuẩn (block có thuộc tính: TEN_CT, CHU_DT, TEN_BV, SO_HIEU, TY_LE, NGAY, NGUOI_VE…) tự điền từ Dự án.
- Tạo: chọn khổ + tỷ lệ + nhóm + tên → rê khung trên Model (bóng khung theo chuột) → bấm đặt; hoặc "bao quanh khung nhìn đã có".
- Bấm dòng → zoom cửa sổ = khung (+ lề 3 %). Bấm chọn khung trên bản vẽ → dòng tương ứng sáng lên.
- Kéo thả / đổi nhóm → đánh số lại theo quy tắc ở Tiêu chuẩn (tiền tố nhóm + số 2 chữ số).
- Danh mục bản vẽ: bảng tự sinh (số hiệu, tên, khổ, tỷ lệ) đặt trong khung "00", ⟳ cập nhật theo bộ.
- In: chọn nhiều → mỗi khung một trang (PDF gộp hoặc máy in), cửa sổ in = khung, tỷ lệ = 1:n, khổ = khổ khung, kiểu in (CTB) theo Tiêu chuẩn.

### 4.1 Đã làm ở R1b (module `TPArch.Module.Sheets`)

- Khung = BlockReference + block ẩn danh `*U` trong MODEL, dữ liệu `tpa.sheet` v1 (`Core/Sheets/SheetModels.cs`): Id, Số hiệu,
  Tên, Nhóm (Kiến trúc KT · Nội thất NT · Kết cấu KC · Điện nước ĐN · Khác BV), Khổ A0–A4, ngang / dọc, Tỷ lệ, Thứ tự, Ngày.
- Khung tên MẪU CỦA TOOL vẽ bằng nét + chữ (chưa dùng block thuộc tính — khung tên tự vẽ của người dùng làm ở Tiêu chuẩn sau):
  viền giấy mảnh, khung trong lề 25 (đóng gáy) / 10 mm (A4: 20 / 5) nét 0.50, ô 170 × 46 mm góc phải dưới:
  CÔNG TRÌNH · CHỦ ĐẦU TƯ | ĐỊA ĐIỂM · TÊN BẢN VẼ · THIẾT KẾ | NGƯỜI VẼ · SỐ HIỆU | TỶ LỆ | NGÀY. Thông tin lấy từ tab Dự án.
- Lệnh: `TPA_SHEET_NEW` (bảng giữa màn hình → rê khung, con trỏ ở tâm), `TPA_SHEET_EDIT`, `TPA_SHEET_GOTO` (về Model nếu đang
  ở layout, zoom vừa khung + lề 6 %), `TPA_SHEET_MOVE` (↑ ↓ trong nhóm), `TPA_SHEET_RENUMBER`, `TPA_SHEET_INDEX` (bảng danh mục
  `tpa.sheetindex`: STT | SỐ HIỆU | TÊN BẢN VẼ | KHỔ | TỶ LỆ, tỷ lệ theo khung chứa nó), `TPA_SHEET_UPDATE` (nút ⟳ đầu palette).
- Mọi lệnh sửa bộ vẽ lại MỌI khung + MỌI bảng danh mục trong cùng transaction → số hiệu, danh mục luôn khớp; UNDO một lần.
- Đánh số: tiền tố nhóm + 2 chữ số theo thứ tự trong nhóm, tự chạy sau tạo / sửa / ↑ ↓. Xóa khung = ERASE rồi "Đánh số lại".
- Chưa làm (để R7): kéo thả, chọn nhiều, in / PDF; "bao quanh khung nhìn đã có"; khung tên block thuộc tính ở Tiêu chuẩn.
