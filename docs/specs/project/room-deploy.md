# Triển khai phòng (Room BIM Generator) — tab "Triển khai"

Trạng thái: TK1–TK5 đã code (02/11), chờ người dùng thử một lần trên AutoCAD. ADR-0015. Kế hoạch gốc: người dùng gửi 02/11 ("PHÁT TRIỂN 1 tab mới… TRIỂN KHAI PHÒNG NHANH").

## Người dùng chốt (02/11)

1. **Dùng mô hình BIM chung** của TP-Arch (tường + cửa / cửa sổ / lỗ mở, dầm, sàn, cột, phòng, tầng) — KHÔNG làm bộ dữ liệu riêng mỗi phòng. Triển khai phòng
   = tạo bản vẽ (mặt bằng phòng + 4 mặt đứng nội thất) từ mô hình đó → mọi hình một nguồn; sửa cửa ở đâu cũng là MỘT cửa, ⟳ là mọi hình cập nhật.
2. **Polyline chưa có tường quanh** → dựng tường bao (kiểu tường chọn), thân tường PHÍA NGOÀI polyline (polyline = mặt trong thông thủy), tự nối góc.
3. **Mặt bằng điện / đèn – công tắc / máy lạnh để chặng sau** (chưa có đối tượng điện — cần thư viện ký hiệu điện riêng).

## Quy trình người dùng (đích cuối TK3)

Tab Triển khai → **Triển khai phòng** → chọn phòng có sẵn HOẶC polyline → bảng giữa màn hình (thông số + xem trước mặt bằng + 4 mặt đứng, vẽ từ đúng kết
quả sẽ tạo) → chỉnh → **Triển khai** → mặt bằng phòng + 4 mặt đứng + ký hiệu mặt đứng ở tâm phòng; ⟳ cập nhật khi mô hình đổi.

## Chặng

| Chặng | Nội dung |
| --- | --- |
| TK1 | Phòng từ polyline + phân tích hình học + tường bao — **đã code 02/11** |
| TK2 | Mặt đứng nội thất (SectionCutter giới hạn sâu, lọc theo phòng) + mặt bằng phòng (cắt theo đa giác) + ký hiệu mặt đứng + ⟳ — **đã code 02/11** |
| TK3 | Tab Triển khai + bảng Triển khai phòng có xem trước trực tiếp — **đã code 02/11** |
| TK4 | Mặt bằng theo kịch bản (tường xây / lát sàn / trần / nội thất) cắt theo phòng + đặt vào khung bản vẽ — **đã code 02/11** |
| TK5 | Mẫu triển khai phòng (lưu / nhân bản / nhập / xuất, mặc định) — **đã code 02/11** |
| Sau | Mặt bằng điện + thư viện ký hiệu điện; bấm cửa trên mặt đứng → mini panel cửa; mặt đứng trải phẳng tường cong; hốc / tủ âm / hộp gen |

## TK1 (đã code 02/11)

- **Core `Interior/RoomGeometry`** (test `RoomGeometryTests`):
  - `Validate(points, closed, bulges)` — lỗi tiếng Việt: chưa khép kín (polyline mở có điểm cuối trùng đầu coi như kín), < 3 đỉnh, cạnh < 50 mm, tự cắt (vị trí),
    diện tích < 0,1 m². Không tạo phòng / tường khi có lỗi.
  - `Densify(points, bulges)` — cạnh cung chia dây cung võng ≤ 0,5 mm (như tường cong); `Analyze` gộp lại thành cung thật (`ArcFit`).
  - `Analyze(boundary)` → `RoomAnalysis`: điểm ngược chiều kim đồng hồ, diện tích / chu vi (cung thật), tâm (`Polyline2.Centroid`, chung với sàn), cạnh
    (`RoomEdge`: dài thật, hướng, pháp tuyến ra ngoài, cung), dạng (`Rectangle` / `Orthogonal` / `Polygon` / `Curved`), trục chính (phương cạnh dài nhất,
    về [−45°, 45°)).
  - **4 mặt đứng gợi ý** (`PickElevations`): A trên, B phải, C dưới, D trái theo trục chính — mỗi phía cạnh DÀI NHẤT có pháp tuyến ra ngoài lệch ≤ 45°; phía
    không có cạnh → bỏ. Không coi phòng nào cũng chữ nhật: phòng xoay, chữ L, đa giác, có cung đều chạy. `PickEdge` cho người dùng chọn cạnh bất kỳ.
  - `LabelPoint` — điểm đặt tag nằm TRONG phòng (chữ U / L: tâm rơi ngoài → giữa đoạn trong dài nhất qua tâm).
