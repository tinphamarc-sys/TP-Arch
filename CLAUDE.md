# TP-Arch — Claude Code

Hướng dẫn chung cho mọi AI nằm ở `AGENTS.md` (nạp tự động bên dưới) — sửa hướng dẫn thì sửa `AGENTS.md`, không sửa file này.

@AGENTS.md

## Riêng cho Claude Code

- `.claude/rules/*.md` tự nạp theo đường dẫn file đang sửa; skill `new-module`, `new-command`; agent `cad-api-reviewer`
  (review code gọi AutoCAD API trước khi commit), `ui-reviewer` (soát XAML / ViewModel theo Quy chuẩn UI v2 trước khi commit), `test-writer` (viết test xUnit cho Core).
- Hook Stop chạy `tools/hooks/verify-core.ps1` (chỉ trên Windows).
