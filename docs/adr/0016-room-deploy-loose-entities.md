# ADR-0016: Bộ triển khai phòng = block neo + đối tượng rời có thẻ nguồn (thay một block tổng)

Trạng thái: Đã chốt (2026-11-03, người dùng duyệt kế hoạch TK6–TK12 sau review 02/11). Thay một phần ADR-0015 (cách lưu hình của bộ). Spec
`docs/specs/project/room-deploy.md` mục TK6–TK12.

## Bối cảnh

TK2 vẽ cả bộ triển khai phòng (mặt bằng phòng + mặt đứng + kịch bản) vào MỘT block `TPA_TK_PHONG_…`, mặt bằng là block lồng chép DeepClone + XCLIP. Người dùng
thử trên AutoCAD (02/11): không bấm chọn được từng đối tượng, XCLIP không ăn → hiện cả mặt bằng tầng, không biết nét nào thuộc cấu kiện nào, sửa tay bị ⟳ ghi đè.
Người dùng chốt: bấm một đối tượng → mở panel cấu kiện gốc, mọi hình của nó vẽ lại; nét sửa tay bằng lệnh CAD được GIỮ; grip trên hình để sau.

## Quyết định

- Bộ = một **block neo** nhỏ `TPA_TK_PHONG_<mã>` (thuộc tính TEN_BAN_VE / TY_LE = tên mặt bằng, đối tác sửa được) giữ envelope `tpa.roomdeploy` + danh sách handle
  các nét đã sinh + vị trí neo + dấu dữ liệu nguồn (`SourceHash`) — như khối lưới làm neo (ADR-0012).
- Mọi hình là **đối tượng AutoCAD chuẩn rời** trong cùng không gian: Line / Polyline / Hatch / RotatedDimension / DBText / Circle / ký hiệu cos / BlockReference đồ nội
  thất (cùng định nghĩa block). Mặt bằng SINH TỪ DỮ LIỆU (không DeepClone, không XCLIP).
- Mỗi nét có **thẻ nguồn XData** ứng dụng `TPA_REPR` (Core `DeployTag`): phiên bản, mã bộ, hình (plan / A / B…), vai trò, loại + mã cấu kiện nguồn, khóa nét ổn
  định, vân tay hình học lúc tool vẽ (`DeployFingerprint`). XData đi theo COPY, đối tác không thấy, không cần dictionary.
- ⟳ / tự vẽ lại: nét vân tay chưa đổi → xóa, vẽ mới; vân tay khác (người dùng sửa tay) → GIỮ + cảnh báo (ADR-0011 nguyên tắc 4); tùy chọn "Vẽ lại cả nét đã sửa
  tay" bỏ qua. Nét COPY ra ngoài (handle không trong danh sách) không bị đụng.
- Nét rời KHÔNG phải đối tượng BIM: không đóng vân tay ADR-0011; mọi bộ quét / chép (trích đoạn, kịch bản, nhận nuôi, quét đối tác) bỏ qua đối tượng có `TPA_REPR`.
- Chọn: bộ theo dõi chỉ đọc (`RoomDeployWatcher`) — bấm một nét có nguồn → tô sáng mọi nét cùng nguồn + chọn sẵn cấu kiện gốc (panel module đó tự mở). Sửa mô
  hình (lệnh có đổi block reference) → hỏi `NeedsDeployUpdate` → gửi `TPA_ROOM_DEPLOY_SYNC` (một bước UNDO riêng).
- Bộ cũ TK2 (cả bộ trong block) → lần ⟳ đầu tự dọn block, thành neo + nét rời.

## Hệ quả

- Người dùng / đối tác chọn, sửa, xóa từng nét như CAD thường; ⟳ không phá sửa tay.
- ~~Ctrl+Z sau khi sửa cấu kiện cần hai lần (bước tự vẽ lại + bước sửa) — như EditSync.~~ Đã sửa 10/11: `EditSync` gộp lệnh tự chạy vào thao tác của người dùng
  (Core `UndoGroups`, `EditSync.SendFollowUp`) — một Ctrl+Z lùi cả hai.
- Nhiều đối tượng hơn trong Model; ⟳ chỉ vẽ lại bộ có nguồn đổi (so `SourceHash`) khi tự chạy.
- Grip sửa trực tiếp trên hình triển khai (đổi cửa bằng grip trên mặt cắt…) là chặng sau; hiện grip chỉ sửa như nét CAD (được giữ như sửa tay).
