# Grip (kéo điểm) tường và cửa (R2e)

Trạng thái: **đã viết code, chờ build**.

## Hành vi

- Bấm chọn tường → grip ở **mỗi đỉnh đường vẽ** (hai đầu + các góc) và ở **tâm mỗi cửa** (trên tim thân tường). Grip chèn của block bị ẩn
  (dời cả tường vẫn dùng MOVE).
- Kéo grip đỉnh: hình xem trước hai mép tường (màu cyan) theo con trỏ; snap / ortho / gõ khoảng cách của AutoCAD vẫn dùng được.
  Thả → đầu / góc tường dời tới đó; **cửa giữ nguyên chỗ trên bản vẽ** (station tính lại), không trượt theo đầu tường.
- Kéo grip cửa: cửa trượt dọc tường tới điểm chiếu của con trỏ (kẹp trong chiều dài tường); cửa chồng cửa / ra ngoài nách → báo, không đổi.
- Thả xong tự trim giao + cập nhật bảng thống kê. ESC khi đang kéo → không đổi gì.

## Cách làm

- `Services/WallGripOverrule` (GripOverrule trên BlockReference, chỉ tác động khi đối tượng mang dữ liệu `tpa.wall`): GetGripPoints thêm
  `WallGrip`; MoveGripPointsAt KHÔNG sửa BlockReference (block ẩn danh dùng chung với bản sao lúc rê) — chỉ ghi lần kéo vào danh sách chờ
  + vẽ hình xem trước bằng TransientPreview.
- Lệnh GRIP_* của AutoCAD kết thúc → gửi `TPA_WALL_GRIPAPPLY` (UsePickSet | Redraw — giữ lựa chọn): áp `WallGripRules.MoveVertex /
  MoveOpening` (Core, có test), kiểm tra hợp lệ, vẽ lại, AutoJoin. GRIP_* bị hủy → xóa danh sách chờ + hình xem trước.
- UNDO: một lần UNDO hoàn lại lần kéo (lệnh GRIP_STRETCH của AutoCAD không đổi gì).
