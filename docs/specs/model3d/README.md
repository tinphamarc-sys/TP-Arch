# Mô hình BIM 3D + hồ sơ triển khai kiến trúc / nội thất (chặng M)

Trạng thái: **đã code 30/10** (M0 → M9 một lượt theo người dùng chốt), chờ thử mục F mới. ADR-0014.

## Người dùng chốt (30/10)

1. Làm chặng M ngay, trước phần còn lại của lộ trình.
2. 3D là **cửa sổ riêng nổi**: nền sáng như Revit / SketchUp, kéo sang màn hình thứ 2 được.
3. Bản đầu có cả **kéo dời trong 3D**.
4. Làm một lượt M0 → M9, thử một lần rồi sửa một lần.
5. MEP + kiểm tra va chạm làm sau.

## Chặng

| Chặng | Nội dung | Code |
| --- | --- | --- |
| M0 | ADR-0014, spec này, plan, AGENTS | — |
| M1 | Cảnh BIM 3D (Core), xem mục **Cảnh BIM** | `Core/Bim3d/`: `Point3`, `Mesh3`, `Triangulator`, `BimScene`, `SceneBuilder` |
| M2 | Cửa sổ 3D, xem mục **Cửa sổ** | `UI/Model3D/BimViewport.cs`, `Model3dWindow.xaml`; Project `Services/Model3dHost.cs` |
| M3 | Bộ lọc, hộp cắt, góc nhìn có tên | Core `SceneFilter`, `SectionBox`, `Bim3dView` (NOD `TPA_3D_VIEWS`); `Model3dViewModel` |
| M4 | Chọn hai chiều + bảng thông số sửa được | Core `BimProperty` / `BimEdit`; Cad `Interop/ElementEditors.cs`; bộ sửa ở Tường / Cấu kiện / Nội thất |
| M5 | Kéo dời trong 3D | Core `DragRules`; `BimViewport` (tay nắm); `TPA_3D_EDIT` |
| M6 | Vật liệu hoàn thiện, xem mục **Vật liệu** | `MaterialDefinition` (`color`, `surfaceHatch`, `transparency`), `ProjectSettings.FinishMaterials`, Core `MaterialLibrary`, ⚙ Tiêu chuẩn mục 2a; `Furniture.Height` (`tpa.furniture` v2) |
| M7 | Mặt cắt đủ, xem mục **Mặt cắt** | `SectionSolids.FromWallFinishes / FromOpenings`, `SectionRect.Material`, `SectionCutter.Build(maxDepth)`; `SectionRenderer.CutHatch` |
| M8 | Mặt đứng + khai triển nội thất, xem mục **Khai triển** | Core `InteriorElevations.cs`; `InteriorElevationRenderer.cs`; lệnh `TPA_INTERIOR_ELEVATION` |
| M9 | Bảng hoàn thiện, xem mục **Bảng hoàn thiện** | Core `FinishScheduleRules`, `RoomSchedule.Kind`; lệnh `TPA_FINISH_SCHEDULE` |

## Cảnh BIM (M1)

- Tường có lỗ cửa (cắt khúc, không Boolean — dùng lại `Model3dRules.Prisms`).
- Lớp trát hai mặt: `SectionSolids.FinishBand` = tường ảo dày bằng lớp trát áp sát mặt lõi. Màu theo hoàn thiện tường của phòng phía đó.
- Cửa đi / cửa sổ: khung + cánh / kính trong suốt; lỗ mở trống thì không có tấm.
- Cột, dầm, sàn.
- Sàn hoàn thiện + trần theo phòng: tấm dày 20 mm ở cos sàn hoàn thiện / cao trần. Trần tắt sẵn.
- Nội thất dạng khối: rộng × sâu × cao. Cao theo loại đồ hoặc nhập tay.
- Trục lưới (dải mảnh + vòng bóng + tên) ở tầng thấp nhất; vạch cao trình mỗi tầng quanh mô hình + tên + cos.
- Các tầng ghép theo toạ độ lưới như mặt cắt.
- Mỗi đối tượng có: handle (chọn trong CAD), hạng mục, tầng, phòng chứa, kiểu, vật liệu, thông số (bảng kiểu Revit), cách kéo.

