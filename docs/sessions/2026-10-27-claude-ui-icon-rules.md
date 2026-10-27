# 2026-10-27 — Claude Code (web) — Lưu thành icon cạnh tên tab + quy tắc "chữ ít, icon trước"

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #28), PR mới.

## Người dùng yêu cầu
- Ảnh tab Dự án mới:
  - nút Lưu ở đáy làm quy trình ngược → đưa lên trên, có thể là icon bên phải tên tab;
  - bỏ "Bỏ thay đổi" nếu không cần;
  - Nạp hồ sơ: hộp mở ngay chỗ lưu file (lưu thành quy tắc).
- Quy tắc mới khi code:
  - nút ít chữ, xúc tích, ưu tiên icon;
  - mô tả / tooltip ngắn;
  - thiết kế như chuyên gia UI/UX cho phần mềm kiến trúc chuyên nghiệp;
  - KHÔNG chép nguyên văn lời gợi ý (vd. "về mặc định của tool").

## Đã làm
- `TPArch.UI.Shell.TabHeader.Actions` (thuộc tính gắn): view đặt nút thao tác chính, khung `TpaShell` hiện bên phải tên tab.
- `Dark.xaml`:
  - nút `Tpa.IconButton` (`Tag=True` → màu nhấn), `Tpa.IconButton.Accent`;
  - icon `Tpa.Icon` + hình Save / Export / Import / Reset.
- Module Dự án:
  - bỏ `ProjectSaveBar` (Lưu / Bỏ thay đổi);
  - icon Lưu cạnh tên tab Dự án + Chú thích: mờ khi không có thay đổi, cam khi có;
  - thẻ Hồ sơ: 3 nút Xuất / Nạp / Gốc;
  - chữ gọn lại.
- Lệnh `TPA_PROJECT_EXPORT` / `_IMPORT`:
  - mở ở thư mục lần trước (`%AppData%\TPArch\recent-folder.txt`, không vào hồ sơ) → thư mục bản vẽ;
  - Nạp chọn sẵn file mới nhất.
  - Core `ProjectPackages.PickFolder` / `NewestPackage` + test.
- Lời nhắc dòng lệnh Xuất / Nạp / Gốc ngắn lại.
- Quy tắc: AGENTS.md "Nguyên tắc giao diện" mục 11–13; `docs/specs/ui/README.md` mục 1.

## Người dùng đã chốt (trong chat)
- Thao tác chính đặt cạnh tên tab, icon trước, chữ ít.
- Hộp chọn file mở đúng thư mục.
- Không chép nguyên văn lời gợi ý.
- Tất cả đã ghi ở AGENTS.md + spec UI + spec project-package.

## Kiểm tra
- Test Core: xanh.
- Biên dịch thử trên Linux (stub XAML): sạch.
- Chờ thử F 533–538.

## Việc tiếp theo
- Chuyển dần các tab khác sang nút icon khi sửa tới (quy tắc 11).
- Tiếp R6c theo `docs/plan.md`.
