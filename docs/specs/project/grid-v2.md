# Lưới trục v2 — trục xiên, cung tròn, mặt bằng tự do (G1–G7)

Trạng thái: **đã duyệt hướng 23/10, chưa code**. Bản gốc: tài liệu "TP-Arch — Kế hoạch nâng cấp lưới trục" (21/10, tài khoản cũ);
file này là bản đã chỉnh theo nhận xét 23/10.

## Quyết định đã chốt (23/10)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Cách tổ chức | **Trục tự do** như Revit, dãy trục do tool suy ra (không lưu "khối"); **giữ cách nhập nhanh** "3x3600 4500", "6x15°" — đó là lệnh sinh nhiều trục một lần |
| 2 | Tên trục lưới quạt | Hướng tâm **1, 2, 3**; cung **A, B, C** (như lưới thường). Trục phụ: **"2a"** (mặc định, chưa hỏi — đổi được trong `naming.json`) |
| 3 | Thứ tự với kế hoạch chính | **Làm hết G1–G7** rồi mới R6c, R7. Điều kiện trước G1: build + thử xong R6b (G1 sửa lại `Annotations`) |
| 4 | Cấu kiện đi theo lưới (G6) | **Bật mặc định** — có bảo vệ ở mục G6 |

## Mục tiêu

Vẽ trục tự do, tool tự hiểu lưới: tự nhóm trục song song / cùng tâm / hướng tâm thành dãy để sửa số bằng bảng, đặt tên nối tiếp;
cột / dầm / tường / dim / mặt cắt đọc theo. Mọi phần đọc lưới qua **một** bộ tính chung `GridLayout` ở Core.

Dạng mặt bằng phải vẽ được: chữ nhật, lưới xoay cả khối (đã có); trục xiên lẻ, bình hành (75°, 60°), nhiều khối lệch góc (chữ L cánh
30°, chữ V, nhà góc phố), quạt / tròn, trục cung lẻ (mới).

Nghiệm thu chung:
- Dựng mọi dạng trên trong 2 phút; sửa bằng bảng hoặc kéo trên bản vẽ.
- Cột hút đúng mọi giao điểm, dầm đúng mọi nhịp; mặt cắt / dim / trích đoạn đúng với trục xiên và cong.
- Bản vẽ cũ mở ra y hệt, sửa được bằng giao diện mới.

## Hiện trạng (đo 23/10)

- `AxisGrid` (`src/Core/TPArch.Core/Grids/AxisGrid.cs`, `tpa.grid` v1): trục dọc + trục ngang theo khoảng cách, một góc chung, đoạn thò chung.
- **95 chỗ dùng `AxisGrid` / `GridGeometry` trong 26 file** (Core: Columns, Beams, ProjectViews, DetailViews, SectionViews, Annotations,
  ScenarioViews, ProjectModel; Cad: GridRenderer; module Project: 10 file service / lệnh; Walls: `WallCommands.Plan`; UI: GridDialog, GridPreview).
- Lưới chung lưu trong `ProjectModel.Grid` → đổi kiểu lưới = đổi cấu trúc dữ liệu **dự án**, không chỉ `tpa.grid`.
- Tường chưa cho cung: `WallValidator` từ chối bulge ≠ 0. Dầm chỉ đoạn thẳng. `RegionFinder` chỉ đoạn thẳng.

## Dữ liệu (`GridSystem`, `tpa.grid` v2)

- Lưới = danh sách trục. Trục = `id` (GUID, đổi tên không mất liên kết), `name`, `kind` `line` (x1, y1, x2, y2) | `arc` (cx, cy, r, a0, a1),
  toạ độ lưới (gốc + góc vẫn ở từng block lưới như hiện nay).
- Mỗi đầu trục: `auto` (tới giao điểm ngoài cùng + đoạn thò) | `manual` (grip). Bóng tên: hai đầu / đầu / cuối / không.
- Dãy trục **không lưu**, tính lại mỗi lần đọc (mục Hình học, bước 4).

```json
{ "axes": [
    { "id": "7c1e…", "name": "1", "kind": "line", "x1": 0, "y1": -1500, "x2": 0, "y2": 10500 },
    { "id": "a90b…", "name": "A", "kind": "line", "x1": -1500, "y1": 0, "x2": 12300, "y2": 0,
      "startMode": "auto", "endMode": "manual", "bubble": "start" },
    { "id": "3f52…", "name": "C1", "kind": "arc", "cx": 10800, "cy": 9000, "r": 6000, "a0": 0, "a1": 90 } ],
  "overhang": 1500, "bubbleBothEnds": true }
```

**Migration (quy tắc 6)** — hai chỗ, mỗi chỗ có test:
1. `tpa.grid` v1 → v2: mỗi trục dọc / ngang thành trục thẳng, đầu `auto`.
2. `ProjectModel` tăng `schemaVersion`: `Grid` (`AxisGrid`) → `GridSystem`.

