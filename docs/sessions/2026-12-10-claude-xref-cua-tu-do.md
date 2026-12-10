# 2026-12-10 — Claude Code (Opus 5.5) — Cửa tự do trong xref ở file tổng

Nhánh / PR: `claude/xref-cua-tu-do` (xếp chồng trên `claude/xref-cung-file` PR #96)

## Người dùng báo
- Ảnh mini panel Cửa D6 (trong file xref): "các cửa được chuẩn hóa sau khi nâng cấp bước quét tự do đang bị ở trong xref chọn được lên minitab nhưng ở file tổng làm việc thì k
  pick được lên minitab, gắn tag cũng k nhận".

## Gốc lỗi
- `XrefModels.ReadXref` (bộ đọc cấu kiện xref của file tổng) chỉ đọc tường qua `WallEntities` + cột / dầm / sàn; block cửa tự do (`tpa.freedoor`, PR #95) không phải tường nên bị bỏ
  → bấm (`RoomDeployWatcher.XrefHit`), Tag cửa (`DoorsIn`), panel (`FindOpening`) đều không thấy.

## Đã làm
- Cad `XrefModels`: đọc cửa tự do trong xref (Model + block nhóm) → tường mang ảo `FreeDoorEntities.PlacedWall` → đặt theo bản chèn xref (`XrefModelRules.Place`, hậu tố bản chèn),
  giữ RIÊNG ở `XrefModel.FreeDoors`; `DoorWalls` = tường + cửa tự do cho mọi việc về cửa (`FindOpening`, `FindOwner`, sửa chờ ghi, kiểm hợp lệ, bảng cửa). Không thêm vào `Walls`:
  mặt cắt, dò phòng, triển khai không thấy tường ảo.
- Core `XrefDoorEdits.Hit(walls, freeDoors, at, reach)`: cửa trên tường → cửa tự do (chỉ nhận trúng cửa, phần thừa tường ảo không thành "tường") → tường thật. `FreeDoors.HandleOf`.
- Tường `WallModelEditor`: ghi sửa cửa (Cập nhật xref / Đồng bộ kiểu ở file tổng) cả vào cửa tự do — qua tường mang ảo, trả lại mã / chỗ / bản lề / phía mở của dữ liệu cửa.
- `FreeDoorEntities.All` đọc cả block nhóm tầng (trước chỉ Model). `TPA_XREF_PICK`: cửa tự do tìm theo handle.
- Tài liệu: spec normalize mục 3b ý 6, plan V7, CHANGELOG, HANDOFF, F 1611–1614.

## Review (cad-api-reviewer) — đã sửa
- Sửa Rộng / Cao cửa tự do xref chờ ghi áp lên tường mang ảo CŨ → cửa tràn tường ảo, `Invalid` chặn (kể cả Đồng bộ kiểu có cửa trên tường thật) và dò bấm lệch → Core
  `FreeDoors.Refit` dựng lại tường mang ảo theo cỡ mới (giữ tâm / hướng), gọi sau khi áp sửa (`XrefModels.Collect`, `Invalid`). Test.
- Thân cửa tự do nằm trong vùng cánh mở của cửa tường bên cạnh → ra nhầm cửa kia → `Hit` dò MỘT lượt cả hai danh sách (thân ô cửa trước), tường mang ảo không bao giờ thành
  "tường". Test.
- Cửa tự do trong block nhóm vẽ lại → bản chèn block nhóm báo vẽ lại (`RenderFreeDoor`, một lần mỗi block). `WallModelEditor` dựng tường mang ảo một lượt.
- Để nguyên (như tường / cửa trên tường hiện nay): `TPA_XREF_PICK` chỉ chọn được cấu kiện ở Model của xref — cửa tự do trong block nhóm tầng của xref thì báo "Không tìm thấy".
- Đổi kèm: `FreeDoorEntities.All` đọc cả block nhóm → bảng thống kê cửa, đổi kiểu cửa, mẫu cửa nay cũng nhận cửa tự do đã đóng vào block tầng (F 1615).

## Lượt 2 — xref đã gỡ vẫn bị báo
- Ảnh toast: "Chưa ghi được xref — MB_KT_T1_v2: không còn xref này trong bản vẽ tổng" (người dùng đã gỡ / chuyển bản chèn xref đó). Gốc: sửa cửa chờ ghi lưu theo TÊN block
  (NOD `TPA_XREF_NORMALIZE`); block mất → mục vẫn còn sửa → nút Cập nhật xref sáng, bấm thì `WriteLoadedXref` báo lỗi mỗi lần.
- Sửa: Core `XrefModelRules.AdoptOrphanEdits` (mục đã gỡ cùng file với block còn → chuyển sửa sang, sửa của block còn giữ trước) + `Pending` (chỉ đếm sửa ghi được); Cad
  `XrefModels.FileKeys` (public; xref chưa tải → đường dẫn lưu tính từ file tổng), `EntryKeys`, `PendingEdits`; `Collect` gộp cả sửa của mục đã gỡ cùng file (vẫn hiện trên
  file tổng). `TPA_XREF_UPDATE`: chuyển trước (một giao dịch có khóa), chỉ ghi mục còn block; mục gỡ hẳn để yên, không báo. Test Core 1 ca.
- AutoCAD 2021 thử: file tổng gắn `x`, NOD có sửa dưới `x_v2` (đã gỡ, cùng file) + `GONE` (file khác) → Tag cửa hiện cao 2400 (sửa của `x_v2` vẫn hiện); Cập nhật xref →
  "đã ghi và tải lại xref x", không cảnh báo; NOD: `x_v2` rỗng, `GONE` giữ nguyên; mở file xref: cửa tự do D3 cao 2400, mã gốc, đúng chỗ / bản lề / phía mở.

## Kiểm tra
- Test Core 2155 xanh (thêm 4 ca `FreeDoorsTests`, 1 ca `XrefModelsTests`); build 2021 + 2025 xanh.
- AutoCAD 2021 thử riêng (thư mục scratchpad, không đụng AutoCAD người dùng): xref tự dựng — tường + cửa lùa trong khe + cửa đi đứng riêng → Chuẩn hóa cửa ra 2 cửa tự do; file tổng
  gắn xref 2 lần (tên `x_v2` và `x`): Tag cửa quét cả vùng → 4 ký hiệu đúng chỗ, mã `…@2C8`, `…@2E5`, `…@2C8@2AE`, `…@2E5@2AE`; Tag cửa bấm nét cánh cửa ở bản chèn thứ hai → 1 ký
  hiệu đúng cửa đó.
- CHƯA: mini panel khi bấm chuột, Cập nhật xref ghi vào file, nút Sửa vị trí → F 1611–1614.
