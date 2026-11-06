---
name: new-module
description: Tạo một module TP-Arch mới (vd. Cửa, Cột, Dầm, Sàn) từ template tpa-module, thêm vào solution, tạo thư mục spec. Dùng khi người dùng muốn bắt đầu một công cụ / module mới trong bộ TP-Arch.
---

# Tạo module TP-Arch mới

Module = một DLL `TPArch.Module.<Ten>.dll`. Host tự tìm và nạp — **KHÔNG sửa Host**.

## 1. Chốt thông tin (hỏi người dùng nếu thiếu)

| Thông tin | Ví dụ | Quy ước |
| --- | --- | --- |
| Tên (tiếng Anh, PascalCase, số nhiều) | `Doors` | dùng cho project, namespace |
| Tên hiển thị (tiếng Việt) | `Cửa & vách kính` | tên tab palette |
| Mã module | `doors` | chữ thường |
| Phần giữa tên lệnh | `DOOR` | lệnh sẽ là `TPA_DOOR_...` |
| Thứ tự tab | `20` | Walls = 10; tăng dần 10 |

Kiểm tra phạm vi: module phải thuộc chuyên ngành kiến trúc (không làm thép / tính toán kết cấu — xem CLAUDE.md).

## 2. Cài template (một lần, hoặc sau khi sửa template)

```powershell
dotnet new uninstall ./templates/tpa-module 2>$null
dotnet new install ./templates/tpa-module
```

## 3. Sinh module

```powershell
dotnet new tpa-module -n Doors -o src/Modules/TPArch.Module.Doors `
  --display "Cửa & vách kính" --moduleid doors --cmd DOOR --order 20
dotnet sln TPArch.sln add src/Modules/TPArch.Module.Doors/TPArch.Module.Doors.csproj --solution-folder Modules
```

Kiểm tra sau khi sinh: không còn chuỗi `Sample`, `TPA_DISPLAY_NAME`, `tpa_module_id`, `TPACMD`, `TPA_ORDER_VALUE`
trong thư mục mới (`Select-String`). Nếu còn → sửa tay.

## 4. Tài liệu đi kèm

- Điền mục tiêu module vào `src/Modules/TPArch.Module.<Ten>/CLAUDE.md`.
- Tạo `docs/specs/<moduleid>/README.md` liệt kê các spec dự kiến (theo mẫu `docs/specs/walls/README.md`).
- Nếu module cần gói NuGet mới → viết ADR trước (ADR-0004).

## 5. Kiểm tra

```powershell
dotnet test tests/TPArch.Core.Tests
dotnet build TPArch.sln -p:AcadVersion=2025
```

Trong `artifacts/bin/Debug/acad2025/` phải có `TPArch.Module.<Ten>.dll`.
Nhờ người dùng mở AutoCAD (`./tools/start-acad.ps1`): palette có tab mới; `TPA_DIAG` liệt kê module.

Giao diện tab theo Quy chuẩn UI v2 (`docs/specs/ui/design-system.md`): template `Views/SamplePaletteView.xaml` đã đúng mẫu (không tự vẽ tiêu đề, HintBar,
`Tpa.Section`); đăng ký tab bằng `PaletteTabRegistration` (mã `PaletteTabIds`, icon `ShellIcons`). Soát bằng agent `ui-reviewer` trước khi commit.

## 6. Bước tiếp theo

Thêm chức năng bằng skill `new-command`, mỗi chức năng một spec trong `docs/specs/<moduleid>/`.