- **Phòng** (`tpa.room`, không tăng phiên bản — thêm trường có mặc định): `FixedBoundary` (⟳ / `TPA_ROOM_UPDATE` không tìm lại biên theo tường, chỉ cập nhật
  cos), `FloorFinishThickness` (mặc định 50), `CeilingThickness` (0 = không vẽ dày); `StructuralFloorElevation`, `CeilingElevation`.
- **`TPA_ROOM_FROM_PLINE`** (module Nội thất, ribbon "Phòng từ polyline"): chọn polyline kín → kiểm tra → phòng biên cố định tại tầng đang vẽ (tên / hoàn thiện
  mặc định như Đặt phòng, cao trần theo tầng); chỗ đã có phòng → bỏ qua + báo. Polyline giữ nguyên.
- **`TPA_WALL_AROUND`** (module Tường, ribbon "Tường bao phòng"): chọn polyline kín → kiểm tra → MỘT tường kín theo kiểu đang chọn, ngược chiều kim đồng hồ →
  vẽ từ mép trái, thuận chiều → mép phải (thân tường luôn phía ngoài), giữ cung, tự nối. Polyline giữ nguyên.

## TK2 — mặt bằng phòng + mặt đứng nội thất (đã code 02/11)

- **Dữ liệu** `tpa.roomdeploy` v1 (Core `Project/RoomDeploy.cs`) trên block khung có tên `TPA_TK_PHONG_<băm mã>`: mã phòng, tên riêng, tỷ lệ (mặc định 1:50), bố trí
  (`around` quanh mặt bằng / `row` hàng ngang), khoảng cách (0 = 6 × cao chữ), mặt đứng (tên, chỉ số cạnh, hướng nhìn, bật), hiện dim / cos / tên hình / mã cửa,
  kịch bản mặt bằng thêm (TK4), handle khung bản vẽ (TK4), tên mẫu đã dùng (TK5). KHÔNG lưu hình — ⟳ vẽ lại toàn bộ. Khung không phải đối tượng BIM: không đóng
  vân tay (như bản vẽ kịch bản), `ViewCategories.ForDataType` = "" → không bị chép vào trích đoạn / kịch bản / bộ triển khai khác.
- **Hình học ở Core** `RoomDeployRules.Build(input, deploy, cao chữ, kịch bản)` → `RoomDeployDrawing` (từng hình: nét cắt / nhìn thấy / mảnh / nét đứt, vùng tô, vết
  tường – cột cho xem trước, chữ, dim, ký hiệu cos, tên hình, khung bao, chỗ đặt). Lớp Cad vẽ kết quả này, bảng WPF vẽ CHÍNH kết quả này → xem trước = bản vẽ.
  Test `RoomDeployLayoutTests`.
- **Toạ độ mô hình**: phòng thuộc lưới (điểm tag trong khung bao lưới) → quy về toạ độ lưới như mặt cắt (`LocalSolids(useGrids)`) để thấy dầm / sàn tầng trên;
  không lưới → toạ độ thật.
