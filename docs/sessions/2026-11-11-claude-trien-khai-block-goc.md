# 2026-11-11 — Claude Code (Opus 5.5) — Triển khai theo block gốc: hỏi thiết kế + spec + ADR-0022

Nhánh: `claude/trien-khai-block-goc` (từ `main` 0.3.1) — chỉ tài liệu, chưa code.

## Người dùng yêu cầu
- Ảnh: khung BV-01 "MẶT BẰNG PHÒNG P1" + mặt bằng tầng có nét đứt đỏ bao phòng. "Quy trình cho tool để tạo ra các bản vẽ triển khai phòng sẽ như cách tôi mô tả công việc
  triển khai khi không có tool…": block tường / cửa / trục / cột thành một block nhóm gốc 1-A, tên theo dự án → mặt bằng / mc / mđ → nhóm; vật dụng một block nhóm;
  trích đoạn = đường bao nét đứt cắt block, xếp vào khung tên, dim, ghi chú; đường bao cách đều tường ngoài → lớp dim → bóng trục, cách đều theo dimspace; tỷ lệ tự
  tính, ưu tiên mặt bằng và mặt cắt cùng tỷ lệ.

## Người dùng chốt (hỏi từng câu)
1. Gốc là block; mọi trích đoạn là bản chèn của chính block đó (một định nghĩa); tool có thể sửa xuyên block / hoặc mở block sửa bằng tool.
2. Sửa = mở block tại chỗ (REFEDIT).
3. 3 block mỗi tầng: Tường, Hệ trục, Vật dụng; chú thích ở ngoài.
4. Tên theo mẫu chỉnh được (mặc định `{DA}-{VITRI}-{NHOM}`).
5. XCLIP theo nét đứt, các lớp cách đều d; khoảng cách nét đứt → tường chỉnh ở mini panel nét đứt hiện có.
6. Tool tự chọn tỷ lệ + khổ giấy theo trích đoạn; bấm khung tên → mini panel đổi khổ / tỷ lệ từng bản vẽ.
7. Mặt cắt / mặt đứng cũng là block nhóm (Tường + Vật dụng mỗi mặt cắt).
8. Tự đóng block khi triển khai lần đầu, tự mở khi dùng lệnh tool sửa.

## Đã làm
- Thử kỹ thuật trong AutoCAD 2021 thử (LISP, không lưu file): `-BLOCK` 25 đối tượng tường → handle đổi (tool sẽ dùng `AssumeOwnershipOf`); `-REFEDIT` → đối tượng chép
  ra Model với handle MỚI; MOVE một vùng rồi `REFCLOSE` Lưu → định nghĩa giữ handle GỐC. Mẹo kịch bản: chọn bản chèn cho -REFEDIT bằng ĐIỂM (không bằng tên đối tượng),
  trình tự `pt "_O" "_A"` rồi `"_N"` nếu còn hỏi thuộc tính; `wcmatch` coi `[` `]` là ký tự đặc biệt.
- ADR-0022, spec room-deploy mục "Workflow v3 — block gốc" (chốt + thiết kế + chặng B1–B7), plan, glossary, HANDOFF.

## B1 + B2 (người dùng: "làm đi")
- B1: Core `GroupBlocks.cs` (tên, mã dự án, vị trí MBT1 / MCA-P1, nhóm theo loại BIM, gốc 1-A, lọc tầng, `GroupBlockData`) + test 70; ô Mã dự án (tab Dự án), ô Block
  nhóm + ví dụ (⚙ Đặt tên), naming.json `groupBlock`.
- B2: Cad `GroupBlockSpaces`, lệnh Đóng / Trả block tầng, mọi bộ đọc mô hình đọc cả block nhóm (danh sách trong spec "Ghi chú B1 + B2").
- Thử AutoCAD 2021 (kịch bản, không lưu file): đóng giữ handle; ⟳ + Dim tự động y hệt trước / sau khi đóng; Vẽ lại tường dựng vùng trong block; trả về đủ.

## Soát code
- cad-api-reviewer: sửa 5 lỗi (neo lưới không vào TRUC → chọn hệ trục theo quan hệ; bản chèn gốc vào Model chứ không không gian hiện hành; quét vân tay đối tác + đọc
  tường của phòng chỉ Model; Unpack hỏng với bản chèn trên layer khóa / đã xóa) + rủi ro (thứ tự vẽ, lọc vùng theo tầng, cửa theo tường chủ, nhớ kết quả theo giao dịch, bỏ
  qua xref, chỉ đếm bản chèn ở Model, vẽ lại bản chèn sau khi sửa nội dung, layer khóa). Ghi nhận cho B3 / B7: bản chèn gốc bị dời / nổ / xóa, tường mới ở Model không
  nối với tường trong block, đồng bộ trong phiên với đối tượng trong block, REFEDIT / BEDIT.
- ui-reviewer: không lỗi bắt buộc; đã sửa chữ chú thích / mô tả nút / thông báo ngắn, lỗi theo ô khi mẫu tên thiếu {NHOM} / {VITRI} (Core `PatternProblem`).
- Thử lại AutoCAD 2021 sau sửa: neo lưới vào DA-MBT1-TRUC; ⟳ + Dim tự động + cập nhật phòng + Vẽ lại tường y hệt trước / sau khi đóng; tách đủ. Test Core 1292 xanh;
  build 2021 + 2025 xanh.

## B3 (người dùng: "LÀM TIẾP")
- Tìm API: `LongTransactionManager` (CheckOut / CheckIn, `LongTransaction.ActiveIdMap` / `OriginObject` / `AddToWorkSet`) — để dành; chọn cách tự mở / lưu bằng
  `AssumeOwnershipOf` (giữ handle) + bản chụp `<tên>$TAM` cho trích đoạn.
- Cad `GroupBlockSpaces.Open / Close / SourceReference / StripData`; Project `GroupBlockPacker.OpenLevel / SaveLevel / EditingLevels / PackFirstTime`, lệnh
  `TPA_GROUP_EDIT` / `TPA_GROUP_SAVE`, `GroupBlockEditService` (gợi ý mở khi chọn block, thanh Đang sửa, `IGroupBlockEditor`), thanh `GroupEditBar`; 7 lệnh vẽ / đặt tự mở;
  Triển khai phòng tự đóng block lần đầu.
- Lỗi gặp khi thử: gỡ extension dictionary còn mục → eContainerNotEmpty; duyệt `DBDictionary` bằng `Cast<DBDictionaryEntry>` → InvalidCast (enumerator
  không generic) — sửa bằng foreach có kiểu.

- Soát code B3: cad-api-reviewer — lỗi chính Lưu xếp lại theo quy tắc (mất nét đối tác / tường dời ra ngoài khung) → nhớ `members` lúc Mở; kèm REGEN, tự ⟳ sau Lưu,
  Trả khi đang sửa, bản chụp sót / chỉ bỏ mục TPA, bắt lỗi tự mở, gợi ý một lần, thêm tự mở cho lệnh lưới / sàn / trục / tường bao, nhớ "đã tách". ui-reviewer — thanh
  đầu palette quá cao / bị cắt → nút icon Lưu 26 × 26 kiểu UpdateChip, chữ ngắn hơn, thông báo Success.
- Thử lại AutoCAD 2021: dời nét tim ra ngoài khung lúc sửa → Lưu vẫn vào block (61); Trả khi đang sửa → dọn sạch 3 block + bản chụp; mở / lưu / tự mở như trước.
  Lỗi gặp: `new ObjectIdCollection(mảng rỗng)` ném IndexOutOfRange; Lưu tự Close trước Pack làm mất `members`.

