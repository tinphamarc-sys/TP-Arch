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

## Thêm (10/11): mini panel nét đứt làm lại (V4b)
- Người dùng: F 801 đạt; "triển khai phòng P3 (WC) không thấy viền bao". Gốc: `state.json` `deploy.markup.style` có `boxHidden: true` (thử "Ẩn nét đứt" ở "Mọi bộ" trước đó)
  → bộ mới nhận kiểu chung ẩn; leader trích đoạn vẫn trỏ đúng chỗ. Người dùng góp ý thêm: ẩn rồi không hiện lại được, "Chỉ nét này" lủng củng, cần ⚙ chỉnh độ dày / layer /
  linetype. Hỏi 3 câu (spec room-deploy V4b): con mắt ở panel trích đoạn; nút gạt [Mọi phòng | Phòng này]; ⚙ mở phần "Nét" trong panel.
- Core: `DeployLineStyle` (`DeployMarkup.Line`, `DeployMarkupStyle.Line`), `HideLocal` (dữ liệu cũ ẩn do kiểu chung → hiện lại), `ApplyStyle` không còn ẩn / hiện, `DeployPolyline.Line`;
  test +6 (1131 xanh). Renderer `Styled()` (độ dày, kiểu nét, tỉ lệ nét, layer, màu). Watcher đọc layer + kiểu nét cho panel. Lệnh: con mắt = theo phòng; cách / bo / nét theo phạm vi.
  UI: `QuickPanelWindow.SetHeaderActions`, `DeployMarkupHeaderActions` (⚙), icon `Tpa.Icon.Eye / EyeOff`.
- AutoCAD (kịch bản): ⟳ → 2 nét đứt độ dày 12,5 (0,25 × 50). Panel chưa chụp được (chọn từ kịch bản không bật panel) → F 802–806.
- Soát `ui-reviewer` + `cad-api-reviewer` → đã sửa: ô Tỷ lệ nét hiện "Tự" (bỏ "trống = tự"); chữ / chú thích ngắn; nút con mắt mờ khi đang ẩn; ⚙ dùng `Tag` của
  `Tpa.IconButton`, cỡ 22 × 20; phụ đề mini panel dài → "…" + chú thích; gợi ý "Ẩn / hiện ở ký hiệu trích đoạn"; Continuous chọn được; nét đứt bị thiếu (dữ liệu cũ
  ẩn theo kiểu chung / xóa tay) → `MarkupChanged` vẽ lại + con mắt báo đang ẩn; chú thích tỷ lệ theo tỷ lệ bản vẽ; layer không có trong bản vẽ → giữ layer viền + cảnh báo;
  xóa nét cũ trên layer khóa; `Plinegen`. Chưa xử lý (ghi lại): bản TP-Arch cũ ghi lại bộ sẽ mất `hideLocal` → phòng ẩn bằng con mắt (không đặt riêng) hiện lại; đổi ở
  "Mọi phòng" lấy kiểu chung nhớ trên máy cho các ô không đổi.

## Thêm (10/11): ký hiệu trích đoạn theo quy chuẩn (V4c)
- Người dùng gửi 3 ảnh block mẫu "trich2" (EATTEDIT: Arial, Center, cao 200, width 0.8; vòng Ø800 / Ø900; Properties Leader: Dim style D100, Line with arrow, Dot, cỡ 100):
  "điều chỉnh kí hiệu trích đoạn theo quy chuẩn giống kí hiệu hướng và theo ảnh". Sửa theo ảnh, không hỏi.
- Core: `CalloutSymbol(at, detail, sheet, scale)` block 1:1 (vòng trong R4 ByBlock + vạch ngang, `DeploySymbol.ThinCircles` R4,5 layer nét mảnh, chữ 2 Arial 0,8 Center cách vạch
  0,5), Scale = tỷ lệ; `DeployLeader` + `RoomViewDrawing.Leaders`, `LeaderPoints` (đầu chấm trên nét đứt); `IsOutdatedBlock` (mẫu cũ → ⟳ tự vẽ lại). Test +3 (1134 xanh).
