# Chọn sửa · Cập nhật · Xóa tường

Trạng thái: Đã duyệt · Giai đoạn: P1 · Lệnh: `TPA_WALL_EDIT`, `TPA_WALL_UPDATE`, `TPA_WALL_DELETE`, `TPA_WALL_REGEN`

## TPA_WALL_EDIT — "Chọn tường Sửa"

1. "Chọn tường cần sửa:" (chọn được nhiều; chỉ nhận đối tượng là tường TP-Arch, bỏ qua cái khác).
2. Thông số tường ĐẦU TIÊN nạp lên tab Shop Tường; tab hiện dòng "Đang sửa N tường" và bật nút **Cập nhật tường (lưu)**.

## TPA_WALL_UPDATE — "Cập nhật tường (lưu)"

Áp thông số đang có trên tab cho các tường đang sửa (giữ nguyên đường vẽ path, id; tên đổi → `nameLocked = true`),
vẽ lại, thoát trạng thái sửa. Không có tường đang sửa → "Chưa chọn tường để sửa — bấm Chọn tường Sửa trước."

## TPA_WALL_DELETE — "Xóa tường"

"Chọn tường cần xóa:" → xóa các tường TP-Arch được chọn. "TP-Arch: đã xóa N tường."

## Lệch tim · đổi bề dày (chốt 19/10)

- Nhóm 4 "Sửa tường": ô **Khoảng lệch** + nút **◀ Lệch trái / Tim / Lệch phải** → "Vẽ từ" = Tim, `axisOffset` = +khoảng / 0 / −khoảng
  (dương = sang trái đường vẽ). Đang sửa tường → bấm Cập nhật để áp. Dòng chữ dưới nút cho biết vị trí hiện tại.
- Thân tường = đường vẽ dời `LeftOffset(vẽ từ, dày) + axisOffset` (mặt trái); tim thân tường = mặt trái − dày / 2.
- Cập nhật chỉ đổi **bề dày** (không đổi Vẽ từ / lệch) → **giữ nguyên tim thân tường**: tường chuyển về "Tim" với
  `axisOffset` = tim cũ, dày ra đều hai bên. Đổi Vẽ từ / lệch → đặt lại theo tab.

## Hủy sửa

Nút "Hủy" cạnh dòng "Đang sửa…" (hoặc ESC trong lệnh) → thoát trạng thái sửa, không đổi bản vẽ.

## Sau P1 (ghi để không quên)

- Click một tường khi không có lệnh → tự nạp thông số — **đã viết (P2b-2, chờ build)**: `WallSelectionWatcher` nghe
  ImpliedSelectionChanged; chọn tường (≤ 300 đối tượng) → tab "Đang sửa N tường đang chọn (ESC = thôi)", bấm Cập nhật tường để lưu;
  ESC / bỏ chọn → thoát, tab trở lại thông số trước khi chọn. Đang sửa bằng nút "Chọn tường Sửa" thì không bị đè. Trong lệnh: bỏ qua.
- Preset tường (lưu bộ thông số hay dùng) — P2.
- Sửa bằng grip (kéo điểm tim) — P2.