## B4 (12/11, người dùng: "lam tiep")
- Gộp nhánh `claude/kieu-dim-mau` vào (B4 dùng kiểu dim mẫu); xung đột tài liệu giữ cả hai.
- Core: `RoomDeployInput.GroupBlocks`, `RoomViewDrawing.Clip / Groups`, `DeployHatch.PreviewOnly`, `RoomDeployRules.LayerSpacingPaper` (d = 7), `NearestCrossing`;
  `DeployMarkupRules.BoundaryOutline / Boundary` dùng chung với nét đứt; `Plan` theo block nhóm (nét chỉ xem trước, dim / trục cách đều d). 4 test mới (1318 xanh).
- Cad / Project: `RoomDeployRenderer.ReadGroupBlocks / GroupInsert / DropReplacedEdits`, dấu nguồn có tên block nhóm; `DetailRenderer.GridEntryAt / CloneClipped`; đóng block
  tầng lần đầu SAU khi bấm chỗ đặt rồi dựng lại hình; `GroupBlockSpaces.Pack` đặt `Units`.
- Lỗi tìm được khi thử AutoCAD 2021 (tìm gốc, không vá triệu chứng): bản chèn mới + SpatialFilter mới trong cùng giao dịch → không cắt dù dữ liệu đúng (so DXF với XCLIP tay và
  với bản COPY; REGEN / entmod không giúp); gán Definition sau → cắt nhưng sập 2/4 lần → chép bản chèn (DeepCloneObjects) rồi xóa bản gốc. Block nhóm đơn vị inch → INSERT
  tay phóng 25,4.
- Soát code (cad-api-reviewer): bản gốc đã xóa vẫn vào `_capture` → khóa `….1` + vẽ trùng khi sửa tay → append không qua `Add`; bắt lỗi khi chèn / cắt; đóng block
  trước khi bấm chỗ đặt → Esc vẫn đóng → dời ra sau; nét sửa tay của bộ cũ chồng bản chèn → bỏ + cảnh báo; sai số chia cung chung với Core.
- Thử AutoCAD 2021 sau sửa: ⟳ 1, 2; Mở / Lưu; Trả; dời riêng bản chèn + ⟳ — đúng (spec "Ghi chú B4"). Chưa thử bằng kịch bản: Triển khai phòng mới (máy bật mở bảng).

## Việc tiếp theo
- Người dùng thử F 860–878.
- B5: mặt cắt / mặt đứng = block nhóm dựng từ mô hình; block sửa tay → giữ + báo.

## B5 (16/11, người dùng: "tiếp tục")
- Hỏi 3 câu (spec room-deploy "B5"): mặt cắt Triển khai phòng trước; gốc = trục đầu × cos sàn; lệch → thông báo + nút, HAI CHIỀU ngay trong B5 (người dùng trả lời tự do,
  hỏi lại để chốt phạm vi chiều đọc ngược).
- Core `SectionBlocks.cs` + đo trong `RoomDeployLayout` (19 test mới, 1334 xanh); Cad / Project `SectionBlockRenderer`, `SectionMatchNotice`, `TPA_DEPLOY_MATCH`,
  `IWallBuilder.PlaceOpening`, `BlockEditState` + `EditSync.DeferDuringBlockEdit`.
- Lỗi tìm khi thử (tìm gốc): (1) block vừa tạo bị xóa bởi bước dọn — `GetBlockReferenceIds` bỏ sót bản chèn cùng giao dịch → quét bản chèn; (2) dời mỗi đáy trần bị hiểu là lớp
  trần dày thêm → lớp đi theo gốc; (3) FILE THỬ của người dùng (lưu 10:37 16/11 — kịch bản không lưu, thu-song-song tắt tiến trình không lưu) có block tường chứa 566 nét
  triển khai + bản chèn TRUC / VATDUNG lồng → nguyên nhân khả dĩ: đồng bộ tự chạy lúc REFEDIT (đối tượng mới tự vào block đang sửa) → chặn. Tường trong file đó mất cửa.
  Thử tiếp trên BẢN SAO của Test_TP_Arch.bak (đường dẫn file thử trong %AppData% trả lại như cũ).
- Soát code (cad-api-reviewer): nét đo trùng khóa làm ToDictionary ném lỗi (sập ⟳ + đồng bộ lặp) → GroupBy; dọn bỏ sót bản chèn lồng; chặn REFEDIT quá rộng (mất grip) → chỉ lệnh
  vẽ lại chú thích; bản chèn dời tay làm block không cập nhật → chuẩn bị block tách khỏi Put; thông báo thiếu ở cập nhật bộ / ký hiệu; C lỗi vẫn dựng lại → chỉ khi ghi được;
  dựng dở; gốc chèn khi giữ block sửa tay; đọc đầu nét lệch nhiều; kẹp vị trí cửa hai đầu.

## Việc tiếp theo
- Người dùng thử F 879–885 (và F 860–878); lấy lại file thử sạch.
- B6: tự chọn tỷ lệ + khổ (ưu tiên mặt bằng và mặt cắt cùng tỷ lệ), mini panel khung tên đổi khổ / tỷ lệ.

## B6a + B6b (16/11, người dùng: "tiếp tục")
- Hỏi 3 câu + 1 câu làm rõ (spec "B6"): khổ chuẩn cố định → tìm tỷ lệ; hình quá dài → cả bộ xuống tỷ lệ mọi hình vừa; mini panel cho MỌI khung, vẽ lại đủ mọi loại → chia
  B6a / B6b / B6c.
- B6a Core `CommonSheet` + `BuildPerSheet` cùng tỷ lệ; mặc định Tự (bộ, mẫu, bảng). B6b: `ViewSheets / SheetKeys / SheetLayout`, `SheetPlaces`, `ISheetContent` +
  `ISheetPlacer.UpdateSheet`, mini panel ở module Bộ bản vẽ, `DeploySheetSync`. Test Core 1342 xanh.
- Thử AutoCAD 2021 bằng kịch bản + UI Automation (panel là cửa sổ có chủ — tìm theo handle tiến trình): lỗi tìm được — (1) panel không hiện khi chọn bằng LISP (sự kiện chọn
  lúc đang có lệnh bị bỏ) → xét lại lúc rảnh; danh sách khung chưa quét khi palette chưa mở → quét khi cần; (2) bộ cũ chưa có khóa khung → khung mặt cắt bị coi là khung
  chung → tra theo thứ tự hình (`ViewKeys`). Người dùng tự khôi phục file thử từ .bak (16/11).
- Soát (agent soát AutoCAD + giao diện) → sửa: không ghi đè khung có sửa đối tác chưa quét; `ISheetContent.Apply` trả `SheetContentResult` (báo vàng khi vẽ lại lỗi), chặn
  lúc REFEDIT; panel theo bản vẽ + chỉ khi chọn một khung + gộp hai lần đổi; bộ cũ lệch số khung → không ghép (test mới, 1343 xanh); `Sync` đọc nhanh từng khung, bỏ khung
  hai bộ cùng trỏ, gọi thêm sau Lưu dự án / kịch bản / block tầng / đổi lưới / chú thích; thông báo dùng khổ / tỷ lệ thật. Thử lại AutoCAD 2021: panel → 1:20 → A2, Tự → A3 1:50.
- Lưu ý thử: `(setvar "LOGFILEPATH" …)` trong script thử GHI VÀO HỒ SƠ AutoCAD chung với bản của người dùng → đã trả về thư mục mặc định; lần sau không đổi LOGFILEPATH.

## B6c1 (17/11, người dùng: "lam tiep")
- Hỏi 5 câu (spec "B6c"): mặt bằng tầng — MỖI TẦNG MỘT TỶ LỆ (người dùng chọn, không theo đề xuất "một tỷ lệ mọi tầng"); kịch bản tỷ lệ riêng; trích đoạn giữ phóng to + cùng
  kiểu dim khung + DIMLFAC (người dùng tự viết); tỷ lệ khung = hình chính; không ô Tự (nhắc vàng khi không vừa). Chia B6c1–B6c3.
