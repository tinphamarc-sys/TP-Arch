# 2026-12-17 — Claude (Opus 5.5) — Gõ ngay trong menu chuột phải, mũi tên ›, ô layer A–Z (tab ⚙ Tiêu chuẩn)

Nhánh / PR: `claude/go-trong-menu` (nền main 111d618)

## Người dùng yêu cầu (ảnh thử sau lượt 6)
- Ảnh menu chuột phải ô vật liệu: "tôi muốn nhập trực tiếp trong bảng luôn được không".
- Ảnh menu con Layer: "lỗi giao diện" — mũi tên › bên phải "Theo hatch" bị cắt nửa.
- Ảnh nhóm Layer: "sắp xếp các nút theo thứ tự từ a-z".

## Gốc
- ContextMenu / Popup WPF không bao giờ được kích hoạt → trong AutoCAD phím chạy ra dòng lệnh (lượt 4 thử SetFocus không đủ, lượt 6 né bằng ô gõ trên ô). Cửa sổ WPF tự
  `Activate()` thì nhận phím (ô đổi tên mini panel 09/12 đã chạy) → menu làm bằng Window.
- Mũi tên: `Tpa.MenuItem` vẽ chevron (lưới 20) với `Stretch="None"` trong ô 12 × 12 → bị cắt nửa dưới.

## Đã làm
- UI `Controls/MenuWindow` (Window không viền, chủ = cửa sổ gốc của palette, đặt ở con trỏ trong vùng làm việc của màn hình đó, Activate; Deactivated / Esc = đóng; nút thường bấm
  xong đóng; nút có ContextMenu = menu con bên phải, chọn xong đóng cả menu). Dark.xaml: `Tpa.MenuRow`, `Tpa.MenuFieldRow`, `Tpa.MenuField`; chevron `Tpa.MenuItem` co 6 × 10;
  `Tpa.ContextMenu` cuộn khi dài (420).
- Module Settings: `LayerMenu` / `MaterialMenu` thành DataTemplate cho `MenuWindow` (mở ở `OnTileMenu`); ô gõ → `MaterialRowViewModel.ApplyField`,
  `LayerTileViewModel.ApplyName` / `ApplyTransparency` (chưa gõ gì → không đổi); bỏ ô gõ trên ô của lượt 6, `RenameCommand`, `Edit*Command`.
- Core `Settings/NaturalOrder` (chuyển từ `DoorBoards`, so dãy số dài không tràn), `LayerGroups.SortByName` — test thêm 3 ca.

## Kiểm tra
- Test Core 2528 xanh; build 2021 + 2025 xanh.
- Harness ngoài AutoCAD (giao diện thật): mở menu (cửa sổ active), gõ "2,5" + Enter → 2.5 + đóng; "abc" → giữ số cũ, ô hiện lại "0"; Esc → không đổi; rời ô → ghi; trong suốt 45;
  menu con Layer mở (20 dòng), chọn → đóng; đổi tên layer → xếp lại A–Z. Ảnh menu vật liệu / layer / layer dim (✓, ›) đã soát.
- Trong AutoCAD: CHƯA (F 1885–1891) — phím thật chỉ kiểm được trong AutoCAD.
