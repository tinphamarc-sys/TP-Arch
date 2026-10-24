# ADR-0001: Plugin AutoCAD .NET dạng module, 5 lớp

Trạng thái: Đã chốt (2026-10-18)

## Bối cảnh

TP-Arch cần tái tạo palette Shop Tường (sxCAD) và mở rộng thành bộ công cụ kiến trúc nhiều module.
Phát triển chủ yếu bằng vibe code với Claude Code, nên code phải test được nhanh mà không cần mở AutoCAD.

## Quyết định

- Viết bằng C# trên AutoCAD .NET API (không dùng LISP, không dùng ObjectARX C++ / custom entity).
- 5 lớp: Core + Abstractions (không AutoCAD) → Cad adapter (duy nhất gọi API) → UI → Modules → Host.
- Host tìm module lúc chạy (`TPArch.Module.*.dll`), module cắm vào qua `ITpaModule`.
- Nút giao diện chỉ gọi lệnh `TPA_*`; thay đổi bản vẽ luôn xảy ra trong command context.

## Hệ quả

- Không có custom entity: người không cài TP-Arch vẫn mở file thấy đủ hình (block ẩn danh + nét thường).
- Cần AutoCAD bản đầy đủ — AutoCAD LT không chạy plugin .NET.
- Logic thuần trong Core test bằng xUnit trong vài giây; mỗi lần đổi code chạy trong AutoCAD phải khởi động lại AutoCAD.
