# 2026-11-27 — Claude Code — triển khai phòng trên nền đối tác (thiết kế + N1)

Nhánh / PR: `claude/trien-khai-nen-doi-tac` (đặt trên `claude/truc-pline-ma-du-an`, nhánh đó chưa merge) — PR chưa tạo (máy chưa đăng nhập GitHub)

## Người dùng yêu cầu
- Tư vấn + lên kế hoạch: cần bản vẽ triển khai phòng khi mặt bằng là file CAD của đối tác, chưa có dữ liệu BIM, chưa đúng chuẩn. Sau đó duyệt → làm.

## Đã làm
- Đọc bản sao file mẫu của đối tác bằng accoreconsole (không đụng AutoCAD của người dùng). Thử dò phòng trên nét thật (chương trình nháp ngoài repo) trước khi code.
- Spec `docs/specs/project/partner-base.md` (8 lựa chọn, chặng N1–N4, ghi chú N1).
- N1: Core `Project/PartnerBase.cs` + test; `RoomDeploy.PartnerBase`, nhóm "NEN" trong `RoomDeployRules.Build`; module Công trình `Services/PartnerBaseReader.cs`,
  `Commands/ProjectCommands.PartnerBase.cs`, `Views/PartnerHeightsDialog`, sửa `ProjectCommands.RoomDeploy.cs`, `Services/RoomDeployRenderer.cs`.
- Soát bằng agent cad-api-reviewer (5 lỗi + rủi ro: chép hỏng giữa chừng vẫn ghi dấu, nền không chép lại khi bản chèn đã dời, đối tượng tool trong block, ẩn / hiện layer,
  dấu quá nhạy / quá thô, quét lặp) và ui-reviewer (style ô bảng, lỗi theo ô) — đã sửa hết trừ: Polyline2d / 3d không chép, bảng chiều cao ghi cos ngay khi Lưu.

## Người dùng đã chốt (trong chat)
- 8 lựa chọn — ghi trong spec mục "Người dùng đã chốt" (câu 2 chọn mở thẳng file đối tác; câu 8 khi duyệt: dầm tự thiết lập ngầm theo trục + cột).

## Kiểm tra
- Test Core 1515 xanh. Build AutoCAD 2021 + 2025 xanh.
- Người dùng yêu cầu "tự mở file test lên test + sửa lỗi", cho dùng nửa màn hình: AI chạy AutoCAD thử riêng trên BẢN CHÉP "File doi tac test.dwg" (thiết lập layer ghi sẵn vào
  NOD bằng LISP, lệnh qua .scr, ảnh qua -PLOT PNG, dòng lệnh qua UI Automation / LOGFILE). Thử: P1 dò, P2 bấm góc, ⟳ không đổi gì. Sửa 4 lỗi (ghi ở spec "Ghi chú N1").
  `tools/thu-song-song.ps1` thêm `-Background` (AutoCAD thử mở thu nhỏ). Giữa chừng người dùng mở AutoCAD của họ → AI ngừng dùng COM (bám nhầm được), chỉ dùng script.
- Chưa tự thử: bảng chiều cao (cửa sổ WPF), sửa nét đối tác rồi ⟳ (F 1094).
- Lượt 6: người dùng thử, gửi 2 ảnh (đường bao gấp khúc / cắt vào tường → muốn thẳng, bao trọn tường ngoài) + muốn nét đứt sáng khi chọn phòng, nét sáng khi chỉ layer — đã làm (spec câu 9–11). AI thử bằng chuột / phím thật (SendInput) trên AutoCAD thử nửa phải màn hình; tìm + sửa lỗi viền văng xa do nắn cạnh xiên. 1521 test, build 2021 + 2025. F 1095–1098.