- **Mặt đứng** (mỗi mặt đứng bật): đường nhìn song song cạnh chọn, ở NỬA chiều sâu phòng tính từ giữa cạnh (tia vào trong phòng tới biên đối diện — phòng chữ L
  vẫn nằm trong phòng), nhìn ra cạnh. `SectionCutter.Build(…, maxDepth)` mới: khối có điểm gần nhất sâu hơn bề sâu phòng + 50 bị bỏ (không thấy phòng sau tường).
  Tường hai bên bị cắt (tô đặc + nét đậm), tường cạnh nhìn thấy (nét mảnh, lỗ cửa), dầm / sàn tầng trên bị cắt. Cắt dải cao độ [sàn kết cấu − 300, cos tầng
  trên + 300]. Vẽ thêm: sàn hoàn thiện (nét đậm), mặt sàn kết cấu (khi có lớp sàn), trần (+ mặt trên tấm trần nét đứt khi có dày trần), mã cửa trên tường nhìn
  thấy, dim ngang (mép trong tường → mép cửa → … → mép trong, + tổng), dim đứng (sàn → bậu → đỉnh cửa → trần, + tổng), cos sàn + cos trần, tên "MẶT ĐỨNG A".
  Toạ độ khung: X dọc mặt đứng (nhìn từ trong phòng: bên trái là bên trái người đứng nhìn), Y = cos − cos sàn hoàn thiện.
- **Biên đổi** → `ResolveElevations`: cạnh cũ còn đúng hướng (lệch ≤ 20°) → giữ; không → cạnh có hướng gần nhất (≤ 45°, ưu tiên dài) + cảnh báo; không còn
  cạnh nào → tắt mặt đứng + cảnh báo.
- **Mặt bằng phòng**: chép nét mặt bằng thật quanh phòng (mọi đối tượng trừ khung) vào block lồng, dời về chỗ hình, XCLIP theo biên nới bề dày tường dày nhất
  sát phòng + 50; vẽ thêm biên phòng (nét mảnh), dim chuỗi đỉnh + tổng theo trục chính phòng (dưới + trái), **ký hiệu mặt đứng** tại điểm tag (vòng tròn + mũi tên
  tô đặc theo hướng nhìn + chữ A/B/C/D), tên "MẶT BẰNG <số> <TÊN>".
- **Xếp hình** "quanh mặt bằng": A trên, B phải, C dưới, D trái (theo phía của hướng nhìn), đẩy ra tới khi không chồng; "hàng ngang": nối tiếp, chân thẳng
  hàng mặt bằng. Mặt bằng kịch bản (TK4) xếp thành hàng bên phải.
- Chữ / dim / ký hiệu cos theo tỷ lệ của bộ (cao chữ giấy × tỷ lệ, kiểu dim `TPA_DIM_<tỷ lệ>`); hình vẽ đúng kích thước thật.
- **⟳** (`TPA_VIEW_UPDATE`, mọi lệnh tự ⟳): `ViewUpdater.UpdateAll` vẽ lại mọi bộ sau bản vẽ kịch bản. Phòng đã xóa → giữ hình cũ + cảnh báo.

## TK3 — tab Triển khai + bảng có xem trước (đã code 02/11)

- **Tab "Triển khai"** (ô `deploy` trên thanh icon, giai đoạn Bản vẽ, sau Khung nhìn): nút chính **Triển khai phòng**; nút phụ **Phòng** (từ polyline) và **Tường
  bao**; icon ⟳ cạnh tên tab; nhóm **Mẫu** (danh sách mẫu trên máy: đặt mẫu cho phòng mới, xóa). Ribbon "Triển khai phòng".
