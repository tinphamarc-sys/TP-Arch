# Lưới trục v2 — trục xiên, cung tròn, mặt bằng tự do (G1–G7)

Trạng thái: **đã duyệt 24/10 (bản 3); G1a (Core) đã code 24/10** — chi tiết chốt khi code ở mục "Ghi chú G1a" cuối file. Bản gốc: tài liệu "TP-Arch — Kế hoạch nâng cấp lưới trục" (21/10, tài khoản cũ);
chỉnh theo nhận xét 23/10; bản 3 (24/10) đổi cách tổ chức lưới — lý do ở ADR-0009.

## Quyết định đã chốt

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Cách tổ chức (24/10, thay bản 23/10 "dãy suy ra, không lưu") | **Nhóm trục LƯU tường minh** (song song / quạt / cung đồng tâm), sinh ra khi gõ nhanh "4x3600", "3x15°"; tool vẫn tự nhận dãy nhưng **chỉ để gợi ý gộp**, người dùng bấm Có mới lưu. Trục ngoài nhóm = trục lẻ |
| 2 | Tên trục lưới quạt | Hướng tâm **1, 2, 3**; cung **A, B, C** (như lưới thường). Trục phụ: **"2a"** (mặc định, chưa hỏi — đổi được trong `naming.json`) |
| 3 | Thứ tự với kế hoạch chính | **Làm hết G1–G7** rồi mới R6c, R7. Điều kiện trước G1: build + thử xong R6b (G1 sửa lại `Annotations`) |
| 4 | Cấu kiện đi theo lưới (G6) | **Bật mặc định** — có bảo vệ ở mục G6 |
| 5 | Gắn khối (24/10) | **Mọi nhóm / trục lẻ gắn vào nút hoặc trục có sẵn** (chỉ nhóm đầu tiên gắn vào điểm gốc). Sửa khối chính → cánh xoay, quạt, trục phụ đi theo. Trục lẻ mặc định **tương đối** ("cách trục 2 một khoảng", "xoay quanh nút D-5 một góc") |
| 6 | Thứ tự làm (24/10) | **Nét CAD → trục** và **Kiểm tra lưới** đưa lên G2 (trước ở G7 / chưa có) |
| 7 | Gắn cấu kiện (24/10) | Nút = **cặp mã trục** (không theo toạ độ); cột lưu **độ lệch tâm** so với hai trục, dầm / tường lưu trục + đoạn nút–nút + độ lệch — bắt đầu lưu từ G2, đi theo lưới ở G6 |

## Mục tiêu

Lưới phức tạp = **ghép nhiều lưới đơn giản gắn vào nhau**. Người dùng chỉ gõ từng dòng đơn giản ("Dọc 1..: 4x3600",
"Song song 30° tại D-5: 2x4200"); tool lưu quan hệ giữa các khối như Revit nên sửa một chỗ là mọi khối, cấu kiện, dim, mặt cắt đúng
theo. Mọi phần đọc lưới qua **một** bộ tính chung `GridLayout` ở Core.

Dạng mặt bằng phải vẽ được: chữ nhật, lưới xoay cả khối (đã có); trục xiên lẻ, bình hành (75°, 60°), nhiều khối lệch góc (chữ L cánh
30°, chữ V, nhà góc phố), quạt / tròn, trục cung lẻ (mới).

| Mặt bằng | Người dùng gõ (bảng lưới v2, mỗi dòng một nhóm) |
| --- | --- |
| Nhà phố | `Dọc 1..: 4x3600` · `Ngang A..: 3000 4500` |
| Chữ L, cánh xoay 30° | thêm `Song song 30° tại D-5, 6..: 2x4200` + `Ngang tại D-5, E..: 3600` |
| Bình hành 75° | `Dọc 1..: 3x6000` · `Ngang A.. góc 75°: 2x7200` |
| Sảnh quạt | `Quạt tại D-5, 9..: 3x15°` · `Cung tâm quạt, E..: R6000 R8000` |
| Mặt tiền cong một đoạn | `Cung nối A-1 → A-4, võng 1200` hoặc `Cung qua 3 điểm` |
| Trục phụ | `2a = trục 2 + 1200` |
| Đã có nét trong file kiến trúc / quy hoạch | **Nét CAD → trục**: quét chọn → tool đề xuất nhóm + tên → OK |

Nghiệm thu chung:
- Dựng mọi dạng trên trong 2 phút; sửa bằng bảng hoặc kéo trên bản vẽ.
- Sửa khối chính (khoảng, góc, gốc) → mọi nhóm / trục gắn vào nó đi theo đúng.
- Cột hút đúng mọi giao điểm, dầm đúng mọi nhịp; mặt cắt / dim / trích đoạn đúng với trục xiên và cong.
- Bản vẽ cũ mở ra y hệt, sửa được bằng giao diện mới.

## Hiện trạng (đo 23/10)

- `AxisGrid` (`src/Core/TPArch.Core/Grids/AxisGrid.cs`, `tpa.grid` v1): trục dọc + trục ngang theo khoảng cách, một góc chung
  (`angle`, radian), đoạn thò chung.
- **95 chỗ dùng `AxisGrid` / `GridGeometry` trong 26 file** (Core: Columns, Beams, ProjectViews, DetailViews, SectionViews, Annotations,
  ScenarioViews, ProjectModel; Cad: GridRenderer; module Project: 10 file service / lệnh; Walls: `WallCommands.Plan`; UI: GridDialog, GridPreview).
- Lưới chung lưu trong `ProjectModel.Grid` → đổi kiểu lưới = đổi cấu trúc dữ liệu **dự án**, không chỉ `tpa.grid`.
- Tường chưa cho cung: `WallValidator` từ chối bulge ≠ 0. Dầm chỉ đoạn thẳng. `RegionFinder` chỉ đoạn thẳng.

## Dữ liệu (`GridSystem`, `tpa.grid` v2)

Toạ độ lưới (gốc + góc vẫn ở từng block lưới như hiện nay). Góc lưu **radian** (như v1), hiển thị độ. Mọi tham chiếu dùng **mã**
(GUID), không dùng tên — đổi tên không mất liên kết.

**Nhóm** (`groups`) — nguồn chuẩn cho vị trí các trục trong nhóm; trục trong nhóm KHÔNG lưu toạ độ riêng:

| `kind` | Thông số | Trục sinh ra |
| --- | --- | --- |
| `parallel` | `anchor`, `angle` (phương trục), `side` (`left` mặc định / `right`: trục xếp về bên trái / phải theo phương trục), `spacings` (mm; trục đầu qua điểm gắn) | đường thẳng song song |
| `radial` | `anchor` (tâm), `startAngle`, `steps` (radian) | đường thẳng qua tâm |
| `concentric` | `center` (mã nhóm `radial` hoặc `anchor`), `radii`, `a0`, `a1` (mặc định = góc quét của nhóm quạt) | cung đồng tâm |

**Điểm gắn** (`anchor`): `{ "point": [x, y] }` (chỉ nhóm đầu tiên / trục lẻ không gắn được) | `{ "node": [mãTrục1, mãTrục2] }`
(giao của hai trục) | `{ "axis": mã, "offset": mm }` (cách một trục thẳng).

**Trục** (`axes`): `id`, `name`, `group` (mã nhóm, hoặc trống = trục lẻ); trục lẻ có hình:
- tương đối (mặc định): `{ "ref": mãTrục, "offset": 1200 }` (song song cách / đồng tâm cách), `{ "pivot": anchor, "angle": … }` (xoay
  quanh nút);
- tuyệt đối: `line` (x1, y1, x2, y2) | `arc` (cx, cy, r, a0, a1) — chỉ khi không gắn được (vd. nét CAD lẻ).
- Mỗi đầu trục: `auto` (tới giao điểm ngoài cùng + đoạn thò) | `manual` (grip). Bóng tên: hai đầu / đầu / cuối / không.

```json
{ "groups": [
    { "id": "g1", "kind": "parallel", "anchor": { "point": [0, 0] }, "angle": 1.5708, "side": "right", "spacings": [3600, 3600, 4500] },
    { "id": "g2", "kind": "parallel", "anchor": { "point": [0, 0] }, "angle": 0, "spacings": [3000, 4500] },
    { "id": "g3", "kind": "parallel", "anchor": { "node": ["<mã D>", "<mã 5>"] }, "angle": 2.0944, "side": "right", "spacings": [4200, 4200] },
    { "id": "g4", "kind": "radial", "anchor": { "node": ["<mã D>", "<mã 5>"] }, "startAngle": 0, "steps": [0.2618, 0.2618, 0.2618] },
    { "id": "g5", "kind": "concentric", "center": "g4", "radii": [6000, 8000] } ],
  "axes": [
    { "id": "7c1e…", "name": "1", "group": "g1" },
    { "id": "b2d0…", "name": "2a", "ref": "<mã 2>", "offset": 1200, "startMode": "auto", "endMode": "manual", "bubble": "start" } ],
  "overhang": 1500, "bubbleBothEnds": true }
```

**Thứ tự tính**: điểm gắn tạo thành đồ thị phụ thuộc → tính theo thứ tự; vòng lặp (A gắn B, B gắn A) = lỗi, bảng lưới không cho lưu.
Xóa trục đang là điểm gắn → nhóm / trục phụ thuộc chuyển sang `point` tại vị trí hiện tại (đứng yên) + cảnh báo.

**Migration (quy tắc 6)** — hai chỗ, mỗi chỗ có test:
1. `tpa.grid` v1 → v2: trục dọc → một nhóm `parallel` (phương = `angle` + 90°), trục ngang → một nhóm `parallel` (phương = `angle`),
   cùng gắn `point` = gốc v1; tên, đầu `auto` giữ nguyên. Lưới v1 = đúng hai nhóm → sửa bằng bảng như cũ.
2. `ProjectModel` tăng `schemaVersion`: `Grid` (`AxisGrid`) → `GridSystem`.

Test so hình: đường trục, bóng tên, giao điểm của v1 và v2 trùng nhau (≤ 0,01 mm). Chỉ ghi v2 khi người dùng lưu lưới.

Sai số / ngưỡng dùng chung, KHÔNG viết số trong code → `standards/project-defaults.json` mục `grid` (hoặc hằng mới trong `Tolerance`
nếu là sai số hình học thuần): song song ≤ 0,01°, gộp nút ≤ 1 mm, chia dây cung ≤ 2 mm; ngưỡng Kiểm tra lưới (mục Giao diện 6).