Test so hình: đường trục, bóng tên, giao điểm của v1 và v2 trùng nhau (≤ 0,01 mm). Chỉ ghi v2 khi người dùng lưu lưới.

Sai số dùng chung, KHÔNG viết số trong code: song song ≤ 0,01°, gộp nút ≤ 1 mm, chia dây cung ≤ 2 mm → `standards/project-defaults.json`
mục `grid` (hoặc hằng mới trong `Tolerance` nếu là sai số hình học thuần).

## Hình học lõi (Core, mỗi mục có test)

`GridLayout.Compute(GridSystem)` → trục đã cắt độ dài, nút, nhịp, bóng tên, khung bao. Mọi nơi khác chỉ đọc kết quả này.

1. `Curve2` (dùng chung cho trục, tường cong, dầm cong): thẳng | cung; điểm theo tham số, tiếp tuyến, độ dài, điểm gần nhất, offset,
   chia dây cung, khung bao.
2. Giao điểm thẳng × thẳng, thẳng × cung, cung × cung (0–2 điểm).
3. Đầu `auto`: kéo tới giao điểm ngoài cùng với các trục **thật sự cắt trong phạm vi vẽ** (cánh A không xuyên cánh B), + đoạn thò.
4. **Tự nhóm dãy**: thẳng song song → theo khoảng cách vuông góc; cung cùng tâm → theo bán kính; thẳng qua một điểm → theo góc.
   **Tách dãy**: hai trục song song mà đoạn chiếu lên phương trục KHÔNG chồng nhau → hai dãy khác nhau (hai cánh nhà cùng phương
   không bị gộp; sửa khoảng ở cánh này không dịch cánh kia). Mỗi dãy: khoảng giữa trục, quy tắc tên (1, 2, 3 / A, B, C) để gợi ý tên.
5. Nút = giao điểm nằm trong độ dài cả hai trục, gộp nút trùng; tên "B-3" + mã + hướng hai trục (xoay cột).
6. Nhịp = đoạn trục giữa hai nút liền kề (thẳng hoặc cung).
7. Bóng tên lùi theo tiếp tuyến tại đầu trục; chồng nhau → đẩy ra (đường gãy ngắn) hoặc báo.
8. Khung bao xoay theo dãy dài nhất; ô đầu = chỗ đặt cos sàn.

Bộ test hình mẫu: chữ nhật cũ (so v1), bình hành 75°, chữ L cánh 30°, **hai cánh cùng phương lệch nhau (tách dãy)**, quạt 90° × 3 cung,
tròn 360°, trục lẻ cắt chéo, cung cắt cung.

## Giao diện

Giữ nguyên nguyên tắc: bảng giữa màn hình cho nhiều số, mini panel + grip cho sửa nhanh.

1. **Bảng lưới v2** (`TPA_GRID_FORM`): trái = **danh sách dãy suy ra** + trục lẻ ("Dãy 1–5 · song song", "Dãy A–D · xiên 75°",
   "Cung A–C · tâm …", "Trục X1"); nút **+ Dãy song song / + Dãy quạt / + Trục lẻ** = sinh trục bằng cách gõ nhanh ("3x3600 4500",
   "6x15°", góc, gốc / tâm). Giữa = thông số mục đang chọn; sửa một khoảng = dịch mọi trục phía sau **trong dãy đó**. Phải = xem trước
   có nút; bấm trục trên hình = chọn dòng.
2. **Mẫu nhanh**: chữ nhật · bình hành · chữ L cánh xoay · chữ V · quạt 90° · tròn · chữ nhật + góc bo cung; lưu mẫu cá nhân
   `%AppData%\TPArch\Grids`.
3. **Vẽ trục trên bản vẽ** (`TPA_GRID_AXIS`): mini panel Đường / Cung / Song song cách / Vuông góc; hút trục và nút; dim tạm gõ khoảng
   cách; tên tự gợi ý (trục phụ giữa 2 và 3 → "2a").
4. **Bấm một trục**: mini panel tên, khoảng tới trục trước (hoặc bước góc / bán kính), bóng tên, độ dài auto / tay, xóa. Grip: kéo thân =
   đổi khoảng (trục sau trong dãy dịch theo), kéo đầu = độ dài tay.
5. **Nét CAD → trục** (`TPA_GRID_FROM_CURVES`): line / arc / pline → trục lẻ; tool tự nhận dãy.

Mọi thay đổi qua lệnh (một bước UNDO), rồi cập nhật mọi block lưới của mọi tầng như hiện nay.

## Ảnh hưởng tới các phần khác

