# Bảng thống kê cửa dạng hình (bảng cửa) — spec (grill-me 09/12)

Người dùng (09/12, ảnh bảng D43 / D44 / W41): "Tạo chức năng bảng thống kê cửa như trên ảnh, khi quét/chọn cửa trên mặt bằng, ví dụ chọn hoặc quét cùng lúc 3 cửa, thì tạo bảng 3
loại cửa như trên, có dim kích thước sơ bộ như ảnh, cửa nào chưa có mẫu cho các diện thì dùng nét polyline rồi dim là được, khi nào người dùng bấm vào cửa để gán mẫu cửa vào bằng
minitab thì sẽ hiện lên trên bảng, tận dụng kí hiệu cote để làm kí hiệu sàn hoàn thiện."

Khác bảng thống kê cửa dạng danh sách (`docs/specs/walls/door-schedule.md`, `TPA_DOOR_SCHEDULE`) — bảng này là bảng HÌNH (mặt đứng + mặt bằng + dim) cho hồ sơ cửa.

## Các lựa chọn đã chốt (từng câu, người dùng chọn)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| B1 | Quét 3 cửa thì chia cột thế nào, SỐ LƯỢNG đếm ở đâu? | **Mỗi mã một cột, chỉ đếm cửa đã quét** (D1, D1, S2 → 2 cột; D1 = 02 BỘ, S2 = 01 BỘ) |
| B2 | Hình mặt đứng / mặt bằng dùng gì? | **Dùng chung block mẫu 3 mặt** `<Mã>_CUA_<mã>_MD` / `_MB` (spec `walls/door-views.md`) — cùng block với mặt cắt / mặt bằng triển khai; chưa có mẫu → polyline kín mặc định |
| B3 | Cửa đổi (rộng / cao / bậu / mã, gán mẫu) thì bảng? | **Tự theo, giữ sửa tay**: bảng nhớ các cửa đã quét; hình, dim, chữ tự đổi; nét / chữ người dùng sửa tay và chỗ đã dời giữ nguyên |
| B4 | Tên loại + CẤU TẠO lấy ở đâu? | **Thuộc kiểu cửa**, sửa ở mini panel (D1 ở mọi bảng giống nhau); mặc định tên = mô tả kiểu (trống → "CỬA ĐI" / "CỬA SỔ"), cấu tạo trống |
| B5 | Tỷ lệ, khổ, xếp? | (16/12: mặc định đổi thành 1/50 A4 — câu B9) **Tỷ lệ 1/100, khung khổ A3 = MỘT polyline kín** 420 × 297 mm giấy × tỷ lệ, layer khung theo ⚙ Tiêu chuẩn; bảng căn giữa khung; một khung tối đa 3 cột, nhiều mã hơn → khung kế bên phải |
| B7 | (10/12) Cấu tạo gắn với gì? | **Theo mã cửa**: mọi cửa cùng mã (tool vẽ, xref, nền đối tác) một cấu tạo — bản ghi NOD `TPA_DOOR_BUILDS` (`tpa.doorbuilds`, Core `DoorBuildSet`); mã chưa có → `DoorType.Construction` (B4) |
| B8 | (10/12) Mẫu cấu tạo đề xuất lấy ở đâu? | **Có sẵn + mẫu của tôi**: danh sách mẫu thông dụng VN (`standards/door-builds.json`) + mẫu người dùng lưu (nút ☆, nhớ trên máy `ToolState` `doors.build.mine`, tối đa 30, mẫu của tôi đứng đầu) |
| B9 | (16/12) Thêm tỷ lệ 1/50? | **1/50 khung A4 NGANG (297 × 210 mm giấy), lề bảng 15 mm giấy; mỗi lần chạy lệnh mặc định 1/50 A4, gõ `T` ở dòng lệnh → 1/100 A3 (lề 30) cho lần đó** — người dùng chọn "Luôn 1/50, gõ T đổi": CỐ Ý không nhớ lần trước (ngoại lệ AGENTS mục 22). Đổi tỷ lệ chỉ đổi khung / lề / chữ / ký hiệu / tỷ lệ nét / dim (mm giấy × tỷ lệ); hình cửa luôn kích thước thật |
| B10 | (17/12, xem demo 2 lượt) Cửa rộng tràn cột, chỗ mặt đứng chật? | **Tool tự tính**: mỗi cột cần rộng = hình cửa + hàng dim cao (cửa sổ 2 hàng) + chỗ số + lề; xếp theo mã, khung hết bề ngang → khung mới (tối đa 3 cột / khung) — cửa rộng ~4 m thì một tờ A4 1/50 chỉ 1–2 cửa; khung có cửa rộng → giãn đều các cột cho kín bề ngang bảng; khung toàn cửa thường → 3 cột bằng nhau như cũ. **Nét sàn tự cân** (lượt 2: "dời mặt đứng lên chút vì bên trên dư nhiều mà cửa mb lại hơi hẹp"): vùng mặt bằng vừa đủ (cánh mở lớn nhất + tường + 2 dim), vùng mặt đứng theo cửa cao nhất, phần dư CHIA ĐÔI; mặt bằng nằm giữa vùng của nó; chung một mức cho mọi khung của bảng |
| B11 | (17/12) Dời tay từng mục rồi đổi cấu tạo không lên bảng? | **Dời = vẫn tự theo**: người dùng chỉ MOVE một mục (chữ cấu tạo, hình, dim…) → tool nhớ độ dời riêng của mục; nội dung đổi → vẽ nội dung mới ở chỗ đã dời. Sửa khác (gõ đè chữ, kéo đỉnh) vẫn là sửa tay — giữ |
| B6 | Dim + ký hiệu sàn? | **Dim sơ bộ + một nét sàn chung**: mặt đứng dim rộng (dưới) + dim cao (trái; cửa sổ: bậu + cao, thêm hàng tổng); mặt bằng dim rộng (dưới); mỗi khung một nét sàn ngang xuyên các cột + **ký hiệu cos dùng chung** (mẫu cos của bản vẽ) ở cột nhãn, TEN "SÀN HOÀN THIỆN", COS "±0.000" |