**Gắn cấu kiện** (quyết định 7; kiểu dữ liệu ở G1a, cột / dầm / tường bắt đầu lưu ở G2, đi theo ở G6):
- `GridNodeRef` = cặp mã trục (không thứ tự) → nút vẫn đúng khi sửa lưới; tên hiển thị "B-3" tính từ tên trục.
- Cột: `host = { node, du, dv }` — độ lệch tâm theo phương hai trục (cột biên sát mép tường, không đặt tâm trục) + góc lệch.
- Dầm / tường: `host = { axis, from: node, to: node, offset }`.
- Domain cột / dầm / tường thêm trường tùy chọn (trống = chưa gắn). (G2b) Theo quy tắc dữ liệu (`.claude/rules/data-schema.md`: thêm trường có
  mặc định → không tăng version) **không tăng** `schemaVersion` — bản TP-Arch cũ vẫn đọc được; test đọc JSON cũ không có `host`.

## Hình học lõi (Core, mỗi mục có test)

`GridLayout.Compute(GridSystem)` → trục đã có hình + cắt độ dài, nút, nhịp, bóng tên, khung bao. Mọi nơi khác chỉ đọc kết quả này.

1. `Curve2` (dùng chung cho trục, tường cong, dầm cong): thẳng | cung; điểm theo tham số, tiếp tuyến, độ dài, điểm gần nhất, offset,
   chia dây cung, khung bao.
2. Giao điểm thẳng × thẳng, thẳng × cung, cung × cung (0–2 điểm).
3. **Giải điểm gắn**: theo thứ tự phụ thuộc → hình từng nhóm / trục; báo vòng lặp, nút không tồn tại (hai trục không cắt nhau).
4. Đầu `auto`: kéo tới giao điểm ngoài cùng với các trục **cùng khối** + đoạn thò (cánh A không xuyên cánh B). Cùng khối = nhóm
   cùng điểm gắn, cặp quạt ↔ cung đồng tâm của nó, hoặc khai báo `crosses` (mã nhóm). Trục lẻ tương đối: như trục gốc; trục lẻ xoay
   quanh nút / tuyệt đối đặt `auto`: tới mọi trục thuộc nhóm. Không cắt trục nào → chiều dài trục lẻ 6000 (như v1).
5. Nút = giao điểm nằm trong độ dài cả hai trục, gộp nút trùng; khóa = `GridNodeRef`; tên "B-3" + hướng hai trục (xoay cột).
6. Nhịp = đoạn trục giữa hai nút liền kề (thẳng hoặc cung).
7. Bóng tên lùi theo tiếp tuyến tại đầu trục; chồng nhau → đẩy ra (đường gãy ngắn) hoặc báo.
8. Khung bao xoay theo nhóm dài nhất; ô đầu = chỗ đặt cos sàn.
9. **Gợi ý gộp nhóm** (`GridSuggest`, KHÔNG tự đổi dữ liệu): trục lẻ / nét CAD thẳng song song → đề xuất `parallel` (khoảng đo được,
   làm tròn theo bước cài đặt); thẳng qua một điểm → `radial`; cung cùng tâm → `concentric`; hai cụm song song không chồng nhau theo
   phương trục → hai nhóm riêng. Dùng cho bảng lưới (nút "Gộp?") và Nét CAD → trục.
10. **Kiểm tra lưới** (`GridLint`): danh sách lỗi + vị trí (mục Giao diện 6).

Bộ test hình mẫu: chữ nhật cũ (so v1), bình hành 75°, chữ L cánh 30° gắn nút (sửa khối chính → cánh đi theo), hai cánh cùng phương
lệch nhau, quạt 90° × 3 cung gắn nút, tròn 360°, trục phụ tương đối (dịch trục gốc → 2a đi theo), xóa trục gắn (nhóm đứng yên),
vòng lặp gắn (báo lỗi), trục lẻ cắt chéo, cung cắt cung, gợi ý gộp từ nét CAD có sai số nhỏ.

## Giao diện

Giữ nguyên nguyên tắc: bảng giữa màn hình cho nhiều số, mini panel + grip cho sửa nhanh.

1. **Bảng lưới v2** (`TPA_GRID_FORM`): trái = **danh sách nhóm + trục lẻ** ("Dọc 1–5 · song song", "Cánh 6–8 · 30° tại D-5",
   "Quạt 9–12 tại D-5", "Cung E–F", "Trục 2a"); nút **+ Song song / + Quạt / + Cung / + Trục lẻ** — mỗi dòng gõ nhanh: điểm gắn
   (chọn nút / trục trên hình xem trước hoặc gõ "D-5"), góc, "3x3600 4500" / "6x15°" / "R6000 R8000", tên bắt đầu. Giữa = thông số
   mục đang chọn; sửa một khoảng = dịch mọi trục phía sau trong nhóm **và mọi thứ gắn vào chúng**. Phải = xem trước có nút; bấm trục
   trên hình = chọn dòng. Có trục lẻ gộp được → dòng gợi ý "3 trục song song cách đều 3600 — gộp thành nhóm?" [Gộp] [Bỏ qua].
2. **Mẫu nhanh**: chữ nhật · bình hành · chữ L cánh xoay · chữ V · quạt 90° · tròn · chữ nhật + góc bo cung; lưu mẫu cá nhân
   `%AppData%\TPArch\Grids`.
3. **Vẽ trục trên bản vẽ** (`TPA_GRID_AXIS`): mini panel Đường / Cung / Song song cách / Vuông góc / Xoay quanh nút; hút trục và nút
   → tự lưu **tương đối** với trục / nút đã hút; dim tạm gõ khoảng cách; tên tự gợi ý (trục phụ giữa 2 và 3 → "2a").
4. **Bấm một trục**: mini panel tên, khoảng tới trục trước (hoặc bước góc / bán kính), bóng tên, độ dài auto / tay, xóa. Grip: kéo thân =
   đổi khoảng (trục sau trong nhóm + thứ gắn vào dịch theo), kéo đầu = độ dài tay.
5. **Nét CAD → trục** (`TPA_GRID_FROM_CURVES`, G2): chọn line / arc / pline → `GridSuggest` → bảng lưới mở sẵn các nhóm đề xuất +
   tên gợi ý → người dùng sửa / bỏ từng nhóm → OK. Nét không gộp được → trục lẻ tuyệt đối.
6. **Kiểm tra lưới** (`TPA_GRID_CHECK`, G2; nút trong bảng lưới, tự chạy trước khi lưu): trùng tên; hai trục gần song song
   (lệch 0,1°–1° — thường vẽ nhầm); hai trục gần trùng (< 50 mm); nút quá sát (< 100 mm); trục chưa tên; điểm gắn hỏng.
   Bấm một lỗi → zoom tới chỗ đó. Ngưỡng ở `standards/project-defaults.json`.
7. **Đặt tên**: mỗi nhóm có quy tắc + chiều đánh (trái → phải, dưới → trên, quạt theo chiều kim đồng hồ); nhóm mới mặc định **đánh
   tiếp** tên cùng loại (6, 7, 8… / E, F…), đổi được sang tiền tố. Đổi tên một trục → kiểm tra trùng + hỏi đánh lại các trục sau. Ô **Giảm dần** cạnh tên (11/12) đảo tên cả nhóm A–E ↔ E–A, 1–5 ↔ 5–1 — chỉ chữ trong bóng, vị trí / khoảng giữ nguyên; trục phụ "2a" đổi theo trục gốc (`GridAxisEdits.SetDescending`).

Mọi thay đổi qua lệnh (một bước UNDO), rồi cập nhật mọi block lưới của mọi tầng như hiện nay.

## Ảnh hưởng tới các phần khác

| Phần | Thay đổi | Bước |
| --- | --- | --- |
| Block lưới + xem trước | line + arc, bóng tên theo tiếp tuyến | G1, G4 |
| Cột | nút từ `GridLayout`; xoay theo trục tại nút (hướng tâm ở lưới quạt); lưu `host` nút + độ lệch tâm | G1, G2, G4 |
| Dầm | nhịp mọi trục thẳng; lưu `host` trục + nút–nút; nhịp cung → dầm cong | G1, G2, G5 |
| Tường áp lên trục / tường cong | từ nhịp `GridLayout`; lưu `host`; offset cung, nối, cửa trên cung, khối lượng, grip, dim tạm | G1, G2, G5 |
| Sàn / phòng | chia dây cung trước `RegionFinder`; diện tích theo công thức cung thật | G5 |
| Mặt cắt / mặt đứng | giao đường cắt × mọi trục; "cắt dọc trục B" | G1, G4, G7 |
| Trích đoạn | cắt mọi trục theo khung; dim trục theo từng nhóm | G1, G4 |
| Dim tự động (R6b) | mỗi nhóm song song một chuỗi dim vuông góc (dim xiên); quạt: dim góc + bán kính | G2, G4 |
| Khung mặt bằng, kịch bản, ô cos | khung bao từ `GridLayout` | G1 |
| 3D | cung chia dây cung khi kéo khối | G5 |
| Lưới chung các tầng | `ProjectModel.Grid` → `GridSystem` (+ migration) | G1 |
| Cấu kiện đi theo lưới | đọc `host` → dịch theo khi sửa lưới | G6 |

## Lộ trình

| Bước | Nội dung | Lượt (ước) | Nghiệm thu |
| --- | --- | --- | --- |
| G0 | Build + thử R6b (điều kiện trước G1) | 1 | Mục F của R6b đạt |
| G1a | Core: `Curve2`, giao điểm, `GridSystem` v2 (**nhóm + điểm gắn + trục tương đối**), giải phụ thuộc, migration `tpa.grid` v1 → v2, `GridLayout` (độ dài auto, nút = `GridNodeRef`, nhịp, bóng tên, khung bao), `GridSuggest`, `GridLint`, `GridEditor.RemoveAxis` — **xong 24/10 (371 test)** | 2–3 | Bộ test hình mẫu xanh; so hình v1 ↔ v2 |
| G1b | Chuyển 26 file / 95 chỗ sang `GridLayout`; migration `ProjectModel` (`Grid` → `GridSystem`, tăng `schemaVersion`); ô cos sàn từ `GridLayout`; gộp `Components.GridNode` / `GridSpan` cũ vào `LaidOutNode` / `LaidOutSpan`; bỏ `GridStorage` v1 (chỉ giữ đọc qua migration); giao diện chưa đổi | 1–2 | Làm lại mục F cũ liên quan trục: kết quả y hệt — **đã code 26/10**, chờ thử F 398–405 |
| G2 | Bảng lưới v2 nhập theo dòng + gắn nút, mẫu nhanh, **Nét CAD → trục**, **Kiểm tra lưới**, trục lẻ thẳng tương đối, cột xoay theo trục, dim xiên; cột / dầm / tường bắt đầu lưu `host` (+ migration) — **G2a đã code 26/10** (bảng lưới v2, mẫu nhanh, Nét CAD → trục, Kiểm tra lưới, trục phụ / trục lẻ tương đối, ảnh xem trước dim xiên; F 406–418); **G2b đã code 26/10** (dim tự động + đoạn thò theo nhóm, cột xoay theo trục tại nút, cột / dầm / tường lưu `host`; F 419–426) | 2–3 | Bình hành 75°, chữ L 30°, nhập từ nét CAD < 2 phút; sửa khối chính → cánh đi theo; cột / dầm / dim đúng |
| G3 | Sửa trục trên bản vẽ: `TPA_GRID_AXIS`, mini panel trục, grip, trục phụ "2a" tương đối — **đã code 26/10** (+ bấm trục trên ảnh bảng lưới, gợi ý "Gộp?"; F 427–436) | 1–2 | Sửa lưới không mở bảng |
| G4 | Lưới quạt + trục cung: vẽ cung, cột hướng tâm, mặt cắt / trích đoạn qua cung, dim góc + bán kính — **đã code 27/10** (+ đẩy bóng tên chồng nhau, dim nhóm xiên trong trích đoạn; F 437–443) | 2 | Quạt 90° × 3 cung đúng mọi khung nhìn |
| G5 | Cấu kiện cong: tường cong, dầm cong, sàn / phòng biên cong, mặt cắt + 3D — **G5a tường cong đã code 27/10** (F 444–453); **G5b dầm cong, sàn / phòng diện tích cung thật, vẽ cung bằng chuột, grip giữa cung, nét vẽ bằng cung thật đã code 27/10** (F 454–465) | 3–4 | Khối lượng tường / sàn cong khớp tính tay |
| G6 | Cấu kiện đi theo lưới (bật mặc định), giữ độ lệch tâm — **đã code 27/10** (F 466–475) | 1–2 | Sửa khoảng trục → cột / dầm / tường dịch đúng, cột biên vẫn sát mép; một UNDO trả lại |
| G7 | Mặt cắt "dọc trục B", mẫu cá nhân, tài liệu + mục F — **đã code 27/10** (F 476–481, hướng dẫn `docs/user-guide/luoi-truc-v2.md`) | 1–2 | Hướng dẫn thử đủ |

