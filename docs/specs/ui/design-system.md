# Quy chuẩn UI v2 — TP-Arch (design system)

> Người dùng chốt 06/11/2026 (ADR-0017). **MỌI tính năng mới / sửa giao diện phải theo file này** + AGENTS.md "Nguyên tắc giao diện" 1–28.
> Demo đã duyệt (5 bảng: tab Tường trước / sau, token, trạng thái, mini panel nhiều đối tượng, quy trình + Có gì mới):
> https://claude.ai/artifact/NeXE1fiC2o2kLeCfZ9kTPA (riêng tư — người dùng mở được). Nguồn ý tưởng: bộ quy tắc UX `nextlevelbuilder/ui-ux-pro-max-skill`
> (thiên về web; ở đây chỉ lấy phần hợp với plugin WPF trong AutoCAD).

Giữ nguyên nền cũ: bố cục palette + thanh icon theo quy trình (ADR-0007), màu xám trung tính + cam đỏ, icon nét 20 × 20, mini panel đứng yên,
bảng giữa màn hình, phím như AutoCAD. Quy chuẩn v2 chỉ THÊM: phân cấp nền, màu báo, thang chữ / khoảng cách, phản hồi ngay trong palette, trạng thái
trống, gợi ý lần đầu, viền bàn phím, chuyển động nhẹ — và gom style về một chỗ.

## 1. Token (chỉ dùng key, không viết số / màu tay)

Nguồn: Core `TPArch.Core.Feedback.ThemeColors` (giá trị + test độ tương phản `ThemeColorsTests`) → `TPArch.UI.Themes.TpaPalette` (brush đổi sáng / tối lúc chạy)
→ `Themes/Dark.xaml` (key `Tpa.*`). Trong Style / Template LUÔN `DynamicResource` cho brush palette (test `XamlResourceTests` chặn StaticResource).
Color của mỗi brush `TpaPalette` là binding tới `PaletteColorSource` → WPF không freeze được (07/11: trước đó thanh icon + nền gợi ý kẹt màu sáng trong palette tối).
Code vẽ dùng brush `Tpa.*` (TryFindResource) KHÔNG `Freeze()` bút / hình chứa nó (sẽ lỗi); cần bản riêng thì `CloneCurrentValue()`.

**Ba theme** (người dùng chốt 15/12): **Tối** (xám, mặc định), **GitHub** (tông trang web GitHub — bảng màu Primer dark: nền `#0D1117`, thanh icon `#010409`, khung
`#161B22`, nút / ô `#21262D`, viền `#30363D`, chữ `#E6EDF3` / mờ `#9198A1`, màu báo xanh lá `#3FB950` / vàng `#D29922` / đỏ `#F85149` / xanh dương `#4493F8`; nhấn GIỮ đúng
cam TP-Arch `#F2603D`), **Sáng**. Lượt đầu (bản 0.4.4) theme thứ ba là tông AutoCAD xanh xám (`#3B4453`…); người dùng đổi sang tông GitHub cùng ngày — mã cũ `autocad` trong
ui.json đọc thành `github`. Nút theme đầu palette đổi vòng Tối → GitHub → Sáng (icon trăng / hình tròn kẻ / mặt trời; chú thích "Giao diện: … · bấm → …"), nhớ trong ui.json
(`ShellPreferences.Theme` = `dark` / `github` / `light`, Core `ThemeIds`); chưa chọn → theo COLORTHEME của AutoCAD như trước. Theme mới: thêm một nhánh trong `ThemeColors` +
một dòng `ThemeIds` — test `ThemeColorsTests` chạy cho mọi theme. Ô xem trước bản vẽ vẫn luôn tối (mục 1.3).

### 1.1 Nền 4 cấp (cái gì nổi lên thì sáng hơn một bậc)

| Cấp | Key | Tối | Sáng | Dùng cho |
| --- | --- | --- | --- | --- |
| 0 | `Tpa.Background` | #222326 | #F5F5F4 | nền palette, bảng giữa màn hình |
| — | `Tpa.Rail` | #1B1C1F | #EBEBEA | thanh icon |
| 1 | `Tpa.Surface` | #2D2E32 | #FFFFFF | nhóm (`Tpa.Section`, `Tpa.Card`), thẻ |
| 2 | `Tpa.SurfaceAlt` | #37383D | #E4E4E2 | ô nhập, dòng rê / chọn, nút phụ |
| 3 | `Tpa.Overlay` | #434449 | #FFFFFF + viền | chú thích rê chuột, thông báo nhỏ, menu nổi |

`Tpa.Border` viền mảnh; `Tpa.Text` chữ; `Tpa.TextMuted` chữ mờ (tóm tắt, số tính ra, nhãn — đạt ≥ 4,5:1 trên cấp 0–2, KHÔNG dùng trên cấp 3).

