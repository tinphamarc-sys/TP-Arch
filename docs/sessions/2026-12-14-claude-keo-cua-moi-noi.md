# 2026-12-14 — Claude — Kéo cửa từ mọi nơi (block, hình triển khai, xref nối mã hai chiều)

**Nhánh:** `claude/keo-cua-o-mau` (tiếp PR #110, nền main 0.4.2)

## Yêu cầu

"nâng cấp phần đặt cửa có thể lấy cửa từ bất cứ chỗ nào, hiện tại chỉ có thể kéo cửa từ bên trong file xref."

Hỏi 2 câu (ghi ở spec `walls/door-views.md` "Kéo cửa từ mọi nơi"):
1. Nguồn → "cửa đã chuẩn hóa của xref, trong block, cửa chuẩn hóa trong file làm việc bình thường, cửa trên hình triển khai, các cửa này cùng 1 mã thì là 1 block duy nhất
   được coppy ra, chứ không phải là block khác nhau."
2. Cửa kéo từ xref → "File tổng, nối mã 2 chiều".

## Đã làm

- Core: `Project/XrefDoorLinks` (`Resolve` kiểu cùng mã cho cửa xref, `RecordTypeChanges` ghi chờ "cả kiểu" cho xref, `Values`); test `XrefDoorLinksTests` (9).
  `TpaCommandNames.DoorDrag` / `XrefUpdate` (hai module gọi chéo).
- Cad: `Walls/DoorDrags` — cầu nối Project ↔ Walls (cửa xref cần kéo, mở panel cửa theo mã cửa).
- Walls:
  - `Services/NestedDoors`: dò cửa trong block (block ký hiệu / cửa tự do / thân tường quanh ô cửa + vùng cánh mở, sâu 3 cấp), tìm theo mã cửa trong mọi block, góc thế giới theo
    chuỗi bản chèn (lật → đảo hướng), mở panel;
  - `WallSelectionWatcher.SelectedNestedDoor` (một block được chọn, bỏ hình triển khai `TPA_REPR`); `WallEditSession.OpeningPin` giữ panel khi vùng chọn = block;
  - `SelectDoor` chọn lại block thay vì cửa trong block (sau sửa panel / mẫu); Dời → thông báo "mở block để dời";
  - `TPA_DOOR_DRAG`: nguồn xref (`XrefDragSource`) hoặc cửa trong file / block (`DragSource` + `WorldAngle`), lật theo bản chèn;
  - `DoorTypeStore.Write(…, linkXref)` → `Services/XrefTypeLinks.Record` (so kiểu cũ / mới, kiểu xref đang dùng → ghi chờ + thông báo nút "Cập nhật xref").
- Project: panel cửa xref có kéo (`PartnerOpeningQuickViewModel.DragRequested` → `DoorDrags.RequestXref` → `TPA_DOOR_DRAG`); `RoomDeployWatcher.SelectSource` bấm cửa trên hình
  triển khai → panel cửa nguồn qua `DoorDrags.ShowPanel`.
- UI: `DoorPanelModel.CanDrag` cho cả cửa xref; dòng "Kéo ra bản vẽ" trong chú thích ô mẫu chỉ khi kéo được.

## Thử

- `dotnet test`: 2259 đạt. Build 2021 + 2025.
- AI thử AutoCAD 2021 riêng (DLL thử `scratchpad/zzdoor` Test2.cs, file sao chép, không đụng AutoCAD người dùng):
  - x1 — block `ZZBLK` (tường + cửa D1) chèn xoay 90°: bấm thân tường / vùng cánh mở → panel cửa (phiên giữ block); kéo mặt bằng 2 cửa cùng block `…_CUA_D1_<băm>`, xoay 90°;
    lật bản lề trên panel → tường trong block đổi, panel giữ; `DoorDrags.ShowPanel` theo mã → đúng; kéo mặt đứng → `…_CUA_D1_MD`;
  - x2 — file tổng gắn X.dwg: kéo mặt bằng 2 cửa + mặt đứng 1 hình → kiểu D1 (mã kiểu của xref) vào file tổng kèm mẫu md; sửa Cao 2300 trên cửa file tổng → mọi cửa D1 file tổng
    2300 + chờ xref "cả kiểu" h=2300 (cửa xref đọc ra 2300); sửa cửa xref 2450 → kiểu + 3 cửa file tổng 2450 (block MD đổi theo); ảnh in đúng.
- Lỗi thấy khi thử, đã sửa: bấm thân tường trong block ngoài khung block ký hiệu cửa → không nhận ra cửa (thêm dò theo tường + vùng cánh mở); lệnh thử thiếu `UsePickSet` làm mất
  phiên (chỉ ở DLL thử).

## Soát code (agent cad-api-reviewer) → đã sửa

- Mã kiểu mặc định (D1…) giống nhau giữa các file → sửa kiểu ở file tổng ghi chờ ĐỦ thông số đè lên xref. Sửa: chỉ ghi phần đổi (Core `XrefDoorLinks.Changes`, test thêm 2).
- Quét / xóa mẫu cửa trong block thường → "cửa đang chọn không còn" (`WallSelection.All` chỉ Model + block nhóm). Sửa: đọc thêm theo handle + `NestedDoors.BlockWalls / BlockFreeDoors`
  ở mọi đường sửa kiểu (panel, bảng kiểu, mẫu, BEDIT, xref → file tổng) — cùng mã = một block cả trong block thường. Thử lại: xóa mẫu md trên cửa trong block → đổi, panel giữ;
  đổi cao cửa Model 2350 → 2 cửa trong block 2350.
- Bấm block mở mọi nét / tính khung bao mọi bản chèn lồng mỗi lần chọn (mục 33). Sửa: chỉ mục mỗi block (dấu danh sách id), bỏ block không có dữ liệu trước khi tính khung bao;
  bỏ block vô danh (hình trích đoạn / kịch bản chép có tường mang dữ liệu).
- Bản chèn block thường không vẽ lại tới khi REGEN → `GroupBlockSpaces.RefreshChain` (lên tới Model). Góc kéo theo bản chèn đã bấm (`WorldAngle(preferred)`). `XrefTypeLinks`
  dùng `XrefModels.ReadShared`. Yêu cầu kéo cửa xref cũ bị bỏ khi kéo từ panel thường.
- Không sửa: thông báo "Cập nhật xref" hiện trước Commit (giao dịch hỏng hiếm, chỉ là thông báo); lật bản chèn xref (ghi giới hạn).

## Chưa kiểm / giới hạn

- Thao tác chuột thật: F 1716–1725 (và F 1706–1715 của phần trước).
- Cửa tường lật bản lề dùng block đối xứng khác băm (như trước). Kéo từ xref bị MIRROR không tính lật. Cửa trong block không dời bằng panel. Cửa đối tác thô chưa kéo được.

## Việc tiếp theo

- Người dùng thử F 1706–1725 trên nhánh `claude/keo-cua-o-mau`; xanh → gộp PR #110.