Tổng ước 15–20 lượt. Sau G7 mới quay lại R6c, R7.

## G6 — đi theo lưới, bật mặc định: bảo vệ

- Chỉ cấu kiện **đã có `host`** mới dịch (gắn tự động khi đặt bằng hút nút / nhịp từ G2; đặt tự do → không gắn).
- Dịch giữ nguyên độ lệch tâm (`du`, `dv`, `offset`) theo phương MỚI của trục.
- Trước khi dịch: hiện số cấu kiện sẽ dịch ("12 cột, 8 dầm, 6 tường") + nút Bỏ qua lần này; tắt hẳn ở thiết lập lưới.
- Một lệnh = một bước UNDO cho cả lưới + cấu kiện.
- Cấu kiện mất trục (trục bị xóa) → giữ nguyên chỗ, bỏ gắn, cảnh báo danh sách.

## Rủi ro

- Hỏng bản vẽ cũ → giữ đọc v1, test so hình, chỉ ghi v2 khi lưu lưới.
- G1 đụng 26 file → tách G1a (Core + test) / G1b (chuyển chỗ gọi, không đổi giao diện).
- Điểm gắn phức tạp (chuỗi phụ thuộc, xóa trục gắn) → giải theo đồ thị + báo vòng lặp; xóa trục gắn = đóng băng tại chỗ; test riêng.
- Gợi ý gộp sai → chỉ gợi ý, người dùng xác nhận; dữ liệu không đổi khi chưa bấm Gộp.
- Cung làm sai khối lượng → diện tích / chu vi / thể tích theo công thức cung thật; dây cung chỉ để tìm vùng và vẽ 3D.
- Tường cong là việc lớn nhất → G5 riêng, sau khi lưới xiên đã ổn.
- Bóng tên chồng nhau → tự đẩy + tắt bóng từng đầu.
- R6c / R7 lùi ~15–20 lượt (đã chấp nhận ở quyết định 3).

## Ghi chú G1a (chốt khi code, 24/10)

Code: `src/Core/TPArch.Core/Geometry/Curve2.cs` (`Curve2`, `Angles`, `CurveIntersect`), `src/Core/TPArch.Core/Grids/`
`GridSystem.cs` (dữ liệu + `GridSystemStorage` v2), `GridMigration.cs`, `GridLayout.cs`, `GridSuggest.cs`, `GridLint.cs`, `GridEditor.cs`,
`GridTolerances.cs` (đọc từ `standards/project-defaults.json` mục `grid`, lưu trong `ProjectSettings.Grid`). Test: `tests/TPArch.Core.Tests/Grids/Grid*Tests.cs`,
`Geometry/Curve2Tests.cs`.

- **Chưa ai gọi code mới**: `AxisGrid`, `GridGeometry`, `GridStorage` (v1) vẫn chạy như cũ đến G1b → bản cài hiện tại không đổi hành vi.
- `tpa.grid` v1 → v2: trục dọc = nhóm `angle` = góc v1 + 90°, `side` = `right`; trục ngang = `angle` = góc v1, `side` = `left`; mã tất định
  `v1-vertical` / `v1-horizontal`, trục `v1-v0…`, `v1-h0…` (đọc lại bản vẽ chưa lưu v2 vẫn cùng mã). Test so hình v1 ↔ v2 ≤ 0,01 mm (5 lưới).
- Kiểu nút / nhịp mới tên `LaidOutNode` / `LaidOutSpan` (tránh trùng `Components.GridNode` / `GridSpan` đang dùng; G1b gộp).
- Trục lẻ tuyệt đối (nét CAD): mặc định giữ đúng hai đầu đã vẽ (không thò); đặt `startMode` / `endMode` = `auto` để kéo dài.
- Cung đồng tâm có `a1 − a0` = 360° → cả đường tròn (lưới tròn khép kín).
- Bóng tên chồng nhau: G1a chỉ cảnh báo (`GridLayoutResult.Warnings`); tự đẩy bóng làm ở G2 / G4.
- (24/10, theo dim tự động) Trục có `startOverhang` / `endOverhang` (null = `overhang` chung); migration v1 lấy từ `overhangBottom / Top`
  (trục dọc) và `overhangLeft / Right` (trục ngang) — test so hình v1 ↔ v2 có ca đoạn thò từng phía.
- `GridEditor.RemoveAxis`: nhóm / trục gắn vào trục bị xóa → gắn điểm tại chỗ; đổi điểm gắn thì nhóm cùng khối cũ được thêm vào `crosses`
  (giữ kéo dài tự động). Trục trong nhóm: gộp hai khoảng hai bên; xóa trục đầu → điểm gắn sang trục kế tiếp.
- `GridSuggest`: phương / bước góc gần bội số 0,5° (trong `suggestDegrees`) → lấy đúng bội số; khoảng / bán kính làm tròn `suggestRound`
  (5 mm); nhóm dọc (đánh số) xếp trước. `ToSystem` cho các nhóm dựng từ nét CAD `crosses` lẫn nhau (không chung điểm gắn).
- `GridLint`: lỗi chặn lưu = cấu trúc, điểm gắn hỏng, trùng tên; còn lại cảnh báo (gần song song 0,1°–1°, gần trùng < 50 mm — kể cả cung
  đồng tâm, nút quá sát < 100 mm, trục chưa tên).

## Ghi chú G1b (chốt khi code, 26/10)

Mọi chỗ gọi đã chuyển sang lưới v2; giao diện chưa đổi; bản vẽ cũ mở ra y hệt (nghiệm thu F 398–405).

- **Dữ liệu**: `ProjectModel.Grid` = `GridSystem` (toạ độ lưới, gốc 0 / góc 0); `tpa.project` lên v2 — migration đọc trường cũ `grid` (v1) →
  `gridSystem`. Block lưới `tpa.grid` v2 = `PlacedGrid` (`Grids/PlacedGrid.cs`: `GridSystem` cục bộ + `originX` / `originY` / `angle`); v1 (bản vẽ cũ)
  đọc qua migration `PlacedGrid.FromAxisGrid`; "lưới dùng lần cuối" (`TPA_GRID_LAST`) cũng là `PlacedGrid` gốc 0. Chỉ ghi v2 — `GridStorage` / `AxisGrid`
  chỉ còn để đọc bản cũ + làm việc cho phần vuông góc (dưới). Bản vẽ đã lưu bằng bản G1b không đọc được bằng bản TP-Arch cũ hơn.
- **Hình**: `PlacedGrid.Layout()` = `GridLayout.Compute(World())` (toạ độ thật). `GridRenderer` vẽ line / arc theo `LaidOutAxis`, bóng theo `Bubbles`,
  lỗi dựng lưới (`GridLayoutResult.Errors`) in ra dòng lệnh. `GridReader.TryRead` gộp MOVE / ROTATE bằng `PlacedGrid.Transform` (lật / co giãn bỏ).
- **Thuật toán**: khung bao, tên bản vẽ dưới lưới, ô cos sàn mặc định, bước xếp mặt bằng, "điểm thuộc lưới" (`ViewRules`), vùng chép kịch bản
  (`ScenarioRules`), trục bị cắt (`SectionRules.AxisCrossings`), trục trong trích đoạn (`DetailRules.ClipAxes`), giao trục cho cột
  (`ColumnRules.GridNodes` — từ `LaidOutNode`), nhịp cho dầm (`BeamRules.GridSpans` — từ `LaidOutSpan`), áp tường (trục thẳng của `GridLayout`) đọc
  `GridSystem` / `PlacedGrid`. `Components.GridNode` / `GridSpan` giữ làm kiểu kết quả cho cột / dầm (tên "1-A", góc) nhưng tính từ `LaidOutNode` /
  `LaidOutSpan`. Hàm cũ nhận `AxisGrid` còn lại là lớp vỏ mỏng gọi bản v2 → test cũ chứng minh "y hệt".
- **Bóng trục** (I7c): họ thuộc tính `TRUC_D…` (nhóm dọc v1) / `TRUC_N…` (nhóm ngang v1) giữ nguyên; nhóm khác `TRUC_G<k>_…`, trục lẻ `TRUC_L…`
  (`GridObjects.Slots`). Đổi tên trục / áp tên đối tác làm trên `GridSystem`.
- **Còn theo hai phương vuông góc** (lưới v1) qua `GridMigration.ToAxisGrid` — lưới có nhóm xiên / quạt / trục lẻ trả null → bỏ qua + báo "chặng G2":
  bảng lưới `GridDialog` + ảnh lưới trên tab (G2a đã chuyển sang `GridSystem`), dim tự động (`AnnotationRules.DimChains / RequiredOverhangs`), tự chỉnh
  đoạn thò (còn lại → G2b).
- Vòng lặp nhiều điểm (tường / cấu kiện thuộc lưới nào) dùng `ViewRules.Containment` — khung bao tính một lần mỗi lưới. Block lưới có dữ liệu hỏng /
  bản mới hơn → `GridReader` bỏ qua block đó. Sai số lưới (`ProjectSettings.Grid`) dùng khi vẽ lưới + áp tường; khung bao / nút cột / nhịp dầm còn sai số
  mặc định (chỉ khác khi người dùng sửa sai số ở Tiêu chuẩn) — G2 truyền hết.