### 1.2 Màu nhấn + màu báo (luôn kèm icon, không chỉ dựa vào màu)

| Ý nghĩa | Màu (tối / sáng) | Nền dịu | Icon |
| --- | --- | --- | --- |
| Nhấn / nút chính | `Tpa.Accent` #F2603D / #BF4426, chữ trên nền nhấn `Tpa.OnAccent` | `Tpa.AccentSoft` | — |
| Xong | `Tpa.Good` | `Tpa.GoodSoft` | `Tpa.Icon.Check` |
| Cảnh báo | `Tpa.Warn` | `Tpa.WarnSoft` | `Tpa.Icon.Warn` |
| Lỗi | `Tpa.Danger` | `Tpa.DangerSoft` | `Tpa.Icon.Error` / `Tpa.Icon.Close` |
| Gợi ý | `Tpa.Info` (mới, xanh dương — không trùng màu nhấn) | `Tpa.InfoSoft` | `Tpa.Icon.Info` |

Màu chỉ để: phân nút chính, nút xóa, trạng thái. Không tô màu cho vui.

### 1.3 Ô xem trước bản vẽ — LUÔN tối (quy tắc 8)

XAML `Tpa.Preview.Background / Ink / Dim / Highlight / Accent / Working / Earth / Basement`; C# `TPArch.UI.Themes.PreviewColors`. Không viết `#1E1E1E` tay.

### 1.4 Chữ (Segoe UI; mã / số: Consolas)

| Vai | Cỡ | Style |
| --- | --- | --- |
| Tên tab (khung tự vẽ) | 16 đậm vừa | — (trang tab KHÔNG tự vẽ tiêu đề — quy tắc 9) |
| Tên nhóm / tiêu đề bảng | 13 đậm vừa | `Tpa.Text.Group` (trong `Tpa.Section` header 12 đậm vừa) |
| Nội dung | 12 | `Tpa.Text.Base` |
| Nhãn ô | 11 | `Tpa.Field.Label` (bảng), `Tpa.Panel.Label` (mini panel 11,5) |
| Chữ mờ | 11 | `Tpa.Text.Muted` |
| Tiêu đề cột | 10,5 đậm vừa | `Tpa.ColHead` |
| Mã kiểu, số | 12,5 Consolas đậm vừa | `Tpa.Text.Mono` |
| Câu lỗi | 11 đỏ | `Tpa.Text.Error` |

Key cỡ: `Tpa.Size.Title / Group / Body / Label / Small`.

### 1.5 Khoảng cách + bo góc

Bước 4: `Tpa.Space.Xs` 4 (icon ↔ chữ) · `Sm` 8 (giữa ô trong nhóm) · `Md` 12 (lề nhóm, lề tab) · `Lg` 16 (giữa nhóm) · `Xl` 24 (lề bảng giữa màn hình).
Bo góc `Tpa.Radius.Sm` 4 (ô, nút) · `Md` 6 (nhóm, gợi ý) · `Lg` 8 (thông báo nhỏ, mini panel).

## 2. Control dùng chung (đừng tự viết lại)

