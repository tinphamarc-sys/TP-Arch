# 2026-11-02 — Claude Code (web) — Triển khai phòng TK2 → TK5

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #40 (cùng TK1)

## Người dùng yêu cầu
- "làm hết các tk rồi test 1 lần" — làm liền TK2–TK5 trên cùng PR, người dùng thử một lần cuối.

## Đã làm
- **TK2**: Core `Project/RoomDeploy.cs` (`tpa.roomdeploy`), `RoomDeployLayout.cs` (`RoomDeployRules.Build`: mặt bằng phòng có dim + ký hiệu mặt đứng; mặt đứng
  cắt từ khối tường / cột / dầm / sàn — `SectionCutter.Build(…, maxDepth)` mới; cửa + mã, dim ngang / đứng, cos sàn / trần; xếp quanh / hàng ngang; chọn lại cạnh khi
  biên đổi) + `RoomDeployLayoutTests`. Cad `Services/RoomDeployRenderer` (chép mặt bằng thật + XCLIP, dim AutoCAD thật, ký hiệu cos theo tỷ lệ của bộ), ⟳ trong
  `ViewUpdater`, `ViewCategories.ForDataType("tpa.roomdeploy") = ""` (khung, không bị chép).
- **TK3**: tab Triển khai (`PaletteTabIds.Deploy`, icon `deploy`), `TPA_ROOM_DEPLOY` (tag phòng / polyline / khung có sẵn) → bảng `RoomDeployDialog` có xem trước
  `RoomDeployPreview` (vẽ chính `RoomDeployDrawing`). Dịch vụ Abstractions `IRoomBuilder` (Nội thất `RoomBuilderService`), `IWallBuilder` (Tường `WallBuilderService`:
  tường bao, sửa cửa giữ nách gần). `TpaCommandNames.RoomFromPolyline / WallAround`.
- **TK4**: mặt bằng theo kịch bản trong khung (chép theo hạng mục + `AddRoomOverlay`), "Đặt vào khung bản vẽ" (`SheetFit` + `ISheetPlacer`).
- **TK5**: Core `RoomDeployPresets` + `RoomDeployPresetTests`; `Services/RoomDeployPresetStore` (%AppData%\TPArch\RoomDeploy\presets.json), `RoomDeployFiles`
  (hộp chọn file nhớ thư mục); nhóm Mẫu trên bảng + tab.
- Thiết lập bảng nhớ trên máy (`ToolState` `deploy.*`).
- Tài liệu: spec room-deploy.md (TK2–TK5), ADR-0015 bổ sung (không vân tay khung, dịch vụ, sửa cửa trên bảng), plan, HANDOFF, CHANGELOG, CLAUDE.md 3 module,
  F 695–706.

## Quyết định kỹ thuật
- Khung triển khai KHÔNG đóng vân tay (như bản vẽ kịch bản) — không phải đối tượng BIM, ⟳ vẽ lại toàn bộ.
- Mẫu lưu kịch bản THEO TÊN (mã kịch bản khác nhau giữa các file).
- Đường nhìn mặt đứng ở nửa chiều sâu phòng tính bằng tia từ giữa cạnh (phòng chữ L không cắt ra ngoài phòng).

## Kiểm tra
- Test Core 967 xanh; biên dịch thử sạch (AutoCAD 2025, stub XAML); khóa resource XAML đối chiếu Dark.xaml. Chưa thử trên AutoCAD (F 689–706).

## Còn dở / việc tiếp theo
- Người dùng thử F 689–706, gửi ảnh lỗi.
- Sau: mặt bằng điện + thư viện ký hiệu điện; bấm cửa trên mặt đứng → mini panel cửa; mặt đứng trải phẳng tường cong; hốc / tủ âm.
