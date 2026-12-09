# 2026-12-07 — Claude Code (Opus 5.5) — V7a + V7b chuẩn hóa mở rộng

Nhánh / PR: `claude/v7-chuan-hoa`, PR #86 (xếp chồng trên PR #85 ← #84 ← #83)

## Người dùng yêu cầu
- "làm tiếp các kế hoạch V" → chặng V7 (chuẩn hóa mở rộng: xref / block / nét CAD).

## Người dùng đã chốt (trong chat — đã ghi vào `docs/specs/project/normalize.md`)
- V7-1: block đối tác → **tool tự mở tại chỗ** (như Mở block tầng), không REFEDIT / BEDIT.
- V7-2: "Tất cả các thao tác chuẩn hóa đều đồng bộ theo bước người dùng click chọn nét để hút layer, rồi quét chọn, trong vùng quét có đối tượng nào đúng layer nào vừa hút thì
  chuẩn hóa."
- V7-3: bước Cửa xử lý đa dạng nhất — cửa block, cửa nét rời, cùng hình mặt bằng khác mã; AI đề xuất cách giảm thời gian.
- V7-3b: hỏi thông số nhóm bằng **mini panel**; bấm một cửa → cả nhóm có viền nét đứt cam quanh từng cửa + tên ảo "mã + kích thước"; dòng lệnh có thêm / bớt cửa bằng quét (cửa
  trong nhóm → bỏ ra, cửa ngoài nhóm → thêm vào).

## Đã làm
- Spec mới `docs/specs/project/normalize.md` (4 câu + thiết kế + chặng V7a / V7b / V7c + "Kết quả V7a + V7b").
- V7a: `Cad/Interop/NormalizeScope`, Core `Project/NormalizeLayers` (+ test); 5 lệnh pick mẫu hỏi quét chọn (`WallCommands.FromPartnerLines / FromPartnerSeen`,
  `ColumnCommands.Xref`, `ProjectCommands.XrefGrid`); `CommandPlacements` nhóm `draw.normalize` còn 7 nút, `TPA_XREF_DONE / _CANCEL / _SCOPE` → `Elsewhere`; thanh đầu palette
  `Views/NormalizeBar` + `ViewModels/NormalizeBarViewModel` + `Services/NormalizeUiState` (phiên `XrefSession` báo đổi); style `Tpa.HeaderChip(.Accent)` trong `Dark.xaml`;
  `TPA_XREF_SCOPE` chỉ chạy trong tab xref của phiên.
- V7b: Core `Project/XrefDoorGroups.cs` (`XrefDoorClusters`, `XrefDoorCandidate`, `XrefDoorGroup`, `XrefDoorGroups`) + `XrefDoors.CreateType` tách từ `TypeFor`; lệnh
  `WallCommands.FromPartnerDoors` viết lại; mini panel `Services/DoorGroupPanelHost`, `ViewModels/DoorGroupQuickViewModel`, `Views/DoorGroupQuickPanel`.
- Tài liệu: free-drawing (lộ trình V7, câu mở), xref-normalize (ghi chú mở rộng), plan, glossary, CHANGELOG, HANDOFF, F 1463–1488, CLAUDE.md module Công trình / Tường / Cấu kiện.

## AI tự chốt (ghi ở spec)
- Phiên chuẩn hóa = thanh ở đầu palette, KHÔNG phải mini panel (mini panel nhường chỗ cho nhau + Esc đóng → sẽ biến mất giữa chừng).
- Thêm / bớt cửa bằng "bấm chỗ trống rồi quét" (GetPoint + GetCorner — như chọn ngầm của AutoCAD), không dùng GetSelection (cửa sổ trong tường khó bấm trúng nét đối tác).
- Dọn ngoài vùng (lệnh xóa nét) khóa vào tab xref của phiên vì nút nay hiện ở mọi tab bản vẽ.
- Nhóm khác chỉ vẽ ô xám + nhãn xám; chỉ nhóm đang chọn có nét đứt cam (nhẹ — mục 33).

## Kiểm tra
- Test Core: xanh (2026). Build 2021 + 2025: xanh. PR: xem trạng thái ở HANDOFF.
- Người dùng thử AutoCAD: CHƯA — AutoCAD của người dùng mở suốt phiên nên AI không chạy bản thử song song. Checklist F 1463–1488.

## Còn dở / việc tiếp theo
- V7c block mở tại chỗ (hướng làm ghi ở HANDOFF). Sau đó V8 (hỏi người dùng từng câu), V9, V2b.
