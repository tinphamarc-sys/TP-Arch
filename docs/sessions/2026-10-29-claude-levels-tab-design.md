# 2026-10-29 — Claude Code (web) — Làm lại giao diện tab Trục & Cos + bảng Tầng & cao độ

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #32 merge), PR mới.

## Người dùng yêu cầu (ảnh tab Trục & Cos + bảng Thiết lập tầng)
- "Review và thiết kế đẳng cấp … dựa vào các quy tắc chung để nâng cấp tab."

## Review (lỗi so với nguyên tắc AGENTS.md)
- Tóm tắt tô chữ cam như nút (màu chỉ để phân nút chính / xóa — mục 19); nút chữ không icon (mục 11); 3 nút lưới chữ chen chúc.
- Bảng tầng: nhiều chữ giải thích dài; nhãn / ô lệch cột; ô "Cao dầm mặc định" bị đẩy ra ngoài (mất ô nhập); nút Lưu không phải nút chính; ô "Tầng đang vẽ"
  lặp với ô đầu khung (mục 14); chú giải màu là đoạn chữ dài.

## Đã làm
- Tab (`Views/LevelsGridView.xaml`): nút chính cam có icon mỗi nhóm; tóm tắt mờ; bảng tầng có tiêu đề cột, số Consolas, dòng đang vẽ nền nhấn nhạt; hàng "SỬA"
  icon cho lưới; ảnh xem trước khung viền. `ProjectViewModel.LevelsSummary` gọn ("2 tầng · ±0.000 → +3.600 · dầm 400").
- Bảng (`Views/LevelsDialog.xaml`): thẻ Tạo nhanh nhãn thẳng cột + đơn vị, ví dụ vào chú thích; thanh Danh sách tầng (Dầm + icon thêm / xóa); cột số căn phải;
  Xem trước + tóm tắt cùng hàng, chú giải màu trong ô bản vẽ; chân bảng Hủy + Lưu (chính). Bỏ ô Tầng đang vẽ trong bảng.
- Icon mới `Tpa.Icon.Levels / AddAbove / AddBelow / Axis / Check / Plan` (Dark.xaml). Quy tắc chung cho bảng giữa màn hình → AGENTS.md mục 19. Spec
  `docs/specs/project/README.md` "Giao diện làm lại". Biên dịch thử sạch.

## Còn lại
- Chờ người dùng thử F 627–633. Bảng lưới (`TPArch.UI.Grids.GridDialog`) nên làm lại theo cùng mẫu ở lần sau.

## Lần 2 — tab Cấu kiện + bảng Kiểu cột / dầm / sàn / lanh tô (ảnh 29/10, cùng yêu cầu "thiết kế đẳng cấp")
- Review: nút chữ không icon, "Đặt cột" chỉ tô chữ cam (không phải nút chính đặc), đoạn chữ hướng dẫn dài dưới mỗi danh sách, danh sách kiểu không có hình
  (nguyên tắc 19: mã → hình → số), bảng kiểu: hai nút chữ "+ Kiểu mới / − Xóa" ở đáy, nút "Lưu & cập nhật cột" chữ cam, mô tả xem trước dài.
- Làm: `ComponentsView.xaml` (nút chính có icon mỗi nhóm, nút phụ có icon, danh sách dùng chung `TypeRow` + `Views/SectionSwatch` mới, hướng dẫn vào chú thích);
  `ColumnTypeItem` / `BeamTypeItem` / `SlabTypeItem` thêm Shape / SectionA / SectionB / Size / Description; 3 bảng kiểu + bảng Lanh tô theo mẫu bảng giữa màn
  hình (icon thêm / xóa ở tiêu đề, hình trong dòng, Hủy + Lưu chính). Icon mới Column / Beam / Slab / Table / Lintel / Add. Spec components README. Chờ thử F 634–637.
