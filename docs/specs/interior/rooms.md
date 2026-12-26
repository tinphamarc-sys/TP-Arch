# Phòng (R4a)

Module `TPArch.Module.Interior`, tab **Nội thất** (chặng DỰNG HÌNH, ADR-0007). Core `TPArch.Core.Interior/Rooms.cs`.

## Dữ liệu phòng (`tpa.room` v1)

Id, Number (P1, P2… — `RoomRules.NextNumber`), Name, Boundary (đa giác ngược chiều kim đồng hồ), LabelX / LabelY (điểm tag = điểm "hạt
giống" để tìm lại biên), LevelId, LevelElevation (cos tầng), FloorOffset (hạ / nâng cos, vd. −20 WC), CeilingHeight (cao thông thủy tới trần,
mặc định cao tầng − 400, tối thiểu 2200), FloorFinish / WallFinish / CeilingFinish (chữ tự do, có gợi ý).

- Tag = block có tên `TPA_PHONG_…` đặt TẠI ĐIỂM TAG (tên đậm + diện tích; các thông số khác là thuộc tính ẩn), dưới tag là ký hiệu cos riêng (spec project/room-deploy câu 23). Chữ theo ⚙ Tiêu
  chuẩn. Biên KHÔNG vẽ — bấm mép tường không chọn nhầm phòng.

### Tên phòng sửa tự do (13/12, làm lại 26/12 — AGENTS mục 29, 37)

Chữ ở đâu, nghiêng bao nhiêu, to nhỏ thế nào là do người dùng để; bấm ⟳ không trả về. Tool chỉ đọc ra người dùng vừa làm gì (Core `RoomTagMoves`, `RoomCarry`, `RoomRegions`):

| Người dùng làm | Phòng |
| --- | --- |
| Dời / xoay / lật / phóng riêng TÊN, chữ còn trong phòng | Chỉ chữ đổi; biên, diện tích, bảng thống kê, bộ triển khai đứng yên (không dò lại gì) |
| Dời cả tường (hoặc nét CAD) lẫn tên | Cả phòng đi cùng: biên, trần, len, phào; diện tích giữ, SCALE thì đổi theo |
| Kéo tên ra ngoài, chỗ đó đã là phòng khác hoặc không có vùng kín | Vẫn là phòng cũ, chữ để bên cạnh (phòng nhỏ); kéo tường thì diện tích vẫn theo |
| Kéo tên sang vùng kín chưa có tên | Thành phòng đó (vùng tường tool hoặc nét CAD) |
| COPY / dán tên | Phòng mới tại chỗ dán, có cos riêng |
| Dời riêng cos | Cos giữ khoảng cách mới so với tên, đi theo tên ở những lần sau |
| Xóa tên | Xóa phòng, cos mất theo; OOPS / cắt rồi dán → đúng tên và cos cũ |
| EXPLODE / đóng block tên | Hết phòng; chữ, ký hiệu cos ở lại là nét của người dùng |
| Tag chuyển sang layer khác | Giữ layer đó; còn ở layer tool đặt thì theo ⚙ Tiêu chuẩn |

### Diện tích đi theo tường (26/12)

- Tường vừa kéo, dời, thêm, xóa, đổi bề dày (bằng tool hay bằng lệnh AutoCAD) → chỉ những phòng cạnh chỗ đó dò lại biên, diện tích trên tên + bảng thống kê đổi theo, cùng một bước Ctrl+Z với thao tác vừa
  rồi. Đổi cửa, màu, kiểu mà mặt tường y nguyên → không dò.
- Tường kéo lấn qua chữ: phòng vẫn là vùng chứa phần lớn phòng cũ, không nhảy sang phòng bên; hai phòng không nhận cùng một vùng khi còn chỗ khác hợp hơn.
- Vách giữa bị xóa: hai tên cùng ghi diện tích của phòng gộp.
- Quanh phòng không còn kín: giữ diện tích cũ, báo một lần (không ghi gì vào bản vẽ).
- Tường cạnh phòng bị EXPLODE / đóng block mà nét còn đúng chỗ: phòng giữ nguyên, cả khi ⟳ (`Room.CadSides`), tới khi nét đi hoặc tường tool khép lại.
- Phòng theo nét CAD / polyline: kéo nét CAD không tự tính lại (dời tên hoặc đặt lại phòng).

## Biên phòng

- Nét = HAI MẶT lõi của mọi tường cùng tầng (tường chưa có tầng cũng tính; gấp khúc / khép kín). Cửa không làm hở phòng (tính theo đường
  tường, không theo nét đã cắt cửa). Lớp trát chưa trừ (thông thủy theo lõi).
