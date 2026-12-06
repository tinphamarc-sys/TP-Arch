# 2026-12-06 — Claude (Opus 5.5) — V3: mini panel hai lớp

Nhánh / PR: `claude/v3-mini-panel` (nền `claude/v2-thanh-icon`, PR #77), PR (xem HANDOFF)

## Người dùng yêu cầu
- "tiep" — làm chặng V3 theo lộ trình spec `docs/specs/ui/free-drawing.md` mục 8.

## Người dùng đã chốt (trong chat, hỏi từng câu)
- V3-1: nút sửa trùng giữa panel tường và hàng Sửa → **tab giữ, panel bỏ**; Xóa tường bỏ khỏi hàng Sửa.
- V3-2: hai lớp → **ngoài = ô hay đổi**, "▸ Nâng cao" = ô ít đổi (danh sách trong spec "Kết quả V3").

## Đã làm
- UI: `TPArch.UI.Controls.Collapse` (tiêu đề ▸ / ▾ nhớ trên máy, CommandBar dùng chung), `TPArch.UI.QuickPanel.PanelMore` (khối Nâng cao).
- Cad: `CommandResume` — ⚙ trên panel lúc vẽ dừng lệnh vẽ, mở bảng, đóng bảng chạy lại lệnh vẽ; lệnh bảng kiểu tường / cửa / cột / dầm / sàn + Loại cửa gọi `Run` trong `finally`.
- Panel tường: bỏ Tách / Gộp / Bo / Chép / Mảng / Tách rời; ▸: Bước kéo, Trim giao (Tự động = `WallsRuntime.AutoJoin`, Bỏ ở tường này), Vữa đầu, Bo đặc.
- Panel cửa: ▸ Bước kéo, Vữa má, Lanh tô + ⚙ (`TpaCommandNames.LintelSettings` mới), Loại cửa, Mẫu cửa + Thay nhiều cửa, Trong tường.
- Panel phòng: ⟳ Cập nhật theo tường + Xóa icon; ▸ hoàn thiện, hạ cos, cao trần.
- Panel cột / dầm / sàn: ⚙ hiện cả lúc vẽ.
- Core `CommandPlacements`: nhóm Kết cấu một hàng; 15 lệnh sang `Elsewhere`; 2 test mới.
- Soát giao diện (agent ui-reviewer): tường vẽ dở được tạo khi bấm ⚙ (`CommandResume.IsPending`), yêu cầu chờ gắn bản vẽ + hết hạn, nút Kiểu đổi sang icon bánh răng chung, mở Nâng cao không để bảng khuất đáy màn hình, chú thích ⟳ phòng "mọi phòng".
- Tài liệu: spec "Kết quả V3", plan, CHANGELOG, F 1377–1386, AGENTS mục 32, glossary, HANDOFF.

## Kiểm tra
- Test Core 1855 xanh. Build 2021 + 2025 xanh, không cảnh báo mới. Ảnh dựng XAML panel tường / cửa / phòng ngoài AutoCAD (đóng / mở Nâng cao) đúng bố cục.
- Chưa chạy AutoCAD (chỉ có AutoCAD 2021 trên máy, đang dùng) — F 1377–1386, nhất là F 1381–1382 (vẽ tiếp sau khi đóng bảng kiểu).

## Còn dở / việc tiếp theo
- V4 Trục & Cos mới (câu hỏi mở mục 9: bảng vẽ lưới giữ ô nào; sắp xếp lưới đã lưu).
- Panel cột / dầm / sàn / đồ: nút chữ "Xóa …" → icon khi làm lại; panel triển khai / trần → V6; phiên chuẩn hóa → V7.
