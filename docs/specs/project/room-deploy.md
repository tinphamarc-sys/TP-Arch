# Triển khai phòng (Room BIM Generator) — tab "Triển khai"

Trạng thái: TK1–TK5 đã code (02/11); làm lại TK6–TK12 theo review của người dùng (03/11, ADR-0016), chờ thử một lần trên AutoCAD (F 695–706).
Workflow v2 (08/11, mục cuối file): V1–V2 bấm 1 điểm trong phòng + V3 ký hiệu mặt bằng gốc + V4 mini panel đã code, chờ thử F 760–790; V5 chưa làm. ADR-0015, ADR-0016. Kế hoạch gốc: người dùng gửi 02/11 ("PHÁT TRIỂN 1 tab mới… TRIỂN KHAI PHÒNG NHANH").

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
| TK6 | Bộ = block neo + nét rời có thẻ nguồn XData, ⟳ giữ sửa tay, bộ cũ tự chuyển, bấm nét → cấu kiện gốc, tự vẽ lại sau khi sửa — **đã code 03/11** |
| TK7 | Mặt cắt diện tường A–D: sàn kết cấu + lớp hoàn thiện, tường bên cắt lõi + trát, trần + khoảng trần + sàn / dầm trên, cửa khuôn / cánh / lanh tô, len / phào; cấu tạo phòng + mặc định ⚙ Tiêu chuẩn — **đã code 03/11** |
| TK8 | Hatch theo từng lớp / vật liệu (BTCT, vữa, gạch, thạch cao) — **đã code 03/11** |
| TK9 | Mặt bằng sinh từ dữ liệu (cắt khung chữ nhật, hết XCLIP), tag né đồ / cửa, ký hiệu mặt cắt, dim mặt bằng — **đã code 03/11** |
| TK10 | Tiêu đề "MẶT BẰNG PHÒNG NGỦ P1" / "MẶT CẮT A" không gạch chân, layer + nét in chuẩn, dim / cos đủ — **đã code 03/11** |
| TK11 | Khổ giấy A4–A0 + hướng + tỷ lệ tự, xếp hình (quanh / hàng / lưới, căn lưới 5 mm giấy), báo vượt khổ; viền bao (không / vuông / bo góc) — **đã code 03/11** |
| TK12 | Xem trước tương tác (phóng, dời, vừa khung, bấm cấu kiện tô sáng + thông tin, mặt cắt ↔ cạnh) + bảng chia nhóm — **đã code 03/11** |
| Sau | Grip sửa trực tiếp trên hình triển khai; mặt bằng lát sàn theo lưới gạch / trần giật cấp; mặt cắt không gian (đường cắt tự do); bảng thống kê theo phòng; hình đứng đồ nội thất (cần `Furniture.Height`); mặt bằng điện + thư viện ký hiệu điện; bấm cửa trên mặt đứng → mini panel cửa; mặt đứng trải phẳng tường cong; hốc / tủ âm / hộp gen |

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

## Panel Thiết lập bộ: sửa nhiều ô liên tiếp, đổi tên mặt cắt (24/12)

- **Mỗi lần đổi ô chỉ ghi ô VỪA đổi** lên bộ + phòng đang có trong bản vẽ (Core `DeployPanelEdits.MergeDeploy / MergeRoom` so với lần áp trước). Trước đây lần nào cũng ghi lại bản sao lúc mở panel nên
  từ ô thứ hai trở đi mất dim, mất khung, kéo cửa / cao trần về số cũ. Gõ lại đúng số đang có → không vẽ lại. Bộ đã xóa mà panel còn mở → đóng panel, báo ngắn.
- **Đổi tên mặt cắt = chỉ đổi tên**: hình, khung bản vẽ, tỷ lệ riêng, ghi chú, nét sửa tay ở yên chỗ. Tên là khóa hình nên trước khi dựng lại phải đổi khóa ở mọi nơi: dữ liệu bộ (Core
  `DeployRenames.Apply`), thẻ nét rời, block mặt cắt (`DA-MCA-P1-TUONG` → `DA-MC1-P1-TUONG`) — `Services/DeployRenameAdopter.cs`. Tên hình "MẶT CẮT A" đã kéo tay mà chữ vẫn của tool → chữ theo tên mới, giữ chỗ.
- Đổi chỗ hai tên (B ↔ C) làm được trong một lần sửa chữ trên ký hiệu, hoặc gõ lần lượt hai ô (giữa chừng báo "Hai mặt cắt trùng tên", chưa áp). Lấy tên của mặt cắt đang TẮT → mặt cắt tắt nhận tên cũ.
- **"Vẽ lại cả nét sửa tay" là nút, chạy MỘT lần.** Trước là ô tích: quên bỏ tích thì mọi lần đổi ô sau đó xóa hết nét sửa tay.
- Đặt bộ xong, bảng nhỏ ký hiệu hướng nhìn hiện ngay. Ctrl+Z / REDO → panel Thiết lập bộ đóng (ô trên panel không còn khớp bản vẽ).
- Biết trước, chưa làm: sửa chữ trên ký hiệu khi panel đang mở thì ô tên trên panel chưa đổi theo (không ghi đè, mở lại là đúng). "Bố trí", "Khoảng cách", "Mỗi hình một khung", "Đặt vào khung bản vẽ" chưa có
  tác dụng với bộ đã có — việc kế tiếp.

## TK4 — mặt bằng theo kịch bản + khung bản vẽ (đã code 02/11)

- Nhóm "Mặt bằng thêm": mỗi kịch bản bản vẽ của file (`ViewTemplateStore` — kiến trúc, nội thất, lát sàn, trần…) được chọn → một mặt bằng phòng nữa trong khung:
  chép theo hạng mục của kịch bản (`ViewCategories` / `EntityCategory`) + lớp phủ hatch sàn / trần (`AddRoomOverlay`) của kịch bản, cắt theo biên nới như mặt
  bằng phòng, tên "<TÊN KỊCH BẢN> <số> <TÊN PHÒNG>". Kịch bản đã xóa → bỏ hình + cảnh báo.
