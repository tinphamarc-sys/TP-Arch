# Len chân tường — spec (demo + 7 câu, người dùng chốt 21/12)

Trạng thái: **Đã code 21/12, len theo cửa 24/12; người máy đã thử đường chính trong AutoCAD 2021 (F 2021–2025, 2028, 2147–2151, 2153–2158)** · Lệnh: `TPA_SKIRTING` (vẽ), `TPA_SKIRTING_EDIT` (mini panel),
`TPA_SKIRTING_SCHEDULE` (bảng), `_PICK` / `_BIND` / `_INSERT` như chỉ trần; đồng bộ sau lệnh dùng chung `TPA_CEILING_MOLDING_SYNC_AUTO`; tự chạy khi cửa đổi: `TPA_SKIRTING_DOORS_AUTO` · Demo: `docs/reference/len-chan-tuong/demo-len-chan-tuong.html`.

Cách làm (dùng lại đường Chỉ trần): len = `CeilingMolding` có `Place = "floor"` (cùng dữ liệu, cùng polyline mang dữ liệu, cùng bộ đồng bộ); hướng biên dạng theo
`MoldingPlaces.Away` (+1 = lên khỏi sàn); mặt bằng = nét mang dữ liệu nằm đúng trên đường vẽ (không gân); cắt cửa đi bằng Core `SkirtingRules` (`DoorGaps` / `Cut` / `Bridge`);
module có `MoldingTool.Ceiling / Floor` + `MoldingDrawState.For(place)` (khóa nhớ `interior.skirting.*` riêng), hai mini panel cùng XAML. Len cũ của triển khai phòng (ô Cao len,
nét len C1d, mắt "Nét len") đã bỏ; dữ liệu cũ (`Room.SkirtingHeight`, `SkirtingRuns`) giữ nguyên trong bản vẽ nhưng không còn vẽ.

## Lời người dùng (21/12)

"tận dụng lại công cụ vẽ chỉ trần để làm nút vẽ len chân tường, nằm trong mục Sàn trong tab công cụ vẽ, cho xem demo trước"

## Các lựa chọn đã chốt (21/12)

| # | Câu | Chốt |
| --- | --- | --- |
| 1 | Chỗ nút | Nhóm **Sàn** MỚI trên tab Vẽ, giữa Nội thất và Trần; nút **Len tường**. Tạo sàn vẫn ở Kết cấu. Nút hoàn thiện sàn sau này (lát gạch, nẹp…) vào nhóm này. |
| 2 | Qua cửa đi | MỌI cách vẽ (bấm điểm, N Từ nét, P Phòng) đi qua cửa đi / lỗ tường thì **tự dừng ở má cửa**; gạt **[Cắt cửa \| Liền]** trên panel (mặc định Cắt cửa, nhớ lựa chọn). Cửa sổ không cắt. |
| 3 | Nét mặt bằng | **MỘT polyline nằm TRÙNG nét mặt tường** (layer "Len chân tường" A_Len của ⚙ Tiêu chuẩn) — không gân, không nét đầu, không lệch vào phòng. Bỏ gạt Vát / Vuông và [Gân \| Viền] của chỉ trần. |
| 4 | Thư viện | Thư mục riêng **TP Arch › Thư viện › Len chân tường**, mã L1, L2…; cùng khối Thư viện trong panel như chỉ trần (bộ = thư mục con, ★, chip **Gỗ / Gạch / Nhựa / Nhôm**). |
| 5 | Triển khai phòng | Len vẽ bằng nút này **THAY HẲN** cách cũ: bỏ ô "Len (mm)" của phòng + nét len tùy chỉnh (C1d — `Room.SkirtingHeight` / `SkirtingRuns`, mắt "Nét len"). Muốn có len trên triển khai → vẽ len (P Phòng một lần bấm). Chưa có tag phòng: len vẽ bằng P luôn chờ và tự gắn khi đặt phòng (24/12, spec ceiling-molding.md). |
| 6 | Thống kê | Nút riêng **Bảng len** ở tab Thống kê, cùng mẫu Bảng chỉ trần (Mã · Tên · Vật liệu · Cỡ · Mã NCC · Dài · Đơn giá · Thành tiền + TỔNG); dài theo mặt tường, đã trừ khúc cửa. |
| 7 | Cos | Như chỉ trần, theo SÀN: ô Cos mặc định **±0.000** (mặt sàn hoàn thiện), gõ đổi tự do; gạt **Phòng** + bấm trong phòng → cos = mặt sàn hoàn thiện của phòng (đổi lớp sàn → len theo); **⌖ Nét sàn** trên mặt cắt gắn phòng như ⌖ Nét trần. |

## Giống chỉ trần (dùng lại — AGENTS "Tận dụng cái đã làm")

