# 2026-10-28 — Claude Code (web) — Hình tạm cửa khi Tab + hình mẫu kiểu tường

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #29 merge), PR mới.

## Người dùng yêu cầu (ảnh có ghi chú đỏ)
1. "Kiểm tra khi Tab cửa nét ảo bị ẩn mất" — đặt cửa, bấm Tab để gõ khoảng cách → cửa tạm + dim tạm biến mất, chỉ còn ô số.
2. "Nâng cấp icon tường phản ánh đúng thiết lập của tường về cấu tạo: nét vữa, hatch…"
3. "Nên dời icon tường qua phải, trường hợp tên dài dính chữ" (20_T230, 20_T110 đè lên hình).

## Đã làm
1. Tab là từ khóa của jig → `ed.Drag` kết thúc → hình jig mất. Sửa: trước khi mở ô số, vẽ lại cửa + dim bằng entity tạm (`TransientPreview`)
   qua `OpeningPlacementJig.Freeze(phía dim đang gõ)`; dim đang gõ tô cam; Tab trong ô → vẽ lại với dim bên kia cam; đóng ô → xóa. Code vẽ dùng chung
   cho jig và hình đứng yên (`ISketch`: `WorldSketch` / `FrozenSketch`). Bài học ở `docs/api-cheatsheet/pitfalls.md`.
2. `WallTypeSwatch`: hatch theo ĐÚNG mẫu của vật liệu (đọc acadiso.pat / acad.pat như bảng chọn hatch — `HatchPreviewCache.Find`, Core
   `HatchPreviewGeometry`; khoảng nét ~3.5 px để thấy hoa văn ở ô nhỏ; SOLID tô đặc; vật liệu không hatch → trống); dải vữa mỗi mặt (tối thiểu 2 px vì vữa
   15 mm ≈ 1 px), mặt ngoài vữa ngoài nhà nét đậm; mép lõi nét đậm. Chú thích rê chuột: dày · vật liệu · trát · mô tả. Danh sách dựng lại khi đổi vật liệu
   (⚙) hoặc kiểu (`WallTypeItem.Signature`).
3. Tab Tường: mã cột co giãn + cắt "…", hình 64 × 22 bám phải, bề dày cột cố định; mini panel: mã `MinWidth` thay `Width` cố định.

## Kiểm tra
- Biên dịch thử (stub XAML, cả Host): sạch, không cảnh báo mới. Core không đổi.
- Chờ người dùng thử F 578–580.

## Lần 2 (người dùng thử nhánh, gửi ảnh)
- "Ô nhập dim nhảy lên góc trên bên trái": hình tạm đã giữ được, nhưng ô số (hỏi trong lệnh, `DimInputBox.Ask`) bị AutoCAD đặt lại vị trí —
  `Application.ShowModalWindow(window)` mặc định nhớ / khôi phục vị trí cửa sổ (mọi `Window` chung một khóa) và cửa sổ bắt đầu ở −10000.
  Sửa: `ShowModalWindow(MainWindow.Handle, window, false)`; chỗ ban đầu đã gần đúng (pixel / DPI hệ thống); đặt lại ở `ContentRendered`.
- "Icon tường demo hiển thị đúng kiểu hatch đã thiết lập": nguyên nhân khả dĩ — danh sách mẫu hatch đọc lúc palette vẽ đầu tiên (AutoCAD vừa mở) rỗng và
  bị nhớ mãi (`HatchPatternCatalog`, `HatchPreviewCache`) → mọi kiểu vẽ gạch chéo chung. Sửa: không nhớ danh sách rỗng / ảnh null; mẫu dự phòng Core
  `BuiltInHatchPatterns` (ANSI31/32/33/37/38, CROSS, NET, NET3, LINE, SQUARE, DOTS, BRICK, AR-B816/B88/BRSTD, AR-CONC, AR-SAND, GRAVEL, HONEY, INSUL — có test);
  hoa văn trên hình thưa hơn (4.5 px).
- Test Core 827 xanh; biên dịch thử sạch. Chờ thử F 578–582.

