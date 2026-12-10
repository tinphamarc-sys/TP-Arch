# 2026-12-09 — Claude Code (Opus 5.5) — Sửa lỗi bấm cửa xref ở file tổng

Nhánh / PR: `claude/cua-xref-bam` (xếp chồng trên `claude/bang-cua` PR #93 — merge #91 → #92 → #93 → PR này)

## Người dùng yêu cầu
- (Ảnh cửa sổ bục W303: trong file xref panel Cửa hiện; ở file tổng bấm cửa không hiện.) "fix lỗi cửa trong file xref có thể chọn được lên minitab nhưng trong file làm tổng
  thì không hiện minitab khi bấm vào cửa".

## Nguyên nhân
- File xref: bấm chọn thẳng block cửa tool → panel cửa module Tường. File tổng: bấm bản chèn xref → `RoomDeployWatcher.PickedOpening` → `XrefHit` → Core `XrefDoorEdits.Hit`
  tìm cửa theo DỮ LIỆU: chỉ dải trong tường (± 1/200 khung nhìn) + ô cánh mở của cửa đi. W303 có mẫu mặt bằng bục nhô ~600 ra ngoài tường → bấm nét phần nhô = không trúng.

## Đã làm
- `XrefDoorEdits.Hit`: sau dải tường và tường dưới con trỏ → dò nét ký hiệu cửa (`WallGeometry.Compute(wall, …)` → `OpeningSymbol.Lines / Arcs`, gồm mẫu mặt bằng — đúng hình
  tường vẽ), chỉ tính tường có cửa gần điểm bấm; gần nhất trong sai số. Ô cánh mở cũ giữ làm dự phòng cuối.
- Test `Hit_Finds_A_Window_By_Its_Plan_Sample_Outside_The_Wall` (đỉnh bục trúng, giữa bục không trúng, cửa đi thường ngoài cánh không trúng).
- Spec xref-normalize (mục Sửa cửa xref), CHANGELOG, HANDOFF, F 1600.

## Kiểm tra
- Test Core 2137 xanh; build AutoCAD 2021 xanh.
- CHƯA kiểm trong AutoCAD: bấm thật (điểm bấm lấy từ PointMonitor — script không giả được chuột) → F 1600.