| Cần | Dùng | Ghi chú |
| --- | --- | --- |
| Nút chính (MỘT mỗi nhóm) | `Tpa.Button.Primary` | cam đặc, icon + 1–2 chữ |
| Nút phụ | `Tpa.Button` (+ icon) | `Tpa.Button.Accent` là kiểu cũ — code mới dùng Primary / Button |
| Thao tác nhỏ | `Tpa.IconButton` + `Tpa.Icon` | 28 × 28, `Focusable=False` (không giành phím AutoCAD), luôn có ToolTip 2–5 chữ |
| Xóa | `Tpa.IconButton` + `Tpa.Icon.Delete` | |
| Nút chữ nhỏ màu nhấn | `Tpa.LinkButton` | 1–2 chữ, vd. "Xem" trên thông báo nhỏ |
| Ô nhập | `Tpa.TextBox`, `Tpa.Field.Box` (bảng 28 px), `Tpa.Panel.Num` (mini panel 26 px) | viền cam khi rê / khi Tab tới |
| Danh sách chọn | `Tpa.ComboBox`, `Tpa.Panel.Box` | |
| Ô tick / chọn tròn / thanh tiến độ / chú thích rê chuột | style NGẦM trong Dark.xaml — không cần gán | KHÔNG đưa lên Application.Resources (đổi ribbon AutoCAD) |
| Danh sách | `Tpa.ListBox` / `Tpa.ListItem`; danh sách kiểu `Tpa.TypeItem` | không để ListBoxItem xanh của Windows |
| Nhóm thu gọn | `Tpa.Section` + `b:ExpanderMemory.Key` | |
| Tab / danh sách trống | `TPArch.UI.Controls.EmptyState` (Icon, Title, Text, PrimaryText/Command, Secondary…) | danh sách nhỏ trong nhóm: một dòng `Tpa.Text.Muted` là đủ |
| Gợi ý lần đầu | `TPArch.UI.Controls.HintBar` (HintId, Text) | MỘT dòng ngắn (≤ ~35 chữ cái — palette 280 px); × = không hiện lại (`TPArch.UI.State.Hints`, khóa `hints.<id>.dismissed`); Trợ giúp › Hiện lại gợi ý |
| Lỗi theo ô | `c:FieldError.Message` trên ô + `<c:FieldError Message=…/>` dưới ô | viền đỏ + icon + câu ngắn |
| Chân bảng giữa màn hình | `Tpa.Dialog.Footer` (Border) + `Tpa.Dialog.Cancel` + `Tpa.Button.Primary` | trái: dòng nhắc (lỗi thay chỗ, `Tpa.Text.Error`); phải: Hủy rồi MỘT nút chính |
| Menu chuột phải | chỉ chọn: `Tpa.ContextMenu` + `Tpa.MenuItem` (menu con, ✓); CÓ Ô GÕ: `TPArch.UI.Controls.MenuWindow.Show(...)` + `Tpa.MenuRow` / `Tpa.MenuFieldRow` + `Tpa.MenuField` | ContextMenu / Popup không nhận phím trong AutoCAD — ô gõ trong menu phải dùng `MenuWindow` (17/12) |
| Thông báo nhỏ | `TPArch.UI.Feedback.Toasts.Success / Info / Warning / Error(text, group)` | xem mục 3 |
| Thanh tiến độ lệnh dài | `TPArch.Cad.AutoCAD.Feedback.CadProgress` (`using`, `Step()`) | thanh trạng thái AutoCAD; < 25 việc thì không hiện |
| Chuyển động | `TPArch.UI.Controls.Motion` (FadeIn, SlideUp) | 100–150 ms; Windows tắt hiệu ứng / Remote Desktop → không chuyển động |
| Dòng ngữ cảnh dưới tên tab | tự có từ tiêu đề mini panel (`QuickPanelWindow.SetHeader`); nguồn khác: `TPArch.UI.Shell.ShellContext.Set(owner, text)` | chip NGAY SAU tên tab, cùng hàng cao cố định 26 px ("…" + chú thích) — không đẩy nội dung (09/11: chọn / bỏ chọn làm tab nhảy); mô tả tab = chú thích rê chuột trên tên tab, không chiếm dòng (17/12: bỏ khoảng trống dưới tên tab) |
| Chọn nhiều loại | tự có: hàng chip "Chỉ chọn" trên mini panel (Host `MixedSelectionWatcher`, lệnh `TPA_SELECT_ONLY`) | mini panel mới chỉ cần dùng `QuickPanelWindow`; một thứ gồm nhiều nét (tường) thì module đăng ký số đang chỉ: `SelectionCensus.Counters` |
| Mở tab từ code | `ITpaHost.ShowPaletteTab(PaletteTabIds.X)` | |

## 3. Phản hồi (mọi thao tác có phản hồi thấy được)

- Dòng lệnh AutoCAD vẫn in đủ như cũ (bản ghi đầy đủ). Thông báo nhỏ là kênh THÊM, chữ ngắn hơn, không lặp chi tiết.
- Khi nào gọi: xong một việc thay đổi bản vẽ (đã vẽ / cập nhật / áp N…) → `Success`; cảnh báo cần người dùng biết → `Warning`; lỗi → `Error` (đứng yên tới khi đóng);
  bản mới / gợi ý → `Info`. KHÔNG gọi cho lời nhắc trong lệnh, cho từng bước nhỏ, hay trong vòng lặp.
- Các hàm bọc lệnh `Run(...)` của module đã tự báo lỗi; `PrintWarnings` đã tự báo cảnh báo (gộp số). Lệnh mới đi qua `Run` + `PrintWarnings` là có sẵn.
- Chuỗi lệnh chạy liền (⟳): cùng `group` ("refresh") → chỉ còn một dòng; cuối chuỗi `TPA_REFRESH_DONE` báo "Đã cập nhật tất cả".
- Nút hành động trên thông báo (tùy chọn): 1–2 chữ + một lệnh TPA_* (vd. "Xem" → `TPA_UPDATE`).
- Lệnh chạy lâu (lặp qua cả bản vẽ): `CadProgress` + một thông báo xong. KHÔNG DoEvents (vòng lặp đang mở transaction); palette không vẽ lại được giữa lệnh đồng bộ —
  vì vậy không làm nút "Đang…" trên palette.

## 4. Mẫu bố cục

