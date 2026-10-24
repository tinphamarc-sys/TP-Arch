# ADR-0003: Build theo AcadVersion

Trạng thái: Đã chốt (2026-10-18)

## Bối cảnh

AutoCAD 2021–2024 chạy .NET Framework 4.8; AutoCAD 2025–2026 chạy .NET 8. DLL của hai thế hệ không dùng chéo được.
Build theo DLL của AutoCAD 2024 có thể vô tình dùng hàm mà 2021–2023 chưa có → lỗi `MissingMethodException` trên máy 2021.

## Quyết định

- Một thuộc tính MSBuild `AcadVersion` (2021 | 2025 | 2026), mặc định 2025, đặt qua `-p:AcadVersion=` hoặc file
  `AcadVersion.local.props`. Không dùng Configurations kiểu `ACAD2024` (tránh ma trận cấu hình trong .sln), không dùng
  `TargetFrameworks` số nhiều.
- `build/AutoCAD.props`: 2021 → `net48`, 2025/2026 → `net8.0-windows`; `UseWPF`, `UseWindowsForms`, `PlatformTarget x64`;
  hằng `ACAD2021` / `ACAD2025` / `ACAD2026` cho code riêng phiên bản.
- Tham chiếu DLL (`accoremgd`, `acdbmgd`, `acmgd`, `AcWindows`, `AdWindows`) từ thư mục cài AutoCAD của **đúng phiên bản**,
  `Private=false`. Bản net48 build theo AutoCAD **2021** (phiên bản thấp nhất hỗ trợ) nên chạy được 2021–2024.
- `obj/acad<năm>/` tách theo phiên bản; output chung `artifacts/bin/<cấu hình>/acad<năm>/`.

## Hệ quả

- Máy build phải cài AutoCAD tương ứng (hoặc trỏ `AcadInstallDir` tới thư mục `inc` của ObjectARX SDK cùng phiên bản).
- CI (không có AutoCAD) chỉ build + test Core; phần chạy trong AutoCAD build trên máy dev.
- `.bundle`: Components 2021 dùng SeriesMin R24.0 – SeriesMax R24.3; 2025 = R25.0; 2026 = R25.1.