- Lượt 7 (28/11, "làm tiếp bước tiếp theo"): N2a — ô cửa theo khe tường + mẫu block hỏi một lần (Core PlaceOpenings, lệnh AskOpeningTypes); AI thử bằng phím thật (Enter / S) trong AutoCAD thử; tìm + sửa lỗi khung lệch hình (bản xem trước dựng từ phòng nháp ≠ bản vẽ thật → đổi khổ). 1529 test, build 2021 + 2025. F 1099–1102.

- Lượt 8 (28/11, "làm 2b"): N2b — mini panel cửa (Loại / Cao / Bậu, Đồng bộ = sửa mẫu | Riêng = ô này) bấm từ hình triển khai; ô cửa tự thêm bấm 2 mép (từ khóa T / lệnh
  `TPA_PARTNER_OPENING_ADD`, mép phải nằm trên nét tường đối tác), xóa bằng thùng rác. Soát bằng cad-api-reviewer (mã cửa trùng khi đổi loại / sau khi xóa → mã = số lớn nhất + 1;
  vẽ lại lúc REFEDIT; patch áp nhầm cửa khi bấm cửa khác; panel giữ số cũ sau U; chỉ số ô tự thêm lệch; mép bấm ngoài tường) và ui-reviewer ("Bỏ" xóa ô tay → thùng rác, chữ
  "bấm 2 mép" khó hiểu, dòng mờ lặp) — đã sửa hết. AI thử bằng chuột thật trong AutoCAD 2021 (spec "Ghi chú N2b"); học được: trong script .scr toạ độ gõ vẫn bị OSNAP bắt
  (OSNAPCOORD mặc định 2) → đặt OSNAPCOORD 1 đầu script. 1535 test, build 2021 + 2025. F 1103–1108.

- Lượt 9 (28/11, ảnh: "đã khai báo layer nhưng vẫn báo không thấy vùng kín"): tìm gốc bằng Core Console trên bản chép (block cửa sổ trong block `ta4` ở layer NH-CUA DI,
  người dùng chỉ DPG_A_Cửa đi) → khe tự khép (spec "Khe tự khép"). Thử trong AutoCAD riêng: lần 1 mất nửa phòng chữ L (khép cả lối 1100 tủ áo) → khe trống chỉ khi cần +
  block phủ bằng nhiều block; lỗi C#: `Segment2` là struct → `ReferenceEquals` luôn sai (bỏ phần tử theo vị trí). Người dùng đang mở AutoCAD thử của họ → không chạy
  THU-SONG-SONG (sẽ đóng PID đã ghi), dùng trình mở riêng `mylaunch.ps1` trong scratchpad. 1541 test, build 2021 + 2025. F 1109–1111.

- Lượt 10 (28/11, ảnh: "đang không chọn vào bước này được" + "nâng cấp nhận thêm thông tin cửa"): tái hiện trong AutoCAD riêng — bấm "Cửa sổ (S)" trong menu Dynamic Input gửi
  "C" (nhật ký dòng lệnh: "Invalid option keyword"); thử lệnh tạm 3 kiểu tên hiện → chỉ "S Cửa sổ" đúng ("(S) Cửa sổ" gửi rỗng = Enter). Sửa chung: Core `KeywordLabels` (test),
  Cad `PromptKeywords.AddKey`, 95 từ khóa / 25 file (mọi module), AGENTS.md mục 21 + cheatsheet. Bấm thử lại: được, tool hỏi tiếp mẫu cửa sổ tường trái (D2b_acd) — cửa sổ
  ở layer chưa chỉ đã được nhận (bản khe tự khép). Build 2021 + 2025. F 1112–1113.

