# Bắt đầu với TP-Arch

## 0. Kích hoạt cấu hình Claude Code (một lần, ngay sau khi nhận khung repo)

```powershell
cd "D:\Vide code\TP-Arch"
powershell -ExecutionPolicy Bypass -File .\setup\install-claude-config.ps1
git init; git add .; git commit -m "P0: khung TP-Arch"
```

Script chép rules / skills / agents / hooks vào `.claude/` và CI vào `.github/`, rồi xóa thư mục tạm.

## 1. Cài đặt (một lần)

- Visual Studio 2022 (17.8+) với workload ".NET desktop development" — hoặc chỉ cần .NET 8 SDK nếu dùng dòng lệnh.
- Git.
- AutoCAD 2021–2026 (để chạy thử). Build KHÔNG cần AutoCAD: DLL tham chiếu lấy từ gói NuGet `AutoCAD.NET` đúng
  phiên bản (ADR-0008) → một máy build được cả 2021 / 2025 / 2026. Không có mạng: thêm `-p:TpaAcadRefs=Install`
  để lấy DLL từ thư mục cài AutoCAD.
- Claude Code chạy trên chính máy này.

Không cần cài ObjectARX SDK.
Không cần .NET Framework 4.8 Developer Pack: gói `Microsoft.NETFramework.ReferenceAssemblies` đã lo phần này.

## 2. Chọn phiên bản AutoCAD để build

Mặc định là 2025. Để đổi cố định trên máy của bạn, tạo file `AcadVersion.local.props` ở thư mục gốc (đã nằm trong .gitignore):

```xml
<Project>
  <PropertyGroup>
    <AcadVersion>2021</AcadVersion>
    <!-- Chỉ cần nếu AutoCAD không cài ở C:\Program Files\Autodesk\AutoCAD <năm>\ -->
    <!-- <AcadInstallDir>D:\Autodesk\AutoCAD 2021\</AcadInstallDir> -->
  </PropertyGroup>
</Project>
```

Hoặc truyền khi build: `dotnet build TPArch.sln -p:AcadVersion=2021`.

## 3. Build và test

```powershell
dotnet test tests/TPArch.Core.Tests     # phải xanh
./tools/build.ps1 -AcadVersion 2025      # hoặc 2021, 2026, all
```

Kết quả: `artifacts/bin/Debug/acad2025/TPArch.Plugin.dll` + các DLL module + `load.scr`.

## 4. Nạp vào AutoCAD

Lần đầu, thêm thư mục `artifacts\bin` vào Trusted Locations để AutoCAD không hỏi mỗi lần nạp:
`OPTIONS` → tab Files → Trusted Locations → Add → chọn `...\TP-Arch\artifacts\bin\...` (có thể thêm `\...` ở cuối để gồm thư mục con).

Sau đó:

```powershell
./tools/start-acad.ps1 -AcadVersion 2025
```

Script mở AutoCAD và tự chạy `load.scr` (NETLOAD). Hoặc nạp tay: gõ `NETLOAD` trong AutoCAD, chọn `TPArch.Plugin.dll`.

Kiểm tra: dòng lệnh hiện "TP-Arch 0.1.0 đã nạp 2 module"; gõ `TPA_PALETTE` → palette có tab "Shop Tường", "Cài đặt" và "Tổng quan";
ribbon có tab "TP-Arch"; gõ `TPA_DIAG` để xem thông tin môi trường.

Danh sách kiểm tra chi tiết từng chức năng: [user-guide/test-autocad-2021.md](user-guide/test-autocad-2021.md).

## 5. Debug

AutoCAD không gỡ DLL đã nạp: sửa code → **đóng AutoCAD** → build → mở lại.
Đặt breakpoint: mở AutoCAD bằng `start-acad.ps1`, rồi trong Visual Studio chọn Debug → Attach to Process → `acad.exe`
(chọn loại code "Managed (.NET Framework 4.x)" cho bản 2021, "Managed (.NET Core, .NET 5+)" cho 2025/2026).

Log: `%LocalAppData%\TP-Arch\logs\`.

## 6. Đóng gói

```powershell
./tools/build.ps1 -AcadVersion all -Configuration Release
./tools/pack-bundle.ps1
```

Kết quả `artifacts/bundle/TPArch.bundle` — chép vào `%AppData%\Autodesk\ApplicationPlugins\` để AutoCAD tự nạp khi khởi động.