- B6c1: Core `LevelScales` + `BuildingLevel.Scale` + `PlacedGrid.Scale`; `GridRenderer` / `ViewRenderer.AtScale` vẽ theo tỷ lệ lưới / tầng; `GridSync.FollowLevelScales`;
  `PlanSheetContent`; sửa TY_LE = đổi tỷ lệ tầng. Test Core 1358 xanh. Soát AutoCAD → sửa: bảng nhỏ hiện tỷ lệ tầng (không phải số trên khung), TY_LE không bị ghi đè,
  Transform giữ tỷ lệ, Sync khung bộ triển khai, khung có sửa đối tác → không đổi tầng, khung bao gồm tên + dim, các chỗ còn dùng bóng trục theo Cài đặt, tab / bảng tầng giữ tỷ lệ.
- Thử AutoCAD 2021 (script tạo mặt bằng tầng ở x = 60000, chép khung bao quanh, reactor lệnh ghi kết quả — KHÔNG đổi LOGFILEPATH): 1:100 → tên TL 1:100, bóng Scale 100,
  khung A3 1:100 giữa mặt bằng; ⟳ giữ; UNDO 2 về như cũ.

## B6c2 (17/11, người dùng: "tiếp tục")
- Không hỏi thêm (câu 1 của B6c đã chốt "mỗi tầng tỷ lệ riêng"). Core `LevelScales.ForLevel / Working` (test 1360 xanh); Cad `LevelAnnotationScale` + `LevelScaleFollowers`;
  bộ vẽ tường / cột / dầm / sàn / phòng theo tỷ lệ tầng của đối tượng; dim tạm theo tầng của tường; ba bộ "theo tỷ lệ tầng" gọi từ `PlanSheetContent` / `SymbolEditSync` /
  `SymbolPartnerApplier`.
- Soát AutoCAD → sửa: dời cửa dùng tầng của tường; file đối tác sửa TY_LE cũng vẽ lại; vùng tường có sửa chưa đồng bộ giữ; cột dời chưa đồng bộ bỏ qua (vẽ lại cột kéo theo tường
  đọc cài đặt lồng vào bản ghi khung đang ghi); đọc khung hỏng không làm hỏng lệnh vẽ; grip đọc khung một lần.
- Thử AutoCAD 2021: sửa TY_LE 1:50 → 1:100 + TPA_SYMBOL_SYNC → hatch tường 31 → 63, cột 57 → 110, nét đứt dầm 12,5 → 25, tag phòng 125 → 250; UNDO 1 về; ⟳ giữ.

## B6c3a (17/11, người dùng: "TIEP")
- Chia B6c3 thành a (kịch bản) / b (mặt cắt công trình) / c (trích đoạn). Không hỏi thêm (câu 2 + 4 + 5 của B6c đã chốt).
- Kịch bản tỷ lệ riêng: Core `ScenarioRules.ScaleOf / AnnotationRatio` (test 1362 xanh); `ScenarioRenderer` vẽ lại hệ trục + bộ dim "chỉ hình" theo tỷ lệ kịch bản, chép nội dung
  block nhóm TUONG, phóng / thu chú thích chép; `GridRenderer.DrawPlain`, `AnnotationRenderer.AddPlainDims`; bảng nhỏ khung kịch bản (`PlanSheetContent` nhận cả kịch bản).
- Soát AutoCAD → sửa: rò block ẩn danh mỗi ⟳ (dọn đệ quy), chữ căn giữa phóng lệch, bản chép nhóm giữ layer / màu, Leader cũ, hatch lỗi trả lại / bỏ chuyển màu / _USER,
  đoạn thò trục theo dim ở tỷ lệ kịch bản, kịch bản nhiều tầng ghi tỷ lệ riêng = tỷ lệ khung, bảng nhỏ tìm mặt bằng nguồn theo handle như bộ vẽ.
- Thử AutoCAD 2021 (script + UI Automation): tường rời và tầng đã Đóng block (+ Dim tự động) — 1:50 → 1:100 đúng; ⟳ giữ, block ẩn danh không tăng; UNDO 2 về. Một lần thử thấy
  TPA_SHEET_SETUP tự chạy khi chọn khung — đo bằng log tạm (call stack) lần sau không tái hiện; nghi do lần chạy dở khi phiên bị ngắt.

## B6c3b (23/11, người dùng: "tiếp tục")
- Không hỏi thêm (câu 4 + 5 của B6c đã chốt: tỷ lệ khung = hình chính, không ô Tự). Mặt cắt chưa đặt tỷ lệ riêng = ⚙ Cài đặt (mặt cắt không thuộc một tầng).
- Core `SectionRules.ScaleOf / OwnScale` (+ test, 1364 xanh); `SectionRenderer.FillSection` trong `AtScale`; `PlanSheetContent` nhận khung mặt cắt / mặt đứng.
- Soát AutoCAD (cad-api-reviewer): không lỗi chắc chắn; sửa 2 rủi ro — mặt đứng ngoài lưới chọn lưới theo bán kính bóng của từng lưới (trước dùng bán kính theo tỷ lệ đang vẽ →
  tên tự đặt có thể lệch lưới), câu nhắc tách khung tên chưa quét (TPA_SHEET_SYNC) / mặt cắt chưa quét (TPA_SYMBOL_SYNC); chú thích Core đặt đúng chỗ.
- Thử AutoCAD 2021 (bản sao file thử, không lưu; script + UI Automation trên tiến trình thử): 1:50 → 1:100 chữ ×2, bóng trục ×2, khung A3 1:100; ⟳ giữ; UNDO 2 về như cũ.
- Dụng cụ thử trong scratchpad bị dọn giữa hai phiên — chép lại `shot-pid.ps1` / `uia-sheet.ps1` từ nhật ký trò chuyện.

## B6c3c (23/11, người dùng: "tiếp tục")
- Không hỏi thêm (câu 3 + 4 của B6c đã chốt). `DetailView.PlanScale` đổi nghĩa thành tỷ lệ khung (giữ tên JSON). Core `DetailRules.FrameScale / DimLengthFactor / CopyRatio`
  (+ test, 1367 xanh). Trích đoạn: chú thích theo tỷ lệ khung, dim thật kiểu dim khung + DIMLFAC, chú thích chép thu trước khi phóng, bỏ chép lưới / trục / bóng; lúc tạo tỷ lệ
  khung = tỷ lệ lưới tại vùng (trước: Cài đặt). Bảng nhỏ khung trích đoạn + trích đoạn trong khung khác tính lại độ phóng.
- Soát AutoCAD → sửa: bỏ qua bản COPY chưa đồng bộ (trùng mã) khi tìm / vẽ lại trích đoạn, mở ghi trên layer khóa (cả mặt cắt / kịch bản), khung bao trích đoạn không theo
  bản chép XCLIP, lưới / trục / bóng không chép vào trích đoạn, tỷ lệ khung lúc tạo theo lưới. Để lại (ghi spec): bộ dim tự động / hatch trong block dùng chung bị phóng;
  sửa TY_LE mặt bằng không tính lại trích đoạn cùng khung.
- Thử AutoCAD 2021: lần đầu khung không đổi — log `%LocalAppData%\TP-Arch\logs` báo eWasErased ở `DetailExtents` (duyệt block vừa vẽ lại) → kiểm `IsErased`; chạy lại đúng:
  1:25 → 1:100 phóng ×4, DIMLFAC 0,25, số 4000, khung đổi; ⟳ giữ; UNDO 2 về.

