# 2026-12-24 — Claude Code (Claude 1) — kéo cửa bằng tay nắm

Nhánh: `claude1/keo-cua` → `thu-nghiem` (nền PR #165).

## Người dùng yêu cầu
- Hai AI tự làm, tự thử (23/12). Việc còn dở của PR trước: tay nắm giữa cửa chỉ trượt dọc tường, đè lên cửa khác thì bị trả về chỗ cũ, kéo ngang ra ngoài thì không đi. Lệnh MOVE đã tự do, tay nắm phải giống vậy.

## Đã làm
- Core `WallGripRules.NearestFit`: chỗ gần con trỏ nhất mà cửa còn vừa giữa nách, cửa khác, chỗ giao tường. `MoveOpening` dùng nó nên trượt tới sát mép cửa bên cạnh thì dừng.
- Core `DoorGripDrag`: con trỏ cách tim tường hơn `SlideReach` thì cửa rời tường. Gần tường khác: hút bằng đúng bộ hút của Đặt cửa (`OpeningPlacementSolver`) rồi gắn thử (`StandingDoors.Attach`); không thì đứng riêng ở
  con trỏ. Hình tạm và kết quả tính bằng cùng một hàm.
- `OpeningSnapOptions.ForDoor`: Đặt cửa và tay nắm dùng chung một chỗ khai Bước, Giữa, Cách nách.
- Module: `WallGripOverrule` vẽ cửa đủ cánh + cung ở chỗ sẽ nằm; `WallCommands.DropDoors` dời block cửa như MOVE rồi đồng bộ ngay trong lệnh áp tay nắm, chọn lại cửa để bảng Cửa không tắt.
- Kịch bản robot `keo-cua`.

## AI tự chốt (người dùng chưa phản đối)
- Không thêm tay nắm mới (người dùng chốt 22/12: dời / đổi rộng giữ như cũ). Chỉ làm tay nắm đang có đi được xa hơn.
- Khoảng rời tường = số lớn nhất trong ba số: 1,5 lần bề dày tường, nửa bề rộng cửa, 2 lần sai số bấm theo mức phóng. Rê hơi lệch tay thì cửa vẫn trượt trên tường.

## Kiểm tra
- `dotnet test`: 3035 đạt (13 ca mới). Build 2021 + 2025: 0 lỗi.
- AutoCAD 2021 thật (người máy): `keo-cua` 17/17; chạy lại `cua-roi-tuong` 23/23, `cua-roi-tuong-2` 28/28, `dat-cua` 7/7, `dat-cua-tuong` 8/8, `cua-net-cad` 18/18.
- Từ lúc thả tay nắm tới lúc xong: 0,9–1,0 giây, gồm cả thời gian người máy chờ AutoCAD rảnh.
- Chưa kiểm: cửa có mẫu block động, tường cong, AutoCAD 2025.

## Còn dở / việc tiếp theo
- Gõ số lúc đang kéo tay nắm cửa: vẫn làm tròn theo ô Bước như trước.
- Cửa đứng riêng: kéo tay nắm chèn của AutoCAD (không có hình hút lúc rê), thả vào tường thì tự gắn.
