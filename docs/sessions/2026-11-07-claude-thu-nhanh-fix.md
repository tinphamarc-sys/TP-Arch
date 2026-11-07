# 2026-11-07 — Claude Code — Sửa THU-NHANH.bat trên máy chưa clone git

## Việc đã làm

- Người dùng bấm `THU-NHANH.bat` trên máy khác (thư mục tải ZIP, không phải git repo) → lỗi "fatal: not a git repository".
- Sửa `tools/thu-nhanh.ps1`: phát hiện thư mục chưa có `.git` → tự `git init` + `git remote add origin` → tiếp tục bình thường.
  Bỏ stash lần đầu (file từ ZIP không phải thay đổi cần giữ, checkout sẽ ghi đè).
- Cập nhật `docs/HUONG-DAN-QUY-TRINH.md`: bỏ yêu cầu clone bắt buộc, ghi rõ tải ZIP cũng chạy được.
- Cập nhật HANDOFF, CHANGELOG, session file.

## Nhánh

`claude/jolly-feynman-2xr104` (lấy lại từ `main` sau PR #46 merge)