## Đổi khổ / tỷ lệ tự do (23/11, người dùng gửi ảnh khung bộ triển khai)
- Người dùng: "cho phép người dùng có thể tự do chuyển đổi khổ, tỷ lệ, cho dù khung tên bị dính, chỉ hiện cảnh báo chứ không được tự nghiêm cấm". Hai chỗ đang chặn / tự đổi:
  (1) Core `DeploySheet.PlacePaper` — hình không vừa khổ chọn → khung dùng khổ gợi ý; (2) khung / mặt cắt / trích đoạn có chữ sửa chưa đồng bộ → từ chối "chạy TPA_SHEET_SYNC trước".
- Sửa: `DeploySheet.KeepChosen` (khổ người dùng chọn giữ đúng, chỉ cảnh báo; Tự vẫn tự chọn); `UpdateDirect` nhận chữ sửa tay trong `TPA_SHEET_SETUP` rồi đổi; `PlanSheetContent` nhận sửa mặt cắt
  / trích đoạn bằng `SymbolEditSync.Sync` phạm vi một đối tượng rồi đổi. Soát AutoCAD → sửa: câu báo bảng triển khai / lệnh triển khai, layer khóa, chỉ tự nhận trong lệnh đổi ở bảng
  nhỏ (⟳ không nhận sửa của đối tác), báo cả chữ không nhận được, KeepChosen chỉ khi có khổ chọn.
- Thử AutoCAD 2021 (bản sao file thử, không lưu): khung một hình của bộ triển khai, sửa tay TEN_BAN_VE → bỏ Tự, A4, 1:20 → khung A4 1:20 (hình tràn), tên sửa tay giữ.

## Khung tên theo quy chuẩn ký hiệu (23/11)
- Người dùng gửi ảnh Properties khung (TPA_KHUNG_A3N_25, Scale 1): "xem lại quy chuẩn tỉ lệ khung tên"; hỏi 1 câu (3 phương án) → người dùng trả lời bằng ảnh ký hiệu hướng
  nhìn Scale X = 50: "thiết lập khung tên có tỉ lệ theo quy chuẩn như kí hiệu". → block cỡ giấy `TPA_KHUNG_A3N`, Scale = tỷ lệ, co giãn đều; sửa Scale = đổi tỷ lệ (phương án đề xuất).
- Core `SheetRules.PaperFrame`, `SheetObjects.BlockName` (bỏ tỷ lệ) / `IsPaperBlock` / `ScaleFromInsert` (+ 3 test, 1370 xanh). Sheets: `SheetRenderer` chèn Scale = tỷ lệ; `SheetEditSync`
  Scale sửa tay → tỷ lệ mới (đồng bộ tự chạy sau SCALE / Properties) → `ISheetContent.Apply` vẽ lại hình bên trong.
- Soát AutoCAD → sửa: giữ dấu Scale (khung MIRROR không nhảy chỗ), ghi tỷ lệ mới ngay trong `Rewrite` (SCALE quanh góc khác vẫn tìm đúng hình), `Rewrite` không đặt lại Scale sửa
  tay chưa quét, bộ áp đối tác: file đang mở nhận tỷ lệ theo Scale X / file đối tác báo, lỗi từng khung có Toast.
- Thử AutoCAD 2021: ⟳ chuyển 5 khung (A3N_25 ×4, A3N_50) → `TPA_KHUNG_A3N` Scale 25 / 50, cỡ + chữ giữ, block cũ xóa; SCALE ×2 quanh góc trái dưới và quanh góc phải trên → 1:100, bộ
  triển khai vẽ lại. Chưa thử: khung MIRROR, sửa Scale X trong Properties (cùng đường với SCALE), Ctrl+Z.

## Viền mặt bằng phòng = nét đứt mặt bằng gốc (24/11)
- Người dùng gửi ảnh (viền nét đứt bao NGOÀI dim + bóng, 3 hàng dim với 2 trục): viền y hệt nét đứt mặt bằng gốc (chỉ độ dày / khoảng hở theo tỷ lệ), bấm viền đổi tỷ lệ, thứ tự
  viền → dim → bóng, 2 trục = 2 hàng dim. Sửa theo ảnh thử — không hỏi; ghi câu 8 trong spec (mục B6c).
- Core: `RoomDeployRules.Border` / `DimRows` / `AxisStations`, `RoomDeployInput.MarkupScale`, `PolygonClip.SegmentInPolygon` / `Contains`; mặt bằng tầng chưa đóng cũng cắt theo
  đường bao + cách đều d; bỏ viền TK11 cho mặt bằng (+ 9 test, 1380 xanh). Abstractions `ISheetContent.IsViewBorder`; Sheets mở bảng khi bấm viền, chọn lại khung sau khi đổi.
- Soát AutoCAD → sửa: đổi nét đứt ở mini panel vẽ lại bộ, viền khóa cố định + không giữ như nét sửa tay, đoạn nằm trên đường bao giữ (Cách tường 0), đồ lọc theo đường bao, bảng
  Triển khai bỏ chọn viền cho mặt bằng, dấu nguồn thêm mục → bộ cũ vẽ lại một lần ở ⟳.
- Thử AutoCAD 2021 (bản sao Test_B6m, tầng chưa đóng): viền như nét đứt gốc, dim 2 hàng / phía (chi tiết + trục 5000 / 4000), bóng ngoài; bấm viền → bảng BV-01 → 1:100 vẽ lại,
  bảng vẫn mở. Chưa thử: tầng đã đóng block, đổi nét đứt ở mini panel, phòng chữ L.

## Chân dim theo quy chuẩn + tự do dời trong khung (24/11)
- Người dùng gửi ảnh góc A-1 (gióng dim chỉ là gạch ngắn): "đồng bộ chân dim theo quy chuẩn … tự do move … kể cả khung tên, không được khóa hoặc tự phục hồi". Sửa theo ảnh thử —
  không hỏi; ghi câu 9 trong spec (mục B6c).
- Tái hiện trước khi sửa (AutoCAD thử): dời khung → `DeploySheetSync` kéo về ở lần vẽ lại sau; chữ khung tên dời → `SetAttributes` đặt lại theo ATTDEF (ATTDEF lại khóa vị trí
  nên grip không dời được); viền: lượt trước cho "luôn vẽ lại" = tự phục hồi.
- Sửa: `DimLine.Foot`; `SheetFrame.Placed` + `SheetRules.PlaceKeepingUserOffset` (+ 3 test, 1383 xanh); `ToolBlocks.MovedAttributes` / `SetAttributes(moved)`; ATTDEF khung tên + tên
  hình mở khóa; dời khung bằng TransformBy; viền sửa tay giữ, bỏ khi đổi nét đứt / tỷ lệ.
- Soát AutoCAD → sửa: ATTDEF khóa (grip không dời được), khung cũ chưa ghi chỗ đặt bị kéo về một lần, khung lật, ATTDEF đổi (lệch tính theo ATTDEF), Matches so chỗ đã ghi.
- Thử AutoCAD 2021: chân gióng đúng; khung / dim / viền / chữ dời giữ qua đồng bộ + ⟳; 1:100 → khung = chỗ tool + 3000, chữ đúng chỗ tương đối; khung cũ dời trước ⟳ giữ.
  Chưa thử: kéo grip ô khung tên bằng tay, khung MIRROR, đổi khổ A3 → A2 với chữ đã dời.

## Khung đứng yên khi dời hình + luật chung (24/11)
- Người dùng: "move cả mặt bằng trích đoạn thì khung bản vẽ tự động move theo" → `PlaceKeepingUserOffset(resized)`: khung không đổi cỡ → đứng yên. Thử AutoCAD: dời 99 đối
  tượng mặt bằng phòng +5000 → đồng bộ + ⟳ → khung đứng nguyên.
