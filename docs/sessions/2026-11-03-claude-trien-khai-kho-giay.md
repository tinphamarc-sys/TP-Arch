# 2026-11-03 — Claude Code (web) — Triển khai phòng: khung giấy đè hình

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #42 + phát hành 0.2.4), PR mới.

## Người dùng yêu cầu
- Gửi ảnh (không kèm chữ) sau khi thử bộ triển khai 0.2.4: khung bản vẽ A3 nhỏ hơn bộ (mặt bằng + 4 mặt cắt xếp quanh), đè lên mặt cắt dưới.

## Đã làm
- Core `RoomDeployLayout.cs`: khổ chọn không vừa → thử bố trí khác (lưới 2 cột / hàng / quanh), `RoomDeployDrawing.Layout`; khổ gợi ý `DeploySheet.SuggestedPaper`,
  `PlacePaper / PlaceLandscape`; cảnh báo rõ; khoảng cách mặc định 10 mm giấy. Test mới `Chosen_Paper_Tries_Other_Layouts_Then_Suggests_Bigger_Paper`.
- Lệnh `TPA_ROOM_DEPLOY` đặt khung theo khổ đặt thật; xem trước vẽ tờ giấy đó (viền cam khi đổi khổ); dòng Khổ giấy ghi khổ sẽ dùng + bố trí tự đổi.
- Tài liệu: spec room-deploy (mục "Sửa sau thử"), CHANGELOG, HANDOFF, 2 dòng F mới.

## Kiểm tra
- Test Core 984 xanh; biên dịch thử module xanh. Người dùng thử AutoCAD: chưa.

## Còn dở / việc tiếp theo
- Còn chờ người dùng thử các mục F 695–706 (TK6–TK12) và báo lỗi khác nếu có.