## Cửa sổ (M2)

- Mở: `TPA_3D_WINDOW` (tab Khung nhìn › ◈ Mở cửa sổ mô hình 3D, ribbon "Mô hình 3D").
- Chuột:
  - giữa / trái kéo = xoay;
  - Shift + kéo / chuột phải = lia;
  - lăn = zoom theo con trỏ;
  - bấm = chọn;
  - bấm đúp = zoom tới.
- Phím: F vừa màn hình, Esc bỏ chọn, H ẩn, I tách riêng.
- Nút góc nhìn: Vừa màn hình, ISO ↘ / ↙, Trên / Trước / Sau / Trái / Phải, Song song ↔ phối cảnh.
- Tự dựng lại lúc AutoCAD rảnh sau mỗi lệnh có đổi block có dữ liệu BIM / NOD, sau U / REDO; đổi bản vẽ thì đổi mô hình.

## Lọc, hộp cắt, góc nhìn (M3)

- Bật / tắt: hạng mục (Tường, Cửa đi, Cửa sổ, Lỗ mở, Cột, Dầm, Sàn kết cấu, Lớp trát, Sàn hoàn thiện, Trần, Nội thất), tầng, kiểu (vd. Tường T220).
- Chọn phòng = chỉ hiện đối tượng thuộc phòng.
- Ẩn đã chọn / Tách riêng / Hiện tất cả.
- Hộp cắt: theo tầng, quanh đối tượng, quanh phòng, theo vùng trích đoạn, tắt. Cắt tam giác theo 6 mặt phẳng, không trám mặt cắt.
- Góc nhìn có tên = camera + bộ lọc + hộp cắt, lưu trong bản vẽ.

## Chọn + sửa hai chiều (M4)

- Chọn trong 3D → chọn trong CAD; mini panel của module hiện như khi bấm chọn. Chọn trong CAD → sáng trong 3D.
- Bảng thông số sửa được:

  | Đối tượng | Sửa được từ 3D |
  | --- | --- |
  | Tường | kiểu, cao |
  | Cửa | kiểu |
  | Cột | kiểu, cao |
  | Dầm | kiểu, dài |
  | Sàn | kiểu, cao độ đỉnh |
  | Phòng | số, tên, hoàn thiện sàn / tường / trần (chọn từ thư viện vật liệu hoặc gõ), cao trần, chênh sàn |
  | Đồ | rộng, sâu, cao |

- Áp = lệnh sửa nhanh của module với "forced handles" (sửa đúng đối tượng, không cần đang chọn) → một bước UNDO.
- Thông số chỉ xem: dày, dài, cao độ chân, vật liệu tường, bê tông, bậu cửa, tầng.

## Kéo dời (M5)

- Tay nắm:
  - đỏ X, xanh lá Y: dời theo phương lưới, bước 10 mm;
  - vàng (mặt phẳng): dời tự do, hút nút lưới → trục → bước 10 mm;
  - cửa: mũi tên vàng trượt dọc tường;
  - xanh dương Z: cao tường / cột / đồ, cao độ đỉnh sàn, chênh sàn, cao trần; hút cao trình tầng.
- Thả chuột → `MOVE` của AutoCAD (dời) hoặc bộ sửa (cao).
- Đồng bộ sau sửa bằng lệnh AutoCAD của module lo tường nối / cửa / tag. U trong AutoCAD hoàn tác.
- Dầm chỉ dời (cao theo kiểu); phòng không dời (biên theo tường).

## Vật liệu (M6)

- Hai thư viện:
  - vật liệu tường (đã có) + màu 3D;
  - **vật liệu hoàn thiện / kết cấu** mới (⚙ Tiêu chuẩn mục 2a; standards/materials.json mục "finishes"): bê tông, trát, sơn, ốp gạch, ốp gỗ, giấy dán, gạch 600 / 800 / 300, sàn gỗ, đá, láng vữa, epoxy, trần thạch cao, trần nhôm / gỗ, kính, gỗ cửa, khung nhôm, đồ nội thất.
