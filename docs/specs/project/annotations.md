# Dim + tag tự động (R6b)

> **Từ V8a (08/12)**: lệnh `TPA_DIM_AUTO` (nút **Dim**) là **Dim quét chọn** — spec `annotate-free.md` mục 1: quét tường / cửa / nét, không cần lưới; bộ dim = các dim rời
> (`DimRegion`), không còn block bộ dim theo lưới. Luật xếp hàng / kiểu dim ở file này VẪN ĐÚNG và được dùng chung (`AnnotationRules.SideRows`). Bộ dim theo lưới
> (`tpa.dimset`) của bản vẽ cũ vẫn hiển thị + theo ⟳; quét Dim trúng mặt bằng đó thì bộ cũ được thay. Đường tạo bộ dim theo lưới (`CreateAnnotations(dims: true)`) không
> còn được gọi — dọn ở V8b. Tag (`TPA_TAG_WALL` / `TPA_TAG_DOOR`) chưa đổi (V8b).

Code: Core `TPArch.Core.Project/Annotations.cs` (AnnotationSet, DimSides, DimChain, TagPlacement, AnnotationRules, AnnotationStorage) — test
`AnnotationTests`; module `TPArch.Module.Project` `Services/AnnotationRenderer.cs` (partial ViewRenderer), `Commands/ProjectCommands.Annotations.cs`
(`TPA_DIM_AUTO`, `TPA_TAG_AUTO`), tab **Chú thích** → mục "Dim + tag tự động".

## Dữ liệu

- Bộ dim `tpa.dimset` v1 / bộ tag `tpa.tagset` v1 = `AnnotationSet` { id, gridHandle (block lưới của mặt bằng), sides ("BTLR" / "BL") }.
- BlockReference tại gốc + góc của lưới (layer dim / chữ), nội dung toạ độ lưới. Mỗi lưới tối đa một bộ dim + một bộ tag; tạo lại trên
  lưới đã có bộ → cập nhật bộ đó (đổi phía).
- Hạng mục kịch bản (R5a): bộ dim → "Kích thước", bộ tag → "Chữ, cos, ghi chú". Bản vẽ kịch bản chép bộ dim / tag của ĐÚNG mặt bằng
  nguồn theo `gridHandle` (không theo khung bao — sửa 24/10: dời bản vẽ kịch bản rồi ⟳ thì mất dim).
- ⟳ (`TPA_VIEW_UPDATE`): vẽ lại sau mặt bằng / mặt cắt, TRƯỚC trích đoạn + bản vẽ kịch bản (để bản chép có dim / tag mới); bám vị trí /
  góc lưới. Lưới đã xóa → giữ nguyên + cảnh báo.

## Tường của mặt bằng

Tường (`tpa.wall`, cấp ngoài cùng Model) có tâm đoạn đầu nằm trong khung bao lưới (lưới + bóng tên) → đổi đường vẽ sang toạ độ lưới.

## Dim (`AnnotationRules.DimChains`)

> **Quy chuẩn chung** (người dùng chốt 24/11): các luật dưới đây (lớp chi tiết → trục → tổng, 2 trục = 2 lớp, chân gióng 1 × dimspace về phía hình, các lớp cách đều, bóng trục
> ngoài cùng) áp cho MỌI dim tool vẽ — dim tự động, bộ triển khai phòng (`RoomDeployRules.DimRows`, `DimLine.Foot`), mặt cắt, trích đoạn. Ghi ở `AGENTS.md` mục 30.
> **Tường có lớp vữa** (người dùng 24/11: "đối với tường có lớp vữa thì sẽ dim lớp vữa, không dim lõi tường"): mọi điểm dim theo mặt tường lấy MẶT LỚP VỮA (hoàn thiện) — dim
> tự động dùng khối `SectionSolids.FromWallFinished` (lõi + vữa hai mặt); không trát → mặt lõi như cũ.

**Kiểu bản vẽ kiến trúc Việt Nam** (người dùng chốt 24/10 theo bản vẽ mẫu): mỗi phía (B dưới, T trên, L trái, R phải) tối đa 3 chuỗi
nằm **giữa nhà và bóng tên trục**; từ trong ra: chi tiết, trục, tổng. Không có tường: tính từ trục biên. Chuỗi bị bỏ (dưới) không chừa chỗ.

**dimspace** (chốt 24/10 lần 4) = khoảng giữa hai lớp dim, mm bản vẽ, thuộc hồ sơ công ty: `standards/project-defaults.json` mục `dim`
(`DimSettings`, lưu trong `ProjectSettings.Dim`) — `spacingByScale` { "100": 700 } (công ty người dùng), tỷ lệ khác = `spacingPaper`
(7 mm giấy) × tỷ lệ (1:50 → 350). Lớp trong cùng cách mặt ngoài tường **1,5 × dimspace**; các lớp cách nhau **1 × dimspace**; lớp ngoài
cùng cách bóng trục **0,5 × dimspace**.