- Mã trục tất định `v1-v<i>` / `v1-h<i>` theo thứ tự: bảng lưới (v1) chèn trục giữa → mã các trục sau dịch theo (như v1 theo chỉ số); đổi tên vẫn tìm
  theo tên cũ (`GridRenames`).

## Ghi chú G2a (chốt khi code, 26/10)

G2 tách hai bước: **G2a** (giao diện lưới — xong) và **G2b** (dim tự động + đoạn thò theo nhóm, cột xoay theo trục tại nút, cột / dầm / tường lưu `host`
+ migration). Nghiệm thu G2a: F 406–418.

- **Core** (`src/Core/TPArch.Core/Grids/`, test `GridTableTests`, `GridTemplatesTests`, `GridDimsTests`):
  - `GridTable` — bảng lưới = danh sách DÒNG (mỗi nhóm một dòng, rồi trục lẻ). Dòng ở dạng CHỮ như người dùng gõ (`GridTableRow`: điểm gắn, góc, xếp
    phải, giá trị, tên); `Apply` đọc chữ → lưới mới (bản sao). Chữ không đổi → giữ đúng số cũ (không làm tròn lại — lưới v1 mở ra OK không đổi gì).
    Lỗi chữ / lỗi MỚI của `Validate` + `GridLayout` (vòng lặp gắn, nút không cắt nhau) → không đổi lưới. Thêm trục = trục mới (mã mới) ngay sau trục cuối
    của nhóm, mã trục cũ giữ; bớt trục = xóa từ cuối qua `GridEditor.RemoveAxis` (thứ gắn vào đứng yên tại chỗ + thông báo).
  - Chữ điểm gắn: trống / "gốc" = (0, 0); "x, y"; nút "D-5" (hai tên trục nối bằng - – × /); cách trục "2 + 1200" / "2 - 600"; cung: "quạt" / "quạt 9"
    = tâm theo nhóm quạt. **Dấu khoảng "cách trục"**: dương = về phía các trục sau của nhóm chứa trục đó (dữ liệu vẫn lưu "dương = bên trái trục";
    `GridTable.OffsetSign`). Áp cho cả trục phụ (`ref` + `offset`) và điểm gắn `axis`.
  - Giá trị: song song "3x3600 4500" (mm); quạt "3x15" (độ, bỏ "°"); cung "R6000 R8000", số không có R = cộng thêm vào bán kính trước
    ("R6000 2x2000"); góc cung "0..90" (trống = theo quạt). Tên: một tên / "1.." = đánh tiếp (`GridNameSequence`: 6 → 7, E → F bỏ I O, X1 → X2,
    2a → 2b, B' → C'); nhiều tên = liệt kê, thiếu thì đánh tiếp.
  - Thêm dòng (mặc định chốt khi code): "+ Song song" — lưới trống → Dọc 1..: 4x3600 tại gốc; có một nhóm → nhóm vuông góc cùng điểm gắn (A.. / 1..);
    có khối chính → cánh xoay +30° so với nhóm đầu, gắn nút góc (trục cuối nhóm 2 × trục cuối nhóm 1, vd. D-5), 2x4200, đánh số tiếp. "+ Quạt" 3x15°
    tại nút góc; "+ Cung" R6000 R8000 tâm = nhóm quạt cuối (không có → nút góc, 0..90°); "+ Trục phụ" = "2a" cách trục đang chọn +1200; "+ Trục lẻ" =
    xoay 45° qua nút góc. Xóa dòng = xóa từng trục (thứ gắn vào đứng yên).
  - `GridTemplates` — 7 mẫu nhanh: chữ nhật, bình hành 75° (trục dọc nghiêng 75°), chữ L cánh 30°, chữ V (hai cánh ±30° chung đỉnh 1-A), quạt 90°
    (6x15° + 3 cung), tròn (12 trục 30° + 2 cung tròn kín), chữ nhật + góc bo cung (cung tâm nút C-4 tiếp tuyến trục 5 và D). Mẫu cá nhân → G7.
  - `GridCurves` — polyline (có cung, bulge) → đoạn / cung; `Import` = `GridSuggest` + `ToSystem` rồi `PlacedGrid.FromWorld` (gốc lưới = điểm gắn nhóm
    đầu, góc 0 → block lưới vẽ đúng chỗ các nét). `PlacedGrid.FromWorld` = nghịch của `World()` (cùng hàm `Map`).
  - `GridDims.Chains` — mỗi nhóm song song ≥ 2 trục một chuỗi chân dim trên đường vuông góc trục (dim xiên), đặt phía đầu trục. G2a dùng cho ảnh xem
    trước; G2b chuyển dim tự động trên bản vẽ sang đây.
- **Giao diện** `TPArch.UI.Grids.GridDialog` (thay hẳn bảng dọc × ngang): trái = danh sách dòng + nút thêm / xóa + mẫu nhanh; giữa = thông số dòng
  (gõ rồi Enter / Áp; Hoàn lại; ô xếp phải áp ngay); phải = xem trước (dòng chọn sáng vàng, lỗi chọn khoanh đỏ) + Kiểm tra lưới. OK tự chạy Kiểm tra
  lưới: lỗi → không lưu; còn cảnh báo → lần bấm đầu chỉ hiện danh sách, bấm OK lần nữa mới lưu. Esc = Hủy cả bảng (không có phím Esc riêng cho dòng —
  tránh lẫn với Hủy). Bấm trục trên hình để chọn dòng → G3. Gợi ý "Gộp?" cho trục lẻ → G3 (Nét CAD → trục đã gộp sẵn).
  Ảnh lưới trên tab + tóm tắt ("2 nhóm, 9 trục — tổng 14400 × 9000 — Dọc 1–5 · Ngang A–D") đọc `GridSystem` (hết `ToAxisGrid`).
- **Lệnh** (module Công trình, `Commands/ProjectCommands.Grids.cs`): `TPA_GRID_FROM_CURVES` (chọn sẵn hoặc quét chọn LINE / ARC / CIRCLE / LWPOLYLINE
  trên mặt XY → bảng lưới mở sẵn → OK; đã có lưới → hỏi thay lưới chung; cuối hỏi xóa nét gốc, mặc định Không); `TPA_GRID_CHECK` (in danh sách, gõ
  số → zoom tới chỗ đó trên lưới đầu tiên của không gian hiện tại). Nút trên tab Trục & Cos + ribbon Công trình. `TPA_GRID_FORM` lưu `GridSystem` của
  bảng (mã trục giữ nguyên, hết mã tất định theo vị trí khi sửa bằng bảng).
- ~~Còn qua `GridMigration.ToAxisGrid`: dim tự động + tự chỉnh đoạn thò~~ → đã chuyển ở G2b (dưới).

## Ghi chú G2b (chốt khi code, 26/10)

Nghiệm thu: F 419–426. Hết `GridMigration.ToAxisGrid` ở bảng lưới, ảnh lưới, dim tự động, đoạn thò (chỉ còn nhánh tương thích lưới cũ: ô cos sàn
mặc định, test so hình).

- **Dim tự động theo nhóm** (Core `AnnotationRules.DimChains(GridSystem, …)`, test `GroupDimTests`):
  - Lưới đúng dạng v1 (vuông góc) → gọi bản cũ, kết quả Y HỆT (thêm `DimChain.GroupId`).
  - Lưới khác → mỗi nhóm song song ≥ 2 trục một bộ chuỗi trong **khung của nhóm** (`DimChain.FrameAngle`: trục nhóm đứng thẳng, đường dim
    vuông góc trục = dim xiên; góc khung đưa về (−90°, 90°] để chữ đọc xuôi). Hai phía khung = đầu / cuối trục; phía bản vẽ B / T / L / R (ô chọn
    phía của Dim tự động) = hướng gần nhất của phía đó. Thuật toán 3 lớp (chi tiết / trục / tổng) dùng chung `SideChains` (tách từ bản cũ, không đổi).
  - Lớp chi tiết chỉ lấy tường **thẳng góc khung nhóm** (cạnh dài nhất của khối tường song song trục khung, sai 0,5°) và **tâm nằm trong phạm vi
    nhóm ± đoạn thò chung** (để cánh không bắt tường khối chính). Mặt tham chiếu không có tường = giao điểm ngoài cùng của nhóm.
  - Quạt / cung: G4 (dưới). Trục lẻ: không dim (dòng lệnh báo).
  - `AnnotationRenderer` vẽ `RotatedDimension` xoay `FrameAngle` (điểm qua `DimChain.Local`); chữ đẩy ra ngoài theo phương vuông góc đường dim.
    `BottomReserve` (tên bản vẽ dưới dim) lấy điểm thấp nhất của đường dim (dim xiên).
- **Đoạn thò theo nhóm**: `AnnotationRules.RequiredAxisOverhangs` → `GridOverhangNeeds` (mã nhóm → đầu / cuối trục). `TPA_DIM_AUTO` đặt
  `startOverhang` / `endOverhang` cho MỌI trục của mỗi nhóm song song (làm tròn lên 50 mm; đầu không có dim → theo chung, như bản cũ), chỉ ghi khi
  lệch ≥ 50 mm (`GridOverhangNeeds.Apply`); lưới vuông góc ra cùng số với `RequiredOverhangs` cũ (test). Dòng lệnh liệt kê theo nhóm.
- **Cột xoay theo trục tại nút** (`ColumnRules.GridNodes`): góc cột = phương trục U tại nút; U = trục ngang v1 (như trước) → trục cung (lưới quạt:
  cạnh B theo cung, cạnh H hướng tâm) → trục của nhóm song song xếp trái (vai "ngang" của cánh / khối xiên) → trục không thuộc nhóm quạt → trục
  đầu. `GridNode` mang thêm mã trục U / V + phương tại nút.
- **Gắn lưới (`host`)** (Core `Grids/GridHosts.cs`, test `GridHostsTests`):
  - Cột `host = { node: [U, V], du, dv, turn }` — độ lệch tâm theo phương HAI trục của nút (trục xiên: phân tích theo hai phương không vuông
    góc), `turn` = góc cột − góc tại nút. Lưu khi đặt cột hút giao trục (`ColumnJig`) và cột tại mọi giao trục (`T`).
  - Dầm `host = { axis, from, to, offset }`: dầm T mọi nhịp → nhịp đó (đổi from / to nếu vẽ ngược chiều); vẽ dầm nút → nút (kể cả qua nhiều
    nhịp) → trục chung của hai nút; không chung trục / điểm hút là tâm cột → không gắn.
  - Tường: Áp tường lên lưới → đoạn trùng một nhịp (`GridHosts.Match`, sai 1 mm) gắn trục + nút–nút + lệch tim; nét tim tự vẽ → không gắn.
  - Chưa có gì đọc `host` (G6). Cấu kiện dời / COPY bằng lệnh AutoCAD giữ `host` cũ → **G6 phải kiểm**: vị trí hiện tại khớp vị trí suy ra từ
    `host` trên lưới CŨ (`GridHosts.Center`) mới dịch theo lưới; không khớp → gắn lại nếu còn nằm sát nút / nhịp, không thì bỏ gắn + báo.

