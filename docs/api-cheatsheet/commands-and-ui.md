# Lệnh, nhập liệu, palette, ribbon

## Lệnh

```csharp
[assembly: CommandClass(typeof(TPArch.Module.Walls.Commands.DrawWallCommand))]   // BẮT BUỘC, mỗi lớp lệnh một dòng

namespace TPArch.Module.Walls.Commands
{
    public sealed class DrawWallCommand
    {
        [CommandMethod(WallCommandNames.Draw, CommandFlags.Modal)]
        public void Execute() { /* hỏi input → gọi service → db.Run(...) */ }
    }
}
```

- Lệnh sửa đối tượng đã chọn sẵn: thêm `CommandFlags.UsePickSet`, đọc bằng `ed.SelectImplied()`.
- Tên lệnh: `TPA_` + chữ HOA, khai báo trong `<Module>CommandNames.cs`. Không trùng lệnh có sẵn (LINE, MOVE...).
- Bọc thân lệnh trong `try/catch`: ghi log + `ed.WriteMessage` thông báo tiếng Việt; không để exception thoát ra AutoCAD.
- Đổi biến hệ thống (OSMODE, CMDECHO...) → lưu giá trị cũ và trả lại trong `finally`.

## Nhập liệu — luôn kiểm tra Status

```csharp
var opts = new PromptPointOptions("\nĐiểm tiếp theo [Enter = kết thúc / C = khép kín]: ") { AllowNone = true };
opts.Keywords.Add("C");
PromptPointResult r = ed.GetPoint(opts);
switch (r.Status)
{
    case PromptStatus.OK: /* r.Value */ break;
    case PromptStatus.Keyword: /* r.StringResult == "C" */ break;
    case PromptStatus.None: /* Enter */ break;
    default: return;   // Cancel (ESC) hoặc Error
}
```

`GetDistance`, `GetInteger`, `GetKeywords`, `GetEntity` (+ `AddAllowedClass`), `GetSelection` theo cùng mẫu.

Từ khóa MỘT CHỮ như AutoCAD (R của FILLET), tên tiếng Việt (AGENTS.md mục 21). Để AutoCAD TỰ ghép danh sách cuối lời nhắc — viết tay "[R bán kính · …]" trong
lời nhắc thì dòng lệnh chỉ làm sáng chữ đầu, các chữ khác không bấm được (người dùng báo 28/10):

```csharp
var ask = new PromptPointOptions("\nBán kính 0 — chọn tường thứ nhất hoặc") { AllowNone = true, AppendKeywordsToMessage = true };
ask.Keywords.AddKey("Size", "R", "Bán kính");     // TPArch.Cad.AutoCAD.PromptKeywords: global, chữ tắt (người dùng gõ), tên → "[R Bán kính/M Nhiều góc]:"
ask.Keywords.AddKey("Multiple", "M", "Nhiều góc");
// KHÔNG dùng Keywords.Add(…, "Bán kính (R)"): bấm mục trong menu Dynamic Input, AutoCAD gửi PHẦN ĐẦU tên hiện (chữ / số ASCII liền nhau)
// → "Bán kính (R)" gửi "B" (sai), "(R) Bán kính" gửi "" (= Enter, chọn mặc định), "R Bán kính" gửi "R" (đúng). Đo 28/11 trong AutoCAD 2021.
// r.Status == Keyword → r.StringResult là tên GLOBAL ("Size" / "Multiple")
```

## Palette (TP-Arch đã dựng sẵn trong Host)

- Module chỉ cần `host.AddPaletteTab(new PaletteTabRegistration("Tên tab", () => new MyView(), order))`.
- View là WPF `UserControl`, merge theme: `pack://application:,,,/TPArch.UI;component/Themes/Dark.xaml`.
- **Nút trên palette chỉ gọi lệnh**: ViewModel nhận `ICommandSender` (module truyền `host.Commands` khi tạo view),
  nút làm `_commands.Send(WallCommandNames.Draw)`. Không mở transaction trong ViewModel.
  Lý do: lệnh có UNDO đúng nhóm, hỏi điểm được, Enter để lặp lại; ViewModel test được bằng ICommandSender giả.
- Palette cần hiển thị dữ liệu bản vẽ (vd. tường đang chọn): đọc trong sự kiện bằng `doc.RunLocked(...)` chỉ ĐỌC, cập nhật ViewModel.
- PaletteSet có GUID cố định (`PaletteHost`) để AutoCAD nhớ vị trí dock — không đổi GUID.
- Lỗi binding WPF bị AutoCAD nuốt im lặng: khi debug xem cửa sổ Output của Visual Studio.

## Thanh trạng thái AutoCAD (ô tầng đang vẽ — 27/10, chưa kiểm chứng trên máy: F 543–544)

- `var pane = new Pane { Style = PaneStyles.Normal | PaneStyles.PopUp, Text = "…", ToolTipText = "…" }; Application.StatusBar.Panes.Add(pane);`
  đổi chữ xong gọi `Application.StatusBar.Update()`. Gắn ở `Application.Idle` đầu tiên (lúc NETLOAD sớm thanh trạng thái có thể chưa có).
- Bấm: `pane.MouseDown += (s, e) => …` → menu WinForms `ContextMenuStrip.Show(Cursor.Position)` (gói AutoCAD.NET 2025 không cho `Pane` gọi
  `DisplayContextMenu`). Gỡ: `Panes.Remove(pane)` trong `Terminate`.
- Theo dõi tâm màn hình: `Application.Idle` + hạn tần suất (Environment.TickCount), đọc `VIEWCTR` (toạ độ UCS → nhân
  `ed.CurrentUserCoordinateSystem` ra WCS), bỏ qua khi `doc.CommandInProgress` khác rỗng / `TILEMODE` ≠ 1 (`LevelViewFollower`).

