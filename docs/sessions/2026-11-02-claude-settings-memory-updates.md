# 2026-11-02 — Claude Code (web) — nhớ mọi thiết lập trên máy + tự cập nhật bản mới

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #36), PR mới

## Người dùng yêu cầu
- Quy tắc chung: mọi thiết lập khi dùng tool (kể cả bước nhỏ khi vẽ, tab, mini tab…) lưu trên máy, giữ khi mở lại tool hay khi cập nhật bản mới.
- Phần cập nhật: phát hành trên GitHub → người dùng mở tool thấy thông báo có gì mới → bấm nút là cập nhật.

## Đã làm
- AGENTS.md mục 22 (quy tắc nhớ thiết lập) + nghĩa vụ cuối phiên ghi `docs/CHANGELOG.md`.
- Core `Persistence/UserState` (+ test), UI `State/ToolState` (state.json, ghi ngay, gộp khi hai AutoCAD cùng ghi). Nối: tường (đường vẽ, lệch, cao, bước, tự trim,
  kiểu), cửa (kiểu, lần trước, vị trí đặt), cột / dầm / sàn (kiểu), nội thất (đồ + kích thước, phòng mới).
- Core `Updates/UpdateRules` (+ test): so phiên bản, đọc JSON GitHub Releases, ghi chú, mục Chưa phát hành.
- Host `Updates/`: `UpdateService` (kiểm tra luồng nền lúc rảnh đầu, tải + SHA-256 + giải nén, `apply.ps1` khi AutoCAD đóng, báo kết quả lần mở sau), `UpdateChip`
  (nút ⬆ đầu khung), `UpdateDialog`, lệnh `TPA_UPDATE`, tab Trợ giúp (nút Cập nhật + Có gì mới). Kênh release / dev (`TpaChannel`, pack-release).
- `release.yml`: ghi chú từ CHANGELOG, đăng sang repo công khai (`RELEASES_TOKEN`), đổi mục Chưa phát hành thành phiên bản. ADR-0014,
  `docs/user-guide/cap-nhat-tu-dong.md`, `docs/CHANGELOG.md`, HUONG-DAN-QUY-TRINH, F 667–677.

## Người dùng đã chốt (trong chat)
- Bản cài đăng ở repo CÔNG KHAI riêng (mã nguồn giữ riêng tư) — ADR-0014.
- Bấm Cập nhật: tool chỉ báo, người dùng tự tắt AutoCAD rồi mở lại (không tự đóng AutoCAD) — ADR-0014.

## Kiểm tra
- Test Core: 910 xanh. Biên dịch thử sạch với AutoCAD 2025 thật; XAML đối chiếu khóa. Bản net48 (2021) nhờ CI build.
- Người dùng thử AutoCAD: chưa (F 667–677; phần cập nhật cần làm hướng dẫn một lần + phát hành 2 bản để thử trọn).

## Còn dở / việc tiếp theo
- Người dùng làm `docs/user-guide/cap-nhat-tu-dong.md`, phát hành 0.2.0.
- Rà tiếp các thiết lập chưa nhớ khi sửa tới (vd. lựa chọn trong các bảng giữa màn hình) — theo mục 22.