- **Tab**: `ScrollViewer` > `StackPanel Margin="12,4,12,12"` > (`HintBar` nếu có) > các `Tpa.Section`. Thao tác chính của tab ở `shell:TabHeader.Actions`. Không tự vẽ tiêu đề.
- **Mini panel**: `QuickPanelWindow` (đầu bảng = icon + tên + phụ đề; dòng phím ở đáy qua `SetHints`); lưới 2 cột nhãn 84 px; style `Tpa.Panel.*`.
- **Bảng giữa màn hình**: quy tắc 19 (nhãn thẳng cột + đơn vị, ví dụ ở chú thích, thao tác bảng = icon trên thanh công cụ, cột số căn phải, chú giải trong ô xem trước) +
  chân bảng chuẩn mục 2. Mở modeless khi không cần chặn (vd. "Có gì mới").

## 5. Bàn phím + không xung đột AutoCAD

- Viền bàn phím `Tpa.FocusVisual` (2 px cam, cách 2 px) — chỉ hiện khi dùng Tab, gắn sẵn trong `Tpa.Button`, ComboBox, CheckBox, Radio; ô nhập viền cam khi có focus.
- Trên palette / mini panel / thông báo / gợi ý / chip: `Focusable=False` → phím vẫn về AutoCAD (quy tắc 20). Bảng giữa màn hình (modal) thì Tab đi qua mọi ô.
- Mọi việc tự chạy (đếm quy trình, đếm vùng chọn): CHỈ ĐỌC `doc.ReadOnly`, lúc rảnh, có giới hạn tần suất, lỗi chỉ ghi log. Lệnh chỉ đổi giao diện / vùng chọn:
  `CommandFlags.NoUndoMarker | NoHistory` (không tạo bước U, Space không lặp lại nó).

## 6. Nên / không nên

| Nên | Không nên |
| --- | --- |
| Key `Tpa.*`, control mục 2 | Màu hex trong view (test chặn), style chép lại trong từng file |
| Một nút chính mỗi nhóm | Hai nút cam cạnh nhau |
| Icon trước, 1–2 chữ, chú thích rê chuột 2–5 chữ | Câu dài trên nút, chép nguyên lời người dùng |
| Trạng thái trống có nút bắt đầu | Tab trắng trơn |
| Gợi ý một dòng, tắt được | Tour nhiều bước, hộp thoại "mẹo hôm nay" |
| Thông báo nhỏ khi xong việc | Hộp MessageBox cho việc bình thường |
| Chuyển động ≤ 150 ms báo "vừa đổi gì" | Hiệu ứng trang trí, chuyển động khi Windows đã tắt |

## 7. Checklist cho mỗi giao diện mới (AI tự soát trước khi commit — agent `ui-reviewer`)

1. Merge Dark.xaml; chỉ `Tpa.*`; không màu hex; brush palette = DynamicResource. `dotnet test` xanh (gồm `XamlResourceTests`).
2. Thứ bậc nút đúng (mục 2); icon có ToolTip; chữ viết hoa chữ đầu, ngắn.
3. Danh sách / tab có thể trống → `EmptyState`; thao tác khó đoán → `HintBar` (HintId `<module>.<việc>`).
4. Lệnh làm thay đổi bản vẽ → thông báo nhỏ khi xong; lệnh lặp cả bản vẽ → `CadProgress`.
5. Bảng giữa màn hình → chân bảng chuẩn; lỗi theo ô dùng `FieldError` nếu VM biết ô lỗi.
6. Không giành phím AutoCAD; việc tự chạy chỉ đọc + có giới hạn; thiết lập nhớ qua `ToolState` (quy tắc 22).
7. Thử cả ba theme (Tối / GitHub / Sáng); mục F trong `docs/user-guide/test-autocad-2021.md` có bước mở đúng tab / bảng đó.

## 8. Đã làm (06/11, chặng UI5) / để sau

- Đã: token + brush mới, style ngầm ToolTip / CheckBox / Radio / ProgressBar, viền bàn phím, style dùng chung (field / panel / TypeItem / ColHead / ListItem),
  màu xem trước tập trung, chân bảng chuẩn (OpeningDialog, DoorTypes, WallTypes, ViewTemplates, TagSymbols, SheetDialog), thông báo nhỏ (lỗi / cảnh báo mọi lệnh qua `Run`,
  xong ⟳ từng phần + tổng, triển khai phòng, dim / tag tự động, áp đối tác), thanh tiến độ vẽ lại tường + cập nhật khung nhìn, EmptyState (Xuất bản, Thay đổi đối tác),
  gợi ý 5 tab, dòng ngữ cảnh, chip chọn nhiều loại, Quy trình tab Dự án, Có gì mới sau cập nhật, Hiện lại gợi ý, chuyển tab mờ dần, thông báo trượt lên.
