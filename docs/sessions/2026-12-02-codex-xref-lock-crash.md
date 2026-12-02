# 2026-12-02 — Codex — Sửa eLockViolation khi cập nhật xref

Nhánh / PR: `claude/xref-mini-panel`, [PR #69](https://github.com/tinphamarc-sys/TP-Arch/pull/69)

## Người dùng yêu cầu
- Sau khi thử F 1305–1316, AutoCAD báo lỗi và thoát. Ảnh hiển thị unhandled `eInvalidInput`; dòng lệnh / thông báo ghi `eLockViolation` cho `ABC_MB_T1_XREF`.
- Người dùng đã tự thử AutoCAD; không cần AI kiểm tra trong CAD.

## Đã làm
- Đọc lại ảnh và luồng `TPA_XREF_UPDATE`: nguyên nhân trực tiếp là lần sửa trước gọi `XrefFileLock` trên database xref đang được host nạp, bị `eLockViolation`.
- Đổi sang lấy `GetXrefDatabase(false).Filename` để lấy đúng file AutoCAD đã nạp, mở file đó thành document, ghi bằng `WriteCopiedData` / `FlushDoorEdits`, lưu / đóng, rồi luồng hiện tại tải lại xref. Lỗi giữa chừng vẫn đóng document bằng discard để giữ sửa đang chờ.
- Cập nhật spec, plan, changelog, handoff và ghi chú module.

## Người dùng đã chốt
- Cập nhật phải dùng file xref gốc đang nạp trong CAD; người dùng tự kiểm tra sau khi sửa.

## Kiểm tra
- Không chạy build, test hoặc AutoCAD theo yêu cầu người dùng.

## Còn dở / việc tiếp theo
- Đẩy cập nhật lên PR #69; chờ checks; người dùng thử lại F 1305–1316 trên bản sao.