- Lệnh vẽ theo nhịp chỉ trần: bấm điểm như PLINE theo mặt tường / `N Từ nét` / `P Phòng` / `C Mặt cắt`, **nhớ cách vẽ lần trước** (AGENTS mục 22), F lật, U lùi, Enter / Esc xong.
- Mặt cắt, mặt đứng (25/12, spec `ui/draw-any-view.md` mục 10): bấm một lần giữa phòng là xong cả dải; trên mặt đứng len dừng ở má cửa, gạt Liền thì chạy suốt.
- Mặt cắt nhiều điểm: góc sàn – tường → các góc gấp → điểm cuối, cùng cos điểm đầu; đầu Cắt / Thấy / Cụt (C), góc gấp hiện hình len; nét đỉnh + nét bậc; len che nét thấy cạnh tường
  phía sau (cắt / trả nét như chỉ trần). Biên dạng gốc (0, 0) = góc SÀN – tường, x ra khỏi tường, y LÊN.
- Mini panel: tiêu đề "Len tường L1 · Gỗ phẳng" + dòng phụ; [Tự do | Phòng] … [Cắt cửa | Liền]; 5 mẫu gần đây; Cao · Dày · 🔒 · Cos; ▸ Thư viện; ▸ Nâng cao: Mã NCC + Giá.
- Polyline thường mang dữ liệu + vân tay, sửa tự do bằng lệnh AutoCAD, đồng bộ sau lệnh; chọn nhiều len sửa một lần. Kết quả từng lệnh (26/12): bảng "Sửa bằng lệnh AutoCAD" của spec
  ceiling-molding.md — trên mặt cắt, mặt đứng y như dải chỉ trần (bấm một nét là chọn cả dải); trên mặt bằng len chỉ có một nét nên SCALE không đổi Cao / Dày.
- Mẫu tool: L1 Gỗ phẳng 12×100, L2 Cổ điển 18×120, L3 Gạch cắt 10×100, L4 Nhựa vát 15×80, L5 Nhôm âm 10×60.

## Len theo cửa (24/12, robot tìm ra: dời cửa mà len vẫn hở chỗ cũ, chạy xuyên cửa mới)

Len gạt **Cắt cửa** luôn hở đúng ở cửa đi đang có. Cửa đi vừa dời / đổi rộng / xóa / thêm (bằng lệnh AutoCAD, bảng nhỏ hay lệnh của tool) → ngay sau lệnh đó, chỗ cửa cũ len liền lại, chỗ cửa mới cắt ra; Ctrl+Z một
lần lùi cả cửa lẫn len. Áp cho cửa trên tường TP-Arch và cửa đặt trên nét CAD, cả hai mặt tường. Bảng len và bản triển khai phòng theo cùng.

Chỉ đụng đúng chỗ cửa vừa đổi. Giữ nguyên:
- len gạt **Liền**, len mặt cắt, cửa sổ và lỗ tường không phải cửa đi như trước;
- đầu len người dùng đã kéo khỏi má cửa (quá 7 mm), khúc hở tự tạo, len bẻ vào má cửa;
- chỗ cửa cũ không còn tường (xóa cả tường) hoặc đã có len khác vẽ lấp;
- hai bên cửa là hai loại len: không gộp, khúc dọc tường kéo dài tới khúc kia.

Cách làm: `SkirtingDoorWatcher` nhớ chỗ cửa trong bộ nhớ (không thêm dữ liệu vào bản vẽ), sự kiện chỉ ghi mã đối tượng, lệnh xong đọc lại đúng tường / cửa vừa đổi rồi so trước – sau; có len bị ảnh hưởng mới gửi
`TPA_SKIRTING_DOORS_AUTO`. Tính ở Core `SkirtingDoors.Follow`. Khúc tách ra giữ layer, màu, cos của khúc gốc.

Chưa theo: cửa nằm trong xref; dời cả bức tường; cửa đổi khi bản vẽ mở mà chưa có TP-Arch (mở bằng máy đối tác) — gạt Liền rồi Cắt cửa để cắt lại theo cửa hiện có.

## Ghi chú kỹ thuật (để code)

- Dùng chung dữ liệu / bộ ghi / jig / panel / thư viện / bảng của chỉ trần, thêm "chỗ" (trần | sàn): biên dạng lật đứng, cos theo sàn, thư mục thư viện + mã + layer + chip theo chỗ.
- Phòng bằng nét CAD (24/12): cửa cũng là nét CAD → ô cửa tìm được lúc dò biên (Core `DoorSwings` → `SkirtingRules.FaceGaps`) thành chỗ len dừng; gạt Liền rồi Cắt cửa thì dò lại quanh tag.
- Mặt bằng len: polyline mang dữ liệu = đường mặt tường (không phần phụ); cắt ở cửa đi dùng lại luật đã có (`FinishRuns.Covered` — đoạn phủ trừ cửa đi).
- Triển khai phòng: đọc len như đọc chỉ trần (`ReadMoldings` → `RoomDeployInput`), bỏ đường len cũ (`SkirtingHeight` / `SkirtingRuns` / `FinishRunReader` phần len). Bản vẽ cũ có
  len kiểu cũ: triển khai không còn vẽ len cũ — báo một lần, vẽ lại bằng P Phòng.
