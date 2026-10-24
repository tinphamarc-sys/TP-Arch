# 2026-10-24 — Claude Code (web) — phát hành qua GitHub, bộ nhớ chung cho nhiều AI

Nhánh / PR: `claude/release-packaging` (PR #1, đã merge), `claude/agents-handoff` (PR #2)

## Người dùng yêu cầu
- Đưa dự án từ máy (`D:\Vide code\TP-Arch`) lên GitHub `tinphamarc-sys/TP-Arch` (Private) để AI trên cloud làm tiếp.
- Máy khác có AutoCAD 2021+ dùng được tool từ GitHub mà không cần build.
- Phát triển tiếp bằng nhiều AI / công cụ khác nhau mà vẫn giữ ngữ cảnh; hướng dẫn quy trình cho người không biết code.

## Đã làm
- ADR-0008: DLL tham chiếu AutoCAD từ NuGet (`AutoCAD.NET` 24.0 / 25.0.1 / 25.1, `TpaAcadRefs`), build không cần AutoCAD.
- `tools/pack-release.ps1`, `.github/workflows/release.yml` (tag `v*` hoặc Run workflow → Releases; PR → build thử +
  Artifacts), `deploy/installer/` (`CAI-DAT.bat`, `GO-CAI-DAT.bat`, `cai-dat.ps1` có Unblock-File, `HUONG-DAN.txt`).
- `AGENTS.md` thành hướng dẫn gốc; `CLAUDE.md`, `GEMINI.md` nạp `@AGENTS.md`; `docs/HANDOFF.md`; `docs/sessions/`;
  `docs/HUONG-DAN-QUY-TRINH.md`.

## Người dùng đã chốt (trong chat)
- Repo Private; hỗ trợ AutoCAD 2021 trở lên; phát hành qua GitHub Releases (ghi ở ADR-0008, `docs/HUONG-DAN-QUY-TRINH.md`).
- Tạm thời chỉ vibe code trên web; thử trên PC bằng `THU-NHANH.bat` (PR #3, `claude/thu-nhanh`) — ghi ở `docs/HANDOFF.md`,
  `AGENTS.md`.

## Kiểm tra
- Test Core: 308 xanh. PR #1: `ci` + `release` xanh (build đủ 2021 / 2025 / 2026 trên windows-latest).
- Phát hành v0.1.0; người dùng cài và chạy được trên máy khác.

## Còn dở / việc tiếp theo
- G0 (thử R6b) → G1a lưới trục v2 — xem `docs/HANDOFF.md`.
