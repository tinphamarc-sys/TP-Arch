# Kiến trúc TP-Arch

```
              ┌──────────────────────────────────────────────┐
              │ Host · TPArch.Plugin                         │  nạp module, palette, ribbon, TPA_DIAG
              └──────────────────────┬───────────────────────┘
              ┌──────────────────────┴───────────────────────┐
              │ Modules · TPArch.Module.*  (Walls, Doors...) │  cùng một khuôn
              └───────┬──────────────────┬──────────────┬────┘
        ┌─────────────┴──┐   ┌───────────┴────┐   ┌─────┴──────────────┐
        │ TPArch.UI      │   │ Infrastructure │   │ TPArch.Cad.AutoCAD │──► AutoCAD API
        │ theme, MVVM    │   │ Excel, Std JSON│   │ (duy nhất gọi API) │
        └───────┬────────┘   └───────┬────────┘   └─────────┬──────────┘
        ┌───────┴────────────────────┴──────────────────────┴──┐
        │ TPArch.Core + Abstractions — không tham chiếu AutoCAD │  test bằng xUnit
        └───────────────────────────────────────────────────────┘
```

(Infrastructure — Excel, Standards — sẽ được thêm ở P1/P3; P0 chưa có.)

## Luồng dữ liệu của một đối tượng (ví dụ tường)

1. Lệnh `TPA_WALL_DRAW` (Commands) hỏi điểm → tạo `Wall` (Domain, thuần C#).
2. Service tính hình học (mép, mối nối, hatch boundary) bằng `TPArch.Core.Geometry` — test được ngoài AutoCAD.
3. `WallRenderer` (qua Cad adapter) vẽ nét/hatch/tag vào bản vẽ.
4. `EnvelopeSerializer<Wall>` + `EnvelopeStore` lưu JSON có `schemaVersion` vào XRecord của đối tượng.
5. Sửa = đọc JSON → đổi → vẽ lại. Khối lượng, 3D, Excel đều tính lại từ JSON.

## Nạp module

`PluginApp.Initialize` → `ModuleLoader` quét `TPArch.Module.*.dll` cạnh `TPArch.Plugin.dll`:
`ExtensionLoader.Load` (AutoCAD đăng ký `[CommandMethod]` của module) → tạo các lớp `ITpaModule` → `Initialize(host)`.
Module đăng ký tab palette (`AddPaletteTab`) và nút ribbon (`AddRibbonButton`). Một module lỗi không làm hỏng module khác.

## Build theo phiên bản AutoCAD (ADR-0003)

Thuộc tính `AcadVersion` (2021 | 2025 | 2026) quyết định target framework và thư mục DLL AutoCAD để tham chiếu.
Mọi project chạy trong AutoCAD build ra chung `artifacts/bin/<cấu hình>/acad<năm>/` = nội dung của `.bundle`.
