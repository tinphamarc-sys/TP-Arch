# 2026-10-28 — Claude Code (web) — Bo góc đặc

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau khi PR #31 merge), PR mới.

## Người dùng yêu cầu (ảnh góc chữ T có cung bo lấp đặc, hatch + trát theo cung)
- "Tôi muốn tường vẽ ra ở góc giao này có thể bo góc tường đặc như ảnh minh họa."

## Đã làm
- Khác lệnh Bo / vát góc cũ (uốn cả thân tường): đây là LẤP góc trong chỗ thân phụ chạm tường khác.
- Core: `CornerFill` (đầu + mặt + bán kính mặt lõi + vát) trong `Wall.CornerFills` (null khi không có — không đổi dữ liệu tường cũ, không tăng version);
  `CornerFillGeometry.Compute` (cung tiếp xúc hai mặt chia 24 đoạn / đoạn vát); `WallLayout.FillShape` (góc = giao mặt thân phụ với đường cắt của chỗ nối
  thân phụ); `WallGeometry` (mặt dừng ở điểm tiếp xúc + mép bo, hatch vùng lấp, nét trát bán kính trừ lớp trát); `WallJoiner.AddFillGap` (tường kia hở mặt /
  nét trát từ góc tới điểm tiếp xúc); đảo chiều / tách / gộp mang bo theo đầu. Test `CornerFillTests` (4), tổng 839 xanh.
- Lệnh `TPA_WALL_CORNERFILL` (gõ tắt BD): bấm góc trong (chỉ đầu nối kiểu thân phụ, phía phòng), xem trước cung cam theo con trỏ, từ khóa Bánkính / Vát / Bo / Xóa,
  nhiều góc một lệnh. Nút icon "Bo góc đặc" ở hàng SỬA tab Tường + mini panel tường.

## Còn lại
- Khối lượng chưa cộng phần lấp; chữ thập / nối thẳng chưa bo; vai trò góc L đổi thì bo cũ không vẽ (bo lại). Ghi ở spec wall-joins.md.
- Chờ người dùng thử F 596–600.

## Lần 2 — thao tác vẽ tường như vẽ nét trong AutoCAD (quy tắc mới)
- Người dùng: "bấm f1, rê chuột vào tường, nét tim ảo nổi bật, click lần lượt 2 tường rồi nhập bán kính thì tường tự fillet … đưa vào quy tắc".
- Quy tắc AGENTS.md mục 21 + spec shortcuts.md "Lệnh theo nhịp AutoCAD": gõ tắt = gõ tắt AutoCAD + 1; hỏi đúng thứ tự AutoCAD; rê → tim sáng; xem trước; tự kéo / cắt.
- Core `WallFillet` (Apply, SegmentNear, Axis) + test `WallFilletTests` (5). `TPA_WALL_FILLET` viết lại theo nhịp FILLET (bỏ cách bấm gần góc). Gõ tắt BG → F1;
  `ShortcutSet` v2 + migration (BG → F1 nếu chưa đổi, thêm BD) + test. Tổng 845 test xanh; biên dịch thử sạch. Chờ thử F 601–605.


## Lần 3 — các lệnh thông dụng theo nhịp AutoCAD, mỗi lệnh một thiết lập riêng
- Người dùng: "làm hết các lệnh thông dụng như Fillet, Chamfer, Trim, Extend, Offset, Copy, Array… các lệnh phải tách riêng, mỗi lệnh có setting riêng: fillet
  mặc định 0, bấm R nhập bán kính, lần sau lấy luôn bán kính trước … icon trên tab lớn, rê chuột hiện tên lệnh và phím tắt" → ghi vào quy tắc AGENTS.md mục 21.
- Core: `CommandMemory` (khóa + mặc định như AutoCAD, JSON) + test; `WallEdits` (Trim / Extend / Offset / Copy / Array / Axis) + `WallEditsTests` (11); `WallFillet`
  vát 0 = góc vuông như R0; `ShortcutRules.AliasOf / Tooltip`; `ShortcutSet` v3 (thêm CHA1, TR1, EX1, O1, CO1, AR1 cho lệnh chưa có gõ tắt) + test. Tổng 862 xanh.