- Người dùng: đưa quy chuẩn dim + tự do vẽ thành quy chuẩn chung → `AGENTS.md` mục 29 (tự do vẽ, không khóa / không hoàn lại thao tác) + 30 (quy chuẩn dim); annotations.md
  ghi luật dim là luật chung; `.claude/rules/cad-api.md` thêm dòng; pitfalls: gán Position không dời thuộc tính, LISP ssget theo vùng màn hình.

## Bóng trục ½ khoảng dim + bố cục tự do (24/11)
- Người dùng (ảnh 1:25): bóng trục cách dim ngoài cùng ½ khoảng; dời mặt bằng thì mặt cắt không được dời theo; bố cục / sắp xếp bản vẽ tự do. Sửa theo ảnh — không hỏi; spec câu 10.
- Lần 1: độ dời so với chỗ tự xếp + khung bao gộp. Soát AutoCAD chỉ ra: xoay / phóng bị coi là dời, bố cục tự xếp đổi làm hình đã dời nhảy, dời nguyên hình làm mất sửa tay
  khác, khung chung không tính chỗ dời, "Vẽ lại cả nét sửa tay" bỏ qua bố cục. → Làm lại: điểm mốc từng nét (`DeployTag.Ref`), lệch CÙNG vectơ mới là dời nguyên, GHIM gốc hình
  tuyệt đối, bù chung cho hình chưa ghim khi neo dời, `MovedOnly` giữ nét có sửa khác, `PlacedBounds` cho khung chung, Apply chạy cả khi bỏ sửa tay, dọn mục hình đã tắt.
- Thử AutoCAD: lần đầu `MovedOnly` dùng Clone → InvalidCastException trong Fingerprint + vân tay sai (thuộc tính / hatch) → đổi sang dịch tạm trên nét thật. Kết quả: ½d đúng
  (175 = ½ × 350); A dời nguyên + mặt bằng dời → vẽ lại mới đúng chỗ; B xoay → giữ; khung đứng yên. Core 1389 xanh.

## Đổi một khung không kéo khung khác (24/11)
- Người dùng (ảnh trước / sau): đổi khung BV-01 thì khung mặt cắt bị vẽ lại lệch. Gốc: tỷ lệ chung "Tự" của bộ tính lại khi mặt bằng có tỷ lệ riêng + bố cục tự xếp theo cỡ mặt bằng
  mới. Sửa: `RoomDeploy.KeepOtherSheets` (+ test, 1390 xanh), ghim mọi hình trừ mặt bằng ở chỗ vẽ (DrawLoose). AGENTS.md mục 29 thêm "thay đổi trên MỘT đối tượng chỉ ảnh hưởng
  đối tượng đó". Thử AutoCAD: 160D 1:50 → 1:100 → 4 khung khác + A–D đứng nguyên.
- Script thu-song-song.ps1 đóng "AutoCAD thử lần trước" mà nó ghi nhớ — hôm nay vài lần đóng AutoCAD không do phiên này mở (8556, 6456, 18956, 25468): có thể là AutoCAD thử của
  người dùng. Đã báo người dùng.

## Dim tới mặt vữa + ký hiệu đồng bộ (24/11)
- Người dùng (ảnh góc P1): dim lớp vữa không dim lõi; ký hiệu giữa các bản vẽ đồng bộ trước, sau mới bấm chọn kiểu. Sửa theo ảnh (phần chọn kiểu = chặng sau, sẽ hỏi).
- Gốc dim: biên phòng = mặt lõi (`RoomRules.FaceLines`), dim tự động dùng khối lõi. Sửa: `FinishInset` (mặt bằng phòng), lớp cắt vữa trong (mặt cắt phòng),
  `SectionSolids.FromWallFinished` (dim tự động). Ký hiệu: hướng nhìn = `DeployMarkupRules.ElevationSymbol` / ký hiệu tự vẽ, tag phòng = `TagLayout` + `TagLines`.
  + 4 test (1393 xanh). AGENTS.md mục 30 thêm luật vữa, mục 31 mới (ký hiệu đồng bộ).
- Thử AutoCAD (Test_B6c3b — bản sao Test_B6m trong thư mục tạm đã không còn): hướng nhìn cùng block TPA_TK_HUONG_AC0FF954, tag cùng cỡ, dim 230 / 4470.

## Ký hiệu cùng chức năng, đồng bộ hai chiều — S1 (24/11)
- Người dùng: ký hiệu trên trích đoạn phải có chức năng / mini panel như mặt bằng gốc, mọi thứ đồng bộ. Hỏi 1 câu (phạm vi sửa) → "Đồng bộ + Chỉ bản vẽ này" → chặng S1–S3
  (spec câu 12). AGENTS.md mục 31 bổ sung.
- S1: ký hiệu hướng nhìn trích đoạn cùng thẻ nguồn → cùng mini panel, Tab, đọc ngược chữ; [Đồng bộ | Riêng]. Soát AutoCAD → sửa: tên đổi bị hoàn lại khi ký hiệu trích đoạn
  bị giữ (ghi lại chữ), sửa chữ dài bị coi là dời (điểm mốc bản chèn = điểm chèn), MarkupChanged khi tắt ký hiệu gốc, nạp mẫu riêng, Tab qua neo panel, khóa `/S/elev`, đổi
  mẫu chung chỉ vẽ lại bộ đồng bộ. Soát UI → ô đánh dấu đổi thành nút gạt như phần nét đứt. +1 test (1394 xanh).
- Thử AutoCAD: A → A1 trên trích đoạn, A1 → A2 trên mặt bằng gốc khi ký hiệu trích đoạn đã dời — đúng, không quay về.
- SỰ CỐ: thu-song-song.ps1 đóng AutoCAD thử của người dùng (PID 24732, Test_TP_Arch.dwg) — đã báo; từ nay kiểm Get-Process trước khi chạy.

## Mặt cắt theo quy chuẩn chung (24/11)
- Người dùng (ảnh MẶT CẮT A 1:25): review + nâng cấp toàn diện mặt cắt theo quy chuẩn đã thống nhất; ký hiệu vật liệu + bảng ghi chú là bước SAU.
- Soát ảnh + code `RoomDeployRules.Section`: viền bao cả dim (ngược mục 30), không có hàng trục, dim đứng tự đặt, bóng = vòng + chữ rời (ngược mục 31), ghi chú lớp chữ nhỏ /
  so le / trần treo dưới gạch / đè cửa. Sửa hết (spec câu 13). Xuất hình mặt cắt từ Core ra SVG → PNG (Edge headless) để soát bằng mắt thay AutoCAD.
- cad-api-reviewer: không lỗi chắc chắn; rủi ro bóng cũ (vòng / chữ) đã bị sửa tay sẽ được giữ cạnh bóng mới (chấp nhận — mục 29 giữ sửa tay); ô xem trước cỡ số dim rơi về
  2,5 × tỷ lệ khi hình không có chữ (đã sửa). +3 test (1397 xanh), build 2021 / 2025 xanh.
- KHÔNG chạy thử AutoCAD: AutoCAD thử của người dùng (PID 29388, Test_TP_Arch.dwg) đang mở.

## Mặt cắt lượt 2 (24–25/11)
- Người dùng (ảnh mặt cắt A trong AutoCAD + bảng Layer & màu + ảnh hatch ANSI31 45° tỉ lệ 50): 8 mục — layer, viền, bỏ hatch vữa / trần, sàn dư qua trục 1, thiếu dầm, thiếu
  trục cao độ, cửa / lanh tô, cấu tạo trần thạch cao. Hỏi 2 câu về dầm → "Tạo dầm thật", "Theo trục lưới". Làm hết (spec câu 14).
