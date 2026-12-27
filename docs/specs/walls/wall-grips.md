# Grip (kéo điểm) tường và cửa (R2e)

Trạng thái: **đã viết code, chờ build**.

## Hành vi

- Bấm chọn tường → grip ở **mỗi đỉnh đường vẽ** (hai đầu + các góc) và ở **tâm mỗi cửa** (trên tim thân tường). Grip chèn của block bị ẩn
  (dời cả tường vẫn dùng MOVE).
- Kéo grip đỉnh: hình xem trước hai mép tường (màu cyan) theo con trỏ; snap / ortho / gõ khoảng cách của AutoCAD vẫn dùng được.
  Thả → đầu / góc tường dời tới đó; **cửa giữ nguyên chỗ trên bản vẽ** (station tính lại), không trượt theo đầu tường.
  Kéo một đầu tường về đầu kia của chính nó (tay nắm đỉnh, nét tim, hoặc mép đầu tường của hình) → tường kín, góc liền (24/12, `WallGripRules.CloseLoop`); tường tắt trim giao
  thì chỉ khi hai đầu trùng nhau.
- Kéo grip cửa: cửa trượt dọc tường tới điểm chiếu của con trỏ, dừng sát nách / sát cửa bên cạnh; con trỏ qua hẳn nửa bên kia cửa đó thì nhảy sang bên kia (24/12 — trước đó chồng cửa thì báo rồi trả về chỗ cũ).
- **Kéo grip cửa ra xa tường (24/12)**: con trỏ cách tim tường hơn số lớn nhất trong ba số (1,5 lần bề dày tường, nửa bề rộng cửa, 2 lần sai số bấm) → cửa rời tường. Gần tường khác thì hút vào tường đó như lúc Đặt cửa
  (cùng Bước, Giữa, Cách nách); không thì theo con trỏ, thả ra là cửa đứng riêng. Đưa con trỏ về gần tường cũ → trượt dọc tường như thường. Kết quả y như lệnh MOVE (`door-free-place.md` phần 4), Ctrl+Z một lần.
  Không thêm tay nắm mới (người dùng chốt 22/12, câu 6).
- Hình tạm khi kéo cửa vẽ đủ cánh + cung ở chỗ sẽ nằm.
- Thả xong tự trim giao + cập nhật bảng thống kê. ESC khi đang kéo → không đổi gì.

## Cách làm

- `Services/WallGripOverrule` (GripOverrule trên BlockReference, chỉ tác động khi đối tượng mang dữ liệu `tpa.wall`): GetGripPoints thêm
  `WallGrip`; MoveGripPointsAt KHÔNG sửa BlockReference (block ẩn danh dùng chung với bản sao lúc rê) — chỉ ghi lần kéo vào danh sách chờ
  + vẽ hình xem trước bằng TransientPreview.
- Lệnh GRIP_* của AutoCAD kết thúc → gửi `TPA_WALL_GRIPAPPLY` (UsePickSet | Redraw — giữ lựa chọn): áp `WallGripRules.MoveVertex /
  MoveOpening` (Core, có test), kiểm tra hợp lệ, vẽ lại, AutoJoin. GRIP_* bị hủy → xóa danh sách chờ + hình xem trước.
- UNDO: một lần UNDO hoàn lại lần kéo (lệnh GRIP_STRETCH của AutoCAD không đổi gì).
- Cửa rời tường: Core `DoorGripDrag.Drop` tính chỗ sẽ nằm (dùng lại `OpeningPlacementSolver` + `StandingDoors.Attach`) → `PendingGrip.Drop`; thả ra thì `WallCommands.DropDoors` dời block cửa như MOVE rồi
  `RunSync`. Tường bên cạnh đọc một lần cho cả lần kéo, chỉ khi cửa thật sự rời tường.
