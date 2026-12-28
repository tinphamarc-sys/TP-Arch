---
name: new-command
description: Thêm một lệnh AutoCAD TPA_* vào một module TP-Arch (logic Core + test, file lệnh, nút palette/ribbon, tài liệu). Dùng khi cài đặt một chức năng mới đã có spec, vd. Vẽ tường, Chèn cửa, Xuất khối lượng.
---

# Thêm lệnh TPA_* cho module

## 0. Điều kiện

- Có spec ở `docs/specs/<module>/<tinh-nang>.md` trạng thái "Đã duyệt". Chưa có → viết spec theo `docs/specs/_template.md`,
  trình người dùng duyệt, DỪNG ở đó.
- Đọc: CLAUDE.md của module, `docs/api-cheatsheet/commands-and-ui.md`, `transactions-and-locking.md`.

## 1. Logic thuần trước (Core + test)

Phần tính toán (hình học, khối lượng, đặt tên, kiểm tra) → `src/Core/TPArch.Core/...` hoặc `Domain/`, `Services/` thuần
của module. Viết test trong `tests/TPArch.Core.Tests` theo bảng "Ca kiểm thử" của spec. `dotnet test` phải xanh.

## 2. Tên lệnh

Thêm hằng vào `<Module>CommandNames.cs`: `public const string Draw = "TPA_WALL_DRAW";`

## 3. File lệnh — `Commands/<Ten>Command.cs`

```csharp
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Walls.Commands.DrawWallCommand))]

namespace TPArch.Module.Walls.Commands
{
    public sealed class DrawWallCommand
    {
        [CommandMethod(WallCommandNames.Draw, CommandFlags.Modal)]
        public void Execute()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null) return;
            Editor ed = doc.Editor;

            try
            {
                // 1. Hỏi input — kiểm tra PromptStatus, ESC = return êm
                // 2. Gọi service thuần để tính
                // 3. Ghi bản vẽ:
                doc.Database.Run(tr =>
                {
                    // tr.AppendToCurrentSpace(doc.Database, entity);
                    // EnvelopeStore.Write(tr, owner, serializer.Wrap(data));
                });
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage($"\nTP-Arch: lỗi {WallCommandNames.Draw} — {ex.Message}");
                // log chi tiết: lấy ITpaLogger từ module (lưu khi Initialize)
            }
        }
    }
}
```

Lệnh thao tác trên đối tượng chọn sẵn: thêm `CommandFlags.UsePickSet` và `ed.SelectImplied()`.

## 4. Nút giao diện (nếu spec yêu cầu)

- **Nút trên tab (AGENTS mục 9, spec `ui/icon-tabs.md`)**: thêm MỘT icon vào Core `ToolIcons` (nét mảnh, khung 20 × 20) và MỘT dòng `CommandButton(lệnh, nhóm, tên, icon, chữ ngắn)` vào `src/Core/TPArch.Core/Palette/CommandPlacements.cs`
  (icon = khóa của `ToolIcons`) — không viết XAML nút, không thêm nút chọn mặt bằng / cắt / đứng. Lệnh chỉ dùng trong mini panel / tự chạy → thêm vào `Elsewhere`. Chạy `dotnet test` (test
  `CommandPlacementsRepoTests` bắt lệnh thiếu chỗ).
- Palette (tab riêng của module): ViewModel nhận `ICommandSender` (truyền `host.Commands` khi tạo view trong `Initialize`), nút gọi
  `new RelayCommand(() => _commands.Send(WallCommandNames.Draw))`. Không mở transaction trong ViewModel.
- Ribbon: trong `Module.Initialize`:
  `host.AddRibbonButton(new RibbonButtonRegistration("Tường", "Vẽ tường", WallCommandNames.Draw, "tooltip"));`
- **Giao diện theo Quy chuẩn UI v2** (`docs/specs/ui/design-system.md`, AGENTS 23–28): nút dùng `Tpa.Button.Primary` (một mỗi nhóm) / `Tpa.Button` /
  `Tpa.IconButton` + ToolTip "Tên · gõ tắt"; lệnh đi qua `Run(...)` + `PrintWarnings` của module (đã tự báo lỗi / cảnh báo bằng thông báo nhỏ) và gọi
  `TPArch.UI.Feedback.Toasts.Success("Đã …")` khi xong việc làm đổi bản vẽ; lệnh lặp cả bản vẽ bọc `CadProgress`; bảng giữa màn hình dùng chân bảng
  `Tpa.Dialog.Footer`; danh sách có thể trống → `c:EmptyState`; thao tác khó đoán → `c:HintBar`. Soát bằng agent `ui-reviewer`.

## 5. Hoàn tất

- `dotnet test tests/TPArch.Core.Tests` xanh; `dotnet build TPArch.sln -p:AcadVersion=2025` và `-p:AcadVersion=2021` không lỗi.
- Cập nhật `docs/user-guide/` (một dòng lệnh + cách dùng) và đánh dấu spec "Đã làm".
- Đưa người dùng checklist test tay trong AutoCAD: chạy lệnh; ESC giữa chừng; `U` (undo) một lần hoàn tác cả lệnh;
  Enter lặp lại lệnh; lưu → đóng → mở lại file → sửa được.
- Gặp lỗi AutoCAD API mới → ghi "Bài học" vào `docs/api-cheatsheet/pitfalls.md`.