- cad-api-reviewer: 2 lỗi chắc chắn đã sửa (⟳ ở layout giấy đánh cờ "đã xét dầm" mà không tạo; mở block tầng trước khi biết có dầm để thêm) + rủi ro đã sửa (bắt mọi
  lỗi, phòng cùng tầng xét chung, REFEDIT, tầng khác đang đóng block, tầng không còn). ui-reviewer: bỏ nhóm "Viền bao" ổn; code Frame* để lại (ghi chú không dùng).
- +3 test (1399 xanh), build 2021 / 2025 xanh. Soát hình bằng SVG xuất từ Core. KHÔNG chạy AutoCAD: AutoCAD thử của người dùng (Test_TP_Arch.dwg) đang mở.

## Mặt cắt lượt 3 (25/11)
- Người dùng (ảnh mặt cắt A 1:25 sau lượt 2): review + nâng cấp theo quy chuẩn + đề xuất. Đo điểm ảnh: không còn hatch nào (ảnh lượt trước còn) → gốc: lượt 2 đặt
  `PatternAngle` trước `SetHatchPattern` (eInvalidInput theo diễn đàn Autodesk; bắt lỗi → xóa hatch). cad-api-reviewer: thứ tự mới đúng cả 2021 / 2025, nhưng NHẮC: hatch lát
  sàn kịch bản (UserDefined) vẫn đặt góc trước mà chạy → gốc chưa chắc 100 % — góc 0 nay y hệt trước lượt 2; nếu vẫn mất hatch thì xem `ClipToBorder` / layer.
- Thêm: khung / kính / khuôn / cánh ở ô cửa bị cắt, dim bậu / đầu cửa cắt, dầm nhìn thấy = nét thấy. 3 đề xuất chờ chốt (spec câu 15). +3 test (1402 xanh), build 2021 / 2025
  xanh. KHÔNG chạy AutoCAD: AutoCAD thử của người dùng (PID 2820, Test_TP_Arch.dwg) đang mở.

## Mặt cắt lượt 4 (25/11)
- Ảnh thử lượt 3: hatch đã hiện lại (xác nhận gốc = đặt góc trước mẫu). Người dùng: thiếu nét vữa, sàn lòi ra so với trục / dầm, lanh tô mặc định 100, vữa bọc trên dưới cửa;
  ghi chú vật liệu bằng leader + chữ ra ngoài viền (chức năng mới — hỏi từng câu).
- Sửa (spec câu 16): sàn tới mặt kết cấu, vữa nối lên mặt dầm / mép sàn, vữa trong tới đỉnh tường, vữa bọc ô cửa, lanh tô 100. +1 test (1403 xanh), soát hình SVG từ Core,
  build 2021 / 2025 xanh. KHÔNG chạy AutoCAD (AutoCAD thử của người dùng đang mở).

## Ghi chú vật liệu bằng leader (25/11)
- Hỏi 3 câu: bố cục → "Theo phía gần"; nội dung → "1 leader 1 dòng, chỉ ghi vật liệu hoàn thiện" (người dùng tự gõ); đối tượng → "Multileader". Giữ điểm bắt: tool quyết theo
  lời người dùng (chỗ chữ giữ, chấm theo cấu kiện trừ khi đã dời chấm, chữ theo dữ liệu trừ khi đã sửa) — spec câu 17.
- Core `MaterialNotes` / `StackNoteYs` / `DeployNote` / `DeployNoteRules` / `DeployTag.Note`; Cad `NoteEntity` / `FollowNote` / `EnsureNoteStyle`; ô xem trước vẽ ghi chú. Soát hình SVG.
- cad-api-reviewer: không lỗi chắc chắn; 5 rủi ro đã sửa (chữ canh trên tránh AutoCAD đổi canh → vân tay sai; ghi chú không dự phần nhận ra dời nguyên hình; ghi chú tạo hỏng
  thì xóa; một ghi chú lỗi không hỏng cả ⟳; vân tay MLeader an toàn khi đối tác đổi loại nội dung) + chỉ mở ghi khi có đổi. +4 test (1406 xanh), build 2021 / 2025 xanh.
  KHÔNG chạy AutoCAD (AutoCAD thử của người dùng đang mở).

## Mặt cắt lượt 5 + leader như trích đoạn (25/11)
- Người dùng (ảnh mặt cắt A + ảnh ký hiệu trích đoạn): tường kéo tới đáy sàn, dim 4 phía, dim 900 không 915, thứ tự nét, thiếu ghi chú tường, leader như trích đoạn + mini panel
  (mẫu nội dung, kiểu leader), bỏ lanh tô nét đứt tường thấy. Hỏi 3 câu: Multileader / mẫu trên máy theo loại / ghi vào phòng + Đồng bộ|Riêng.
- Làm phần nét / dim / leader (spec câu 18). +4 test (1409 xanh; test khổ A3 → A2 vì bộ rộng thêm), soát hình SVG, build 2021 / 2025 xanh. KHÔNG chạy AutoCAD.

## Mini panel ghi chú vật liệu (25/11)
- Panel + lệnh `TPA_ROOM_DEPLOY_NOTE` + thư viện mẫu trên máy + thiết lập ghi chú trong bộ (spec câu 19). +3 test (1412 xanh), build 2021 / 2025 xanh.
- cad-api-reviewer: không lỗi chắc chắn; đã sửa: ghi chú chưa kéo đổi ở panel vẫn vẽ lại từ dữ liệu (đóng lại vân tay), vân tay Multileader tính mọi đỉnh + đầu mũi tên (giữ
  công thức cũ để nhận ghi chú cũ), hàng đợi panel xóa khi đổi ghi chú / ẩn, lệnh chỉ áp ghi chú đang sửa, lỗi một ghi chú không hỏng lệnh, không tạo được đầu → giữ đầu cũ +
  báo, đổi bản vẽ ẩn panel ghi chú. ui-reviewer: Enter trả focus về bản vẽ (trước bị ngược), ô Mẫu giữ giá trị thật (chọn lại cùng mẫu vẫn áp), danh sách trống → ô mờ + nhắc.
  KHÔNG chạy AutoCAD (AutoCAD thử của người dùng đang mở).

## Mặt cắt lượt 6 — leader + chữ (25/11)
- Ảnh thử: Multileader mất điểm gãy, chữ ngang vai (AutoCAD tự xếp); hình mẫu người dùng: leader layer ký hiệu + chữ layer chữ. Hỏi 1 câu → "Leader + chữ như trích đoạn".
- Bỏ cos trần + dim dầm, nét thấy má cửa, ghi chú Leader + DBText (spec câu 20). cad-api-reviewer: chữ cột trái (canh trái) dời bị coi là chưa sửa (vân tay đọc
  AlignmentPoint) → sửa đọc Position; đồng bộ có thể lặp → xét "rời leader" theo chỗ nhớ của chữ + ghi lại chỗ nhớ chữ đã sửa không còn trong hình; mở ghi trên layer khóa;
  mũi tên đặc = kiểu dim riêng; EvaluateLeader sau khi dời đỉnh; cờ "chỉ ghi chú" ở bộ theo dõi. +1 test sửa (1412 xanh), build 2021 / 2025 xanh. KHÔNG chạy AutoCAD.

## Gióng chữ ghi chú khi đổi phía + hỏi ký hiệu cos (25/11)
- Chữ ghi chú kéo sang phía bên kia → đổi canh + gióng đầu ngoài theo cột (spec câu 21). Ký hiệu cos: hỏi 3 câu (cả 3 nơi đồng bộ / tròn mặt bằng + tam giác mặt cắt /
  mẫu · tên · số cos gõ tay · phía · Đồng bộ|Riêng) — spec câu 22.

