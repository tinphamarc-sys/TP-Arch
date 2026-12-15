# 2026-12-15 — Claude (web) — Giao diện kiểu C (giai đoạn 1: diện mạo)

## Người dùng yêu cầu

- Ảnh tab Vẽ: "các nút này đang bị nhỏ, và kém nổi bật … nút hình chữ nhật, ngoài icon nên có thêm tên ngắn gọn cỡ 2 chữ … mix màu nhấn của các nút … gửi tôi xem demo trước".
- ~60 lượt chỉnh trên demo (artifact): 3 / 4 / 5 / 6 cột, vuông / chữ nhật, cỡ chữ, màu từng nhóm tab Vẽ, icon (tường, cửa, dầm, sàn, phòng, đồ, trục, trần mặt cắt, gộp / tách
  rời…), logo compa T + A, Tiêu chuẩn sau Dự án, tab Tiêu chuẩn hút / gán, tỷ lệ 1/100, Đặt tên theo mẫu, ghim "hệ chung" lưới / cao độ, mini panel + bảng mở rộng đồng bộ.
- Chốt: "duyệt kiểu C, mini panel, bảng mở rộng, bắt đầu code".

## Đã làm (giai đoạn 1 — chỉ diện mạo, không đổi lệnh)

- Core: `PaletteTones` (màu nhóm theo theme + nền dịu pha Surface, test tương phản), `ThemeColor.Mix`; `CommandGroup.Tone / Compact`, `CommandButton.Label` (chữ ngắn — test
  ≤ 2 chữ); thứ tự nhóm: Vẽ Sửa xuống cuối (nhỏ, đóng); Triển khai Bản vẽ → Chú thích → khối module (30 / 40 / 50) → 3D (100).
- UI: `TpaPalette.Tone`; `CommandBar` dựng nút kiểu C (ô icon + chữ, nút đầu nổi bật, UniformGrid 3 / 4 cột); style `Tpa.CommandTile`, `Tpa.TabTile(.Lead)`, `Tpa.TileChip / TileIcon /
  TileText`; `Collapse.Header` + `Tpa.Section` = tên nhóm màu + vạch + ▾ (bỏ khung thẻ); đầu palette logo compa + "TP Arch" (cao 48); icon trước tên tab; mini panel nền Surface, icon
  trong ô cam nhạt; 21 icon mới / vẽ lại từ demo.
- Module: Tiêu chuẩn → chặng Thiết lập, order 15 (ngay sau Dự án); nút Trục & Cos / Dự án (template) / Xuất bản / Đối tác chuyển sang `Tpa.TabTile`.
- Docs: ADR-0028, design-system mục 9, plan UI6, CHANGELOG, F 1756–1763.

## Soát (agent ui-reviewer) → đã sửa

- Chữ trên nút trong StackPanel ngang không bao giờ "…" → DockPanel; palette tối thiểu 300 px chỉ còn ~30 px chữ ở 3 cột → `TileGrid` tự đổi 2 / 3 cột (Sửa 3 / 4).
- `Tpa.Section` chưa viết hoa / cỡ khác `Collapse.Header` → `Tpa.UpperCase` + 11 px; tab Dự án bỏ khung thẻ → `Tpa.Section`; icon mini panel `Stretch=None` + thu 0,85, ô icon ẩn
  khi không có icon; thanh icon dọc không lấy focus; bỏ `LogoIcon`; chú thích nút ngắn lại.

## Kiểm

- `dotnet test tests/TPArch.Core.Tests` xanh; biên dịch Cad / UI / Host (net48, AutoCAD giả lập) 0 lỗi; XAML đã sửa đọc được (XML). **Chưa thử trong AutoCAD** — F 1756–1763.

## Để sau (giai đoạn 2 — chức năng, phải hỏi người dùng từng câu + spec)

- ⚙ Tiêu chuẩn: nút layer / vật liệu bấm là gán cho đối tượng đang chọn, Hút, thông số dãn nét / tỷ lệ hatch trên từng dòng, tỷ lệ 1/100 tự đổi thông số, cỡ chữ mm giấy.
- Đặt tên theo mẫu ({DA}-{TANG}-{SO}…). Ghim "hệ chung" lưới / cao độ. Thông tin khung tên ở tab Dự án; nút Khung tên + Ký hiệu ở Triển khai › Chú thích (bỏ Mẫu cắt / khối Ký hiệu,
  bỏ Khung tên ở Xuất bản). Bỏ Bảng cao độ. Thanh tên bảng giữa màn hình tự vẽ (ô icon + ×). Nút mắt / Theo tầng đang bật = cam đặc (hiện chỉ đổi màu icon).
- Câu còn treo: tên layer trên nút có giữ "A_" không.
