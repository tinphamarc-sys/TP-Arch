# ADR-0027: Mặt bằng đã quét, đường cắt gãy và triển khai phòng không bảng

Trạng thái: Chấp nhận (2026-12-06, chặng V6, người dùng chốt V6-1 → V6-8). Spec `docs/specs/ui/free-drawing.md` "V6 — Triển khai tự do". Bổ sung ADR-0025 (vẽ tự do),
ADR-0015 / ADR-0016 (triển khai phòng), ADR-0026 (lưới riêng).

## Bối cảnh

Vẽ tự do (ADR-0025) cho phép nhiều mặt bằng tầng nằm rời nhau trên Model, có hoặc không có lưới, có khi chỉ là nét CAD của đối tác. Mặt cắt / mặt đứng / bản vẽ kịch bản trước V6
dựa vào khung mặt bằng tầng + lưới chung để biết cấu kiện ở đâu; triển khai phòng có bảng lớn giữa màn hình trái nguyên tắc "sửa bằng mini panel" (AGENTS mục 2, 32).

## Quyết định

1. **Mặt bằng đã quét** (Core `PlanScan` / `PlanScanSet`, NOD `TPA_PLAN_SCANS`, envelope `tpa.planscans` v1): { Id, tên, LevelId (rỗng = cos tự do), Cos, khung chữ nhật
   (toạ độ thật), điểm gốc }. Không vẽ gì lên bản vẽ (chỉ dữ liệu). Khung mặt bằng tầng cũ (`tpa.planview`) đọc thành mặt bằng đã quét mã `pv:<id>` (gốc = gốc lưới) — bản vẽ
   cũ không phải quét lại, không migration. Dữ liệu không đọc được (bản mới hơn / hỏng) → báo lỗi, không ghi đè.
2. Khớp các mặt bằng bằng **điểm gốc người dùng bấm** (V6-3), không dò tự động: cấu kiện của mặt bằng P dời (gốc mặt bằng chứa điểm đầu đường cắt − gốc P). Cấu kiện có tầng
   giữ cao độ tầng; cấu kiện tự do cộng cos mặt bằng.
3. **Đường cắt gãy**: `SectionView.Path` (đỉnh toạ độ thật; rỗng = thẳng, Start / End = đường tương đương) + `SectionCut.Path` (đỉnh cục bộ trong block ký hiệu) — trường thêm
   có mặc định an toàn, không tăng schemaVersion. Đoạn sau nắn song song / vuông góc đoạn đầu (`SectionPaths.Orthogonalize`); chỉ đoạn song song ra hình, ghép theo chặng.
   Đường gãy luôn vẽ bằng ký hiệu tool (block động công ty — I8d — không có tham số chỗ gãy).
4. **Nét CAD đối tác vào mặt cắt** dùng lại layer đã pick của nền đối tác (`PartnerBaseSettings`, V6-5) và mẫu cửa đã hỏi; khối tường = vùng kín giữa các nét (`RawPlanSolids`,
   dày 40–600 mm), không tạo đối tượng BIM trên bản vẽ.
5. **Bỏ bảng Triển khai phòng** (V6-8): `RoomDeployDialog` + `RoomDeployPreview` xóa; `RoomDeployDialogViewModel` GIỮ làm mô hình thiết lập (tên giữ để khỏi đổi tên hàng loạt) —
   dùng một lần trong lệnh (bấm phòng = `TryBuild`) hoặc sống trong panel "Thiết lập bộ" (`Live` → sự kiện `Edited` → lệnh `TPA_ROOM_DEPLOY_APPLY`, một bước UNDO). Panel mở bằng
   lệnh `TPA_ROOM_DEPLOY_SETTINGS` (đọc mô hình trong lệnh — quy tắc 7: ViewModel không gọi AutoCAD). Quản lý mẫu (nhân bản / nhập / xuất / xóa) về tab.

## Hệ quả

- Lệnh mặt cắt / mặt đứng / Mặt bằng hỏi thêm một câu "chọn mặt bằng" (Enter = như lần trước).
- Mặt bằng quét xoay góc chưa hỗ trợ (khung thẳng theo WCS); nét đối tác mới có tường + cột.
- ⟳ đọc mặt bằng quét / cấu kiện / nét đối tác MỘT lần cho cả lượt vẽ (AGENTS mục 33).