## Thiết kế (AI chốt theo các câu trên + "tận dụng cái đã làm")

- Lệnh `TPA_DOOR_BOARD` (tab Thống kê, cạnh bảng thống kê cửa): quét chọn / chọn trước cửa tool vẽ + cửa xref đã chuẩn hóa (cùng cách lấy cửa của Tag cửa — `DoorsIn`) → bấm
  góc trái dưới khung → vẽ. Bản vẽ trống vẫn chạy (mục 34).
- Cách quét (10/12, người dùng: "nút bảng thống kê cửa hiện tại không thể quét qua các đối tượng cửa thuộc mb xref"): quét trái → phải (Window / WPolygon) — AutoCAD không chọn
  bản chèn xref vì nó không nằm trọn trong khung → `AskDoorSelection` giữ khung làm VÙNG, `DoorsIn` lấy cửa xref (mọi bản chèn) có tâm trong khung; quét qua ký hiệu cửa → cửa của
  ký hiệu. Dùng chung cho Tag cửa. Khung quét không chọn được đối tượng nào của file tổng thì AutoCAD trả rỗng — vẫn chưa nhận (quét kiểu crossing).
- Bố cục (Core `DoorBoardRules`, mm giấy × tỷ lệ): khung A3; bảng cách mép khung 10; cột nhãn 22; hàng KÍ HIỆU 14 · HÌNH (còn lại) · SỐ LƯỢNG 7 · CẤU TẠO 24; chữ nhãn 2,5,
  chữ nội dung 2. Ô KÍ HIỆU: ký hiệu cửa (CÙNG block `…_TAG_CUA_…` của Tag cửa, chữ mã / kích thước / cos) + tên loại. Ô HÌNH: nét sàn + mặt bằng theo B10 (17/12 — trước:
  55 % / 22 % chiều cao ô); mặt đứng đứng trên sàn (cửa sổ từ bậu); cụm hình + dim cao bên trái căn giữa cột; cột rộng theo cửa (B10).