- Tường vùng tự do (tường xref bám nét gốc — xiên, bậc; spec project/xref-normalize câu 12) → nét = ĐƯỜNG BAO THẬT của tường, không phải trục ± nửa bề dày
  trung bình (04/12, ảnh thử ABC: biên phòng xiên lệch vào phòng tới 140 mm → mặt cắt sàn / trần / dim dừng hụt, hở khe với tường cắt).
- `RegionFinder` (dùng chung với sàn R3c): kéo dài nét = bề dày tường lớn nhất, tách tại giao điểm, bỏ nhánh cụt, vùng kín nhỏ nhất chứa
  điểm tag.

### Phòng trên nét CAD (tường không phải của tool — V1, sửa 24/12 sau khi người máy đo trong AutoCAD)

- Không có / chưa khép tường tool → vùng kín của nét CAD quanh điểm bấm (`Editor.TraceBoundary`, biên cố định).
- **Cửa vẽ bằng nét CAD**: AutoCAD đi men theo cánh + cung mở cửa → phòng 12,00 m² ghi 11,36 m², cánh vẽ dày 40 thì cả phòng bị từ chối. Core `DoorSwings` tìm cung cửa
  (R 300–1600, quay 15–135°, có bản lề ở đầu tường / má cửa; cửa hai cánh; cửa ở góc phòng; mở vào hoặc mở ra) rồi khép ô cửa theo mặt tường. Cung khác (tường cong, quầy bo góc) giữ nguyên.
- **Không phải biên phòng → bỏ qua lúc dò**: chỉ trần, len, trần giật cấp, đồ, lưới trục, hatch, chữ, dim, ký hiệu, thiết bị, khung tên (`LayerIds.SkippedForRooms` theo ⚙ Tiêu chuẩn). Layer dùng chung
  với tường / cửa và layer 0 không bao giờ bị bỏ. Tắt layer trong một giao dịch rồi hủy (`LayerMute`): bản vẽ, màn hình, Ctrl+Z không đổi.
- **Chỉ trần / len vẽ trước tag tự gắn phòng** khi đặt tag (chỉ cái đang ở chế độ Phòng; Tự do không bao giờ bị gắn) — spec `ceiling-molding.md`. COPY cả phòng: chỉ, len chép theo thuộc phòng mới.

## Lệnh

- `TPA_ROOM_PLACE`: bảng nhỏ "Đặt phòng" (Tên, Sàn, Tường, Trần — nhớ trong phiên). Bấm trong phòng → phòng mới, số tự đánh; chỗ đã có phòng
  cùng tầng → báo; không có vùng kín → báo. Enter xong.
- Bấm tag (chỉ phòng) → bảng nhỏ "P2 · Phòng ngủ": Tên (+ ô số), dòng S / chu vi / DT tường, Sàn / Tường / Trần, Hạ cos, Cao trần, Xóa;
  biên các phòng đang chọn sáng xanh (transient). Đổi ô = `TPA_ROOM_QUICKEDIT` (nhiều phòng: không đổi số).
- `TPA_ROOM_UPDATE`: tính lại biên + cos tầng mọi phòng, vẽ lại tag + bảng. Tự chạy khi bấm ⟳ vẽ lại tường. Lệnh khác làm tường đổi → `TPA_ROOM_WALLS_AUTO`, chỉ phòng cạnh đó.
- `TPA_ROOM_SCHEDULE`: bảng CAD STT | SỐ | TÊN PHÒNG | DT (m²) | CHU VI (m) | SÀN | TƯỜNG | TRẦN | COS + TỔNG (số phòng, DT, chu vi);
  T = chỉ tầng đang vẽ. Tự vẽ lại sau mọi lệnh phòng.

## Khối lượng

Diện tích = diện tích biên; chu vi; DT hoàn thiện tường = chu vi × cao trần (chưa trừ cửa); thể tích = DT × cao trần.

## Kiểm thử

Core `tests/TPArch.Core.Tests/Interior` (`RoomTests`, `RoomRegionsTests`, `RoomTagMovesTests`, `RoomLevelMarkFollowTests`); AutoCAD: test guide F dòng 189–200; robot `tu-do-ten-phong*`, `tu-do-dien-tich`,
`phong-net-cad`.

- R6a: diện tích tường trên bảng nhỏ phòng đã trừ cửa (`RoomRules.WallArea(room, walls)`, spec walls/door-schedule.md).