1. **Chi tiết**: hai đầu nhà + đầu mỗi đoạn mặt ngoài liền (chỗ mặt ngoài lùi / thụt; chỗ nối các đoạn tường KHÔNG thành điểm; đầu đoạn
   cách đầu nhà ≤ một bề dày = góc nhà do tường đầu hồi chiếm → bỏ) + mép lỗ mở của tường mặt ngoài + **hai mặt của mọi tường vuông góc
   chạm vào mặt ngoài từ phía trong** (tường trong, tường đầu hồi ở góc — như mẫu "100 3040 100 5480 100 …"). Điểm cách nhau ≤ 1 mm gộp.
   Chỗ mặt ngoài lùi / thụt nằm trong bề dày một tường vuông góc (bị tường đó che) → không thành điểm (ảnh thử 24/10 lần 3: "50 | 50",
   "100 | 100" ở trục 2, 3). Bỏ nếu trùng số chuỗi tổng / trục.
2. **Trục**: các trục vuông góc phía đó (≥ 2 trục).
3. **Tổng** = **trục đầu → trục cuối** (người dùng 24/10 lần 3: "dim ngoài cùng là dim bắt vào trục"); chưa đủ 2 trục → mặt ngoài → mặt
   ngoài. Phía chỉ có **2 trục** → tổng trùng chuỗi trục → bỏ → **2 lớp**.

**Bóng trục cách dim đều mọi phía** (ảnh thử 24/10: "xa quá xấu", "không đều"): `AnnotationRules.RequiredOverhangs` = đoạn thò TỪNG
PHÍA (từ trục biên tới chuỗi ngoài cùng + 0,5 × dimspace). Lưới v1 có đoạn thò riêng từng phía `overhangBottom / Top / Left / Right`
(`AxisGrid`, null = theo `overhang`; thêm trường → không tăng version; v2: `startOverhang` / `endOverhang` của trục, migration giữ).
`TPA_DIM_AUTO` đặt đoạn thò từng phía của lưới chung (làm tròn lên 50 mm; phía không có dim → null = theo đoạn thò chung) khi lệch ≥ 50 mm
— mọi block lưới + khung mặt bằng vẽ lại, cùng lệnh → một lần U trả lại; dòng lệnh báo từng phía. ⟳ không tự chỉnh, chỉ cảnh báo nếu dim
lòi ra ngoài bóng trục. Bảng lưới: người dùng đổi "Đoạn thò ra" → bỏ đoạn thò riêng từng phía (chạy lại Dim tự động để đặt lại).
Ví dụ 1:100, tường 100, 3 lớp: 50 + 1,5 × 700 + 2 × 700 + 0,5 × 700 = 2850 → 2850 mm; phía 2 lớp: 2150.

**Vị trí số dim** (`AnnotationRules.DimTextPositions`, chốt 24/10 lần 4): số **luôn ở giữa đoạn**, kể cả đoạn hẹp hơn số. Chỉ khi hai số
liền nhau chồng lên nhau mới dời: dãn hai số sang trái / phải một chút (mỗi số tối đa nửa bề rộng của nó, không đè số bên kia); không đủ →
số sau nhích lên một hàng (1,2 × chữ). Module đặt `Dimtmove = 2` + `TextPosition` chỉ cho số bị dời (không leader).

Dim AutoCAD thật (`RotatedDimension`), **chân đường gióng dài 1 × dimspace** về phía công trình (người dùng 24/10 lần 5), `Dimtix = true`
(số luôn giữa hai đường gióng — trước đó AutoCAD tự đẩy số đoạn hẹp ra ngoài), `RecomputeDimensionBlock(true)` sau khi đặt (bản vẽ kịch bản
chép bộ dim trong cùng lượt ⟳). Kiểu dim: **kiểu dim mẫu** `M-Dim_1.<tỷ lệ>` (mục dưới; trước 11/11 là `TPA_DIM_<tỷ lệ>` riêng của tool).

### Kiểu dim mẫu (người dùng chốt 11/11)

> 19/12: thông số kiểu dim chỉnh ở ⚙ Tiêu chuẩn › Kiểu dim (mẫu hút từ bản vẽ, Áp chuẩn GHI ĐÈ kiểu trùng tên) — spec `settings/dim-style.md`. Vẽ dim vẫn dùng nguyên kiểu đã có.

Người dùng lấy kiểu dim **M-Dim_1.100** trong file thử của mình làm chuẩn. Các lựa chọn đã chốt (hỏi từng câu):

1. **Áp cho MỌI dim tool vẽ**: dim tự động mặt bằng (`TPA_DIM_AUTO`) và dim trong bộ triển khai phòng — bỏ kiểu riêng `TPA_TK_DIM_` (chữ 2 mm xám, TK13).
2. **Tên theo cách đặt của người dùng** `M-Dim_1.<tỷ lệ>` (M-Dim_1.100, M-Dim_1.50…). Bản vẽ đã có kiểu cùng tên (template công ty, tự chỉnh) → tool
   dùng nguyên, KHÔNG ghi đè; chưa có → tạo theo mẫu.
