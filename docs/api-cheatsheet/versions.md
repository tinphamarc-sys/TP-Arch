# Phiên bản AutoCAD ↔ .NET

| AutoCAD | Mã release | .NET | `AcadVersion` TP-Arch | `.bundle` SeriesMin–Max |
| --- | --- | --- | --- | --- |
| 2021 | R24.0 | .NET Framework 4.8 | 2021 | R24.0 – R24.3 |
| 2022 | R24.1 | .NET Framework 4.8 | (dùng bản 2021) | |
| 2023 | R24.2 | .NET Framework 4.8 | (dùng bản 2021) | |
| 2024 | R24.3 | .NET Framework 4.8 | (dùng bản 2021) | |
| 2025 | R25.0 | .NET 8 | 2025 | R25.0 |
| 2026 | R25.1 | .NET 8 | 2026 | R25.1 |

- DLL `net48` không bao giờ nạp được vào 2025+, và ngược lại. Phải phát hành nhiều bản build.
- Bản `net48` build theo DLL của **2021** → chạy được 2021–2024. Build theo 2024 thì có thể gọi nhầm hàm 2021 chưa có.
- 2025 và 2026 cùng .NET 8 nhưng vẫn build riêng, để một thay đổi phiên bản DLL của AutoCAD không làm hỏng cả hai.
- Phiên bản AutoCAD mới hơn 2026: kiểm tra lại mã release và runtime .NET trước khi thêm vào bảng này.

## Code riêng theo phiên bản

```csharp
#if ACAD2021
    // chỉ cho AutoCAD 2021–2024 (net48)
#elif ACAD2025 || ACAD2026
    // .NET 8
#endif

#if NET8_0_OR_GREATER
    // API chỉ có trên .NET 8
#endif
```

## Khác biệt .NET Framework 4.8 → .NET 8 cần nhớ

- `Marshal.GetActiveObject` không còn trên .NET 8 → xem [excel-com.md](excel-com.md).
- Thư viện chỉ build cho .NET Framework không nạp được trong bản .NET 8.
- Một số API AppDomain (`AppDomain.CreateDomain`, `SetupInformation`) không dùng được trên .NET 8.

## Kiểm tra DLL build ra

- Bản net8 có kèm `*.deps.json` / `*.runtimeconfig.json`; bản net48 thì không.
- Thư mục output KHÔNG được chứa `acmgd.dll`, `acdbmgd.dll`, `accoremgd.dll`, `AcWindows.dll`, `AdWindows.dll`
  (nếu có → `Private=false` không hiệu lực → NETLOAD lỗi xung đột phiên bản).