- Mỗi vật liệu có:
  - màu 3D `#RRGGBB`;
  - hatch mặt cắt + tỉ lệ ở 1:50;
  - hatch bề mặt: `LUOI 300x600` = lưới ô rộng × cao, `SOC 150` = sọc đứng, tên khác = mẫu AutoCAD;
  - trong suốt.
- Hoàn thiện của phòng vẫn là **chữ** (đối tác sửa thuộc tính được). Tra vật liệu theo tên / ký hiệu, không có thì theo từ khóa (cỡ gạch, gỗ, sơn, thạch cao…).
- Bản vẽ cũ chưa có thư viện hoàn thiện → bộ mặc định của tool.
- Đồ nội thất có `height` (0 = theo loại: tủ áo 2200, giường 500, bàn 750…); `tpa.furniture` lên v2, v1 đọc nguyên.

## Mặt cắt (M7)

- Mặt cắt / mặt đứng thêm lớp trát hai mặt + tấm cửa / kính trong lỗ mở. Mặt cắt thấy trát + cửa bị cắt; mặt đứng thấy cửa.
- Vùng cắt hatch theo vật liệu:
  - tường theo vật liệu tường (ANSI31, CROSS…);
  - cột / dầm / sàn theo bê tông của thư viện hoàn thiện (AR-CONC, tỉ lệ × tỷ lệ bản vẽ / 50);
  - lớp trát / cánh cửa chỉ viền;
  - mẫu không có trong AutoCAD → tô đặc như trước.
- Nét: cắt 0.50, thấy 0.18, ký hiệu mở cửa 0.13.
- `SectionCutter.Build(…, maxDepth)` giới hạn độ sâu nhìn (khai triển dùng).
- 3D Solid cũ (R5c) cũng có lớp trát + tấm cửa.

## Khai triển nội thất (M8)

- Lệnh `TPA_INTERIOR_ELEVATION` (tab Khung nhìn › ▤ Khai triển nội thất, ribbon "Khai triển"): bấm trong phòng → bấm điểm đặt → mỗi mặt tường ≥ 300 mm
  một khung (A, B, C… theo biên ngược chiều kim đồng hồ), xếp sang phải.
- Khung `TPA_KHAI_TRIEN_<mã>`, dữ liệu `tpa.interiorelev`, vân tay loại `interiorelev`, thuộc tính TEN_BAN_VE / TY_LE.
- Nội dung:
  - nhìn từ trong phòng (đường nhìn lùi 60 mm), tường / trát / cửa trong 700 mm, đồ trong 1500 mm;
  - cắt theo khung sàn → trần;
  - hoa văn hoàn thiện tường theo vật liệu (lưới ô / sọc / hatch, chừa lỗ cửa);
  - ký hiệu mở cửa, tên đồ;
  - dim rộng + cao trần;
  - ghi chú TƯỜNG / TRẦN (+ cao) / SÀN;
  - tên "KHAI TRIỂN P1 PHÒNG NGỦ — MẶT A".
- ⟳ vẽ lại theo phòng / tường / cửa / đồ / hoàn thiện. Phòng xóa → giữ khung + báo.
- Mặt đứng ngoài nhà: có hình cửa + ký hiệu mở cửa. Hatch bề mặt ngoài nhà chưa làm.

## Bảng hoàn thiện (M9)

- `TPA_FINISH_SCHEDULE` (tab Nội thất › Bảng hoàn thiện): AutoCAD Table "BẢNG HOÀN THIỆN"; cột STT | PHẦN | VẬT LIỆU HOÀN THIỆN | DIỆN TÍCH (m²) | PHÒNG.
- Diện tích:
  - sàn = diện tích phòng;
  - tường = chu vi × cao trần (như bảng phòng);
  - trần = diện tích ("Không trần" bỏ).
- Dùng chung đường vẽ / tự cập nhật / bảng AutoCAD Table của thống kê phòng (`RoomSchedule.Kind = finishes`). T = chỉ tầng đang vẽ.

## Chưa làm (sau)

- Hatch bề mặt trên mặt đứng ngoài nhà; trám mặt cắt của hộp cắt; nét cạnh trong 3D.
- Sửa cao độ chân tường / bậu cửa từ 3D (mini panel chưa có).
- Cầu thang, mái; MEP; kiểm tra va chạm giữa bộ môn.
- Xuất IFC.