- Hình = kích thước thật (mm) — bảng ở tỷ lệ 1/100 thì khung / chữ / ký hiệu × 100, hình cửa 1:1 như mọi hình triển khai.
- Dim = dim AutoCAD thật, kiểu `M-Dim_1.<tỷ lệ>` (quy chuẩn dim mục 30), layer dim.
- Dữ liệu: khung (polyline) mang JSON `tpa.doorboard` (tỷ lệ, cửa đã quét, danh sách mục đã vẽ: khóa → handle + dấu hình lúc vẽ + dấu nội dung). Vẽ lại (⟳, sau sửa cửa,
  sau gán mẫu): mục có nội dung không đổi → giữ nguyên (mục 33); nội dung đổi + người dùng chưa sửa tay → vẽ lại; người dùng sửa tay → giữ; người dùng xóa → không vẽ lại.

## Bố cục + Cấu tạo (10/12, ảnh mẫu bảng 3 ô cửa của người dùng, nhánh `claude/bang-cua-cau-tao`)

- Bảng cách ĐỀU 4 cạnh khung A3 **30 mm giấy** (= 3000 ở 1/100; trước 10); cột nhãn rộng 28 (trước 22) để ký hiệu cos nằm TRONG cột nhãn như ảnh (chân cos trên nét sàn,
  cách đường kẻ trái 3,5). Core `DoorBoardRules.Margin / LabelWidth / LevelInset`.
- Nét sàn = nét trục (layer `A_Grid` theo ⚙ — cùng layer nét trục của hình triển khai), tỷ lệ nét = tỷ lệ × 0,5 (`AxisLinetypeFactor`, như nét trục mặt cắt).
- Nét đứt hướng mở trong block mẫu mặt đứng (`…_CUA_<mã>_MD`): tỷ lệ nét = tỷ lệ × 0,125 (1/100 → 12,5; trước 50 — gạch quá thưa), `Plinegen` để nét liền mạch qua
  đỉnh. Block mẫu đã có tự dựng lại (dấu block thêm `l2`). Core `DoorSamples.SwingLinetypeScale`.
- **Cấu tạo**: mini panel Cửa (cửa tool vẽ + cửa xref / nền đối tác) có khối ▸ **Cấu tạo** (`PanelMore`, nhớ đóng / mở): ô chọn mẫu đề xuất + ô chữ tự do (một đoạn, tự xuống dòng; Enter /
  rời ô = ghi) + nút ☆ lưu / bỏ "mẫu của tôi". Chọn mẫu = chép chữ mẫu vào ô (sửa tiếp tự do). Ghi = MỘT bước UNDO, bảng cửa tự theo (bộ theo dõi NOD `TPA_DOOR_BUILDS`).
  Cửa chưa có mã → báo "cửa chưa có mã", không ghi. Control dùng chung `TPArch.UI.QuickPanel.DoorBuildBox` / `DoorBuildEditor`.
- Đổi mã cửa xref / nền đối tác (bấm mã trên đầu panel) → cấu tạo chép sang mã mới nếu mã mới chưa có (`DoorBuildStore.Rename`, cùng bước UNDO). Bảng chỉ có cửa xref cũng
  tự cập nhật khi cấu tạo đổi (bộ theo dõi xét cả bảng cửa xref khi dữ liệu bản vẽ vừa ghi). Gõ cấu tạo rồi bấm ngay ô khác → hai thay đổi gộp một lệnh, không mất chữ.
- (10/12, ảnh Enhanced Attribute Editor) Chữ "SÀN HOÀN THIỆN" trong bảng cao 2 mm giấy (200 ở 1/100), hệ số rộng 0,7 — chỉ thuộc tính của bản chèn trong bảng, block cos
  dùng chung giữ nguyên (mục 31). Lượt 3 (10/12, ảnh mẫu block COS / TEN: "chỉnh model ký hiệu tương tự hình 1 chứ không phải move hở lên"): BỎ nâng ký hiệu — mũi cos
  đúng nét sàn; sửa MẪU cos tam giác dùng chung (vạch cos 4,0, tên giữa vạch và mũi — spec room-deploy câu 22) nên chữ nằm trên nét sàn.
