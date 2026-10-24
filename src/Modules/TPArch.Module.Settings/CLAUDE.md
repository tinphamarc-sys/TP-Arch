# Module Cài đặt (TPArch.Module.Settings) — tab "Cài đặt"

Ảnh mẫu: `docs/reference/sxcad-ui/05-cai-dat.png`. Specs: `docs/specs/settings/`. Quyết định: ADR-0005.

## Vai trò

- Nạp ĐẦU TIÊN (`Order = 1`): đọc `standards/*.json` → tạo `SettingsService` → `host.RegisterService<ISettingsService>()`.
  Module khác lấy cài đặt bằng `host.GetService<ISettingsService>()?.GetCurrent()` — không đọc JSON / NOD trực tiếp.
- Tab "Cài đặt" (`TabOrder = 90`, cuối palette).

## Luồng lưu (rule: nút chỉ gọi lệnh)

Tab sửa bản nháp → bấm Lưu → ViewModel kiểm tra (`SettingsValidator`) → `service.Pending = bản nháp` →
gửi `TPA_SETTINGS_SAVE` → lệnh ghi NOD `TPA_SETTINGS` + tạo / cập nhật màu layer → `service.RaiseChanged()` → tab nạp lại.

## Vị trí code

| Việc | Ở đâu |
| --- | --- |
| Kiểu dữ liệu, quy tắc tính, kiểm tra hợp lệ, đọc JSON | `src/Core/TPArch.Core/Settings/` (có test) |
| Đọc file standards, đọc / ghi NOD, SettingsService | `src/Infrastructure/TPArch.Standards/` |
| Lệnh | `Commands/SettingsCommands.cs` |
| Giao diện | `ViewModels/`, `Views/` |
| Hộp chọn màu / danh sách hatch của AutoCAD | `Services/` (sau interface `IColorPicker`, `IHatchPicker`; bảng chọn + ảnh xem trước hatch dùng chung ở `TPArch.UI/Hatching`) |

## Thêm một mục cài đặt mới

1. Thêm trường vào `ProjectSettings` (+ `[DataMember]`, mặc định trong `SetDefaults`) — thêm trường có mặc định thì KHÔNG tăng version.
2. Thêm vào file `standards/*.json` tương ứng + `StandardsParser` nếu là file mới.
3. Kiểm tra hợp lệ trong `SettingsValidator` + test.
4. Hiện trên tab: property trong `SettingsViewModel` (đọc trong `Reload`, ghi trong `BuildSettings`) + XAML.
