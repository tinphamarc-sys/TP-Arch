# TP-Arch

Bộ công cụ AutoCAD cho **chuyên ngành kiến trúc**: vẽ và sửa tường, cửa, cột, dầm, sàn…, tự ghi chú,
xuất khối lượng ra Excel và dựng mô hình 3D.

- Module đầu tiên: **Shop Tường** (đang phát triển — giai đoạn P0 xong).
- Chạy trên AutoCAD bản đầy đủ 2021 → 2026 (không hỗ trợ AutoCAD LT).

## Bắt đầu

Xem [docs/getting-started.md](docs/getting-started.md): cài công cụ, build, mở AutoCAD và nạp TP-Arch.

## Tài liệu

| Tài liệu | Nội dung |
| --- | --- |
| [docs/plan.md](docs/plan.md) | Kế hoạch, phạm vi, lộ trình |
| [docs/architecture.md](docs/architecture.md) | Kiến trúc 5 lớp |
| [docs/adr/](docs/adr/) | Các quyết định kỹ thuật và lý do |
| [docs/api-cheatsheet/](docs/api-cheatsheet/) | Mẫu code AutoCAD API đã kiểm chứng |
| [docs/specs/](docs/specs/) | Đặc tả từng tính năng |
| [docs/HUONG-DAN-QUY-TRINH.md](docs/HUONG-DAN-QUY-TRINH.md) | **Quy trình: phát triển → thử → phát hành → quay lại bản cũ** |
| [docs/HANDOFF.md](docs/HANDOFF.md) | Trạng thái hiện tại, việc tiếp theo (bàn giao giữa các AI) |
| [AGENTS.md](AGENTS.md) | Hướng dẫn cho mọi AI lập trình (CLAUDE.md, GEMINI.md trỏ về đây) |

## Lệnh trong AutoCAD (P0)

| Lệnh | Tác dụng |
| --- | --- |
| `TPA_PALETTE` | Mở bảng công cụ TP-Arch |
| `TPA_DIAG` | In thông tin môi trường — gửi kèm khi báo lỗi |