- Để sau: ô phím dưới icon trên mini panel (E3 — dòng phím ở đáy panel đã có), bảng dữ liệu sắp xếp / lọc (H), xem trước trong ⚙ Tiêu chuẩn (G3), gộp `ShellIcons` vào XAML,
  tách Dark.xaml thành nhiều file (giữ một file — thứ tự StaticResource), đổi dần `Tpa.Button.Accent` cũ sang Primary / Button.

## 9. Nút lệnh trên tab — kiểu F (28/12, ADR-0037); kiểu D, C bên dưới là lịch sử

**Kiểu F — nút icon nét mảnh** (spec đủ: `docs/specs/ui/icon-tabs.md`): trở lại dáng kiểu D người dùng đã chọn 18/12, icon vẽ lại mảnh hơn. Kiểu E (24/12, nút hình minh hoạ 64 × 40) bỏ, chưa từng phát hành.
- **Nút lệnh** = `c:ToolButton` + style `Tpa.ToolTile`: icon nét 20 px (Core `ToolIcons`, vẽ `ToolIconView`: nét chính 1,3 px, nét phụ mờ, nét đứt), chữ 10,5 px mờ dưới; ô 54 px KHÔNG nền. Trung tính; cam chỉ khi
  rê chuột hoặc lệnh đang chạy. Nút mới = một dòng `CommandPlacements` + một icon `ToolIcons` (test đỏ khi thiếu). XAML của module dùng được cùng nút: `<c:ToolButton Style="{StaticResource Tpa.ToolTile}" Icon="…" Label="…"/>`.
- **Nhóm nút** (`Tpa.Section.Row`): tên nhóm chữ hoa mờ ở cột trái 70 px, vạch mảnh dưới nhóm; bấm tên = thu / mở, nhớ trên máy. **Hàng Sửa** = `Tpa.ToolTile.Icon` 32 × 30, chỉ icon.
- **Khối danh sách, ô nhập** (`Tpa.Section`): tên khối một dòng, icon thao tác bên phải dòng đó (`c:SectionTools.Content`; view của khối module tự gắn lên chính nó), nội dung dưới.
- **Tab chỉ có nút**, không có hàng kiểu (người dùng 28/12). Kiểu chọn trên bảng nhỏ lúc đang vẽ: hàng ô hình `QuickStrip` + `Tpa.StripTile` (hình 40 × 22, tên dưới; kiểu đang dùng = nền thẻ + chữ đậm).
- **Trang tab** cuộn bằng `Tpa.PageScroll`: thanh cuộn nằm trong lề phải 10–12 px, hiện ra không đẩy nút xuống hàng.
- **Xóa thứ ngoài bản vẽ** (mẫu, kiểu trên máy): `Toasts.Undoable(chữ, hoàn tác)` — xóa ngay, có nút Hoàn tác 8 giây, không hỏi lại.
- **Vẽ hình trong code** (`ToolIconView`): không dùng `DrawingContext.PushOpacity` (tạo lớp tạm, lệch màu nền, chậm) — mờ bằng `Brush.Opacity`. Đổi giao diện sáng / tối thì hình KHÔNG tự vẽ lại: màu phụ phải là binding tới `Color` của brush gốc (`ToolIconView.Fade`), hoặc vẽ lại khi `TpaPalette.Changed`.
- **Thanh tab**: 38 px chỉ icon; hiện tên thì 56 px (`c:RailNames.Shown`, `Tpa.RailLabel`); vạch mảnh ngăn bốn chặng.
- Ô layer, ô vật liệu, số ô một hàng: giữ như kiểu D.

### Lịch sử: kiểu D (người dùng duyệt 18/12 qua demo; thay kiểu C bên dưới khi khác)

**Kiểu D (18/12 — người dùng xem 4 demo A / B / C / D, chọn D, phần Sửa theo A; "làm hết toàn bộ 1 lần")**:
- **Nhóm nút** (`Expander Style="Tpa.Section.Row"`; tab ghép: `CommandBar` dựng): tên nhóm ở **cột trái 70 px** (▾ bên trái, CHỮ HOA mờ 10 px `Tpa.GroupCaption`, dài thì
  xuống dòng), nút xếp ngang bên phải (`WrapPanel`); vạch mảnh `Tpa.SurfaceAlt` dưới mỗi nhóm. Bấm tên = thu / mở, nhớ trên máy (người dùng 18/12: **giữ** ▾ thu / mở).
- **Nút lệnh** (`Tpa.CommandTile` / XAML `Tpa.TabTile` + `Tpa.TileChip` (icon, Dock Top) + `Tpa.TileIcon` + `Tpa.TileText`): ô 54 px KHÔNG nền, KHÔNG viền; icon 20 px TRÊN, chữ
  10,5 px mờ DƯỚI (căn giữa, dài "…"). **Icon màu trung tính** — không màu nhóm, KHÔNG nút nào nổi bật sẵn (người dùng 18/12 hỏi "hàng nút đầu tại sao lại màu cam" → bỏ).
  CAM chỉ khi: rê chuột (nền `Tpa.SurfaceAlt` + icon cam + chữ sáng) hoặc lệnh của nút đang chạy / Tag = true (nền `Tpa.Tone.Accent.Soft` + icon cam). Tắt: mờ 35 %.