- Cad: `Shortcuts/ToolCommandMemory` (%AppData%\TPArch\commands.json).
- Module Tường: F1 không hỏi số sau khi chọn nữa (R đổi, nhớ); lệnh mới `TPA_WALL_CHAMFER`, `TPA_WALL_TRIMCAD`, `TPA_WALL_EXTEND`, `TPA_WALL_OFFSET`, `TPA_WALL_COPY`,
  `TPA_WALL_ARRAY` (`Commands/WallCommands.CadEdits.cs`); từ khóa một chữ, lời nhắc viết sẵn chữ phím; hàng SỬA tab Tường = WrapPanel icon (6 icon mới trong
  Dark.xaml: Chamfer, Cut, Extend, Offset, Copy, Array), mini panel thêm Chép / Mảng; chú thích "Tên · gõ tắt" theo bảng Phím tắt (`Services/WallCommandTips`).
- Biên dịch thử sạch. Chờ thử F 601–616. Chưa: M1 / MI1, Shift đổi TRIM ↔ EXTEND, tường cong ở EXTEND / OFFSET.

## Lần 4 — Tách = BREAK, Gộp = JOIN, bo góc đặc thành tùy chọn, xây rỗng, vát thay bo cũ
- Người dùng (ảnh góc chữ T bo đặc có phần "xây tường rỗng"): "Tách tường giống Break, Gộp tường giống Join; bo góc đặc nên tách ra và tích hợp vào một thiết
  lập tùy chọn cho bo tường…; khi tường bo góc đặc, trong mini tab có lựa chọn xây tường rỗng; tường đang fillet dùng chamfer thì bỏ fillet chuyển thành chamfer
  như autocad".
- Hiểu "tích hợp vào thiết lập tùy chọn … và tách tường luôn" = bo góc đặc là TÙY CHỌN của lệnh bo / vát (phím T, giống Trim mode của FILLET), hai tường giữ
  RIÊNG (không gộp). Lệnh `TPA_WALL_CORNERFILL` + icon + gõ tắt BD bỏ. Ghi vào AGENTS.md mục 21 (biến thể = tùy chọn có nhớ, không thành lệnh riêng).
- Core: `CornerFill.Hollow / Shell` + `CornerFillGeometry.Compute(shell)` (cung đồng tâm R + vỏ / đoạn vát lùi), `CornerFillShape.InnerEdge / InnerDistance`,
  `WallGeometry` (mặt tường vẽ từ góc tới vỏ), `WallJoiner.AddFillGap` (chỉ hở đoạn vỏ chạm); `WallFillet.Sharpen` (bỏ cung / đoạn vát đối xứng giữa hai cạnh),
  `LocateFill / Fill`; `WallMerge.MergeAll`; `CommandMemory` FilletSolid / ChamferSolid / BreakErase; `ShortcutSet` v4. Test thêm, tổng 869 xanh.
- Module: `TPA_WALL_SPLIT` theo BREAK (chọn bằng điểm bấm, hover tim, F, X, C); `TPA_WALL_MERGE` theo JOIN (`JoinTargets`); `CornerCommand` thêm T + `ApplySolidCorner`
  (chưa nối → `MeetWalls`: kéo một đầu tới tường kia, không được thì R0); mini panel hàng "Bo đặc" (Xây rỗng + Vỏ, patch `FillHollow / FillShell`).
- Biên dịch thử sạch. Chờ thử F 596–600, 617–623.

## Lần 5 — sửa theo ảnh thử CHA1 vát đặc
- Người dùng: "chuyển sang vát / bo đặc có lúc lệnh không thực thi, nút chuyển đổi T không sáng, M nhiều là gì". Ý "tích hợp vào tùy chọn" = trong lệnh fillet chuyển
  qua lại kiểu uốn tường / kiểu bo đặc (ảnh hai kiểu) — đúng phím T đã làm (ghi vào wall-split.md).
- Lệnh không chạy: tường chữ L là MỘT tường liền → bo / vát đặc giờ tự tách tại góc (`SplitAtCorner`; xem trước tách trong bộ nhớ) rồi bo. Test Core thêm.
- T không sáng: lời nhắc tự viết "[D … · T … · M …]" — AutoCAD chỉ làm sáng chữ đầu. Nay `AddKey` đặt tên hiện "Tên (chữ)" và để AutoCAD tự ghép `[…/…]` (mọi
  lệnh mới: F1, CHA1, O1, CO1, AR1, BR1). Ghi AGENTS.md mục 21 + api-cheatsheet. M đổi tên "Nhiều góc" + giải thích ở spec. Chờ thử F 624–626. 871 test xanh.
