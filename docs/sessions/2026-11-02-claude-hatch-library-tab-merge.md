# 2026-11-02 — Claude Code (web) — bảng hatch + gộp thiết lập vào tab dùng nó

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau phát hành 0.2.1), PR mới

## Người dùng yêu cầu (2 ảnh tab Tiêu chuẩn + bảng chọn hatch có tên mẫu thành ô vuông)
1. Thiết lập cụ thể thuộc tab đã có thì tích hợp và rút gọn vào tab đó (tránh trùng chức năng) — vd. cửa, tag.
2. Bảng chọn hatch: nhận thêm hatch đã cài trên máy, có nút cài thêm thư viện hatch của người dùng.

## Đã làm
- Core `Hatching/PatLibrary` (+ test): giải mã .pat đúng mã chữ (BOM / UTF-8 / mã Windows của máy), tách thư viện thành `<tên>.pat`, nhận file một mẫu.
- Cad `HatchPatternCatalog`: đọc acadiso / acad + file một mẫu trong Support (`ACADPREFIX`) + `%AppData%\TPArch\Hatch`; `TypeOf` (Custom / PreDefined, dùng ở
  `EntityFactory.FillHatch`); `ImportLibrary` + thêm thư mục vào Support (COM qua phản chiếu, giải phóng COM trong finally).
- UI bảng chọn hatch: chân bảng Thêm thư viện + chữ mờ số mẫu + Hủy + Chọn; `HatchPreviewCache.Reset`. Settings `AcadHatchPicker` mở hộp chọn file (thư mục lần trước,
  file mới nhất).
- Loại cửa → bảng `TPA_DOOR_CATEGORIES` (Settings) + nút Loại cửa ở tab Cửa. Ký hiệu tag → tab Chú thích (`TagTilesViewModel`, `TagSymbolPreview` chuyển sang
  `TPArch.UI.Symbols`). Tab Tiêu chuẩn bỏ hai mục đó. Tab Chú thích làm lại theo mẫu giao diện (icon `Tpa.Icon.Dim` mới).
- Spec settings-tab + ui/README bảng chuyển chỗ, CHANGELOG, F 678–685, HANDOFF, plan, module CLAUDE.md.

## Người dùng đã chốt (trong chat)
- Thiết lập gắn với một tab → đặt trong tab đó, không lặp ở Tiêu chuẩn (đã có ở nguyên tắc giao diện 3; ghi spec settings-tab "Đã chuyển khỏi tab").

## Kiểm tra
- Test Core 916 xanh. Biên dịch thử sạch với AutoCAD 2025 thật; XAML đối chiếu khóa. Chưa nhìn giao diện thật (máy chủ Linux).

## Còn dở / việc tiếp theo
- Mẫu trong file thư viện nhiều mẫu đã nằm sẵn trong Support (không phải acad*.pat) chưa tự hiện — người dùng bấm Thêm thư viện chọn file đó.
- Các tab còn lại theo mẫu giao diện (Khung nhìn, Thống kê, Xuất bản, Nội thất, Đối tác).