- Cad: `ArrowBlocks` (DIMBLK tạm để có `_DOT`), `RoomDeployRenderer.LeaderEntity` + kiểu `TPA_TK_LEADER_<tỷ lệ>`, vân tay Leader, vòng nét mảnh trong `AddSymbolGeometry`;
  `MarkupChanged` coi block mẫu cũ là cần vẽ lại.
- AutoCAD 2021 thử (kịch bản): bản vẽ cũ → ⟳ đổi 2 ký hiệu sang `TPA_TK_TRICH_2CF71A3D` Scale 50, vòng 4 / 4,5, chữ Arial 2 / 0,8; 2 Leader `TPA_TK_LEADER_50` Arrow Dot cỡ 1, 3 điểm;
  4 Line leader cũ đã xóa; DIMBLK trả lại rỗng; ⟳ lần 2 không đổi. Ảnh phóng: chữ "02" / "BV-07" cách vạch ~0,5, không chạm vòng. Mục F 807–809.
- Soát `cad-api-reviewer`: không lỗi chắc chắn; đã sửa 2 rủi ro — vân tay Leader gồm kiểu dim + đầu mũi tên + cỡ (đối tác đổi mũi tên bằng Properties → ⟳ giữ); kiểu
  `TPA_TK_LEADER_` có rồi thì dùng nguyên (không ghi đè), AutoCAD không tạo được `_DOT` (vd. bảng block đang mở trong giao dịch lúc tạo bộ mới) → chấm của tool `TPA_TK_CHAM`.
  Thử lại AutoCAD 2021: kết quả như trên, ⟳ lần 2 không vẽ lại thừa.

## Thêm (10/11): sửa theo ảnh thử V4c
- Người dùng (2 ảnh): số bản vẽ cao 150; "nút leader không nối vào viền"; "layer chưa đúng quy chuẩn"; thêm tên như ảnh 2 ("CHI TIẾT PHÒNG P2" trên vai leader).
- Gốc lỗi chấm: `LeaderPoints` tìm điểm gần nhất trên đường bao góc nhọn, nét đứt vẽ ra đã bo → chấm ở góc nhọn ngoài cung. Sửa: `DeployMarkupRules.Flatten` (chia cung
  bulge) — leader đo trên nét đã bo. AutoCAD: khoảng cách chấm → nét đứt = 0.
- Layer: vòng ngoài từ A_Illustrator về layer 0 ByBlock (cả ký hiệu theo A_Symbol như hướng nhìn), chữ A_Text. Bỏ `DeploySymbol.ThinCircles`.
- Tên chi tiết: thuộc tính TEN_CT (căn phải bên trái vòng / căn trái bên phải — 2 định nghĩa, `IsOutdatedBlock` nhận cả hai), tự = "CHI TIẾT " + `RoomTitle`, sửa tay
  `DeployMarkup.TitleText` / `LastTitle`, ô "Tên" ở mini panel trích đoạn (`DeployMarkupPatch.CalloutName`). Vai leader `ShoulderPaper` (bề rộng ký tự 0,68 × cao — đo AutoCAD
  0,63). Test +3 (1137 xanh), build 2025 + 2021 0 lỗi. Mục F 807–811.
