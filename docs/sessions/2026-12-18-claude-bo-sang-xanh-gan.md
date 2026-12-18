# 2026-12-18 — Claude (Opus 5.5) — Bỏ sáng xanh khi gán layer / vật liệu

Nhánh / PR: `claude/bo-sang-xanh-gan` (nền main 7cd5f8a)

## Người dùng yêu cầu
- Ảnh ⚙ Tiêu chuẩn: ô A_Seen viền + nền xanh sau khi gán 1 đối tượng → "bỏ cái hiệu ứng xanh khi gán đi".

## Đã làm
- `SettingsView.xaml` `LayerCard`: bỏ lớp `Flash` (viền `Tpa.Good` + nền `Tpa.GoodSoft`).
- `LayerTileViewModel` / `MaterialRowViewModel`: bỏ `Flash`, `Blink()`; `SettingsViewModel` bỏ nghe sự kiện.
- `StandardsPick`: bỏ `LayerAssigned` / `MaterialAssigned`; `StandardsAssignCommands` bỏ gọi Raise.
- `TPArch.UI.Controls.Motion`: bỏ `FlashWhen` / `Flash` (không còn ai dùng).
- Spec design-system mục 9 ("Vừa gán" = chỉ thông báo nhỏ), CLAUDE.md module Settings, F 1914–1916, plan UI6b, CHANGELOG.

## Kiểm tra
- Build 2021 + 2025 xanh; test Core 2614 xanh. Trong AutoCAD: CHƯA (F 1914–1915).

## Lưu ý cho AI sau
- Người dùng không muốn hiệu ứng nổi trên ô sau khi gán — đừng thêm lại (cùng tinh thần AGENTS.md mục 32 "không làm sáng").

## Lượt 2 — hốc trong xref lên triển khai
- Người dùng: "kiểm tra hiện tại hốc tường vẫn chưa thấy xuất hiện trong mặt cắt triển khai".
- Tìm gốc: log không có lỗi dựng hình; chép file tổng `051226_CT_NOITHAT_T3_KIM TON_tin.dwg` + xref `KIMTON_MB_TANG 3.dwg` vào scratchpad, LISP qua accoreconsole tìm polyline có
  XData `TPA_HOC`: file tổng 0 hốc, xref 8 hốc (host "wall"). Bộ triển khai / mặt cắt công trình ở file tổng chỉ đọc `NicheEntities.AllPlaced` của file tổng → không có hốc để gắn.
- Sửa: `NicheEntities.Outlines` (đỉnh + dữ liệu); `XrefModels.ReadXref` đọc hốc khi xref có tường, `PlaceNiches` dời đỉnh theo bản chèn rồi `NicheRules.FromOutline` (soi gương đúng
  phía — có test sẵn), mã hốc + hậu tố bản chèn; `XrefModel.Niches`; `RoomDeployRenderer.ReadNiches` cộng hốc xref; `SectionRenderer.ReadSolidGroups` gắn hốc vào bản chép tường xref
  (`FromWallWithNiches`). Băm nguồn bộ triển khai đã gồm `Wall.Niches` → xref đổi hốc → bộ báo cần vẽ lại.
- Kiểm: build 2021 + 2025, test 2614. Trong AutoCAD: CHƯA (F 1946–1947).
- Ghi chú: log 21:10 có "Không đưa hốc lên trên … eWasErased" (`NicheWriter.ToTop`) — chưa tìm ra đường gây, hốc vẫn ghi được; theo dõi tiếp.
