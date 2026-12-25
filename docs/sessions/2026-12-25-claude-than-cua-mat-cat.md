# 2026-12-25 — Claude Code (Claude 1) — thân cửa một khối, cửa trên mặt cắt / mặt đứng vẽ theo mẫu

Nhánh: `claude1/than-cua-mat-cat` (nền PR #172) → `thu-nghiem`. Spec: `docs/specs/ui/draw-any-view.md` mục 9, `docs/specs/walls/door-views.md` mục "Cửa vẽ rời". Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- Sau VH2, thân cửa trên mặt cắt là các nét rời: bấm trúng nét kính rồi MOVE thì chỉ nét kính dời. Người dùng chốt (AGENTS mục 37) đối tượng nào cũng sửa tự do bằng mọi cách, nên bấm chỗ nào cũng phải là cả cửa.
- Mã cửa đã có mẫu mặt cắt / mặt đứng (dùng ở hình triển khai) mà cửa vẽ rời lại ra khung mặc định, hai nơi khác nhau.

## Đã làm
- Thân cửa là **một khối**: bấm kính, khung, cánh rồi MOVE, COPY, DEL, kéo tay nắm, ROTATE, MIRROR, SCALE thì cả cửa theo, tường chỗ cũ liền, chỗ mới hở. Mỗi thao tác một lần Ctrl+Z.
- Cửa vẽ theo **mẫu của mã cửa**, cùng khối với hình triển khai. Quét mẫu, bỏ mẫu, sửa khối bằng BEDIT: cửa cùng mã trên các hình đổi theo.
- Bảng nhỏ: ba nút hình **Sát mặt trái · Giữa · Sát mặt phải** tường, nút đổi phía mở / lật. Trong lệnh: **F** đổi chỗ trong tường, **V** đổi phía mở.
- Dời ngang riêng thân trong bề dày tường được, ô đứng yên.

## Tự chốt (người dùng đổi lại được)
- Dùng khối, không dùng GROUP của AutoCAD (bật / tắt nhóm là cài đặt của người dùng).
- Trái, phải trên ba nút là đúng như đang thấy trên hình. Nút đổi phía mở chỉ hiện khi cửa có mẫu, vì hình mặc định hai phía như nhau.
- Cửa đang sát mặt ở phía mở mà bấm đổi phía thì thân sang mặt kia, giống cửa mặt bằng.
- Thả thân ra ngoài tường thì thân đứng đúng chỗ thả. Chỗ đã canh tay chỉ bỏ khi sang tường dày khác mà thân thò ra ngoài.
- Khối mặc định dùng chung theo cỡ; người dùng đã sửa khối đó bằng BEDIT thì tool giữ. Muốn đổi cả mã cửa thì quét làm mẫu.
- Đổi mẫu của mã thì cửa đã vẽ đổi theo; đổi **cỡ** của mã thì không. Cửa vẽ trên mặt cắt, mặt đứng không đếm vào bảng cửa.

## Kiểm tra
- Core: 3433 test đạt. Build AutoCAD 2021 và 2025: 0 lỗi.
- Robot, AutoCAD 2021: 27 kịch bản đụng tới cửa, tường, mặt cắt, hình triển khai; đạt hết 462 mục.

| Nhóm | Kịch bản (số mục đạt) |
| --- | --- |
| Mới: thân cửa một khối, mẫu cửa | `than-cua` 27, `-2` 19 · `mau-cua-mat-cat` 10 |
| Cửa, hốc trên mặt cắt / đứng | `cua-mat-cat` 15, `-2` 8, `-3` 13 · `sua-cua-mat-cat` 19, `-2` 20, `-3` 15, `-4` 12, `-5` 16 |
| Vẽ trên mặt cắt (VH1) | `ve-mat-cat` 17, `-2` 18, `-3` 10 · `sua-mat-cat` 28, `-2` 32, `-3` 17 · `mat-bang-cau-kien` 19 |
| Cửa trên mặt bằng, triển khai, thiết lập bộ | `dat-cua` 7, `dat-cua-tuong` 8, `cua-net-cad` 18, `cua-roi-tuong` 23, `-2` 28, `keo-cua` 18 · `trien-khai-phong` 8 · `thiet-lap-bo` 16, `-2` 21 |

- Bốn bài đỏ ở lần chạy đầu, chạy lại thì xanh:
  - `sua-mat-cat-2` (30/2): OOPS sau khi xóa mảng tường không đưa tường về. Chạy lại 32/0, rồi lặp riêng thao tác đó 10 lần đều đúng, **chưa tìm ra vì sao lần đầu hỏng**.
  - `cua-roi-tuong-2`, `keo-cua`, `thiet-lap-bo-2`: robot mất cú bấm / phím, cửa không sai. Ba nguyên nhân, đều đã sửa trong robot hoặc kịch bản: AutoCAD thử nhảy lên trước đúng lúc bấm; dòng lệnh AutoCAD giữ con trỏ gõ nên phím vào đó; điểm bấm
    nằm sát mép ngoài khung nhìn. Thêm một nguyên nhân nữa sửa từ trước: phím Ctrl / Shift người dùng đang bấm ở ứng dụng khác lọt vào AutoCAD thử.
- **Chưa kiểm**: AutoCAD 2025 (máy này chỉ có 2021); chuột thật; bản vẽ thật của người dùng; sửa thân cửa bằng BEDIT mới có test Core, chưa có kịch bản robot (F 2216).

## Việc tiếp
VH3: len, chỉ trần, đồ vào thẳng cách vẽ của hình đang chọn; trần giật cấp, khe rèm, khe LED (`docs/plan.md` dòng VH).
