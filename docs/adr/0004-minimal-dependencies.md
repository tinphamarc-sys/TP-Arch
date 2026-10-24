# ADR-0004: Tối thiểu thư viện ngoài

Trạng thái: Đã chốt (2026-10-18) — thay thế danh sách thư viện trong kế hoạch ban đầu

## Bối cảnh

Plugin chạy chung tiến trình với AutoCAD và các plugin khác. Plugin không có file `.config` riêng nên không dùng được
binding redirect; hai plugin nạp hai phiên bản khác nhau của cùng một DLL (System.Memory, Newtonsoft.Json...) là lỗi
kinh điển, khó tái hiện trên máy dev.

## Quyết định

- Không dùng DI container (`Microsoft.Extensions.*`): `TpaHost` là composition root tự viết.
- Không dùng CommunityToolkit.Mvvm (trên net48 kéo theo System.Memory, System.Runtime.CompilerServices.Unsafe...):
  `TPArch.UI.Mvvm.ObservableObject` + `RelayCommand` tự viết (~60 dòng).
- Serilog **2.12** + Serilog.Sinks.File 5.0: không kéo DLL phụ thuộc trên net48.
- `AssemblyResolver` của Host chỉ trả DLL nằm trong thư mục TP-Arch, không can thiệp DLL của AutoCAD / plugin khác.
- Thư viện dự kiến sau này, mỗi cái cần ADR riêng trước khi thêm:
  - ClosedXML (P3, xuất Excel) — kéo theo DocumentFormat.OpenXml và vài DLL; cân nhắc so với ghi OpenXML trực tiếp.
  - NetTopologySuite (P2, boolean đa giác) — chỉ thêm nếu hình học tự viết trong Core không đủ.

## Hệ quả

- Thêm gói vào `Directory.Packages.props` = phải viết ADR, kiểm tra DLL phụ thuộc trên cả net48 và net8.
