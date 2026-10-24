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

**Kiểu bản vẽ kiến trúc Việt Nam** (người dùng chốt 24/10 theo bản vẽ mẫu — thay cách R6b đặt dim ngoài bóng trục): mỗi phía (B dưới,
T trên, L trái, R phải) tối đa 3 chuỗi nằm **giữa nhà và bóng tên trục**; chuỗi đầu cách mặt ngoài nhà 2,5 × chữ, chuỗi sau cách 2,5 × chữ;
từ trong ra: chi tiết, trục, tổng. Không có tường: tính từ trục biên. Chuỗi bị bỏ (dưới) không chừa chỗ.

1. **Chi tiết**: hai đầu nhà + đầu mỗi đoạn mặt ngoài liền (chỗ mặt ngoài lùi / thụt; chỗ nối các đoạn tường KHÔNG thành điểm; đầu đoạn
   cách đầu nhà ≤ một bề dày = góc nhà do tường đầu hồi chiếm → bỏ) + mép lỗ mở của tường mặt ngoài + **hai mặt của mọi tường vuông góc
   chạm vào mặt ngoài từ phía trong** (tường trong, tường đầu hồi ở góc — như mẫu "100 3040 100 5480 100 …"). Điểm cách nhau ≤ 1 mm gộp.
   Bỏ nếu trùng số chuỗi tổng / trục.
2. **Trục**: các trục vuông góc phía đó (≥ 2 trục).
3. **Tổng**: mặt ngoài → mặt ngoài; không có tường → trục đầu → trục cuối (bỏ nếu trùng chuỗi trục — chỉ 2 trục).

**Bóng trục ngoài dim**: `AnnotationRules.RequiredOverhang` = từ trục biên tới chuỗi ngoài cùng + 2,5 × chữ; đoạn thò của lưới nhỏ hơn →
dòng lệnh cảnh báo "cần ≥ … mm (bảng Lưới trục → Đoạn thò ra)" (lưới dùng chung mọi tầng → tool không tự đổi). Ví dụ tường 100, 3 chuỗi:
1:50 (chữ 125) cần 50 + 7,5 × 125 + 2,5 × 125 = 1300 mm (đoạn thò mặc định 1500 đủ); 1:100 (chữ 250) cần 2550 mm.

**Số dim đoạn ngắn** (`AnnotationRules.DimTextPositions`): số không vừa đoạn (bề dày tường 100…) → ra ngoài đoạn về phía còn chỗ; vẫn chồng
số bên cạnh → hàng thứ hai (cao thêm 1,2 × chữ). Module đặt `Dimtmove = 2` + `TextPosition` cho dim đó (không leader). Trước: AutoCAD tự đẩy
số → "501183" dính nhau.

Dim AutoCAD thật (`RotatedDimension`), chân đường gióng 2,5 mm giấy về phía công trình. Kiểu dim `TPA_DIM_<tỷ lệ>` tạo khi cần: DIMSCALE =
tỷ lệ bản vẽ, chữ 2,5, gạch chéo 1 (DIMTSZ), DIMDLE 1, DIMEXO 0,6, DIMEXE 1,2, DIMGAP 0,8, số nguyên mm, chữ trên đường dim, kiểu chữ hiện hành.

**Tên bản vẽ** (khung mặt bằng): dim lòi khỏi bóng trục (đoạn thò ngắn) → tên + tỷ lệ đặt dưới đường dim ngoài cùng 3 × chữ
(`AnnotationRules.BottomReserve`, `ViewRules.PlanTitleLayout(…, bottomReserve)`); dim nằm gọn trong bóng trục → tên ở chỗ cũ. Tạo / cập nhật
bộ dim / tag vẽ lại khung mặt bằng của lưới; ⟳ tính lại theo tường hiện tại.

## Tag

- **Tường** (`WallTag`): mã kiểu tường (kiểu đã xóa / chưa có kiểu → "T" + dày) trong khung chữ nhật; trên đoạn dài nhất, giữa khoảng tường
  liền dài nhất (không có lỗ mở), lệch sang TRÁI đường vẽ ½ dày + 1,4 × chữ; chữ xoay theo tường, góc đọc được (−90°, 90°]. Layer tag tường.
- **Cửa** (`DoorTags`): mã kiểu cửa (không kiểu → tên cửa; không tên → bỏ) tại tâm ô cửa, lệch ra phía KHÔNG mở cánh (mở trái → phải)
  ½ dày + 1,4 × chữ. Layer tag cửa.
- Kiểu tường / cửa đọc từ NOD (`TPA_WALLTYPES` / `TPA_DOORTYPES`), thiếu → bộ mặc định.

## Lệnh

`TPA_DIM_AUTO` (⊢ Dim tự động): bấm vào trong một mặt bằng; M = mọi mặt bằng; P = đổi 4 phía ↔ dưới + trái. Tag: hai nút riêng
`TPA_TAG_WALL` (⌗ Tag tường; K = đổi kiểu ghi) và `TPA_TAG_DOOR` (⌗ Tag cửa) — spec `tags-v2.md`; `TPA_TAG_AUTO` cũ = cả hai. Dòng lệnh:
"tạo n, cập nhật m bộ".

## Ca kiểm thử (Core, `AnnotationTests`) — lưới 1–2 (0 / 6000) × A–B (0 / 4000), tường kín theo tim dày 200, cửa 900 giữa cạnh dưới

| Ca | Kết quả |
| --- | --- |
| Phía dưới | chi tiết −100, 100, 2550, 3450, 5900, 6100 (200 / 2450 / 900 / 2450 / 200); trục 0, 6000; tổng −100 → 6100; đường dim = mặt ngoài − 625 / − 1250 / − 1875 (chữ 250) |
| Phía trái | chi tiết −100, 100, 3900, 4100; trục 0, 4000; 4 phía = 12 chuỗi; cần đoạn thò 100 + 1875 + 625 = 2600 |
| Không tường | 2 trục: chỉ chuỗi trục; 3 trục: trục + tổng trục |
| Ca người dùng 24/10 | 3 nhịp 3600 × 4500, tường 80 kín + 2 tường trong chữ T → chi tiết trên −40, 40, 3560, 3640, 7160, 7240, 10760, 10840 (80 / 3520 / 80 …) |
| Góc không nối | tường dưới từ x = 0, tường đầu hồi −50…50 → chi tiết −50, 50, 5950, 6050 (không có đoạn 50 lẻ) |
| Số dim đoạn ngắn | −50, 50, 3550, 3650, 7200: số "100" ra ngoài đoạn, không chồng; 3 đoạn ngắn liền nhau → một số lên hàng 2 |
| Mặt ngoài 2 đoạn | đoạn 0–3600 + đoạn 3600–10800 có cửa 900 → chi tiết 0, 6750, 7650, 10800 (không có 3600) |
| Tên bản vẽ | đoạn thò 1500, bóng ngoài dim → không chừa; đoạn thò 500 → chừa tới dim ngoài cùng + ½ chữ, tên dưới dim ≥ 3 × chữ |
| Tag | tường (0,0)→(6000,0), cửa 900 ở 1000: tag tường (3725, 450) có khung; tag cửa mở phải (1000, 450), mở trái (1000, −450) |
| Góc chữ | 0 / 180 → 0; 90 / 270 → 90; −45 → −45 |

## Chưa làm

- Đặt tên từng tường T1..Tn theo quy tắc đặt tên ở Cài đặt (tag hiện là mã KIỂU).
- Dim trong nhà (chuỗi qua phòng), dim cột, tag cột / dầm / sàn, ghi chú vật liệu bằng leader.
