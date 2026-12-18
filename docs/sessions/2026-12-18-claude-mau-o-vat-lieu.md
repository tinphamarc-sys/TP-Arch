# 2026-12-18 — Claude (Opus 5.5) — Hình hatch ô vật liệu theo màu (ByLayer / màu riêng)

Nhánh / PR: `claude/mau-o-vat-lieu` (nền main e3fe5b0 = 0.5.2)

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn (bản 0.5.1 — ô layer còn một hàng), khung đỏ dưới tên tab: "bỏ không gian thừa này".
- "mặc định theo by layer, người dùng chỉnh màu thì theo màu".

## Đã làm
- Khoảng trống dưới tên tab: đã bỏ ở lượt 5 (PR #127, có trong 0.5.2) — chỉ cần cập nhật bản. Không sửa thêm.
- Hình hatch trên ô vật liệu và ô Mẫu hatch trong menu chuột phải vẽ bằng `SwatchColor` (ByLayer → màu layer hatch sẽ vào; màu riêng → màu đó; ByBlock / chưa biết → nét
  sáng cũ): `HatchPreviewRenderer.Render(pattern, ink)`, `HatchPreviewCache.GetBrush(name, ink)` (nhớ theo tên + màu), `Views/MaterialHatchConverter`,
  `AciBrushConverter.ToColor`. Bảng chọn hatch giữ nét sáng.
- Đổi màu ô layer → `SettingsViewModel.OnTileChanged` gọi `RefreshMaterialLayers` (trước chỉ khi đổi tên) → ô vật liệu ByLayer đổi màu ngay.
- Spec `settings/material-tiles.md` mục "Sửa 18/12"; F 1900–1902; CHANGELOG.

## Kiểm tra
- Test Core 2562 xanh; build 2021 + 2025 xanh.
- Ảnh dựng từ `SettingsView` thật ngoài AutoCAD (stub acdbmgd): ô màu riêng 1 → nét đỏ + chấm đỏ, ô ByLayer → nét màu A_Hatch (251); đổi màu ô A_Hatch 251 → 3 thì
  `SwatchColor` ô ByLayer = 3. Màu ACI trong ảnh là bảng giả lập, AutoCAD thật hơi khác.
- Trong AutoCAD: CHƯA (F 1900–1902).
