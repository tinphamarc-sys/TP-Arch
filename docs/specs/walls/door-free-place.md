# Đặt cửa tự do — spec (demo + 7 câu, người dùng chốt 22/12)

Trạng thái: **Phần 1 đã code 22/12** (hút, bản lề, Tab 3 ô, W, 5 ô mã + 1–5, bỏ mũi tên — chưa thử AutoCAD, F 2040–2050) · phần 2 (nét CAD / xref) + phần 3 (cửa đứng riêng) chưa · Lệnh: giữ `TPA_OPENING_ADD` (nút "Đặt cửa", tab Vẽ › Cửa) — nâng cấp, không thêm nút · Demo:
`docs/reference/dat-cua-tu-do/demo-dat-cua-tu-do.html` · Nền: spec `opening.md` (đặt cửa kiểu Revit), `door-codes.md`, `door-views.md`, AGENTS mục 16, 21, 29, 32, 34.

## Lời người dùng (22/12)

"lên demo nghiên cứu nâng cấp nút đặt cửa tự do hơn, dễ dùng hơn, cho tôi xem demo"

## Chỗ gò bó tìm được (code hiện tại)

- `WallCommands.AddOpening`: bản vẽ không có tường TP-Arch → "chưa có tường TP-Arch nào", dừng lệnh (trái AGENTS mục 34 "vẽ trước, định nghĩa sau").
- Đổi mã cửa lúc đặt chỉ qua ô Kiểu (danh sách thả) trên mini panel.
- Hút: EQ (G) + làm tròn 10 cố định; không thẳng hàng cửa khác, không "cách nách".
- Bản lề lúc đầu theo lần trước — thường phải F ngay.
- Phím mũi tên ←→↑↓ làm cùng việc với F / V (hai phím một việc — trái mục 16).

## Các lựa chọn đã chốt (22/12, hỏi từng câu sau demo)

| # | Câu | Chốt |
| --- | --- | --- |
| 1 | Tường chỉ là nét CAD / xref | **Cắt nét thật**: cắt hở 2 nét tường đúng ô cửa + vẽ má cửa, tool ghi bản gốc (như chỉ trần che nét thấy — `MoldingTrims`); xóa / dời cửa → nét liền lại; nét người dùng đã tự sửa thì giữ + báo. Xref (file khác) không cắt được → chỉ đặt block cửa đè lên |
| 2 | Chỗ trống (chưa có tường) | **Cửa đứng riêng**: cửa đi theo chuột (R xoay 90°), ra cửa có mã / mini panel / thống kê; vẽ tường tool đi qua sau → cửa tự gắn vào tường (thành `WallOpening`) |
| 3 | Bản lề lúc bắt đầu rê | **Sát nách gần** (cửa mở áp tường; rê sang nửa kia tự đổi), F lật; gạt "Bản lề sát nách" trên panel để tắt (nhớ trên máy) |
| 4 | Đổi mã lúc đặt | **5 ô hình gần đây + phím 1–5, GIỮ ô Kiểu (danh sách thả)** để chọn mọi mã |
| 5 | Hút "mép cách nách 100" | **Đổi được trong ▸ Nâng cao** (mặc định 100, gõ 0 = tắt), nhớ trên máy |
| 6 | Dời / đổi rộng / lật sau khi đặt | **Giữ như hiện tại** (nút Dời trên panel → lệnh rê lại; rộng gõ trên panel; Lật / Vào-ra trên panel). Không làm grip trên cửa |
| 7 | Phím mũi tên | **Bỏ** — chỉ F lật bản lề · V vào / ra (đổi được ở ⌨ Phím tắt); mũi tên trả lại AutoCAD |

