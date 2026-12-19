# 2026-12-19 — Claude (Opus 5.5) — Giảm phút GitHub Actions

Nhánh / PR: `claude/giam-phut-actions` (nền main 18be413)

## Người dùng yêu cầu
- Ảnh PR #143 / #144 đỏ "0/3"; sau khi giải thích (Actions bị chặn vì hết phút miễn phí, tài khoản chưa có thanh toán) người dùng chọn "Giảm phút Actions".

## Đã làm
- Đo: mỗi lần đẩy lên PR = ci (push) + ci (pull_request) ≈ 2 + 2 phút Linux, release ≈ 3–5 phút Windows (tính ×2, làm tròn lên từng job).
- `.github/workflows/ci.yml`: push chỉ main; bỏ qua PR chỉ sửa `docs/**`, `**/*.md`; concurrency hủy lần chạy cũ; cache NuGet.
- `.github/workflows/release.yml`: PR chỉ sửa tài liệu không build; concurrency hủy build PR cũ (phát hành không hủy); PR bỏ Test Core; cache NuGet.
- AGENTS.md mục cuối phiên 4: ghi quy ước mới.

## Kiểm tra
- YAML đọc được (python yaml). Chạy thật trên GitHub: CHƯA — Actions đang bị chặn tới khi có phút.

## Lưu ý cho AI sau
- Không có branch protection (gói Free, repo riêng tư) → PR không có kiểm tra vẫn merge được; docs-only PR không có dấu là bình thường.