## Ký hiệu cos C1 (25/11)
- Core `LevelMarkTemplates` / `LevelMarkRules` (+ `Apply`, `LevelMarkEdit`), `RoomDeploy.LevelMarks`; mặt cắt dùng mẫu, phía trái / phải; panel + lệnh `TPA_ROOM_DEPLOY_LEVEL`.
- cad-api-reviewer: bật lại Riêng ghi đè mục riêng cũ + phía riêng của hình bị tắt khi tắt một ký hiệu → sửa ở Core `Apply` (có test); ký hiệu xoay / đổi layer / kéo thuộc tính
  bị vẽ lại → chỉ vẽ lại khi chỉ sửa chữ; chữ EATTEDIT đọc ngược; không thấy bộ → cảnh báo; bộ không vẽ lại được vẫn lưu thiết lập; lời nhắc bộ khác không in; khung tên chỉ
  bộ vẽ lại; bộ theo dõi đọc nhẹ. ui-reviewer: nút mắt đổi ngay, nút ↺ cập nhật, Enter không đổi vẫn trả focus, ô trống, chữ gõ dở áp trước khi đổi ô khác.
- +7 test (1419 xanh), build 2021 / 2025 xanh. KHÔNG chạy AutoCAD (AutoCAD thử của người dùng đang mở).

## Kích thước ký hiệu cos theo mẫu người dùng (25/11)
- Người dùng: file thử có 2 ký hiệu cos chuẩn 1/100, sửa kích thước theo đó, tỉ lệ như ký hiệu hướng nhìn. AutoCAD thử của người dùng đang mở (Test_TP_Arch.dwg) → KHÔNG
  dùng thu-song-song; đọc BẢN SAO bằng `accoreconsole.exe` + LISP (định nghĩa block, thuộc tính) — bản đã lưu không còn bản chèn, suy Scale 10 từ cỡ chữ 26 / 20.
- `LevelMarkTemplates` vẽ đúng số đo (mm giấy), test so từng số. 1419 xanh, build 2021 / 2025 xanh.

## Ký hiệu cos lượt 2 — theo bản chèn thật (25/11)
- Người dùng (ảnh so sánh): tam giác tool vẫn to hơn mẫu; hatch đổi màu như mẫu; 1/25 chữ cos 62,5 / tên 50, factor 0,8.
- Gốc lỗi: lượt trước suy Scale 10 từ cỡ chữ định nghĩa block; bản chèn thật (đọc lại bản sao bằng Core Console — `vlax-ename->vla-object` không chạy được trong Core
  Console, dùng entget) cho `level_sec1` Scale 1,736 ở 1/25 → tam giác to gấp 1,44. `level_elev` (*U158) đúng Scale 10. Chữ trên bản chèn đã bị dời so với ATTDEF → lấy chỗ chữ theo bản chèn.
- `LevelMarkTemplates`: số tam giác mới, chữ 2,5 / 2,0 factor 0,8, vùng tô chuyển sang `HatchLoops` (hatch SOLID xám 251 như ký hiệu hướng nhìn). 1419 xanh, build 2021 / 2025 xanh.

## Ô tô cos tròn tràn vòng + quy tắc mini panel (25/11)
- Ảnh người dùng: ô tô cos tròn thành hai đốm tràn ra ngoài. Gốc: `ArcFit.Compress` sai số 0,6 mm (mm thật) trên hình mm giấy R1,667 → tâm quạt lọt sai số, vòng gộp
  thành cung sai. `EntityFactory.AppendHatch` thêm `arcTolerance`; ký hiệu dùng 0,01. Test tái hiện (diện tích ¼ vòng; sai số mặc định ra diện tích khác). 1420 xanh.
- Người dùng gửi 7 mục: (1) cos tròn — đã sửa; (7) quy tắc "mọi đối tượng tool vẽ có mini panel" → AGENTS.md mục 32; (2)–(6) tag phòng 1 dòng + diện tích, cos mặt bằng
  dưới tên, mini panel viền trích đoạn (ẩn / hiện tên + cos, tỷ lệ riêng), sửa cấu kiện ngay trên hình triển khai, dời ký hiệu cắt → mặt cắt cắt lại = chức năng mới →
  hỏi người dùng từng câu (ghi vào spec room-deploy câu 23+).

## Tag phòng v2 — R1 (25/11)
- Hỏi 8 câu (2 lượt) cho mục 2–6 → spec room-deploy câu 23, chặng R1–R6.
- R1: tag 2 dòng (tên Arial Bold 2,5 mm giấy, diện tích 2,0), COS thành thuộc tính ẩn, cờ ẩn tên / diện tích trên phòng + nút mắt mini panel phòng, Invisible trên mọi tag
  (gốc + triển khai, cả tag đã dời tay); đọc ngược ẩn / hiện đổi bằng Properties. Bộ soát AutoCAD: UpgradeOpen trên thuộc tính đã mở ghi (sửa: mở ForWrite), đè ẩn / hiện
  của đối tác (sửa: AdoptVisibility), tag giữ không nhận ẩn (sửa: RefreshKeptRoomTags), băm tên block thiếu kiểu chữ (sửa). Bộ soát UI: nút mắt lệch 3 px (sửa).
- 1421 test xanh, build 2021 / 2025 xanh. Chưa thử AutoCAD (F 1014–1018).

## Cos mặt bằng dưới tag — R2 (25/11)
- Bộ triển khai: ký hiệu cos loại `plan` dưới tag (mini panel cos, mục chung `*mb`). Mặt bằng gốc: block cos riêng mỗi phòng (`tpa.roomcos`), tách phần dựng block ký hiệu
  sang `TPArch.Cad.AutoCAD.Interop.SymbolBlocks` để module Nội thất dùng chung.
- Bộ soát AutoCAD lượt 1 chỉ ra 11 ca (dời hai lần khi MOVE cả tag + cos, cos đã xóa tự hiện lại khi sửa ở panel, cắt / dán bị hiểu là xóa, COPY ra hai cos, layer khóa,
  chữ EATTEDIT bị đè, đổi tỷ lệ đè chữ, bộ triển khai vẽ lại thừa do handle, cos mồ côi, quét chậm ở bộ chọn) → viết lại: Core `RoomLevelMarkRules.Place / CosText` (test),
  `ResolveLevelMark` (handle → tìm theo mã phòng / mã gốc khi COPY, mở ghi), `AdoptVisibility` nhận cos bị xóa, `EraseOrphanMarks` cuối TPA_ROOM_UPDATE, băm bỏ handle.
- Đã kiểm: tag phòng + cos luôn ở ngoài block nhóm (`GroupBlockGroups.Of` = null cho phòng) → dọn mồ côi không xóa nhầm. 1424 test xanh, build 2021 / 2025 xanh.

## Ảnh thử R1 + R3 + R4 (25/11 tối)
- Ảnh: tag gốc vàng nhỏ, tag triển khai vàng sẫm (khác layer chữ) → đồng bộ: chữ tag lên layer chữ chuẩn ở cả hai nơi, hệ số rộng 0,8, khe 0,6; tên dưới vạch cos = 2,5 mm.
- Ảnh chưa thấy cos dưới tag; file thử đã lưu lúc 16:49 (trước R1) nên không đọc được trạng thái — chờ người dùng thử lại.
- R3: nút mắt "Tag phòng" / "Cos" trên bảng khung (bấm viền / khung mặt bằng phòng) qua `ISheetContent.Toggle`; R3b tỷ lệ riêng để chặng riêng (phạm vi lớn — xem spec câu 23).
- R4: đường cắt mặt cắt A–D qua tâm ký hiệu hướng nhìn đã ghim trên mặt bằng gốc (`CutDepth`, `CutKey`).
- Bộ soát AutoCAD: tag / cos dời tay không ẩn (sửa: Visible theo nút mắt), bấm liền tay mất lần bấm (sửa: gộp trong một lệnh), khung chung (sửa), layer dự phòng lệch (sửa:
  TPA_TK_* như bộ triển khai), thiếu báo mặt cắt lệch (sửa). Bộ soát UI: nút mắt sang phải + chữ mờ trạng thái, hàng Cos ngay dưới Hạ cos, bỏ converter trùng.
