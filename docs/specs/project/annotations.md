# Dim + tag tự động (R6b)

Code: Core `TPArch.Core.Project/Annotations.cs` (AnnotationSet, DimSides, DimChain, TagPlacement, AnnotationRules, AnnotationStorage) — test
`AnnotationTests`; module `TPArch.Module.Project` `Services/AnnotationRenderer.cs` (partial ViewRenderer), `Commands/ProjectCommands.Annotations.cs`
(`TPA_DIM_AUTO`, `TPA_TAG_AUTO`), tab **Chú thích** → mục "Dim + tag tự động".

## Dữ liệu

- Bộ dim `tpa.dimset` v1 / bộ tag `tpa.tagset` v1 = `AnnotationSet` { id, gridHandle (block lưới của mặt bằng), sides ("BTLR" / "BL") }.
- BlockReference tại gốc + góc của lưới (layer dim / chữ), nội dung toạ độ lưới. Mỗi lưới tối đa một bộ dim + một bộ tag; tạo lại trên
  lưới đã có bộ → cập nhật bộ đó (đổi phía).
- Hạng mục kịch bản (R5a): bộ dim → "Kích thước", bộ tag → "Chữ, cos, ghi chú".
- ⟳ (`TPA_VIEW_UPDATE`): vẽ lại sau mặt bằng / mặt cắt, TRƯỚC trích đoạn + bản vẽ kịch bản (để bản chép có dim / tag mới); bám vị trí /
  góc lưới. Lưới đã xóa → giữ nguyên + cảnh báo.

## Tường của mặt bằng

Tường (`tpa.wall`, cấp ngoài cùng Model) có tâm đoạn đầu nằm trong khung bao lưới (lưới + bóng tên) → đổi đường vẽ sang toạ độ lưới.

## Dim (`AnnotationRules.DimChains`)

Mỗi phía (B dưới, T trên, L trái, R phải) tối đa 3 chuỗi, NGOÀI khung bao lưới: chuỗi đầu cách khung 2 × chữ, chuỗi sau cách 3 × chữ;
chuỗi bị bỏ (dưới) không chừa chỗ — chuỗi còn lại xếp sát vào (sửa 24/10 theo ảnh thử của người dùng).

1. **Chi tiết**: hai đầu mặt ngoài (khung bao các khối tường) + hai đầu mỗi **mặt ngoài liền** (hợp phần chân tường nằm trên mép khung
   bao nhà ≤ 1 mm, kể cả đầu tường vuông góc ở góc nhà — chỗ nối các đoạn tường KHÔNG thành điểm dim) + mép lỗ mở của các đoạn tường
   nằm dọc phía đó (dài theo phía > dày). Điểm cách nhau ≤ 1 mm gộp. **Bỏ** nếu trùng số chuỗi tổng hoặc chuỗi trục (mặt ngoài không
   có lỗ mở) — trước đây ra "40 3600 3600 3600 40" lặp lại chuỗi trục.
2. **Trục**: các trục vuông góc phía đó (≥ 2 trục).
3. **Tổng**: mặt ngoài → mặt ngoài; không có tường → trục đầu → trục cuối (bỏ nếu trùng chuỗi trục — chỉ 2 trục).

**Tên bản vẽ** (khung mặt bằng): mặt bằng có bộ dim phía dưới → tên + tỷ lệ đặt dưới đường dim ngoài cùng 3 × chữ
(`AnnotationRules.BottomReserve` = tới đường dim ngoài cùng + ½ chữ cho đầu đường gióng; `ViewRules.PlanTitleLayout(…, bottomReserve)`).
`TPA_DIM_AUTO` vẽ lại khung mặt bằng của lưới vừa dim; ⟳ tính lại theo tường hiện tại. Trước đây tên đè lên dim phía dưới.

Dim AutoCAD thật (`RotatedDimension`), chân đường gióng 2,5 mm giấy về phía công trình (đường gióng ngắn, không chạy qua bóng trục).
Kiểu dim `TPA_DIM_<tỷ lệ>` tạo khi cần: DIMSCALE = tỷ lệ bản vẽ, chữ 2,5, gạch chéo 1 (DIMTSZ), DIMDLE 1, DIMEXO 0,6, DIMEXE 1,2,
DIMGAP 0,8, số nguyên mm, chữ trên đường dim, kiểu chữ hiện hành.

## Tag

- **Tường** (`WallTag`): mã kiểu tường (kiểu đã xóa / chưa có kiểu → "T" + dày) trong khung chữ nhật; trên đoạn dài nhất, giữa khoảng tường
  liền dài nhất (không có lỗ mở), lệch sang TRÁI đường vẽ ½ dày + 1,4 × chữ; chữ xoay theo tường, góc đọc được (−90°, 90°]. Layer tag tường.
- **Cửa** (`DoorTags`): mã kiểu cửa (không kiểu → tên cửa; không tên → bỏ) tại tâm ô cửa, lệch ra phía KHÔNG mở cánh (mở trái → phải)
  ½ dày + 1,4 × chữ. Layer tag cửa.
- Kiểu tường / cửa đọc từ NOD (`TPA_WALLTYPES` / `TPA_DOORTYPES`), thiếu → bộ mặc định.

## Lệnh

`TPA_DIM_AUTO` (⊢ Dim tự động): bấm vào trong một mặt bằng; M = mọi mặt bằng; P = đổi 4 phía ↔ dưới + trái. `TPA_TAG_AUTO` (⌗ Tag tường
+ cửa): bấm vào mặt bằng; M = mọi mặt bằng. Dòng lệnh: "tạo n, cập nhật m mặt bằng".

## Ca kiểm thử (Core, `AnnotationTests`) — lưới 1–2 (0 / 6000) × A–B (0 / 4000), tường kín theo tim dày 200, cửa 900 giữa cạnh dưới

| Ca | Kết quả |
| --- | --- |
| Phía dưới | chi tiết −100, 2550, 3450, 6100; trục 0, 6000; tổng −100 → 6100; đường dim = đáy khung − 500 / − 1250 / − 2000 (chữ 250) |
| Phía trái | không lỗ mở → bỏ chi tiết; trục 0, 4000 tại khung − 500; tổng −100, 4100 tại khung − 1250; 4 phía = 3 + 2 + 2 + 2 chuỗi |
| Không tường | 2 trục: chỉ chuỗi trục; 3 trục: trục + tổng trục |
| Ca người dùng 24/10 | 3 nhịp 3600 × 4500, tường 80 kín + 2 tường trong chữ T, không lỗ mở mặt ngoài → mỗi phía trục + tổng (8 chuỗi) |
| Mặt ngoài 2 đoạn | đoạn 0–3600 + đoạn 3600–10800 có cửa 900 → chi tiết 0, 6750, 7650, 10800 (không có 3600) |
| Tên bản vẽ | có dim dưới 3 chuỗi → chừa 8 × chữ + ½ chữ; tên nằm dưới dim ngoài cùng ≥ 3 × chữ |
| Tag | tường (0,0)→(6000,0), cửa 900 ở 1000: tag tường (3725, 450) có khung; tag cửa mở phải (1000, 450), mở trái (1000, −450) |
| Góc chữ | 0 / 180 → 0; 90 / 270 → 90; −45 → −45 |

## Chưa làm

- Đặt tên từng tường T1..Tn theo quy tắc đặt tên ở Cài đặt (tag hiện là mã KIỂU).
- Dim trong nhà (chuỗi qua phòng), dim cột, tag cột / dầm / sàn, ghi chú vật liệu bằng leader.
