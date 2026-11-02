# 2026-11-02 — Claude Code (web) — tab ⚙ Tiêu chuẩn làm lại

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #34), PR mới

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn: "dựa vào các quy tắc hãy nâng cấp tab này".

## Đã làm
- `Views/SettingsView.xaml` viết lại theo nguyên tắc giao diện AGENTS.md:
  - mục 12: icon Gốc + Lưu cạnh tên tab, Lưu cam khi chưa lưu; bỏ hàng nút đáy;
  - mục 11: bỏ "Bỏ thay đổi" và mọi dòng chữ giải thích trong ngoặc (chuyển vào chú thích rê chuột); nhóm không đánh số;
  - mục 19: bảng có hàng icon ＋ / thùng rác + chữ mờ đếm; cột Mã → Hình → Số; số căn phải; cao chữ là chữ mờ;
  - mục 3: nhóm Chiều cao tường bỏ (không thuộc tiêu chuẩn), chỉ còn thẻ nhắc + nút "Theo tầng" khi bản vẽ cũ đặt cao cố định.
- Ký hiệu tag hiện 3 ô hình (`TagKindRow.Preview`); icon mới `Tpa.Icon.Tag`.
- "Áp dụng lại cho tường" bỏ — nút ⟳ đầu khung đã gồm `TPA_WALL_REGEN`; lời nhắc sau Lưu ngắn lại, nhắc bấm ⟳.
- Lời hỏi / báo của `TPA_SETTINGS_RESET` ngắn lại ("Về tiêu chuẩn gốc…").
- Spec `docs/specs/settings/settings-tab.md`, module `CLAUDE.md`, F 658–666, HANDOFF, plan UI4.

## Người dùng đã chốt (trong chat)
- (không có quyết định mới — áp quy tắc giao diện đã chốt)

## Kiểm tra
- Biên dịch thử sạch với thư viện AutoCAD 2025 thật; XAML đối chiếu mọi khóa style / icon. Không chạy được WPF trên máy chủ Linux → chưa nhìn tận mắt; chờ người dùng thử F 658–666.

## Còn dở / việc tiếp theo
- Chuyển "Ký hiệu cửa" sang tab Cửa (bảng chuyển chỗ ở `docs/specs/ui/README.md`) nếu người dùng muốn.
- Các tab còn lại theo cùng mẫu (Khung nhìn, Chú thích, Thống kê, Xuất bản, Nội thất, Đối tác).
