# 2026-12-10 — Claude Code (Opus 5.5) — Bảng cửa / Tag cửa quét được cửa xref

Nhánh / PR: `claude/bang-cua-quet-xref` (từ `main` sau PR #98)

Đầu phiên (cùng cuộc trò chuyện): PR #90 xung đột → gộp main (chỉ tài liệu). Phát hiện #92 → #97 merge vào nhánh cha sau khi nhánh cha đã vào main
→ 8 commit cửa không vào main → PR #98 `claude/gop-chuoi-cua` (đã merge).

## Người dùng báo
- Ảnh dòng lệnh "TP-Arch: vùng quét không có cửa — quét qua cửa tool vẽ hoặc cửa xref đã chuẩn hóa": "nút bảng thống kê cửa hiện tại không thể quét qua các
  đối tượng cửa thuộc mb xref".

## Gốc lỗi
- `ProjectCommands.DoorsIn` (dùng chung Tag cửa + Bảng cửa) chỉ lấy cửa xref khi BẢN CHÈN xref có trong vùng chọn. Quét trái → phải (Window) chỉ chọn thứ nằm trọn
  trong khung → bản chèn xref (cả mặt bằng) không lọt vào; vùng chọn chỉ có ký hiệu / dim của file tổng → không có cửa.
- Tái hiện: AutoCAD 2021 riêng (`fx/launch.ps1`) trên bản sao file KIMTON (chép từ G:, không ghi vào G:). Crossing: bản cũ vẽ được 10 mã / 11 cửa; Window cùng khung:
  bản đang cài kẹt (không có cửa), bản sửa vẽ 10 mã / 11 cửa (43 đối tượng được chọn).

## Đã làm
- `AskDoorSelection`: mục chọn theo Window / WPolygon → giữ khung (một lần mỗi khung) thành mục `ObjectId.Null` + khung.
- `DoorsIn`: mục vùng → mọi bản chèn xref, cửa có tâm trong khung; xref tách thành hàm `TakeXref` (tường ngữ cảnh chỉ thêm khi lấy được cửa từ bản chèn đó);
  ký hiệu cửa được quét → cửa của ký hiệu (cửa tool theo tường / cửa tự do, cửa xref theo mã có hậu tố bản chèn).
- Tài liệu: spec door-board, CHANGELOG, HANDOFF, F 1617–1619.

## Chưa kiểm / để lại
- Tag cửa quét trái → phải, quét qua ký hiệu (F 1619); bấm chọn / crossing vẫn như cũ (F 1618).
- Khung Window không chọn được đối tượng nào của file tổng → AutoCAD trả rỗng, lệnh vẫn thoát im (phải quét crossing).
- Lưu ý thử tự động: AutoCAD thử bị đóng cưỡng bức để lại `.dwl` cạnh bản sao → lần mở sau kẹt hộp thoại; xóa `.dwl` trước mỗi lần chạy.
