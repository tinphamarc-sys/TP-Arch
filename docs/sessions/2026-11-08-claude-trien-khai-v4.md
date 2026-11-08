# 2026-11-08 — Claude Code (Opus 5.5, T3 Code trên PC) — Triển khai phòng workflow v2: V4 mini panel + ký hiệu hướng nhìn hình thoi

Nhánh / PR: `claude/room-deploy-v3` (cùng PR với V3 — chưa merge lúc làm).

## Người dùng yêu cầu
- "review và làm bước tiếp theo" kèm ảnh thử V3 → sửa lỗi ảnh (nhật ký V3) rồi làm V4 (3 mini panel).

## Người dùng đã chốt (trong chat, hỏi từng câu — ghi vào spec `docs/specs/project/room-deploy.md` mục "Sau ảnh thử V3", "V4")
- Nét đứt hai phòng cạnh nhau chồng sang phòng bên: giữ như hiện tại.
- Tắt một hướng trên panel = tắt cả mặt cắt đó.
- Ký hiệu hướng nhìn theo 2 ảnh mẫu: hình thoi + vòng tròn + 2 đường chéo, ngoài vòng tròn tô xám, 4 thuộc tính 1 trên / 2 phải / 3 dưới / 4 trái; tắt mặt cắt → ô trống.
  Panel có ô đổi sang mẫu người dùng tự vẽ.
- Mẫu tự vẽ: thư viện trên máy + chép vào bản vẽ.
- Panel nét đứt: Cách · Bo góc · Ẩn; mặc định áp MỌI bộ (mm giấy, tự theo tỷ lệ từng bản vẽ); ô "Chỉ nét này" → chỉ nét đang chọn.
- Panel trích đoạn: số + ↺ tự động + đổi mẫu + đánh số lại.

## Đã làm
- Core: `RoomDeployMarkup.cs` (mm giấy, ẩn, đặt riêng, mẫu + bản sao mẫu trong bản vẽ, 4 ô theo phương phòng, hình thoi tô có đảo, block tự vẽ, kiểu chung, đánh số lại),
  `RoomDeploySymbols.cs` (mẫu tự vẽ, thư viện, nhận 4 / 2 thuộc tính theo vị trí), `DeploySymbol` thêm `HatchLoops`, `Rotation`, `CustomBlock / CustomScale / CustomCenter`.
  Test `RoomDeployMarkupTests` (+12 test; tổng 1109 xanh).
- Cad / module: `DeploySymbolLibrary`, `DeployMarkupPanelHost` (hàng đợi thay đổi), `DeployMarkupQuickViewModel` + `DeployMarkupQuickPanel`, `RoomDeployWatcher.ShowMarkupPanel`,
  lệnh `TPA_ROOM_DEPLOY_MARKUP` (`ProjectCommands.DeployMarkup.cs`), `ViewUpdater.Prepare` chép block mẫu, `InsertSymbol` block tự vẽ / xoay, `AddSymbolGeometry` tô xám.
- Soát `cad-api-reviewer` + `ui-reviewer`, đã sửa: hatch bị đổi màu ByBlock; chọn nhiều phòng chỉ còn một sau lần sửa đầu; mẫu tự vẽ chỉ ở máy (→ bản sao trong bản vẽ);
  thư viện ghi trước Wblock; layer khóa; block động; tâm chữ thuộc tính Aligned / Fit; lệnh kiểm đúng bản vẽ + đóng panel khi đổi bản vẽ; hàng đợi thay đổi (gõ số rồi bấm ô
  khác không mất) + không kéo focus khi rời ô; báo số sai / ô hướng nhìn cuối; chữ ngắn; icon Đánh số lại khác icon ↺; ô Mẫu trả lại khi Esc; thư viện hỏng → `.bak`.
- Tài liệu: spec (V4), plan, HANDOFF, CHANGELOG, glossary, F 777–790.

## Kiểm tra
- Test Core: xanh 1109. Build Windows AcadVersion 2025 + 2021: 0 lỗi, không cảnh báo mới. Người dùng thử AutoCAD: chưa (F 768–790).

## Còn dở / việc tiếp theo
- V5 bản vẽ chi tiết theo mẫu — hỏi từng câu.
- Bật / tắt mặt cắt khi "mỗi hình một khung": khung bản vẽ chưa tự thêm / bớt.
- Kích thước ký hiệu (hình thoi ~0,4 m · trích đoạn ~0,5 m ở 1:50) chỉnh theo ảnh thử.
