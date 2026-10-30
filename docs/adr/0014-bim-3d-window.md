# ADR-0014: Cửa sổ mô hình 3D riêng (WPF 3D) chỉ là hình chiếu của dữ liệu BIM; sửa / kéo trong 3D đi qua lệnh TPA_* của module

Trạng thái: Đã chốt (2026-10-30). Người dùng yêu cầu một vùng mô hình 3D riêng, sáng như Revit / SketchUp, xoay mượt, chạy song song bản vẽ, lọc theo
hạng mục / tầng / phòng / trích đoạn, sửa hai chiều 3D ↔ CAD và **kéo dời ngay trong 3D**; từ mô hình ra hồ sơ kiến trúc / nội thất (mặt đứng, mặt cắt có
hatch vật liệu, khai triển, bảng hoàn thiện). Người dùng chốt 30/10: làm chặng M ngay (trước phần còn lại của lộ trình), cửa sổ riêng nổi, bản đầu có kéo
dời. Spec `docs/specs/model3d/README.md`.

## Bối cảnh

- 3D cũ (R5c) = Solid3d trong Model + đổi góc nhìn ISO: chậm, không lọc, không chọn / sửa được theo BIM.
- ADR-0004: không thêm thư viện ngoài khi chưa có ADR (plugin chung tiến trình, không binding redirect).
- ADR-0011: chỉ đối tượng AutoCAD chuẩn trong DWG; dữ liệu JSON là nguồn chuẩn; không ghi đè im lặng sửa của đối tác.

## Quyết định

- **Hiển thị**: WPF 3D có sẵn của .NET (`Viewport3D`) — không thêm gói NuGet, chạy cả net48 (AutoCAD 2021–2024) và net8 (2025–2026).
  - Mỗi đối tượng một `GeometryModel3D`; lưới tam giác + vật liệu Freeze, dùng lại theo màu.
  - Toạ độ trừ gốc giữa mô hình (số nhỏ cho độ chính xác float).
  - Camera quay quanh tự viết (Core `Bim3dCamera`); kính vẽ sau cùng.
  - Khung nhìn luôn nền sáng (màu viết cứng trong `BimViewport` như ô xem trước bản vẽ); panel theo theme `Tpa.*`.
  - Mô hình rất lớn mà chậm → ADR mới để nâng lên DirectX.
- **Dữ liệu**: cửa sổ 3D KHÔNG ghi gì vào DWG. Mô hình dựng lại từ envelope `tpa.wall / column / beam / slab / room / furniture` (Core `SceneBuilder`) lúc
  AutoCAD rảnh sau mỗi lệnh có đổi đối tượng BIM. Đọc bằng `doc.ReadOnly` (không khóa → không thêm bước UNDO rỗng). Chỉ góc nhìn có tên được lưu (NOD
  `TPA_3D_VIEWS`, qua lệnh).
- **Sửa thông số từ 3D**: cửa sổ gửi `TPA_3D_EDIT`.
  - Bộ sửa của module sở hữu đối tượng (`ElementEditors.Register`) đặt việc sửa đang chờ của MINI PANEL + handle cần sửa ("forced handles").
  - Rồi chạy đúng lệnh sửa nhanh có sẵn (`TPA_WALL_QUICKEDIT`, `TPA_COLUMN_QUICKEDIT`, `TPA_ROOM_QUICKEDIT`…) → một bước UNDO, cùng kiểm tra / vẽ lại như sửa
    bằng mini panel.
- **Kéo dời trong 3D**: tay nắm X / Y / mặt phẳng / Z; hút nút lưới → trục → bước 10 mm, hút cao trình tầng (Core `DragRules`).
  - Kéo ngang → `MOVE` của AutoCAD trên block (chọn bằng `(handent …)`, toạ độ theo UCS). Đồng bộ sau sửa bằng lệnh AutoCAD của từng module (ADR-0011 I3–I6)
    lo tường nối, cửa trượt dọc tường, tag…
  - Kéo đứng → thông số cao (cao tường / cột, cao độ đỉnh sàn, cao trần, cao đồ) qua bộ sửa.
- **Chọn hai chiều**: bấm trong 3D → `TPA_3D_SELECT` (`SetImpliedSelection`, CommandFlags.Redraw → mini panel của module hiện như khi bấm chọn); chọn
  trong CAD → `ImpliedSelectionChanged` → tô sáng trong 3D.
- **Ghép tầng**: như mặt cắt — mỗi đối tượng thuộc chỗ đặt lưới chứa nó, quy về toạ độ lưới. Ngoài mọi lưới thì bỏ + báo (có lưới) hoặc theo toạ độ thật
  (không có lưới nào).

## Hệ quả

- Đối tác không có TP-Arch không thấy gì khác trong DWG; mọi sửa từ 3D đi đúng đường mini panel / lệnh AutoCAD → ADR-0011 giữ nguyên.
- Mỗi module muốn sửa được từ 3D phải đăng ký `IElementEditor`. Thông số chưa có trên mini panel (vd. cao độ chân tường, bậu cửa) chưa sửa được từ 3D.
- WPF 3D không có nét cạnh / bóng đổ / cắt mặt thật: hộp cắt cắt tam giác (không trám mặt cắt). Đủ cho kiểm soát + minh họa. Kiểm tra va chạm (MEP) làm
  sau bằng hộp bao + lưới tam giác Core.