- (10/12) Thư viện mẫu cấu tạo mở rộng 65 mẫu, tên dạng "Nhóm · tên" (Gỗ tự nhiên, Gỗ công nghiệp, Chống cháy, Thép, Nhựa, Nhôm hệ 55 / 93 / 4400 / slim / cầu cách
  nhiệt / xếp trượt / lùa nâng, Kính, Đặc biệt, Cuốn / Gara / Kéo, Cửa sổ).
- Chưa làm: đổi mã kiểu cửa tool vẽ (bảng kiểu cửa) chưa mang cấu tạo theo; BC2 (mini panel bảng).

## Tỷ lệ 1/50 A4 (16/12, câu B9, nhánh `claude/bang-cua-ty-le`)

- Lệnh `TPA_DOOR_BOARD` sau khi quét: hình tạm khung 1/50 A4 đi theo con trỏ, dòng lệnh `Bấm góc trái dưới khung bảng 1/50 A4 [T Tỷ lệ 1/100 A3]`; gõ / bấm `T` → hình tạm
  đổi ngay sang 1/100 A3 tại chỗ con trỏ (gõ T lần nữa → về 1/50 A4). Thông báo xong ghi tỷ lệ + khổ.
- Core: `DoorBoardRules.NewBoardScale` = 50, `ToggleScale`, `PaperFor` (1/50 → A4, còn lại A3), `PaperSize` (A4 297 × 210 lề 15; A3 420 × 297 lề 30), `ScaleLabel`;
  `Layout(..., paper)`; `DoorBoard.Paper` (JSON `paper`, tùy chọn — bảng cũ không có → A3, không đổi phiên bản dữ liệu), `DoorBoard.UseScale`. Test `DoorBoardsTests` (A4).
- Kiểm chỗ: A4 1/50 lề 15 → vùng hình 135 mm giấy = 6750; từ nét sàn lên hàng KÍ HIỆU ≈ 3000 → cửa cao 2,7 m vẫn lọt; cột ≈ 80 mm giấy = 3980 (cửa 3 m + dim vẫn lọt).
  Lề 30 như A3 thì cửa 2,4 m chạm hàng KÍ HIỆU — vì vậy lề A4 = 15.
- Bảng đã vẽ giữ khổ / tỷ lệ của nó khi ⟳ / tự theo (đọc từ JSON). Đổi tỷ lệ bảng ĐÃ vẽ = BC2 (mini panel bảng), chưa làm.

## Tự xếp cửa / tờ + nét sàn cân + dời tay vẫn tự theo (17/12, câu B10–B11, nhánh `claude/bang-cua-tu-xep`)

- Ảnh người dùng: bảng A4 1/50 3 cột, cửa trượt ~4 m và cửa xếp ~4,8 m đè sang cột bên; mặt bằng thừa chỗ, mặt đứng chật. Demo (HTML, cùng số đo khung) 2 lượt rồi duyệt.
- Core `DoorBoardRules`: `NeedWidth` (rộng cửa / tỷ lệ + hàng dim × 7 + 3 + 2 × 4 mm giấy), `Pack` (chia khung, cột rộng theo cửa, giãn kín khi có cột rộng; cửa rộng hơn cả bảng →
  một mình một khung, cột = bề ngang bảng), `Sheets(columns, scale, paper, perSheet)`, `PlanSwing` (mẫu MB → cao mẫu; mặc định cửa đi = rộng cửa, cửa sổ = 0), `Levels` (nét sàn +
  tâm dải tường: vùng mặt bằng `PlanPad` 4 + dim + tường + cánh mở + `PlanPad` + dim; vùng mặt đứng = cửa cao nhất + `ElevationHeadroom` 8; dư chia đôi, làm tròn `FloorStep` 5 mm
  giấy để sửa nhỏ một cửa không dời cả bảng; không đủ chỗ → mặt đứng ưu tiên). Bỏ `FloorAt` / `PlanAt`.
