# 2026-11-27 — Claude Code — triển khai phòng trên nền đối tác (thiết kế + N1)

Nhánh / PR: `claude/trien-khai-nen-doi-tac` (đặt trên `claude/truc-pline-ma-du-an`, nhánh đó chưa merge) — PR chưa tạo (máy chưa đăng nhập GitHub)

## Người dùng yêu cầu
- Tư vấn + lên kế hoạch: cần bản vẽ triển khai phòng khi mặt bằng là file CAD của đối tác, chưa có dữ liệu BIM, chưa đúng chuẩn. Sau đó duyệt → làm.

## Đã làm
- Đọc bản sao file mẫu của đối tác bằng accoreconsole (không đụng AutoCAD của người dùng). Thử dò phòng trên nét thật (chương trình nháp ngoài repo) trước khi code.
- Spec `docs/specs/project/partner-base.md` (8 lựa chọn, chặng N1–N4, ghi chú N1).
- N1: Core `Project/PartnerBase.cs` + test; `RoomDeploy.PartnerBase`, nhóm "NEN" trong `RoomDeployRules.Build`; module Công trình `Services/PartnerBaseReader.cs`,
  `Commands/ProjectCommands.PartnerBase.cs`, `Views/PartnerHeightsDialog`, sửa `ProjectCommands.RoomDeploy.cs`, `Services/RoomDeployRenderer.cs`.
- Soát bằng agent cad-api-reviewer (5 lỗi + rủi ro: chép hỏng giữa chừng vẫn ghi dấu, nền không chép lại khi bản chèn đã dời, đối tượng tool trong block, ẩn / hiện layer,
  dấu quá nhạy / quá thô, quét lặp) và ui-reviewer (style ô bảng, lỗi theo ô) — đã sửa hết trừ: Polyline2d / 3d không chép, bảng chiều cao ghi cos ngay khi Lưu.

## Người dùng đã chốt (trong chat)
- 8 lựa chọn — ghi trong spec mục "Người dùng đã chốt" (câu 2 chọn mở thẳng file đối tác; câu 8 khi duyệt: dầm tự thiết lập ngầm theo trục + cột).

## Kiểm tra
- Test Core 1515 xanh. Build AutoCAD 2021 + 2025 xanh.
- Người dùng yêu cầu "tự mở file test lên test + sửa lỗi", cho dùng nửa màn hình: AI chạy AutoCAD thử riêng trên BẢN CHÉP "File doi tac test.dwg" (thiết lập layer ghi sẵn vào
  NOD bằng LISP, lệnh qua .scr, ảnh qua -PLOT PNG, dòng lệnh qua UI Automation / LOGFILE). Thử: P1 dò, P2 bấm góc, ⟳ không đổi gì. Sửa 4 lỗi (ghi ở spec "Ghi chú N1").
  `tools/thu-song-song.ps1` thêm `-Background` (AutoCAD thử mở thu nhỏ). Giữa chừng người dùng mở AutoCAD của họ → AI ngừng dùng COM (bám nhầm được), chỉ dùng script.
- Chưa tự thử: bảng chiều cao (cửa sổ WPF), sửa nét đối tác rồi ⟳ (F 1094).
- Lượt 6: người dùng thử, gửi 2 ảnh (đường bao gấp khúc / cắt vào tường → muốn thẳng, bao trọn tường ngoài) + muốn nét đứt sáng khi chọn phòng, nét sáng khi chỉ layer — đã làm (spec câu 9–11). AI thử bằng chuột / phím thật (SendInput) trên AutoCAD thử nửa phải màn hình; tìm + sửa lỗi viền văng xa do nắn cạnh xiên. 1521 test, build 2021 + 2025. F 1095–1098.

- Lượt 7 (28/11, "làm tiếp bước tiếp theo"): N2a — ô cửa theo khe tường + mẫu block hỏi một lần (Core PlaceOpenings, lệnh AskOpeningTypes); AI thử bằng phím thật (Enter / S) trong AutoCAD thử; tìm + sửa lỗi khung lệch hình (bản xem trước dựng từ phòng nháp ≠ bản vẽ thật → đổi khổ). 1529 test, build 2021 + 2025. F 1099–1102.

## Còn dở / việc tiếp theo
- Người dùng thử F 1088–1094 trên bản chép của "File doi tac test.dwg".
- N2 cửa theo mẫu block (hỏi một lần mỗi mẫu) + mặt cắt có cửa; N3 trục đối tác + dầm ngầm; N4 kiểu "Vẽ lại".
