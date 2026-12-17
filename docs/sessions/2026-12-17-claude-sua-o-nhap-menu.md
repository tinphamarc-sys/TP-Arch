# 2026-12-17 — Claude (Opus 5.5) — Sửa ô nhập số ở menu chuột phải (tab ⚙ Tiêu chuẩn)

Nhánh / PR: `claude/sua-o-nhap-menu` (nền main 4a7e4d7)

## Người dùng yêu cầu
- "kiểm tra lại chức năng nhập số trong các bảng khi chuột phải vào các nút vd như nút vật liệu đang lỗi không cho nhập số, rà soát lại các tab còn lỗi thì sửa luôn".

## Gốc lỗi
- Lượt 4 đặt ô nhập (TextBox) TRONG dòng ContextMenu; menu là cửa sổ nổi riêng — trong AutoCAD phím không vào ô (chạy ra dòng lệnh). `SetFocus` Win32 cho menu khi bấm ô
  không đủ. Ô gõ trên palette (lọc, đổi tên layer, đổi tên bộ) thì gõ được (PaletteSet `KeepFocus`); mini panel là cửa sổ WPF `Activate()` trước khi gõ.
- Rà toàn bộ XAML: ContextMenu / Popup chỉ có ở `SettingsView` (2 menu) và `ShareChip` (popup không có ô nhập). → chỉ 5 ô lỗi: Trong suốt (layer); Tên, Mã, Mật độ, Góc
  (vật liệu).

## Đã làm
- Core `Settings/TileFieldInput` (`TryNumber` nhận "2,5" / đơn vị, `TrySpacing` > 0, `TryAngle` quy ±360, `TryTransparency` làm tròn + kẹp 0–90, `Format`) — test
  `TileFieldInputTests` (21 ca).
- Module Settings: menu chỉ còn dòng bấm có giá trị chữ mờ; `MaterialRowViewModel.BeginEdit / CommitEdit / CancelEdit` (+ `SpacingText`, `AngleText`),
  `LayerTileViewModel.StartTransparencyEdit / CommitTransparency` (+ `TransparencyLabel`); ô gõ trên ô (style `TileField`, `FocusWhenVisible`), phím Enter / Esc / bấm
  ra ngoài ở `SettingsView.OnTileFieldKeyDown / OnTileFieldLostFocus`, số sai → thông báo. Bỏ `MenuField`, `OnMenuField*`, P/Invoke `SetFocus`.
- api-cheatsheet `pitfalls.md`: không đặt ô nhập trong ContextMenu / Popup của palette.

## Kiểm tra
- Test Core 2525 xanh; build 2021 + 2025 xanh; ảnh dựng từ XAML thật: menu vật liệu / layer mới, ô gõ Mật độ / Tên trên ô vật liệu, ô Trong suốt trên ô layer (ô gõ nhận
  focus + chọn sẵn chữ; mở ô khác → ô trước tự ghi).
- Trong AutoCAD: CHƯA (F 1881–1884) — gõ phím thật chỉ kiểm được trong AutoCAD.
