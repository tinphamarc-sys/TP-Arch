# Bàn giao — trạng thái hiện tại

> AI nào mở phiên mới: đọc `AGENTS.md` rồi file này. Cuối phiên: cập nhật file này (ghi đè, giữ ngắn ~1 trang) +
> viết nhật ký trong `docs/sessions/`. Lịch sử chi tiết ở `docs/sessions/`, kế hoạch đầy đủ ở `docs/plan.md`.

Cập nhật: 2026-10-24 — Claude Code (web)

## Đã phát hành

- **v0.1.0** (24/10) — bản cài đầu tiên ở GitHub Releases; người dùng đã cài và chạy được trên máy khác.

## Đang làm / vừa xong

- Đóng gói + phát hành tự động (ADR-0008) — xong, đã merge (PR #1).
- Bộ nhớ chung cho nhiều AI: `AGENTS.md` (gốc), `CLAUDE.md` / `GEMINI.md` trỏ về, file này, `docs/sessions/`,
  hướng dẫn cho người dùng `docs/HUONG-DAN-QUY-TRINH.md` — xong, đã merge (PR #2).
- `THU-NHANH.bat` (người dùng chỉ vibe code trên web): chọn nhánh GitHub → build → cài vào AutoCAD trên PC — xong, đã merge (PR #3).
- Lưới trục v2 bản 3 (ADR-0009, spec `docs/specs/project/grid-v2.md`): nhóm trục lưu tường minh + gắn nút / trục, cấu kiện gắn cặp
  mã trục + độ lệch tâm, Nét CAD → trục + Kiểm tra lưới lên G2 — người dùng đồng ý cả 4 ý 24/10; chỉ sửa tài liệu — xong, đã merge (PR #4).
- **G1a** (Core lưới v2: `Curve2`, `GridSystem`, `GridLayout`, `GridSuggest`, `GridLint`, `GridEditor`, migration v1 → v2) — xong code + 63 test
  (tổng 371 xanh), nhánh `claude/g1a-grid-core`. Chưa nối vào AutoCAD → không cần thử trong AutoCAD. Chi tiết: spec grid-v2 "Ghi chú G1a".
- **Sửa R6b theo ảnh thử G0 (24/10)**, nhánh `claude/r6b-dim-fixes` (đặt trên nhánh G1a): tên bản vẽ đè dim phía dưới → tên xuống dưới
  dim; lớp chi tiết lặp lại lớp trục ("40 3600 3600 3600 40") khi mặt ngoài không có cửa → bỏ, chỗ nối các đoạn tường không thành điểm
  dim; chuỗi còn lại xếp sát vào. Spec `docs/specs/project/annotations.md`. Chờ người dùng thử lại bằng THU-NHANH.bat.
- **Tag v2 T1** (spec `docs/specs/project/tags-v2.md`, người dùng chốt 24/10), nhánh `claude/r6b-tags-t1` (đặt trên `claude/r6b-dim-fixes`):
  một tag mỗi mặt tường liền (kiểu "gọn" bỏ 24/10 lần 5); hai nút ⌗ Tag tường (`TPA_TAG_WALL`) / ⌗ Tag cửa (`TPA_TAG_DOOR`); tag
  tường + tag cửa ở tường ngoài vào trong nhà.
- **Dim kiểu VN** (ảnh thử 24/10 lần 2 + bản vẽ mẫu của người dùng), cùng nhánh `claude/r6b-tags-t1`: dim GIỮA nhà và bóng trục (cảnh báo
  khi đoạn thò trục ngắn), lớp chi tiết có hai mặt tường trong chạm tường ngoài + bề dày tường góc, bỏ đoạn lẻ ở góc không nối, số đoạn
  ngắn không chồng. Hết lỗi dim bị cắt trong bản vẽ kịch bản. Lần 3 (ảnh có ghi chú đỏ): tổng = trục → trục, 2 trục → 2 lớp,
  `TPA_DIM_AUTO` chỉnh đoạn thò lưới cho bóng trục sát dim, bỏ "50 | 50" (mặt ngoài lùi trong tường trong), số đoạn ở góc vào trong;
  XCLIPFRAME = 0 khi tool XCLIP. Lần 4: dimspace theo công ty (`standards/project-defaults.json` mục `dim`: 700 ở 1:100, khác = 7 mm
  giấy × tỷ lệ), lớp trong 1,5 × dimspace, lớp cách 1 × dimspace, bóng trục cách 0,5 × dimspace đều 4 phía (đoạn thò riêng từng phía
  `AxisGrid.OverhangBottom…`, v2 `startOverhang` / `endOverhang`), số dim luôn giữa đoạn, chỉ dời khi chồng. Lần 5: bỏ kiểu tag gọn
  (chỉ còn một tag mỗi mặt tường liền), tag cửa ở tường ngoài vào trong, chân dim = 1 × dimspace, `Dimtix` (AutoCAD không tự đẩy số),
  sửa mất dim ở bản vẽ kịch bản sau ⟳ (chép bộ dim theo gridHandle + RecomputeDimensionBlock). Chờ thử mục F 263–271.
- **Tag v2 T2–T4** (người dùng "làm t2-t4 trước" + ảnh block ký hiệu cửa công ty 24/10), nhánh `claude/tags-t2-t4` (đặt trên
  `claude/r6b-tags-t1`), 421 test xanh:
  - T2: đổi kiểu tường ngoài (mini panel / bảng Kiểu tường) giữ mặt ngoài, dày thêm vào trong; tường trong giữ tim (`WallExterior`).
  - T3: ký hiệu tag theo hồ sơ công ty — `ProjectSettings.TagSymbols`, `standards/symbols.json`, hình (khung chữ nhật / tròn / elip / lục giác /
    viên thuốc) + 1–3 dòng `{ma}` `{rong}x{cao}` `{caodo}`…, hoặc block công ty có thuộc tính (Kyhieucua / Kich thuoc / Cao do điền tự động).
  - T4: bảng giữa màn hình `TPA_TAG_SYMBOLS` (nút ở tab ⚙ Tiêu chuẩn mục 6): chọn mẫu, sửa, xem trước, lưu thư viện cá nhân
    `%AppData%\TPArch\Symbols\tag-symbols.json`, lấy block trong bản vẽ; Lưu → tự ⟳ vẽ lại tag.
  - Module chưa build được trên máy ảo (thiếu WindowsDesktop SDK) → dựa vào bản build `release` của PR; chờ thử mục F 273–282.

## Cách người dùng làm việc (chốt 24/10)

- Vibe code **chỉ trên web** (claude.ai…). PC `D:\Vide code\TP-Arch` = bản sao để thử, không sửa tay.
- Cuối phiên AI báo **tên nhánh** → người dùng chạy `THU-NHANH.bat` → thử trong AutoCAD → merge PR → tự phát hành.

## Việc tiếp theo (theo thứ tự, `docs/plan.md`)

1. **G0**: người dùng thử R6b 24/10 → đã sửa dim (`claude/r6b-dim-fixes`) + tag T1 (`claude/r6b-tags-t1`) + T2–T4 (`claude/tags-t2-t4`),
   chờ thử mục F 263–282 (nhánh `claude/tags-t2-t4` chứa tất cả). Đạt → G1b. Thứ tự merge: g1a-grid-core → r6b-dim-fixes → r6b-tags-t1
   → tags-t2-t4.
2. Sửa theo ảnh thử T2–T4 (nếu có).
3. **G1b**: chuyển 26 file / 95 chỗ dùng `AxisGrid` / `GridGeometry` sang `GridSystem` + `GridLayout` (danh sách việc ở dòng G1b của
   spec grid-v2), giao diện chưa đổi; nghiệm thu = làm lại mục F cũ liên quan trục, kết quả y hệt.
4. G1b → G7, rồi mới R6c (khối lượng → Excel), R7 (in hàng loạt), R8 (test máy sạch).

## Chờ người dùng thử trong AutoCAD

- R6b: dim kiểu VN + tag T1 — mục F 263–272; tag v2 T2–T4 (`claude/tags-t2-t4`) — mục F 273–282.
- Đoạn thò riêng từng phía chưa có ô trên bảng lưới (chỉ Dim tự động đặt); đổi "Đoạn thò ra" ở bảng lưới → bỏ đoạn thò riêng.
- R3d: bê tông, ván khuôn khớp tính tay.
- R2f: dim tạm mặt lõi → mặt lõi.

## Ghi chú kỹ thuật đang mở

- Build Release có 10 cảnh báo nullability `OnImpliedSelectionChanged(object sender…)` ở `PlanSelectionWatcher`,
  `ColumnSelectionWatcher`, `SheetService` — vô hại, dọn khi sửa các file đó (đổi thành `object? sender`).
- GitHub cảnh báo actions dùng Node.js 20 (checkout / setup-dotnet / upload-artifact @v4) — nâng phiên bản khi có bản mới.
- AutoCAD 2027 (gói NuGet AutoCAD.NET 26.x) chưa hỗ trợ — xem ADR-0008.