- **Hàng Sửa**: nút CHỈ icon 32 × 30 (`Tpa.CommandTile.Icon`), tên + gõ tắt ở chú thích rê chuột; mặc định **mở** (khóa nhớ mới `palette.group.draw.edit.d.open`).
- **Khối danh sách / ô nhập** (`Tpa.Section`; khối module góp của tab ghép): tên khối một dòng riêng "▾ TÊN KHỐI" (mờ 10 px) + icon thao tác bên phải (`c:SectionTools.Content`),
  nội dung bên dưới, vạch mảnh dưới khối. Chữ tên nhóm / khối MỜ (thay `Tpa.Text` của kiểu C lượt 6 — theo demo người dùng duyệt 18/12); mini panel / bảng giữa màn hình dùng
  `Tpa.Section` cũng đổi theo.
- **Áp cho mọi tab**: Vẽ · Triển khai · Thống kê (bảng Core `CommandPlacements`), Dự án (Template dự án = nhóm nút), Trục & Cos (Lưới trục / Cao độ = nhóm nút; Lưới đã lưu /
  Cao độ đã lưu = khối; gợi ý ghim xuống cuối), Xuất bản (Bộ bản vẽ = nhóm nút), Đối tác (Nhận file = nhóm nút; Nhật ký = khối, Nạp lại = icon cạnh tên khối), ⚙ Tiêu chuẩn.
- **⚙ Tiêu chuẩn — ô layer**: 3 cột, cao 32, KHÔNG nền / viền; hai tầng (tên trên, nét mẫu đúng màu + kiểu nét dưới); chữ D / H mờ. Ô layer hiện hành = nền cam nhạt +
  vạch cam 2 px bên trái + chữ đậm. **Ô vật liệu**: 2 cột, cao 38: hình hatch · tên (trên) + **tên mẫu hatch chữ mờ** (dưới; "Không hatch"; thiếu mẫu → vàng "· chưa cài");
  KHÔNG hiện mã vật liệu (người dùng 18/12: "không cần hiển thị mã" — mã vẫn sửa ở chuột phải).
- **Số ô một hàng do người dùng chọn** (18/12 lượt 2 — người dùng xem ảnh palette thật: "giữ nguyên không sửa gì, chỉ nâng cấp khi bấm vào nút ô số lượng layer, vật liệu, sẽ hiện ra
  bảng nhỏ để chọn bố cục cho nút … 2 nút, 3 nút, 4 nút, 5 nút"; demo `docs/reference/kieu-d/demo-cols.html`): số lượng trên đầu khối Layer / Vật liệu là nút (số + icon
  `Tpa.Icon.Tiles`, chú thích "Số ô một hàng"); bấm → bảng nhỏ tại con trỏ (`MenuWindow`, mẫu `ColumnsMenu`) 2 · 3 · 4 · 5, ô đang dùng nền cam nhạt + viền cam; bấm = đổi ngay
  + đóng, bấm ra ngoài / Esc = đóng. Mặc định giữ như trên (layer 3, vật liệu 2); nhớ trên máy (`settings.layers.columns` / `settings.materials.columns`, Core `TileColumns`);
  layer hệ thống theo số của layer. Ô layer giữ một kiểu ở mọi số. Ô vật liệu đổi kiểu theo số: 2 = như trên; 3 = hình 22 px + tên + mẫu chữ nhỏ (cao 32); 4 = hình rộng trên,
  tên dưới (cao 50); 5 = chỉ hình (cao 36). Tên / mẫu / layer luôn ở chú thích rê chuột.
- **Vừa gán** (bấm ô khi đang chọn đối tượng): chỉ thông báo nhỏ, ô KHÔNG sáng / đổi màu (người dùng 18/12 sau khi thử: "bỏ cái hiệu ứng xanh khi gán đi" — thay nền + viền
  xanh mờ dần của cùng ngày). KHÔNG hiện số / viền theo vùng chọn (người dùng 18/12: "không cần hiện thông số đối tượng đang được chọn").
- Demo đã duyệt: `docs/reference/kieu-d/` (trang HTML mở bằng trình duyệt: `index.html` bốn kiểu A–D, `demo-tabs.html` mọi tab, `demo-layer.html` / `demo-material.html` ô layer · vật liệu).

**Kiểu C (15/12, ADR-0028) — lịch sử, chỗ khác với kiểu D ở trên thì theo kiểu D:**