- Người dùng 04/12 (thay PR #70 đã đóng): bộ MỚI mặc định KHÔNG có mặt bằng lát sàn (kịch bản lớp phủ sàn `ViewOverlays.Floor`) — kể cả khi mẫu đang dùng / lần trước có chọn;
  bấm nhanh hay mở bảng (B) đều bỏ chọn sẵn, muốn có thì tích trong bảng. Bộ đã có (⟳, mở lại bảng) giữ nguyên lựa chọn.
- "Đặt vào khung bản vẽ" (chỉ khi tạo mới): khổ vừa đủ ở tỷ lệ của bộ (`SheetFit.Choose`), điểm bấm = góc trái dưới khung, bộ nằm giữa vùng vẽ; khung tạo qua
  `ISheetPlacer` NGOÀI transaction, nhóm "Triển khai phòng", handle ghi vào bộ.

## TK5 — mẫu triển khai phòng (đã code 02/11)

- Core `RoomDeployPresets` (test `RoomDeployPresetTests`): mẫu = bố trí, tỷ lệ, khoảng cách, hiển thị, kịch bản (THEO TÊN — mã kịch bản khác nhau giữa các file),
  đặt khung bản vẽ, cao trần / lớp sàn / dày trần gợi ý (≤ 0 / < 0 = giữ của phòng). Lưu (trùng tên → thay), sửa ô Tên rồi Lưu = đổi tên, nhân bản ("tên (2)"),
  xóa, mẫu cho phòng mới (mở bảng cho phòng mới tự áp), nhập (gộp, trùng tên thêm hậu tố) / xuất file .json.
- File `%AppData%\TPArch\RoomDeploy\presets.json` (cập nhật tool không xóa). Hộp chọn file mở thư mục lần trước → thư mục bản vẽ, chọn sẵn file mới nhất.

## TK6–TK12 — làm lại theo review 02/11 (đã code 03/11)

Người dùng thử TK2–TK5 và gửi review dài kèm ảnh hồ sơ mẫu IGCONS (mặt bằng bố trí / lát sàn / trần, mặt cắt diện tường). Kế hoạch duyệt 03/11
(`docs/sessions/2026-11-03-claude-trien-khai-phong-tk6-tk12.md`). Người dùng chốt:
1. Khung giấy trên **Model** (nguyên tắc 7). 2. Bấm đối tượng → **panel cấu kiện gốc**; nét sửa tay bằng CAD được giữ; grip trên hình để sau.
3. Mô hình thiếu cấu tạo → **mặc định ⚙ Tiêu chuẩn**, hiện và sửa được trên bảng, ghi vào phòng. 4. Làm hết rồi thử một lần.

### Cấu trúc (TK6, ADR-0016)

- Neo `TPA_TK_PHONG_<mã>` (thuộc tính TEN_BAN_VE / TY_LE) + envelope `tpa.roomdeploy` (thêm `handles`, `anchorX/Y`, `sourceHash`, `sources`, `paper`, `landscape`,
  `autoScale`, `frame`). Gốc hình = vị trí neo − `AnchorLocal` (tâm tên mặt bằng) → dời neo rồi ⟳ = cả bộ dời.
- Nét rời có XData `TPA_REPR` = [phiên bản "1", mã bộ, hình, vai trò, loại nguồn, mã nguồn, khóa, vân tay]. Vân tay = FNV-64 của loại + layer + số làm tròn 0,1 mm + chữ.
- ⟳ (`UpdateRoomDeploy`): xóa nét chưa đổi; nét đổi (sửa tay) giữ + cảnh báo, khóa đó không vẽ lại; `discardEdits` = bỏ hết. `TPA_ROOM_DEPLOY_SYNC` chỉ vẽ lại bộ có
  `NeedsDeployUpdate` (neo dời hoặc `SourceHash` của phòng / tường / cửa / khối / đồ / cấu tạo / vật liệu / lanh tô đổi).
- `RoomDeployWatcher` (chỉ đọc): bấm MỘT nét có nguồn → tô sáng nét cùng nguồn + `SetImpliedSelection(cấu kiện gốc)` (tìm block reference có envelope chứa `"id":"<mã>"`
  hoặc `"openingId":"<mã>"`, ưu tiên block cửa riêng hơn tường); sau lệnh có đổi block reference → gửi `TPA_ROOM_DEPLOY_SYNC`. Bỏ qua sau U / UNDO / REDO.
- Bỏ qua nét `TPA_REPR` ở: chép trích đoạn (`DetailRenderer.CollectSources`), kịch bản (`CollectScenarioSources`), quét vân tay / nhận nuôi (`Fingerprints.ScanModel`,
  `Adoption.ScanCurves`).

### Dữ liệu cấu tạo (TK7)

- `Room` thêm (mặc định, không tăng phiên bản): `floorLayers`, `ceilingLayers` (tên, vật liệu, dày), `slabThickness`, `skirtingHeight`, `corniceHeight`.
  `RoomRules.SyncLayers` → `FloorFinishThickness` / `CeilingThickness` = tổng lớp (module Nội thất đọc như cũ). `RoomRules.FillConstruction(room, ⚙)` điền khi thiếu.
- ⚙ Tiêu chuẩn `ProjectSettings.Construction` (`standards/project-defaults.json` mục `construction`): sàn 120, gạch lát 10 + vữa lót 40, trần thạch cao 9, len 100.
  `standards/materials.json` thêm BTCT (AR-CONC), vữa lót, vữa trát, gạch lát, thạch cao.

### Hình học (Core `RoomDeployRules.Build`, thuần — test `RoomDeployLayoutTests`, `PolygonClipTests`, `RoomDeployTagTests`)

- Mặt bằng: tường `WallGeometry` cắt theo khung chữ nhật trục phòng (`PolygonClip`), hatch theo vật liệu, ký hiệu cửa, cột hatch BTCT, đồ = block + vết, trục + bóng,
  tag (tên HOA, "P1 · 12.00 m²", cos) đặt bằng `LabelPlacement` né vật cản, ký hiệu mặt cắt vòng + mũi tên, dim từng đoạn / thông thủy / tổng.
- Mặt cắt: sàn dưới (BTCT) + lớp sàn, FFL, tường bên cắt lõi + trát, trần + sàn trên, dầm (`SectionCutter`, cắt tới đáy sàn trên), cửa (`DrawOpening`: khuôn, cánh
  nét khuất về phía bản lề, bậu, lanh tô theo `LintelSettings`), len / phào, dim đứng / ngang + tổng, cos FFL / trần / sàn trên, trục bị cắt. Mỗi mặt cắt bật tắt
  riêng Dim / Cửa / Dầm / Trần (`RoomDeployElevation.ShowDims / ShowOpenings / ShowBeams / ShowCeiling`).
- Tiêu đề `PlanTitle` = "MẶT BẰNG " + tên phòng HOA + số; `SectionTitle` = "MẶT CẮT A"; không gạch chân; cao chữ = chữ giấy × tỷ lệ.
- Layer (`DeployLayers`, tạo lần đầu, có rồi giữ chỉnh của người dùng): TPA_TK_CAT 0.50 · BAO 0.35 · NHIN 0.25 · MANH 0.13 · KHUAT 0.18 HIDDEN · NOITHAT 0.18 ·
  TRUC 0.13 CENTER · VIEN 0.18 DASHED · HATCH 0.09 · DIM 0.13 · CHU.
- Khổ (TK11): `RoomDeploy.Paper` (rỗng = tự chọn A4 → A0), `Landscape`, `AutoScale` (tỷ lệ chuẩn lớn nhất 1:20 / 25 / 30 / 50 / 75 / 100 vừa vùng vẽ
  `SheetFit.DrawingArea`); kết quả `RoomDeployDrawing.Sheet` (khổ, vừa / vượt, kích thước nội dung mm giấy). Xếp hình quanh / hàng / lưới, B–D chung đường chân sàn, căn 5 mm × tỷ lệ.
- Viền (TK11): `DeployFrameSettings` (kiểu none / rect / rounded, kiểu nét, cách, bán kính, layer, màu, nét in, tỷ lệ nét, danh sách hình — rỗng = mọi hình), polyline kín
  bo góc bằng bulge (`FramePolyline`). Lưu trong bộ + mẫu.

### Bảng + xem trước (TK12)

- Nhóm: Mẫu · Phòng · Cấu tạo sàn (lớp + sàn kết cấu + len) · Cấu tạo trần (lớp + phào) · Mặt cắt (mỗi mặt: bật, tên, cạnh, Dim / Cửa / Dầm / Trần) · Mặt bằng thêm ·
  Kích thước, cos, bố trí · Khổ giấy · Viền bao · Cửa trong phòng · Tường, dầm, nội thất (chỉ xem) · Tường bao · "Vẽ lại cả nét đã sửa tay" (khi cập nhật).
- Xem trước: tờ giấy + dải khung tên khi có khổ; lăn = phóng quanh con trỏ, kéo trái / giữa = dời, bấm đúp = vừa; bấm cấu kiện → tô cam ở mọi hình + dòng thông tin
  (`RoomDeployDrawing.Sources`); bấm mặt cắt / cạnh → `edge:<n>` tô cạnh mặt bằng + khung mặt cắt.
- Mẫu (TK5) mang thêm khổ / hướng / tỷ lệ tự / viền / lớp sàn / lớp trần / len.

### Sửa sau thử (03/11) — khung giấy đè hình

Ảnh người dùng: chọn A3 ngang ở 1:50, bộ "quanh mặt bằng" (gần vuông, 346 × 342 mm giấy) lớn hơn vùng vẽ A3 (369 × 215) → khung bản vẽ A3 đè lên mặt cắt dưới.
- Khổ đã chọn: thử lần lượt bố trí của bộ → Lưới 2 cột → Hàng ngang → Quanh mặt bằng ở mỗi tỷ lệ (tỷ lệ tự: lớn → nhỏ); cái đầu tiên vừa thì dùng
  (`RoomDeployDrawing.Layout`, chân bảng báo). Ô Bố trí giữ lựa chọn của người dùng.
- Không bố trí nào vừa: giữ bố trí cần khổ nhỏ nhất; `DeploySheet.SuggestedPaper / SuggestedLandscape` = khổ nhỏ nhất vừa ở tỷ lệ đó; khung bản vẽ đặt bằng
  `PlacePaper / PlaceLandscape` (không bao giờ nhỏ hơn bộ) + cảnh báo; xem trước vẽ tờ giấy đó viền cam.
- Khoảng cách mặc định giữa các hình 15 → 10 mm giấy.

### TK13 — review lần 2 (03/11, đã code)

Người dùng chốt: mô hình gốc giữ nguyên chỗ người vẽ đặt (bộ triển khai là đầu ra, đặt riêng); thiếu sàn / trần thật → vẽ theo cấu tạo phòng (dầm chỉ vẽ khi có thật);
mỗi hình một khung giấy = ô chọn, mặc định bật.
- **Ký hiệu = block có thuộc tính** (Core `DeploySymbol`, `DeploySymbolKinds`): tag phòng `TPA_TK_TAG_<băm>` (TEN_PHONG, SO_DT, COS + tam giác), ký hiệu mặt cắt
  `TPA_TK_KHMC_<băm>` (MC1…MCn), cos `TPA_TK_COS_<băm>` (COS), mã cửa `TPA_TK_MA_<băm>` (MA). Tên block = băm hình học + vị trí thuộc tính (không gồm giá trị); hình trong
  block trên layer 0 ByBlock. Vân tay block reference gồm chữ thuộc tính → sửa bằng EATTEDIT là sửa tay, ⟳ giữ. Bỏ `DeployMark`.
- **Mặt cắt**: dim trái 2 hàng (chi tiết: 0 · bậu · đỉnh cửa · trần; tổng thể: 0 · trần · đáy dầm · sàn trên), bỏ chuỗi phải (cos đã có); lớp mỏng thay bằng ghi chú cấu
  tạo (`LayerNotes`: đường dẫn + chấm + chữ từng lớp, ở đoạn tường trống rộng nhất); số đoạn dim ngắn ra ngoài đoạn, so le (`Chain`).
- **Viền** sau dim / cos (`FrameAround`): bọc mọi thứ trừ tên hình; `DeployFrameSettings.OffsetPaper / RadiusPaper / Width` (mm giấy, khóa mới — `Offset` / `Radius`
  cũ bỏ qua); polyline `ConstantWidth` = Width × tỷ lệ.
- **Mỗi hình một khung** (`RoomDeploy.SheetPerView`, `SheetHandles`; `RoomDeployDrawing.Sheets`, `RoomViewDrawing.Scale`): tỷ lệ tự = tỷ lệ chuẩn lớn nhất mà
  hình vừa vùng vẽ khổ chọn; không tự = tỷ lệ bộ, khổ chọn / nhỏ nhất vừa; khung xếp hàng từ trái (cách 20 mm giấy), hình giữa vùng vẽ. Renderer cao chữ + kiểu dim theo tỷ
  lệ từng hình; lệnh tạo một khung bản vẽ / hình (`ISheetPlacer`). Bố trí (quanh / hàng / lưới) chỉ dùng khi gộp.
- **Màu / dim**: layer TPA_TK_DIM, TPA_TK_NOITHAT xám (8), TPA_TK_CHU trắng (7) — layer còn màu mặc định cũ tự đổi (`DeployLayerStyle.PreviousColor`); kiểu dim riêng
  `TPA_TK_DIM_<tỷ lệ>` (chữ 2 mm, tick 0,8, màu theo layer) — 11/11 thay bằng kiểu dim mẫu chung `M-Dim_1.<tỷ lệ>` (spec annotations.md "Kiểu dim mẫu").
- **Xem trước**: góc bo đúng chiều (sửa lỗi bulge), hatch có mẫu (gạch chéo / chấm bê tông), ký hiệu block, nhiều tờ giấy.


## Workflow v2 — bấm 1 điểm trong phòng (08/11)

Người dùng gửi kế hoạch "Room BIM Generator v2" (08/11): chọn Mẫu → Triển khai phòng → bấm một điểm trong phòng, tool tự lấy thông thủy; mặt bằng gốc chỉ có 4 thành
phần (tag phòng, ký hiệu hướng nhìn 4 hướng, nét đứt bao phòng tách khỏi thông thủy, ký hiệu trích đoạn có leader); 3 mini panel sửa nhanh; bản vẽ chi tiết sinh theo mẫu.

### Người dùng chốt (08/11, hỏi từng câu)

1. **Bấm điểm → không mở bảng lớn**; trong lệnh gõ **B** = bật / tắt mở bảng (nhớ trên máy), **C** = chọn tag / polyline / khung như cũ (luôn mở bảng).
2. **Tên phòng mới lấy từ ô "Tên phòng mới" của Mẫu** (trống = "Phòng"). Bấm vào chỗ đã có phòng → giữ tên phòng đó.
3. **Vẫn bấm thêm một chỗ đặt** cho bộ triển khai (như trước), không tự đặt.

### Chặng

| Chặng | Nội dung |
| --- | --- |
| V1 | Tab gọn: bỏ nút Phòng / Tường bao (còn ở ribbon + phím C); danh sách Mẫu chọn một chạm (dòng chọn = mẫu đang dùng, dòng đầu "Thiết lập lần trước") — **đã code 08/11** |
| V2 | Bấm điểm → phòng có sẵn hoặc tự dò thông thủy + phòng mới tên theo mẫu → bộ theo mẫu không bảng → bấm chỗ đặt — **đã code 08/11** |
| V3 | Mặt bằng gốc 4 thành phần: tag (của tab Nội thất), ký hiệu hướng nhìn, nét đứt bao phòng (`DeployMarkup`: cách, bo góc — độc lập thông thủy), ký hiệu trích đoạn + leader — **đã code 08/11** |
| V4 | Mini panel: hướng nhìn (bật / tắt = cả mặt cắt, mẫu), nét đứt (cách, bo góc mm giấy, ẩn, chỉ nét này), trích đoạn (số, mẫu, đánh số lại); ký hiệu hướng nhìn hình thoi; mẫu tự vẽ — **đã code 08/11** |
| V5 | Bản vẽ chi tiết theo mẫu (bố trí nội thất, lát sàn / trần đèn, kích thước) + mặt đứng theo hướng nhìn đã bật |

V5 cần hỏi thêm trước khi code. Đã chốt (08/11, câu 1): bộ = **4 mặt bằng có nội dung riêng** — Bố trí nội thất (đồ + tag + dim nội thất), Kích thước
xây dựng (tường, cửa, dim đủ, không đồ), Lát sàn (hatch gạch theo cỡ viên + ghi chú vật liệu + cos), Trần đèn (cấu tạo trần, cos trần, đèn) — mẫu tick hình nào có
hình đó; mặt cắt chỉ theo hướng nhìn đang bật. Còn hỏi: mặt bằng phòng hiện có thành hình nào, mặt bằng thêm theo kịch bản giữ / bỏ, gạch lát, đèn…

### V1–V2 (đã code 08/11)

- **Mẫu**: `RoomDeployPreset.RoomName` (khóa `roomName`, file mẫu cũ thiếu → rỗng); `RoomDeployPresetRules.NewRoomName(preset)` → tên phòng mới (trống / không mẫu =
  `DefaultRoomName` "Phòng"); `FromDeploy(…, roomName)`. Áp mẫu (`Apply`) KHÔNG đổi tên phòng. Bảng: ô "Tên phòng mới" trong thẻ Mẫu, lưu cùng mẫu.
- **Mẫu đang dùng** = `RoomDeployPresetSet.DefaultName` (trước là "mẫu cho phòng mới") — tab Triển khai chọn dòng là ghi ngay file mẫu; dòng chữ mờ dưới nút chính
  nói mẫu sẽ áp.
- **Lệnh `TPA_ROOM_DEPLOY`**: `Bấm vào trong phòng (mẫu "…"[, mở bảng]) [Bảng (B)/Chọn (C)]`; Enter / Space / Esc thoát. Điểm theo UCS → WCS.
  - Chỗ có phòng (cùng tầng đang vẽ) → dùng phòng đó; mẫu chỉ áp phần thiết lập bộ, KHÔNG đổi cao trần / lớp sàn / trần của phòng khi không mở bảng
    (không ghi đè im lặng). Cấu tạo thiếu vẫn điền ⚙ Tiêu chuẩn như TK7.
  - Chưa có phòng → `IRoomBuilder.FindBoundary(point, levelId)` (module Nội thất, cùng cách dò với Đặt phòng: mặt tường cùng tầng → `RegionFinder`) → phòng nháp
    tên theo mẫu, **biên theo tường** (`FixedBoundary = false`, ⟳ tìm lại khi tường đổi); polyline (C) vẫn biên cố định. Không thấy vùng kín → báo lý do + hỏi lại.
  - Không bảng: dùng chính `RoomDeployDialogViewModel` (không hiện cửa sổ) → `TryBuild()` → cùng kết quả bảng sẽ cho; lỗi → báo "chạy lại lệnh, gõ B". Phòng chưa có
    tường quanh (chỉ xảy ra với C / polyline) → luôn mở bảng (hỏi tường bao).
  - Thiết lập nhớ: `deploy.quick.dialog` (B). Chế độ không bảng không ghi đè các khóa `deploy.*` của bảng.

### V3 — ký hiệu trên mặt bằng gốc (đã code 08/11)

Người dùng chốt (08/11, hỏi từng câu):
1. **Tag phòng = tag của tab Nội thất** (TÊN · số · m² · cos) — bộ triển khai không vẽ thêm tag.
2. **Ký hiệu hướng nhìn = một ký hiệu chung**: vòng tròn + mỗi mặt cắt đang bật một mũi tam giác theo hướng nhìn, chữ tên mặt cắt trong mũi; đặt cạnh (dưới) tag, tự né tag.
3. **Nét đứt bao phòng ÔM THEO HÌNH PHÒNG** (phòng chữ L ra chữ L), cách MẶT NGOÀI tường 300 (= thông thủy + bề dày tường lớn nhất sát phòng + 300), bo góc R 300.
4. **Ký hiệu trích đoạn**: vòng tròn chia đôi — trên = số thứ tự bộ triển khai trong bản vẽ (01, 02…), dưới = số hiệu khung bản vẽ chứa mặt bằng triển khai (chưa đặt khung → "—");
   đánh số lại bộ bản vẽ rồi ⟳ là đổi; sửa tay (EATTEDIT) thì giữ.
5. **Chỗ đặt trích đoạn tự**: ngoài góc nét đứt (trên-phải → trên-trái → dưới-phải → dưới-trái, chỗ đầu tiên không vướng), leader gãy một lần tới điểm gần nhất trên nét đứt;
   MOVE / grip ký hiệu → leader tự nối lại, ⟳ giữ chỗ mới. Không thêm cú bấm.

Cách làm:
- Core `Project/RoomDeployMarkup.cs` (test `RoomDeployMarkupTests`): `DeployMarkup` trong `RoomDeploy.Markup` (khóa `markup`, bộ cũ thiếu → mặc định BẬT — lần ⟳ đầu bộ cũ có thêm ký hiệu):
  bật, cách, bo, số thứ tự, chữ sửa tay (`DetailText` / `SheetText`), chỗ đã ghim (`ElevPinned` / `CalloutPinned`) + chỗ / chữ lần vẽ trước. `DeployMarkupRules.Build` → một
  `RoomViewDrawing` kiểu `markup` (toạ độ thật): nét đứt `Rounded(Polyline2.Offset(...))` (bo cả góc lõm, bán kính tự nhỏ trên cạnh ngắn), `ElevationSymbol` (block
  `TPA_TK_HUONG_…`, thuộc tính HUONG1…), `CalloutSymbol` (block `TPA_TK_TRICH_…`, thuộc tính SO_CT / SO_BV), `Leader`. Cao chữ = chữ giấy × tỷ lệ bản vẽ (⚙ Tiêu chuẩn).
- Sửa tay: `AdoptElevation` / `AdoptCallout` (dời → ghim chỗ; chữ khác lần vẽ trước → chữ sửa tay), `AdoptElevationNames` — **sửa chữ trên ký hiệu hướng nhìn = đổi tên mặt
  cắt** (hai chiều; trùng / trống → bỏ qua). "Vẽ lại cả nét sửa tay" → `ResetEdits`. Nét đứt kéo grip → giữ như nét sửa tay (TK6).
- Cad `Services/RoomDeployMarkupRenderer.cs` (partial ViewRenderer): `DrawMarkup` (tạo / ⟳, đánh số lần đầu), `AdoptMarkup` (TRƯỚC khi dựng hình — tên mặt cắt mới vào bộ),
  `MarkupChanged` (bộ theo dõi: ký hiệu bị dời / sửa chữ / số khung đổi → ⟳ tự), `RedrawMarkup` (sau khi lệnh đặt khung bản vẽ — có số hiệu khung). Nét đứt layer viền
  (`DeployStroke.Frame`, DASHED). Bộ theo dõi: bấm ký hiệu markup KHÔNG chuyển sang cấu kiện gốc (để MOVE / grip / EATTEDIT); sửa thuộc tính cũng kích hoạt ⟳ tự.

### Sau ảnh thử V3 (08/11)

- Ảnh: ký hiệu chỉ còn chữ (mất vòng tròn / mũi tên) → lỗi gom nét trong định nghĩa block, đã sửa tận gốc (nhật ký `docs/sessions/2026-11-08-claude-trien-khai-v3.md`).
- Nét đứt hai phòng cạnh nhau chồng sang phòng bên: người dùng chốt **giữ như hiện tại** (chỉnh tay bằng grip / mini panel khi cần).

### V4 — mini panel + ký hiệu hướng nhìn mới (đã code 08/11)

Người dùng chốt (08/11, hỏi từng câu + 2 ảnh mẫu):
1. **Tắt một hướng trên panel = tắt CẢ mặt cắt đó** (ô trên ký hiệu để trống, khung mặt cắt trong bộ bỏ theo) — một nguồn.
2. **Ký hiệu hướng nhìn theo mẫu người dùng gửi**: HÌNH THOI 4 đỉnh chỉ 4 hướng, vòng tròn nội tiếp, 2 đường chéo chia 4 ô, phần giữa thoi và vòng tròn tô xám đậm; 4 thuộc tính
   1 trên / 2 phải / 3 dưới / 4 trái (tag HUONG1…4) — ô của mặt cắt tắt để trống, hình giữ nguyên. Xoay theo phương phòng.
3. **Panel có ô đổi sang mẫu ký hiệu do người dùng tự vẽ** (block có thuộc tính): **thư viện trên máy + chép vào bản vẽ**.
4. **Nét đứt**: Cách tường · Bo góc (mm GIẤY — mỗi bản vẽ tự nhân tỷ lệ, bo / thưa nét đúng ở mọi tỷ lệ) · Ẩn. Mặc định đổi là áp **mọi bộ triển khai**;
   ô **"Chỉ nét này"** → chỉ nét đang chọn (đặt riêng — đổi chung sau không đè).
5. **Trích đoạn**: Số chi tiết · Số bản vẽ (mỗi ô có ↺ về tự động) · Mẫu (như hướng nhìn) · Đánh số lại tất cả.

Cách làm:
- Core `Project/RoomDeployMarkup.cs`: `DeployMarkup` đổi sang `OffsetPaper` / `RadiusPaper` (mm giấy, mặc định 6 / 6 = 300 ở 1:50; khóa mới `offsetPaper` / `radiusPaper`), thêm
  `BoxHidden`, `Custom`, `ElevSymbol` / `CalloutSymbol` (tên block mẫu), `ElevItem` / `CalloutItem` (BẢN SAO thông tin mẫu lưu trong bản vẽ — máy khác / đối tác không có
  thư viện vẫn vẽ đúng, ADR-0011), `LastSlots` (mặt cắt ở 4 ô lần vẽ trước). `DeployMarkupStyle` (kiểu chung, ToolState `deploy.markup.style`) + `ApplyStyle` / `StyleOf`.
  4 ô: `SlotOf` / `Slots` (hướng nhìn → ô gần nhất theo phương phòng `AxisOf`), `SlotTexts`, `SlotsByName`, `AdoptElevationNames(slots…)`. `ElevationSymbol` hình thoi
  (`DeploySymbol.HatchLoops` tô có đảo, `Rotation`), `CustomSymbol` (`DeploySymbol.CustomBlock / CustomScale / CustomCenter`), `Renumber`, `ResolveItem`.
- Core `Project/RoomDeploySymbols.cs`: `DeploySymbolItem` (loại, block, tag theo vai trò, tỷ lệ lúc chọn, bán kính, tâm), `DeploySymbolLibraryData`, `DeploySymbolRules`
  (`MapElevation` — 4 thuộc tính theo phía quanh tâm các thuộc tính; `MapCallout` — cao nhất = số chi tiết, thấp nhất = số bản vẽ; Upsert / Find / Remove).
- Cad: `Services/DeploySymbolLibrary` (`%AppData%\TPArch\Symbols\deploy-symbols.json` + `<block>.dwg`, file hỏng → `.bak`), `ViewUpdater.Prepare` chép block mẫu từ thư viện vào
  bản vẽ (ngoài transaction), `InsertSymbol` chèn block tự vẽ (tâm, tỷ lệ, xoay) / block mẫu xoay, `AddSymbolGeometry` tô SOLID xám (ACI 251) có đảo.
- Mini panel: `ViewModels/DeployMarkupQuickViewModel` (+ `DeployMarkupPatch`, `DeployMarkupInfo`), `Views/DeployMarkupQuickPanel`, `Services/DeployMarkupPanelHost` (hàng đợi
  thay đổi — gõ số rồi bấm ô khác không mất), `RoomDeployWatcher.ShowMarkupPanel` (vùng chọn chỉ gồm một loại ký hiệu → panel; nhiều bộ = áp cả; đổi bản vẽ → đóng).
- Lệnh `TPA_ROOM_DEPLOY_MARKUP` (`Commands/ProjectCommands.DeployMarkup.cs`, `UsePickSet | Redraw`, một bước UNDO): ô hướng nhìn → `UpdateRoomDeploy` cả bộ; còn lại →
  `RedrawMarkup` (đổi số trên panel bỏ nét đứt đã kéo tay); "Chọn block trong bản vẽ…" → `PickMarkupSymbol` (block có tên, không ẩn danh / xref / mẫu của tool) → thư viện +
  `.dwg` (Wblock). Xong chọn lại ký hiệu của mọi bộ → panel nạp lại.
- Chưa làm: bật / tắt mặt cắt không thêm / bớt KHUNG BẢN VẼ của mỗi hình (khi "mỗi hình một khung") — khung thừa / thiếu xóa / đặt tay.

### V4b — làm lại mini panel nét đứt (09/11)

Người dùng thử V4: phòng P3 mới triển khai không có nét đứt (kiểu chung "Ẩn nét đứt" đang bật từ lần thử trước) — "ẩn rồi không biết cách hiện lên; 'Chỉ nét này' câu
chữ lủng củng, sắp xếp không khoa học; thêm nút icon chỉnh chuyên sâu: độ dày global width (mặc định hợp tỷ lệ), layer, linetype…". Chốt (hỏi từng câu):
1. **Hiện / ẩn nét đứt = icon con mắt ở panel TRÍCH ĐOẠN** (ký hiệu luôn thấy, leader trỏ vào nét đứt). Ẩn chỉ áp phòng đang chọn; panel nét đứt bỏ ô "Ẩn"; phòng
   mới luôn có nét đứt. Bộ đang bị ẩn do kiểu chung cũ (không đặt riêng) → hiện lại ở lần vẽ lại (`DeployMarkup.HideLocal`).
2. **Phạm vi = nút gạt 2 ô trên đầu panel nét đứt: [Mọi phòng | Phòng này]** (thay ô "Chỉ nét này"). Phòng đã đặt riêng hiện sẵn "Phòng này"; bấm "Mọi phòng" = về kiểu chung. **23/12 bỏ nút gạt** (ADR-0033): sửa chỉ đổi phòng đang chọn, nút "Áp cho N phòng khác" mới lan.
3. **⚙ cạnh tên panel mở rộng phần "Nét" ngay trong panel** (nhớ mở / đóng trên máy): Độ dày (polyline global width, mm giấy × tỷ lệ, mặc định 0,25), Kiểu nét (theo
   layer / kiểu nét của bản vẽ + chuẩn), Tỉ lệ nét (Tự = theo tỷ lệ bản vẽ, hoặc số), Layer (mặc định layer viền của tool), Màu (theo layer / màu AutoCAD). Theo phạm vi như
   Cách tường / Bo góc. Dữ liệu `DeployLineStyle` (trong `DeployMarkup.Line` + kiểu chung `DeployMarkupStyle.Line`).

### V4c — ký hiệu trích đoạn theo quy chuẩn (10/11)

Người dùng gửi mẫu block "trich2" (3 ảnh): "điều chỉnh kí hiệu trích đoạn theo quy chuẩn giống kí hiệu hướng và theo ảnh". Sửa theo mẫu (không hỏi — chỉnh hình theo ảnh):
- **Block 1:1 mm giấy, Scale Uniformly, Scale X/Y/Z = tỷ lệ bản vẽ** (như ký hiệu hướng nhìn). 1/100: vòng trong Ø800 (R 4 mm giấy) + vạch ngang chia đôi — layer 0 ByBlock
  (theo layer ký hiệu); vòng ngoài Ø900 (R 4,5) nét mảnh — layer nét mảnh, màu theo layer; chữ cao 200 (2 mm giấy), Arial, Width factor 0,8, Justification Center, layer chữ;
  trên = số chi tiết SO_CT (chân chữ cách vạch 0,5), dưới = số bản vẽ SO_BV (đỉnh chữ cách vạch 0,5). Tag giữ nguyên (bản vẽ / đối tác cũ không vỡ).
- **Leader = đối tượng Leader của AutoCAD** (không còn 2 nét Line): đầu **Dot** cỡ 1 mm giấy (100 ở 1/100) nằm trên nét đứt, gãy một lần, chạm vòng trong; layer ký hiệu; kiểu dim
  riêng `TPA_TK_LEADER_<tỷ lệ>` (Dimscale = tỷ lệ, Dimasz 1, Dimldrblk `_DOT`, màu theo layer) — đối tác kéo grip / đổi đầu mũi tên bằng Properties như leader vẽ tay.
  Block `_DOT` chưa có thì cho AutoCAD tự tạo (`TPArch.Cad.AutoCAD.ArrowBlocks`: đặt tạm DIMBLK rồi trả lại).
- Bản vẽ cũ: ký hiệu mẫu của tool vẽ theo quy chuẩn cũ (`DeployMarkupRules.IsOutdatedBlock` — cùng tiền tố, khác tên băm mẫu hiện tại) → bộ theo dõi coi là cần ⟳ → tự vẽ lại
  theo mẫu mới (leader cũ dạng Line xóa theo). Block người dùng tự vẽ không đụng.
- Core: `DeployMarkupRules.CalloutSymbol(at, detail, sheet, scale)`, hằng `CalloutRadius` / `CalloutOuterRadius` / `CalloutTextHeight` / `CalloutTextGap` / `LeaderDotPaper`,
  `LeaderPoints` (điểm từ đầu chấm), `DeployLeader` + `RoomViewDrawing.Leaders`, `DeploySymbol.ThinCircles`.
- Lưu ý: chữ số bản vẽ dài (vd. "KT.01.01" — 8 ký tự) sát vòng trong ở hai góc dưới, như mẫu người dùng gửi.

#### Sau ảnh thử V4c (10/11)
Người dùng: "Số bản vẽ kích thước 150, review lại các lỗi trên ảnh như nút leader không nối vào viền, layer chưa đúng quy chuẩn; nâng cấp thêm có text như ảnh 2"
(ảnh 2: "CHI TIẾT PHÒNG P2" nằm trên vai ngang của leader, sát vòng ngoài).
- **Số bản vẽ SO_BV cao 150** (1,5 mm giấy); số chi tiết giữ 200.
- **Chấm leader không chạm nét đứt** — gốc: leader tìm điểm gần nhất trên đường bao GÓC NHỌN, còn nét đứt vẽ ra đã BO GÓC → chấm rơi vào góc nhọn nằm ngoài cung bo. Sửa:
  điểm gần nhất tìm trên chính nét đứt đã bo (`DeployMarkupRules.Flatten` chia cung).
- **Layer theo quy chuẩn ký hiệu hướng nhìn**: mọi nét của ký hiệu (2 vòng + vạch) layer 0 ByBlock — block đặt trên layer ký hiệu (A_Symbol); chữ trên layer chữ (A_Text);
  leader layer ký hiệu. Bỏ vòng ngoài trên layer nét mảnh (A_Illustrator).
- **Tên chi tiết TEN_CT** (thuộc tính thứ 3 của block): tự = "CHI TIẾT " + tên phòng của bộ (`RoomDeployRules.RoomTitle`), cao 200 Arial 0,8, chân chữ cách vai 0,5, cách vòng
  ngoài 1 mm giấy; nằm phía leader rời ký hiệu (phía nét đứt): bên trái căn phải, bên phải căn trái (2 định nghĩa block). Vai ngang leader dài theo chữ (`ShoulderPaper`).
  Sửa bằng EATTEDIT hoặc ô "Tên" ở mini panel trích đoạn (↺ về tự); "Vẽ lại cả nét sửa tay" về tự. Mẫu tự vẽ không có tên.

#### Đến bản vẽ từ ký hiệu trích đoạn (10/11)
Người dùng: "khi click vào BV-13 thì khung nhìn làm việc tự move zoom vào đúng bản vẽ đó". Hỏi cách bấm → chốt **nút trên mini panel + phím tắt**:
- Nút icon "Đến bản vẽ" (`Tpa.Icon.Goto`) cạnh ô Số bản vẽ ở mini panel trích đoạn; chú thích "Đến bản vẽ · BV" theo bảng ⌨ Phím tắt; dòng nhắc panel "BV Đến bản vẽ".
- Phím tắt = **gõ tắt `BV`** (acad.pgp, đổi được ở ⌨ Phím tắt; `ShortcutSet` v7 thêm cho bộ cũ nếu BV còn trống): chọn ký hiệu rồi gõ BV + Space như lệnh AutoCAD. KHÔNG dùng phím
  một chạm khi đang chọn (ngoài lệnh) — sẽ nuốt chữ người dùng gõ lệnh AutoCAD (vd. chọn rồi gõ M = MOVE), trái AGENTS.md mục 20. Bấm đúp vẫn là EATTEDIT.
- Lệnh `TPA_DEPLOY_SHEET_GOTO` (`Commands/ProjectCommands.DeploySheetGoto.cs`, UsePickSet, không bước UNDO): ký hiệu (hoặc nét / neo bất kỳ của bộ) → khung bản vẽ: số bản vẽ
  sửa tay → khung có số hiệu đó, không → khung của bộ (`DeployMarkupRules.SheetTarget`); chưa đặt khung → hình của bộ. Đang ở layout → về Model. ZOOM P về chỗ cũ.

**Đổi 10/11 (cùng ngày):** người dùng "đổi lại lệnh tắt BV thành nút Tab — chọn ký hiệu hiện mini panel, bấm Tab chuyển qua vị trí bản vẽ, Tab lại thì zoom quay lại ký hiệu và vùng
bao đang trích đoạn". Bỏ gõ tắt BV (`ShortcutSet` v8 xóa BV của bản thử). Phím một chạm `ToolActions.SheetToggle` (bảng ⌨ Phím tắt, CHỈ gán được Tab — thao tác ngoài lệnh,
chữ / số sẽ nuốt chữ đầu lệnh AutoCAD: `ToolActions.OutsideCommand`) qua `Services/CalloutTabHook` — chỉ gắn khi panel trích đoạn mở; chặn Tab trần (không Ctrl / Shift / Alt),
không lặp khi giữ, phím đến vùng vẽ của đúng bản vẽ có panel, CMDACTIVE = 0 + Editor.IsQuiescent, chưa gõ dở ở dòng lệnh. Tab / nút: lần đầu đến khung bản vẽ, lần sau về
ký hiệu trích đoạn + nét đứt (khung bao ký hiệu, leader, nét đứt), cứ thế đổi qua lại; chiều do lệnh quyết lúc chạy (`TakeGotoBack`) và chỉ đổi khi zoom xong (`GotoDone`).
Dòng nhắc panel "Tab Đến bản vẽ" / "Tab Về trích đoạn". Mỗi lần là một bước UNDO như ZOOM của AutoCAD.

#### Tab ở ký hiệu hướng nhìn (10/11)
Người dùng: "phát triển tương tự Tab ký hiệu zoom tới bản vẽ đối với ký hiệu hướng nhìn". Hỏi 1 câu → chốt **ô mặt cắt gần con trỏ**: chọn ký hiệu hướng nhìn,
rê chuột vào ô A / B / C / D rồi Tab → zoom tới HÌNH mặt cắt của ô đó (nét có thẻ View = tên mặt cắt, kèm tên hình); Tab lần nữa → về ký hiệu hướng nhìn + nét đứt. Ô trống /
mặt cắt tắt / chưa vẽ → thông báo, không zoom. Con trỏ lấy bằng `Editor.PointMonitor` (chỉ đọc điểm) khi panel hướng nhìn mở; ô theo hướng từ tâm ký hiệu, có tính góc xoay
(`DeployMarkupRules.SlotAt`). Cùng phím `ToolActions.SheetToggle`, cùng lệnh `TPA_DEPLOY_SHEET_GOTO` (`SectionTarget`). Dòng nhắc panel "Tab Mặt cắt ở ô dưới chuột" / "Tab Về ký hiệu".

## Workflow v3 — block gốc (người dùng chốt 11/11, ADR-0022)

Người dùng mô tả cách triển khai khi không có tool (ảnh: mặt bằng phòng P1 trong khung BV-01 + mặt bằng tầng có nét đứt đỏ bao phòng) và muốn file tool tạo ra
theo đúng quy trình đó, để người không có tool xem / sửa dễ: sửa một lần trong block → mọi trích đoạn chứa block đổi theo.

### Người dùng chốt (11/11, hỏi từng câu)

1. **Mặt bằng gốc CHÍNH LÀ block**; mọi trích đoạn là bản chèn của chính định nghĩa đó (một định nghĩa duy nhất). Người không có tool: mở block (REFEDIT / BEDIT) sửa.
2. **Tool sửa = mở block tại chỗ** (như REFEDIT): mọi công cụ tool (vẽ tường, grip, mini panel, F1, TR1…) dùng như hiện nay; ✓ Lưu → mọi trích đoạn cập nhật.
3. **Mỗi tầng 3 block**: Tường (tường, cửa, cột, dầm, sàn) · Hệ trục (lưới trục) · Vật dụng (đồ nội thất). Chú thích ở NGOÀI block.
4. **Tên block mẫu chỉnh được** ở ⚙ Tiêu chuẩn › Đặt tên; mặc định `{DA}-{VITRI}-{NHOM}` → KIMTON-MBT1-TUONG / -TRUC / -VATDUNG. `{DA}` = ô mới "Mã dự án" (tab Dự án;
   trống → rút từ tên dự án: không dấu, hoa, bỏ khoảng trắng). `{VITRI}`: MBT1, MBT2… (mặt bằng tầng theo tên tầng), MCA-P1 (mặt cắt A phòng P1), MĐ… `{NHOM}`: TUONG,
   TRUC, VATDUNG. Chữ không dấu.
