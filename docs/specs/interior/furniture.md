# Đồ nội thất (R4b)

> Kế hoạch nâng cấp (đặt tự do, mã đồ, thư viện 3 mặt — chốt 23/12, chưa code): `furniture-free-place.md`.

Module `TPArch.Module.Interior`, tab **Nội thất** (mục Đồ nội thất). Core `TPArch.Core.Interior/Furniture.cs`.

## Nguồn đồ

1. **Dựng sẵn** (`FurnitureRules.Catalog`): giường đôi / đơn, tủ áo, tab đầu giường, sofa 3 chỗ, bàn trà, kệ TV, bàn ăn 6 ghế, tủ bếp (chậu +
   bếp), tủ lạnh, bàn làm việc + ghế, bồn cầu, lavabo, bồn tắm, khu tắm đứng, máy giặt, cây xanh. Hình mặt bằng vẽ theo tham số
   (`FurnitureRules.Shape`) → block `TPA_NT_<LOẠI>_<B>x<S>` (nét layer 0, màu / nét ByBlock). Đổi được B × S.
2. **Thư viện cá nhân**: mỗi file `.dwg` trong `%AppData%\TPArch\Furniture` là một món (tên = tên file). Quy ước: điểm gốc = GIỮA CẠNH
   SÁT TƯỜNG, mặt trước hướng +Y. Nạp vào bản vẽ thành block `TPA_NTF_<tên>` lần đầu dùng (`Database.Insert`, ngoài transaction).
3. **Block trong bản vẽ**: mọi block thường (không ẩn danh / layout / xref / TPA_*).

Kích thước block (2, 3) = khung bao hình học, không đổi B × S trên bảng nhỏ.

## Dữ liệu (`tpa.furniture` v1, trên BlockReference)

Id, Source (builtin / file / drawing), Key, Name, Category, Width, Depth. Vị trí + góc = của BlockReference (MOVE / ROTATE / COPY dùng được).
Layer `furniture` (TPA_NOITHAT màu 8, ngoài `LayerIds.All`).

## Đặt đồ — `TPA_FURNITURE_PLACE`

- Bảng nhỏ "Đặt đồ nội thất": Đồ (tên + nhóm), B × S (đồ dựng sẵn), Áp tường, ⟲ Xoay 90°, ⇅ Lật 180°.
- Jig (`FurnitureJig`, EntityJig trên BlockReference tạm): con trỏ cách mặt tường ≤ max(600, S) → điểm chèn = hình chiếu lên mặt tường gần
  nhất, đồ quay vào phòng (`FurnitureRules.SnapToWall`); xa tường → theo con trỏ, góc tự do (X xoay). Lật = giữ chỗ chiếm, quay 180°.
- Mặt tường = hai mặt lõi tường cùng tầng (dùng chung với phòng). Bấm = đặt, lặp tới Enter. Đồ / kích thước đang chọn nhớ trong phiên.

## Sửa đồ

Bấm chọn đồ (chỉ đồ trong lựa chọn TP-Arch) → bảng nhỏ: đổi sang đồ khác (giữ vị trí + góc), B × S (dựng sẵn), xoay 90°, lật 180°, xóa —
`TPA_FURNITURE_QUICKEDIT`, một bước UNDO, áp cho mọi đồ đang chọn.

## Thống kê — `TPA_FURNITURE_SCHEDULE`

Bảng CAD STT | NHÓM | TÊN | KÍCH THƯỚC | SL | PHÒNG (số phòng chứa điểm chèn) + TỔNG. Tự vẽ lại cuối mọi lệnh phòng / đồ và TPA_ROOM_UPDATE.

## Kiểm thử

Core `tests/TPArch.Core.Tests/Interior/FurnitureTests.cs`; AutoCAD: test guide F dòng 201–212.
