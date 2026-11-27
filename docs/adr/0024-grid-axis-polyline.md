# ADR-0024: Nét trục lưới = Polyline mang dữ liệu (thay block trục của ADR-0012)

Trạng thái: Chấp nhận (2026-11-27, người dùng chốt 3 câu). Spec `docs/specs/project/grid-v2.md` mục "Trục = Polyline". Thay phần "mỗi trục một block `TPA_TRUC_…`"
của ADR-0012; block neo `TPA_LUOI_` và bóng trục block riêng (ADR-0020) giữ nguyên.

## Bối cảnh

Người dùng (27/11, ảnh BEDIT `20_TRUC_B_…`): "trục này hoàn toàn là pline không còn là block nữa". Block trục làm đối tác không cài tool khó sửa nét (phải vào Block
Editor), giống lý do tường thành nét rời (ADR-0021).

## Quyết định (người dùng chốt từng câu 27/11)

1. Bấm chọn trục (Polyline) bằng TP-Arch → vẫn **3 grip của tool** (thân + hai đầu, gióng đầu trục như Revit, Khóa gióng). Không có TP-Arch → grip Polyline thường.
2. **Bóng trục vẫn là block** có thuộc tính TEN.
3. Polyline bị sửa thành hình không phải trục (gãy khúc, lệch phương) → **giữ đúng hình người sửa**, vẫn mang dữ liệu BIM; lưới lấy theo **hai đầu nét** (chiếu lên phương
   trục). Tab Thay đổi hiện "Hình"; Áp = vẽ thẳng lại.
4. (Tự chọn) Bản vẽ cũ: block trục tự chuyển thành Polyline ở lần vẽ lại lưới đầu.

## Kỹ thuật

- Nét trục: Polyline (Core `CurveBulges`; cung / lưới tròn có bulge, `Plinegen`), envelope `tpa.gridaxis` (`GridAxisRef` thêm `Shape` / `Closed` / `Hand` / `Tool` /
  `Leaders` — trường có mặc định, không tăng phiên bản), vân tay `gridaxis` có "Hình" (`Fingerprints.Stamp(…, geometry)`, `CaptureAxisCarrier`), XData `TPA_TRUC`
  (`Cad.Grids.GridAxisCarrier`) để `EditSync` nhận ra rẻ. Đường gãy = Polyline riêng XData `TPA_TRUC_GAY` + mã lưới (dọn mồ côi khi vẽ lại).
- Đọc sửa: Core `GridAxisPolyline.Read` (không đổi / dời nguyên nét / hai đầu / hình sửa tay) → `AxisObservation.Moved` / `Ends` / `HandShaped` → `GridAxisSync.ApplyEnds`
  (dời thân theo trung bình, kéo từng đầu). Sửa bị từ chối (`GridAxisSyncResult.Refused`) → vẽ thẳng lại.
- Nét sửa tay đi theo khi lưới đổi DO TOOL (MOVE block nhóm Hệ trục, bảng lưới): `GridAxisPolyline.Follow` (hình thẳng cũ `Tool` → mới). Kéo grip trên nét sửa tay → bỏ
  cờ, vẽ thẳng lại (`GridAxisEditSync.ReleaseHand`).
- Chỗ cũ coi trục là BlockReference đã đổi: grip (`GridGripOverrule` overrule thêm Polyline), chọn (`GridSelectionWatcher`), gán tường theo lưới, gói block nhóm, trích đoạn /
  kịch bản (không chép nét trục / đường gãy), dựng lưới từ nét CAD và nhận nuôi (bỏ qua nét trục / đường gãy).

## Hệ quả

- Đối tác sửa trục như nét vẽ tay (grip đỉnh, STRETCH, PEDIT); tool đọc lại thành lưới BIM.
- Layer / màu nét trục người dùng đổi được giữ (chỉ gán lúc tạo); tỷ lệ nét đứt vẫn theo tỷ lệ bản vẽ.
- Bản tool cũ mở file mới: không nhận nét trục Polyline (coi như nét thường; lưới vẽ lại theo neo sẽ thêm block trục) — máy mở file nên dùng bản mới.