- Lỗi phiên: sửa file bằng perl hai lần làm hỏng (một lần thay cả đầu file C# — khôi phục bằng git; một lần hỏng mã hóa tiếng Việt ở mục F — viết lại). Dùng Edit cho file có chữ Việt.

## Thêm (10/11): đến bản vẽ từ ký hiệu trích đoạn
- Người dùng: "click vào BV-13 thì khung nhìn tự move zoom vào đúng bản vẽ đó". Hỏi 1 câu (cách bấm) → "nút trên mini panel + thêm phím tắt". Phím tắt làm thành gõ tắt BV
  (không phải phím một chạm: ngoài lệnh, phím một chạm nuốt chữ gõ lệnh AutoCAD — AGENTS.md 20). Ghi spec room-deploy mục "Đến bản vẽ từ ký hiệu trích đoạn".
- Core: `DeployMarkupRules.SheetTarget` (số sửa tay → khung số đó), `ShortcutSet` v7 + gõ tắt BV (`DefaultAliases`, migration). Test +2 (1139 xanh).
- Cad: lệnh `TPA_DEPLOY_SHEET_GOTO` (`UsePickSet | Redraw | NoHistory`, như TPA_SHEET_GOTO), `ZoomToBox`; panel: icon `Tpa.Icon.Goto` cạnh ô Số bản vẽ, chú thích
  "Đến bản vẽ · BV", dòng nhắc "BV Đến bản vẽ"; lệnh dùng neo của panel khi vùng chọn mất.
- Soát `cad-api-reviewer`: bỏ NoUndoMarker (đổi TILEMODE phải có mốc UNDO), thêm Redraw (giữ vùng chọn), dùng neo panel trước khi hỏi, Esc êm, khung tối thiểu, TILEMODE
  lỗi (Block Editor) báo ngắn. `ui-reviewer`: toast khi không nhận ra / chưa có khung, dòng nhắc thống nhất, icon cân giữa. Đã sửa hết.
- AutoCAD 2021 thử (kịch bản): chọn trích đoạn BV-07 → tâm màn hình = tâm khung BV-07 (25710, −10087); BV-04 → (63986, 9241); ZOOM P về lại. Mục F 812–813.
- Đổi cùng ngày: người dùng "đổi BV thành nút Tab; Tab đến bản vẽ, Tab lại về ký hiệu + vùng bao trích đoạn". Bỏ gõ tắt BV (ShortcutSet v8), thêm `ToolActions.SheetToggle`
  (chỉ gán Tab — `OutsideCommand`), `Services/CalloutTabHook` (gắn khi panel trích đoạn mở). Lệnh: chiều quyết lúc chạy (`TakeGotoBack`), báo xong `GotoDone` trong finally;
  chế độ "về" zoom khung bao ký hiệu + leader + nét đứt. Soát `cad-api-reviewer` → đã sửa: Ctrl / Shift / Alt + Tab không chặn, phím lặp không chặn, chỉ vùng vẽ của bản vẽ có
  panel (Tab trong Properties để nguyên), CMDACTIVE + IsQuiescent (LISP / script), try/catch trong sự kiện, chống bấm dồn (`_gotoPending`), trạng thái chỉ đổi khi zoom thật.
  Tab thật chưa thử tự động được (kịch bản không mở mini panel) → F 812–813.
- Người dùng thử: "bấm Tab chỉ sáng dòng command". Ghi vết tạm + nhờ người dùng bấm thật → mọi điều kiện đạt nhưng cờ lặp (bit 30 lParam) luôn bật kể cả lần đầu → Tab bị bỏ
  qua. Sửa: tự theo dõi WM_KEYUP (giữ Tab không lặp, hết hạn 1 s), Tab của tool luôn `Handled`. Gỡ ghi vết. Bài học ở pitfalls.

## Thêm (10/11): Tab ở ký hiệu hướng nhìn
- Người dùng: "phát triển tương tự Tab … đối với ký hiệu hướng nhìn". Hỏi 1 câu → "ô mặt cắt gần con trỏ". Core `DeployMarkupRules.SlotAt` (+ test, 1140 xanh); host gắn
  `CalloutTabHook` cho cả panel hướng nhìn, theo dõi con trỏ bằng `Editor.PointMonitor` khi panel hướng nhìn mở; lệnh `SectionTarget` (hình mặt cắt = nét có thẻ View = tên
  mặt cắt; về = ký hiệu + nét đứt; ô trống / tắt / chưa vẽ → thông báo).
- AutoCAD thử (kịch bản): 2 bộ, nét thẻ View A/B/C/D đủ (91–105 nét / hình), ký hiệu HUONG1..4 = A/B/C/D đúng thứ tự ô. Tab + con trỏ thật chưa thử tự động được (PointMonitor
  lúc rảnh chỉ kiểm được khi người dùng rê chuột thật) → F 814.
