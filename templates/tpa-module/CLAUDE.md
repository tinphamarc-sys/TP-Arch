# Module TPA_DISPLAY_NAME (TPArch.Module.Sample)

Mục tiêu: (một câu — điền khi tạo module)
Tên lệnh: `SampleCommandNames.cs` (tiền tố `TPA_TPACMD_`). Specs: `docs/specs/tpa_module_id/`.

## Trạng thái

- Khung module đã tạo bằng template `tpa-module`.

## Cấu trúc

```
Domain/      kiểu dữ liệu [DataContract] — KHÔNG dùng AutoCAD
Services/    tính toán + vẽ ra bản vẽ (qua TPArch.Cad.AutoCAD)
Commands/    mỗi lệnh TPA_* một file, mỏng
ViewModels/  nhận ICommandSender (host.Commands) để nút gọi lệnh
Views/       XAML, merge theme TPArch.UI
```

Logic dùng chung được cho module khác → đặt ở `src/Core/TPArch.Core` + test.
