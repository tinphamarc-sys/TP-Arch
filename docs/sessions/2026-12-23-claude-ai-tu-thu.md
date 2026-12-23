# 2026-12-23 — Claude Code — hai Claude cùng làm, người máy thử

Nhánh: `claude/ai-tu-thu` (nền PR #157) → nhánh chung `thu-nghiem`.

## Người dùng yêu cầu
- Hai tài khoản Claude cùng nâng cấp TP-Arch: tự đề xuất, bên kia đánh giá, cùng code, soát chéo.
- Claude tự thử trong AutoCAD thật trên máy, người dùng treo máy, không ngồi duyệt.

## Đã làm
- `docs/HAI-AI.md` (vai trò, vòng làm việc, nhánh `thu-nghiem`, lúc phải dừng, an toàn), `docs/de-xuat/`, một đoạn trong `AGENTS.md`.
- `tools/robot`: `thu-that.ps1`, người máy `Robot`, đầu dò `Probe`, kịch bản `dat-do` (ADR-0034).
- `TpaFolder` nhận `TPARCH_DEV_HOME` → AutoCAD thử dùng thiết lập + thư viện giả; `DoorLibraryStore` lấy thư mục qua `TpaFolder`.

## Người dùng đã chốt
- AI tự gộp vào `thu-nghiem` sau soát chéo; `main` và phát hành chờ người dùng.

## Kiểm tra
- Test Core 2893 xanh; build 2021 + 2025; đầu dò + người máy build được; script từ chối chạy khi người dùng đang ở máy.
- Kịch bản `dat-do` CHƯA chạy lần nào trong AutoCAD (đang chờ máy rảnh).

## Việc tiếp theo
- Chạy `dat-do`, sửa robot / tool theo kết quả; viết kịch bản cho F 1979–2146; căn hộ mẫu đo thời gian.