- **Nút lệnh**: chữ nhật bo 8, cao 36, **3 cột** (`c:TileGrid` — tự còn 2 cột khi palette hẹp < ~360 px để chữ không bị cắt; lề -2,5); trái = ô icon 24 × 22 bo 5 tô nhạt màu nhóm, icon 17 px màu nhóm; phải = chữ ngắn ≤ 2 chữ, đậm 11,5,
  màu chữ thường; chữ trong DockPanel (không StackPanel ngang) → dài thì "…". Icon thẳng cột (căn trái, không căn giữa cụm). Nút **đầu nhóm** nền + viền nhạt màu nhóm. Rê chuột → viền màu nhóm. Nút tắt mờ 40 %; có việc chờ (Tag = true)
  → viền màu nhấn.
- **Hàng Sửa** (tab Vẽ): nút nhỏ 4 cột (hẹp → 3), cao 30, ô icon 19 × 18, chữ 10; không nút nổi bật; nằm CUỐI tab, mặc định đóng.
- **Tên nhóm**: CHỮ HOA đậm 11 theo màu nhóm → vạch 1 px `Tpa.SurfaceAlt` → mũi tên ▾ phải; bấm để thu gọn, nhớ trên máy. Nhóm tab ghép: `Collapse.Header(…, tone)`;
  nhóm XAML: `Expander Style="Tpa.Section"` (đã cùng kiểu, không còn khung thẻ); mini panel: `PanelMore` (màu nhấn).
- **Màu nhóm** (Core `PaletteTones`, test tương phản `PaletteTonesTests`): Vẽ — Tường xanh ngọc `#39C5CF`, Cửa xanh dương `#4493F8`, Kết cấu đỏ `#F85149`, Nội thất xanh lá
  `#4CB872`, Trần tím `#A371F7`, Chuẩn hóa vàng `#E3B341`, Sửa xám (= chữ mờ); theme Sáng dùng bản đậm hơn. Tab khác: màu nhấn; Triển khai › Chú thích xanh ngọc, 3D tím.
  Code: `TpaPalette.Tone(mã, TonePart.Main|Soft|Line)`; XAML (màu nhấn): `Tpa.TabTile` / `Tpa.TabTile.Lead` + `Tpa.TileChip` + `Tpa.TileIcon` + `Tpa.TileText`.
- **Chữ trên nút** = `CommandButton.Label` (≤ 2 chữ, ≤ 10 ký tự — test); tên đầy đủ ở chú thích rê chuột.
- **Tên tab**: icon tab màu nhấn 20 px + tên 16 đậm. **Đầu palette** cao 48: logo compa T + A 26 px + "TP" đậm / "Arch" màu nhấn 17 px.
- **Thanh icon dọc**: Dự án · ⚙ Tiêu chuẩn · Trục & Cos · Vẽ · Triển khai · Thống kê · Xuất bản · Đối tác; Trợ giúp ở đáy.
- **Lượt 2 (người dùng 15/12 tối, ảnh — thay các dòng trên khi khác)**:
  - MỌI nút / tên nhóm dùng **màu nhấn cam** (`PaletteTones.Color` luôn trả màu nhấn — mã nhóm giữ để đổi lại ở một chỗ); hàng Sửa cũng cam.
  - **Không nút nào nổi bật sẵn**: nút chỉ SÁNG (nền `Tpa.Tone.Accent.Soft` + viền `Tpa.Tone.Accent.Line`) khi lệnh của nó đang chạy — `c:TileLight.Command="TPA_…"` (XAML) /
    `TileLight.SetCommand` (CommandBar); Host `RunningCommandWatcher` ghi lệnh TPA_* bắt đầu / xong. `Tpa.TabTile.Lead` = `Tpa.TabTile`. Tag = true (đang ở chế độ / có việc
    chờ) cũng sáng cam.
  - **Thanh icon dọc**: Dự án · Trục & Cos · Vẽ · Triển khai · Thống kê · ⚙ Tiêu chuẩn · Xuất bản · Đối tác · Bộ dữ liệu dự án · Ghi xref; Trợ giúp ở đáy. Hai nút cuối là
    nút module góp (`ITpaHost.AddRailItem`, style `Tpa.RailAction` — Tag = true → sáng cam): Bộ dữ liệu dự án (trước ở đầu palette), Ghi xref (trước ở khối Chuẩn hóa tab Vẽ)
    sáng khi có cửa chờ ghi vào xref.
  - **Logo** theo số đo bản thiết kế (`docs/reference/kieu-c/toan-bo-tool.pdf`), 28 px.
  - ⚙ Tiêu chuẩn: Layer → Vật liệu → Tỷ lệ & chữ → Đặt tên; ô layer / vật liệu **3 cột**, ô layer không còn ô vuông màu, nét mẫu 2 px (lượt 4: "dày hơn chút để dễ nhìn").
