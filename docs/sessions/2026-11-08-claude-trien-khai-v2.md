# 2026-11-08 — Claude Code (Opus 5.5, T3 Code trên PC) — Triển khai phòng workflow v2: V1 + V2

Nhánh / PR: `claude/room-deploy-v2` (đặt trên `claude/jolly-feynman-2xr104` vì nhánh đó còn 18 commit chưa vào `main` — PR #48 merge trước).

## Người dùng yêu cầu
- Gửi kế hoạch "Room BIM Generator v2" (soạn với Antigravity, file `room-deploy-workflow-v2.md` ngoài repo): workflow 2 bước — chọn Mẫu → bấm 1 điểm trong phòng,
  tự lấy thông thủy; mặt bằng gốc 4 thành phần; 3 mini panel; bản vẽ chi tiết theo mẫu. "bắt đầu triển khai" → làm Chặng 1 + 2.

## Người dùng đã chốt (trong chat, hỏi từng câu — đã ghi vào spec `docs/specs/project/room-deploy.md` mục "Workflow v2")
- Bấm điểm → không mở bảng; gõ B trong lệnh = bật / tắt mở bảng (nhớ), C = chọn tag / polyline / khung như cũ.
- Tên phòng mới = ô "Tên phòng mới" của Mẫu (trống = "Phòng"); phòng có sẵn giữ tên.
- Vẫn bấm thêm một chỗ đặt cho bộ triển khai.

## Đã làm
- Core `Project/RoomDeployPresets.cs`: `RoomDeployPreset.RoomName` (khóa `roomName`), `RoomDeployPresetRules.NewRoomName`, `DefaultRoomName`, `FromDeploy(…, roomName)`;
  test `RoomDeployPresetTests` (2 test mới: tên mặc định, JSON + file cũ, Apply không đổi tên phòng).
- Abstractions `IRoomBuilder.FindBoundary(point, levelId, out error)`; module Nội thất `RoomBuilderService.FindBoundary` (dùng `RoomRenderer.FaceLines` + `RoomRules.FindBoundary`
  như Đặt phòng); `CreateRoom` không còn ép `FixedBoundary = true` (bên gọi đặt — polyline vẫn cố định, bấm điểm theo tường).
- Module Công trình `Commands/ProjectCommands.RoomDeploy.cs`: vòng hỏi điểm + từ khóa B / C, `PickTarget`, `FromPoint`, `DraftRoom`; nhánh không bảng dùng
  `RoomDeployDialogViewModel.TryBuild()` không hiện cửa sổ; tham số mới `presetToRoom` của VM (phòng có sẵn + không bảng → mẫu không đổi thông số phòng).
- Tab `Views/DeployView.xaml` + `ViewModels/DeployTabViewModel.cs`: bỏ nút Phòng / Tường bao, danh sách mẫu chọn một chạm (`ActivePreset` = `DefaultName`), dòng
  "Thiết lập lần trước", chữ mờ mẫu đang dùng, thông báo khi xóa mẫu. Bảng: ô "Tên phòng mới" (`PresetRoomName`) trong thẻ Mẫu.
- Soát bằng agent `cad-api-reviewer` + `ui-reviewer`, đã sửa: ListBoxItem `Focusable=False` làm hỏng chọn bằng chuột; ghi đè im lặng thông số phòng có sẵn; lời
  nhắc "gõ B" sau khi lệnh đã kết thúc (sẽ chạy BLOCK); `AllowNone` cho Enter / Space; chọn nhầm đối tượng ở C → hỏi lại; chọn mẫu không dựng lại danh sách.
- Tài liệu: spec room-deploy (mục Workflow v2), plan (dòng TK), HANDOFF, CHANGELOG, glossary (Mẫu đang dùng, thông thủy), F 760–767.

## Kiểm tra
- Test Core: xanh 1081. Build Windows AcadVersion 2025 + 2021: 0 lỗi, không cảnh báo mới ở file sửa. Người dùng thử AutoCAD: chưa (F 760–767).

## Còn dở / việc tiếp theo
- V3 mặt bằng gốc 4 thành phần (nét đứt bao phòng `CalloutBox` độc lập thông thủy, ký hiệu trích đoạn + leader), V4 3 mini panel, V5 bản vẽ chi tiết theo mẫu —
  hỏi từng câu trước khi code.
- Góp ý ui-reviewer chưa sửa (có sẵn từ trước): `RoomDeployDialog.xaml` khai báo lại `BoolToVisibility`, chân bảng chưa dùng `Tpa.Dialog.Footer` / `Tpa.Dialog.Cancel`;
  nhãn "Tên phòng mới" chưa thẳng cột nhãn 110 px.
