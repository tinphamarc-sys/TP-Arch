# 2026-12-07 — Claude Code (Opus 5.5) — V7c block đối tác mở tại chỗ

Nhánh / PR: `claude/v7c-block-tai-cho` (xếp chồng trên `claude/v7-chuan-hoa` PR #86 ← #85 ← #84 ← #83) — PR #87 https://github.com/tinphamarc-sys/TP-Arch/pull/87

## Người dùng yêu cầu
- "làm tiếp các kế hoạch V" → V7c (phần còn lại của chặng V7; lựa chọn V7-1 đã chốt ở phiên V7a + V7b: "tool tự mở tại chỗ", không REFEDIT / BEDIT).

## Đã làm
- Core `Project/PartnerBlocks.cs` (`PartnerBlockEdit`, `PartnerBlockInsert`, `PartnerBlockRules`: Problem / Session / Joins / Describe) + `GroupBlockGroups.Partner`,
  `GroupBlockData.PartnerEdit`; test `PartnerBlocksTests` (28).
- Cad `PartnerBlockSpaces` (Describe / Open / Reopen / Editing / Close); `GroupBlockSpaces`: `Return`, `Reorder` thêm `SetRelativeDrawOrder`, `RenameCode` / `RefreshAll`
  bỏ qua block đối tác.
- Module Công trình: `Commands/ProjectCommands.PartnerBlocks.cs` (`TPA_BLOCK_OPEN`, `TPA_BLOCK_DONE`), `ProjectCommands.XrefNormalize` (nút nhận cả block, chuyển việc bằng
  `EditSync.SendFollowUp`; Hủy lúc mở block chỉ nhắc Ctrl+Z), `GroupBlockPacker.Levels` (mọi đường block tầng trừ block đối tác), `GroupBlockEditService` (gợi ý "Mở" khi chọn
  block đã chuẩn hóa), `ProjectCommands.DeployPick` (chọn xuyên block → tự mở), thanh đầu palette (`NormalizeBarViewModel.IsBlock` — chỉ ✓).
- Sửa kèm: từ khóa `L Làm lại` → `X Xóa layer` ở 5 bước chuẩn hóa (Tường, Cửa, Nét thấy, Cột, Trục).
- Tài liệu: spec normalize (mục 4 viết lại, "Kết quả V7c"), xref-normalize, plan, HANDOFF, CHANGELOG, glossary, free-drawing, F 1489–1506 (+ sửa F 1464, 1468, 1474), pitfalls (4 bài
  học), ADR-0022 (bổ sung), CLAUDE.md module Công trình / Tường / Cấu kiện.

## Người dùng đã chốt (trong chat)
- Không có câu mới trong phiên này (V7-1 chốt 07/12 ở phiên trước — spec normalize bảng "Các lựa chọn đã chốt").

## AI tự chốt (ghi ở spec normalize mục 4 — cần người dùng duyệt khi thử)
- **Bỏ phiên = Ctrl+Z**, không có nút Hủy tự hoàn tác như bản nháp (AGENTS mục 29: tool không tự undo).
- Thứ về block khi Xong: đối tượng cũ + thứ sinh trong phiên nằm trong khung bao lúc mở nới 1000 mm (cấu kiện tool, nội thất, nét thấy, nét / block CAD thường); chú thích, phòng,
  lưới trục, hình triển khai ở lại Model.
- Giới hạn chỉ báo, không làm: bản chèn xoay / tỷ lệ / lật, block động / vô danh / có thuộc tính / lồng; block đã có tường tool chỉ mở ở bản chèn đúng chỗ cũ.

## Kiểm tra
- Test Core: xanh (2054). Build 2021 + 2025: xanh.
- AI chạy trong AutoCAD 2021 thử riêng (AutoCAD của người dùng đã đóng; `tools/thu-song-song.ps1 -Script` trên bản vẽ trắng trong thư mục tạm, sao lưu / trả lại
  `%AppData%\TPArch`): mở block, Tường, Cửa (V7b: block + nét rời, B, thêm cửa bằng quét), Xong, mở lại, block gốc khác 0, từ chối bản chèn xoay / bản chèn khác đã dời, Hủy,
  xóa bản chèn nguồn, `TPA_GROUP_SAVE / _EDIT` bỏ qua block đối tác, thứ tự trên / dưới, một U cho Mở + một U cho Xong (gọi thẳng và qua nút — lệnh theo sau).
- Lỗi tìm ra nhờ chạy thật: `L` = Last; thứ tự hatch / nét; lệnh Session ghi bản vẽ để lại hai bước UNDO (→ tách hai lệnh thường).
- CHƯA kiểm (người dùng thử F 1489–1506): giao diện WPF (thanh đầu palette, gợi ý "Mở"), bấm chuột thật, triển khai phòng trên block đã chuẩn hóa, chọn xuyên block tự mở, bước
  Nét thấy / Cột / Trục trong block, Ctrl+Y.

## Còn dở / việc tiếp theo
- Để sau: nét đối tác chưa chuẩn hóa trong block lên hình triển khai; block xoay / tỷ lệ / lật / động / có thuộc tính / lồng.
- V8 chú thích → V9 → V2b (hỏi người dùng từng câu trước).