## Ghi chú G3 (chốt khi code, 26/10)

Nghiệm thu: F 427–436. Mọi sửa vào LƯỚI CHUNG (toạ độ lưới) → `SaveSharedGrid` vẽ lại mọi block lưới + khung nhìn (một bước UNDO).

- **Core** `Grids/GridAxisEdits.cs` (test `GridAxisEditsTests`): `Info` (ô khoảng tới trục trước / bước góc / bán kính / khoảng cách trục gốc / phương),
  `Rename` (không trùng; tùy chọn đánh lại các trục sau trong nhóm), `SetGap`, `SetBubble`, `AutoEnds`, `MoveBody` (grip thân: khoảng tới trục trước;
  trục đầu nhóm gắn điểm → dời cả nhóm; gắn nút / trục → báo sửa ở bảng; quạt = bước góc; cung = bán kính; trục phụ = khoảng cách; xoay quanh nút = phương;
  cố định = dời song song; làm tròn `step`), `MoveEnd` (grip đầu → đầu đặt tay), `Remove`, `Chain` (nhiều sửa, lỗi một bước → không đổi gì),
  `AddOffset` / `AddPivot` / `AddPerpendicular` / `AddLine` / `AddArc` (`ArcThrough` 3 điểm), `SuggestSubName` (trục phụ giữa 2 và 3 luôn "2a"),
  `NearestAxis`, `SnapNode`, `SignedDistance`. `GridTable.MergeSuggestions` / `Merge` — chỉ trục lẻ CỐ ĐỊNH (nét CAD, trục đóng băng) gộp được;
  trục tương đối giữ quan hệ gắn; gộp giữ mã + tên, hai đầu đặt tay đúng chỗ nét cũ.
- **Vẽ trục** `TPA_GRID_AXIS` (`ProjectCommands.GridAxis.cs`): chế độ chọn bằng **từ khóa dòng lệnh** (Song song cách · Vuông góc · Xoay quanh nút ·
  Đường · Cung) — mini panel chế độ vẽ + dim tạm gõ số chưa làm (để G7). Hút trục / nút trong 2 × bán kính bóng tên; hút nút → trục TƯƠNG ĐỐI
  (`pivot` = nút); không hút → điểm cố định + báo. Song song: bấm phía + gõ khoảng (mặc định = số đo, làm tròn 10 mm). Cung: cố định (cung tuyệt đối).
  Bản vẽ nhiều lưới: lấy lưới gần điểm bấm để đổi toạ độ.
- **Mini panel trục** (`Services/GridAxisPanelHost`, `ViewModels/GridAxisQuickViewModel`, `Views/GridAxisQuickPanel`): bấm chọn ĐÚNG MỘT lưới khi
  không có lệnh → trục gần con trỏ (bóng tên trước, rồi thân trục; `GridSelectionWatcher` nhớ con trỏ bằng PointMonitor). Ô: tên (+ đánh lại sau),
  khoảng, bóng tên, Dài tự động, + Trục phụ (+1200), Xóa trục → `TPA_GRID_AXIS_EDIT`. Sau lệnh, bảng nạp lại theo lưới mới (giữ trục đang sửa).
- **Grip** (`Services/GridGripOverrule`): giữ grip gốc của block (điểm chèn, chữ bóng); thêm mỗi trục grip THÂN (giữa đoạn giữa hai giao điểm ngoài
  cùng) + hai grip ĐẦU. Kéo → hình xem trước cả lưới (xanh); thả → `TPA_GRID_GRIPAPPLY` (như grip tường: overrule không sửa block).
- **Bảng lưới**: bấm trục trên ảnh xem trước = chọn dòng (`TPArch.UI.Behaviors.ImageClick` — điểm chuẩn hóa 0..1, ViewModel đổi ra toạ độ theo khung ảnh);
  dòng gợi ý "… — gộp thành nhóm?" [Gộp] [Bỏ qua] (mỗi gợi ý bỏ qua nhớ trong lần mở bảng).

## Ghi chú G4 (chốt khi code, 27/10)

Nghiệm thu: F 437–443. Vẽ cung (block lưới, ảnh xem trước, `TPA_GRID_AXIS` › Cung) đã có từ G1b / G3; cột hướng tâm từ G2b.

- **Bóng tên** (`GridLayout`): trục quạt mặc định CHỈ bóng ở đầu ngoài (mọi trục gặp nhau phía tâm); trục đặt bóng riêng thì theo trục.
  Bóng chồng nhau → `PushBubbles` đẩy bóng sau ra xa theo tiếp tuyến đầu trục, từng nửa bán kính, tối đa 6 × bán kính, có đường gãy ngắn nối đầu trục
  (`LaidOutAxis.Leaders` — `GridRenderer` + ảnh xem trước vẽ); không tách được → cảnh báo như cũ. Khung bao tính SAU khi đẩy. Thuộc tính bóng một đầu
  lấy tên theo đầu có bóng (`GridObjects.BubbleTags`).
- **Dim quạt / cung** (`AnnotationRules.FanDims`, test `GroupDimTests`): mỗi nhóm quạt → dim góc từng bước trên cung cách cung ngoài cùng 1,5 × dimspace
  + dim tổng góc quét hàng ngoài (≥ 3 trục, quạt không khép kín); mỗi nhóm cung → chuỗi dim bán kính từ tâm dọc tia đầu (tia quạt đầu / góc a0), lệch ra
  ngoài góc quét (phía chiều kim đồng hồ) 1,5 × dimspace. Đoạn thò: `RequiredFanOverhangs` (đầu ngoài trục quạt tới dim ngoài cùng + 0,5 × dimspace; đầu
  đầu trục cung qua chuỗi bán kính). `GridOverhangNeeds.Apply` giờ chỉnh mọi loại nhóm; làm tròn bỏ sai số dấu phẩy động (2100 không nhích thành 2150).
  `AnnotationRenderer` vẽ `Point3AngularDimension` / `AlignedDimension` cùng kiểu dim.
- **Mặt cắt** (`SectionRules.AxisCrossings`): trục cung bị cắt 0–2 lần (mỗi giao một vạch); mặt đứng (`extendAxes`) → cả đường tròn chứa cung.
- **Trích đoạn** (`DetailRules.ClipAxes` / `ClipArc` / `Layout`, test `FanViewTests`): cung cắt thành các khúc trong vùng (`ClippedAxis.Arc`), phóng
  k, bóng ở đầu đầu nối bằng đoạn thẳng theo tiếp tuyến; `DetailLayout.Arcs` → `DetailRenderer` vẽ Arc. **Dim trục theo nhóm xiên**: trục thẳng cùng
  nhóm, song song, không song song cạnh vùng (≥ 2) → chuỗi vuông góc trục, ngoài bóng tên phía đầu có bóng, chữ xoay theo đường dim (`DimLine.TextRotation`).
  Trục song song cạnh vùng: như cũ.
- Chưa làm: tên bản vẽ dưới mặt bằng chưa chừa chỗ cho dim quạt (chỉ chuỗi song song phía dưới — `BottomReserve`); dim góc / bán kính trong trích đoạn.

## Ghi chú G5a — tường cong (chốt khi code, 27/10)

Nghiệm thu: F 444–453. Test `WallPathTests` (+ `GridHostsTests.Curved_Wall_Piece_Matches_Arc_Span`).

- **Dữ liệu**: tường giữ CUNG THẬT trong `Wall.Path[i].Bulge` (đoạn i → i + 1; tan(quét / 4), dương = ngược chiều kim, tâm bên trái đường vẽ). Không đổi
  cấu trúc → không tăng version; tường cũ (bulge 0) y hệt trước.
- **Hình học dùng chung** (`Walls/WallPath`): `Wall.Points` = đường đã chia dây cung võng ≤ 0,5 mm (`WallPath.Points`) → nối tường, cắt cửa, hatch, mặt
  cắt, 3D, phòng, sàn từ tường chạy ngay không viết lại. `SegmentSources` / `SegmentGroups` cho biết dây cung nào thuộc đoạn gốc nào.
- **Khối lượng** (`WallQuantities`): mỗi cung MỘT đoạn (`SegmentLengths`), L = góc quét × bán kính tại tim (công thức cung thật; bù đầu tường hở trên cung);
  trát mặt trái / phải = dài cung của TỪNG mặt × cao (`LeftFaceLength` / `RightFaceLength` — mặt ngoài cung dài hơn); tường thẳng vẫn L × cao như cũ.
- **Hợp lệ**: bán kính mép / nét trát phía trong cung phải > 0 ("Đoạn cong bán kính … quá nhỏ so với bề dày tường").
- **Cửa trên cung**: được (cửa vẫn nằm gọn trong MỘT đoạn gốc — nách ở hai đầu cung, `SegmentLimits` gộp theo cung); má cửa hướng tâm (tìm đúng dây cung
  của từng mép), ký hiệu cửa dựng trên dây cung nối hai má. Bộ giải đặt cửa thấy cửa khác ở mọi dây cung của cùng cung.
- **Lật / đảo chiều** (`WallTransform`): MIRROR đổi dấu bulge rồi đảo đường; `ReversePath` chuyển bulge sang đúng đoạn (đổi dấu).
- **Mặt cắt / mặt đứng**: khối dây cung mang khóa cung (`SectionSolid.Arc`, `Sequence`); mặt đứng gộp các dây cung liền nhau thành một hình (không vạch ở chỗ
  nối, lỗ mở trải nhiều dây cung liền lại). Dim chi tiết tự động bỏ qua dây cung. 3D: mỗi dây cung một lăng trụ.
- **Tag tường**: một tag mỗi cung, giữa khoảng tường liền dài nhất của cung, mã nguồn `<id>:a<đoạn>`.
- **Tạo tường cong**: `TPA_WALL_FROMCURVE` nhận polyline có cung, ARC, CIRCLE (đường tròn = tường kín 2 nửa vòng); `TPA_WALL_ASSIGN` nhận cung / đường
  tròn + **trục cung của lưới** — tách tại giao điểm (`AxisSplitter.SplitCurves`), nhịp cung gắn lưới (`GridHosts.Match` với điểm giữa).
- Chưa làm (G5b): vẽ tường cong bằng chuột (`TPA_WALL_DRAW` chỉ đoạn thẳng), grip giữa cung, dim tạm tường cong, nét mép vẽ bằng cung thật (giờ là
  polyline nhiều đỉnh), dầm cong, diện tích sàn / phòng theo cung thật.

## Ghi chú G5b — dầm cong, sàn / phòng cung thật, vẽ cung bằng chuột (chốt khi code, 27/10)

