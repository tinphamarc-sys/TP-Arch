# ADR-0013: Phím tắt người dùng — gõ tắt ghi vào acad.pgp, phím trong lệnh chặn ở PreTranslateMessage

Trạng thái: Đã chốt (2026-10-27). Người dùng yêu cầu thao tác dùng liên tục gán được phím tắt "như lệnh tắt AutoCAD", và phím trong lệnh nằm trong
tầm tay như CAD / Revit (Space kết thúc). Spec `docs/specs/ui/shortcuts.md`.

## Bối cảnh

Lệnh TP-Arch là `TPA_…` (dài). AutoCAD chỉ nhận gõ tắt từ acad.pgp. .NET không đăng ký được lệnh động nếu không dùng `Autodesk.AutoCAD.Internal`
(bị cấm, quy tắc 4).

## Quyết định

- **Gõ tắt** lưu ở `%AppData%\TPArch\shortcuts.json` (nguồn chuẩn, đi theo hồ sơ dự án `.tpaproj`). Mỗi lần lưu / khởi động thấy khác, ghi vào
  **acad.pgp** (file AutoCAD tìm thấy đầu tiên trong đường dẫn hỗ trợ):
  - chỉ trong khối có dòng mở / đóng đánh dấu TP-Arch, đặt ở CUỐI file (gõ tắt cuối file thắng);
  - phần của AutoCAD giữ nguyên từng byte (đọc / ghi Latin-1);
  - sau đó đặt `RE-INIT = 16` để AutoCAD nạp lại.
- **Không** dùng sự kiện `Document.UnknownCommand`: AutoCAD vẫn in "Unknown command" mỗi lần gõ — không chuyên nghiệp.
- **Phím một chạm trong lệnh** (lật, vào / ra, đổi đường vẽ, gõ khoảng cách…): chặn WM_KEYDOWN ở `Application.PreTranslateMessage` (`KeyHook`).
  - Mã phím đọc từ shortcuts.json (`ToolActions`).
  - Không bao giờ chặn Space / Enter / Esc.
- Gỡ TP-Arch: khối trong acad.pgp còn lại. Trỏ tới lệnh không còn thì AutoCAD báo không biết lệnh. Không hại gì; xóa tay đoạn có đánh dấu, hoặc lưu bảng
  Phím tắt với mọi gõ tắt rỗng.

## Hệ quả

- Gõ tắt hoạt động như lệnh tắt AutoCAD thật: có gợi ý tự động, dùng được ở mọi bản vẽ.
- Ghi vào file của người dùng ngoài %AppData%\TPArch → luôn chỉ trong khối có đánh dấu, có test Core `ShortcutTests`
  (`MergePgp` / `ParsePgp`).
