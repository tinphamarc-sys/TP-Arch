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

- Lượt 8 (28/11, "làm 2b"): N2b — mini panel cửa (Loại / Cao / Bậu, Đồng bộ = sửa mẫu | Riêng = ô này) bấm từ hình triển khai; ô cửa tự thêm bấm 2 mép (từ khóa T / lệnh
  `TPA_PARTNER_OPENING_ADD`, mép phải nằm trên nét tường đối tác), xóa bằng thùng rác. Soát bằng cad-api-reviewer (mã cửa trùng khi đổi loại / sau khi xóa → mã = số lớn nhất + 1;
  vẽ lại lúc REFEDIT; patch áp nhầm cửa khi bấm cửa khác; panel giữ số cũ sau U; chỉ số ô tự thêm lệch; mép bấm ngoài tường) và ui-reviewer ("Bỏ" xóa ô tay → thùng rác, chữ
  "bấm 2 mép" khó hiểu, dòng mờ lặp) — đã sửa hết. AI thử bằng chuột thật trong AutoCAD 2021 (spec "Ghi chú N2b"); học được: trong script .scr toạ độ gõ vẫn bị OSNAP bắt
  (OSNAPCOORD mặc định 2) → đặt OSNAPCOORD 1 đầu script. 1535 test, build 2021 + 2025. F 1103–1108.

- Lượt 9 (28/11, ảnh: "đã khai báo layer nhưng vẫn báo không thấy vùng kín"): tìm gốc bằng Core Console trên bản chép (block cửa sổ trong block `ta4` ở layer NH-CUA DI,
  người dùng chỉ DPG_A_Cửa đi) → khe tự khép (spec "Khe tự khép"). Thử trong AutoCAD riêng: lần 1 mất nửa phòng chữ L (khép cả lối 1100 tủ áo) → khe trống chỉ khi cần +
  block phủ bằng nhiều block; lỗi C#: `Segment2` là struct → `ReferenceEquals` luôn sai (bỏ phần tử theo vị trí). Người dùng đang mở AutoCAD thử của họ → không chạy
  THU-SONG-SONG (sẽ đóng PID đã ghi), dùng trình mở riêng `mylaunch.ps1` trong scratchpad. 1541 test, build 2021 + 2025. F 1109–1111.

- Lượt 10 (28/11, ảnh: "đang không chọn vào bước này được" + "nâng cấp nhận thêm thông tin cửa"): tái hiện trong AutoCAD riêng — bấm "Cửa sổ (S)" trong menu Dynamic Input gửi
  "C" (nhật ký dòng lệnh: "Invalid option keyword"); thử lệnh tạm 3 kiểu tên hiện → chỉ "S Cửa sổ" đúng ("(S) Cửa sổ" gửi rỗng = Enter). Sửa chung: Core `KeywordLabels` (test),
  Cad `PromptKeywords.AddKey`, 95 từ khóa / 25 file (mọi module), AGENTS.md mục 21 + cheatsheet. Bấm thử lại: được, tool hỏi tiếp mẫu cửa sổ tường trái (D2b_acd) — cửa sổ
  ở layer chưa chỉ đã được nhận (bản khe tự khép). Build 2021 + 2025. F 1112–1113.

## Còn dở / việc tiếp theo
- Người dùng thử F 1088–1108 trên bản chép của "File doi tac test.dwg".
- N3 trục đối tác + dầm ngầm; N4 kiểu "Vẽ lại".