Nghiệm thu: F 454–465. Test `ArcFitTests`, `BeamCurveTests`, `SlabTests` / `RoomTests` (diện tích cung), `WallPathTests.Arc_Mid_Grip_…`.

- **Nhận lại cung thật** (`Geometry/ArcFit`): các dây cung liền nhau cùng một đường tròn (mọi điểm cách ≤ 0,6 mm, mỗi dây cung võng ≤ 1,2 mm, cùng chiều,
  ≥ 4 điểm, quét ≤ 270°) gộp thành một đoạn bulge. Đa giác chỉ có cạnh thẳng (kể cả chữ nhật — 4 góc cùng nằm trên một đường tròn nhưng dây cung võng
  lớn) giữ nguyên. Dùng để:
  - **vẽ**: nét mép / tim / trát tường, biên sàn, biên phòng (tô sáng), nét dầm cong, biên hatch → polyline có cung thật (`EntityFactory.CreateArcPolyline`,
    có cung thì Plinegen để nét đứt liền); đường chỉ có đoạn thẳng y như cũ;
  - **diện tích / chu vi sàn và phòng** (`SlabRules.Area / Perimeter`, `RoomRules.Area / Perimeter`): công thức đa giác + phần viên phân của cung →
    khớp tính tay (biên theo tường cong được chia dây cung — đa giác dây cung hụt ≈ 2/3 × võng × dài cung).
- **Dầm cong**: `Beam.Bulge` (trường mới có mặc định). `BeamRules`: `ArcOf`, `AxisLength` (góc quét × bán kính tại lệch tim), `AxisPoints`, `Middle`,
  `Outline` (dải cung, không lồi — mặt cắt / 3D / xem trước), `Pieces` (mỗi dây cung một tứ giác lồi — vật che khi trim dầm khác, thống kê), `Edges`
  (dây cung hai mép + hai nắp hướng tâm), `ClearLength` (tỷ lệ dây cung không nằm trong cột × dài cung thật).
  - Tạo: `TPA_BEAM_GRID` / từ khóa Trục — nhịp cung của lưới thành dầm cong (`GridSpan.Bulge`, gắn `host` như nhịp thẳng); `TPA_BEAM_DRAW` từ khóa
    **Cung**: bấm điểm cuối rồi bấm một điểm trên cung (rê thấy dầm cong).
  - MIRROR (bản vẽ hoặc file đối tác) đổi dấu bulge. Bảng nhỏ dầm: ô Dài vẫn là dây cung.
- **Vẽ tường cong bằng chuột** (`TPA_WALL_DRAW`, như PLINE): từ khóa **Cung** → điểm kế tiếp là cung TIẾP TUYẾN đoạn trước (đoạn đầu: hỏi điểm trên
  cung trước), **Qua** = cung qua 3 điểm, **Thẳng** về đoạn thẳng, **Đóng** ở chế độ cung khép bằng cung tiếp tuyến; hình xem trước chạy theo con trỏ.
- **Grip giữa cung** (`WallGripRules.ArcMids / MoveArcMid`, `WallGripOverrule.ArcGrip`): kéo điểm giữa → cung qua điểm thả, hai đầu đứng yên, cửa giữ chỗ
  thật; kéo về giữa dây cung → thành đoạn thẳng.
- Chưa làm (G7): dim tạm cho tường / dầm cong, grip giữa đoạn THẲNG để uốn thành cung, ô "Dài cung" trên bảng nhỏ dầm.

## Ghi chú G6 — cấu kiện đi theo lưới (chốt khi code, 27/10)

Nghiệm thu: F 466–475. Test `GridFollowTests`.

- **Core** `Grids/GridFollow.cs`: `GridFollowContext` (mỗi block lưới: lưới CŨ của block + cùng gốc / góc với lưới chung MỚI); `GridFollow.Column / Beam / Wall`
  → `None` / `Move` / `Detach`, sửa thẳng cấu kiện truyền vào (module chạy trên bản sao để đếm).
  - Cột: kiểm tâm cột = nút cũ + du / dv (≤ 1 mm) → tâm mới = nút mới + du / dv theo phương MỚI của hai trục; góc cột xoay thêm đúng góc trục U đã xoay (giữ cả xoay
    tay). Dời tay nhưng còn sát nút (≤ max(600, 1,5 × cạnh)) → gắn lại vào nút đó rồi đi theo; xa hơn → bỏ gắn.
  - Dầm: kiểm hai đầu = hai nút cũ → hai nút mới, giữ lệch tim; trục cung → bulge theo đoạn cung giữa hai nút mới; tên "B/1-2" vẫn là tên tự đặt → đổi theo
    tên trục mới. Không khớp → gắn lại nếu hai đầu vẫn trùng một nhịp, không thì bỏ gắn.
  - Tường (2 đỉnh — Áp tường lên lưới): như dầm; cửa ở nửa đầu giữ khoảng cách tới đầu tường, nửa sau giữ khoảng cách tới cuối. Tường mới không hợp lệ (cửa
    không vừa) → không dời, vẫn gắn, báo dòng lệnh.
  - Mất trục / hai trục không còn cắt nhau → giữ chỗ, bỏ gắn, báo danh sách. Chưa gắn → không bao giờ dời.
- **Bật / tắt**: `GridSystem.FollowComponents` (JSON `follow`, mặc định bật, bản vẽ cũ đọc ra bật) — ô "Cột / dầm / tường gắn lưới đi theo khi sửa lưới" ở bảng lưới.
- **Cad** `Grids/GridFollowers` (danh bạ `IGridFollower`: `Count` trên bản sao, `Apply` vẽ lại). Module Tường (`WallGridFollower` → vẽ lại + tự trim) và Cấu kiện
  (`ComponentGridFollower` → cột vẽ lại, dầm trim lại) đăng ký ở `Initialize`.
- **Lệnh**: mọi lệnh lưu lưới chung (`ProjectCommands.SaveSharedGrid` — bảng lưới, mini panel trục, grip trục, vẽ trục, Nét CAD → trục) đếm trước, có cấu kiện sẽ
  dời → dòng lệnh "Cấu kiện gắn lưới sẽ đi theo: 12 cột, 8 dầm, 6 tường [Dời theo / Bỏ qua lần này]" (Enter = dời; ESC = bỏ qua lần này, lưới vẫn lưu); dời SAU
  khi ghi lưới, cùng lệnh → một lần U trả lại cả lưới + cấu kiện. Đoạn thò của Dim tự động (`SetSharedGrid`) không dời gì nên không hỏi.
- Chưa làm (G7): sàn / phòng đi theo (biên lưu toạ độ — chọn lại vùng), dầm vẽ tự do không qua nút / tường nhiều đoạn chưa gắn được.

## Ghi chú G7 — hoàn thiện (chốt khi code, 27/10)

> Sau G7 (27/10, ADR-0012): mỗi trục là một block `TPA_TRUC_…` riêng, block lưới thành neo — xem spec interop "Ghi chú I9".

Nghiệm thu: F 476–481. Test `GridFinishTests`. Hướng dẫn người dùng: `docs/user-guide/luoi-truc-v2.md`.

- **Mặt cắt dọc trục** (`SectionRules.AlongAxis`, `AxisTitle`): `TPA_SECTION_VIEW` từ khóa **Trục** → bấm sát trục (≤ 2000 mm, mọi block lưới) → đường cắt = cả
  trục thẳng (gồm đoạn thò, theo chiều trục) → bấm phía nhìn; ký hiệu gợi ý = tên trục (nếu chưa dùng), tên khung "MẶT CẮT DỌC TRỤC B" (`SectionView.Title`).
  Trục cung → báo, không tạo.
- **Mẫu lưới cá nhân** (`PersonalGridLibrary`, `GridTemplate.IsPersonal`): file `%AppData%\TPArch\Grids\grid-templates.json` (UI `FileGridTemplateStore` qua
  `IGridTemplateStore`); bảng lưới: ô tên + **Lưu mẫu** (cùng tên → thay, không phân biệt hoa thường), **Xóa mẫu** (chỉ mẫu ★); danh sách = mẫu có sẵn + mẫu ★.
  File hỏng → coi như trống.
- **Bảng nhỏ dầm**: ô Dài của dầm cong = dài cung tại lệch tim; gõ số → giữ góc quét + điểm đầu, đổi bán kính (`BeamRules.SetAxisLength`).
- **Tên bản vẽ dưới mặt bằng** chừa cả dim quạt / cung (`AnnotationRules.BottomReserve(chains, fans, …)`: điểm thấp nhất của cung dim góc / đường dim bán kính +
  một cỡ chữ).
- Còn lại (sau bản 1, không chặn): dim tạm gõ số cho tường / dầm cong và khi vẽ trục, mini panel chế độ vẽ trục, grip uốn đoạn thẳng thành cung, sàn / phòng đi
  theo lưới, dim góc / bán kính trong trích đoạn.

## Ghi chú G8 — thêm hệ trục từ nét CAD vào lưới đang có (người dùng yêu cầu 27/10, kèm ảnh)

Người dùng gửi ảnh: bản vẽ đã có lưới tool vẽ, bên cạnh là một hệ trục xiên vẽ bằng nét CAD → muốn "quét thêm" hệ đó vào lưới đã có, không thay lưới.
Nghiệm thu: F 495–500. Test `GridCurveMergeTests`.

- Core `GridCurves.Merge(shared, placement, curves, tol)` → `GridCurveMerge` (System, Added, Skipped, NewIds): nét trùng một trục đã có (`GridCurves.Covers`:
  đường thẳng cùng phương, hai đầu cách đường ≤ `LintNearCoincident` = 50 mm; cung cùng tâm + bán kính) hoặc trùng nét khác → bỏ qua; nét còn lại gợi ý nhóm
  như Nét CAD → trục, đổi về toạ độ của chỗ đặt (`PlacedGrid.FromWorld` với gốc + góc của chỗ đặt) → hệ trục mới nằm đúng chỗ nét; thêm vào CUỐI danh sách.
  Nhóm mới chỉ kéo dài tới nhau (`Crosses` trong nhóm mới), không cắt nhóm cũ. Tên đánh tiếp: số → số lớn nhất + 1, chữ → chữ lớn nhất + 1, trục lẻ → "X<n>" chưa dùng.
- Bảng lưới: nút **＋ Thêm từ nét CAD…** (chỉ khi bản vẽ đã có lưới) → bảng tạm đóng (giữ phần đang sửa, kể cả dòng gõ dở) → chọn nét → bảng mở lại, ghi
  chú đầu bảng báo số trục thêm / nét bỏ qua, dòng mới chọn sẵn → nút xanh = lưu như mọi lần sửa lưới (mọi chỗ đặt cập nhật, cấu kiện đi theo G6). Sau khi lưu
  hỏi xóa nét gốc (mặc định Không).
