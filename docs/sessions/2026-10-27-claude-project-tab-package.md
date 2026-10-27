# 2026-10-27 — Claude Code (web) — Tab Dự án gọn + Hồ sơ dự án .tpaproj + Về mặc định

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #27 merge), PR mới.

## Người dùng yêu cầu
- Ảnh tab Dự án: "Review, nâng cấp và điều chỉnh giao diện đẹp và tinh tế hơn, phần cos ±0.000 phải là Ghi chú, các thông tin nào không thuộc phần dự án thì bỏ ra.
  Thêm chức năng lưu lại toàn bộ thông tin của một dự án … máy khác load lại thì đủ thiết lập tool như máy kia; có thể có thêm nút đưa về trạng thái mặc định của tool."

## Đã làm
- Core:
  - `ProjectInfo.Note`; `tpa.project` schema 3 với migration `zeroElevation` → `note`;
  - `ProjectSettings.TitleBlock` (`TitleBlockSettings.Pick`);
  - `Persistence/ProjectPackage.cs` (hồ sơ `.tpaproj`: bản ghi NOD + thư viện cá nhân, chọn khóa / file an toàn, mô tả, tên gợi ý, khóa về mặc định);
  - test `ProjectPackageTests` — tổng 795 xanh.
- Abstractions: `ISettingsService.RaiseChanged`.
- Module Công trình:
  - tab Dự án làm lại: hai thẻ "Thông tin dự án" (nhãn trên ô, Ghi chú nhiều dòng) và "Hồ sơ dự án" (⤓ Lưu, ⤒ Nạp, ↺ Về mặc định);
  - `Commands/ProjectCommands.Package.cs` (`TPA_PROJECT_EXPORT / _IMPORT / _RESET`, tự sao lưu vào %AppData%\TPArch\Backups).
- Module Cài đặt: mục "7. Khung tên" (đơn vị thiết kế, người vẽ). Module Bộ bản vẽ: khung tên lấy từ ⚙ Tiêu chuẩn (trống → giá trị cũ của dự án).
- Tài liệu:
  - spec mới `docs/specs/project/project-package.md`, spec project README;
  - F 524–532, HANDOFF, plan (dòng HS);
  - CLAUDE.md module Công trình / Cài đặt.

## Người dùng đã chốt (trong chat)
- Ô cos ±0.000 → Ghi chú.
- Bỏ thông tin không thuộc dự án.
- Có hồ sơ dự án lưu / nạp và nút về mặc định.
- Mặc định khi code (ghi ở spec project-package):
  - đơn vị thiết kế / người vẽ sang ⚙ Tiêu chuẩn › Khung tên;
  - "về mặc định" = ⚙ Tiêu chuẩn + kịch bản bản vẽ, giữ dự án / tầng / lưới / kiểu / đối tượng;
  - hồ sơ kèm thư viện cá nhân;
  - luôn tự sao lưu trước khi nạp / về mặc định.

## Kiểm tra
- Test Core: xanh (795).
- Biên dịch thử module + UI + Infrastructure trên Linux: xanh.
- Build PR: chờ CI.
- Người dùng thử AutoCAD: chưa (F 524–532).

## Còn dở / việc tiếp theo
- Khung bản vẽ đã đặt chưa tự cập nhật ô THIẾT KẾ / NGƯỜI VẼ khi đổi ở ⚙ Tiêu chuẩn (áp khi đặt khung mới / ⟳ của module Bộ bản vẽ nếu có).
- Nạp hồ sơ không xóa bản ghi có trong bản vẽ mà hồ sơ không có (an toàn — giữ).
