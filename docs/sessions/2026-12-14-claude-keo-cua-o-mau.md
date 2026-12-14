# 2026-12-14 — Claude — Kéo cửa từ ô mẫu + BEDIT block cửa mặt bằng

**Nhánh:** `claude/keo-cua-o-mau` (nền main 0.4.2)

## Yêu cầu

"phát triển chức năng nhấn giữ vào hình minh họa cửa trên minitab có thể kéo được block cửa tự do ra, cửa này vẫn đúng là cửa của mã đó, chọn vào vẫn hiện minitab đồng bộ,
khi sửa block cửa này thì các cửa cùng mã sẽ thay đổi theo"

Hỏi 3 câu (AGENTS — chức năng mới), ghi ở spec `walls/door-views.md` "Kéo cửa từ ô mẫu":
1. Kéo từ ô nào ra gì → "kéo từ mb thì ra cửa mb, kéo mđ ra mđ, kéo mc ra mc".
2. Thả thế nào → "Thả rồi bấm điểm đặt" (X xoay, L lật, nhiều chỗ, Space xong).
3. Sửa block là gì → BEDIT nét trong block (cả block cửa trên tường).

## Đã làm

- Core:
  - `FreeDoor.View` + `FreeDoors.ViewOf` / `IsPlan` / `DragCopy`;
  - khung mẫu mặt bằng: `OpeningSymbol.PlanFrame` / `PlanShift` (`OpeningSymbolGeometry.PlanFrameOf`), `OpeningLocalSymbol` mang theo;
  - `DoorBlockInfo.Frame` / `ForSymbol`, `DoorSamples.FromBlockInfo` / `FromPlanBlock`;
  - `CommandPlacements.Elsewhere` thêm `TPA_DOOR_DRAG`;
  - test `FreeDoorDragTests` (8).
- Cad:
  - `DoorBlockRecords.SetSource`;
  - registry `DoorViewBlocks`;
  - `DoorSampleWriters` truyền thêm block vừa sửa;
  - `FreeDoorEntities.PlacedWall` và `XrefModels` chỉ lấy cửa mặt bằng.
- Walls:
  - `WallCommands.DoorDrag` + `FreeDoorJig`;
  - `WallRenderer.FreeDoorBlock`, block ký hiệu ghi `DoorBlockInfo`;
  - `OpeningSampleWriter` vẽ lại cả cửa tự do cùng kiểu, cửa nguồn mất → `SourceOf`;
  - bảng cửa lọc `IsPlan`;
  - lật md / mc trên panel = MIRROR bản chèn;
  - `PendingDoorDrag`, `DoorQuickViewModel.DragRequested`, host gửi lệnh.
- Project:
  - `ViewRenderer.ViewDoorBlock` đăng ký `DoorViewBlocks`;
  - `TPA_DOOR_BLOCK_SYNC` dùng `FromBlockInfo`.
- UI: `DoorPanel` nhấn giữ 3 ô mẫu (ngưỡng 2× ngưỡng kéo Windows, con trỏ 4 chiều, nhả ngoài panel → `DoorPanelModel.DragOut`), tooltip thêm một dòng.

## Thử

- `dotnet test`: 2248 đạt. Build 2021 + 2025.
- AI thử AutoCAD 2021 riêng: DLL thử `scratchpad/zzdoor`, file sao chép, AutoCAD của người dùng không đụng. Các ca:
  - 2 tường + 2 cửa S1;
  - kéo mặt bằng 3 cửa (X xoay, L lật): cùng block, đếm (`PlacedWall`);
  - kéo mặt cắt khi chưa có mẫu: từ chối;
  - gán mẫu mặt đứng → kéo 2 hình (L): block `_MD`, không đếm;
  - lật hình mặt đứng trên panel;
  - BEDIT block mặt bằng → sync: 5 cửa (2 trên tường + 3 kéo ra) sang block mới có nét thêm;
  - BEDIT `_MD` → hình đổi;
  - cửa nguồn mất (giả lập) → vẫn đọc;
  - U lùi lệnh kéo;
  - ảnh in đúng.
- Lỗi thấy khi thử, đã sửa:
  - lệnh kéo thiếu `CommandFlags.UsePickSet | Redraw`: cửa vừa đặt mất chọn, panel không hiện;
  - block mẫu `_MD` ghi mã cửa của bản chép tạm, nên BEDIT báo "không còn cửa nguồn". Sửa: ghi cửa nguồn thật, thêm `SourceOf` dự phòng;
  - lật md úp mặt: `Matrix3d.Mirroring(Line3d)` là phép xoay 180° trong 3D. Đổi sang `Mirroring(Plane)`.
- Agent soát giao diện:
  - con trỏ kéo có thể kẹt khi mất chuột trước ngưỡng, hoặc panel ẩn giữa lúc kéo. Sửa: reset ở `LostMouseCapture`, `Unloaded`, `IsVisibleChanged`; kiểm `IsMouseCaptured` + đúng ô;
  - tooltip dài: giữ câu cũ, thêm 1 dòng "Kéo ra bản vẽ: …";
  - nhả trên palette / ribbon cũng bắt đầu lệnh: chấp nhận, ghi spec (Esc thoát).
- Agent soát code AutoCAD, đã sửa:
  - jig không Dispose bản chèn tạm → `finally`;
  - lật khi đặt gán tỷ lệ −1 SAU vân tay / thuộc tính → `RenderFreeDoor(…, mirrored)`; lật trên panel đóng lại vân tay;
  - block MĐ / MC dựng lại theo tỷ lệ bản vẽ đè hình triển khai → cùng nội dung thì dùng nguyên;
  - đang ở không gian giấy → báo, không đặt;
  - `last` chỉ gán khi đặt được.
  Ghi giới hạn vào spec: chữ ngược khi lật hình có chữ; bản cũ đọc hình MĐ / MC thành cửa mặt bằng. Chạy lại thử AutoCAD 2021: kết quả như trước.
- Ghi chú: ký hiệu mặt bằng theo mẫu vẽ nét rời (polyline kín → 4 line), nên số hình mẫu tăng sau mỗi lần đọc lại. Hình học vẫn đúng, đây là cách vẽ có sẵn.

## Chờ người dùng

F 1706–1715 (nhấn giữ / kéo thật bằng chuột, BEDIT thật trong Block Editor).
