# 2026-12-07 — Claude Code (Opus 5.5) — V5: Template dự án

Nhánh / PR: `claude/v5-template-du-an` (xếp chồng trên `claude/truc-cos-dong-bo` PR #84 ← `claude/vien-bao-cot` PR #83), PR #PRNUM

## Người dùng yêu cầu
- "làm tiếp các kế hoạch V" — chặng kế theo lộ trình spec `ui/free-drawing.md` mục 8 là V5 (Dự án: thông tin tùy chọn + Template dự án, câu 5 "tick nhóm rồi đè").

## Đã làm
- **Hỏi 4 câu trước khi viết** (AGENTS "chức năng mới chưa có spec"): V5-1 → V5-4, ghi ở spec free-drawing mục "V5" kèm phần AI tự chốt (bảng 8 nhóm → thứ nằm trong nhóm).
- **Core** `Project/ProjectTemplates.cs` (+ `TemplateGroups`, `TemplateGroupInfo`): template dùng lại định dạng `ProjectPackage` (.tpaproj); danh sách bản ghi ĐÓNG `RecordKeys`
  (trước đây hồ sơ gói mọi bản ghi `TPA_*`, kể cả bản ghi riêng từng file); `Create` (template tự đủ / bản sao lưu), `Defaults` (Gốc), `Describe`, `Apply` (chỉ trả bản ghi
  thật sự đổi), `MergeLevels` (tầng trùng tên giữ mã + tỷ lệ), `MergeLibraryFile` (chỉ thêm), `UniqueName`, `Ticked`. `ProjectPackages.TemplateFolder`; `Templates/` không vào gói.
- **Module Project**: `Services/ProjectTemplateLibrary` (thư mục Templates / Backups, xóa + thay = Thùng rác Windows), `ViewModels/TemplateLibraryViewModel` + thẻ "Template dự án"
  trên `Views/ProjectInfoView` (thay thẻ "Hồ sơ dự án"; chữ mờ "Tùy chọn" ở Thông tin dự án), `Views/TemplateGroupsDialog` + `TemplateGroupsViewModel` (tick nhớ
  `project.template.off`), `Commands/ProjectCommands.Package.cs` viết lại (`TPA_TEMPLATE_SAVE`, `LoadGroups` dùng chung cho nạp / Gốc / khôi phục).
- **UI dùng chung**: style thẻ bấm được của Lưới đã lưu chuyển vào `Dark.xaml` thành `Tpa.CardButton` (hai danh sách dùng chung, không chép style).
- `CommandPlacements`: `TPA_TEMPLATE_SAVE` có chỗ ở tab Dự án.
- Tài liệu: spec free-drawing "V5", `project/project-package.md` (ghi chú đầu file), plan, glossary, CHANGELOG, F 1450–1462, CLAUDE.md của module.

## Người dùng đã chốt (trong chat)
- V5-1: danh sách template trên tab (trên máy), 2 click nạp. V5-2: Bảng cao độ là nhóm riêng, bỏ tick sẵn. V5-3: giữ hết kiểu của bản vẽ, trùng mã lấy template.
  V5-4: thư viện đi theo nhóm, chỉ thêm file chưa có.

## Kiểm tra
- Test Core: xanh (2005, có `ProjectTemplatesTests`, `XamlResourceTests`, `CommandPlacementsRepoTests`). Build 2021 + 2025: xanh.
- **Chưa kiểm trong AutoCAD**: mọi đường đi qua bảng giữa màn hình / hộp chọn file nên không chạy bằng script được → F 1450–1462 (đặc biệt 1456 Ctrl+Z sau nạp, 1454 bảng cao độ,
  1455 khôi phục, 1458 xóa vào Thùng rác).

## Lưu ý cho AI sau
- Bản sao lưu ghi tên file bản vẽ (`ProjectPackage.Drawing`); khôi phục "đúng như lúc đó" (`exact`) CHỈ khi cùng tên file với bản vẽ đang mở — bản vẽ khác thì nạp gộp như template.
- Thay đổi hành vi so với Hồ sơ dự án 27/10: file không còn mang `shortcuts.json` / `commands.json` / `state.json` / `ui.json` (thiết lập cá nhân) và không còn ghi đè thư viện.
  Người dùng cần "máy khác y như máy này" kể cả phím tắt → chép thư mục `%AppData%TPArch` (ghi ở spec "Để sau").
- `ProjectPackages.ResetKeys` / `Describe` (bản 27/10) còn trong Core + test nhưng module không dùng nữa.
- Tiếp: V7 → V8 → V9, V2b — mỗi chặng hỏi người dùng từng câu trước.
