# 2026-11-07 — Claude Code — Sửa THU-NHANH.bat trên máy chưa clone git

## Việc đã làm

- Người dùng bấm `THU-NHANH.bat` trên máy khác (thư mục tải ZIP, không phải git repo) → ba lỗi:
  1. "fatal: not a git repository" — chưa có `.git/`.
  2. "untracked working tree files would be overwritten by checkout" — file ZIP là untracked, `git checkout` từ chối ghi đè.
  3. "You do not have the initial commit yet" — lần chạy sau khi lần trước hỏng: `.git` có nhưng 0 commit → stash lỗi.
- Sửa `tools/thu-nhanh.ps1`:
  - Phát hiện thư mục chưa có `.git` → tự `git init` + `git remote add origin`.
  - Đổi cờ `$justInitialized` thành `$isEmptyRepo`: kiểm tra "chưa có commit" (bao gồm init lần trước hỏng).
  - Bỏ stash + thêm `--force` vào checkout khi repo rỗng (ghi đè file ZIP bằng file đúng từ nhánh).
- Cập nhật `docs/HUONG-DAN-QUY-TRINH.md`: bỏ yêu cầu clone bắt buộc, ghi rõ tải ZIP cũng chạy được.
- Cập nhật HANDOFF, CHANGELOG, session file.

## Nhánh

`claude/jolly-feynman-2xr104` (lấy lại từ `main` sau PR #46 merge)