3. **Tỷ lệ khác cùng mẫu**: số đo trên giấy giống hệt, chỉ DIMSCALE = tỷ lệ.
4. **Bản vẽ cũ đổi khi vẽ lại**: ⟳ / chạy lại Dim tự động → dim của tool sang kiểu mẫu; kiểu cũ `TPA_DIM_…` / `TPA_TK_DIM_…` hết dim dùng → tự xóa
   (`DimStyles.PurgeLegacy`; kiểu leader `TPA_TK_LEADER_` giữ). Dim triển khai người dùng đã sửa tay (giữ qua ⟳) vẫn kiểu cũ → kiểu cũ còn đó.

Thông số mẫu (đọc từ file thử 11/11, khai ở `standards/project-defaults.json` mục `dim.style`, Core `DimStyleSpec`): chữ kiểu **Arial** (arial.ttf, rộng 0,8 —
tạo nếu thiếu) cao 2,5 mm, màu vàng (2); đầu **Architectural tick** (`_ARCHTICK`) 0,9 mm (bản vẽ không tạo được block → gạch chéo DIMTSZ cùng cỡ); đường dim + gióng
xám 253; DIMDLE 1, DIMDLI 7, DIMEXO 1, DIMEXE 1, **gióng cố định 7 mm** (DIMFXLON), DIMGAP 1, DIMCEN 1,5; chữ trên đường dim (DIMTAD 1), số trong gióng (DIMTIX,
DIMTOFL), DIMATFIT 3, DIMTMOVE 2, số nguyên mm (DIMDEC 0, DIMZIN 12). Cad `TPArch.Cad.AutoCAD.DimStyles.Ensure`.

Dim triển khai phía dưới hình: số nằm giữa đường dim và hình → đường dim lùi thêm 0,5 × cao chữ (`RoomDeployRules.BottomDimTextRoom`, chữ 2,5 + hở 1 mm
không chạm mép sàn).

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
| Phía dưới (2 trục) | chi tiết −100, 100, 2550, 3450, 5900, 6100 (200 / 2450 / 900 / 2450 / 200); trục 0, 6000; không có tổng (trùng trục); đường dim = mặt ngoài − 1050 / − 1750 (dimspace 700) |
| Phía trái | chi tiết −100, 100, 3900, 4100; trục 0, 4000; 4 phía = 8 chuỗi |
| Đoạn thò từng phía (3 trục ngang, 2 trục dọc) | dưới / trên 100 + 1050 + 1400 + 350 = 2900; trái / phải 2200 |
| dimspace | 1:100 → 700 (standards), 1:50 → 350, 1:200 → 1400 |
| Số dim | −50 · 50 · 1500 · 3500 · 3700 · 7150 → mọi số giữa đoạn; "1117 · 200" chữ 250 chồng → dãn nhẹ; 3 đoạn 100 liền nhau → dãn + một số lên hàng 2 |
| 3 trục | tổng = 0 → 6000 (trục → trục), 3 chuỗi |
| Mặt ngoài lùi trong tường trong (ảnh 24/10 lần 3) | trên: −50, 3500, 3700, 7150, 7250, 10850 (không có 3600 / 7200) |
| Không tường | 2 trục: chỉ chuỗi trục; 3 trục: trục + tổng trục |
| Ca người dùng 24/10 | 3 nhịp 3600 × 4500, tường 80 kín + 2 tường trong chữ T → chi tiết trên −40, 40, 3560, 3640, 7160, 7240, 10760, 10840 (80 / 3520 / 80 …) |
| Góc không nối | tường dưới từ x = 0, tường đầu hồi −50…50 → chi tiết −50, 50, 5950, 6050 (không có đoạn 50 lẻ) |
| Mặt ngoài 2 đoạn | đoạn 0–3600 + đoạn 3600–10800 có cửa 900 → chi tiết 0, 6750, 7650, 10800 (không có 3600) |
| Tên bản vẽ | đoạn thò 1500, bóng ngoài dim → không chừa; đoạn thò 500 → chừa tới dim ngoài cùng + ½ chữ, tên dưới dim ≥ 3 × chữ |
| Tag | tường (0,0)→(6000,0), cửa 900 ở 1000: tag tường (3725, 450) có khung; tag cửa mở phải (1000, 450), mở trái (1000, −450) |
| Góc chữ | 0 / 180 → 0; 90 / 270 → 90; −45 → −45 |

## Chưa làm

- Đặt tên từng tường T1..Tn theo quy tắc đặt tên ở Cài đặt (tag hiện là mã KIỂU).
- Dim trong nhà (chuỗi qua phòng), dim cột, tag cột / dầm / sàn, ghi chú vật liệu bằng leader.
