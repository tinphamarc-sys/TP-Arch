# 2026-10-27 — Claude Code (web) — Thao tác vẽ nhanh: phím tắt, Space xong, hình tạm nét đứt, panel đứng yên

Nhánh / PR: `claude/jolly-feynman-2xr104`, PR #29 (cùng PR "Lưu thành icon" + "Tầng đang vẽ" — chưa merge).

## Người dùng yêu cầu (ảnh tab Tường, đặt cửa)
- Phím tắt người dùng tự gán cho thao tác dùng liên tục, như lệnh tắt AutoCAD.
- Kiểu tường nhiều chữ → hình cấu tạo.
- Nút chính / phụ phân rõ màu.
- Nét ảo khi vẽ khác nét thật.
- Phím trong tầm tay như CAD / Revit:
  - Space kết thúc;
  - Enter, mũi tên quá xa.
- Tab đường vẽ thì nét ảo không nhảy.
- Mini panel nhảy lung tung → đứng ở chỗ người dùng đặt.
- Bước kéo cửa không khớp số dim.
- Tab khi đặt cửa = gõ khoảng cách ngay trên dim cạnh nách.
- Yêu cầu chuẩn hóa như chuyên gia, không chép thô ý tưởng; lưu thành quy tắc chung.

## Đã làm
- Core:
  - `Shortcuts/ShortcutSet.cs` (ShortcutSet, CommandAlias, ToolKey, ToolActions, ShortcutRules — mặc định, kiểm tra, khối acad.pgp);
  - `Geometry/Dashes.cs`;
  - solver cửa làm tròn theo nách gần;
  - test `ShortcutTests`, `DashesTests`, `Solve_Rounds_Clearance_To_Nearer_Jamb`.
- Cad: `Shortcuts/ToolShortcuts` (shortcuts.json, ghi acad.pgp + RE-INIT 16), `TransientPreview.TentativeColor`.
- UI:
  - bảng `Shortcuts/ShortcutsDialog`, nút ⌨ đầu khung;
  - `Tpa.Button.Primary`, `Tpa.Button.Good` thành nút thường;
  - icon mới;
  - mini panel cố định (`QuickPanelWindow` + `ShellPreferences.PanelLeft / PanelTop`).
- Host: lệnh `TPA_SHORTCUTS`; cài gõ tắt lúc rảnh đầu tiên.
- Walls:
  - `KeyHook.ForWall / ForDoor` (bỏ `JigKeyHook`);
  - vẽ tường: Space xong, hình tạm nét đứt chạy theo con trỏ, Tab / F vẽ lại ngay;
  - cửa: Tab → ô số đè lên dim (`DimInputBox.Ask`), F / V / G / T, Space xong;
  - tab Tường / Cửa làm lại theo thứ bậc nút;
  - `WallTypeSwatch` ở tab + mini panel;
  - mini panel tường: hàng icon sửa.
- Tài liệu:
  - spec `docs/specs/ui/shortcuts.md`;
  - ADR-0013;
  - AGENTS.md mục 16–19;
  - spec UI;
  - cheatsheet;
  - F 550–566;
  - CLAUDE.md module Tường.

## Người dùng đã chốt (trong chat)
- Phím tắt tự gán, Space = xong, phím trong tầm tay, nét tạm khác nét thật, panel đứng yên, thứ bậc nút, hình thay chữ.
- Tất cả ghi ở AGENTS.md mục 16–19 + spec shortcuts.

## Diễn giải của AI (để người dùng xác nhận khi thử)
- "Phím trong tầm tay phải": hiểu theo cách vẽ CAD — tay phải giữ chuột, tay trái trên bàn phím.
  - Phím mặc định ở vùng tay trái: Tab, F, V, G, T.
  - Đổi được ở bảng Phím tắt.

## Kiểm tra
- Test Core: xanh (815).
- Biên dịch thử trên Linux (stub XAML, cả Host): sạch.
- Chưa chạy trong AutoCAD: phần thanh trạng thái, acad.pgp, PointMonitor vẽ nét đứt cần người dùng thử F 550–566.

## Việc tiếp theo
- Áp cùng bộ phím / hình tạm cho lệnh cột, dầm, phòng, đồ nội thất.

## Sửa lỗi Ctrl+Z (cùng ngày, người dùng báo kèm ảnh menu "Theo khung đang xem")
- Lỗi: bật chế độ tầng tự theo khung → Ctrl+Z phải bấm rất nhiều lần.
- Nguyên nhân: đọc dữ liệu lúc rảnh bằng `RunLocked` (LockDocument + transaction thường) → mỗi lần AutoCAD ghi một bước UNDO rỗng.
- Sửa:
  - thêm `DatabaseExtensions.ReadOnly` (OpenCloseTransaction, không khóa);
  - thay mọi `RunLocked` chỉ đọc (dự án, cài đặt, kiểu tường / cửa / cột / dầm / sàn, nhật ký đối tác);
  - bỏ khóa trong `EditSync` lúc rảnh;
  - `ZoomHelper` đọc bằng OpenClose.
- Người dùng chốt quy tắc: tool không được có chức năng nào xung đột với AutoCAD mặc định → AGENTS.md mục 20, `.claude/rules/cad-api.md`, cheatsheet pitfalls.
- Thử: F 567–568.
- Còn để ý: `EditSync` gửi lệnh đồng bộ riêng sau MOVE / COPY đối tượng tool → Ctrl+Z đầu tiên lùi bước đồng bộ; chờ người dùng thử / quyết.

## Chỉnh theo ảnh góp ý (cùng ngày, lần 2)
- Icon ▽ ở ô tầng lệch → vẽ lại trên lưới 20 × 20 cân giữa, thu 75 %.
- Kiểu tường: thứ tự mã → hình cấu tạo → bề dày; hình có khung đủ 4 cạnh (`WallTypeSwatch`); ô chọn mini panel thẳng hàng.
- Chữ nhắc:
  - "Tab gõ số dim / đổi ô = áp ngay" người dùng không hiểu → "Tab Sửa kích thước · Esc Bỏ chọn";
  - mọi chữ nhắc mini panel và dòng phím viết hoa chữ đầu (`QuickPanelWindow.Sentence`).
- Quy tắc: AGENTS.md mục 11 (hoa chữ đầu, chữ nhắc tự giải thích, icon thẳng hàng), mục 19 (mã → hình → số, hình đủ viền).
- Thử: F 569–571.

## Sửa lỗi vẽ tường (cùng ngày, ảnh mặt bằng)
- "Lỗi tường":
  - hai vách (phòng trên + phòng dưới) chạm hai bên một tường ngang liền bị `TryButt` nối thẳng XUYÊN qua tường ngang → hai thân chồng nhau, hatch
    chữ X, nét đứt;
  - sửa: `Context.InsideBody` — điểm nối nằm trong thân giữa đoạn của tường thứ ba → không nối thẳng, mỗi đầu thành thân phụ chữ T;
  - test `Two_Stems_From_Opposite_Sides_Do_Not_Butt_Through_Wall`.
- "Tường này phải có lớp vữa kết thúc":
  - đầu tường hở có trát → nét trát kéo qua đầu lõi `WallLayout.EndCoat` (lớp trát dày nhất), nắp trát nối hai mặt;
  - mặt không trát kéo mép ra nối vào nắp;
  - test `Free_End_Plaster_Wraps_The_End`.
- Spec wall-joins.md; F 572–573.
