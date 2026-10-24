# ADR-0008: DLL tham chiếu AutoCAD từ NuGet, GitHub Actions phát hành bản cài

Trạng thái: Đã chốt (2026-10-24) — thay thế phần "tham chiếu DLL từ thư mục cài AutoCAD" của ADR-0003

## Bối cảnh

ADR-0003 lấy DLL tham chiếu (`accoremgd`, `acdbmgd`, `acmgd`, `AcWindows`, `AdWindows`) từ thư mục cài AutoCAD. Hệ quả:
chỉ build được trên máy có cài đúng phiên bản AutoCAD → muốn dùng TP-Arch ở máy khác phải tải mã nguồn, cài .NET SDK và
build tại chỗ (`CAI-DAT-TP-ARCH.bat`); máy dev thiếu AutoCAD 2026 thì không build được bản 2026; CI không build được plugin.

Autodesk phát hành chính thức gói NuGet `AutoCAD.NET` (kéo theo `AutoCAD.NET.Core`, `AutoCAD.NET.Model`) chứa đúng các
DLL tham chiếu này, theo từng phiên bản AutoCAD.

## Quyết định

- `build/AutoCAD.props`: thuộc tính `TpaAcadRefs` = `NuGet` (mặc định) | `Install` (DLL thư mục cài, như ADR-0003).
- Gói NuGet chỉ dùng lúc biên dịch: `ExcludeAssets="runtime"` + `PrivateAssets="all"` → không DLL AutoCAD nào bị chép ra
  output / `.bundle` (giữ nguyên tinh thần `Private=false` của ADR-0003, không mâu thuẫn ADR-0004).
- Phiên bản (`Directory.Packages.props`, theo `AcadVersion`) = phiên bản THẤP NHẤT mỗi nhóm:
  2021 → 24.0.0 (net48, chạy 2021–2024), 2025 → AutoCAD.NET 25.0.1 + Core / Model 25.0.0, 2026 → 25.1.0.
  (`AutoCAD.NET` 25.0.0 phụ thuộc `AutoCAD.NET.Core 25.0.0-V058` không có trên nuget.org → dùng 25.0.1.)
- `.github/workflows/release.yml` (máy Windows của GitHub): test Core → `tools/pack-release.ps1` build Release cả 3 bản →
  `TPArch-<phiên bản>.zip` (TPArch.bundle + `CAI-DAT.bat` / `GO-CAI-DAT.bat` / `HUONG-DAN.txt` từ `deploy/installer/`)
  → đăng lên GitHub Releases. Chạy khi đẩy tag `v*` hoặc bấm tay (Run workflow, nhập phiên bản); pull request chỉ
  build thử (không đăng).
- `deploy/installer/cai-dat.ps1`: chép `TPArch.bundle` vào `%AppData%\Autodesk\ApplicationPlugins` (không cần admin),
  `Unblock-File` mọi file (DLL tải từ Internet mang dấu Zone → .NET Framework của AutoCAD 2021–2024 từ chối nạp).

## Hệ quả

- Build không cần cài AutoCAD; lần build đầu cần mạng tới nuget.org. Không có mạng: `-p:TpaAcadRefs=Install`.
- Máy người dùng chỉ cần AutoCAD 2021–2026: tải zip ở Releases → giải nén → `CAI-DAT.bat`. Repo Private → người tải phải
  đăng nhập GitHub và có quyền đọc repo.
- `AppVersion` trong `.bundle` = phiên bản phát hành (`pack-bundle.ps1 -Version`); `ProductCode` giữ nguyên.
- AutoCAD 2027 (gói 26.x) cần thêm nhánh `AcadVersion` riêng + `Components` mới trong `PackageContents.xml` — chưa làm.
