# 2026-11-09 — Claude Code (Opus 5.5, T3 Code trên PC) — Thử song song: AutoCAD thử riêng nạp bản vừa build

Nhánh / PR: `claude/thu-song-song` (từ `main` a55faa7).

## Người dùng yêu cầu
- Hỏi (với Antigravity): "có cách nào test nhanh AutoCAD trên máy tôi bằng cách giả lập 1 chương trình song song… mỗi lần test phải tắt hết AutoCAD để mở lại rất
  bất tiện" → "muốn tạo script, file test G:\…\Test_TP_Arch_8888". Antigravity viết `tools/hot-reload.ps1` + `HOT-RELOAD.bat` (chưa commit) rồi hết hạn mức;
  người dùng chuyển sang Claude: "Continue where you left off".

## Đã làm
- Đo gốc: mở AutoCAD thử bằng script cũ → DLL trong `ApplicationPlugins\TPArch.bundle` bị khóa, DLL trong `artifacts\bin` KHÔNG → AutoCAD thử chạy bản cài cũ (gói
  cài tự nạp `TPArch.Plugin.dll`, NETLOAD bản build cùng tên bị .NET bỏ qua). Script cũ bỏ.
- `src/Host/TPArch.Loader` (cửa vào gói cài, ADR-0019): nạp Plugin cạnh nó, hoặc bản trong thư mục `TPARCH_DEV_BIN`. `PackageContents.xml` trỏ vào Loader;
  `pack-bundle.ps1` kiểm có Loader.
- `tools/thu-song-song.ps1` + `THU-SONG-SONG.bat`: test → build → chép bản build + standards → đóng AutoCAD thử lần trước (mã tiến trình + giờ khởi động trong
  `artifacts\thu-song-song\acad.json`) → mở AutoCAD với biến; nhớ file thử trong `%AppData%\TPArch\thu-song-song.txt` (kéo thả .dwg vào .bat để đổi).
- Tài liệu: `HUONG-DAN-QUY-TRINH.md` Cách C, AGENTS (lệnh thường dùng), ADR-0019, pitfalls, F 791–793, HANDOFF.
- Spec room-deploy: ghi câu 1 của V5 người dùng đã chốt hôm 08/11 (4 mặt bằng riêng + mặt cắt).

## Kiểm tra
- Build AcadVersion 2025 + 2021: 0 lỗi. Test Core 1109 xanh.
- Thử thật trên máy người dùng (AutoCAD 2021, đã cài gói mới của nhánh; gói cũ sao lưu trong scratchpad): (1) mở AutoCAD thường → khóa Loader + Plugin trong gói
  cài, log nạp đủ module; (2) `thu-song-song.ps1` với file thử → khóa bản chép, Plugin trong gói cài và `artifacts\bin` KHÔNG khóa; (3) mở thêm AutoCAD "làm việc"
  rồi chạy lại script (-SkipTest) → AutoCAD thử cũ đóng, mới mở với bản chép mới, thư mục chép cũ bị xóa, AutoCAD "làm việc" vẫn sống và chạy bản cài.
- Chưa kiểm: AutoCAD 2025 / 2026 (không có trên máy), dòng chữ "TP-Arch bản thử" trên dòng lệnh (không đọc được dòng lệnh từ script).

## Còn dở / việc tiếp theo
- V5 bản vẽ chi tiết theo mẫu: câu 2 (mặt bằng phòng hiện có → Bố trí nội thất? mặt bằng kịch bản giữ / bỏ) — người dùng chưa trả lời.
- Antigravity commit thẳng vào `main` (ee1f067, a55faa7 — ký hiệu hướng nhìn Ø 650, Scale = tỷ lệ) không qua PR / nhật ký — đã ghi HANDOFF.

## Thêm (cùng phiên): ký hiệu hướng nhìn Ø 650 → Ø 700
- Người dùng gửi ảnh panel ký hiệu hướng nhìn: "tăng đường kính này từ 650 lên 700". `DeployMarkupRules.ElevationRadius` = 3,5 (mm giấy, block 1:1); tâm chữ 4 ô
  tỉ lệ theo R (0,585 R trên / dưới, 0,6 R hai bên), chữ cao giữ 2. Test sửa theo; 1109 xanh. Đã build + mở AutoCAD thử bằng THU-SONG-SONG; người dùng xem bằng ⟳
  (F 794). Tên block băm theo hình → bộ cũ nhận block mới sau ⟳.