- `TPA_GRID_FROM_CURVES` (nút Nét CAD → trục…): bản vẽ đã có lưới → hỏi `[Thêm vào lưới / Thay lưới]`, Enter = Thêm (trước G8: chỉ có thay).
- Nhiều chỗ đặt lưới (nhiều tầng): hệ trục mới tính theo chỗ đặt gần tâm các nét nhất (khung bao trục), các chỗ đặt khác nhận cùng lưới chung.
- Sửa giao diện bảng lưới theo ảnh (27/10): ô "Các trục xếp sang PHẢI…" xuống dòng (trước bị cắt chữ); nút thêm dòng 2 cột (trước "+ Song song" bị cắt);
  cột trái 290, cột giữa 340, bảng mặc định 1180 × 720; hộp Kiểm tra lưới trống có dòng nhắc; hàng Đoạn thò / bóng / đi theo tự xuống dòng khi bảng hẹp.

## Ghi chú giao diện bảng lưới (làm lại 29/10)

- Bảng `TPArch.UI.Grids.GridDialog` theo mẫu "bảng giữa màn hình" (AGENTS.md mục 19), chi tiết ở spec `README.md` mục "Giao diện làm lại". Nút OK cũ màu xanh
  ("Cập nhật lưới") → nút chính cam có icon Lưu; "Lưu mẫu" không còn bắt gõ tên (Core `PersonalGridLibrary.SuggestName`, test `GridFinishTests`).
- Ảnh nhỏ tab Trục & Cos: `GridPreview.RenderThumbnail` (không dim, bóng to). Ảnh trong bảng giữ nguyên (`GridPreview.Render`).

## Ghi chú ký hiệu bóng trục (09/11, ADR-0020)

Bóng trục theo quy chuẩn ký hiệu hướng nhìn: block riêng 1:1 mm giấy, Scale = tỷ lệ bản vẽ — vòng đậm Ø7 (layer chữ), vòng mảnh Ø8 + 4 vạch tới R5 (layer ký hiệu),
chữ 3,5 Arial 0,8 căn Middle (1/100: Ø700 / Ø800 / R500 / chữ 350). Nét trục dừng ở đầu vạch (`GridRenderer.BubbleRadius` = 5 mm × tỷ lệ). Một vạch trùng phương trục
(trục xiên / lưới xoay: bóng xoay ≤ 45°). Chi tiết đối tác: spec interop "Ghi chú bóng trục block riêng".

## Gióng đầu trục + dời lưới tự do (người dùng chốt 26/11, hỏi từng câu)

Người dùng: "tôi muốn ở bất cứ trường hợp nào thì hệ lưới cột được vẽ ra đều có thể move tự do được, tool sẽ tự động lưu thông tin để BIM, và người dùng có thể chọn vào
đầu trục để kéo được trục, các trục cùng phía sẽ gióng chạy theo, có thêm nút kiểm để lựa chọn chỉ có đầu trục đó kéo, có nét đứt ảo thể hiện đường gióng, giống trong
revit"; trước đó: "điểm đặt của hệ trục cột sẽ là giao điểm của trục đầu tiên ví dụ 1-A".

1. **Dời NGUYÊN hệ trục** (MOVE / ROTATE block nhóm Hệ trục, quét chọn mọi trục, Ctrl+A) → CHỈ lưới dời, tường / cột / dầm đứng yên (như Revit, AGENTS.md mục 29).
   Chỗ đặt lưới mới ghi vào dữ liệu (BIM), khung nhìn / bộ triển khai vẽ lại theo.
2. **Kéo grip đầu trục** → các trục song song (cung: cùng tâm) có đầu CÙNG PHÍA đang thẳng hàng với đầu đang kéo chạy theo về đường gióng mới; trục đã lệch trước đó đứng yên.
3. **Khóa từng đầu như Revit**: mỗi đầu trục có khóa gióng lưu trong bản vẽ (`GridAxisDef.StartFree / EndFree`, mặc định khóa). Mini panel trục: hàng "Khóa gióng" với hai
   ô "Đầu" / "Cuối" — bỏ chọn = đầu đó kéo riêng và không bị đầu khác kéo theo.
4. **Nét đứt ảo** (màu hình tạm, nét gạch theo cỡ màn hình) nối các đầu đang gióng: hiện khi chọn một trục và trong lúc kéo; bỏ chọn / bắt đầu lệnh khác là tắt.
5. **Lưới trong block tầng đang đóng**: chọn block Hệ trục → grip thân + hai đầu của mọi trục hiện ngay trên block, kéo là sửa thẳng trong block (không phải "Sửa" / "Lưu");
   grip điểm chèn (nút 1-A) vẫn để dời cả lưới. Bấm trúng trục nào → mini panel của trục đó.

Kỹ thuật (đã code 26/11):
- Điểm đặt = `PlacedGrid.FirstNode()` (giao trục đầu nhóm thứ nhất × trục đầu nhóm cắt nó, vd. 1-A; dùng chung với gốc block nhóm `GroupBlockOrigin.Of`). Block neo
  `TPA_LUOI_` đặt tại đó, xoay theo góc lưới; tư thế lúc ghi ở `PlacedGrid.AnchorPose` [x, y, góc] → `GridReader` đo độ dời của neo so với tư thế này (bản vẽ cũ không có
  trường → neo ở gốc toạ độ như trước).
- Lỗi gốc "MOVE tự do làm mất hệ trục": Ctrl+A → MOVE dời cả neo lẫn trục; đồng bộ cộng độ dời HAI lần (neo + trục) → lưới văng xa gấp đôi, ngoài màn hình. Nay
  `GridAxisEditSync.Observe` so trục với chỗ đặt lúc ghi (`GridReader.TryReadStored`). Block nhóm Hệ trục bị MOVE trước đây không được nhận (dữ liệu vẫn ở chỗ cũ; lệnh tool
  mở block tầng làm lưới "nhảy" về chỗ cũ) → `GroupGridMoveSync`: vẽ lại lưới trong định nghĩa ở chỗ mới, gốc block = nút 1-A mới, bản chèn gốc về đúng gốc. Bản chèn gốc
  mang extension dictionary rỗng (`GroupBlockSpaces.MarkSource`, khi đóng block / ⟳) để bộ theo dõi sửa nhận MOVE. Từ 25/12 nhận cả xoay, lật, phóng, EXPLODE, cắt dán — xem mục cuối.
- Core `GridEndAlignment` (`Aligned`, `MoveEnd`, `Guide(s)`, `SetFree`) — test `GridEndAlignmentTests`. Trục quạt (không song song, không cùng tâm) không gióng.
- Dữ liệu `tpa.grid` lên v3 (đổi nghĩa vị trí neo): bản tool cũ gặp lưới v3 bỏ qua thay vì vẽ lệch; v2 → v3 giữ nguyên. Khóa gióng (`startFree` / `endFree`) là trường
  thêm có mặc định. Biết trước: Ctrl+A → MOVE cũng dời bản chèn block Tường / Vật dụng nhưng chưa có bộ nhận (như trước 26/11) — cần người dùng chốt; block đóng trước 26/11
  cần ⟳ một lần để MOVE block Hệ trục được nhận + có grip trục.
## Ghi chú lưới chồng (ảnh 23/11 — chọn một trục ra "Block Reference (16)")

- Gốc: bộ đồng bộ trục (`GridAxisEditSync` → Core `GridAxisSync`) coi block trục mà neo KHÔNG giữ là bản chép của người dùng; bản chép nằm ĐÈ ĐÚNG CHỖ (phép đồng nhất)
  của mọi trục bị hiểu là "chép cả lưới" → tạo một chỗ đặt lưới mới tại đúng chỗ đó. `GridRenderer` chỉ dọn bóng thừa, không dọn block trục thừa → mỗi lần như vậy
  lưới chồng thêm một lớp (mỗi lớp mã BIM khác → tên block khác, Properties hiện `*VARIES*`).
- Sửa: Core `GridAxisSync` bỏ bản chép đồng nhất (`StackedCopiesRemoved`, không thành chỗ đặt / trục mới; bản chép ở chỗ khác vẫn như cũ); Core `GridStacking`
  (`SamePlace` = cùng gốc ≤ 1 mm, cùng góc, cùng tỷ lệ riêng; `Clusters`; `Keeper`) — KHÔNG bao giờ tạo chỗ đặt mới đè lên chỗ đặt có sẵn (`GridAxisEditSync.Apply`,
  `GridPartnerApplier`). `GridRenderer.SweepStackedAxes`: vẽ lại một chỗ đặt xóa block trục cùng mã nằm đè đúng chỗ block trục đang giữ.
- Dọn file đã hỏng: đầu ⟳ (`ViewUpdater.UpdateAll` → `GridSync.RemoveStacked`) gộp chỗ đặt chồng nhau trong cùng không gian — giữ chỗ đặt khung mặt bằng trỏ tới → bộ dim /
  tag / block nhóm trỏ tới → cũ nhất; trỏ khung mặt bằng / bộ dim / bộ tag / block nhóm sang chỗ giữ lại (bộ dim / tag thứ hai cùng loại bỏ đi), xóa neo + trục + bóng
  thừa (`GridRenderer.EraseStacked`, không đụng block chỗ giữ lại đang giữ), vẽ lại chỗ giữ lại. Cụm có tên trục sửa chưa quét → giữ + báo. F 910–912.

## Nét trục = pline, block trục đặt tại 1-A (người dùng 27/11)

Người dùng: "chuyển nét trục thành pline … tọa độ điểm đặt lưới là giao giữa trục 1 và A".

- Nét trục + đường gãy trong block `TPA_TRUC_` (và hình chép `GridRenderer.DrawPlain`) = MỘT Polyline mỗi nét (Core `CurveBulges.Of`: thẳng 2 đỉnh; cung bulge
  tan(quét / 4); tròn trọn vòng = 2 nửa cung khép kín; `Plinegen` bật).
- Mọi block trục đặt tại `PlacedGrid.FirstNode()` (nút 1-A, cùng điểm với block neo), xoay theo góc lưới; nội dung block ở toạ độ lưới tính từ nút đó. Dời / xoay
  trục vẫn đo bằng vân tay (`BimPose`), không dựa vào điểm chèn → bản vẽ cũ đổi khi ⟳ / vẽ lại lưới. F 1068–1070.
- Tên block trục / bóng / lưới theo mã dự án: ADR-0023 (người dùng chốt 27/11).

## Trục = Polyline, không còn block (người dùng chốt 27/11, hỏi từng câu — thay phần "mỗi trục một block" của ADR-0012)

Người dùng (ảnh BEDIT `20_TRUC_B_…`): "trục này hoàn toàn là pline không còn là block nữa".

1. **Grip của tool như hiện nay**: chọn trục (Polyline) → 3 grip thân + 2 đầu, gióng đầu trục như Revit, nét đứt gióng, Khóa gióng. Người không cài TP-Arch thấy grip
   Polyline thường; tool đọc lại khi mở file.