| Phần | Thay đổi | Bước |
| --- | --- | --- |
| Block lưới + xem trước | line + arc, bóng tên theo tiếp tuyến | G1, G4 |
| Cột | nút từ `GridLayout`; xoay theo trục tại nút (hướng tâm ở lưới quạt) | G1, G2, G4 |
| Dầm | nhịp mọi trục thẳng; nhịp cung → dầm cong | G1, G5 |
| Tường áp lên trục / tường cong | từ nhịp `GridLayout`; offset cung, nối, cửa trên cung, khối lượng, grip, dim tạm | G1, G5 |
| Sàn / phòng | chia dây cung trước `RegionFinder`; diện tích theo công thức cung thật | G5 |
| Mặt cắt / mặt đứng | giao đường cắt × mọi trục; "cắt dọc trục B" | G1, G4, G7 |
| Trích đoạn | cắt mọi trục theo khung; dim trục theo từng họ | G1, G4 |
| Dim tự động (R6b) | mỗi dãy song song một chuỗi dim vuông góc (dim xiên); quạt: dim góc + bán kính | G2, G4 |
| Khung mặt bằng, kịch bản, ô cos | khung bao từ `GridLayout` | G1 |
| 3D | cung chia dây cung khi kéo khối | G5 |
| Lưới chung các tầng | `ProjectModel.Grid` → `GridSystem` (+ migration) | G1 |
| Cấu kiện gắn trục | cột / dầm / tường lưu mã trục | G6 |

## Lộ trình

| Bước | Nội dung | Lượt (ước) | Nghiệm thu |
| --- | --- | --- | --- |
| G0 | Build + thử R6b (điều kiện trước G1) | 1 | Mục F của R6b đạt |
| G1a | Core: `Curve2`, giao điểm, `GridSystem` v2, 2 migration, `GridLayout` (độ dài auto, tách dãy, nút, nhịp, bóng tên, khung bao) | 2 | Bộ test hình mẫu xanh; so hình v1 ↔ v2 |
| G1b | Chuyển 26 file / 95 chỗ sang `GridLayout`; giao diện chưa đổi | 1–2 | Làm lại mục F cũ liên quan trục: kết quả y hệt |
| G2 | Trục xiên + nhiều khối: bảng lưới v2 + mẫu nhanh, trục lẻ thẳng, cột xoay theo trục, dim xiên | 2 | Bình hành 75° + chữ L 30° dựng < 2 phút, cột / dầm / dim đúng |
| G3 | Sửa trục trên bản vẽ: `TPA_GRID_AXIS`, mini panel trục, grip, trục phụ "2a" | 1–2 | Sửa lưới không mở bảng |
| G4 | Lưới quạt + trục cung: vẽ cung, cột hướng tâm, mặt cắt / trích đoạn qua cung, dim góc + bán kính | 2 | Quạt 90° × 3 cung đúng mọi khung nhìn |
| G5 | Cấu kiện cong: tường cong, dầm cong, sàn / phòng biên cong, mặt cắt + 3D | 3–4 | Khối lượng tường / sàn cong khớp tính tay |
| G6 | Cấu kiện đi theo lưới (bật mặc định) | 1–2 | Sửa khoảng trục → cột / dầm / tường dịch đúng, một UNDO trả lại |
| G7 | Mặt cắt "dọc trục B", nét CAD → trục, mẫu cá nhân, tài liệu + mục F | 2 | Hướng dẫn thử đủ |

Tổng ước 15–19 lượt. Sau G7 mới quay lại R6c, R7.

## G6 — đi theo lưới, bật mặc định: bảo vệ

- Chỉ cấu kiện **đã gắn mã trục** mới dịch (gắn tự động khi đặt bằng hút nút / nhịp; đặt tự do → không gắn).
- Trước khi dịch: hiện số cấu kiện sẽ dịch ("12 cột, 8 dầm, 6 tường") + nút Bỏ qua lần này; tắt hẳn ở thiết lập lưới.
- Một lệnh = một bước UNDO cho cả lưới + cấu kiện.
- Cấu kiện mất trục (trục bị xóa) → giữ nguyên chỗ, bỏ gắn, cảnh báo danh sách.

## Rủi ro

- Hỏng bản vẽ cũ → giữ đọc v1, test so hình, chỉ ghi v2 khi lưu lưới.
- G1 đụng 26 file → tách G1a (Core + test) / G1b (chuyển chỗ gọi, không đổi giao diện).
- Suy dãy sai (gộp nhầm hai cánh) → quy tắc tách dãy + test; bảng v2 cho xem dãy đã suy ra.
- Cung làm sai khối lượng → diện tích / chu vi / thể tích theo công thức cung thật; dây cung chỉ để tìm vùng và vẽ 3D.
- Tường cong là việc lớn nhất → G5 riêng, sau khi lưới xiên đã ổn.
- Bóng tên chồng nhau → tự đẩy + tắt bóng từng đầu.
- R6c / R7 lùi ~15–19 lượt (đã chấp nhận ở quyết định 3).
