# 2026-10-30 — Claude Code (web) — Chặng M: mô hình BIM 3D riêng + hồ sơ triển khai kiến trúc / nội thất (M0 → M9)

Nhánh / PR: `claude/m1-bim-scene` (từ `main` sau PR #34), PR vào `main`.

## Người dùng yêu cầu
- Vùng mô hình 3D riêng, sáng như Revit / SketchUp, xoay mượt, chạy song song bản vẽ.
  - Có thông tin BIM, lưới cột + cao trình.
  - Lọc cấu kiện / tầng / phòng / trích đoạn.
  - Sửa hai chiều 3D ↔ CAD.
- Hồ sơ triển khai kiến trúc / nội thất: mặt đứng, mặt cắt có kết cấu + hatch vật liệu + nét, hoàn thiện tường / trần / sàn, nội thất. Tự cập nhật như Revit.
- MEP + va chạm làm sau.
- "làm 1 lần từ m0 tới m9 luôn, sau đó tôi sẽ test 1 lần rồi fix 1 lần luôn".

## Người dùng đã chốt (trong chat)
- Làm 3D ngay (trước phần còn lại của lộ trình); cửa sổ riêng nổi; bản đầu có kéo dời trong 3D.
- Làm một lượt M0 → M9.

## Đã làm
- M0: ADR-0014, spec `docs/specs/model3d/README.md`, plan (chặng M), AGENTS.md (phạm vi MEP sau + cách thêm đối tượng / bộ sửa 3D).
- M1 Core `Bim3d/`: `Point3`, `Box3`, `Mesh3`, `Triangulator`, `BimScene` / `BimElement` / `BimProperty`, `SceneBuilder` (tường + lỗ cửa + lớp trát, cửa / kính,
  cột, dầm, sàn, sàn hoàn thiện / trần, đồ, trục, cao trình, phòng chứa, ghép tầng theo lưới).
- M2 UI `Model3D/`: `BimViewport` (WPF 3D, camera, chọn, tay nắm, nhãn), `Model3dWindow`, `Model3dViewModel`; Project `Model3dHost` (cửa sổ modeless, theo
  dõi bản vẽ, dựng lại lúc rảnh bằng `doc.ReadOnly`, chọn hai chiều), `BimSceneReader`, lệnh `TPA_3D_WINDOW / _SELECT / _EDIT / _VIEWS_SAVE`.
- M3 Core `SceneFilter`, `SectionBox` (cắt tam giác), `Bim3dCamera`, `Bim3dView` (NOD `TPA_3D_VIEWS`).
- M4 Cad `ElementEditors`; bộ sửa Tường / Cửa, Cột / Dầm / Sàn, Phòng / Đồ; "forced handles" trong 7 lệnh sửa nhanh (không forced = như cũ).
- M5 Core `DragRules` (hút nút → trục → bước 10 mm, cao trình, trượt cửa, đổi sang toạ độ thật); dời = MOVE của AutoCAD qua `(handent …)`.
- M6 `MaterialDefinition` + color / surfaceHatch / transparency; `ProjectSettings.FinishMaterials` + ⚙ Tiêu chuẩn mục 2a; Core `MaterialLibrary`;
  `Furniture.Height` (`tpa.furniture` v2 + migration + test); standards/materials.json mục finishes.
- M7 `SectionSolids.FromWallFinishes / FromOpenings / FinishBand / FromFurniture`, vật liệu trên khối / ô cắt, `SectionCutter.Build(maxDepth)`, `Faces`;
  `SectionRenderer` hatch theo vật liệu, ReadSolids thêm trát + tấm cửa.
- M8 Core `InteriorElevations.cs`; `InteriorElevationRenderer` (khung `TPA_KHAI_TRIEN_`, ⟳ qua `ViewSet.Interiors`); lệnh `TPA_INTERIOR_ELEVATION`; ký hiệu mở cửa
  trên mặt đứng.
- M9 `FinishScheduleRules`, `RoomSchedule.Kind`; lệnh `TPA_FINISH_SCHEDULE`.
- Nút palette (Khung nhìn: 3D + Khai triển; Nội thất: Bảng hoàn thiện), ribbon. F 658–678.

## Kiểm tra
- Test Core: 906 xanh. Module + UI biên dịch thử với AutoCAD.NET 25.0 (net8, XAML thay bằng lớp giả) trên máy chủ: được. Build PR: xem check `release`.
- Người dùng thử AutoCAD: chưa (F 658–678).

## Còn dở / việc tiếp theo
- Thử một lượt → sửa một lượt.
- Chưa: hatch bề mặt mặt đứng ngoài nhà, trám mặt cắt hộp cắt, nét cạnh 3D, sửa cao độ chân / bậu cửa từ 3D, cầu thang / mái, MEP, va chạm, IFC.
- Bản vẽ lưu bằng bản này: đồ nội thất `tpa.furniture` v2 — bản TP-Arch cũ hơn không đọc được đồ.