- Nét sàn theo cửa cao nhất / cánh mở lớn nhất của cả bảng → đổi cửa lớn nhất thì cả bảng vẽ lại (chấp nhận: các khung phải thẳng hàng). Bảng cũ ⟳ lần đầu → xếp lại theo cách mới.
- B11: `DoorBoardItem.At` (mốc lúc vẽ / ghim — JSON `at`) + `Offset` (độ dời riêng — `offset`), tùy chọn (bảng cũ không có → mốc = điểm đầu trong dấu nội dung, `ContentAnchor`;
  không đổi phiên bản dữ liệu). Cad `DoorBoardService`: nội dung đổi mà hình lệch → `UserMove` (mốc hiện tại − mốc đã ghi; lùi đúng độ lệch đó thì hình y như lúc vẽ) → cộng độ dời
  riêng, vẽ lại ở đó; dời riêng mục rồi dời cả bảng / khung → giữ độ lệch so với khung. Mốc: đỉnh đầu polyline, điểm chèn block, chỗ đặt chữ, gốc gióng đầu dim. Mẫu cửa của bảng
  cũ (chưa ghi mốc) không đoán được → vẫn coi là sửa tay tới khi tool vẽ lại nó một lần.
- Test `DoorBoardsTests` (6 test mới). Chưa thử trong AutoCAD: F 1867–1873.

## Chặng

| Chặng | Nội dung | Kiểm |
| --- | --- | --- |
| BC1 | Core bố cục + cột (test) · lệnh `TPA_DOOR_BOARD` · vẽ khung / lưới / chữ / ký hiệu cửa / hình mẫu hoặc polyline / dim / nét sàn + ký hiệu cos · tự theo cửa (⟳, sau sửa cửa / gán mẫu) | AI thử AutoCAD 2021 |
| BC2 | Mini panel bảng (bấm khung / chữ trong bảng): Tỷ lệ · Khổ · số cột · Tên loại + Cấu tạo của kiểu đang bấm · Quét thêm / bớt cửa · Xóa; bấm hình cửa trong bảng → mini panel cửa (gán mẫu) | người dùng thử |

## Đã làm BC1 (09/12, nhánh `claude/bang-cua`)

- Core: `DoorBoardRules` (cột theo mã, bố cục, mặt đứng / mặt bằng, dấu nội dung từng mục), `DoorBoard` (JSON `tpa.doorboard`), `DoorType.Construction` (trường mới, tùy chọn —
  bản vẽ cũ đọc ra rỗng), `RoomDeployRules.SampleDoorBlock` (block mẫu dùng chung với hình triển khai). Test `DoorBoardsTests`.
- Mặt bằng: dải tường dày bằng tường chứa cửa (thiếu → 200); mẫu MB đặt gốc ở góc bản lề trên mặt tường phía mở (đúng hệ mẫu của door-views), cánh / cung ra phía trên.
- Ký hiệu cos sàn hoàn thiện đặt ở cột cửa ĐẦU (không ở cột nhãn — chữ "SÀN HOÀN THIỆN" dài, đè đường kẻ cột; sửa sau ảnh in thử 09/12), mẫu = mẫu cos chung của bản vẽ.
- Layer: khung → layer khung bản vẽ (⚙ `sheet`, thiếu → chữ — như khung tên); đường kẻ bảng → layer chữ (như bảng thống kê); nét sàn → layer sàn (kết cấu); cửa / dim / chữ /
  ký hiệu → layer triển khai theo ⚙ (`DeployLayers`); ký hiệu cửa → layer ký hiệu cửa + chữ layer chữ (như Tag cửa).
- Ký hiệu cửa ở ô KÍ HIỆU = cùng block Tag cửa, KHÔNG mang dữ liệu ký hiệu (không bị tính là cửa đã tag, không bị đồng bộ ký hiệu đụng).
- Sổ khung NOD `TPA_DOOR_BOARDS` (handle khung mang JSON). Khung đầu bị xóa = bỏ bảng (mục còn lại thành nét thường). COPY cả bảng → bản chép là nét thường (không vào sổ,
  không tự theo).
