# 2026-12-17 — Claude Code (Opus 5.5) — Tab ⚙ Tiêu chuẩn: 2 nút Áp chuẩn · Bộ chuẩn

Nhánh / PR: `claude/tieu-chuan-ap-ban-ve` (link PR trong mô tả PR / HANDOFF)

## Người dùng yêu cầu
- "gom chức năng nạp, tiêu chuẩn gốc, tiêu chuẩn khác, lưu vào cùng 1 nút, vì việc nạp lưu các bộ này ít dùng tới … cơ bản là vẫn dùng bộ tiêu chuẩn mặc định (do người
  dùng tự soạn … lưu lại với tên tiêu chuẩn chung) … nút này sau khi hợp nhất sẽ nằm ở ngoài cùng (thay cho vị trí nút lưu và áp bản vẽ hiện tại), còn bên cạnh sẽ thêm 1 nút có
  chức năng dùng để áp bộ chuẩn vào bản vẽ".
- "đổi tên khác cho áp và bộ, nghe không chuyên nghiệp với tool kỹ thuật" → "Áp chuẩn và Bộ chuẩn".
- Trước đó cùng phiên: sửa THU-NHANH báo nhánh đang bị worktree của AI giữ (đã thả nhánh, worktree luôn detached).

## Đã làm
- Lệnh mới `TPA_SETTINGS_APPLY` (`SettingsCommands.Apply`): áp bộ đã lưu lên bản vẽ đang mở; dấu `TPA_STANDARDS_STAMP` khác → ⟳ vẽ lại đối tượng, trùng → chỉ layer / chữ dim.
- `TPA_SETTINGS_SAVE` / `_LOAD` chỉ ghi file (không áp); `SettingsService.ApplyAfterSave` cho "Lưu và áp".
- Bỏ `TPA_SETTINGS_SYNC`, `StandardsSyncWatcher`, `EditSync.LastCommandChanged` (trả `IsNoUndoCommand` về private); tab Thiết lập đổi thư mục không gửi lệnh nữa.
- Tab: đầu tab 2 icon Áp chuẩn (`Tpa.Icon.Stamp` mới) · Bộ chuẩn (sáng khi có sửa chưa lưu); thẻ Bộ chuẩn thêm hàng Lưu (chính) · Gốc; thẻ hỏi Hủy / Áp bản cũ / Lưu và áp.
- Ribbon "Lưu cài đặt" → "Áp chuẩn". `CommandPlacements` cập nhật.
- Tài liệu: spec mục "Sửa 17/12", ADR-0031 bổ sung, AGENTS mục 22, glossary, CHANGELOG, F 1830–1835 viết lại, HANDOFF, plan.

## Người dùng đã chốt (trong chat)
- S1 bản vẽ chỉ đổi khi bấm Áp chuẩn; S2 chỉ áp bộ đã lưu; S3 còn sửa chưa lưu → hỏi Lưu và áp / Áp bản cũ / Hủy; S4 thẻ ngay trên tab, đầu tab còn 2 nút; S5 tên "Áp chuẩn",
  "Bộ chuẩn" — ghi ở spec `docs/specs/settings/tp-arch-folder.md` mục "Sửa 17/12" + ADR-0031.

## Kiểm tra
- Test Core: xanh (2452). Build 2021 + 2025: 0 lỗi. Người dùng thử AutoCAD: CHƯA (AI không thử — AutoCAD của người dùng đang mở): F 1826–1838.

## Còn dở / việc tiếp theo
- Chờ người dùng thử F 1830–1835.
- Gói chia sẻ dự án vẫn mang `TPA_SETTINGS` (thừa); theme / chỗ palette theo thư mục mới sau khi mở lại AutoCAD; chép thư mục chưa có tiến trình.
