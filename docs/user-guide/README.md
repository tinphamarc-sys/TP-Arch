# Hướng dẫn sử dụng TP-Arch

(Viết dần theo từng tính năng hoàn thành — skill `new-command` nhắc cập nhật file này.)

## Cài đặt (máy bất kỳ có AutoCAD 2021–2026)

1. Vào trang Releases của repo trên GitHub (repo Private → đăng nhập tài khoản có quyền đọc), tải `TPArch-<phiên bản>.zip`.
2. Giải nén toàn bộ, đóng AutoCAD, bấm đúp `CAI-DAT.bat`.
3. Mở AutoCAD; lần đầu nếu hỏi "Unsigned Executable File" → "Always Load". Gõ `TPA_PALETTE`.

Cập nhật: làm lại các bước trên với bản mới. Gỡ: `GO-CAI-DAT.bat`. Chi tiết trong `HUONG-DAN.txt` của gói.

## Phát hành bản mới (người phát triển)

```powershell
git tag v0.2.0
git push origin v0.2.0
```

GitHub Actions (`.github/workflows/release.yml`) tự test, build cả 3 bản AutoCAD và đăng `TPArch-0.2.0.zip` lên Releases
sau ~5–10 phút. Hoặc: tab Actions → release → Run workflow → nhập `0.2.0`. Build thử trên máy: `./tools/pack-release.ps1 -Version 0.2.0`.

## Hướng dẫn theo chủ đề

- Lưới trục v2, tường / dầm cong, cấu kiện đi theo lưới, mẫu lưới cá nhân, mặt cắt dọc trục: `luoi-truc-v2.md`.
- Block động cửa / mặt cắt của công ty: `block-dong-cua.md`, `block-dong-mat-cat.md`.

## Lệnh chung

| Lệnh | Tác dụng |
| --- | --- |
| `TPA_PALETTE` | Mở bảng công cụ TP-Arch |
| `TPA_DIAG` | In thông tin môi trường; gửi kèm nội dung này và file log khi báo lỗi |