- **Lượt 4 (người dùng 15/12 tối, ảnh)**:
  - Đầu palette: chữ **"TP Arch" LUÔN hiện** cạnh logo; thứ module gắn vào đầu khung (bản cập nhật, đang sửa block tầng, chuẩn hóa) nằm bên phải, trước các icon — như chip
    "BAIXEP · Tầng 1" của thiết kế; chật thì chữ "TP Arch" rút "…".
  - Thẻ lưới / cao độ đã lưu (Trục & Cos): ảnh 72 × 52 vẽ theo điểm ảnh (`GridPreview.RenderCard`, `ElevationPreview.RenderCard`) — nét gạch chấm màu chữ bản vẽ, bóng tròn nhỏ
    KHÔNG chữ ở đầu có bóng của lưới thật (quạt: đầu ngoài; bóng hai đầu → trên / trái), cao độ = nét gạch chấm + ▽ rỗng bên phải. Tên 13 thường, tóm tắt MỘT dòng 12
    (`GridTable.CardSummary` "8 × 6 trục · 1–8, A–F", `PersonalLevelLibrary.CardSummary` "5 cao độ · tầng 3 600"); bản dài vào chú thích rê chuột.
  - Tab ⚙ Tiêu chuẩn KHÔNG có dòng mô tả, dòng trạng thái "Đang dùng tiêu chuẩn gốc", gợi ý gán (icon Lưu sáng khi có thay đổi là đủ).
- **Lượt 5 (người dùng 15/12 tối, ảnh)**: icon Tiêu chuẩn = chồng layer (icon cũ giống mặt trời, khó nhận ra); ô đáy thanh dọc (Trợ giúp: phiên bản, module, nhật ký) = bánh răng
  (`ShellIcons` "standards" / "help"); nút Bộ dữ liệu dự án + Ghi xref xuống ĐÁY thanh dọc, ngay trên bánh răng (`RailItems` dock dưới).
- **Lượt 6**: theme Tối nghiêng lạnh một chút (bảng 1.1) + nền dịu màu nút `PaletteTones.Soft` 10 % — người dùng "giảm độ ám cam nâu". Tên nhóm (tab + `Tpa.Section` + ▸ Nâng cao) chữ `Tpa.Text` (trắng ở theme tối), không còn cam — người dùng "chuyển màu chữ ở cấp độ này thành trắng".
- **Mini panel**: nền `Tpa.Surface`; icon trong ô `Tpa.AccentSoft` 28 × 26 bo 6; tên đậm 13; ô gạt đang chọn (`Tpa.Segment`) cam đặc, chữ `Tpa.OnAccent` — ngoại lệ có chủ ý của
  quy tắc 19 (ô gạt đang chọn không phải nút lệnh).
- **Giai đoạn 2 (15/12, ADR-0028 mục "Giai đoạn 2")** — làm theo demo `docs/reference/kieu-c/`:
  - thao tác của mini panel (Xoay, Lật, Cập nhật, Xóa) đặt trên đầu panel: `qp:PanelHeader.Actions`; Xóa = `Tpa.IconButton.Danger`; con mắt ẩn / hiện = `ToggleButton Style="Tpa.EyeToggle"`;
  - ô số có đơn vị: `c:FieldUnit.Text="mm"` trên `Tpa.TextBox`; chip gạt bật / tắt: `Tpa.ToggleChip`; chọn một trong vài giá trị ngắn: `ListBox Style="Tpa.SegmentList"` (một hàng) hoặc
    `Tpa.ChipList` (xuống dòng); KHÔNG dùng hàng Đồng bộ | Riêng cho panel mới (ADR-0033) — nút lan `<qp:SpreadButton DataContext="{Binding Spread}" />` (ViewModel giữ `SpreadOffer`, tự ẩn khi không có gì để áp), đặt cuối lớp ngoài;
  - danh sách thẻ trên palette: `ItemContainerStyle="Tpa.RowCard"`; thẻ ghim được: `Tpa.PinCard` (`Tag` = đang ghim → viền nhấn); nút công cụ cạnh tên khối: `c:SectionTools.Content`;
  - thao tác chính đầu tab dạng chữ: `Tpa.HeaderButton` / `Tpa.HeaderButton.Primary`; biểu mẫu nhãn trái: `Tpa.Form.Label` (rộng 84–88);
  - bảng giữa màn hình: `Template="{StaticResource Tpa.Dialog.Template}"` + `c:DialogChrome.Icon` (ô icon + tên + ×); chân bảng có dòng nhắc kết quả của nút chính;
  - dòng nhắc riêng của tab dựng từ bảng lệnh: `CommandPlacements.TabHints`.
  - Chưa có: ô "Dãn" (tỷ lệ nét theo layer), mẫu tên đầy đủ (chỉ {DA} {VITRI} {NHOM} cho tên block nhóm), In / PDF.

