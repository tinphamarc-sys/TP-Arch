# Sàn (R3c)

Module `TPArch.Module.Components`, tab **Cấu kiện** (mục Sàn). Core `Components/Slabs.cs` + `Components/RegionFinder.cs`.

## Kiểu sàn

Mã (S100, S120, S150, S200 — bộ mặc định người dùng chốt 07/11; đề xuất "S" + dày), mô tả, bề dày (mm), mác bê tông. NOD `TPA_SLABTYPES` (`tpa.slabtypes` v1), Id mặc định
`st-default-…`. Bảng `TPA_SLAB_TYPES`: danh sách + số sàn dùng, mã / mô tả / dày / bê tông; lưu → mọi sàn có kiểu vẽ lại (nhãn đổi mã).

## Dữ liệu sàn (`tpa.slab` v1)

Id, Mark (S1, S2… — `SlabRules.NextMark`), TypeId, Boundary (đa giác kín ngược chiều kim đồng hồ, toạ độ bản vẽ), LabelX / LabelY (điểm
bấm; ngoài biên → trọng tâm), Thickness, Concrete, LevelId, TopElevation (= cos sàn tầng trên khi TopByLevel), TopByLevel.

- BlockReference **đặt tại nhãn** (26/12, `BlockTableRecord.Origin` = nhãn) → grip dời cả sàn nằm ngay ở nhãn, không nằm tận gốc toạ độ bản vẽ. Sàn vẽ bằng bản cũ (chèn tại 0,0) giữ
  nguyên chỗ chèn, mọi thao tác vẫn đúng. Block có tên `…_SAN_…` = polyline biên (nét cong giữ cung thật) + nhãn "S1 · S120 · +3.600" (cao chữ theo Cài đặt), nét trên layer 0 + ByBlock →
  theo layer, màu của sàn. Layer `slab` (TPA_SAN màu 140; `LayerIds.Slab` KHÔNG nằm trong `LayerIds.All` để cài đặt cũ trong bản vẽ vẫn hợp lệ — thiếu thì dùng `LayerIds.SlabFallback`).

## Tạo sàn — `TPA_SLAB_PICK`

- Bảng nhỏ "Tạo sàn" (Kiểu). Bấm vào trong ô tường → sàn = vùng kín NHỎ NHẤT bao điểm, dựng từ:
  - tim của mọi tường cùng tầng (tường chưa có tầng cũng tính; tường gấp khúc / khép kín tách đoạn; cung lấy dây cung),
  - trục (đã lệch) của mọi dầm cùng tầng.
- Thuật toán (`RegionFinder`): kéo dài mỗi nét thêm bề dày tường / bề rộng dầm lớn nhất (tường vẽ theo mép có tim hụt nửa bề dày), tách
  tại giao điểm (`AxisSplitter`, sai số 10 mm), gộp đỉnh gần, bỏ nhánh cụt, đi theo mặt của đồ thị phẳng → mặt kín ngược chiều kim
  đồng hồ; chọn mặt nhỏ nhất chứa điểm; bỏ đỉnh thẳng hàng.
- Đã có sàn cùng tầng phủ điểm → báo, không tạo trùng. Không có vùng kín → báo "tường / dầm chưa khép kín".
- Từ khóa **P**line: chọn polyline kín → mỗi polyline một sàn, cạnh cong giữ là cung (26/12); polyline giữ nguyên.

## Sửa sàn

- Bấm chọn sàn (chỉ sàn) → bảng nhỏ "Sàn S1": Kiểu (⚙), diện tích m² + bê tông m³, Cos mặt (theo tầng / gõ + Enter = nhập tay —
  sàn vệ sinh hạ cos, sê nô), Xóa. Đổi ô = `TPA_SLAB_QUICKEDIT` cho mọi sàn đang chọn, một bước UNDO.
- ⟳ (`TPA_COMPONENT_REGEN`) vẽ lại sàn theo kiểu + cos tầng.

## Sửa tự do bằng lệnh AutoCAD (AGENTS 29, 37 — 26/12)

| Người dùng làm | Kết quả |
| --- | --- |
| MOVE, COPY, ROTATE, MIRROR, cắt – dán | Sàn ở đúng chỗ; chữ nhãn luôn đọc xuôi. Bản chép là sàn mới |
| Kéo **grip**: góc, giữa cạnh, nhãn | Góc / cạnh: biên sàn đổi, phần còn lại đứng yên; nhãn: chỉ nhãn dời |
| STRETCH trùm một phần biên | Đỉnh trong khung đi theo, như STRETCH polyline; trùm hết → dời |
| SCALE | Biên đổi thật (diện tích, khối lượng theo) |
| BEDIT / REFEDIT sửa polyline biên, chữ nhãn, thêm nét | Biên đọc lại từ polyline; chữ sửa tay, cỡ chữ, nét thêm còn nguyên |
| EXPLODE, ERASE, OOPS | Như mọi block |
| Đổi layer, màu | Giữ |

Biên đang vẽ trùng dữ liệu → polyline không bị vẽ lại (cung không bị chia nhỏ). Grip + STRETCH: `ComponentGripOverrule`, luật kéo ở Core `ComponentStretch.Slab`.

## Khối lượng

Diện tích = diện tích biên (tim tường); bê tông = diện tích × dày; ván khuôn đáy = diện tích. Chưa trừ phần giao dầm (R3d).

## Kiểm thử

Core `tests/TPArch.Core.Tests/Components/SlabTests.cs`; AutoCAD: test guide F dòng 167–178 và mục "Cột, dầm, sàn sửa tự do"; robot `tu-do-cau-kien*.txt`.
