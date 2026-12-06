# 04/12 — Claude — Mặt bằng triển khai thiếu xref "InvalidInput"

Người dùng (ảnh ABC_HOUSE, phòng P2 chữ L): "Chưa chèn được xref ABC_MB_T1_XREF vào mặt bằng triển khai (InvalidInput)" — "fix hoàn toàn lỗi này".

Tìm gốc: lỗi từ `DetailRenderer.Clip` (SpatialFilterDefinition). AutoCAD người dùng đang mở ABC_HOUSE (chưa lưu bộ P2) → chép ABC_MB_T1_XREF.dwg, đọc tường / cột bằng accoreconsole (LISP),
test tạm dựng lại đường bao của mọi vùng kín (lưới điểm 250 mm) theo đúng đường của bộ triển khai (FindBoundary → Analyze → Boundary + Flatten + dọn như Clip): phòng chữ L 50 m² có cạnh
0,0014 mm (đỉnh (-2105,219 / -2105,218) sau nới cạnh + nắn) và nhiều đỉnh gần thẳng hàng; `Clip` chỉ bỏ ≤ 0,001 mm.

Sửa: Core `DeployMarkupRules.Tidy` (≤ 1 mm) cuối `BoundaryOutline` (+ 2 test với đường bao thật); `Clip` sai số 0,5 mm. Chạy lại test tạm: 47 vùng × 5 tỷ lệ × 9 kiểu viền sạch.
Test 1826, build 2021 + 2025. Chưa chạy AutoCAD — chờ F 1340 (bộ P2 cũ: xóa rồi triển khai lại).

## Lượt 2 — người dùng thử PR #74

Ảnh: "DIM LỖI" (dim mặt bằng + mặt cắt xiên), "ĐƯỜNG BAO LÀ NÉT THẲNG SẠCH ĐIỂM TỰ ĐỘNG TÍNH TOÁN SONG SONG VỚI TƯỜNG", mặt cắt thấy nét cột nằm sau tường, nét cột
đâm xuyên tới sàn. Hỏi 1 câu → người dùng: "mặt cắt tool vẽ ra phải đúng quy luật hình chiếu … nét thấy của tường cột trên mc chỉ kéo tới trần thạch cao, kiểu như trần thạch
cao che lại".

Gốc (test tạm đọc tường xref ABC): (1) `RoomGeometry.AxisAngle` lấy hướng cạnh DÀI NHẤT — phòng P2 cạnh dài nhất là tường ngoài 7250 mm xiên 1,13° → cả dim / mặt cắt xiên;
(2) `Straighten` bước đẩy bậc coi tường xiên 1,13° là song song, đẩy cạnh ngang ra rồi bước kéo xiên không cắt được cạnh kề → gãy khúc ngang + xiên; (3) mặt cắt chỉ lấy cấu kiện
kết cấu làm vật thể, tường không che; nét thấy cắt ở `topCut` (đỉnh vùng cắt, qua cả khoảng trần + sàn trên).

Sửa: (1) trục chính = phương (gom ±0,2°) có tổng chiều dài cạnh lớn nhất; (2) bậc + cạnh xiên ≤ 10° gộp thành một cạnh song song cạnh dài hơn, đặt ra ngoài cùng; (3) `SectionCutter.Build`
thêm `occluders` (che, không vẽ) — mặt cắt phòng đưa tường hoàn thiện cùng tầng vào; nét thấy cột / dầm cắt ở `seenTop` như nét thấy tường. Test mới: trục phòng L, tường xiên
giữ song song, bậc + xiên gộp một cạnh, tường che cột. Test 1829, build 2021 + 2025. Chưa chạy AutoCAD — F 1341–1343 (bộ cũ: ⟳ hoặc triển khai lại).

## Lượt 3 — ảnh KIMTON_T3 + yêu cầu khử nét khuất

Người dùng gửi 4 ảnh (KIMTON_T3) + đoạn yêu cầu "Thuật toán khử nét khuất (HLR) & tối ưu nét cho mặt cắt": khối phía trước che → bỏ hẳn (hoặc nét đứt nếu bật ở minitab khung
mặt cắt); trần che phần trên trần; gộp nét trùng / nối tiếp; thứ tự ưu tiên nét cắt → nét thấy biên → nét đồ → nét hoàn thiện. Đọc bản lưu tự động KIMTON_T3 (.sv$) + xref KIMTON_T3_MB
bằng accoreconsole (bản chép):
- Ảnh 4 = Mặt cắt B: tường 100 bị cắt (x 61722–61822) chạy đè cửa thấy 2800, lớp sàn, tấm trần, hatch ty treo — mặt cắt không có bước "khối cắt che phía sau".
- Ảnh 3 = viền mặt bằng phòng: ngón 1000 × 50 thọc vào cột 900 × 300 nhô vào phòng (tái hiện trong test tạm: khe quanh cột sau khi nới cạnh rộng 200, sâu 1000).
- Ảnh 1, 2 = nét xref: hatch tường xuyên cột — 53 tường xref mang mã tầng tạm `legacy-level-1` (vẽ trước khi có khung tầng), 20 cột mã tầng thật → `WallColumnCut.SameLevel` sai.