2. **Bóng trục vẫn là block** có thuộc tính TEN (ADR-0020) — chỉ nét trục thành Polyline.
3. **Sửa thành hình không phải trục** (gãy khúc, lệch hướng): nét GIỮ đúng hình người sửa (⟳ không vẽ thẳng lại) và vẫn mang dữ liệu BIM; số liệu lưới lấy theo HAI
   ĐẦU nét (chiếu lên phương trục: dời song song → dời trục, dọc → dài / ngắn); tab Thay đổi ghi "trục có hình sửa tay", Áp = vẽ thẳng lại theo lưới.
4. (Tự chọn) Bản vẽ cũ: block trục tự chuyển thành Polyline ở lần vẽ lại lưới đầu (⟳ / sửa lưới).

Kỹ thuật (đã code 27/11, ADR-0024): Core `GridAxisPolyline` (Read / Rigid / Follow / Describe / Parse) + `GridAxisSync.ApplyEnds` (test `GridAxisPolylineTests`); Cad
`GridAxisCarrier` (XData `TPA_TRUC`, đường gãy `TPA_TRUC_GAY` + mã lưới), `GridRenderer.RenderAxes` (Polyline giữ handle; `Hand` giữ hình, đi theo lưới khi tool đổi);
đồng bộ `GridAxisEditSync` (`DescribeLine`, `CopyMap`, `MarkHandShapes`, `ReleaseHand`). Thử F 1075–1080.

## Khóa gióng lại + bóng trục theo phía (người dùng 06/12, ảnh mini panel trục A)

Người dùng: "xử lí trường hợp khi trước đó bỏ khóa gióng trục nhưng bây giờ muốn gióng trục này lại và khóa gióng lại"; "nâng cấp việc tắt bóng trục … tắt cùng lúc các
bóng cùng hướng, đưa việc tắt bóng trục cùng lúc thành mặc định, còn việc tắt bóng từng trục thành lựa chọn riêng cho từng trục". AI tự chọn phần dưới (không hỏi — nâng cấp
chức năng đã có, hướng đã rõ); người dùng thử rồi chỉnh.

1. **Khóa gióng lại = về hàng**: tick lại "Đầu" / "Cuối" ở Khóa gióng → đầu đó về đường gióng GẦN NHẤT của các đầu cùng phía còn khóa (trục song song / cung cùng tâm), rồi
   khóa. Cả hàng đang tự động → đầu này cũng về tự động (đổi lưới vẫn thẳng hàng); hàng đặt tay → đặt tay đúng đường gióng. Đã thẳng hàng / không còn hàng khóa nào → giữ chỗ.
   Core `GridEndAlignment.SetFree` → `Realign`.
2. **Bóng theo phía là mặc định**: hàng "Bóng" ở lớp ngoài mini panel trục có hai ô theo phía trên màn hình ("Trên / Dưới", "Trái / Phải"; cung lớn hai đầu cùng phía →
   "Đầu / Cuối"). Bỏ tick = tắt bóng phía đó ở MỌI trục cùng phía — trục song song / trục lẻ có đầu cùng hướng ra ngoài; nhóm quạt / cung đồng tâm = cùng nhóm + cùng đầu
   (đầu các cung lệch góc nhau vì đoạn thò đo theo chiều dài). Luật lưu trong lưới (`GridSystem.BubbleSides`, trường thêm có mặc định) → trục thêm sau / trục quét nhập cùng
   phía cũng theo; lưới xoay khi đặt → luật xoay theo (`PlacedGrid.Map`).
3. **Riêng từng trục** (▸ Nâng cao, nút gạt **Cùng phía | Riêng**, như Đồng bộ | Riêng — AGENTS mục 31): Riêng giữ đúng hai đầu đang hiện rồi bật / tắt chỉ trục này
   (`GridAxisDef.Bubble`); trục Riêng không theo phía khi trục khác bật / tắt; về Cùng phía = bỏ bóng riêng. Ô cũ "Bóng hai đầu" (panel) + ô chọn "Bóng trục" bỏ (một chức năng
   một chỗ). Ô "Bóng tên hai đầu" của Bảng đầy đủ vẫn còn: đổi ô đó = đặt lại mọi luật phía (trục Riêng giữ).
4. Thứ tự quyết định: bóng riêng → luật phía → mặc định (quạt: đầu ngoài; còn lại "Bóng tên hai đầu"). Core `GridBubbles` (test `GridBubblesTests`). F 1424–1428.

## Lưới sửa tự do mọi cách (người dùng chốt 24/12, AGENTS mục 29, 37 — làm 25/12)

Người dùng: "mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách, tool không chặn, không hoàn lại". Luật chung: **hình ngay sau lệnh AutoCAD = hình sau khi tool làm xong = hình sau lần tool vẽ
lại kế tiếp**. Tool chỉ đọc số liệu lưới từ hình đó. Phần dưới bổ sung cho "Trục = Polyline" (27/11), không đổi các câu đã chốt ở đó.

| Người dùng làm | Tool hiểu |
| --- | --- |
| Dời / xoay cả lưới | Chỗ đặt mới; tường, cột đứng yên (26/11) |
| Lật / phóng cả lưới | Lưới lật / phóng thật: khoảng trục, đoạn thò, bóng theo tỷ lệ mới; chữ bóng luôn đọc xuôi. Bản vẽ chỉ có lưới đó → đổi lưới chung; còn lưới Đồng bộ khác → lưới này thành Riêng. Cấu kiện không chạy theo |
| Dời / xoay / lật / phóng một trục | Trục đó đổi khoảng cách, đoạn thò; lệch hẳn hướng → giữ hình sửa tay (27/11 câu 3) |
| Kéo, cắt một đầu trục bằng lệnh AutoCAD (STRETCH, TRIM, EXTEND, LENGTHEN…) | Chỉ đầu đó; các đầu thẳng hàng khác đứng yên. Tay nắm đầu trục của tool thì gióng như cũ (26/11) |
| Dời / xoay / phóng một bóng | Bóng nằm đúng chỗ, cỡ, góc vừa đặt; trục dời thì bóng đi theo, giữ độ lệch đó |
| Xóa một bóng | Đầu đó không có bóng ở chỗ đặt này cho tới khi bật lại trên bảng nhỏ. OOPS → về |
| Xóa trục, xóa cả lưới; OOPS | Mất cả bóng, đường gãy của nó; OOPS trả đủ, đúng tên, đúng mã BIM |
| Đổi màu, layer nét / bóng | Giữ, kể cả khi trục đổi chỗ hay đổi đoạn thò |
| COPY / dán | Chép cả lưới → chỗ đặt mới dùng chính nét, bóng vừa chép. Chép một trục → trục mới. Chép riêng bóng → block thường. Dán từ bản vẽ có lưới khác → lưới Riêng |
| EXPLODE nét, JOIN vào nét khác | Thành nét thường, bóng ở lại chỗ cũ |
| **Cắt khúc** (BREAK, TRIM khoét giữa) | Vẫn là MỘT trục: các khúc cùng tên, dời cùng nhau, bảng nhỏ và nút xóa tính cả trục; bóng đứng yên. Chọn trục thấy thêm tay nắm ở chỗ cắt. Xóa khúc ngoài cùng → trục ngắn lại, bóng về đầu còn lại; OOPS trả về. JOIN liền lại → một nét |
| Sửa **đường gãy** nối đầu trục với bóng (lưới khít) | Giữ hình vừa sửa; trục đổi chỗ, xoay, đổi tỷ lệ thì đường gãy đi theo đầu trục cả hình đó. Xóa → không hiện lại, OOPS → về. Phóng cả lưới to ra: bóng, đường gãy vừa phóng ở nguyên dù trục đã xa nhau |
| **Khối "Hệ trục" đang đóng** (ADR-0022): dời, xoay, lật, phóng, cắt dán, EXPLODE, xóa | Như với lưới rời. Phép vừa làm được chuyển vào nội dung khối, bản chèn về tư thế thẳng, màn hình không đổi; bản chép khác của khối đứng yên. EXPLODE → món ở Model là lưới thật, khối cũ thành block thường |
| Phóng khối hai chiều khác nhau | Giữ hình, số liệu lưới giữ như cũ, báo một dòng (chỉ lần đầu) |
| Layer lưới / ký hiệu đang khóa | Tool vẫn đưa bóng, đường gãy theo trục, không mở khóa layer |

Tên trục: chép ra trùng tên → tự đặt tên kế; người dùng gõ tên trùng vào bóng → báo, giữ chữ đang gõ (02/12).

Kỹ thuật:
- Core: `PlanarMap` (dời / xoay / lật / phóng đều), `PlacedGrid.Transform`, `GridReshape` (lật, phóng cả lưới), `GridAxisLine` (nét trên bản vẽ → trục), `GridLineEdits`, `GridAxisPieces` (khúc, tay
  nắm ở chỗ cắt), `GridBubblePose` (chỗ tool đặt đầu trục + bóng ↔ chỗ người dùng để; đường gãy đi theo đúng phép đó), `GridLeaders` (đường gãy của đầu nào, còn nối tới bóng không), `GridAxisSync` viết lại theo các kiểu trên. `GridAxisRef.Pieces`, `GridBubbleRef.Tool / Layer / Named` là trường thêm có
  mặc định, không tăng phiên bản dữ liệu. `GridAxisRef.Leaders` ghi đủ hai đầu trục (0 = người dùng đã xóa, −1 = không có); bản vẽ cũ chỉ ghi đường đang có → đọc theo hình.
- Cad: `GridAxisParts` (đồ của một trục), `GridRenderer.Axes` (vẽ lại tại chỗ, chỉ đụng phần lưới đổi), `GridAxisCarrier` (dấu trên nét, khúc, đường gãy), `GridBlockContent` + `GroupBlockInserts` (khối đang
  đóng), `EntityOpening.ForWriting` (mở ghi cả khi layer khóa).
- Module: `GridScene` (đọc bản vẽ một lần), `GridAxisObserver` (cái gì vừa đổi), `GridAxisEditSync` (áp), `GroupGridMoveSync` (khối đang đóng, chạy trước).
- `EditSync` nhớ lệnh vừa chạy và món tool tự xóa theo người dùng → phân biệt ERASE với EXPLODE / JOIN, OOPS lấy lại đúng món cũ.
- Ô chữ trong bóng vẫn khóa vị trí (`LockPositionInBlock`): chữ nằm giữa vòng tròn, dời chữ = dời bóng.

Biết trước: neo lưới bị dời MỘT MÌNH (chọn đúng block rỗng ở nút 1-A) vẫn theo đường cũ (`GridSync.Sync`). Khối Tường / Vật dụng đang đóng: spec `room-deploy.md` mục
"Sửa khối tầng đang đóng" (26/12). Đối tác sửa file rồi quét: khúc của trục bị cắt chưa có dòng
riêng ở tab Thay đổi. Thử: F 2236–2244; robot `tu-do-luoi` … `-10`.