5. **Trích đoạn = XCLIP 3 block theo đường bao nét đứt bo góc**. Từ mặt ngoài tường ra: đường bao cách 1d (**chỉnh được ở mini panel nét đứt hiện có**) → lớp dim 1
   cách thêm 1d → mỗi lớp dim sau +1d → bóng trục cách lớp dim ngoài cùng 1d (24/11: ½d — câu 10 mục B6c). d = dimspace theo tỷ lệ (7 mm giấy). Chỉ có dim phía có nội dung. Wipeout không dùng
   (chỉ che, không cắt).
6. **Tỷ lệ + khổ giấy tool tự chọn** theo trích đoạn — ưu tiên mặt bằng và mặt cắt / mặt đứng của phòng cùng tỷ lệ (dãy 1/20, 1/25, 1/30, 1/50, 1/75, 1/100);
   **bấm khung tên → mini panel đổi khổ giấy / tỷ lệ** riêng từng bản vẽ.
7. **Mặt cắt / mặt đứng cũng là block nhóm** (Tường + Vật dụng mỗi mặt cắt), tool dựng từ mô hình; dim, cos, ghi chú cấu tạo ở ngoài. Block bị sửa tay (đối tác) →
   tool không ghi đè, báo ở tab Đối tác; chỉ dựng lại khi mô hình đổi và block chưa bị sửa tay.
8. **Đóng block tự động khi Triển khai phòng lần đầu trên một tầng** (có nút "Đóng block tầng" để làm trước). Lệnh tool trên tầng đã đóng → tool tự mở block tại chỗ;
   thanh nhỏ "Đang sửa KIMTON-MBT1-TUONG · ✓ Lưu" để đóng lại.

### Thiết kế kỹ thuật (ADR-0022)

- **Gốc block** = giao 2 trục đầu của lưới tầng (trục số đầu × trục chữ đầu, vd. 1-A); không có lưới → góc trái dưới khung bao tầng. Bản chèn gốc đặt đúng chỗ đó,
  góc 0, tỷ lệ 1 → toạ độ thật không đổi.
- **Đóng block** (.NET): `BlockTableRecord.AssumeOwnershipOf` chuyển đối tượng của tầng vào định nghĩa (GIỮ handle) + dời về gốc; KHÔNG dùng `-BLOCK` (đổi handle).
- **Mở / lưu**: dùng REFEDIT của AutoCAD (đã thử 11/11: lúc mở đối tượng chép ra Model với handle MỚI; Lưu → định nghĩa giữ handle GỐC). Trong lúc mở tool tra quan
  hệ theo mã BIM (envelope `id` / `openingId`), không theo handle lưu trong JSON.
- **Đọc mô hình**: mọi bộ đọc đang quét Model cấp ngoài cùng đọc thêm nội dung block nhóm qua bản chèn GỐC của tầng (biến đổi theo bản chèn) — một lớp đọc chung.
- Trích đoạn: 3 bản chèn (TUONG, TRUC, VATDUNG — theo loại bản vẽ) cùng điểm gốc, `SpatialFilter` (XCLIP) theo đường bao; đường bao nét đứt + dim + bóng trục + tag là đối
  tượng rời có thẻ `TPA_REPR` như ADR-0016.

### Chặng (chờ người dùng duyệt)

| Chặng | Nội dung |
| --- | --- |
| B1 | Core: mẫu tên `{DA}-{VITRI}-{NHOM}` (⚙ Đặt tên), "Mã dự án" + rút mã từ tên, gốc 1-A từ lưới, phân loại đối tượng → TUONG / TRUC / VATDUNG — có test |
| B2 | Đóng block tầng (`AssumeOwnershipOf`, giữ handle) + lớp đọc chung: thống kê, mặt cắt, 3D, nối tường, triển khai, vân tay / đối tác đọc được nội dung block nhóm |
| B3 | Mở / lưu block tại chỗ (REFEDIT) + thanh "Đang sửa … ✓ Lưu"; lệnh tool trên tầng đã đóng tự mở; tra mã BIM trong lúc mở |
| B4 | Trích đoạn mặt bằng = 3 bản chèn + XCLIP theo đường bao (cách chỉnh ở mini panel nét đứt), dim / bóng trục cách đều d; bộ cũ tự chuyển ở ⟳ |
| B5 | Mặt cắt / mặt đứng = block nhóm dựng từ mô hình; block sửa tay → giữ + báo |
| B6 | Tự chọn tỷ lệ + khổ giấy (ưu tiên cùng tỷ lệ); mini panel khung tên đổi khổ / tỷ lệ từng bản vẽ |
| B7 | Đối tác: quét sửa trong block nhóm (file gửi lại) như W4b |

Người dùng duyệt kế hoạch 11/11 ("làm đi") → làm B1 + B2 trước.

### Ghi chú B1 + B2 (đã code 11/11)

- B1 Core `Project/GroupBlocks.cs`: `GroupBlockNames` (mẫu, `ProjectCode` — ô Mã dự án hoặc rút từ tên ≤ 12 ký tự, `LevelLocation` Tầng 1 → MBT1 / Tầng hầm 1 → MBTH1 /
  Mái → MBMAI, `SectionLocation` → MCA-P1, `Compose` bỏ ký tự cấm + gộp dấu nối thừa), `GroupBlockGroups.Of(kind)` + `ViewCategory`, `GroupBlockOrigin.Of` (nút trục
  đầu × trục đầu nhóm cắt nó; không có → góc khung bao lưới), `GroupBlockMembers` (lọc tầng theo `levelId` trong JSON), `GroupBlockData` (`tpa.groupblock`, khóa
  `TPA_GROUPBLOCK` trên định nghĩa). `ProjectInfo.Code`, `NamingSettings.GroupBlock` (naming.json `groupBlock`); tab Dự án ô Mã dự án; ⚙ Đặt tên ô Block nhóm + ví dụ.
- B2 Cad `GroupBlockSpaces`: định nghĩa block nhóm giữ TOẠ ĐỘ THẬT (`BlockTableRecord.Origin` = gốc 1-A, bản chèn gốc tại đúng điểm đó) → bộ đọc đọc thẳng không biến
  đổi; `IsModelSpace` / `ModelEntities` / `SpaceEntities` (Model + mọi định nghĩa block nhóm); `Pack` (`AssumeOwnershipOf`, giữ handle) / `Unpack`. Lệnh `TPA_GROUP_PACK`
  (Đóng block tầng — bấm vào mặt bằng: lưới tại đó, tầng theo khung mặt bằng của lưới, thành viên trong khung bao lưới + đúng tầng; đóng lại = thêm đối tượng rời mới
  vào block có sẵn) và `TPA_GROUP_UNPACK` (Trả block tầng). Bộ đọc đọc cả block nhóm: tường / cửa / vùng (module Tường), cột / dầm / sàn / lanh tô, đồ, lưới, dim tự
  động, mặt cắt + 3D, triển khai phòng, bản vẽ kịch bản (bản chèn block nhóm theo hạng mục), trích đoạn (chép bản chèn).
- Đã thử AutoCAD 2021 (file thử): đóng giữ handle (nét tim 546, cửa EAA vào DA-MBT1-TUONG), ⟳ + Dim tự động ra y hệt trước khi đóng (28 dim tự động, 54 dim + 496 nét
  triển khai), Vẽ lại tường dựng vùng trong định nghĩa, trả về rời đủ đối tượng + đúng handle.
- Chọn thành viên (sau soát code): hệ trục theo QUAN HỆ (neo lưới + trục trong `AxisRefs` + bóng của từng trục — neo là block rỗng ở gốc, không theo vị trí); vùng
  gộp / hatch / nét trát lọc theo tầng trên thẻ XData; cửa đi theo tường chủ (`wallHandle`); còn lại theo khung bao lưới + `levelId`. Giữ thứ tự vẽ (hatch dưới nét),
  layer khóa mở tạm, bản chèn gốc luôn ở Model, không tìm được tầng → báo (không lấy tầng đầu). Bộ quét vân tay đối tác (`Fingerprints.ScanModel`) và đọc tường của
  phòng (`WallEntities.InSpace`) cũng đọc block nhóm; `GroupBlockSpaces` nhớ kết quả theo giao dịch, bỏ qua block xref.
- Bản chèn gốc bị MOVE / ROTATE / MIRROR / SCALE / EXPLODE / ERASE: khối Hệ trục nhận đủ từ 25/12 (spec `grid-v2.md` mục "Lưới sửa tự do mọi cách"), khối Tường / Vật dụng từ 26/12 (mục
  "Sửa khối tầng đang đóng" dưới đây).
- Giới hạn biết trước (làm ở chặng sau): tường mới vẽ ở
  Model chưa nối / gộp vùng / bị cột cắt cùng tường trong block (B3: lệnh tool ghi thẳng vào block đang mở); bản vẽ kịch bản hạng mục Tường chép nguyên block TUONG
  (gồm cả cột / dầm / sàn); đồng bộ trong phiên (sửa bằng lệnh AutoCAD) với đối tượng trong block, theo dõi REFEDIT / BEDIT → B3; quét đối tác chi tiết → B7.
### Sửa khối tầng đang đóng bằng lệnh AutoCAD (26/12 — AGENTS mục 29, 37; ADR-0022 ghi chú 26/12)

| Người dùng làm trên khối Tường / khối Vật dụng đang đóng | Kết quả |
| --- | --- |
| MOVE, ROTATE, MIRROR, SCALE, kéo tay nắm điểm chèn | Khối nằm đúng chỗ vừa để, một lần Ctrl+Z là về. Mở khối ra (hoặc triển khai phòng, thống kê): tường, cửa, cột, đồ ở đúng chỗ đang thấy, cỡ theo hệ số phóng; ⟳ không đổi gì |
| Dời riêng một khối | Hai khối kia đứng yên. Dời cả mặt bằng = chọn cả ba khối (Ctrl + A): phòng, diện tích, dim đi theo |
| COPY | Bản chép là hình của khối gốc, không phải nhà thứ hai (bảng thống kê không đếm thêm); dời khối gốc thì bản chép đứng yên |
| Cắt rồi dán, hoặc xóa gốc sau khi chép | Bản còn lại thành khối gốc |
| EXPLODE | Tường, cửa, cột ra Model và vẫn là của tool: bấm chọn, sửa, xóa, thống kê như trước; khối cũ thành block thường. EXPLODE cả bản chép = nhà thứ hai thật |
| ERASE | Tường, cửa trong khối thôi được đếm, bảng thống kê đổi ngay; OOPS, Ctrl+Z thì đếm lại |
| Phóng hai chiều khác nhau | Giữ hình, số liệu trong khối giữ như cũ, báo một dòng |
| Bộ triển khai phòng đang có | Vẽ lại theo mặt bằng mới, đứng yên tại chỗ. Xoay cả mặt bằng: hình trong bộ vẫn thẳng theo lưới. Lật cả mặt bằng: hình lật theo, không lộn ngược |

Kỹ thuật: Project `GroupBlockEdit` (phép trên bản chèn), `GroupBlockMoveSync`, `GroupGridMoveSync`; Cad `GroupBlockContent`, `GroupBlockInserts`, `HandleLinks`; Core `HandleMap`, `PlacedGrid.Transform`
(lật thì phương X của lưới giữ phía cũ). Thử: F 2273–2277; robot `tu-do-khoi`, `-2`, `-3`.

### Ghi chú B3 (đã code 11/11 — người dùng: "LÀM TIẾP")

- Thay cho REFEDIT (đã thử: REFEDIT chép đối tượng ra với handle MỚI → quan hệ lưu bằng handle trong JSON đứt trong lúc sửa), tool tự mở / lưu:
  - **Mở để sửa** (`TPA_GROUP_EDIT`, Ribbon › Mở block tầng; bấm chọn bản chèn block tầng → thông báo nhỏ "Block tầng MBT1" có nút "Sửa"): cả 3 block của tầng — chụp nội dung sang
    block `<tên>$TAM` (bỏ dữ liệu tool, chỉ để nhìn), mọi bản chèn KHÁC bản gốc (trích đoạn) trỏ tạm sang bản chụp → hình cũ tới khi Lưu; nội dung về Model bằng
    `AssumeOwnershipOf` (GIỮ handle) → mọi công cụ tool dùng y như đối tượng rời. Dữ liệu block ghi `editing` + `snapshot` (lưu file giữa chừng vẫn biết đang sửa).
  - **✓ Lưu** (`TPA_GROUP_SAVE`, nút Lưu (icon) ở đầu palette, chú thích "Lưu block tầng MBT1", Ribbon › Lưu block tầng): trích đoạn trỏ lại block, xóa bản chụp, rồi
    đóng lại đúng quy tắc chọn của Đóng block tầng → đối tượng cũ + tường / cửa / đồ mới vẽ trong khung lưới vào block, handle giữ.
  - **Tự mở** (câu chốt 8): đầu lệnh Vẽ tường, Nét CAD → tường, Đặt cửa, Tường bao phòng, Vẽ dầm, Đặt cột, Đặt đồ nội thất gọi `IGroupBlockEditor.OpenWorkingLevel`
    (Abstractions; module Công trình đăng ký `GroupBlockEditService`) → tầng đang vẽ đã đóng + chưa mở thì mở + báo "Lưu".
  - **Tự đóng khi triển khai** (câu chốt 8): Triển khai phòng xong, mặt bằng chứa phòng chưa từng đóng block → đóng (`GroupBlockPacker.PackFirstTime`).
- Đã thử AutoCAD 2021 (kịch bản): mở → 57 đối tượng về Model đúng handle, bản chèn giả trích đoạn sang bản chụp (61 đối tượng); Vẽ lại tường lúc mở; Lưu → về block, bản
  chụp xóa, trích đoạn trỏ lại; TPA_WALL_DRAW tự mở; Lưu lần 2 đúng.
- Sau soát code: Mở ghi danh sách thành viên (`members`) → Lưu gom lại ĐỦ (nét đối tác vẽ thêm trong block, tường dời ra ngoài khung) + đối tượng mới theo quy tắc;
  Lưu xong bản vẽ có trích đoạn / kịch bản → tự ⟳ một lần (bản chép không trùng nét rời chép lúc đang sửa) + REGEN (bản chèn lồng); Trả block khi đang sửa → trả trích
  đoạn về block, không để bản chụp mồ côi; bản chụp còn sót → xóa nội dung cũ rồi chụp lại; bản chụp chỉ bỏ mục `TPA*` (giữ block động / XCLIP); tự mở bắt lỗi (lệnh vẽ
  vẫn chạy); gợi ý "Sửa" một lần mỗi block mỗi phiên; thêm tự mở cho Cột / Dầm theo lưới, Tạo sàn, Vẽ trục, tường bao của Triển khai phòng; Trả block tầng ghi "đã tách"
  (NOD `TPA_GROUPBLOCK_OFF`) → Triển khai phòng không tự đóng lại, Đóng bằng tay bỏ dấu. Biết trước: lệnh tự mở ngay đầu lệnh — Esc ở lời nhắc đầu vẫn để tầng mở (nút
  Lưu hiện ở đầu palette); lưu file khi đang sửa vẫn an toàn (trạng thái nằm trong DWG) nhưng chưa nhắc.
- Còn lại (B4–B7): trích đoạn mặt bằng = bản chèn 3 block + XCLIP; mặt cắt block nhóm; tỷ lệ / khổ + mini panel khung tên; quét đối tác trong block.

### Ghi chú B4 (đã code 12/11 — người dùng: "lam tiep")

- **Mặt bằng triển khai theo block nhóm**: tầng của phòng đã đóng block (trên đúng lưới chứa phòng) → mặt bằng phòng của bộ (và mặt bằng kịch bản trong bộ) KHÔNG vẽ lại nét
  tường / cửa / cột / đồ nữa mà chèn block nhóm: Tường luôn, Hệ trục khi có lưới, Vật dụng khi hình có đồ (kịch bản tên có "lát" / "trần" không chèn Vật dụng). Bản chèn cùng
  biến đổi với hình (thật → mô hình theo lưới → cục bộ → chỗ đặt), layer 0, XCLIP theo **đường bao cắt** = hình phòng nới ra mặt ngoài tường + "Cách tường" của mini panel nét
  đứt (mm giấy × tỷ lệ của bộ), bo góc theo "Bo góc" (Core `DeployMarkupRules.Boundary` — dùng chung với nét đứt mặt bằng gốc). Đường bao không vẽ (XCLIPFRAME = 0).
  Tầng chưa đóng / đã Trả block → vẽ nét như cũ. Đang Mở để sửa → bản chèn trỏ bản chụp `$TAM`, Lưu trỏ lại.
- **Các lớp cách đều d = 7 mm giấy** (`RoomDeployRules.LayerSpacingPaper`, = DIMDLI kiểu dim mẫu): hàng dim 1 cách đường bao 1d, mỗi hàng sau +1d; nét trục chỉ vẽ đoạn từ
  đường bao ra (phần trong nằm ở block TRUC), đầu nét cách hàng dim ngoài cùng 1d, rồi bóng. Trục không cắt đường bao (phòng chữ L) → bỏ. Chỉ dim phía dưới + trái (như cũ).
- **Bộ cũ tự chuyển ở ⟳**: dấu nguồn của bộ có thêm tên block nhóm → đóng / trả block tầng là bộ cần vẽ lại. Nét tường / cửa / cột / đồ đã sửa tay của bộ cũ (đang giữ) bị bỏ
  khi chuyển (nay nằm trong block) + cảnh báo; nét trục / dim / ký hiệu sửa tay vẫn giữ. Dời / xoay riêng bản chèn block nhóm của bộ = sửa tay → ⟳ giữ (khóa `plan/G/TUONG`…).
- **Triển khai lần đầu**: đóng block tầng SAU khi bấm chỗ đặt (Esc trước đó không đóng), dựng lại hình rồi mới vẽ bộ → bộ đầu tiên đã theo block nhóm.
- **XCLIP bản chèn cấp ngoài cùng** (đã thử AutoCAD 2021): bộ lọc gán `Definition` trước khi vào bản vẽ (như trích đoạn cũ) có dữ liệu ĐÚNG nhưng bản chèn mới trong cùng
  giao dịch không cắt (REGEN, entmod không giúp) còn bản COPY của nó thì cắt; gán sau khi vào bản vẽ thì cắt nhưng AutoCAD thỉnh thoảng sập. → `DetailRenderer.CloneClipped`:
  XCLIP như cũ rồi `DeepCloneObjects` một bản và xóa bản vừa tạo. Block lồng trong block ẩn danh (trích đoạn, kịch bản) không bị.
- Block nhóm nay có đơn vị = đơn vị bản vẽ (trước: inch → đối tác INSERT tay bị phóng 25,4 lần); block đóng trước bản này đổi ở lần Đóng / Lưu sau.
- Đã thử AutoCAD 2021 (kịch bản, file thử không lưu): Đóng + ⟳ → 3 bản chèn cắt đúng phòng P1, phòng bên cạnh biến mất, dim 2 hàng cách 1d, bóng 1 / 2 / A / B ngoài; ⟳ lần 2
  không thừa; Mở sửa → bản chụp, Lưu → block; Trả + ⟳ → nét như cũ (496 nét); dời riêng bản chèn TUONG + ⟳ → giữ, không trùng. CHƯA thử bằng kịch bản: Triển khai phòng mới
  (lệnh mở bảng) và lưới xoay / nút 1-A xa gốc.
- Còn lại: B5 mặt cắt / mặt đứng block nhóm; B6 tỷ lệ / khổ + mini panel khung tên; B7 quét đối tác trong block.

### B5 — mặt cắt phòng thành block nhóm (người dùng chốt 16/11, hỏi từng câu)