Sửa: `HideBehindCuts` (+ nút Nét khuất panel viền, nét đứt cả cột / dầm sau tường), `MergeCollinear`, `Straighten` lấp khe ≤ 600, `SameLevel` mã tạm. Phần trục đo (axonometric)
không có trong tool — áp quy luật cho mặt cắt / mặt bằng chiếu thẳng. Không gộp tường + cột cùng vật liệu (mỗi cấu kiện một polyline để bấm ra mini panel). Test 1834, build
2021 + 2025. Chưa chạy AutoCAD — F 1344–1348.

## Lượt 4 — "cột mb lòi ra khỏi tường mà kc k thấy" (bản vẽ ABC)

- Gốc: `SectionCutter.Build(occluders:)` coi tường che khối nếu điểm GẦN nhất của cả tường ≤ độ sâu khối. Tường xref `a20d1397` của ABC xiên + bậc (mặt trong 108067 → 108199),
  nên điểm gần nhất ở đầu kia che cả cột `693f1da4` dù cột nhô 52 mm khỏi mặt tường ngay sau nó.
- Sửa: vật che lưu đáy (trạm, độ sâu); độ sâu che = nhỏ nhất của đáy trong dải trạm của khối (`DepthIn`). Test `Long_Slanted_Wall_Does_Not_Hide_Column_Jutting_In_Front_Of_It`.
- Kiểm trên dữ liệu ABC (đọc bằng accoreconsole): 3 cột nhô hiện đủ cao, 2 cột nằm trong tường chỉ còn phần trên tường. Test 1835, build 2021 + 2025. Chưa chạy AutoCAD — F 1349.

## Lượt 5 — "FIX LỖI MC" (ABC: mặt bằng góc cột 652f38a8 + mặt cắt B)

- Ảnh mặt cắt B: phía phải sàn, lớp sàn, trần dừng cách tường cắt ~130 mm (khe trống); dim chi tiết 4070 | 300 không khớp tường cắt.
- Dựng lại tường / cột xref ABC (accoreconsole + test dò tạm, vẽ PNG) → góc trong ảnh = góc đông nam phòng lớn (cột 652f38a8, tường nhỏ 9b3d15ff / f14b4311 / 654b1f41).
- Gốc: `RoomRules.FaceLines` lấy trục ± nửa bề dày trung bình cả với tường vùng tự do → biên phòng xiên (108198 → 108342) trong khi mặt tường thật ngang 108199,7.
  Mặt cắt lấy bề ngang phòng (`SectionSpan`) theo biên phòng nhưng cắt tường theo hình thật → khe.
- Sửa: tường `IsFree` → nét biên phòng = đường bao thật. Test `Free_Wall_Bounds_The_Room_By_Its_Real_Outline_Not_Its_Average_Faces`. Dò lại biên phòng ABC: bám 108199,7.
- Phòng đã có lưu biên cũ → người dùng bấm Cập nhật phòng rồi ⟳. Test 1836, build 2021 + 2025. Chưa chạy AutoCAD — F 1350.

## Lượt 6 — "bổ sung dim lớp trong cùng … dim nét tường, thấy, cửa, ưu tiên dim hướng gần hơn"

- Ảnh: MẶT BẰNG PHÒNG P1 (chữ L — mép gấp khúc, cửa góc trong, cửa sổ tường trái dưới không có dim), MẶT CẮT A (nét thấy không dim), MẶT CẮT D (cửa lệch phải nhưng cao
  cửa 2400 dim bên trái).
- Hỏi 1 câu (mặt bằng: hàng ngoài viền hay hàng sát tường) → "Hàng ngoài viền". Tự chốt (ghi spec): mặt cắt dưới / trên theo phía gần (cửa đi, nét chạm sàn → dưới).
- Core: `PlanJogs` (cạnh biên thẳng góc phương dim, tới mặt vữa) + mọi cửa → phía gần hơn; `SeenEdgeStations`; `topXs`; cao cửa thấy → `sideYs` theo phía.
- Test mới `L_Room_Plan_Dims_Every_Wall_Jog_And_Door_On_The_Nearer_Side`, `Section_Dims_Seen_Wall_Edges_And_Door_Height_On_The_Nearer_Side` (hỏng trên code cũ, xanh code mới);
  sửa `Section_Shows_Window_Code_Detail_Dims_And_Levels` (cửa sổ 900–2300 gần trần → hàng trên, cao cửa sổ lệch phải → cột phải). Test 1838, build 2021 + 2025. F 1351–1352.

## Lượt 7 — "thống nhất file tổng và file xref load vào, đúng đường dẫn"

- Ảnh: toast "Không thấy file xref", dòng lệnh `không thấy file xref "C:\Users\Admin\AppData\Local\Temp\ABC_MB_T1_XREF.dwg"`.
- Gốc (đo): Temp có `ABC_HOUSE_1_18543_7b95255f.sv$` 16:31 — `Database.Filename` của file tổng sau lưu tự động là file đó; `XrefNormalize.Resolve(PathName tương đối, db.Filename)` → Temp.
- Sửa: `XrefFiles` (Cad) — `HostPath` (= `Document.Name`), `Locate` (database xref đang nạp → đường dẫn lưu từ file tổng thật → `FindFile`). Dùng ở `OpenXrefTab`, `WriteLoadedXref`
  (bỏ `XrefPath` không dùng), `ProjectShareStore` (xref đã nạp + `PathOf`). Ghi `api-cheatsheet/pitfalls.md`. Build 2021 + 2025; chưa chạy AutoCAD — F 1353.