- 1426 test xanh, build 2021 / 2025 xanh. Chưa thử AutoCAD.

## R3b + R5 (25/11 khuya — người dùng: "r3b xong làm luôn r5")
- R3b: Core `DeployMagnify` (phóng cả hình), `RoomDeploy.DetailScales`, `BuildAt` dựng mặt bằng ở tỷ lệ hình; renderer `Dimlfac`, block nhóm × k; ô "Tỷ lệ hình" trên bảng khung.
- R5: bấm cấu kiện trong block nhóm / mặt cắt → tìm dưới con trỏ (PointMonitor theo bản vẽ), thông báo nút Sửa → `TPA_ROOM_DEPLOY_PICK`; lanh tô nguồn `lintel` + mini panel
  lanh tô + `TPA_ROOM_DEPLOY_LINTEL` (thiết lập chung, vẽ lại bộ + bảng thống kê).
- Bộ soát AutoCAD (14 điểm) → sửa: tỉ lệ nét viền phóng, KeepOtherSheets, CommonSheet bỏ hình phóng, bảng thống kê lanh tô, panel lanh tô giữ mở, không tự mở block tầng
  khi bấm (thông báo nút Sửa), SkipCommands, đo khoảng cách trước khi đọc dữ liệu + nhớ một lượt, tường xiên đo theo nét, điểm con trỏ theo bản vẽ + trong khung bản chèn,
  chặn REFEDIT / BEDIT, dấu `|lintel2511`, báo không tìm thấy. Bộ soát UI: nhãn "Vẽ" / "Đang vẽ", bỏ dòng lặp, số sai trả lại + cảnh báo, ô tỷ lệ cách đều, xếp tỷ lệ lạ.
- 1428 test xanh, build 2021 / 2025 xanh. Chưa thử AutoCAD: XCLIP bản chèn có Scale; mini panel cửa có hiện sau TPA_ROOM_DEPLOY_PICK.

## Sửa theo ảnh thử (26/11 — người dùng: "Tách riêng minitab của khung bản vẽ và của khung viền trích đoạn", "check các lỗi khi move kí hiệu cắt không cập nhật đồng bộ",
   ảnh toast "Lỗi khi triển khai phòng / cập nhật phòng / mở cấu kiện")
- Log %LOCALAPPDATA%\TP-Arch\logs: `RoomRenderer.ResolveLevelMark` — `HandleMark(...) is ObjectId own` luôn đúng (struct) → `GetObject(Null)` eNullObjectId ở MỌI lần tạo / cập nhật
  phòng chưa có cos → triển khai phòng lỗi, cos dưới tag không bao giờ tạo (giải thích ảnh 25/11 không thấy cos). `TPA_ROOM_DEPLOY_PICK`: `FindInModel` duyệt `ModelEntities` (gồm
  trong block nhóm) → "thấy" cửa trong block đóng, không mở tầng, `SetImpliedSelection` eInvalidInput.
- R4 gốc: `CutDepth` so `markup.Elev` (toạ độ thật) với cạnh phòng (toạ độ lưới) → `RoomDeployInput.CutPoint` = `source.ToModel(Elev)`. Ký hiệu trên mặt bằng triển khai: nhớ chỗ
  (`DeployMarkup.DrawingElevX/Y/Magnify`), dời riêng → ghim chung + vẽ lại (`AdoptDrawingElevMove`, `DeployViewShifts.OwnMove`).
- Panel khung / viền tách (`SheetQuickViewModel.IsBorder`, `SheetService.HoldBorder`).
- 1430 test xanh, build 2021 / 2025 xanh. Bộ soát cad-api / ui bị dừng do hết hạn mức API — tự soát; nên chạy lại ở phiên sau. Chưa thử AutoCAD (F 1043–1048).

## R6 + soát lại (26/11 — người dùng: "làm tiếp")
- Bộ soát UI cho bản tách panel: đổi tên "Viền hình" (thuật ngữ "trích đoạn" là ký hiệu chi tiết trên mặt bằng gốc), ô Khổ thêm khoảng dưới, icon viền cân giữa, panel viền nạp
  lại mà hình không còn gì riêng → ẩn (không đổi tại chỗ sang panel khung). Giữ chữ "Đang hiện / Đang ẩn" (lượt soát trước yêu cầu thêm).
- R6: đường bấm → cấu kiện gốc của R5 đã đủ cho tường / cột / dầm / sàn; test mới phát hiện sàn trên mặt cắt mang mã PHÒNG → `SlabSpans` trả nguồn sàn gốc từng đoạn. Dấu `|slab2611`.
- 1431 test xanh, build 2021 / 2025 xanh. Chưa thử AutoCAD (F 1049–1053).

## Ảnh thử 26/11 lượt 2 ("TÁCH MINITAB VIỀN…", "KIỂM TRA NÉT, DIM KHI CẮT QUA LỖ TRỐNG", "…TỰ TÍNH LẠI ĐỈNH CỬA")
- Panel viền chỉ có cho mặt bằng → `ISheetContent.BorderView / DescribeView`, Toggle / SetViewScale nhận mã hình; mặt cắt: Cos + Ghi chú (`NotePart`). Tỷ lệ hình mặt cắt để sau
  (bộ đọc ngược block mặt cắt theo toạ độ).
- Tái hiện bằng test (ProbeBox: cửa sổ tường trái, lỗ thủng tường phải): phía lỗ thủng chỉ dim 2900 / 700 → `CutWall` thêm lỗ thủng (`OpeningCut.Hole`). Chuỗi dim đủ = 3600.
- `OpeningDialogViewModel.TopElevation`. 1433 test xanh, build 2021 / 2025 xanh. Chưa thử AutoCAD (F 1054–1059).

## 26/11 lượt 3 — lưới trục dời tự do + gióng đầu trục (người dùng chốt 5 câu)
- "Tool can thiệp xóa mất hệ trục khi move tự do": đọc bản sao file thử bằng Core Console → lưới nằm trong block DA-MBT1-TRUC, neo `TPA_LUOI_` ở gốc toạ độ. Gốc lỗi:
  Ctrl+A → MOVE dời cả neo lẫn trục → đồng bộ cộng hai lần (lưới văng gấp đôi); MOVE block Hệ trục không được nhận vào dữ liệu. Sửa: `GridReader.TryReadStored`,
  `GroupGridMoveSync`, neo đặt tại nút 1-A (`PlacedGrid.FirstNode`, `AnchorPose`).
- Gióng đầu trục: Core `GridEndAlignment` (+7 test), khóa từng đầu `StartFree / EndFree`, nét đứt gióng khi chọn / kéo, grip trục trên block Hệ trục đang đóng.
- Build 2021 / 2025 xanh, 1441 test xanh. Chưa thử AutoCAD (F 1060–1067).

## Việc tiếp theo
- C2 cos công trình / B7 (hỏi người dùng); tỷ lệ hình cho mặt cắt
- Ký hiệu cos C2 (mặt bằng / mặt cắt công trình, ký hiệu tự vẽ trong ô Mẫu, thiết lập chung vào khung công trình).
- Người dùng thử F 886–1011.
- S2 tag phòng, S3 bóng trục / tên hình / cos (spec câu 12).
- B7 (quét đối tác trong block nhóm) — chặng mới: hỏi người dùng từng câu trước khi code.