- Lượt 11 (28/11, ảnh mặt cắt D: "nét này đúng không", "các nét cửa yêu cầu là pline liền mạch / kín", "cửa sổ không cần nét này", "mất hatch" + "khi chọn các đối tượng để hiệu
  chỉnh với minitab thì các đối tượng đó phải hilight nổi bật lên"): gốc — tường ngầm `Hatch = false`; `DrawOpening` vẽ 4 nét rời + hình chữ nhật bậu; nét thấy lấy mép mọi tường
  trong tầm (không xét che khuất — mặt sau tường ngang 200 ở góc thụt phòng chữ L). Sửa: `AddShape` (polyline + `Measures` từng cạnh, `SectionMeasures.PolylineReadings`, đọc ngược
  trong `ReadSectionBack`), bỏ bậu, `RoomDeployRules.SeenEdge`, `ConstructionMaterials.Brick`. Sáng nổi: Core `GlowRules`, Cad `SelectionGlow` (Focus / Refresh / Clear), Host
  `PanelGlowWatcher` (QuickPanelWindow.VisibilityChanged, ViewChanged, Command*), `RoomDeployWatcher.GlowSource` (cửa nền đối tác, lanh tô). AI thử AutoCAD 2021 bằng COM + PostMessage
  (không đụng màn hình người dùng): mặt cắt D hết nét thừa, cửa polyline kín, hatch; bấm D1 → cam ngay (DirectTopmost + UpdateScreen + WM_NULL — 3 lỗi đo được lúc thử), Esc tắt.
  Chưa thử: sửa trên panel (WPF không nhận cú bấm ảo), AutoCAD 2025. Test 1563 xanh, build 2021 + 2025. F 1114–1120.

- Lượt 12 (28/11, 8 ảnh: layer nét đứt, cos lệch, nét sáng dày, cửa trùng + chưa khớp, nét trùng, thứ tự lớp / hatch, polyline kín + "tận dụng những gì đã làm"):
  đo trên AutoCAD thử (script + LISP ghi nét ra file, lệnh gõ ảo bằng PostMessage WM_CHAR — AutoCAD người dùng đang mở nên không COM, không bấm chuột thật). Gốc: `Blocked` chỉ xét
  3 điểm → khe 1150 vắt qua đoạn tường 250 thành cửa thứ hai; nét thấy do 3–4 tường ngầm vẽ chồng; khối cắt vẽ 4 nét rời; tường ngầm tự đặt hatch gạch thay vì theo kiểu tường;
  `UnderTag` căn cả ký hiệu (không căn chữ); bề ngang chữ ước theo em thay cao chữ hoa. Sửa chung (quy tắc mới AGENTS.md: tận dụng + polyline kín + không nét trùng). Test 1568
  xanh, build 2021 + 2025. Chưa thử: AutoCAD 2025, sửa trên panel (WPF không nhận bấm ảo). F 1121–1127.

- Lượt 13 (28/11, 6 ảnh: nét sáng dày, mặt cắt chạy sang phòng bên ("lỗi" trần vắt qua tường giữa, "phần bị thừa so với trích đoạn mb"), Esc không thoát sau khi sửa lanh
  tô, mất hatch cột + "nét demo đổi thành nét đứt mảnh" + YÊU CẦU TỐI THƯỢNG nét sáng nhẹ nhất): gốc — bề ngang mặt cắt lấy cả phòng (rlo / rhi mọi đỉnh) → `SectionSpan`; panel giữ
  sau sửa + vùng chọn rỗng → Esc không phát sự kiện → `PanelEscWatcher`; tô cột SOLID 251 của nền không hiện → cột đối tác thành khối cột (đường cột mô hình); nét sáng viết lại
  nhẹ (đường bao + `Dashes`, không bung block, không quét bản vẽ). AI thử AutoCAD 2021 (script + PostMessage): cột có hatch, mặt cắt B / D gọn, nét đứt mảnh chỉ khung cửa, Esc tắt.
  Test 1572 xanh, build 2021 + 2025. Chưa thử: file của người dùng (phòng có tường giữa), sửa trên panel rồi Esc (WPF không nhận bấm ảo), AutoCAD 2025. F 1128–1133.

- Lượt 14 (28/11, 4 ảnh + "tách riêng từng cấu kiện này ra riêng hết, mỗi cấu kiện có minitab để điều chỉnh nâng cao"): sửa nét thấy cột đối tác (gây ra ở lượt 13), layer
  cửa của block cửa sổ khe tự khép (`IsAutoOpening` + `PartnerAutoGap.Covering`), hatch cột trong block nền (`FillColumns`, bỏ tô cột đối tác), bỏ tô sáng hàng loạt trong `SelectSource`.
  AI thử AutoCAD 2021: hai cửa sổ lên layer cửa, cột có hatch bê tông trong block nền, mặt cắt B gọn. Phần tách cấu kiện = chức năng mới → hỏi người dùng từng câu (AGENTS.md "Đầu phiên" 3).

- Lượt 15 (28/11, grill-me 4 câu + "duyệt C1" — spec `deploy-components.md`): C1a block nền tách 2 (`EnsureBlocks`), C1b nguồn `DeployParts` (part.slab / ceiling / floor),
  C1c mini panel Cấu kiện + lệnh `TPA_ROOM_DEPLOY_PART` (Core `DeployParts.Apply`, `RoomDeploy.HideHangers`, `PartnerBaseSettings.WallTypeId`), đà lanh tô trên / dưới từng cửa
  (`WallOpening.LintelTop/LintelBottom`, `LintelRules.HasTop/HasBottom`, `CutWall`, `ForWall`; nút trên panel cửa mô hình + nền đối tác). AI thử AutoCAD 2021 riêng (AutoCAD của
  người dùng đang mở → trình mở riêng + PostMessage): bấm trần / sàn / lớp sàn / tường nền mở đúng panel; sửa trên panel chưa thử được (WPF không nhận PostMessage).

- Lượt 16 (28/11, 5 ảnh thử C1): gốc "đổi số chưa được" — `RoomBuilderService.SaveRoom` (Nội thất) chỉ chép một phần phòng → chép thêm dày sàn, len, phào, lớp sàn / trần,
  `NoCeiling`. Vữa lót bù (`DeployParts.FloorLayersFrom`), "Không trần" = `Room.NoCeiling`, len / phào = `part.wallfinish` + `RoomDeploy.HideSkirting/HideCornice`. AI thử AutoCAD 2021:
  bấm len → panel Hoàn thiện tường; sửa trên panel vẫn chưa tự thử được (WPF).

- Lượt 17 (28/11, ảnh "Không trần" + "làm cách nào mở lại trần / len / phào" + gợi ý len / phào theo polyline mặt bằng): `seenTop` (không trần → nét thấy / dim lên đáy sàn
  trên), ẩn ty treo / len / phào thành phần ẩn RIÊNG HÌNH (`HiddenParts`, bỏ cờ bộ HideHangers/HideSkirting/HideCornice vừa thêm), panel viền mặt cắt có mắt Trần / Ty treo / Len /
  Phào (`DeploySheetContent.ToggleCeiling` ghi phòng). AI thử: panel viền hiện đủ 6 mắt. Len / phào theo polyline = chức năng mới → hỏi người dùng từng câu.

- Lượt 18 (28–29/11, grill-me 5 câu): len / phào tùy chỉnh — Core `FinishRuns` + `Room.SkirtingRuns/CorniceRuns`, mặt bằng vẽ polyline khi bật (panel viền), đọc lại
  `AdoptFinishRuns` (layer A_Len / A_Phao — 2 dòng mới ⚙ Tiêu chuẩn), mặt cắt theo đoạn phủ. Lỗi tìm ra khi thử: vừa bật mắt → chưa có nét → đọc thành "xóa hết len" (sửa:
  `HadFinishLines`); nét lệch vào trong ngắn ở góc → đọc thành bị cắt (sửa: bám góc). Thử bằng UI Automation (bấm nút panel không đụng chuột thật) + LISP (BREAK / PLINE).

- Lượt 19 (29/11, grill-me 5 câu — "làm tiếp bước tiếp theo"): C2 trần nâng cao — Core `CeilingRules` + `Room.CeilingZones / CurtainRuns / LedLines`, mặt cắt theo profile
  (tấm đứng, gờ hắt, ty treo từng cấp, nét thấy mép xa, dim cao cấp), mặt bằng polyline + chữ cao trần (mắt "Nét trần"; mặt bằng trần hiện sẵn), đọc lại 3 layer mới
  (A_Tran_GiatCap / A_Tran_KheRem / A_Tran_LED — ⚙ Tiêu chuẩn), panel Trần thêm Giật cấp / Hắt LED / Khe rèm / Khe LED (lệnh hỏi điểm). Thử AutoCAD 2021: lần đầu gõ được
  số vào ô panel bằng UI Automation (ValuePattern). Phiên mở lại: bấm chuột giả lập (PostMessage) không còn ăn vào AutoCAD thử — chưa rõ vì sao, các nút xóa chưa thử.

- Lượt 20 (29/11, 5 ảnh thử C2): đổi số khe rèm làm mất khe — gốc là đọc lại nét mặt bằng cả khi người dùng chưa đụng (nét cũ đè số mới) → `ToolLinesTouched` cho mọi
  loại nét đọc lại (len / phào / trần). Khung xương theo profile (polyline), dây LED trong máng (layer A_Elec), bỏ nét thấy trùng máng, màu khe rèm 161, panel nổi chức năng
  đang dùng. AI thử AutoCAD 2021: đổi rộng khe rèm 200 → 100 giữ khe (mặt cắt A hốc hẹp lại), xóa nét LED bằng ERASE → hốc LED mất ở mặt cắt B, panel nhãn màu nhấn.
  Ý "dim ảo + Tab trên nét trần" là chức năng mới → hỏi người dùng (grill-me).

- Lượt 21 (29/11, grill-me 4 câu): sửa nét trần bằng dim ảo — tách polyline thành cạnh rời, dim tới nét song song gần nhất (dùng chung bộ dim tạm của tường qua
  `ITempDimEditor`), Tab gõ số dời cạnh, chỉ ghép + đồng bộ khi bỏ chọn; khe rèm dim = rộng khe. Thử AutoCAD 2021 (chọn bằng LISP + gọi lệnh tách; Tab / ô số qua PostMessage +
  UI Automation): giật cấp chữ L 14 cạnh, khe LED 2 đoạn — dời cạnh, giữ qua ZOOM, Esc ghép lại đúng.

- Lượt 22 (29/11, lỗi quan trọng "chọn trần rồi Esc vẫn vẽ lại, quá lag"): gốc = lệnh tách cạnh ghi bản vẽ khi chọn → Esc buộc ghép + vẽ lại cả bộ. Sửa: chọn chỉ đọc (không tách),
  gõ số sửa đỉnh polyline, cờ `Edited` — chưa sửa thì Esc không làm gì; mặt tường đọc một lần rồi lưu; nét trần khác lấy từ danh sách nét của bộ; LISP xong → xét lại mini panel.
  Giữa lượt, THU-NHANH của người dùng cất phần đang sửa vào stash + chuyển repo sang main — đã chuyển lại nhánh + lấy lại stash (cả phần người dùng sửa dở ở file thử).

- Lượt 23 (29/11, PR đỏ): job release hỏng ở bước tải gói thử — "Artifact storage quota has been hit" (kho Artifacts 500 MB của gói miễn phí đầy, 152 gói giữ 90 ngày), code / test / build 3 bản đều xanh. Người dùng đồng ý → xóa 149 gói cũ hơn 3 ngày (674 MB). Sửa workflow (retention-days) KHÔNG đẩy được — token trên máy thiếu quyền workflow → người dùng đặt Settings → Actions → General → Artifact and log retention.

## Còn dở / việc tiếp theo
- Người dùng thử F 1088–1108 trên bản chép của "File doi tac test.dwg".
- N3 trục đối tác + dầm ngầm; N4 kiểu "Vẽ lại".
