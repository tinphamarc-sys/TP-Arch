# 2026-12-02 — Codex — Cập nhật cửa xref dùng đường dẫn Temp

Nhánh / PR: `claude/xref-mini-panel`, [PR #69](https://github.com/tinphamarc-sys/TP-Arch/pull/69)

## Người dùng yêu cầu
- Khi đang chỉnh cửa xref rồi bấm Cập nhật, tool báo không tìm thấy `C:\Users\Admin\AppData\Local\Temp\ABC_MB_T1_XREF.dwg`.
- Cập nhật phải thao tác với xref gốc AutoCAD đang nạp. Người dùng tự kiểm tra; không cần chạy test.

## Đã làm
- `ProjectCommands.XrefDoors`: bỏ ghép đường dẫn cũ từ `BlockTableRecord.PathName`; lấy database đang nạp bằng `GetXrefDatabase(false)`, khóa bằng `XrefFileLock`, ghi dữ liệu dự án và cửa rồi tải lại xref.
- Tách `FlushDoorEdits(Database, ...)` dùng chung cho tab xref và database đã khóa trực tiếp.
- Cập nhật `docs/specs/project/xref-normalize.md`, `docs/plan.md`, `docs/CHANGELOG.md`, `docs/HANDOFF.md` và ghi chú module.

## Người dùng đã chốt
- Nút Cập nhật xref cần dùng xref gốc đang nạp trong CAD, không tìm file qua thư mục tạm. Đã ghi vào spec xref-normalize.

## Kiểm tra
- Không chạy test, build hoặc AutoCAD theo yêu cầu người dùng.

## Còn dở / việc tiếp theo
- Người dùng thử F 1305–1316 trên bản sao sau khi PR cập nhật; chưa kiểm trong AutoCAD.
