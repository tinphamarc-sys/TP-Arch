# 2026-12-19 — Claude (Opus 5.5) — Icon Lưu chỉ sáng khi có thay đổi thật

Nhánh / PR: `claude/luu-chi-khi-doi` (nền main 8f7bd3a — đã có PR #139, #140)

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn, mũi tên chỉ icon Lưu đang sáng: "điều chỉnh nếu chưa có sự thay đổi thì không sáng, vd: bấm vào tạo ô vật liệu, nhưng người dùng đã xóa bỏ rồi,
  có nghĩa là không có sự thay đổi nữa, mà nút vẫn sáng".

## Đã làm
- Gốc: `SettingsViewModel.MarkDirty` bật `IsDirty = true` ở mọi lần đổi, không bao giờ tự tắt.
- Core `SettingsStorage.Snapshot` (JSON của bộ tiêu chuẩn) + 2 test. Tab ghi dấu bộ đã lưu lúc `Reload`; `MarkDirty` / Gốc so `BuildSettings()` với dấu → khác mới sáng.
- F 1962, CHANGELOG, HANDOFF.

## Kiểm tra
- Test Core 2652 xanh; build module Settings 2021 + 2025 xanh. Trong AutoCAD: CHƯA (F 1962).

## Lưu ý cho AI sau
- Ô mới / xóa / đổi trên tab phải gọi `MarkDirty()` SAU khi đã đổi dữ liệu (so dấu dùng trạng thái lúc gọi).