- Tự theo: ⟳ (`TPA_VIEW_UPDATE`), sửa cửa xref trên mini panel (kể cả gán mẫu cửa xref), đổi mẫu ký hiệu cửa chung (panel Ký hiệu cửa), lệnh theo sau `TPA_DIM_SYNC_AUTO` khi
  tường chứa cửa tool vẽ đổi hoặc bộ kiểu cửa / mẫu ký hiệu cửa / mẫu cos chung (NOD) vừa ghi — bộ theo dõi chỉ ghi nhớ ObjectId bản ghi, chỉ xét bảng có cửa tool vẽ; bảng chỉ có
  cửa xref theo lệnh sửa cửa xref / ⟳. Mục người dùng sửa tay / xóa → giữ, ghi nhận nội dung mới để không vẽ lại mãi. Vẽ mới trước rồi mới xóa cái cũ (vẽ hỏng → hình cũ còn,
  báo); mục chưa vẽ được thử lại ở lần sau.
- Dời NGUYÊN bảng (MOVE cả bảng): khung đầu lệch mà hình không đổi + đa số mục lệch cùng vectơ → ghim gốc mới, không vẽ lại gì, vẫn tự theo (mục 29). Dấu nội dung tính ở gốc 0.
- Dời RIÊNG một / vài khung (11/12 — ảnh: "khi move bảng xong, chọn cấu tạo chữ vẫn nằm chỗ ban đầu"): khung lệch chỗ tool đặt mà hình không đổi + đa số mục của khung lệch cùng vectơ → độ dời riêng của khung (`DoorBoard.SheetShifts`, Core `DoorBoardRules.ApplySheetShifts`, `DoorBoardPart.Sheet`); mục mới / vẽ lại của khung đó ở chỗ mới, khung khác đứng yên. Dời cả bảng chỉ ghim gốc mới khi MỌI khung cùng dời. Mục còn ĐÚNG chỗ tool vẽ ở gốc cũ (bản trước vẽ sau khi người dùng đã dời khung — chữ cấu tạo nằm chỗ ban đầu) → dời theo khung khi ghim; trước sửa này mọi mục của khung đã dời bị coi là sửa tay nên đổi mẫu cửa trên mini panel không lên bảng (ảnh 11/12 lượt 2).
- Vân tay sửa tay: polyline / chữ / block theo `DeployRepresentation.Fingerprint`; MText thêm nội dung; dim theo vân tay bộ dim (`ViewRenderer.DimState` — điểm đường dim
  AutoCAD tự trượt sau lưu / mở lại) + gốc gióng đầu.
- Có cửa không đọc được (xref chưa tải, tường bị tách / gộp đổi handle, cửa đã xóa) → bảng GIỮ NGUYÊN (không tự bỏ cột); quét lại để làm bảng mới (BC2: quét thêm / bớt).
  Khung mang JSON hỏng / bản mới hơn → vẫn giữ trong sổ.
- AI thử AutoCAD 2021 riêng (bản sao file mẫu có xref đã chuẩn hóa, 7 mã cửa): 3 khung, 99 mục, đọc 0,47 s + vẽ / commit 0,23 s; ⟳ giữ nguyên cả 99 mục (không vẽ lại);
  MOVE chữ trong bảng → ⟳ giữ chỗ dời; xóa một chữ → ⟳ không vẽ lại; MOVE cả bảng → ⟳ giữ cả 99 mục, gốc mới ghi vào JSON; U lùi đúng; in PNG soát hình (cửa có mẫu ra block `…_CUA_<mã>_MD / _MB`, cửa chưa mẫu ra polyline + dim,
  cửa sổ có dim bậu + cao + tổng).
- CHƯA làm (BC2): mini panel bảng (tỷ lệ, khổ, số cột, tên loại + cấu tạo, quét thêm / bớt, xóa) — hàng CẤU TẠO trống tới khi có ô sửa; bấm hình cửa trong bảng → panel cửa.
