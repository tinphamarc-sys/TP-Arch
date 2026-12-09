# 2026-12-08 — Claude Code (Opus 5.5) — Chép bộ triển khai sang bản vẽ khác

Nhánh / PR: `claude/chep-trien-khai` (nền main 0.3.8), https://github.com/tinphamarc-sys/TP-Arch/pull/89

## Người dùng yêu cầu
- "Điều chỉnh lỗi khi tôi copy các bản vẽ triển khai nhanh, mặt bằng là xref qua một file CAD khác thì bị bung XCLIP và các bản vẽ nhảy lung tung, tôi muốn các file làm từ
  tool ra có thể copy qua các bản vẽ khác một cách tùy ý" (2 ảnh: file nguồn đúng; file đích mặt bằng xref hiện cả tầng, một cụm hình gần gốc toạ độ + nét cam dài).

## Đã làm
- Tìm gốc bằng thử thật: `Database.Wblock` trên bản sao file KIMTON (DLL thử nhỏ) → ngăn `ACAD_FILTER` liên kết lỏng mất bộ lọc, chặt giữ đủ đỉnh; bản lưu tự động của file
  đích → neo dán sang còn toạ độ neo cũ (lệch ≈ −18 144, −216 966) + handle nét / khung của file nguồn.
- `src/Cad/TPArch.Cad.AutoCAD/ClipFilters.cs` (mới): `Attach` (ngăn chặt), `Harden` / `HardenOnce` (nâng file cũ), `IsLost` (ngăn còn, bộ lọc mất).
  `DetailRenderer.Clip` dùng `Attach`; ⟳ (`TPA_VIEW_UPDATE`) gọi `Harden`; `TPA_ROOM_DEPLOY_SYNC` gọi `HardenOnce`.
- Core `DeployCopies.Rebase` (+ `Shift` dùng chung với `Make`): dời neo / gốc hình / chỗ ghim / ký hiệu mặt bằng gốc theo độ dời của neo, danh sách nét mới, khung tên chỉ giữ
  khung dán cùng (ánh xạ handle cũ → mới), dán thiếu hình → `Views` chỉ hình đã dán. Test `DeployCopiesTests` (3 test mới).
- `DeployCopyReader`: `FindDeployCopies` nhận neo vừa dán + mọi nét của bộ đó + khung tên dán cùng; `AdoptDeployCopies` → `AdoptPasted` (bộ không còn nét nào ngoài lần dán):
  đóng lại thẻ / vân tay ở chỗ mới (`RoomDeployRenderer.Fingerprint(entity, shift)` — vân tay tính lùi độ dời), `PastedSheets`, băm block mặt cắt đóng lại, dấu nguồn theo mô
  hình bản vẽ đích; xref mất khung cắt → để trống dấu nguồn → vẽ lại một lần tại chỗ dán. Thông báo "Đã nhận bộ triển khai vừa dán".

## Người dùng đã chốt (trong chat)
- Không có câu hỏi mới (sửa lỗi theo ảnh). Ghi kết quả vào spec room-deploy "Chép bộ triển khai sang bản vẽ khác".

## Kiểm tra
- Test Core: 1943 xanh. Build 2021 + 2025 xanh.
- AutoCAD 2021 thử riêng (AutoCAD của người dùng vẫn mở, không đụng): script `-WBLOCK` cả bản vẽ → bản vẽ mới → `-INSERT "*clip.dwg"` (như Ctrl+V) → chờ đồng bộ tự chạy.
  Đối chứng không TP-Arch: 5/5 xref mất khung. Bản cũ: sau đồng bộ còn 1/5 mất khung, nét văng tới x −10 369 / y 219 916. Bản sửa (đã ⟳ ở nguồn): 5/5 giữ khung, neo = dữ liệu,
  khung tên gắn handle mới, 1184/1184 nét giữ nguyên (không vẽ lại). Bản sửa, nguồn chưa nâng: 5/5 có lại khung sau lần vẽ lại, hình trong vùng dán.
- Chưa thử: Ctrl+C / Ctrl+V thật (clipboard), Ctrl+Z sau dán, mini panel trên bộ vừa dán — F 1560–1566.
- Sự cố lúc thử: script đặt `FILEDIA` / `LOGFILEPATH` / `SDI` làm AutoCAD lưu vào hồ sơ máy → đã trả lại (FILEDIA 1, LogFilePath mặc định, SDIMode 0); thử SDI + PASTECLIP sớm
  hơn có thể đã ghi đè clipboard của người dùng (pitfalls 08/12).

## Còn dở / việc tiếp theo
- ~~Dữ liệu phòng dán cùng mang toạ độ cũ~~ — xong ở lượt 2 (09/12).
- Nhánh V8b `claude/v8b-tag` trên máy người dùng vẫn chưa commit — phiên sau làm tiếp.

## Lượt 2 (09/12) — phòng dán cùng
- Người dùng: "làm tiếp" → làm nốt mục "để sau": phòng (tag + dữ liệu BIM) dán cùng bộ.
- Đọc code: module Nội thất (`RoomReader`) đã dời điểm tag + biên theo tư thế tag, nhưng (1) nét len / phào / rèm, vùng trần, khe rèm, đèn LED giữ toạ độ cũ — ghi lại
  vào phòng → nằm sai chỗ mãi; (2) module Triển khai (`ScenarioRenderer.ReadRooms`) đọc JSON thô — trước khi Nội thất ghi lại, bộ thấy phòng ở toạ độ cũ.
- Sửa: Core `RoomRules.MapPose(room, map, features)` (test 2); `TPArch.Cad.AutoCAD.Interop.RoomPose.Apply` (chuyển từ `RoomReader`, thêm: vân tay mang handle khác = bản
  chép / dán → `features = true`); `RoomReader` + `ReadRooms` của module Triển khai cùng gọi. Chỉ dời tag trong phòng → nét giữ chỗ (biên tìm lại theo tường như cũ).
- Kiểm: test Core 1945 xanh; build 2021 + 2025. AutoCAD 2021 thử riêng (AutoCAD người dùng đã đóng), dán cả bản vẽ lệch 100 000: file đã ⟳ → 5/5 khung cắt, 1184/1184
  nét giữ, tag + cos phòng dời đúng; file chưa nâng → 5/5 khung cắt sau vẽ lại (n = 1141 như lượt 1 — không đổi). File KIMTON không có nét len / phào / trần → phần
  dời nét này chỉ kiểm bằng test Core — **chưa kiểm** trong AutoCAD (F 1567).
