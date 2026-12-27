# 2026-12-24 — Claude Code (Claude 1) — cửa rời tường vẫn là cửa

Nhánh: `claude1/cua-roi-tuong` → `thu-nghiem` (nền PR #164).

## Người dùng yêu cầu
- Hai AI tự làm, tự thử (23/12). Lượt này sửa lỗi robot thấy khi thử len theo cửa: dời cửa đè lên cửa khác thì cửa thành block thường, dời ra lại không gắn vào tường. Dò thêm thấy: dời cửa sang tường song song thì bản
  lề nhảy sang đầu kia và mất mã ô cửa.

## Đã làm
- Core `StandingDoors.Loosen`: tính chỗ, góc, lật của cửa vừa bị dời từ neo cũ và phép biến đổi của block. `OpeningSyncResult.Wanted`: thông số người dùng vừa đổi mà tường không chứa được.
- Core `StandingDoors.Attach`: thêm `turn` (cửa vừa dời được quay theo tường vuông góc / xiên) và `inside` (cửa đã kéo ra khỏi tường thì phải vào trong bề dày tường mới gắn lại).
- `RawDoorMark.Pulled`: dấu "đã kéo ra khỏi tường" trong XData của cửa đứng riêng.
- Module Walls: `Rehost` giữ dữ liệu cửa, `Stand` / `MakeStanding` cho cửa đứng riêng tại chỗ (dùng lại chính block nên vẫn đang được chọn). Chép cửa ra ngoài tường gốc đi cùng đường.
- Cửa đã xóa nhớ trong phiên (`WallRenderer.RememberDoor` / `WithGoneDoor`): cắt dán ra cửa cùng kiểu, bản lề, phía mở; dán ra chỗ trống thì đứng riêng. Dán cửa sau khi cửa gốc đã dời: bản dán vẫn vào đúng chỗ
  bấm (đọc neo từ vân tay của bản chép, không từ cửa gốc).
- OOPS: trước đây cửa hiện lại nhưng tường không hở, bấm vào không ra bảng Cửa. `EditSync` coi OOPS là một lệnh sửa, chỉ lấy block vừa hiện lại (`WasRestored`); cửa trên nét CAD thì nét được cắt lại.
- `WallRegionFree.Assemble`: dời một mảnh tường cạnh cửa thì cửa ở mảnh tách ra bị đổi mã → giữ mã.
- Kịch bản robot `cua-roi-tuong` (23 mục), `cua-roi-tuong-2` (28 mục).

## AI tự chốt (người dùng chưa phản đối)
- Kéo cửa hẳn ra ngoài rồi để sát tường là cố ý: không hút lại (giữ ý chốt 10/12).
- Dời cửa sang tường vuông góc thì quay theo tường; kéo về tường cũ thì y như lúc đầu. Vẽ tường ngang qua cửa đứng yên thì không quay cửa.
- SCALE cửa lớn quá chỗ trống: cửa đứng riêng với bề rộng mới, thay vì tường và cửa lệch số nhau.

## Kiểm tra
- `dotnet test`: 3022 đạt. Build 2021 + 2025: 0 lỗi.
- AutoCAD 2021 thật (người máy): `cua-roi-tuong` 23/23, `cua-roi-tuong-2` 28/28; chạy lại `dat-cua` 7/7, `dat-cua-tuong` 8/8, `cua-net-cad` 18/18, `len-theo-cua` 18/18, `len-theo-cua-2` 23/23, `len-theo-cua-3` 21/21,
  `len-tuong` 15/15, `trien-khai-phong` 8/8, `phong-net-cad` 23/23.
- Chưa kiểm: cửa có mẫu block động (F 2165), Ctrl+X / Ctrl+V bằng clipboard thật (robot dùng file thay clipboard vì người dùng đang làm việc trên cùng máy), AutoCAD 2025.

## Còn dở / việc tiếp theo
- Kéo cửa bằng tay nắm: đè lên cửa khác thì về chỗ cũ, kéo ngang ra ngoài thì không đi. Sửa ở PR sau.
- OOPS cả bức tường: tường chỉ còn là nét (như trước), cửa của nó thành cửa đứng riêng.
- Dán cửa từ bản vẽ khác ra chỗ trống vẫn là block thường, trừ khi cắt trong cùng phiên.