- **`TPA_ROOM_DEPLOY`**: chọn tag phòng, polyline kín (chỗ đó đã có phòng → dùng phòng đó; chưa → phòng nháp biên cố định ở tầng đang vẽ) hoặc khung triển khai có
  sẵn (sửa lại) → **bảng giữa màn hình** (mẫu bảng Tầng & cao độ):
  - Mẫu (TK5) · Phòng: số + tên, cao trần, hạ cos sàn, lớp sàn, dày trần (+ tóm tắt diện tích / chu vi / dạng) · Mặt đứng: 4 dòng bật / tên / cạnh ("Cạnh 3 ·
    4000") · Mặt bằng thêm (TK4) + "Đặt vào khung bản vẽ" · Hiển thị: kích thước, cos, tên hình, mã cửa; bố trí, tỷ lệ, khoảng cách · Cửa trong phòng: rộng /
    cao / bậu sửa được · Tường bao (chỉ khi polyline chưa có tường): bật + kiểu tường.
  - Xem trước bên phải: đổi ô nào vẽ lại ngay; bấm một hình = phóng to, bấm lần nữa = cả bộ.
  - Chân bảng: dòng nhắc (cảnh báo dựng hình / kết quả mẫu; lỗi đỏ thay chỗ) + Hủy + **Triển khai** (sửa khung có sẵn: **Cập nhật**).
- Bấm Triển khai → ghi mô hình qua dịch vụ (module Công trình không ghi thẳng dữ liệu module khác): **`IWallBuilder.BuildAround`** (module Tường, cùng quy tắc
  `TPA_WALL_AROUND`) → **`IRoomBuilder.CreateRoom / SaveRoom`** (module Nội thất, vẽ lại tag + bảng phòng) → **`IWallBuilder.EditOpening`** (rộng giữ khoảng tới
  nách gần — quy tắc ResizeCenter, cao, bậu) → bấm điểm đặt → khung. Cả lệnh một bước UNDO.
- Thiết lập bảng nhớ trên máy (quy tắc 22, `ToolState`): `deploy.layout / scale / gap / showDims / showLevels / showTitles / showCodes / templates / withSheet /
  wallType`, thư mục nhập / xuất mẫu `deploy.presets.folder`; nhóm thu gọn `deploy.dialog.*`.

## TK4 — mặt bằng theo kịch bản + khung bản vẽ (đã code 02/11)

- Nhóm "Mặt bằng thêm": mỗi kịch bản bản vẽ của file (`ViewTemplateStore` — kiến trúc, nội thất, lát sàn, trần…) được chọn → một mặt bằng phòng nữa trong khung:
  chép theo hạng mục của kịch bản (`ViewCategories` / `EntityCategory`) + lớp phủ hatch sàn / trần (`AddRoomOverlay`) của kịch bản, cắt theo biên nới như mặt
  bằng phòng, tên "<TÊN KỊCH BẢN> <số> <TÊN PHÒNG>". Kịch bản đã xóa → bỏ hình + cảnh báo.
- "Đặt vào khung bản vẽ" (chỉ khi tạo mới): khổ vừa đủ ở tỷ lệ của bộ (`SheetFit.Choose`), điểm bấm = góc trái dưới khung, bộ nằm giữa vùng vẽ; khung tạo qua
  `ISheetPlacer` NGOÀI transaction, nhóm "Triển khai phòng", handle ghi vào bộ.

## TK5 — mẫu triển khai phòng (đã code 02/11)

- Core `RoomDeployPresets` (test `RoomDeployPresetTests`): mẫu = bố trí, tỷ lệ, khoảng cách, hiển thị, kịch bản (THEO TÊN — mã kịch bản khác nhau giữa các file),
  đặt khung bản vẽ, cao trần / lớp sàn / dày trần gợi ý (≤ 0 / < 0 = giữ của phòng). Lưu (trùng tên → thay), sửa ô Tên rồi Lưu = đổi tên, nhân bản ("tên (2)"),
  xóa, mẫu cho phòng mới (mở bảng cho phòng mới tự áp), nhập (gộp, trùng tên thêm hậu tố) / xuất file .json.
- File `%AppData%\TPArch\RoomDeploy\presets.json` (cập nhật tool không xóa). Hộp chọn file mở thư mục lần trước → thư mục bản vẽ, chọn sẵn file mới nhất.