## Phím trong lệnh, gõ tắt, hình tạm (27/10, chưa kiểm chứng trên máy: F 550–566)

- Gõ tắt lệnh: ghi khối riêng ở CUỐI acad.pgp (`HostApplicationServices.Current.FindFile("acad.pgp", …)`), đọc / ghi bằng Latin-1 để giữ nguyên
  byte phần của AutoCAD, rồi `Application.SetSystemVariable("RE-INIT", 16)` để nạp lại (`ToolShortcuts`). Không dùng sự kiện `UnknownCommand` (AutoCAD
  vẫn in "Unknown command").
- Phím một chạm trong lệnh: `Application.PreTranslateMessage`, WM_KEYDOWN → `e.Handled = true` (KeyHook). Không chặn Space (= Enter của AutoCAD).
  Cần thoát lượt `ed.Drag(jig)` để hỏi tiếp → `doc.SendStringToExecute("_TuKhoa ", true, false, false)` (jig nhận như từ khóa người dùng gõ).
- Vẽ lại hình tạm ngay sau phím: dịch con trỏ 1 điểm ảnh rồi trả lại (`CursorNudge`) → PointMonitor / jig được gọi lại.
- Hình tạm nhẹ khi rê: vẽ thẳng trong `PointMonitor` bằng `e.Context.DrawContext.Geometry.WorldLine` (tự xóa ở lần rê sau) — không thêm / xóa hàng trăm
  transient. `Drawable` tự viết cần hàm dựng `(IntPtr, bool)` + `SubViewportDrawLogicalFlags` — chưa dùng (chưa kiểm chứng).
- Ô gõ số trong lệnh: cửa sổ WPF `Application.ShowModalWindow(owner, window, false)` (false = không để AutoCAD khôi phục vị trí đã nhớ), đặt chỗ ở `Loaded` + `ContentRendered` (đổi pixel → DIP bằng `CompositionTarget.TransformFromDevice`);
  điểm màn hình của một điểm WCS = vị trí con trỏ + (`ed.PointToScreen(điểm)` − `ed.PointToScreen(con trỏ)`).

## Ribbon (Host dựng sẵn tab "TP-Arch")

- Module: `host.AddRibbonButton(new RibbonButtonRegistration("Tường", "Vẽ tường", WallCommandNames.Draw, "tooltip"))`.
- Host dựng ở `Application.Idle` đầu tiên và dựng lại khi đổi workspace (WSCURRENT).

## Grip kiểu bấm, chọn một lần (23/12 — build 2021 + 2025; hành vi trên màn hình chưa kiểm: F 2125–2144)

- Thêm nút grip vào đối tượng có sẵn: `GripOverrule` trên `BlockReference`, `GetGripPoints(entity, GripDataCollection, …)` gọi `base` rồi `grips.Add(new MyGrip { GripPoint = … })`. Lớp con `GripData` đặt `TriggerGrip = true`,
  `OnHotGrip` gửi lệnh rồi trả `GripHotToWarm`. `MoveGripPointsAt` phải lọc grip của mình ra trước khi gọi `base`.
- `PromptSelectionOptions.SingleOnly` = một lần bấm / một khung là xong. Bấm trượt và Enter đều trả `PromptStatus.Error`: phân biệt bằng biến `ERRNO` (7 = trượt, 52 = Enter).

## Gọi lệnh khác từ code

`CommandInvoker.Send("TPA_...")` = `SendStringToExecute` (bất đồng bộ: lệnh chạy SAU khi hàm hiện tại kết thúc).
Không dùng `SendStringToExecute` để vẽ hình — vẽ bằng API (nhanh, không phụ thuộc OSNAP / Dynamic Input).

## Sáng nổi đối tượng đang sửa (28/11, AI thử trong AutoCAD 2021 — F 1118–1120, lượt 3: F 1128–1133)

- Lượt 3 (nhẹ nhất — yêu cầu tối thượng): KHÔNG còn polyline dày / bung block như các dòng dưới — mỗi đối tượng → đường bao (đoạn / polyline thẳng: chính nó; còn lại: khung bao, block
  xoay theo khung trong định nghĩa ≤ 200 đối tượng) → `GlowRules.Dash` (8 / 5 điểm ảnh, ≤ 120 nét / đường, ≤ 1500 nét / lần) → `Line` hình tạm màu 30 `DirectTopmost`.

- `SelectionGlow.Refresh(doc, có panel)`: chép đối tượng (`Clone` + `TransformBy` khi nằm trong block), đoạn / cung / tròn → `Polyline` có `ConstantWidth` = VIEWSIZE / SCREENSIZE.Y × 5 điểm ảnh
  (toạ độ OCS: `Matrix3d.WorldToPlane(normal)`), block / dim bung bằng `Explode` (block cấp ngoài bị XCLIP → khung bao), hatch bỏ; màu 30, `LinetypeId = db.ContinuousLinetype`,
  `TransientDrawingMode.DirectTopmost` (DirectShortTerm bị hiệu ứng chọn của AutoCAD đè — nét đang chọn không thấy cam), rồi `Core.Application.UpdateScreen()`.
- Hẹn `Application.Idle` từ TRONG lúc rảnh của bộ khác (panel vừa hiện) → Idle chỉ phát lại khi có thông điệp mới → `PostMessage(MainWindow, WM_NULL)` sau khi hẹn.
- Khung vẽ: `doc.ViewChanged` (phóng / dời) → dựng lại cho đúng bề dày điểm ảnh; `CommandWillStart` → xóa (không vướng MOVE / grip), `CommandEnded` → hiện lại.