Có trong demo, người dùng không phản đối (AI đề xuất, làm luôn):
- **Tab vòng 3 ô** trên dim tạm: nách gần → **rộng cửa** → nách bên kia (Enter ở ô nách = đặt luôn như K / Tab cũ; Enter ở ô rộng = đổi rộng, cửa thành Riêng, vẫn rê tiếp).
- **W hai mép**: bấm mép thứ nhất, mép thứ hai trên cùng tường → rộng = khoảng giữa (làm tròn 10), đặt luôn (Riêng).
- **Hút**: EQ (G, như cũ) · **thẳng hàng tâm cửa trên tường song song** (nét dóng xanh, ≤ 80 mm) · **mép cách nách** (câu 5) · **bước kéo 10 / 50 / 100** (ô trên panel, nhớ máy).
- Dim tạm vẽ phía KHÔNG có cánh (không đè cung cửa); cửa sổ / ô thủng theo phía con trỏ.

## Cách làm (dùng lại đường đã có — AGENTS "tận dụng")

- Cửa trên tường tool: giữ nguyên `OpeningPlacementJig` / `OpeningPlacementSolver` (station, nách, EQ); thêm luật hút + bản lề vào Core solver (có test); bỏ `BindKey(VkLeft…)` trong
  `KeyHook.ForDoor`.
- Nét CAD: nhận cặp nét song song (LINE / polyline đoạn thẳng, cách 40–600 như `RawPlanSolids` của triển khai phòng nền đối tác) làm "tường tạm" cho jig; đặt = block cửa (cùng block mã cửa
  `ToolBlocks`, mẫu 3 mặt) + cắt nét theo kiểu `MoldingTrims` (ghi "t:" bản gốc trong dấu cửa). Xref / block: chỉ block cửa đè, không cắt.
- Cửa đứng riêng: block cửa có dữ liệu (như cửa kéo ra ở Model mà bảng Mã cửa đã đếm "File"); vẽ tường tool cắt qua → bước đồng bộ sau lệnh gắn cửa vào tường (giữ id, mã, Riêng).
- Mini panel: thêm hàng 5 ô hình (như Chỉ trần / Len — `MoldingTile`) trên ô Kiểu; Bước + EQ + "Bản lề sát nách" lớp ngoài; "Cách nách" vào ▸.

## Việc còn mở (hỏi khi code nếu cần)

- Cửa trên tường xiên / cong của nét CAD: lượt đầu chỉ đoạn thẳng.
- Thống kê / tag cửa đứng riêng và cửa trên nét CAD: dùng chung mã cửa; tầng gán theo AGENTS mục 34 (gán khi cần).

## Phần 1 — đã code (22/12)

- Core `OpeningPlacementSolver.Solve(…, OpeningSnapOptions)`: thứ tự hút **EQ → thẳng tâm cửa (≤ 80) → mép cách nách (bán kính 50) → bước**; `AlignStations` (cửa trên đoạn song song,
  lệch ≤ ~3°), `NearHinge` (bản lề sát nách, F đảo); `OpeningSpot.Aligned / NachSnapped / NearStart`. Test `OpeningPlacementTests`.
- Core `RecentList` (dùng chung với chỉ trần / len — `MoldingLibraryRules.Recent / Touch` gọi lại), `ToolActions.Edges` (W) + `Code1…Code5` (1–5) trong nhóm phím cửa.
- Nhớ trên máy (`WallsRuntime`): `walls.door.hingeNear` (mặc định bật), `walls.door.center`, `walls.door.nachOffset` (100), `walls.door.recent`; Bước kéo dùng chung `walls.snapStep`.
- Mini panel lúc đặt: `Views/DoorPlaceTiles` (trên ô Kiểu) + `Views/DoorPlaceOptions` (dưới) quanh `DoorPanel` chung; thứ tự ô đứng yên trong một lệnh (phím 1–5 không đổi nghĩa giữa
  chừng), kiểu chọn ở ô Kiểu chưa có trong hàng → lên ô đầu. Mã vừa đặt lên đầu danh sách cho lệnh sau.
- Dời cửa (TPA_OPENING_EDIT): giữ như cũ, không W / 1–5, bản lề theo cửa; Tab 3 ô dùng chung.
- Cửa sổ / ô thủng (ký hiệu không cung): dim tạm phía con trỏ như cũ.

## Thử (F)

`docs/user-guide/test-autocad-2021.md` F 2040–2050 (phần 1).
