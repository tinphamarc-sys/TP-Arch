# 2026-12-16 — Claude Code (Opus 5.5) — Thư mục TP Arch + tab Thiết lập + bộ tiêu chuẩn chung

Nhánh / PR: `claude/thu-muc-tp-arch` (link PR trong HANDOFF / mô tả PR)

## Người dùng yêu cầu
- "đổi tên nút bánh răng thành tên Thiết lập, trong này sẽ có nơi hiệu chỉnh đường dẫn chứa folder tổng thể tool TP Arch của người dùng … thư mục này như 1 bộ lưu cá nhân
  … lưu trên google drive hoặc chỉ cần copy cả folder này qua máy khác có tool, vào thiết lập dẫn vào folder là tool có thể nhận dữ liệu, thư viện bên trong".
- "khi tôi bấm vào icon lưu thì các thông tin trên tab tiêu chuẩn sẽ được lưu lại vào thư mục, thêm một nút cạnh nút lưu là nút load, để có thể load các bộ tiêu chuẩn khác".
- Trước đó cùng phiên: soát giao diện mini panel tường (PR #119), sửa xung đột PR #117 / #118 / #119.

## Đã làm
- Core: `Persistence/TpaFolder` (gốc thư mục, `tparch.json`, chép không xóa, `HasData`, `CountFiles`), `TpaFolderLayout` (tên nhánh có dấu), `Settings/StandardsSets`
  (đọc / ghi / dấu nội dung bộ), `Settings/StandardsLibrary` (danh sách, đổi tên, tên trùng "A (2)"). Test mới `StandardsLibraryTests`, `TpaFolderTests`, `StandardsSetsTests`.
- Mọi kho cá nhân (ui.json, state.json, commands.json, phím tắt, thư viện cửa / đồ / ký hiệu / lưới / cao độ / template / preset triển khai) đọc qua `TpaFolder`.
- `SettingsService` (Standards): bộ chung theo thư mục, đệm + kiểm ngày sửa ≤ 2 s, `IStandardsSets` cho VM; `DrawingSettingsStore` dấu `TPA_STANDARDS_STAMP`.
- Lệnh: `TPA_SETTINGS_SAVE` ghi đè bộ / lưu mới, `TPA_SETTINGS_LOAD`, `TPA_SETTINGS_SYNC` (lệnh theo sau); bỏ `TPA_SETTINGS_RESET` (Gốc = nạp nháp). `StandardsSyncWatcher`
  chỉ chạy sau lệnh TP-Arch đã đổi bản vẽ (`EditSync.LastCommandChanged`), đọc dấu lúc rảnh, gửi bằng `EditSync.SendFollowUp`.
- Tab ⚙ Tiêu chuẩn: icon Gốc / Nạp / Lưu; thẻ "Bộ tiêu chuẩn" ngay trên tab (dùng / lưu mới / đổi tên tại chỗ / xóa vào Thùng rác). `StandardsSetsViewModel`, icon `Tpa.Icon.Rename`,
  behavior `FocusWhenVisible`.
- Tab bánh răng → "Thiết lập" (Host `HomeView`): khối Thư mục TP Arch (đường dẫn, 📁, ↗, tóm tắt số mẫu, thẻ hỏi chép khi thư mục trống, dòng đỏ khi không mở được) +
  khối Phiên bản. Bảng thư viện cửa bỏ nút đổi thư mục.
- `SymbolTables.EnsureLayer` chỉ mở ghi khi layer khác thật (áp bộ nhanh, ít bước UNDO). Template / gói dự án có nhóm ⚙ → `SaveShared` vào bộ chung. `RecycleBin` dùng chung.
- Tài liệu: ADR-0031, spec `settings/tp-arch-folder.md`, AGENTS mục 22, glossary, CHANGELOG, F 1826–1838, plan UI7, HANDOFF.

## Người dùng đã chốt (trong chat)
- 9 câu (ghi ở spec `docs/specs/settings/tp-arch-folder.md` bảng quyết định + ADR-0031): 3 nhánh tên có dấu; chép hết dữ liệu cũ, không xóa; mặc định `Documents\TP Arch`,
  thư mục có dữ liệu dùng luôn, trống thì hỏi chép; MỘT bộ tiêu chuẩn chung, không lưu riêng từng dự án; bỏ qua tiêu chuẩn cũ trong bản vẽ; 💾 ghi đè bộ đang dùng, 📂 danh
  sách bộ, không hiện "Bộ: …"; bản vẽ đang mở cập nhật ngay, bản khác ở lần đầu tool vẽ; tab Thiết lập Thư mục trên / Phiên bản dưới; mọi thiết lập cá nhân theo thư mục.

## Kiểm tra
- Test Core: xanh (2452). Build 2021 + 2025: xanh. Người dùng thử AutoCAD: CHƯA — AutoCAD của người dùng đang mở và chạy thử sẽ chép dữ liệu thật sang `Documents`
  nên AI không thử; F 1826–1838.

## Còn dở / việc tiếp theo
- Chờ người dùng thử F 1826–1838.
- Giới hạn đã biết (spec mục Tiêu chuẩn): Ctrl+Z sau Lưu / Nạp chỉ lùi bản vẽ; theme / chỗ palette theo thư mục mới sau khi mở lại AutoCAD; chép chưa có tiến trình; gói
  chia sẻ dự án vẫn mang `TPA_SETTINGS`.
- Thư viện các công cụ khác (người dùng sẽ làm tiếp) đặt vào `Thư viện\<công cụ>` qua `TpaFolderLayout`.
- Đề xuất CHANGELOG dạng mảnh (tránh xung đột PR) — chờ người dùng đồng ý.