## Thêm (cùng phiên): bóng trục theo quy chuẩn ký hiệu (ADR-0020)
- Người dùng gửi 2 ảnh (bóng trục hiện tại; block AXIS mẫu có dim 700 / 800, EATTEDIT Arial 350 / 0,8 / Middle): "dùng các quy chuẩn của ký hiệu hướng nhìn hiện tại để áp
  dụng cho kí hiệu trục cột". Đo ảnh: vòng đậm Ø700, vòng mảnh Ø800, 4 vạch tới R500. Hỏi một câu → chọn "Bóng là block riêng, Scale = tỷ lệ".
- Core `GridBubble` (+ test `GridBubbleTests`), `GridAxisRef.Bubbles`, `BimKinds.GridBubble`, `DeploySymbol.GridBubble` / `ScaledBounds`, ScenarioViews nhận `tpa.gridbubble`.
  Cad `GridBubbleBlocks`, `GridRenderer` (bóng riêng, `SweepBubbles`, `TryReadBubble`, `AnchorOf` nhận bóng). Module: `GridAxisEditSync`, `GridAxisPartnerApplier` (2 loại),
  `ViewRenderer.AddGridBubble` (mặt cắt / trích đoạn), `RoomDeployRenderer.InsertSymbol`, `PartnerScanner`.
- `thu-song-song.ps1 -Script <file.scr>`: AI chạy script AutoCAD trong AutoCAD thử (ghi kết quả ra file, không lưu file thử). Dùng để thử tự động: file thử 1 lưới 6 trục
  (1:50) + bộ triển khai phòng → sau đồng bộ: 6 bóng lưới + 18 bóng trong mặt bằng bộ triển khai, block trục hết thuộc tính; đổi tên ở trục cũ / ở bóng đúng; xóa bóng → vẽ lại.
  Ảnh chụp cửa sổ (PrintWindow) đúng mẫu. AutoCAD làm việc của người dùng (mở 22:10) không bị đụng.
- Test Core 1126 xanh; build 2025 + 2021 0 lỗi, không cảnh báo mới.
- Soát `cad-api-reviewer` → đã sửa: bảng đối tác bỏ dòng bóng không phải sửa chữ; mục áp sau trong file đang mở không báo lỗi giả; COPY trục + bóng giữ tên gõ ở bóng
  chép (trong phiên); `NeedsSync` chỉ đọc đối tượng trong phạm vi; `SweepBubbles` tìm bóng qua định nghĩa block; dọn định nghĩa bóng cũ; block bóng mất ATTDEF TEN → thêm lại;
  chọn bóng không hiện grip trục; Scale bóng trong khung nhìn cùng nguồn với khoảng đầu trục. Chưa xử lý: file đối tác gửi trước khi chuyển (sửa tên ở trục cũ có thể
  báo xung đột), COPY trục từ file đối tác lấy tên tự đặt.
- Thử COPY trục bằng script → trục mới không hiện. Chạy cùng script trên code gốc (stash) → lỗi có từ trước. Gắn dòng gỡ lỗi tạm → `ToolBlocks.PurgeOrphans` (cuối
  `ViewUpdater.UpdateAll`, cùng giao dịch) xóa block trục mới vì `GetBlockReferenceIds` chưa thấy tham chiếu mới (forceValidity / IsNewObject không giúp). Sửa: `ToolBlocks`
  nhớ block tạo theo giao dịch. Thử lại đủ chuỗi: đổi tên ở trục cũ → xóa bóng → COPY trục + bóng gõ K5 → đổi tên ở bóng A → Q7: đúng hết, không lỗi.

## Thêm (cùng phiên): palette nhảy khi chọn / bỏ chọn
- Người dùng gửi 2 ảnh (tab Cửa có / không chip "Ký hiệu hướng nhìn · PHÒNG P1"): "chọn / bỏ chọn … hiện / tắt dòng chỗ mũi tên khiến tool thụt lên thụt xuống".
- Gốc: mô tả tab (TextBlock xuống dòng, margin 2) và chip ngữ cảnh (viền + đệm) thay nhau hiện, cao khác nhau. Sửa: chung một Grid cao 22, một dòng ("…" + chú thích),
  chip dùng DockPanel để chữ dài có "…", bo góc `Tpa.Radius.Md`. Rút gọn mô tả 10 tab cho vừa một dòng. Soát `ui-reviewer`: đã sửa đủ.
- Thử AutoCAD: ảnh chụp tự động chưa bật được chip (chọn từ script không kích hoạt dòng ngữ cảnh) — người dùng thử F 801. Test 1126 xanh, build 2025 + 2021 0 lỗi.