1. **Phạm vi**: mặt cắt A–D của bộ Triển khai phòng trước; mặt cắt / mặt đứng công trình (đường cắt cả nhà) để chặng sau.
2. **Gốc block** = trục đầu tiên (bên trái) cắt qua mặt cắt × cos sàn hoàn thiện ±0.000 của phòng; không có trục cắt qua → mép trái thông thủy × cos sàn.
3. **Mặt bằng / mặt cắt lệch nhau → thông báo "không khớp" + nút cập nhật, HAI CHIỀU, làm trong B5** (câu trả lời người dùng: "khi mặt bằng/cắt bị đối tác sửa, sẽ hiện
   thông báo mặt bằng/cắt đó đang không khớp với nhau để người dùng tool bấm nút cập nhật thì mặt bằng/cắt sẽ sửa lại khớp … và ngược lại"; hỏi lại → "Làm cả hai chiều
   trong B5"). Chiều mặt cắt → mô hình chỉ đọc được thứ có nghĩa: cao trần, dày từng lớp sàn / trần, rộng + cao + bậu + vị trí cửa dọc tường; nét vẽ thêm tự do không hiểu
   (giữ nguyên trong block, không báo lệch vì nó).

Thiết kế:
- Block `{DA}-MC<hướng>-<số phòng>-TUONG` (vd. KIMTON-MCA-P1-TUONG — `GroupBlockNames.SectionLocation`), chỉ khi tầng của phòng đã đóng block (cùng điều kiện B4); tầng chưa
  đóng → vẽ nét như cũ. Trong block: nét cắt / nhìn / khuất / mảnh + hatch vật liệu (tường cắt, sàn, lớp sàn / trần, dầm, cửa, lanh tô, len, phào). Ngoài block (đối tượng rời
  `TPA_REPR`): dim, ký hiệu cos, mã cửa, ghi chú cấu tạo, trục + bóng, tên hình, viền. VATDUNG mặt cắt chưa có (mặt cắt chưa vẽ đồ — V5).
- Mỗi nét trong block có thẻ `TPA_REPR` (vân tay). Nét đo được (đáy / đỉnh từng lớp sàn / trần, đường trần, 4 mép ô cửa) có khóa `<hình>/M/<đích>@<giá trị lúc vẽ>`
  (Core `SectionMeasures`) → đọc ngược = so toạ độ hiện tại với giá trị lúc vẽ (Core `SectionReadBack`, thuần, có test).
- Dữ liệu block (`GroupBlockData`, thêm trường, kiểu `section`): bộ + hình, ánh xạ X mặt cắt ↔ mô hình (`SectionMapping`), băm nội dung tool vẽ (`ContentHash`), băm hình
  sinh từ mô hình (`ModelHash`), băm đã báo (`SeenHash`). Block mặt cắt KHÔNG phải mô hình — bộ đọc mô hình bỏ qua (`GroupBlockSpaces.ModelEntities`).
- ⟳ / tự đồng bộ: block chưa bị sửa tay → mô hình đổi thì dựng lại nội dung (mọi bản chèn đổi theo); bị sửa tay (băm nội dung khác) → GIỮ, báo "Mặt cắt A – P1 không khớp
  mặt bằng" (thông báo nhỏ, nút "Cho khớp" = lệnh `TPA_DEPLOY_MATCH`). Lệnh hỏi từng mặt cắt lệch: `[Mặt bằng theo mặt cắt (C)/Mặt cắt theo mặt bằng (B)]` — C ghi cao trần /
  lớp / cửa đọc được vào mô hình (`IRoomBuilder.SaveRoom`, `IWallBuilder.PlaceOpening`) rồi dựng lại mặt cắt; B dựng lại mặt cắt theo mô hình (bỏ phần sửa tay). Không đọc
  được gì → chỉ có B. Một lệnh = một bước UNDO.
- (Trước B3) CHƯA: bấm / sửa tường bằng tool khi tầng đã đóng (đối tượng nằm trong block) — tạm thời: Trả block tầng → sửa → Đóng lại, hoặc REFEDIT. Vì vậy Triển khai
  phòng CHƯA tự đóng block (câu chốt 8 làm cùng B3). Tường / cửa vẽ mới khi tầng đã đóng nằm rời ở Model tới lần Đóng block tầng sau.

### Ghi chú B5 (đã code 16/11)

- Core `Project/SectionBlocks.cs` (test `SectionBlocksTests`): `SectionMapping`, `SectionMeasures` (khóa đo), `SectionBlockRules` (phần vào block, `GeneratedHash`,
  `ContentHash`), `SectionReadBack` (đọc ngược: cao trần = đáy lớp trần / đường trần; lớp theo chồng từ gốc — dời mép xa = đổi dày, dời đáy trần = hạ trần, lớp giữ dày;
  cửa: rộng / dời dọc tường / bậu / cao; nét trùng khóa lấy nét đầu). `RoomDeployLayout`: `DeployLine.Measure`, `RoomViewDrawing.Mapping / BlockOrigin`.
  `GroupBlockData` thêm `viewKind` … `mapping` (thêm trường có mặc định, chưa phát hành → không tăng phiên bản).
- Cad: `GroupBlockSpaces.Read` chỉ trả block mặt bằng (bộ đọc mô hình không thấy block mặt cắt); `ReadAny / IsAnyGroup / SectionDefinitions / Write`. Project
  `Services/SectionBlockRenderer` (`PrepareSectionBlock` chạy MỖI lần vẽ, kể cả khi bản chèn bị dời tay; block sửa tay → chèn theo gốc lúc vẽ; `MarkUnhandledSections`;
  `PurgeUnusedSections` cuối ⟳ quét bản chèn ở mọi không gian + định nghĩa), `SectionMatchNotice`, lệnh `TPA_DEPLOY_MATCH` (Ribbon › Công trình › Cho khớp mặt cắt; C chỉ
  dựng lại khi ghi mô hình thành công), `IWallBuilder.PlaceOpening` (tâm chiếu lên tim tường, kẹp trong chiều dài tường). "Vẽ lại cả nét sửa tay" dựng lại cả block mặt cắt.
- **Chặn lúc REFEDIT / BEDIT** (lỗi thấy 16/11 trên file thử: block tường chứa 566 nét triển khai + bản chèn block nhóm lồng nhau — AutoCAD đưa MỌI đối tượng tạo trong
  phiên REFEDIT vào block đang sửa, kể cả nét tool tự vẽ lại): `BlockEditState` (`REFEDITNAME` / `BLOCKEDITOR`); `EditSync.DeferDuringBlockEdit` — lệnh vẽ lại chú thích
  (TPA_ROOM_DEPLOY_SYNC, TPA_VIEW_UPDATE) hoãn tới khi REFCLOSE / BCLOSE; ⟳, đồng bộ triển khai, Cho khớp từ chối + nhắc. Lệnh grip / đồng bộ tường vẫn chạy.
- Đã thử AutoCAD 2021 (bản sao file thử, không lưu): đóng + ⟳ → 4 block DA-MCA…D-P1-TUONG, ⟳ lần 2 giữ nguyên (cùng handle); hạ nét trần 100 → đồng bộ giữ + báo "Mặt
  cắt A – P1 … Cao trần 3200 → 3100" → Cho khớp C → phòng 3100, mặt cắt dựng lại; mép phải cửa sổ S1 +100 → "S1: rộng 1200 → 1300; S1: dời 50" → C → cửa đổi, mép trái
  giữ; sửa trần → B → về theo mô hình; REFEDIT block tường + ⟳ → từ chối, block không thêm nét; Cho khớp cuối → "đang khớp".
- Biết trước: mặt cắt chưa có VATDUNG (đồ trong mặt cắt — V5); sửa nét trong block bằng Properties (đổi layer / màu) = sửa tay không đọc được → chỉ báo khi mô hình đổi;
  nét đo bị xóa → thông số đó không đọc được; thông báo hiện trong giao dịch ⟳.

### B6 — tỷ lệ + khổ giấy (người dùng chốt 16/11, hỏi từng câu)

1. **Khổ chuẩn cố định, tool tìm tỷ lệ**: khổ chuẩn của công ty (mặc định A3 ngang, đổi ở Mẫu triển khai); tool chọn tỷ lệ CHI TIẾT NHẤT trong dãy 1/20, 1/25, 1/30, 1/50,
   1/75, 1/100 mà mặt bằng VÀ mọi mặt cắt đều vừa khổ đó → cả bộ cùng tỷ lệ, cùng khổ. 1/100 vẫn không vừa → lên khổ lớn hơn.
2. **Một hình quá dài → cả bộ xuống tỷ lệ mà MỌI hình đều vừa** (ưu tiên cùng tỷ lệ); muốn riêng hình nào chi tiết hơn → đổi ở mini panel khung tên của bản vẽ đó.
3. **Mini panel khi bấm khung tên áp cho MỌI khung bản vẽ** (Khổ / Hướng / Tỷ lệ riêng bản vẽ đó, ô "Tự" về tự chọn) và **vẽ lại đủ cho mọi loại** (hỏi thêm 3b: chữ, dim,
   bóng trục, ký hiệu theo tỷ lệ của khung — không chỉ đổi cỡ khung).

Chặng con:
| Chặng | Nội dung |
| --- | --- |
| B6a | Bộ triển khai: khổ chuẩn (Mẫu, mặc định A3 ngang) + tỷ lệ chung chi tiết nhất mọi hình vừa; không vừa ở 1/100 → khổ lớn hơn; bộ mới mặc định Tự |
| B6b | Mini panel khung tên của bộ triển khai: Khổ / Hướng / Tỷ lệ / Tự riêng từng hình → hình vẽ lại theo tỷ lệ mới, khung đổi cỡ |
| B6c | Mini panel cho mọi khung khác (mặt bằng tầng, kịch bản, mặt cắt công trình, trích đoạn): khung nhìn có tỷ lệ riêng thật (chữ / dim / bóng trục / ký hiệu theo tỷ lệ khung) — chia B6c1–B6c3 ở mục "B6c" dưới |

### Ghi chú B6a + B6b (đã code 16/11)

- **B6a** Core: `RoomDeploy.AutoScale` mặc định bật (bộ + mẫu mới; bảng nhớ trên máy mặc định Tự), `RoomDeploy.DefaultPaper` = A3; `RoomDeployRules.CommonSheet` (khổ chuẩn → khổ lớn
  hơn; mỗi khổ thử 1/20 → 1/100, lấy tỷ lệ đầu tiên mà mọi hình không có giá trị riêng đều vừa) — `BuildPerSheet` mọi hình cùng tỷ lệ; khung chung (không tách) Tự mà
  chưa chọn khổ → A3. Ô "Tự" ở bảng Triển khai không còn cần chọn khổ trước.
- **B6b** Core: `RoomDeploy.ViewSheets` (khổ / hướng / tỷ lệ riêng từng hình), `SheetKeys` (khung ↔ hình), `SheetLayout` (khung cần có sau lần vẽ — `RoomDeployRules.SheetPlaces`,
  `AttachSheetHandles`, `ViewKeys` / `SheetKey` cho bộ cũ chưa có khóa: thứ tự mặt bằng → mặt cắt bật → kịch bản). Abstractions `ISheetPlacer.UpdateSheet`, `ISheetContent`.
  Module Bộ bản vẽ: `SheetPanelHost` + `SheetQuickPanel` (bấm chọn MỘT khung → Khổ / Hướng / Tỷ lệ + "Tự chọn khổ và tỷ lệ" nếu hình có cách tự chọn), lệnh
  `TPA_SHEET_SETUP`, `SheetsCommands.UpdateDirect`; `SheetService` xét lại vùng chọn lúc rảnh nếu đang có lệnh / LISP. Module Công trình: `DeploySheetContent` (ghi giá trị riêng
  / bỏ khi Tự → vẽ lại bộ), `DeploySheetSync.Sync` sau ⟳, đồng bộ bộ, cập nhật bộ, Cho khớp — khung dời / đổi cỡ theo hình (khung đã khớp không đụng).
- Đã thử AutoCAD 2021 (bản sao file thử, không lưu): ⟳ → 5 khung A3 cùng 1:50 (trước B6 mặt cắt D ở 1:25 — mỗi hình tỷ lệ riêng); chọn khung mặt cắt D → panel hiện (kể cả
  khi chọn bằng LISP); bỏ Tự → giữ giá trị khung; chọn 1:20 → "Mặt cắt D → A2 ngang 1:20" (A3 không vừa → A2), mọi khung xếp lại hàng; bật lại Tự → A3 1:50.
- Biết trước: khung của bộ bị dời tay sẽ về lại chỗ theo bộ ở lần ⟳ sau (dời cả bộ: dời neo); B6c (khung khác) chưa làm — panel hiện cho mọi khung nhưng khung không thuộc
  bộ triển khai chỉ đổi cỡ khung, hình bên trong chưa đổi tỷ lệ.
- Sau soát (16/11): khung có sửa của đối tác chưa quét → KHÔNG đổi / dời (báo "chạy TPA_SHEET_SYNC trước", ADR-0011 nguyên tắc 4); vẽ lại bộ lỗi → báo vàng, không báo
  xong; đang REFEDIT / BEDIT → không đổi; panel chỉ hiện khi chọn ĐÚNG một khung, ẩn khi đổi bản vẽ, đổi hai ô liền tay = một lệnh; bộ cũ chưa có khóa khung mà số khung ≠
  số hình (đã bật / tắt mặt cắt sau khi đặt) → không ghép khung (khung đứng yên, panel chỉ đổi cỡ khung) thay vì dời nhầm; khung hai bộ cùng trỏ (COPY cả bộ) → không dời;
  khung đi theo cả sau Lưu dự án / bảng tầng, kịch bản, block tầng, đổi lưới, chú thích triển khai; lệnh tự đồng bộ chỉ dời khung của bộ vừa vẽ lại. Mỗi khung cần đổi
  vẫn là một giao dịch riêng (vẽ lại mọi khung + danh mục) — chậm ở bản vẽ rất nhiều khung, gom một giao dịch để sau.

### B6c — tỷ lệ riêng cho khung khác (người dùng chốt 17/11, hỏi từng câu)

1. **Mặt bằng tầng: MỖI TẦNG MỘT TỶ LỆ** — đổi tỷ lệ ở bảng nhỏ khung mặt bằng tầng = đổi tỷ lệ của tầng đó; chỉ chú thích của tầng đó vẽ lại theo tỷ lệ mới (tag
   tường / cửa, dim tự động, bóng trục, cos, tên phòng, chữ sàn, hatch vật liệu, nét đứt dầm, tên bản vẽ); tầng khác giữ. Tầng chưa đặt riêng = tỷ lệ bản vẽ ở ⚙ Cài đặt.
2. **Kịch bản có tỷ lệ riêng** — hình giữ kích thước thật; chữ, dim, tag, bóng trục, cos, hatch TRONG bản chép phóng / thu theo tỷ lệ kịch bản ÷ tỷ lệ tầng nguồn
   (vd. tầng 1:100, mặt bằng lát sàn 1:50 → chữ nhỏ còn một nửa). Chưa đặt riêng = tỷ lệ tầng. Tầng gốc không đổi.
3. **Trích đoạn giữ cách PHÓNG TO** (người dùng viết: "phóng to hình và dùng cùng dimstyle với khung và dùng thông số dimlfac để số dim hiện đúng kích thước thật dù đã
   phóng to") — hình trích đoạn phóng (tỷ lệ khung ÷ tỷ lệ trích đoạn), chữ / dim cùng kiểu dim của khung (cỡ như mặt bằng), dim đặt DIMLFAC = 1 ÷ độ phóng → số đúng
   kích thước thật.
4. **Tỷ lệ khung = tỷ lệ HÌNH CHÍNH trong khung** — tool tự tìm hình nằm trong khung (tâm hình trong khung); hình chính = mặt bằng tầng / kịch bản / mặt cắt công trình.
   Đổi tỷ lệ → hình chính vẽ lại chú thích; trích đoạn trong khung GIỮ tỷ lệ trích đoạn (vd. 1:25), độ phóng tính lại theo tỷ lệ khung mới. Khung đổi cỡ quanh TÂM hình
   chính (hình vẫn giữa khung). Khung chỉ có trích đoạn → tỷ lệ khung = tỷ lệ mặt bằng lúc tạo trích đoạn (độ phóng tính lại).
5. **Không có ô "Tự"** cho khung mặt bằng tầng / kịch bản / mặt cắt — Khổ / Hướng / Tỷ lệ luôn sáng; hình không vừa khổ → dòng nhắc vàng
   (có icon: "Không vừa khổ — chọn A2 hoặc 1:75"), không tự đổi.
6. **Tự do đổi khổ / tỷ lệ, chỉ cảnh báo** (người dùng chốt 23/11, kèm ảnh khung bộ triển khai: "cho phép người dùng có thể tự do chuyển đổi khổ, tỷ lệ, cho dù khung
   tên bị dính, chỉ hiện cảnh báo chứ không được tự nghiêm cấm") — áp cho MỌI khung (bộ triển khai, mặt bằng tầng, kịch bản, mặt cắt, trích đoạn, khung thường):
   - khổ / tỷ lệ người dùng chọn (bỏ "Tự", khổ riêng của một hình) được giữ ĐÚNG kể cả khi hình tràn / đè khung tên — chỉ báo vàng "không vừa khổ … nên chọn A2"; chỉ khi
     tick "Tự" tool mới tự chọn khổ (thay quyết định 03/11 "khổ chọn không đủ → khung dùng khổ lớn hơn" cho khổ người dùng tự chọn);
   - khung tên / mặt cắt / trích đoạn có chữ sửa tay chưa đồng bộ: KHÔNG chặn nữa — trong lệnh đổi ở bảng nhỏ (`TPA_SHEET_SETUP`) tool NHẬN chữ sửa trước (như TPA_SHEET_SYNC /
     TPA_SYMBOL_SYNC cho riêng đối tượng đó, không ghi đè im lặng) rồi đổi, kèm câu "đã nhận chữ sửa tay …". Lệnh tự chạy (⟳, đồng bộ bộ triển khai) vẫn không tự nhận — sửa của
     đối tác đi qua tab Thay đổi (ADR-0011). Bản COPY chưa đồng bộ của mặt cắt / trích đoạn vẫn bỏ qua (trùng mã với bản gốc).
7. **Khung tên theo quy chuẩn ký hiệu** (người dùng chốt 23/11, ảnh Properties ký hiệu hướng nhìn Scale X = 50: "thiết lập khung tên có tỉ lệ theo quy chuẩn như kí hiệu đã được
   trao đổi lần trước") — block khung `TPA_KHUNG_A3N` vẽ cỡ giấy (420 × 297), bản chèn Scale X = Y = Z = tỷ lệ (1:25 → 25), co giãn đều; sửa Scale X = đổi tỷ lệ khung (hình bên
   trong vẽ lại theo, như bảng nhỏ). Spec interop "Khung bản vẽ". Đã thử AutoCAD 2021: ⟳ chuyển 5 khung cũ sang `TPA_KHUNG_A3N` Scale 25 / 50 (cỡ, chữ giữ nguyên, block cũ
   xóa); SCALE ×2 (quanh góc trái dưới / góc phải trên) khung 1:50 của bộ triển khai → 1:100, bộ vẽ lại.
8. **Viền trích đoạn mặt bằng phòng = nét đứt mặt bằng gốc** (người dùng 24/11, ảnh mặt bằng phòng P1 có viền nét đứt bo góc bao NGOÀI cả dim + bóng trục: "Viền yêu cầu có
   các thông số y chang với viền của mặt bằng gốc, chỉ thay đổi độ dày, khoàng hở theo tỉ lệ, tỉ lệ từng khung trích đoạn có thể được tự thay đổi khi click vào viền bao trích
   đoạn, thứ tự theo quy tắc đã thống nhất, viền bao cách tường sau đó tới các lớp dim, tới bóng trục, trường hợp chỉ có 2 lưới cột thì chỉ cần 2 lớp dim"):
   - viền nằm ĐÚNG đường bao cắt = nét đứt bao phòng của mặt bằng gốc (cùng "Cách tường", bo góc, layer, kiểu nét, màu); độ dày = mm giấy × tỷ lệ hình, tỉ lệ nét "Tự" theo
     tỷ lệ hình (số gõ tay × tỷ lệ hình ÷ tỷ lệ nét đứt gốc). Nét đứt gốc ẩn → viền ẩn. Đổi nét đứt ở mini panel → mặt bằng triển khai vẽ lại theo. Viền bao toàn hình (TK11)
     không còn cho mặt bằng / mặt bằng kịch bản (bảng Triển khai chỉ còn chọn viền cho mặt cắt). Áp cả mặt bằng theo block nhóm (XCLIP) lẫn tầng chưa đóng block (nét cắt theo
     đường bao — trước: khung chữ nhật nới 150; hatch vẫn theo khung bao của đường bao, đồ theo tâm trong đường bao);
   - thứ tự từ tường ra: viền → hàng dim 1 cách 1d → mỗi hàng +1d → đầu nét trục cách hàng ngoài cùng 1d → bóng (d = 7 mm giấy, như B4 — nay cả khi tầng chưa đóng block);
   - hàng dim theo quy tắc dim tự động 24/10: chi tiết (mặt tường · mép trong · cửa) → trục → tổng (trục đầu → cuối); chỉ 2 trục → bỏ hàng tổng (2 hàng); không trục → chi tiết
     + tổng mặt ngoài. Bỏ hàng thông thủy riêng (chi tiết đã có mép trong);
   - bấm viền → bảng nhỏ khổ / tỷ lệ của khung chứa hình (như bấm khung tên); đổi xong khung được chọn lại, bảng giữ mở. Khung chung nhiều hình → đổi cả khung (như cũ).
   Đã thử AutoCAD 2021 (bản sao Test_B6m, tầng chưa đóng): ⟳ → viền layer TPA_TK_VIEN DASHED tỉ lệ nét 10 dày 12,5 như nét đứt gốc, dim hàng 1 cách viền 350, hàng 2 = trục (5000 /
   4000), bóng ngoài, mỗi phía 2 hàng; bấm viền → bảng "Khung bản vẽ BV-01" → 1:100 → vẽ lại đúng thứ tự, bảng vẫn mở. Chưa thử: tầng đã đóng block, đổi nét đứt ở mini panel,
   phòng chữ L.
9. **Chân dim theo quy chuẩn + tự do dời trong khung** (người dùng 24/11, ảnh góc trục A-1 mặt bằng phòng: "đồng bộ chân dim theo quy chuẩn, yêu cầu tool cho phép người dùng tự do
   move tự do các đối tượng trong khung tên, kể cả khung tên, không được khóa hoặc tự phục hồi thao tác làm cứng nhắc trong việc vẽ của người dùng"):
   - chân đường gióng như dim tự động (24/10): gốc gióng lùi 1 khoảng hàng về phía hình — hàng 1 chạm viền, hàng sau chạm hàng trước (Core `DimLine.Foot`); mặt cắt: hàng đầu
     chạm mép hình;
   - khung bản vẽ: dời tay thì giữ — module đặt lại khung (hình đổi cỡ / tỷ lệ) giữ ĐỘ LỆCH người dùng đã dời (`SheetFrame.Placed`, Core `SheetRules.PlaceKeepingUserOffset`);
     khung vẽ trước bản này chưa ghi chỗ đặt: chỉ dời → giữ chỗ hiện tại;
   - chữ trong khung tên, tên hình / tỷ lệ, chữ cos: ô KHÔNG còn khóa vị trí (kéo grip từng ô được); vẽ lại giữ độ lệch so với ô (`ToolBlocks.MovedAttributes`), đổi tỷ lệ / khổ
     vẫn đúng chỗ tương đối. Khung đang lật (MIRROR) và lần chuyển khung cũ cỡ thật → block cỡ giấy: đặt lại theo ô (một lần);
   - nét của bộ (dim, viền, chữ, ký hiệu) dời tay → giữ như trước (TK6); viền dời tay chỉ vẽ lại khi người dùng đổi chính nó (kiểu nét đứt ở mini panel, tỷ lệ khung);
   - (người dùng nói thêm 24/11: "khi tôi move cả mặt bằng trích đoạn thì khung bản vẽ tự động move theo" — không muốn) khung bản vẽ CHỈ đổi chỗ khi chính khung đổi cỡ (khổ /
     hướng / tỷ lệ); dời cả hình → khung đứng yên (thay "khung tên đi theo hình" của B6b về CHỖ ĐẶT; cỡ khung vẫn theo hình). Đã thử: dời 99 đối tượng của mặt bằng phòng +5000
     (neo, viền, dim, bóng) → đồng bộ bộ triển khai + ⟳ → khung đứng nguyên.
   Luật chung cho mọi tính năng: `AGENTS.md` mục 29 (tự do vẽ) và 30 (quy chuẩn dim).
10. **Bóng trục sát dim + bố cục tự do** (người dùng 24/11, ảnh mặt bằng phòng P1 1:25: "quy chuẩn bóng trục dời sát vào cách lớp dim ngoài cùng chỉ 1/2 khoảng cách dim. Hiện tại
   tôi không muốn việc dời mặt bằng trích đoạn thì các mặt cắt cũng dời theo, các quy chuẩn về việc move để sắp xếp bố cục, nội dung bảng vẽ phải được tự do cho người dùng tool,
   tool không được phép ràng buộc việc đó"):
   - đầu nét trục cách hàng dim ngoài cùng **½d** (trước: 1d) — như dim tự động (BubbleGap 0,5 × dimspace);
   - neo (tên mặt bằng) chỉ kéo MẶT BẰNG; mặt cắt / mặt bằng kịch bản đứng yên (bù chung `RoomDeploy.OthersKey`);
   - mỗi nét ghi điểm mốc lúc vẽ (`DeployTag.Ref` — giá trị XData thứ 9, bản cũ bỏ qua); người dùng dời NGUYÊN một hình (ĐA SỐ nét đo được — từ 3/4, `DeployViewShifts.WholeMoveShare` — lệch cùng vectơ, sai số 1 mm; 11/12: đòi MỌI nét thì chữ tên hình lệch vài mm theo font làm cả hình bị coi là sửa tay, cửa theo mẫu kẹt bản cũ; nét trên
     layer khóa / tắt / đóng băng không tính) → GHIM gốc hình (`DeployViewShift.Pinned`) — không theo bố cục tự xếp nữa — và vẽ lại hình ở đó (cập nhật theo mô hình như
     thường). Nét chỉ bị dời → vẽ lại; nét có sửa khác → giữ, điểm mốc dời theo. Xoay / phóng / lật / dời riêng vài nét → giữ như nét sửa tay. Dời nguyên mặt bằng mà không
     dời neo → neo đi theo. Khung của từng hình / khung chung tính theo chỗ thật của hình (`RoomDeployRules.PlacedBounds`) khi phải đổi cỡ. Bỏ mục của hình đã tắt;
   - "Vẽ lại cả nét sửa tay" vẫn giữ bố cục (bố cục không phải nét sửa tay).
   - (người dùng nói thêm 24/11, ảnh trước / sau đổi khung BV-01: "khi tôi thay đổi khung tên tôi chọn, tôi không muốn các khung tên khác cũng tự động vẽ lại làm lệch khung" —
     gốc: đổi khung mặt bằng → tỷ lệ chung "Tự" tính lại cho hình khác + bố cục tự xếp theo cỡ mặt bằng mới dời mặt cắt khỏi khung) → đổi khổ / tỷ lệ MỘT khung: các hình khác
     đang "Tự" nhận khổ / tỷ lệ đang có làm riêng (`RoomDeploy.KeepOtherSheets`); mọi hình trừ mặt bằng được GHIM ở chỗ vẽ lần đầu (tool chỉ tự xếp khi hình mới xuất hiện).
     Đã thử: khung mặt bằng 1:50 → 1:100 → 4 khung khác + mặt cắt A–D giữ nguyên chỗ và 1:50.
11. **Dim tới mặt lớp vữa + ký hiệu đồng bộ** (người dùng 24/11, ảnh góc phòng P1: "1/ … đối với tường có lớp vữa thì sẽ dim lớp vữa, không dim lõi tường. 2/ … kí hiệu giữa các
   bảng vẽ trước mắt phải được đồng bộ giống nhau trước, rồi nâng cao thì click vào kí hiệu để chọn kiểu/thiết lập riêng"):
   - gốc: biên phòng = mặt LÕI tường (`RoomRules.FaceLines`) → điểm dim phía trong ở mặt lõi; dim tự động dùng khối lõi. Sửa: mặt bằng phòng lùi điểm trong đúng bề dày vữa
     (`RoomDeployRules.FinishInset`), mặt cắt phòng lấy mặt lớp cắt vữa trong, dim tự động dùng `SectionSolids.FromWallFinished`;
   - ký hiệu hướng nhìn của mặt bằng phòng = CÙNG block hình thoi 4 ô (hoặc ký hiệu tự vẽ của bộ) của mặt bằng gốc, Scale = tỷ lệ hình; tag phòng = cùng thuộc tính TEN_PHONG /
     DIEN_TICH / COS, cùng chữ, cùng bố cục với tag `TPA_PHONG_` (thay vòng tròn 4 mũi tên + tag riêng trước đây). Nguồn ký hiệu trên hình = "room" (không lẫn với ký hiệu mặt
     bằng gốc khi đọc ngược / mở mini panel nét đứt);
   - bấm ký hiệu → chọn kiểu / thiết lập riêng: CHƯA làm — chặng sau, hỏi người dùng từng câu trước.
   Đã thử AutoCAD 2021 (bản sao Test_B6c3b): hướng nhìn mặt bằng phòng = TPA_TK_HUONG_AC0FF954 sx 50 như mặt bằng gốc; tag 150 / 125 / 106 như TPA_PHONG_125; dim tường 230
   (15 + 200 + 15), thông thủy 4470, mặt cắt A 230 / 4470 / 110. Chưa thử: dim tự động trên mặt bằng gốc với tường trát.
12. **Ký hiệu cùng chức năng, đồng bộ hai chiều** (người dùng 24/11: "phải đưa vào quy chuẩn và điều chỉnh các chức năng tool/mini tab của kí hiệu,... trên mặt bằng trích đoạn phải
   giống với mặt bằng gốc, tóm lại các kí hiệu, hay bất cứ thứ gì phải có chức năng đồng bộ nhau"; hỏi 1 câu "sửa ở trích đoạn áp vào đâu?" → **"Đồng bộ + thiết lập riêng"**:
   mặc định sửa ở đâu mọi bản vẽ cùng đổi; mini panel có lựa chọn riêng cho một hình). Luật chung: `AGENTS.md` mục 31. Chặng:
   | Chặng | Nội dung |
   | --- | --- |
   | S1 (24/11 — xong) | Hướng nhìn trên mặt bằng phòng: cùng thẻ nguồn (markup / elev, hình "plan") → cùng mini panel, Tab tới mặt cắt (ô theo `DrawingSlots`), sửa chữ = đổi tên mặt cắt cả hai nơi; đổi mẫu chung → ký hiệu trích đoạn đổi theo; nút gạt [Đồng bộ \| Riêng] (`DrawingElevOwn` / `DrawingElevSymbol`) — 23/12 bỏ: đổi mẫu ở đâu chỉ đổi ký hiệu đó + nút "Áp cho N ký hiệu khác" (`DeployMarkupRules.SetSymbol`, ADR-0033); ký hiệu trích đoạn bị dời tay giữ chỗ, chữ ghi lại theo tên mới |
   | S2 | Tag phòng trên mặt bằng phòng: bấm → cùng mini panel phòng tại chỗ (không nhảy sang tag gốc), sửa chữ / tên đồng bộ, kiểu tag theo ADR-0033 (chỉ tag đang chọn + nút lan) |
   | S3 | Bóng trục, tên hình / tỷ lệ, cos, ký hiệu khác trên mọi hình (mặt cắt, kịch bản, trích đoạn) — cùng chức năng + đồng bộ |
   S1 đã thử AutoCAD 2021 (bản sao Test_B6c3b): sửa A → A1 trên trích đoạn → mặt bằng gốc + tên hình A1; dời ký hiệu trích đoạn, sửa A1 → A2 trên mặt bằng gốc → trích đoạn A2,
   đồng bộ + ⟳ thêm không quay về. Chưa thử (cần chuột): bấm ký hiệu trích đoạn mở mini panel, nút gạt Riêng, Tab tới mặt cắt từ trích đoạn. Biết trước: đổi màu / layer ký
   hiệu trích đoạn (không dời) bị vẽ lại theo mẫu; sửa cùng một ô ở cả hai nơi trước một lần ⟳ → bên trích đoạn thắng, không báo.
13. **Mặt cắt theo quy chuẩn chung** (người dùng 24/11, kèm ảnh MẶT CẮT A 1:25: "review và nâng cấp toàn diện mặt cắt do tool tạo ra theo các quy chuẩn đã thống nhất"). Soát
   ảnh → lệch quy chuẩn ở 5 chỗ, đã sửa (Core `RoomDeployRules.Section`, test `Rounded_Section_Frame_…`, `Section_Dims_Follow_Common_Rows…`, `Section_Layer_Notes…`, `Note_X…`):
   | Trước | Sau (quy chuẩn) |
   | --- | --- |
   | Viền bao cả dim + bóng + cos | Viền bao PHẦN HÌNH (+ ghi chú lớp) → hàng dim (hàng 1 cách viền 1d, chân gióng chạm viền) → đầu nét trục ½d → bóng (AGENTS.md mục 30) |
   | Dim dưới: chi tiết → tổng mặt ngoài → mặt ngoài, không có hàng trục | `DimRows`: chi tiết (tường cắt tới mặt vữa · thông thủy · cửa) → trục → tổng; 2 trục → 2 hàng |
   | Dim đứng: hàng riêng tự đặt (khoảng 2,8 chữ, hàng đầu cách 1,5 chữ) | `DimRows`: chi tiết (sàn · bậu · đầu cửa · trần · dầm · sàn trên) → cos tầng (sàn → sàn trên) → tổng; cách đều 1d |
   | Bóng trục = vòng tròn + chữ rời, cách dim ~1 khoảng | Block bóng dùng chung với lưới (`DeploySymbol.GridBubble`, mục 31), đầu nét ½d ngoài hàng ngoài cùng |
   | Ghi chú lớp: chữ 0,85 cỡ, căn giữa theo bề rộng ước lượng (dòng so le), ghi chú trần treo DƯỚI gạch ngang, đè cửa | Chữ 2,5 mm giấy, căn trái thẳng mép (`DeployText.LeftAligned`), chữ NẰM TRÊN gạch ngang cả sàn lẫn trần, đường dẫn tránh ô cửa / mã cửa (`RoomDeployRules.NoteX`) |
   Cos: ngoài viền bên phải, cách 1d. Bộ cũ tự vẽ lại một lần ở ⟳ (dấu `|matcat2411`). Giữ như cũ: cao tường theo mô hình (tường thấp hơn đáy sàn trên thì có khe — đúng mô
   hình); sàn trên / dưới vẽ chạy quá tường cắt 100 mm. Cao trần (thông thủy) đọc ở cos trần, không còn dim riêng khi có cửa (theo hàng chi tiết → cos tầng).
   Chưa thử AutoCAD (AutoCAD thử của người dùng đang mở — không chạy đè): F 951–955. Biết trước: ghi chú trần dài hơn đoạn tường trống cạnh cửa thì vẫn đè (chưa chỗ vừa) —
   xử lý ở bước ký hiệu vật liệu + bảng ghi chú (dưới).
   **Bước sau** (người dùng 24/11, làm SAU khi mặt cắt hoàn thiện): ký hiệu vật liệu trên mặt cắt theo kiểu ký hiệu bản vẽ kiến trúc + **bảng ghi chú ký hiệu vật liệu** — chặng
   mới, hỏi người dùng từng câu trước khi viết spec.
14. **Mặt cắt lượt 2** (người dùng 24/11, kèm ảnh mặt cắt A + bảng Layer & màu + ảnh hatch ANSI31 góc 45 tỉ lệ 50 — 8 mục). Hỏi 2 câu (dầm): "Tạo dầm thật" + "Theo trục
   lưới" (dầm 200×400 trên mọi nhịp trục đi qua phòng, đỉnh = sàn tầng trên). Đã làm:
   | Mục người dùng | Làm |
   | --- | --- |
   | 1. Layer chưa đúng thiết lập | Nét có vai trò (`DeployLine.Role`, `DeployLayers.Slab / Beam / Column / Door / Room`) → layer bảng ⚙ Tiêu chuẩn: sàn / dầm / cột / lanh tô → layer kết cấu, cửa → layer cửa (nét khuất cánh giữ layer nét khuất), viền → `LayerIds.Border`, mọi ký hiệu → layer ký hiệu, tag phòng → layer phòng. Áp cả mặt bằng phòng (`AssignRoles`) |
   | 2. Viền chưa đúng quy chuẩn | Viền mặt cắt = `Border` y hệt mặt bằng phòng (nét đứt bao phòng: layer, kiểu nét, màu, độ dày, bo góc), cách mặt ngoài tường cắt / đáy sàn dưới / đỉnh sàn trên đúng "cách tường"; nét / hatch ngoài viền cắt bỏ (`ClipToBorder`); viền TK11 (nhóm "Viền bao" trong bảng Triển khai) bỏ — code `FrameAround`, `FrameEntity`, thuộc tính Frame* của VM không dùng từ 24/11 |
   | 3. Bỏ hatch lớp vữa, trần… | Trát tường, lớp hoàn thiện sàn, lớp trần chỉ nét (ký hiệu vật liệu + bảng ghi chú ở bước sau) |
   | 4. Sàn dư qua trục 1 | `SlabSpans`: sàn thật của mô hình cắt theo đường cắt; chưa có sàn → mặt ngoài tường → mặt ngoài tường |
   | 5. Thiếu dầm | `IBeamBuilder` (module Cấu kiện): tầng chưa có dầm nào → dầm thật 200×400 trên nhịp trục qua phòng (`BeamRules.SpansInArea`: đoạn trong phòng nới dày tường > 2 × dày tường), gắn lưới, trim. Mỗi bộ xét MỘT lần (`RoomDeploy.AutoBeams`) ở lần triển khai / ⟳ — xóa dầm sau đó không bị thêm lại; phòng chưa xét cùng tầng xét chung; layout giấy / REFEDIT / tầng khác đang đóng block → để lần sau |
   | 6. Thiếu trục cao độ | Nét trục ngang ở cos tầng này + sàn tầng trên, từ mép trái viền tới mũi cos; hạ cos → thêm cos tầng |
   | 7. Cửa / lỗ trống không thấy, thiếu lanh tô | Tường cắt qua cửa → lõi + trát hở đúng khoảng cao lỗ, lanh tô bê tông cắt trên đỉnh lỗ (layer kết cấu); lanh tô nhìn thấy (nét khuất) luôn có — thiết lập lanh tô chưa có → mặc định cao 150 gối 200; mã cửa đặt trên lanh tô |
   | 8. Lớp cấu tạo trần | Trần có lớp thạch cao: tấm (bề dày theo lớp trần của phòng) → nét khung xương cách mặt trên tấm 30 → hatch ty treo ANSI31 xoay 45° (khoảng in 6,35 mm = tỉ lệ 50 ở 1:25) tới đáy sàn trên, chừa dầm |
   Bộ cũ tự vẽ lại ở ⟳ (dấu `|matcat2411b`). Biết trước: dầm tự thêm chỉ khi tầng CHƯA có dầm nào — phòng triển khai sau trên tầng đã có dầm (kể cả dầm tự thêm cho phòng khác) không
   thêm (dùng Dầm theo lưới); tấm thạch cao dày theo dữ liệu phòng (mẫu cũ 9, người dùng nói 10 — sửa lớp trần trong bảng Triển khai); hai số dim ngắn liền nhau (100 / 400 ở
   đầu dầm) có thể chồng chữ (dim AutoCAD Dimtix). Chưa thử AutoCAD (AutoCAD thử của người dùng đang mở): F 956–965.
15. **Mặt cắt lượt 3** (người dùng 25/11, ảnh mặt cắt A 1:25 sau lượt 2: "review kết quả, điều chỉnh nâng cấp theo quy chuẩn và đề xuất"). Soát ảnh (đo điểm ảnh) + code:
   | Thấy trên ảnh | Gốc | Làm |
   | --- | --- | --- |
   | MỌI hatch mất (lõi tường, sàn, dầm, lanh tô, ty treo) — ảnh lượt trước còn | Lượt 2 đặt `PatternAngle` TRƯỚC `SetHatchPattern` → eInvalidInput (theo diễn đàn Autodesk; tool bắt lỗi, xóa hatch dở) | `EntityFactory.FillHatch`: mẫu trước, góc ≠ 0 mới đặt góc rồi gán lại mẫu; góc 0 = y hệt trước lượt 2 |
   | Tường cắt qua cửa sổ chỉ là khoảng trống | Lượt 2 chỉ hở tường + lanh tô | Ô cửa bị cắt (`SolidOpening.Id` → loại cửa `WallOpening.Symbol` / `RoomDeployInput.SymbolOf`): cửa sổ / vách kính = khung sâu ≤ 60 giữa lõi + nét kính; cửa đi = khuôn trên (sâu ≤ 100, cao 50) + cánh đóng dày 40; lỗ thủng để trống — layer cửa (`RoomDeployRules.CutOpeningShapes`) |
   | Dim đứng thiếu bậu / đầu cửa sổ bị cắt | Hàng chi tiết chỉ lấy cửa trên tường nhìn thấy | Bậu + đầu ô cửa bị cắt vào hàng chi tiết |
   | Đáy dầm nhìn thấy phía sau vẽ màu kết cấu như dầm cắt | Lượt 2 gán vai trò dầm cho nét nhìn thấy | Dầm / cột nhìn thấy = nét thấy (A_Seen); chỉ phần CẮT lên layer kết cấu |
   Bộ cũ tự vẽ lại ở ⟳ (dấu `|matcat2511`). Đề xuất chờ người dùng chốt (không tự làm): (a) tường không nằm dưới dầm mà thấp hơn đáy sàn trên (ảnh: tường 110 bên phải
   đỉnh 3200, sàn trên đáy 3480) — tự kéo tường lên tới đáy sàn / đáy dầm trong mô hình hay chỉ trong mặt cắt; (b) hình vượt ra ngoài trục cuối (ảnh: phần phòng qua trục 2) —
   thêm hàng tổng mặt ngoài → mặt ngoài dù chỉ 2 trục; (c) ghi chú trần thêm dòng "Khung xương 30" + "Ty treo" (hay để bảng ghi chú vật liệu). Chưa thử AutoCAD (AutoCAD thử của
   người dùng đang mở): F 966–970.
16. **Mặt cắt lượt 4** (người dùng 25/11, ảnh góc trên trái mặt cắt A sau lượt 3 — hatch đã hiện lại): "thiếu nét vữa, sàn bị lòi ra so với trục và dầm, lanh tô cửa cao ban
   đầu 100mm, trường hợp tường có lớp vữa thì trên dưới cửa phải có lớp vữa". Đã làm:
   - Sàn chưa có trong mô hình dừng ở MẶT KẾT CẤU ngoài (mặt lõi tường = mặt dầm / trục), không ra tới mặt vữa.
   - Vữa mặt tường: trong phòng chạy tới đỉnh tường (không dừng ở trần); dầm / cột BẰNG mặt tường ngay trên đỉnh tường → vữa chạy tiếp lên mặt dầm; phía ngoài, sàn dừng ở
     đúng mặt đó → vữa bọc luôn mép sàn trên / dưới. Trần, khung xương, ty treo chạy giữa hai mặt vữa trong.
   - Tường có vữa → ô cửa bị cắt bọc vữa dưới lanh tô + trên bậu (dày = lớp vữa dày nhất của tường); khung / kính / cánh nằm giữa hai mặt vữa; dim bậu / đầu cửa tới mặt vữa.
   - Lanh tô mặc định cao 100 (trước 150) — `LintelSettings`; bản vẽ đã lưu thiết lập lanh tô giữ số đã lưu.
   Dấu `|matcat2511b`. Chưa thử AutoCAD: F 971–974. Phần ghi chú leader (cùng tin nhắn) = chức năng mới → hỏi từng câu, ghi ở câu 17.
17. **Ghi chú vật liệu hoàn thiện bằng leader** (người dùng 25/11: "phần ghi chú sẽ dùng nét leader và text để ghi chú vật liệu cấu tạo hoàn thiện trên mặt cắt (trần, tường thấy
   hoàn thiện, sàn…) … chỉ và móc ra bên ngoài khỏi viền bao thêm text ghi chú, gióng hàng leader text thẳng hàng, trình bày đẹp, ưu tiên 2 bên của mặt cắt, người dùng có thể
   move tự do, tool cũng có chức năng tự động giữ điểm bắt của leader giống kí hiệu bên ký hiệu trích đoạn nhưng không được ràng buộc tuyệt đối"). Hỏi 3 câu:
   | Câu | Chốt |
   | --- | --- |
   | Bố cục chữ | **Theo phía gần**: điểm chấm ở nửa trái hình → cột trái ngoài hàng dim đứng ngoài cùng (+1 khoảng dim), chữ căn phải; nửa phải → cột phải ngoài ký hiệu cos (+1 khoảng), chữ căn trái. Xếp từ trên xuống theo cao độ điểm chấm, chỉ dời xuống (leader không cắt nhau), cách nhau ≥ 2,4 cỡ chữ, né dải vạch cos / gióng dim |
   | Nội dung | **Một leader một dòng, chỉ ghi vật liệu hoàn thiện**: ô hoàn thiện trần / tường / sàn của phòng (`Room.CeilingFinish` / `WallFinish` / `FloorFinish`); trống → tên lớp trần dưới cùng / lớp sàn trên cùng; tường trống → không ghi |
   | Đối tượng | **Multileader** chuẩn AutoCAD, kiểu `TPA_TK_GHICHU_<tỷ lệ>` (đầu chấm 1 mm giấy, chữ 2,5 mm, vai 2, khe 1, màu theo layer), layer chữ — dời chữ thì đầu chấm đứng yên; MLEADERALIGN dùng được |
   Điểm chấm: trần = mặt dưới trần ở ¾ bề ngang; tường nhìn thấy = 0,55 cao trần, gần 0,7 bề ngang, né ô cửa; sàn = giữa lớp mặt sàn ở ¼ bề ngang. Core `RoomDeployRules.MaterialNotes` /
   `StackNoteYs` / `DeployNote` (`RoomViewDrawing.Notes`); ghi chú cấu tạo nhiều dòng trong hình (TK13) bỏ.
   **Giữ điểm bắt, không ràng buộc tuyệt đối** (tool tự quyết theo lời người dùng): ghi chú chưa sửa → vẽ lại như mọi nét; người dùng dời chữ / chấm / sửa chữ → KHÔNG vẽ lại,
   chỗ chữ giữ, đầu chấm đi theo cấu kiện khi mô hình đổi (trừ khi người dùng đã tự dời chấm), chữ theo ô hoàn thiện mới (trừ khi người dùng đã sửa chữ) — `DeployNoteRules.Follow`,
   thẻ `DeployTag.Note` (chỗ chấm + chữ lần tool đặt, XData thứ 10). Không báo "giữ N nét đã sửa tay" cho ghi chú; ghi chú không dùng để nhận ra dời nguyên hình. Xóa ghi chú →
   ⟳ vẽ lại (như nét khác). Biết trước: định dạng MTEDIT (đậm, màu) mất khi ô hoàn thiện đổi chữ; đầu chấm có thể rơi vào giữa chữ dài trên hình nhỏ. Dấu `|matcat2511c`.
   Chưa thử AutoCAD: F 975–980 (cần kiểm chữ đứng đúng giữa vai, vân tay ổn định sau khi lưu / mở lại).
18. **Mặt cắt lượt 5 + leader như trích đoạn** (người dùng 25/11, ảnh mặt cắt A + ảnh ký hiệu trích đoạn). Đã làm (Core + bản vẽ):
   | Người dùng | Làm |
   | --- | --- |
   | Tường không có dầm bên trên thì kéo lên tới đáy sàn | Mặt cắt: lõi tường thấp hơn đáy sàn trên, không có dầm ngay trên → vẽ tới đáy sàn (dầm cao hơn đỉnh tường → tới đáy dầm), vữa kéo theo. Mô hình GIỮ NGUYÊN (chỉ hình cắt) |
   | Cả mặt bằng và mặt cắt đều có dim đủ 4 hướng | Mặt bằng phòng: dưới / trên (cửa trên cạnh phía đó) + trái / phải; mặt cắt: trên = như dưới, phải = chi tiết tường phải (bậu / đầu cửa bị cắt bên phải) → cos tầng → tổng; cos ra ngoài hàng dim phải; nét trục ra ½ khoảng ngoài hàng dim phía không bóng (bóng vẫn ở dưới / trái) |
   | Dim khi có vữa: 900 chứ không phải 915 | Ô cửa của mô hình = ô HOÀN THIỆN: lỗ trong lõi tường rộng hơn mỗi phía một lớp vữa, vữa bọc nằm ngoài ô cửa, lanh tô đặt trên lớp vữa; dim bậu / cao cửa = số của cửa |
   | Bê tông trên gạch, gạch trên vữa | `RoomDeployRules.OrderSectionLines`: vữa tường → lõi tường (+ nét khác) → bê tông (sàn, dầm, cột, lanh tô) — vẽ sau nằm trên |
   | Thiếu ghi chú hoàn thiện tường thấy | Ô hoàn thiện tường trống → "Sơn nước hoàn thiện" (`DefaultWallFinish`) — sửa ở mini panel (bước sau) |
   | Leader gọn: tường thấy thẳng, sàn / trần vuông góc; chữ nằm trên leader như trích đoạn | `DeployNote.Elbow`: trần móc xuống, sàn móc LÊN (không xuyên bê tông), rồi ngang ra cột chữ; tường thấy: chấm dời ngang vai → thẳng. Multileader chữ "gạch chân dòng cuối" (AttachmentBottomLine) — chữ nằm trên vai; kiểu `TPA_TK_GHICHU_<tỷ lệ>` cũ của tool tự đổi sang chữ trên vai |
   | Không cần lanh tô nét đứt ở tường thấy | Bỏ; mã cửa ngay trên ô cửa. Lanh tô chỉ ở tường bị cắt |
   Hỏi 3 câu cho mini panel ghi chú (chức năng mới — bước sau): **giữ Multileader** (grip sẵn của AutoCAD: chấm, điểm gãy, vai, chữ); **mẫu nội dung = thư viện trên máy
   chia nhóm Trần / Tường / Sàn** (%AppData%\TPArch, ô chọn theo loại ghi chú + nút Lưu thành mẫu); **sửa chữ = ghi vào ô hoàn thiện của phòng** (mọi mặt cắt / tag / thống kê
   cùng đổi) + nút gạt [Đồng bộ | Riêng]. Kiểu leader trong panel (tool tự đặt theo mẫu trích đoạn): đầu (Chấm / Mũi tên / Gạch / Không), dáng (Thẳng / Vuông góc).
   Biết trước: bộ mẫu rộng thêm (dim 4 phía + cột ghi chú hai bên) → cùng tỷ lệ có thể cần khổ lớn hơn (bộ test: A3 → A2). Dấu `|matcat2511d`. Chưa thử AutoCAD: F 981–989.
19. **Mini panel ghi chú vật liệu** (người dùng 25/11; 3 câu đã chốt ở câu 18). Bấm chọn MỘT Multileader ghi chú (khóa `{hình}/N/{trần|tường|sàn}`) khi không có lệnh → panel
   (`Services/DeployNotePanelHost`, `ViewModels/DeployNoteQuickViewModel`, `Views/DeployNoteQuickPanel`); bấm ghi chú KHÔNG chuyển vùng chọn sang tag phòng (grip chấm / điểm gãy /
   vai / chữ của AutoCAD dùng được ngay). Ô: **Nội dung** (gõ + Enter / rời ô = áp) · **Mẫu** (thư viện trên máy theo loại `NotePresetLibrary`, `%AppData%\TPArch\RoomDeploy\notes.json`,
   bộ mẫu ban đầu; chọn = áp; icon Lưu thành mẫu / Bỏ mẫu) · **Đầu leader** (Chấm tròn / Mũi tên / Gạch chéo / Không đầu) · **Dáng** (Thẳng / Vuông góc) · nút gạt
   **[Đồng bộ | Riêng]** (23/12 bỏ, ADR-0033: chữ gõ chỉ đổi ghi chú này, ↺ theo hoàn thiện của phòng, nút "Áp cho N ghi chú khác" mới ghi vào phòng). Lệnh `TPA_ROOM_DEPLOY_NOTE` (`Commands/ProjectCommands.DeployNote.cs`, một bước UNDO): chữ Đồng bộ → ô hoàn thiện trần / tường / sàn của phòng
   (`IRoomBuilder.SaveRoom`, ngoài giao dịch) → mọi mặt cắt / tag cùng đổi; chữ Riêng, đầu, dáng → `RoomDeploy.Notes` (`DeployNoteSetting`, khóa "hình/ghi chú") + áp thẳng lên
   Multileader đang chọn (`RoomDeployRenderer.ApplyNoteEdit`: giữ chỗ đã kéo); ghi chú chưa kéo thì đóng lại vân tay → ⟳ vẫn vẽ lại từ dữ liệu. Vân tay Multileader tính mọi đỉnh +
   đầu mũi tên (kéo điểm gãy / đổi đầu bằng Properties = sửa tay → giữ); ghi chú vẽ bằng công thức cũ vẫn nhận là chưa sửa. Chưa thử AutoCAD: F 990–996.
20. **Mặt cắt lượt 6** (người dùng 25/11, 3 ảnh — ảnh thử mặt cắt A, ảnh phóng chỗ cửa sổ, hình mẫu cách trình bày leader + layer): "bỏ kí hiệu cote 2m8; không cần dim dầm;
   thiếu nét thấy cạnh tường chỗ cửa sổ; hình 3 mô tả cách trình bày các leader và layer theo quy chuẩn". Ảnh thử cho thấy Multileader bị AutoCAD tự xếp lại (mất điểm gãy,
   chữ ngang vai) và một Multileader chỉ nằm trên MỘT layer → hỏi 1 câu → chốt **"Leader + chữ như trích đoạn"** (đổi lựa chọn Multileader ở câu 18). Đã làm:
   - Bỏ cos trần (+2.800); bỏ dim đáy dầm ở hàng đứng; mép ô cửa phía sau mặt cắt (má cửa) = nét thấy ở hai mặt tường hoàn thiện, cao đúng ô cửa.
   - Ghi chú = **Leader** (đầu chấm, layer ký hiệu, kiểu dim `TPA_TK_LEADER_<tỷ lệ>`; mũi tên đặc = kiểu `…_F`) + **chữ** (layer chữ) NẰM TRÊN vai, sát ĐẦU NGOÀI; đầu ngoài
     cả cột thẳng hàng (cột trái: mép cột − chữ dài nhất, chữ canh trái; cột phải: mép cột + chữ dài nhất, chữ canh phải); trần gãy xuống, sàn gãy lên, tường thấy thẳng.
     Khóa `{hình}/N/{loại}/L` + `/T`; Multileader ghi chú bản trước tự xóa khi vẽ lại.
   - Giữ điểm bắt như trích đoạn: kéo chữ (grip / MOVE) → sau lệnh tool nối lại đầu ngoài leader tới chữ (`NotesDisconnected` theo chỗ nhớ của chữ, cờ "chỉ ghi chú" riêng
     ở bộ theo dõi — nhẹ); kéo đỉnh leader → giữ, chấm vẫn theo cấu kiện trừ khi đã kéo chấm. Mini panel áp lên cả chữ + leader.
   Dấu `|matcat2511e`. Chưa thử AutoCAD: F 997–1003.
21. **Dời chữ ghi chú sang phía bên kia** (người dùng 25/11: "nâng cấp có thể dời chữ ghi chú qua bên cạnh thì tool tự động gióng text chuẩn lại"): chữ kéo qua phía bên kia
   điểm chấm → ngay sau lệnh tool đổi canh (trái ↔ phải) và gióng đầu ngoài theo cột phía mới (`RoomViewDrawing.NoteLeftColumn / NoteRightColumn / NoteLeftOuter /
   NoteRightOuter`; chữ không đè hàng dim / cos), cao độ chữ giữ chỗ người dùng kéo, leader nối lại. Cùng phía → giữ nguyên chỗ (tự do, mục 29). F 1004.
22. **Ký hiệu cao độ (cos) — mini panel + mẫu** (người dùng 25/11, ảnh block "level_elev": ◐ tròn chia 4 ở mặt bằng, ▽ tam giác ở mặt cắt; số cos trên vạch, tên "TẦNG 1"
   dưới vạch; "hãy tận dụng những kí hiệu tool đã viết trước đó"). Hỏi 3 câu:
   | Câu | Chốt |
   | --- | --- |
   | Phạm vi | **Cả 3 nơi, đồng bộ** (mục 31): Ghi cos / khung mặt bằng tầng, mặt cắt / mặt đứng công trình, mặt cắt phòng của bộ triển khai — cùng block, cùng mini panel. Làm theo chặng: C1 mặt cắt phòng + mẫu; C2 mặt bằng / mặt cắt công trình |
   | Mẫu mặc định | **Mặt bằng = tròn chia 4, mặt cắt / mặt đứng = tam giác ▽**; block có thuộc tính COS (trên vạch) + TEN (dưới vạch), mm giấy × tỷ lệ; đổi được sang mẫu khác hoặc ký hiệu tự vẽ (thư viện `TPA_LEVELMARK_NEW`) |
   | Mini panel | **Mẫu · Tên dưới vạch (tự = tên tầng, gõ được, ẩn / hiện) · Số cos (tự theo mô hình, GÕ TAY được — vd. "+3.550 (TCN)") · Phía (trái / phải)** · nút "Áp cho N ký hiệu cos khác" (23/12, thay [Đồng bộ \| Riêng] — ADR-0033) |
   **C1 đã làm (mặt cắt phòng):** Core `LevelMarkTemplates` (tam giác ▽ tô nửa / tròn chia 4 tô 2 ô — mm giấy, thuộc tính COS trên vạch + TEN dưới vạch, phía trái = lật
   gương, chữ canh phải), `LevelMarkRules` (`Resolve`, `LeftSide`, `Apply`), thiết lập `RoomDeploy.LevelMarks` (`DeployLevelMarkSetting`: "*" mẫu + phía chung, "lv:<mm>" tên / số
   cos chung theo cao độ, "<hình>/<loại>" riêng, "<hình>/*" phía riêng). Mặt cắt: loại `floor` / `level` (hạ cos) / `upper`, tên tự = tên tầng / tầng trên (`RoomDeployInput.UpperLevelName`);
   bỏ cos trần (câu 20); phía trái → cos ngoài hàng dim trái, cột ghi chú lùi ra ngoài cos. Panel `Services/DeployLevelPanelHost` + lệnh `TPA_ROOM_DEPLOY_LEVEL`: Đồng bộ ghi cho MỌI
   bộ của bản vẽ (vẽ lại cả); chữ sửa bằng EATTEDIT đọc ngược vào thiết lập trước khi vẽ lại; ký hiệu đã dời / xoay / đổi layer / kéo thuộc tính → giữ chỗ. Bật Riêng lần đầu
   chép cách đang thấy, bật lại giữ mục riêng cũ. Dấu `|matcat2511f`. Chưa thử AutoCAD: F 1005–1011.
   **Kích thước theo mẫu người dùng** (25/11 — "file cad test có 2 kí hiệu cote cao độ chuẩn tỉ lệ 1/100… block phải có tỉ lệ đúng theo quy chuẩn như ký hiệu hướng
   nhìn"): đọc block `level_elev` / `level_sec` trong file thử bằng AutoCAD Core Console (bản sao, không đụng AutoCAD đang mở). Block vẽ theo 1/10 mm giấy (chữ 26 / 20 →
   chèn Scale 10 ở 1/100) → mẫu tool vẽ đúng các số đó theo mm giấy, chèn Scale = tỷ lệ: chữ Arial cos 2,6 / tên 2,0; tròn: R2 + R1,667 (tô ô trên-trái + dưới-phải của vòng
   trong), gạch đứng ±3,333, vạch −3,333 → 11,689, cos (2,5; 1,0), tên (2,5; −3,1); tam giác: mũi tại điểm đo, cao 2,353, rộng 7,06 (tô nửa trái), vạch cao độ ±1,765,
   gạch đứng tới 8,706, vạch cos y = 4 từ −3,53 → 18,95, cos (3,765; 5,4), tên (3,765; 0,3). Bỏ: vành tô gradient giữa hai vòng của level_elev. Dấu `|matcat2511g`. F 1012.
   **Sửa theo BẢN CHÈN thật** (25/11, ảnh so sánh: "tam giác do tool vẽ vẫn chưa giống kích thước, hatch trong kí hiệu nên chuyển sang màu cho giống mẫu, với tỉ lệ 1/25
   thì chữ là 62.5 factor 0.8, còn tên tầng là size 50 factor 0.8"): đọc bản chèn trong file đã lưu — `level_sec1` chèn Scale 1,736 ở 1/25 (6,944 ở 1/100) → 1 đơn vị block
   = 1/14,4 mm giấy (không phải 1/10 như đoán từ cỡ chữ); `level_elev` chèn Scale 10 ở 1/100 (vòng giữ cỡ). Chữ: cos 2,5 / tên 2,0 mm giấy, **width factor 0,8** (cả
   hai mẫu). Tam giác: cao 1,634, rộng 4,902, vạch cao độ ±1,225, gạch đứng 6,046, vạch cos y = 2,778 từ −2,451 → 12,053, cos (3,24; 3,76), tên (3,24; −0,39) — chỗ chữ
   theo bản chèn (người dùng đã dời chữ so với định nghĩa block). Tròn: chữ x = 3,0. Vùng tô = hatch SOLID **xám 251** (như hatch layer A_Hatch của mẫu), không còn
   Solid ByBlock (ăn màu vàng của layer ký hiệu). Dấu `|matcat2511h`. F 1012 sửa.
   **Mẫu tam giác lượt 3** (10/12, ảnh người dùng sửa block COS / TEN: "chỉnh model ký hiệu tương tự hình 1"): vạch cos y = 4,0 (trước 2,778), gạch đứng 7,25 (trước 6,046),
   cos (3,24; 5,0), tên (3,24; 0,55) — tên NẰM GIỮA vạch cos và mũi, không cắt nét cao độ đi qua mũi (nét sàn bảng cửa, trục cos, mặt cắt). Mọi nơi dùng mẫu tam giác cùng
   đổi (mục 31); bản vẽ cũ đổi khi hình vẽ lại (tên block theo băm hình). F 1630.
   **Lỗi ô tô cos tròn** (25/11, ảnh: hai "đốm" xám tràn ra ngoài vòng): bộ vẽ hatch gộp dây cung thành cung bằng sai số 0,6 mm (mm thật), mà ký hiệu vẽ theo mm GIẤY
   (vòng trong R1,667) → cả tâm quạt cũng "nằm trên cung", vòng bị gộp sai. Sửa gốc: `AppendHatch(…, arcTolerance)`, vùng tô ký hiệu dùng 0,01 → ô quạt = tâm + cung 90°
   thật (test so diện tích = ¼ vòng trong). Ký hiệu hướng nhìn không đổi (vòng R3,5 vẫn gộp đúng, hình thoi giữ cạnh thẳng). F 1013.
23. **Tag phòng v2, cos mặt bằng, mini panel viền, đường cắt theo ký hiệu, sửa cấu kiện trên hình** (người dùng 25/11, 2 ảnh mặt bằng phòng 1/100 + 7 mục; mục 1 = lỗi ô tô
   cos tròn — xong ở câu 22; mục 7 = quy tắc chung → AGENTS.md mục 32). Lời người dùng: "Tên phòng 1 dòng size 250 in đậm, dưới tên phòng là diện tích m2, tên phòng và
   diện tích là block att, click vào có minitab, có thể ẩn diện tích hoặc ẩn tên phòng. Dưới tên phòng căn giữa là kí hiệu cote mặt bằng. Khi chọn vào đường bao trích
   đoạn có minitab … ẩn hiện phần tên phòng và cote, điều chỉnh tỉ lệ … riêng của trích đoạn (khác với tỉ lệ khung tên). Khi chọn vào mặt bằng hoặc mặt cắt trích đoạn có
   thể sửa được các cấu kiện luôn như tường sàn dầm, cửa, đà, lanh tô … bằng minitab. Khi move kí hiệu cắt trên các mặt bằng thì mặt cắt cũng tự bim lại". Hỏi 8 câu:
   | Câu | Chốt |
   | --- | --- |
   | Tag phòng mới áp ở đâu | **Mọi nơi, đồng bộ** (mục 31): mặt bằng gốc + mặt bằng triển khai cùng block, cùng bố cục; ẩn tên / diện tích theo Đồng bộ (phòng) \| Riêng (hình) |
   | Cỡ chữ | Tên phòng 1 dòng, chữ HOA, **đậm** (kiểu chữ Arial Bold), **2,5 mm giấy** (250 ở 1/100); diện tích "20.70 m²" **2,0 mm giấy** chữ thường |
   | Cos dưới tên | **Block cos riêng, mẫu tròn chia 4** (cùng block + mini panel cos câu 22 — đây là C2 phần mặt bằng), căn giữa dưới diện tích, dời riêng được |
   | Dời ký hiệu → mặt cắt | **Cắt qua tâm ký hiệu**: đường cắt mặt cắt A–D song song cạnh nhìn, đi qua tâm ký hiệu hướng nhìn; MOVE / grip ký hiệu → sau lệnh vẽ lại mặt cắt (thay cách cũ: luôn cắt ở nửa chiều sâu phòng) |
   | Tỷ lệ riêng của hình | **Phóng như trích đoạn** (B6c3c): hình vẽ ở tỷ lệ riêng trong khung tỷ lệ khác, chữ / dim / ký hiệu theo tỷ lệ hình, số dim đúng thật (DIMLFAC) |
   | Ẩn / hiện trên panel viền | **Tag phòng (tên + diện tích)** và **cos mặt bằng** — riêng hình đó (không có dim / hướng nhìn) |
   | Sửa cấu kiện trên hình | **Sửa thẳng mô hình**: bấm cấu kiện trên hình triển khai → CÙNG mini panel như trên mặt bằng gốc; đổi số → mô hình đổi, mọi hình vẽ lại |
   | Làm loại nào trước | **Cửa + lanh tô** (kiểu, rộng, cao, bậu, lanh tô cao / gối), rồi tường, dầm, sàn |
   Chặng: **R1** tag phòng v2 (2 dòng, đậm, ẩn tên / diện tích — mini panel phòng + Đồng bộ \| Riêng trên hình) · **R2** cos mặt bằng dưới tag (C2a) · **R3** mini panel viền mặt
   bằng phòng: ẩn / hiện tag + cos, tỷ lệ riêng phóng như trích đoạn · **R4** đường cắt qua tâm ký hiệu hướng nhìn · **R5** bấm cửa / lanh tô trên hình triển khai → mini panel
   cửa sửa mô hình · **R6** tường, dầm, sàn.
   **R1 đã làm (25/11):** `RoomAttributeTags.Visible` = TEN_PHONG (kiểu chữ "Arial Bold" / arialbd.ttf) + DIEN_TICH ("20.70 m²" — số phòng chỉ còn ở thuộc tính ẩn SO_PHONG);
   COS chuyển sang thuộc tính ẩn. `TagLayout`: tên = cỡ chữ tầng (2,5 mm giấy × tỷ lệ), diện tích 0,8 ×, khe 0,4 ×. Block tag tên mới (`v2|` trong băm) → tag cũ đổi block ở lần
   cập nhật phòng sau (TPA_ROOM_UPDATE / ⟳). Ô chữ kéo grip được (`LockPositionInBlock = false`), chỗ đã kéo giữ khi vẽ lại. Phòng có cờ `tagHideName` / `tagHideArea` (nút
   mắt trên mini panel phòng, cạnh ô tên / dòng diện tích) → `AttributeReference.Invisible` trên tag mặt bằng gốc + tag mọi bộ triển khai (kể cả tag đã dời tay —
   `RefreshKeptRoomTags`); ẩn / hiện đổi bằng Properties được đọc ngược vào cờ (`RoomRenderer.AdoptVisibility`). Tên block ký hiệu tính cả kiểu chữ / hệ số rộng. Dấu
   `|tagv2`. Riêng từng hình (ẩn tag cả hình) → R3. F 1014–1018.
   **R2 đã làm (25/11):** cos mặt bằng = ký hiệu cos chung (`LevelMarkTemplates`, mẫu tròn chia 4) căn giữa dưới tag (`LevelMarkTemplates.UnderTag`, cách 0,4 × cỡ chữ).
   - Bộ triển khai: mặt bằng phòng thêm ký hiệu loại `LevelMarkRules.Plan` (bấm → mini panel cos như mặt cắt; mục chung riêng `*mb` — đổi mẫu cos mặt bằng không đổi mặt cắt;
     tên dưới vạch mặc định trống). Tìm chỗ trống cho cả cụm tag + cos.
   - Mặt bằng gốc: mỗi phòng một block cos riêng (cùng định nghĩa block — `TPArch.Cad.AutoCAD.Interop.SymbolBlocks` dùng chung với bộ triển khai), dữ liệu `tpa.roomcos`
     (mã phòng, điểm tag + chỗ cos lúc ghi, đặt riêng, chữ cos đã ghi), handle lưu ở `Room.LevelMarkHandle`. Core `RoomLevelMarkRules.Follow`: dời, xoay, lật, phóng tag → cos đi theo (chọn cả
     hai không làm hai lần); dời riêng cos → giữ chỗ người dùng; chưa dời riêng → tự căn lại khi đổi tỷ lệ / chữ. `CosText`: chữ sửa bằng EATTEDIT giữ. Xóa cos tay → phòng
     ẩn cos (`TagHideLevel`), tool không tự vẽ lại; nút mắt "Cos" trên mini panel phòng bật / tắt (mọi hình); cắt / dán, MIRROR, COPY nhận đúng cos chép theo; xóa tag bằng
     ERASE → cos mất theo ngay, OOPS lấy lại đúng cos cũ (26/12); EXPLODE tag → cos ở lại làm block thường; bấm cos → mini panel của phòng. Mini panel cos đầy đủ (mẫu, gõ số) cho cos mặt bằng GỐC → C2. Dấu `SourceHash` bỏ handle cos.
     F 1019–1025.
   **Sau ảnh thử R1 (25/11):** "đồng bộ, layer, factor theo quy chuẩn, diện tích đang hơi sát tên phòng … cho size chữ tên phòng ở kí hiệu cao độ bằng với size chữ cote" →
   tag gốc + tag triển khai: block trên layer phòng, CHỮ trên layer chữ chuẩn (⚙ Tiêu chuẩn "text"; chưa có → TPA_TK_* như bộ triển khai), hệ số rộng 0,8, khe tên ↔ diện tích
   0,6 × cỡ chữ (trước 0,4; block tag `v3|`); tên dưới vạch ký hiệu cos = 2,5 mm giấy (bằng số cos). Dấu `|tagv3`. F 1026–1027.
   **R3 đã làm (ẩn / hiện riêng hình):** bấm viền mặt bằng phòng (hoặc khung của nó) → bảng khung có thêm hàng "Tag phòng", "Cos" với nút mắt (`ISheetContent.Toggle`,
   `SheetContentInfo.Toggles`); dữ liệu `RoomDeploy.HiddenParts` ("plan/tag", "plan/level"). Tag / cos đã dời tay cũng ẩn (Visible) và hiện lại đúng chỗ đã dời. Bấm liền
   tay nhiều nút / vừa đổi khổ → một lệnh làm hết. **Tỷ lệ riêng phóng như trích đoạn → R3b (chưa làm):** phải biến đổi cả hình (nét, hatch, ký hiệu, dim + DIMLFAC, ghi chú,
   bản chèn block nhóm XCLIP) + cách khung tự chọn tỷ lệ + các bộ đọc ngược sửa tay — làm riêng một chặng, có test. F 1028–1030.
   **R4 đã làm:** ký hiệu hướng nhìn trên MẶT BẰNG GỐC đã bị dời (ghim) → mặt cắt A–D cắt qua tâm ký hiệu, song song cạnh nhìn, kẹp trong 5–95 % chiều sâu phòng
   (`RoomDeployRules.CutDepth`); dấu nguồn của bộ ghép `CutKey` → dời ký hiệu = bộ vẽ lại mặt cắt. "Vẽ lại cả nét sửa tay" bỏ ghim → về nửa chiều sâu. Bộ cũ đã dời ký hiệu
   trước đây sẽ cắt lại một lần theo chỗ ký hiệu. Chưa: dời ký hiệu hướng nhìn trên mặt bằng TRIỂN KHAI không đổi đường cắt (chỉ ký hiệu trên mặt bằng gốc điều khiển).
   F 1031–1033.
   **R3b đã làm (tỷ lệ hình — phóng như trích đoạn):** bảng khung của mặt bằng phòng có ô "Tỷ lệ hình" (Theo khung / 1:x — `ISheetContent.SetViewScale`). Dữ liệu
   `RoomDeploy.DetailScales`; `BuildAt` dựng mặt bằng ở tỷ lệ hình rồi Core `DeployMagnify.Apply` phóng × (tỷ lệ khung ÷ tỷ lệ hình) mọi thành phần (nét, hatch, polyline +
   bề dày + tỉ lệ nét gõ tay, dim, chữ, ghi chú, leader, ký hiệu, đồ, viền / khung cắt, tên hình — tên vẫn ghi TL 1:x); `RoomViewDrawing.Magnify` → dim `Dimlfac` = 1/k (số
   thật), block nhóm chèn × k (XCLIP theo đường bao đã phóng). Đổi tỷ lệ hình giữ khung hình khác (`KeepOtherSheets`); hình có tỷ lệ hình không dự phần chọn tỷ lệ chung. F 1034–1036.
   **R5 đã làm (cửa + lanh tô):** (a) bấm cấu kiện trên hình triển khai: nét rời có nguồn → chọn sẵn cấu kiện gốc (như trước); gốc nằm trong block tầng đã đóng, hoặc bấm trúng
   bản chèn block nhóm / block mặt cắt (tìm cấu kiện dưới con trỏ BÊN TRONG block — nét gần nhất, ưu tiên cửa / lanh tô) → thông báo "Cửa trên hình triển khai" có nút
   **Sửa** → `TPA_ROOM_DEPLOY_PICK`: mở block tầng (B3, nếu cần) rồi chọn sẵn cấu kiện → mini panel cửa / tường như trên mặt bằng gốc. Không tự mở block khi chỉ bấm (bản
   chèn vẫn MOVE / grip được — mục 29). (b) lanh tô trên mặt cắt mang nguồn riêng `lintel` (mã = mã cửa); bấm → mini panel **Lanh tô**: Vẽ (nút mắt), Cao (mm), Gối (mm) —
   thiết lập CHUNG của bản vẽ (NOD `TPA_LINTELS`, cùng bảng Lanh tô tab Cấu kiện), lệnh `TPA_ROOM_DEPLOY_LINTEL` vẽ lại mọi bộ triển khai + bảng thống kê cấu kiện / tường;
   panel giữ mở sau khi sửa (bật lại được dù đã tắt). Dấu `|lintel2511`. F 1037–1042. Còn: R6 (dầm, sàn, tường — số trên mini panel ngay hình triển khai).
   **Sửa theo ảnh thử 26/11:** (a) chỗ cắt = MỘT điểm thật (`DeployMarkup.Elev` khi ghim) đổi sang toạ độ lưới của bộ (`RoomDeployInput.CutPoint`) — trước đó so toạ độ thật với
   cạnh phòng toạ độ lưới → lưới không ở 0,0 là đường cắt kẹp sát mép; (b) ký hiệu hướng nhìn trên MẶT BẰNG TRIỂN KHAI cũng là tay cầm: dời riêng nó (không phải dời cả hình —
   `DeployViewShifts.OwnMove`) → chỗ thật mới (`DeployMarkupRules.DrawingElevationMoved`, chia hệ số phóng) → ghim chung → mặt cắt cắt lại, ký hiệu ở mặt bằng gốc và triển khai
   cùng về đó (người dùng: "move kí hiệu cắt không cập nhật đồng bộ"); (c) người dùng: "tách riêng minitab của khung bản vẽ và của khung viền trích đoạn" → bấm khung: Khổ /
   Hướng / Tỷ lệ; bấm viền: panel "Viền hình" — Tỷ lệ hình + nút mắt Tag phòng / Cos (chỗ nhớ riêng). F 1043–1048.
   **R6 đã làm (tường / cột / dầm / sàn, 26/11):** cùng đường R5 — nét rời có nguồn → chọn sẵn cấu kiện gốc → mini panel tường (module Tường) / cột / dầm / sàn (module Cấu
   kiện); trong block mặt cắt / block tầng → thông báo nút Sửa → `TPA_ROOM_DEPLOY_PICK`. Sửa thiếu: sàn kết cấu trên mặt cắt mang mã PHÒNG → nay mang mã SÀN gốc của mô hình
   (`SlabSpans` trả nguồn từng đoạn; chưa có sàn trong mô hình → vẫn nguồn phòng = mini panel phòng: dày sàn của phòng); hai sàn chỉ chạm mép giữ hai đoạn riêng. Dấu `|slab2611`.
   F 1049–1053.
   **Ảnh thử 26/11 lượt 2:** (a) "tách minitab viền như đã làm" — bấm viền MẶT CẮT trước đó vẫn ra panel khung → viền mang mã hình (`ISheetContent.BorderView`), panel "Viền hình"
   của đúng hình (cả khi cả bộ chung một khung — `DescribeView`): mặt bằng = Tỷ lệ hình + Tag phòng + Cos; mặt cắt = Cos + Ghi chú (`RoomDeployRules.NotePart`, ẩn riêng hình,
   cả ghi chú / cos đã dời tay). Tỷ lệ hình cho mặt cắt CHƯA làm: block mặt cắt (B5) đọc ngược sửa tay theo toạ độ (`SectionMapping`, `Measure`) — phóng hình sẽ lệch; cần
   chia hệ số phóng ở bộ đọc ngược trước. (b) "kiểm tra nét, dim khi cắt qua lỗ trống" — `CutWall` bỏ hẳn lỗ thủng → phía đó chỉ dim 2900 / 700; nay lỗ thủng vào danh
   sách ô bị cắt (`OpeningCut.Hole`: không khung / cánh, có dim bậu + đỉnh, nét má thấy). Dấu `|hole2611`. (c) bảng cửa: ô "Cao độ đỉnh cửa" = bậu + cao (gõ đỉnh → tính lại
   chiều cao, giữ bậu). F 1054–1059.
   **C2 — phần mặt cắt / mặt đứng công trình + trục cos: XONG 07/12** (cùng block, MỘT mẫu chung cả bản vẽ hai chiều với mục "*" của bộ — spec `ui/free-drawing.md` "Trục cos đồng bộ mọi nơi"). **C2 còn lại (chưa làm):** cùng block + panel cho Ghi cos / khung mặt bằng tầng (mẫu tròn) và mặt cắt / mặt đứng công trình; ký hiệu tự vẽ trong thư viện cos (`TPA_LEVELMARK_NEW`) vào
   ô Mẫu; thiết lập chung chuyển về khung công trình (bộ triển khai tạo SAU hiện bắt đầu bằng mặc định, không kế thừa mục chung của bộ khác).
   Đã thử AutoCAD 2021: đầu nét trục y=16642, hàng dim ngoài cùng y=16817 → cách 175 = ½ × 350; dời nguyên mặt cắt A (0, −4000), xoay nguyên B 30°, dời mặt bằng + neo +5000
   → đồng bộ: mặt bằng + A vẽ lại mới ở chỗ đã dời (0/99, 0/88 nét cũ còn), B giữ nguyên nét xoay, khung đứng yên, ⟳ giữ. Chưa thử: dời bằng lệnh MOVE thật (thử bằng vla-move
   + lệnh đồng bộ), dời nguyên hình rồi sửa mô hình (hình vẽ lại ở chỗ ghim), khung chung khi phải đổi cỡ. Biết trước: dời nguyên một mặt cắt chưa tự kích hoạt ⟳ — hình mới chỉ được
   ghim ở lần vẽ lại sau (trước đó các nét vẫn giữ nguyên chỗ bạn dời); ô xem trước của bảng Triển khai vẽ theo bố cục tự xếp; chưa có nút "Xếp lại bố cục".
   Đã thử AutoCAD 2021 (bản sao Test_B6m): chân gióng hàng 1 tại viền, hàng 2 tại hàng 1; dời khung +3000 / dim / viền / chữ TEN_BAN_VE → giữ qua TPA_SHEET_SYNC,
   TPA_ROOM_DEPLOY_SYNC, ⟳; đổi 1:100 → khung = chỗ tool đặt + 3000, chữ đúng chỗ tương đối; khung cũ dời trước ⟳ đầu → giữ; ô khung tên mở khóa sau đồng bộ.

Chặng con (mỗi chặng một PR, thử được riêng):

| Chặng | Nội dung |
| --- | --- |
| B6c1 | Nền: tỷ lệ tầng (`BuildingLevel.Scale`, 0 = Cài đặt; Core `LevelScales`); khung ↔ hình chính (tìm theo chỗ); `ISheetContent` cho khung mặt bằng tầng → đổi tỷ lệ tầng; module Công trình vẽ theo tỷ lệ tầng: tên bản vẽ, bóng trục của lưới mặt bằng, cos, dim tự động + tag (bộ chú thích theo tầng) |
| B6c2 | Module Tường / Cấu kiện / Nội thất vẽ theo tỷ lệ tầng của đối tượng: hatch tường / cột, nét đứt dầm, chữ sàn, tag phòng, chữ ký hiệu cửa; dim tạm / hình tạm khi vẽ theo tầng đang vẽ |
| B6c3 | Kịch bản tỷ lệ riêng (phóng chú thích trong bản chép), mặt cắt công trình tỷ lệ riêng (chữ / dim / bóng trục theo tỷ lệ mặt cắt), trích đoạn: độ phóng theo tỷ lệ khung + DIMLFAC; bảng nhỏ cho các khung đó — chia B6c3a (kịch bản), B6c3b (mặt cắt công trình), B6c3c (trích đoạn) |

### Ghi chú B6c1 (đã code 17/11)

- Core `Project/LevelScales.cs` (test `LevelScalesTests`): `BuildingLevel.Scale` (0 = Cài đặt), `LevelScales.Own / Of / Plan` (tỷ lệ mặt bằng = tầng → tỷ lệ ghi riêng trên
  khung mặt bằng của bản vẽ cũ → Cài đặt), `With` (bản sao cài đặt có tỷ lệ bản vẽ khác — bộ vẽ cũ dùng nguyên), `KeepStored` (tab / bảng tầng không xóa tỷ lệ tầng),
  `Suggest / FitHint` (dòng nhắc vàng), `SheetViews.Inside / Main / CornerAround` (khung ↔ hình chính, đặt khung quanh tâm hình). `PlacedGrid.Scale` (lưới của mặt bằng
  tầng mang tỷ lệ tầng — bóng trục, dim / tag bám lưới đọc từ đây; Clone / With / Transform giữ).
- Cad `GridRenderer`: vẽ mỗi chỗ đặt lưới theo `grid.Scale`; `BubbleRadius(settings, grid)`. Module Công trình: `ViewRenderer.AtScale` (vẽ trong tỷ lệ của hình), tên bản
  vẽ theo tỷ lệ mặt bằng, ký hiệu cos theo lưới chứa nó, bộ dim / tag theo lưới; `GridSync.FollowLevelScales` đầu mỗi ⟳ (lưới lệch tỷ lệ tầng → vẽ lại; lưới có tên trục sửa
  chưa quét → giữ + báo); `Services/PlanSheetContent` (`ProjectSheetContent` = bộ triển khai → mặt bằng tầng): bảng nhỏ khung mặt bằng hiện tỷ lệ TẦNG, đổi → ghi tầng +
  ⟳ + khung đổi cỡ quanh mặt bằng (khung bao gồm lưới + bóng, tên bản vẽ, bộ dim / tag); khung có sửa đối tác chưa quét → không đổi. Sửa chữ TY_LE trên tên mặt bằng
  (bấm đúp / file đối tác) = đổi tỷ lệ tầng (`GridSync.AdoptPlanScale`).
- Đã thử AutoCAD 2021 (bản sao file thử, không lưu): khung chép bao mặt bằng tầng mới → bảng nhỏ 1:100 → tên "TL 1:100", bóng trục Scale 100, khung A3 1:100 giữa mặt bằng
  (cả tên); ⟳ giữ; UNDO 2 (⟳ + đổi) về như cũ.
- Biết trước: chữ tường / cửa / phòng, hatch vật liệu, nét đứt dầm của tầng vẫn theo Cài đặt tới B6c2 (đã làm — xem dưới); lưới đã đóng vào block tầng vẽ lại trong block (như sửa lưới
  thường); bản chèn block tầng bị dời / xoay → khung bao tính theo toạ độ trong block.

### Ghi chú B6c3a — kịch bản tỷ lệ riêng (đã code 17/11)

- Core `ScenarioRules.ScaleOf` (riêng → tỷ lệ tầng nguồn → 1:100) / `AnnotationRatio` (tỷ lệ kịch bản ÷ tỷ lệ tầng); `ScenarioView.Scale` = 0 nghĩa là theo tầng (trước B6c: Cài
  đặt — bản vẽ cũ chưa có tỷ lệ tầng riêng nên y như cũ). Kịch bản mới: tỷ lệ tầng nguồn (nhiều tầng → tỷ lệ thô nhất, tầng khác → tỷ lệ riêng = tỷ lệ khung).
- `ScenarioRenderer`: vẽ trong `AtScale(tỷ lệ kịch bản)` (tên bản vẽ, vùng chép); tỷ lệ khác tầng → hệ trục (lưới rời / block nhóm TRUC) và bộ dim tự động KHÔNG chép mà vẽ lại
  "chỉ hình" theo tỷ lệ kịch bản (`GridRenderer.DrawPlain`, `AnnotationRenderer.AddPlainDims` — không dữ liệu BIM; đoạn thò trục theo dim ở tỷ lệ kịch bản); block nhóm TUONG chép
  NỘI DUNG vào block con (không sửa định nghĩa dùng chung) rồi phóng / thu; chú thích chép (`ScaleCopiedAnnotations`): hatch (trừ SOLID / chuyển màu; _USER theo khoảng nét),
  dim tay (Dimscale), chữ / MText / MLeader / Leader, tag phòng / tag tường cửa / ký hiệu cos phóng quanh điểm chèn, nét đứt (LinetypeScale). Vẽ lại dọn đệ quy block ẩn danh
  con không ai dùng (`DetailRenderer.EraseAnonymous`).
- Bảng nhỏ (`PlanSheetContent`): khung có hình chính là kịch bản → tên "Mặt bằng kiến trúc tầng 1", Tỷ lệ = tỷ lệ kịch bản; đổi → ghi tỷ lệ riêng (bằng tỷ lệ tầng → bỏ, theo
  tầng về sau) + vẽ lại kịch bản + khung đổi cỡ quanh tâm hình; tầng gốc không đổi.
- Đã thử AutoCAD 2021 (bản sao file thử, không lưu; script + UI Automation trên tiến trình thử): tường rời và tầng đã Đóng block (+ Dim tự động) — 1:50 → 1:100: tên TL 1:100 chữ
  gấp đôi, hatch tường 31 → 62, tag phòng ×2, bóng trục + 28 dim vẽ lại theo 1:100, khung A3 1:100 giữa hình; ⟳ giữ, số block ẩn danh không tăng; UNDO 2 về như cũ.
- Biết trước: hatch cột / nét đứt dầm / chữ sàn trong bản chép giữ tỷ lệ tầng (nằm trong định nghĩa block cột / dầm / sàn dùng chung); lưới khác (không phải lưới mặt bằng
  nguồn) trong vùng chép không vẽ khi kịch bản có tỷ lệ riêng; mặt bằng nguồn không có block lưới (lưới dựng từ khung công trình) → dim chép nguyên.

### Ghi chú B6c3b — mặt cắt / mặt đứng công trình tỷ lệ riêng (đã code 23/11)

- Core `SectionRules.ScaleOf` (riêng → Cài đặt → 1:100) / `OwnScale` (chọn bằng Cài đặt → 0 = theo Cài đặt về sau). `SectionView.Scale` vốn có (0 = Cài đặt) — trước B6c3b
  chỉ đổi chữ TL; nay `FillSection` vẽ trong `AtScale(tỷ lệ mặt cắt)`: cao chữ, ký hiệu cos, tên tầng, dim nét, bóng trục (block bóng Scale = tỷ lệ), đoạn thò đường mặt
  đất theo tỷ lệ mặt cắt; cấu kiện bị cắt / phía sau giữ kích thước thật. Mặt đứng ngoài lưới chọn lưới gần nhất theo bán kính bóng của TỪNG lưới (vẽ và tên tự đặt chọn
  cùng lưới).
- Bảng nhỏ (`PlanSheetContent`): khung có hình chính là mặt cắt / mặt đứng (khung bao bản chèn `TPA_MAT_CAT_`) → tên "Mặt cắt a-a", Tỷ lệ = tỷ lệ mặt cắt; đổi → ghi tỷ lệ
  riêng + `UpdateSection` + khung đổi cỡ quanh tâm hình (một lệnh, một bước UNDO). Khung tên có sửa chưa quét → báo TPA_SHEET_SYNC; mặt cắt có chữ / xoay sửa chưa quét →
  báo TPA_SYMBOL_SYNC; không đổi.
- Sửa TY_LE dưới tên (bấm đúp / file đối tác) ghi đúng số gõ vào tỷ lệ riêng — gõ bằng Cài đặt vẫn GHIM (cố ý: người dùng gõ tay là muốn số đó); chỉ bảng nhỏ bỏ tỷ lệ
  riêng khi chọn bằng Cài đặt.
- Đã thử AutoCAD 2021 (bản sao file thử, không lưu; script + UI Automation): Cài đặt 1:50, mặt cắt A-A qua lưới — bảng nhỏ 1:50 → 1:100: TL 1:100, chữ 125 → 250 (9 chữ),
  bóng trục Scale 50 → 100, khung A3 1:100 quanh mặt cắt; ⟳ giữ; UNDO 2 (⟳ + đổi) về như cũ.
- Biết trước: mặt cắt đã ghi TL riêng từ trước (sửa tay chữ TL) sẽ đổi cỡ chữ theo TL đó ở lần ⟳ tới.

### Ghi chú B6c3c — trích đoạn theo tỷ lệ khung (đã code 23/11)

- `DetailView.PlanScale` nay là TỶ LỆ KHUNG chứa trích đoạn (tên JSON giữ "planScale" — bản vẽ cũ độ phóng không đổi); lúc tạo = tỷ lệ mặt bằng chứa vùng (lưới — tỷ lệ
  tầng), trước B6c3c là ⚙ Cài đặt. Core `DetailRules.FrameScale` / `DimLengthFactor` (1 ÷ độ phóng) / `CopyRatio` (thu chú thích chép = tỷ lệ khung ÷ (tỷ lệ nguồn × độ phóng)).
- `DetailRenderer.FillDetail` vẽ trong `AtScale(tỷ lệ khung)`: tên, bóng trục, trục theo cỡ khung; dim chuỗi trục = `RotatedDimension` thật kiểu dim mẫu của khung
  (M-Dim_1.<tỷ lệ khung>), `Dimlfac` = 1 ÷ độ phóng (người dùng chốt câu 3). Chú thích chép từ mặt bằng (chữ, MText, tag phòng / tag / cos, hatch, dim tay, nét đứt) thu
  `CopyRatio` TRƯỚC khi phóng (`ScaleCopiedAnnotations` của kịch bản) → sau phóng cỡ như khung. Lưới / trục / bóng trục KHÔNG chép nữa (trích đoạn tự vẽ trục — trước
  đây hiện hai lần, bóng chép bị phóng). Vòng tên vùng trích trên mặt bằng theo tỷ lệ mặt bằng chứa nó.
- Bảng nhỏ (`PlanSheetContent`): khung chỉ có trích đoạn → tên "Trích đoạn tđ1", Tỷ lệ = tỷ lệ khung; đổi → độ phóng tính lại, trích đoạn giữ TL riêng (vd. 1:25), khung đổi
  cỡ quanh trích đoạn. Khung có hình chính khác (mặt bằng / kịch bản / mặt cắt) + trích đoạn → đổi tỷ lệ khung thì trích đoạn trong khung cũng tính lại (câu 4). Trích
  đoạn bản COPY chưa đồng bộ / có sửa chưa quét → giữ + báo. Khung bao trích đoạn tính theo viền + trục + dim + tên, KHÔNG theo bản chép lồng (GeometricExtents của block
  đã XCLIP vẫn tính cả phần bị cắt).
- Đã thử AutoCAD 2021 (bản sao file thử, không lưu; script + UI Automation): tầng 1:50, trích đoạn 1:25 → phóng ×2, dim M-Dim_1.50 DIMLFAC 0,5 số 4000, tag phòng ×0,5 trong
  bản chép; khung chỉ có trích đoạn A3 1:25 → 1:100: phóng ×4, dim M-Dim_1.100 DIMLFAC 0,25 số 4000, khung A3 1:100; ⟳ giữ; UNDO 2 về như cũ.
- Biết trước: sửa TY_LE trên tên mặt bằng (bấm đúp / file đối tác) đổi tỷ lệ tầng nhưng KHÔNG tính lại trích đoạn cùng khung (chỉ bảng nhỏ khung làm); trong bản chép, bộ
  dim tự động, hatch / nét trong block cột / dầm / block nhóm giữ cỡ mặt bằng rồi bị phóng (định nghĩa block dùng chung — như kịch bản B6c3a); dim tay người dùng vẽ thêm
  trong khung trích đoạn phải tự đặt DIMLFAC. Chưa thử trên AutoCAD: khung có mặt bằng + trích đoạn (F 919), trích đoạn cũ (F 920).

### Ghi chú B6c2 (đã code 17/11)

- Core `LevelScales.ForLevel` (cài đặt theo tỷ lệ tầng của đối tượng) / `Working` (tầng đang vẽ — hình tạm). Cad `LevelAnnotationScale` (đọc khung công trình TRONG giao
  dịch đang chạy — thấy tỷ lệ tầng vừa ghi; không đọc qua `IProjectService`) + `ILevelScaleFollower` / `LevelScaleFollowers` (module vẽ đối tượng đăng ký; module Công trình gọi
  trong giao dịch đổi tỷ lệ → một bước UNDO).
- Theo tỷ lệ tầng của đối tượng: hatch vùng gộp tường (`WallRenderer.DrawRegion`), hatch cột (khóa block tiết diện có tỷ lệ hatch → mỗi tỷ lệ một block), nét đứt dầm, chữ
  sàn, tag phòng (block `TPA_PHONG_<cỡ chữ>`). Ký hiệu cửa không có chữ hiện theo tỷ lệ (thuộc tính ẩn) — không đổi. Dim tạm / chữ hình tạm: tầng của tường / cửa đang sửa
  (`TempDimDisplay.DefaultTextHeight(levelId)`), lúc vẽ / đặt mới theo tầng đang vẽ.
- Đổi tỷ lệ tầng (bảng nhỏ khung mặt bằng, sửa TY_LE bấm đúp / file đối tác) → `LevelScaleFollowers.Redraw`: tường (dựng lại vùng gộp của tầng — vùng có sửa chưa đồng bộ giữ +
  báo), cột / dầm / sàn (theo dữ liệu đang có; sửa đối tác chưa quét / cột dời chưa đồng bộ → giữ + báo), phòng (tag; sửa chưa quét → giữ + báo). ⟳ vẽ lại tường / cấu kiện /
  phòng cũng theo tỷ lệ tầng.
- Đã thử AutoCAD 2021 (bản sao file thử, không lưu; script đặt mặt bằng + cột + dầm, sửa TY_LE 1:50 → 1:100 + TPA_SYMBOL_SYNC): hatch tường / cột, nét đứt dầm, chữ tag phòng
  gấp đôi; UNDO 1 về như cũ; ⟳ (vẽ lại tường / cấu kiện / phòng) giữ 1:100. Chưa thử: chữ sàn, đổi khi đang mở Layout (bộ đọc cột / dầm / sàn / phòng chỉ quét không gian
  hiện hành — như ⟳).

## COPY cụm hình triển khai (người dùng 02/12)

"Khi tôi quét chọn hết nguyên mặt bằng trích đoạn … sau đó dùng lệnh copy … tool không được cấm tôi … và nó vẫn có thể tương tác y hệt"; "các tắt mở với viền hình này sẽ độc lập".

- Cụm chép có VIỀN của hình (COPY, COPY nhiều bản, dán, kéo chuột phải, LISP) → một bộ triển khai RIÊNG cùng phòng: cập nhật theo mô hình, dời tự do, mini panel dim / tag / cos / cửa / viền như hình gốc.
  Chỉ vẽ các hình đã chép (`RoomDeploy.Views`); không khung tên, không thêm ký hiệu ở mặt bằng gốc; tỷ lệ giữ đúng lúc chép.
- Không chép tên mặt bằng → không tự thêm tên (neo ẩn). Không chép dim / tag / cos / ghi chú → phần đó tắt ở bản chép. Xóa hết nét bản chép → hết, không vẽ lại.
- Nét đã sửa tay ở hình gốc thì bản chép cũng giữ. Một lần Ctrl+Z lùi cả COPY lẫn bước nhận.
- Panel Viền mở cả khi viền nằm ngoài mọi khung tên. Tắt / mở, tỷ lệ hình chỉ áp cho cụm có viền được bấm.
- Cắt + dán: nối lại vào bộ cũ (như dời). Chép lẻ vài nét, chép xoay / lật / phóng, chép đè đúng chỗ cũ → nét tự do, để nguyên; viền đó không điều khiển hình gốc.
- "Trần" ở panel viền mặt cắt là của PHÒNG → vẫn đổi mọi bộ của phòng (như trước). Sửa nét len / phào / trần trên bản chép cũng là sửa phòng.
- Gốc lỗi cũ: neo chép mang cùng mã bộ + danh sách nét → lần vẽ lại của neo chép xóa / lấy nét của hình gốc.

## Chép bộ triển khai sang bản vẽ khác (người dùng 08/12 — sửa lỗi, không hỏi)

"Khi tôi copy các bản vẽ triển khai nhanh, mặt bằng là xref qua một file CAD khác thì bị bung XCLIP và các bản vẽ nhảy lung tung, tôi muốn các file làm từ tool ra có thể copy
qua các bản vẽ khác một cách tùy ý" (ảnh file KIMTON: bên nguồn đúng, bên đích mặt bằng xref hiện cả tầng, một cụm hình văng về gần gốc toạ độ + nét cam dài).

- **Gốc 1 — mất khung cắt**: ngăn `ACAD_FILTER` tool tạo liên kết LỎNG (DXF 280 = 0) → Ctrl+C (WBLOCK) bỏ bộ lọc. Nay mọi khung cắt tool gắn là liên kết CHẶT như lệnh XCLIP của
  AutoCAD (`TPArch.Cad.AutoCAD.ClipFilters.Attach`); bản vẽ cũ được nâng chặt khi ⟳ hoặc lần đồng bộ bộ triển khai đầu tiên trong phiên (`HardenOnce`).
- **Gốc 2 — hình nhảy**: neo dán sang mang dữ liệu của bản vẽ cũ (toạ độ neo, danh sách nét, handle khung tên) → lần đồng bộ sau dán vẽ lại bộ theo toạ độ cũ và dời khung theo
  handle cũ (có thể trúng khung KHÁC của bản vẽ đích). Nay neo + nét cùng dán = bộ "vừa dán" → nhận ĐÚNG CHỖ DÁN, KHÔNG vẽ lại (`AdoptPasted`, Core `DeployCopies.Rebase`):
  dữ liệu dời theo độ dời của neo (gốc hình, chỗ ghim, ký hiệu mặt bằng gốc), danh sách nét = nét vừa dán (vân tay đóng lại ở chỗ mới), khung tên = khung dán cùng (khung
  không dán theo → bỏ khỏi bộ, không bao giờ dời khung của bản vẽ đích), chỉ dán vài hình → bộ chỉ vẽ các hình đó, dấu nguồn = mô hình bản vẽ đích; băm block mặt cắt đóng
  lại (vân tay leader mang handle mũi tên — khác ở bản vẽ đích).
- Chép từ file cũ CHƯA nâng khung cắt (xref dán sang có ngăn lọc rỗng) → bộ đó vẽ lại một lần ngay tại chỗ dán để có lại khung cắt (`ClipFilters.IsLost`).
- Dán lần hai cùng bộ vào cùng bản vẽ, hoặc Ctrl+C / Ctrl+V trong cùng bản vẽ → như COPY cụm (bộ riêng) — đường cũ.
- Đã thử AutoCAD 2021 (AutoCAD thử riêng, bản sao file KIMTON, WBLOCK + chèn tách rời như Ctrl+V): bản cũ — 1/5 xref mất khung cắt, nét văng tới x −10 369 / y 219 916; bản sửa —
  5/5 giữ khung, 5 bộ nhận đúng chỗ, khung tên gắn lại, 1184/1184 nét giữ nguyên; file chưa nâng → 5/5 có lại khung sau lần vẽ lại.
- Phòng dán cùng (09/12): dữ liệu phòng trong tag vẫn mang toạ độ bản vẽ cũ cho tới khi module Nội thất ghi lại → bộ triển khai đọc phòng THEO CHỖ TAG như module Nội thất
  (`RoomPose.Apply` dùng chung): điểm tag + biên dời theo tag; tag là bản chép / dán (vân tay mang handle khác) → nét len / phào / rèm, vùng trần, khe rèm, đèn LED cũng đi theo
  (Core `RoomRules.MapPose`). Chỉ dời tag trong phòng thì các nét đó giữ chỗ. Thử AutoCAD 2021: dán lệch 100 000 → tag phòng + cos phòng dời đúng, bộ vẫn giữ 1184/1184 nét.
- **Ctrl+V thật (09/12 — người dùng: "xử lí vấn đề coppy bản vẽ cùng xref từ file a qua b … yêu cầu coppy tự do, không lỗi")**: ảnh — chép mặt bằng + một hàng khung sang file có
  sẵn xref cùng tên → 5 hình của bộ hiện thêm ở toạ độ file cũ (dưới mặt bằng của file đích), nét chú thích kéo dài. Gốc (nhật ký `eWasErased` ở bộ theo dõi): PASTECLIP dán qua
  block tạm rồi xóa → danh sách "vừa thêm" có nét trong block đã xóa → bước nhận bộ vừa dán ném lỗi, bị bỏ → lần đồng bộ sau vẽ lại bộ theo dữ liệu cũ, không xóa nét dán.
  Sửa: chỉ xét đối tượng nằm thẳng trong Model / Layout còn sống (`DeployOwners.InLayout`), lỗi một đối tượng không làm hỏng cả lần nhận. Lớp chặn thứ hai
  (`AdoptMissedPaste`, gọi đầu `UpdateRoomDeploy`): neo lệch dữ liệu mà không handle nào trong danh sách nét trỏ tới nét của bộ → bộ dán chưa được nhận (dán lúc tool chưa nạp,
  đối tác dán bằng AutoCAD thường…) → mọi nét mang thẻ bộ + khung tên trong Model / Layout = lần dán → nhận đúng chỗ dán như trên, không vẽ theo toạ độ cũ.
  Thử AutoCAD 2021 (bản lưu tự động file người dùng, chọn mặt bằng + hàng khung, giả Ctrl+V bằng chèn block → tách → xóa block): bản cũ — lỗi, 486 nét (chồng), nét tới
  x −10 369, khung tên còn handle cũ; bản sửa — không lỗi, 262/262 nét giữ, 2/2 khung cắt, khung tên handle mới. Dán bằng AutoCAD không tool rồi mở bằng tool + đồng bộ →
  nhận đúng chỗ, 262/262 nét giữ.

## Ghi chú ảnh thử 28/11 (sửa lỗi — không hỏi)

- Nét cửa trên mặt cắt = polyline liền mạch: ô cửa kín (đo được từng cạnh — `DeployPolyline.Measures`, đọc ngược `SectionMeasures.PolylineReadings`), khuôn / khung kín, cánh mở gãy một
  lần; nét kính khi tường cắt qua cửa sổ vẫn là một nét. Không vẽ bậu cửa sổ. Polyline mang `Role` (layer cửa) như nét rời.
- Nét thấy của tường không bị cắt: chỉ vẽ mép THẤY được (`RoomDeployRules.SeenEdge` — mặt nhìn thấy đầu tiên hai bên mép khác chiều sâu > 30 mm — `SeenStepSlack`, 13/12: nét mặt bằng vẽ chưa khít không thành nét thấy); mép nằm sau mặt tường khác bỏ.
  Cột lệch mặt lõi tường ≤ 30 mm coi như bằng mặt tường (`SnapToFaces`, chỉ hình cắt); mép đứng cột / dầm thấy chỉ khi có bậc thật với mặt bên cạnh (`FlushEdge`, 13/12 ảnh MẶT CẮT C).
- Quy luật hình chiếu (người dùng 04/12: "mb cột nằm sau tường nhưng mc lại thấy nét cột, nét thấy của tường cột trên mc chỉ kéo tới trần thạch cao, kiểu như trần thạch cao che lại"):
  cột / dầm phía sau bị tường cùng tầng che (`SectionCutter.Build(occluders:)` — vật che không vẽ nét; tường che theo độ sâu của ĐOẠN tường ngay sau khối, không theo điểm gần nhất của cả tường — 04/12: cột nhô khỏi tường xiên vẫn thấy); nét thấy tường / cột / dầm dừng ở ĐÁY TRẦN (không trần → đáy sàn trên), không
  đâm qua khoảng trần tới sàn.
- **Hàng dim chi tiết trong cùng — dim nét tường, thấy, cửa theo HƯỚNG GẦN HƠN** (người dùng 04/12, ảnh MẶT BẰNG PHÒNG P1 chữ L + MẶT CẮT A / D: "bổ sung thêm dim lớp trong
  cùng tự động trên mặt bằng và mặt cắt, dim nét tường, thấy, cửa … ưu tiên dim hướng gần hơn"; hỏi 1 câu → "Hàng ngoài viền"):
  - mặt bằng: MỌI cửa và MỌI mép tường gấp khúc của phòng (cạnh biên thẳng góc phương dim, tới mặt hoàn thiện — `RoomDeployRules.PlanJogs`) chiếu ra hàng chi tiết NGOÀI
    viền ở phía gần nó hơn (trên / dưới theo giữa cạnh, trái / phải tương tự) — không dim trong lòng phòng; trước chỉ dim cửa trên cạnh ngoài cùng;
  - mặt cắt: hàng chi tiết dim thêm mép đứng THẤY trong lòng phòng (mép tường / cột / dầm phía sau, dài ≥ 100, không trùng tường cắt — `SeenEdgeStations`); cửa đi / ô thấp /
    nét chạm sàn → hàng DƯỚI, ô / nét nằm gần trần hơn → hàng TRÊN (hàng trên không còn chép hàng dưới); cao cửa thấy (bậu, đầu cửa) → cột dim TRÁI hay PHẢI theo phía
    cửa gần hơn (trước luôn bên trái).
- Khử nét khuất theo khối cắt (người dùng 04/12, ảnh KIMTON "MẶT CẮT B" + yêu cầu HLR): mọi thứ không nằm trên mặt cắt ở PHÍA SAU nó → khối cắt (tường, vữa, cột, dầm, sàn, lanh tô)
  che nét thấy, cửa thấy, đồ, len / phào; lớp sàn / trần / ty treo dừng ở mặt tường cắt (`RoomDeployRules.HideBehindCuts`). Mặc định bỏ hẳn phần bị che; panel viền hình có nút
  "Nét khuất" (`HiddenLinePart`, mặc định tắt) → phần bị che + cột / dầm sau tường = nét đứt. Nét thẳng hàng chồng / nối tiếp của cùng cấu kiện gộp một nét (`MergeCollinear`).
  Tường + cột cùng vật liệu KHÔNG gộp (mỗi cấu kiện một polyline kín để bấm ra mini panel — mục 30 AGENTS).
- Dấu nguồn `|pline2811` → bộ cũ vẽ lại một lần.
- Lượt 2 (28/11): MỌI khối cắt (tường, vữa, sàn, dầm, cột, lanh tô, lớp sàn / trần) là polyline kín (`AddRect` → `AddShape`), cắt theo khung viền như hatch
  (`ClipToBorder`; bị cắt thì bỏ khóa đo), thứ tự vữa → gạch → bê tông cho cả polyline; bỏ nét trùng (`RemoveDuplicateLines` — nét rời trùng / nằm trên cạnh bằng hoặc đậm
  hơn; mặt sàn nét cắt trên cạnh lớp gạch mảnh vẫn giữ). `RoomViewDrawing.Strokes()` = nét rời + cạnh polyline (đo / kiểm như nét rời). Cos mặt bằng căn CHỮ giữa dưới
  tag. Dấu nguồn `|shape2811`.
- Lượt 3 (28/11): bề ngang mặt cắt = đoạn đường cắt TRONG phòng chứa điểm cắt (`SectionSpan` — phòng chữ L không còn chạy xuyên tường sang phòng bên). Cột nền đối tác = khối cột.

## Ghi chú ảnh thử 27/11 (sửa lỗi — không hỏi)

Người dùng: "trích đoạn vệ sinh nét border không cách đều tường chuẩn; mặt cắt chưa chuẩn ở lần bấm triển khai phòng đầu tiên — trục cắt cắt qua cửa nhưng mặt cắt không
thấy, phải dời trục cắt mới thấy cập nhật; mặt cắt không có nét thấy của tường".

1. **Nét đứt bao phòng cách đều mặt ngoài TỪNG tường**: gốc — mọi cạnh nới bằng tường DÀY NHẤT quanh phòng (`WallMargin`), cạnh giáp tường mỏng bị đẩy xa, tường dày
   hơn thì nét đứt cắt vào tường. Nay mỗi cạnh nới tới mặt ngoài HOÀN THIỆN (kể cả vữa) của đúng tường giáp cạnh đó + "Cách tường" (Core `DeployWallFaces`,
   `DeployMarkupRules.BoundaryOutline(…, faces)` / `OffsetEdges`); cạnh không giáp tường → chỉ "Cách tường". Áp cho nét đứt mặt bằng gốc và đường bao / viền mặt bằng
   phòng triển khai (cùng một đường).
2. **Mặt cắt luôn cắt qua tâm ký hiệu hướng nhìn**: gốc — chưa dời ký hiệu thì cắt ở giữa chiều sâu phòng, còn ký hiệu tool tự đặt cạnh tag; lần tạo đầu bộ dựng mặt cắt
   TRƯỚC khi vẽ ký hiệu. Nay tính trước chỗ ký hiệu sẽ đặt (`ViewRenderer.PlannedElev`) và cắt qua đó (cả ô xem trước của bảng); `CutKey` theo chỗ ký hiệu đã vẽ.
3. **Nét thấy của tường không bị cắt** đứng giữa đường cắt và mặt tường đối diện (tường ngắn cạnh cửa, tường ngăn, mép tường nhô): hai mép đứng, nét thấy, từ sàn tới
   trần. Tường đối diện chạy hết bề rộng phòng → mép nằm sau tường cắt, không vẽ.
4. (Ảnh thử lại 27/11 — "vẫn lỗi đường bao dính tường", phòng P3 cạnh tường bao nhà) **Gom tường của bộ xét cả ĐOẠN tường** (`Polyline2.TouchesBox`), không chỉ đỉnh:
   tường bao dài 12 m có bốn đỉnh ở bốn góc nhà bị bỏ khỏi bộ → cạnh giáp tường bao nới 0 (nét đứt cắt vào tường), dim / mặt cắt thiếu tường đó. Dấu "có cần vẽ lại"
   cho dầm / sàn dài chạy ngang phòng cũng xét theo đoạn. Dấu `SourceHash` `|seen2711|cut2711|edge2711` (bộ cũ vẽ lại ở ⟳). Thử F 1081–1083.

## Ghi chú ảnh thử 06/12 — viền bao trọn cột (sửa lỗi — không hỏi)

Người dùng (ảnh MẶT BẰNG PHÒNG P4, file KIMTON_T3): "sửa lỗi viền bao khi bấm triển khai phòng" — nét đứt ở góc dưới trái bẻ vào 200 mm rồi chạy xuống, cắt ngang cột.

Gốc: phòng P4 có tường trái xiên 3,9° dừng ở cột góc 200 × 600; cạnh phòng dài 250 chạy dọc MẶT CỘT, không có tường → `DeployWallFaces` chỉ biết tường nên cạnh đó nới 0
(chỉ còn "Cách tường") → viền bẻ vào. Đây là lần sửa thứ HAI về viền gặp cột (lần đầu 04/12 "ngón viền đâm vào cột" — lấp khe hẹp, chỉ là triệu chứng) → sửa mọi ca một lần:

| Ca cột | Trước 06/12 | Nay |
|---|---|---|
| Cạnh phòng chạy dọc mặt cột, không có tường (P4) | Nới 0 → viền cắt ngang cột | Nới tới mặt xa của cột; tường xiên + cột → MỘT nét thẳng song song tường |
| Cột ở góc nhô VÀO phòng (hai cạnh phòng ôm cột) | Viền khoét một ô vào góc nhà (chỉ nắn được khi ô < 500) | Góc vuông sạch |
| Cột nhô vào phòng giữa tường | Khe hẹp ≤ 600 được lấp (04/12) | Như cũ + cạnh đáy khe nới tới mặt xa của cột |
| Cột lấn vào thân tường, nhô ra NGOÀI mặt tường | Viền cắt phần nhô | Cả cạnh dời ra bao trọn cột |
| Cột góc ngoài to hơn tường, chỉ chạm ĐỈNH phòng / nằm ngoài bề dài mọi cạnh (P2: cột nhô 149 khỏi mặt tường trên → viền cắt mất 49) | Viền cắt cột | Cạnh gần cột dời SONG SONG ra vừa đủ (cả cạnh — không bướu) |
| Cột chỉ áp sát mặt NGOÀI tường (của phòng bên kia), cột đứng tự do trong phòng | Không tính | Không tính (không đổi) |
| Cột nhô khỏi mặt đã tính dưới 10 mm | — | Bỏ qua (vẫn nằm gọn trong "Cách tường") |
| Khối sâu quá 1500 mm tính từ mặt đã có (trụ dài, khối lạ) | — | Không phải cột giáp phòng → không kéo viền theo |
| Cột nhô vào phòng giữa tường, mặt ngoài phẳng mặt ngoài tường | Lấp khe (04/12) | Sạch — nếp gập ngược (viền đi tới rồi quay lại trên cùng một đường) bị bỏ ở `Tidy` |

Quy tắc: **viền / nét đứt bao phòng bao trọn mọi cột GIÁP phòng, cách cột ít nhất "Cách tường"; chỉ nới ra, không bao giờ thu vào; luôn dời cả cạnh để nét thẳng sạch điểm**.
Tường vùng tự do (`Wall.Outline`) ĐÃ giáp cạnh (song song, sát cạnh) lấy mặt ngoài theo HÌNH THẬT trong bề dài cạnh (trước: bề dày trung bình → viền lệch 12–18 mm ở P1 / P3
của file thử); nó KHÔNG là khối phải bao trọn — tường mặt tiền vát chạy qua nhiều phòng không kéo viền theo hết chiều dài tường.

Kỹ thuật: Core `DeployWallFaces(walls, toWalls, blocks)` (khối = đa giác cột; `MarginOf` nới theo khối chạm cạnh / lấn thân tường, `AdjacentBlocks` = khối giáp phòng),
`DeployMarkupRules.Cover` (bảo đảm cuối trong `BoundaryOutline`: đỉnh khối thiếu khoảng → cạnh gần nhất dời song song, rồi nắn lại; kết quả hỏng → giữ đường bao cũ),
`RoomDeployRules.WallFaces(input, toWalls)` = MỘT chỗ gom tường + cột hiện trên mặt bằng phòng (cắt ở +1000, quanh phòng 3 m) cho CẢ hình triển khai lẫn nét đứt mặt bằng gốc.
Khối chỉ tính khi lấn vào THÂN tường (so với mặt lõi, không phải mặt hoàn thiện — cột phòng bên kia áp sau lớp vữa dày không tính). Nền đối tác không đổi (cột đã vào
`OutlineWalls` từ 27/11). Dấu `SourceHash` `|vien0612` chỉ thêm cho bộ có cột / tường vùng tự do quanh phòng (bộ đó vẽ lại một lần ở ⟳; viền đã sửa tay vẫn giữ).
Test `DeployWallFacesTests` (14 test mới, một test dùng số đo thật của P4). Thử F 1438–1441.

## Sắp xếp khung tên thẳng hàng (người dùng chốt 27/11, hỏi từng câu — nới AGENTS.md mục 29 cho việc này)

Người dùng: "khi đổi kích thước khung tên thì tool tự động sắp xếp lại các bản vẽ bên cạnh thẳng hàng, cách đều nhau theo như thiết lập".

1. Đổi khổ / tỷ lệ MỘT khung của bộ triển khai → xếp lại **cả hàng khung của bộ, kể cả khung người dùng đã tự dời** (thứ tự theo chỗ hiện tại trái → phải, khung trái
   nhất đứng yên làm mốc).
2. **Thẳng đáy** (đáy mọi khung cùng một đường — đáy khung mốc).
3. **Ô "Khoảng cách khung"** — số mm THẬT, mọi khe giữa hai khung bằng đúng số đó dù khung khác tỷ lệ; nhớ trên máy (`ToolState`); có ở mini panel khung tên.
4. Xếp tay: **quét chọn nhiều khung → mini panel có nút Sắp xếp** (+ ô Khoảng cách khung). Thêm / bớt hình không tự xếp.
5. **Hình bên trong khung đi theo khung** (mọi thứ có tâm khung bao nằm trong khung dời cùng một vectơ, giữ vị trí trong khung). Dời tay một khung bằng MOVE vẫn như cũ
   (hình đứng yên, mục 29).

Kỹ thuật (đã code 27/11): Core `SheetRules.ArrangeRow` (test `SheetArrangeTests`), `ISheetContent.Row` (bộ triển khai = `deploy.SheetHandles`), lệnh `TPA_SHEET_ARRANGE`
(`SheetsCommands.Arrange` — khung + nét thường dời cùng vectơ; hình bộ triển khai do module dời theo thẻ hình rồi vẽ lại bộ để ghim (`ISheetContent.MoveContent`);
khung có mặt bằng tầng / mặt cắt / trích đoạn giữ nguyên chỗ + báo — dời chúng mà dữ liệu không theo sẽ cắt sai; `PlacedX/Y` + vân tay khung theo), `TPA_SHEET_SETUP` tự xếp hàng sau khi đổi cỡ. Thử F 1084–1087.
