# Tầng đang vẽ — luôn thấy, đổi một chạm, tự theo khung đang xem (27/10)

Người dùng (ảnh tab Trục & Cos, 27/10): đang vẽ ở bước nào cũng không biết mình đang ở tầng nào, phải quay lại tab xem → thao tác quá phức tạp.
Yêu cầu giải quyết chuyên nghiệp.

## Cách làm (chốt khi code)

Ba lớp, cùng một nguồn (`IProjectService.SetWorkingLevel` / `GetCurrent().CurrentLevel`, trong bộ nhớ, không ghi bản vẽ):

1. **Ô tầng ở đầu khung palette** (`Views/LevelSwitcher` + `LevelSwitcherViewModel`), hiện ở MỌI tab, thay chữ "TP-Arch" cạnh logo:
   - ký hiệu cos màu nhấn + **tên tầng** + cos + mũi tên;
   - bấm → danh sách tầng cao xuống thấp (dòng đang vẽ có vạch màu nhấn);
   - dòng **Theo khung đang xem** (dấu ✓);
   - dòng **Thiết lập tầng…** (`TPA_LEVELS_FORM`);
   - dòng chú thích "Tường mới: chân ±0.000, cao 3200".
   - Cơ chế chung: `ITpaHost.AddPaletteHeaderItem(() => view)` → `ShellViewModel.HeaderItems` (module khác cũng gắn được).
2. **Ô trên thanh trạng thái AutoCAD** (`Services/LevelStatusPane`, `Pane` của `Application.StatusBar`):
   - "Tầng 2  +3.600" — thấy ngay dưới vùng vẽ, kể cả khi palette ẩn;
   - bấm → cùng menu (chọn tầng, Theo khung đang xem, Thiết lập tầng…);
   - gắn ở `Idle` đầu tiên.
3. **Tự theo khung mặt bằng đang xem** (`Services/LevelViewFollower`, Core `LevelFollow`) — như Revit, mở mặt bằng tầng nào là vẽ tầng đó:
   - lúc rảnh (≤ 3 lần / giây), tâm màn hình (`VIEWCTR` → WCS) đổi chỗ và BƯỚC VÀO khung mặt bằng của tầng khác → đổi tầng đang vẽ;
   - dòng lệnh báo "tầng đang vẽ → Tầng 2 (+3.600), theo khung đang xem";
   - chọn tay thì giữ tới lần bước vào khung kế tiếp; ra vùng trống giữ tầng;
   - không đổi khi đang có lệnh; chỉ Model (TILEMODE = 1);
   - danh sách khung nhớ tạm, đọc lại sau mỗi lệnh;
   - tắt được — nhớ ở `%AppData%\TPArch\ui.json` (`manualLevel`, `ShellPreferences.Current` dùng chung cho khung và module).

Thêm:
- **Phím**: `TPA_LEVEL_UP` / `TPA_LEVEL_DOWN` (lệnh trong suốt, gõ được giữa lệnh `'TPA_LEVEL_UP`), Core `LevelChoices.Step`.
- **Tab Trục & Cos**:
  - bỏ thẻ "Tầng đang vẽ" (đã có ở đầu khung);
  - bấm một dòng tầng = vẽ tầng đó (dòng đang vẽ có vạch màu nhấn);
  - nút / tooltip ngắn lại (AGENTS.md mục 11).
- Bấm chọn khung tên mặt bằng → đổi tầng (`PlanSelectionWatcher`, có từ P2c-3) — giữ.
- Mini panel vẽ tường / cột… vẫn ghi tên tầng ở đầu panel.

## Toàn tool (cùng đợt)

- **Thanh cuộn mảnh** (style ngầm `ScrollBar` trong `Dark.xaml`):
  - rãnh trong suốt, không nút mũi tên;
  - con chạy bo 4 px, rê chuột 6 px, màu `Tpa.Border` → `Tpa.TextMuted`.
- **ComboBox tối** (`Tpa.ComboBox` có template riêng):
  - nền như ô nhập, viền mảnh cam khi rê / mở;
  - danh sách thẻ bo góc, mục đang chọn chữ cam;
  - giữ ô gõ được (`IsEditable`).

## Thử tay

F 539–549 (`docs/user-guide/test-autocad-2021.md`).
