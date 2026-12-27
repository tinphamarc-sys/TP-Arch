# 2026-12-25 — Claude Code (Claude 1) — cửa, cửa sổ, hốc trên mặt cắt / mặt đứng (VH2)

Nhánh: `claude1/cua-mat-cat` (nền PR #171) → `thu-nghiem`. Spec: `docs/specs/ui/draw-any-view.md` mục 9. Phiên này chạy trên máy thứ hai của người dùng (màn hình dọc, chỉ có AutoCAD 2021).

## Người dùng yêu cầu
- "làm tiếp trên máy này y như đang làm ở máy nhà, test trực tiếp trên cad tôi mở riêng nửa dưới màn hình 2".

## Đã làm
- **Đặt cửa**, **Hốc tường** vẽ được ở cả ba hình, cùng mã cửa và cùng bộ số hốc. Mặt cắt: bấm một lần vào tường, tường tự hở, có lanh tô, đà dưới bậu, vữa bọc, khung + kính hoặc khuôn + cánh. Mặt đứng: ô đúng cỡ.
- Sửa bằng lệnh AutoCAD nào cũng được: chỗ cũ tường liền, chỗ mới hở (`SectionWallSet`, `SectionSync.Reseat`). Dời, lật, xoay, phóng cả cụm tường + cửa thì không đụng gì.
- Bảng nhỏ: gõ cao, cao đáy, lanh tô, sâu hốc ngay trên hình; icon lanh tô trên, đà dưới, khung cửa; đổi mã, đổi phía hốc, xóa. Đổi bề dày tường đang có cửa: cả cột tường và cửa theo.
- Vẽ thứ tự nào cũng được: cửa trước tường sau, sàn sau cùng, hoặc lấy từ nét có sẵn (N).
- Robot: `-Cho` đặt AutoCAD thử vào chỗ người dùng nhường (nửa dưới màn hình dọc); bảng nhỏ nằm trong chỗ đó; phím Shift người dùng giữ ở ứng dụng khác không còn lọt vào chữ robot gõ; AutoCAD thử bị đẩy ra sau thì robot tự đánh thức, không mất cú bấm nữa; 8 kịch bản mới.

## Tự chốt (người dùng đổi lại được)
- Ghi ở spec mục 9: một lần bấm là đặt, cao đáy tính từ sàn ngay dưới con trỏ, số Tab đã gõ thì giữ cho các ô sau, một ô trên một chỗ tường, tường chỉ liền lại khi hai mảnh quanh ô còn đúng chỗ lúc khoét.
- Mặt đứng: cửa chưa có mẫu chỉ là biên dạng ô, như hình triển khai đã duyệt.
- Bấm trúng riêng nét kính, khung rồi MOVE thì chỉ nét đó dời (nét AutoCAD thường, đúng cách VH1 làm với hatch, lớp trát). Bấm nét ô thì cả cửa đi.

## Kiểm tra
- Core: 3387 test đạt. Build AutoCAD 2021 và 2025: 0 lỗi.
- Robot, AutoCAD 2021: chạy đủ cả 37 kịch bản đang có, đạt hết 594 mục.

| Nhóm | Kịch bản (số mục đạt) |
| --- | --- |
| Mới: cửa, hốc trên mặt cắt / đứng | `cua-mat-cat` 15, `-2` 8, `-3` 13 · `sua-cua-mat-cat` 19, `-2` 20, `-3` 15, `-4` 12, `-5` 15 |
| Vẽ trên mặt cắt (VH1) | `ve-mat-cat` 17, `-2` 18, `-3` 10 · `sua-mat-cat` 28, `-2` 32, `-3` 17 · `mat-bang-cau-kien` 19 |
| Cửa, tường, len trên mặt bằng | `dat-cua` 7, `dat-cua-tuong` 8, `cua-net-cad` 18, `cua-roi-tuong` 23, `-2` 28, `keo-cua` 18, `tuong-khep-goc` 7, `len-tuong` 15, `len-theo-cua` 18, `-2` 23, `-3` 21, `chi-tran` 17 |
| Còn lại | `phong-net-cad` 23, `trien-khai-phong` 8, `thiet-lap-bo` 16, `-2` 21, `tab-bang-hinh` 22, `mat-bang-noi-dung` 4, `the-mau` 14, `dat-do` 11, `dat-do-hut` 5, `dat-do-thu-vien` 9 |

- Lần chạy đầu trên máy này có bài đỏ, cả ba đều do bài thử chứ không phải do tool: robot mất cú bấm khi AutoCAD thử bị đẩy ra sau (đã sửa trong robot); `dat-cua-tuong` ghi sai số mong đợi (tường dày 100 thì cửa ở −50); `the-mau` không
  tự mở bảng TP-Arch (đã thêm `TPA_PALETTE`).
- Lỗi thật của tool tìm ra nhờ robot: gõ số lớp vữa rồi bấm vẽ ngay thì số vừa gõ bị quên — đã sửa (`SectionSetup.Stamp`).
- **Chưa kiểm**: chạy trong AutoCAD 2025 (máy này chỉ có 2021); chuột thật (robot dùng chuột ảo); bản vẽ thật của người dùng.

## Việc tiếp
1. Nhánh `claude1/than-cua-mat-cat` (xếp trên nhánh này): cửa trên mặt cắt / mặt đứng thành MỘT khối, bấm chỗ nào cũng là cả cửa; vẽ theo mẫu MĐ / MC của mã cửa.
2. VH3: len, chỉ trần, đồ theo hình đang chọn; trần giật cấp, khe rèm, khe LED.
