# Hốc tường — spec (grill-me 18/12, người dùng chốt 7 câu)

Trạng thái: **Đã code lượt 6 — polyline thường (18/12, chưa thử trong AutoCAD)** · Chặng: HT1–HT5 (`docs/plan.md`) · Lệnh: `TPA_NICHE_ADD` (đặt), `TPA_NICHE_EDIT` (mini panel)

## Lời người dùng (18/12, kèm ảnh mặt bằng WC — 2 hốc nét tím trong tường trái, trên tường nét CAD nền đối tác)

"thiết kế nút chức năng vẽ hốc tường trên mặt bằng như hình, nút này nằm cạnh nút vẽ tường, lấy chức năng như vẽ cửa hốc tường này trên mặt cắt sẽ có dầm lanh tô, bấm
vào nét hốc này có thể chỉnh được các kích thước giống cửa, gồm phần bậu, cao, rộng, đỉnh hốc,... yêu cầu vẽ một cách tự do nhất cho người dùng"

## Mục tiêu

Người dùng đặt hốc lõm vào MỘT mặt tường (tường tool hoặc tường nét CAD / nền đối tác) nhanh như đặt cửa, bấm hốc là sửa rộng / sâu / bậu / cao / đỉnh trên mini panel,
và mọi hình triển khai (mặt cắt, mặt đứng) tự có hốc + dầm lanh tô.

## Các lựa chọn đã chốt (từng câu, người dùng chọn 18/12)

| Câu | Hỏi | Chốt |
| --- | --- | --- |
| 1 | Cách đặt hốc | **Như Đặt cửa + phím V**: hốc có sẵn kích thước lần trước, rê dọc tường (dính mặt phía con trỏ, dim tạm tới nách, hút giữa EQ), bấm = đặt. Phím **V** trong lệnh → vẽ khung: bấm 2 điểm trên mặt tường = rộng, kéo vào = sâu. |
| 2 | Nét hốc trên mặt bằng | **Luôn nét liền**: hốc nào cũng khoét tường (mép + hatch) và vẽ nét liền, không phụ thuộc bậu / đỉnh so với cao cắt mặt bằng. |
| 3 | Sâu ≥ dày tường | **Cho xuyên**: hốc thành lỗ xuyên tường (như ô thủng có bậu) nhưng VẪN là hốc, sửa ở mini panel hốc. Không chặn, không báo lỗi. Hai hốc ở hai mặt cùng chỗ vẫn đặt được. |
| 4 | Lanh tô mặc định | **Trên có, dưới không**: dầm lanh tô trên đỉnh hốc (cao, độ gối theo ⚙ Lanh tô của cửa; sâu = sâu hốc), không đà dưới bậu. Bật / tắt từng hốc ở ▸ Nâng cao. |
| 5 | Layer | ~~Dòng riêng "Hốc tường" mặc định A_Wall~~ → **đổi sau demo lượt 2**: mép tường cắt theo layer tường, hốc = polyline kín layer nét thấy (A_Seen). |
| 6 | Phạm vi lượt đầu | **Cả hai loại tường**: tường tool VÀ tường nét CAD / nền đối tác, có mini panel; mặt cắt triển khai phòng hiện hốc + lanh tô. |
| 7 | Thứ trong lòng hốc (nét xanh trong ảnh) | **Chưa cần**: tool chỉ vẽ hốc + lanh tô; kệ / kính / đèn người dùng vẽ tay, tool giữ nguyên (mục 29). Kệ / LED ghi vào "Để sau". |

## Sửa sau khi xem demo (18/12, lượt 2 — THAY các chỗ khác trong file khi mâu thuẫn; demo `docs/reference/hoc-tuong/demo-hoc.html`)

Người dùng: "Phần nhập kích thước nên gom chung thành 1 lệnh, bấm lệnh để hiện minitab nhập kích thước 1 lần, lần sau nhớ theo lần trước đó, đổi thì chọn lệnh mở bảng sửa
lại, thêm cách vẽ tự do bằng nét cad để có các hình dạng khác, vì hốc k chỉ là hình chữ nhật hay vuông. Khi vẽ xong kết quả thì thêm polyline kín nét thấy, hốc xuyên thì
không còn nét tường phía trên nữa, có nét polyline kín tượng trưng cho phần thấy của bậu hốc. Nét thấy của hốc trên mặt đứng mặc định theo layer nét thấy."

- **Kích thước gom một chỗ**: bấm nút LẦN ĐẦU → minitab "Kích thước hốc" (Rộng · Sâu · Bậu · Cao · Đỉnh + Lanh tô trên / Đà dưới bậu; Enter = bắt đầu vẽ, Esc = hủy). Lần
  sau bấm nút là vẽ luôn bằng số đã nhớ, không hiện minitab. Muốn đổi: gõ **K Kích thước** trong lệnh → minitab hiện lại. Minitab này CÙNG bố cục mini panel khi bấm hốc đã
  vẽ (mục 32). Bỏ các phím R / S / B / C riêng.
- Dòng lệnh: `Đặt hốc [K Kích thước/F Lật mặt/V Vẽ khung/N Từ nét]:` (Tab vẫn gõ số trên dim tạm).
- **N Từ nét — hốc hình bất kỳ**: người dùng vẽ hình hốc bằng PLINE / LINE / ARC (vòm, xiên, gãy khúc…) trên tường → gõ N, quét chọn nét (Enter = xong) → mỗi nhóm nét
  khép với mặt tường thành một hốc, tường khoét đúng hình. Bậu / cao / đỉnh vẫn sửa ở minitab; Rộng = bề rộng hình ở mặt tường, Sâu = chỗ sâu nhất (chỉ đọc khi hình không
  phải chữ nhật). Nét người dùng vẽ thành đường bao của hốc (không xóa im lặng — giữ trong dữ liệu hốc).
- **Mặt bằng** (thay câu 5 phần nét hốc): mép tường cắt quanh hốc theo layer tường (A_Wall, như tường); hốc thêm **MỘT polyline kín trên layer nét thấy** (dòng "Nét thấy" ⚙,
  mặc định A_Seen) = mặt bậu nhìn từ trên. Polyline kín này dùng chung cạnh với mép tường (hai polyline kín kề nhau dùng chung cạnh — đúng mục 30). Dòng layer riêng "Hốc tường"
  KHÔNG cần nữa.
- **Hốc xuyên**: mất nét tường ở mặt bên kia trong khoảng hốc; hai má hốc là nét tường; polyline kín nét thấy phủ hết bề dày (mặt bậu xuyên).
- **Mặt đứng**: khung hốc mặc định trên layer nét thấy.

## Mặt cắt qua hốc (18/12, lượt 3)

Người dùng: "mắt cắt qua hốc phải có polyline kín nét thấy của mặt bên của hốc, sau code 1 lượt cho xong luôn". Đường cắt đi qua hốc → tường cắt lõm đúng sâu từ bậu tới
đỉnh, phần lõm = **MỘT polyline kín nét thấy** (mặt bên của hốc nhìn thấy, layer nét thấy), lanh tô trên đỉnh hốc (tắt được), đà dưới bậu (bật được); mặt vữa của mặt tường có
hốc hở đúng khoảng hốc.

## Hốc bám MẶT HOÀN THIỆN (19/12, lượt 7 — THAY các chỗ nói "mặt tường" của tường TP-Arch có trát)

Người dùng (ảnh hốc 600 × 2800 xuyên, "tường 100": polyline hốc lệch vào trong so với nét tường): "hốc tường tool tạo ra lệch với tường". Gốc: với tường TP-Arch có lớp vữa,
hốc bám MẶT LÕI (rê theo `shape.LeftEdge / RightEdge`, gắn theo `layout.LeftFace / RightFace`) → miệng hốc lùi vào đúng bề dày vữa so với nét mặt vữa.
- Hốc bám **mặt hoàn thiện** (mặt vữa nếu mặt đó có trát — như dim, AGENTS mục 30): rê theo `NicheRules.FinishedFaces`, gắn theo `NicheRules.FaceOffset`; **Sâu** tính từ mặt
  hoàn thiện; **xuyên** khi sâu ≥ bề dày tính cả vữa hai mặt (`FinishedThickness` — panel hiện "tường 130" cho tường 100 + vữa 15 hai mặt). Lòng hốc không có lớp vữa riêng.
- Hốc đã vẽ (miệng ở mặt lõi): khi tường vẽ lại (⟳, sửa hốc / tường) tool tự dời polyline hốc ra mặt hoàn thiện, đáy hốc giữ chỗ cũ (sâu + vữa); hốc xuyên lõi → xuyên cả vữa
  (`NicheRules.ShiftMouth`, `WallNicheHost.Realigned`, module Tường `WallRenderer.RealignNiches` → `NicheWriter.Realign`).

## Bản đã code — lượt 6: hốc là POLYLINE THƯỜNG (18/12 — THAY mục "Bản đã code lượt 3" và các mục bên dưới khi mâu thuẫn; ADR-0032)

Người dùng thử bản block (2 ảnh, hốc lòi ra ~20 mm ngoài mặt tường): "kiểm tra lại kết quả, sau đó làm hết các lượt sau trong 1 lần, hốc tường tool vẽ ra là nét polyline
thường, không phải là block, phần hốc tường đang bị lỗi lòi ra chút, chưa cần làm phần thống kê khối lượng, hatch gỗ mặt cắt tôi tự sửa". Hỏi 2 câu, chốt: **Polyline thường**;
tường nét CAD: **"chọn 1 (cắt nét mặt tường), nhưng tool tự trim hatch tường luôn"**.

- **Hốc = MỘT polyline kín** layer nét thấy (đỉnh đầu → đỉnh cuối = hai mép miệng hốc, cạnh khép = miệng), dữ liệu `WallNiche` (`tpa.niche`, thêm `host`) + vân tay + dấu
  XData `TPA_HOC`. Hình hốc = hình polyline: MOVE / ROTATE / MIRROR / grip → hốc theo (4 đỉnh vuông = hốc chữ nhật, khác = hốc tự do); COPY → hốc riêng; kéo grip thành hình
  không còn là hốc → giữ hình người dùng, bỏ khoét, báo ngắn.
- **Tường TP-Arch**: tường tự khoét khi vẽ lại (mép cắt quanh hốc + hatch + vữa trừ lòng hốc) — không vùng che, không lòi ra.
- **Tường nét CAD / nền đối tác đã chép vào bản vẽ**: nét mặt tường (LINE / PLINE) bị cắt đúng miệng hốc (hốc xuyên: cắt cả mặt kia), hai má + đáy = polyline nét cắt cùng
  layer / màu / nét của nét mặt tường, hatch tường có thêm vòng khoét đúng hình hốc. Dời / sửa / xóa hốc → nét mặt tường nối lại, hatch lấp lại như cũ, rồi cắt ở chỗ mới.
- **Nét tường nằm trong xref / block**: vùng che VỪA KHÍT hốc (không quá mặt tường).
- **Đặt**: như trước + **dim tạm hai bên** tới hai đầu mặt tường (theo bước kéo của tường), **Tab** = ô gõ số đè lên dim (Tab trong ô = dim bên kia, Enter = đặt), F = lật mặt
  (phím một chạm, đổi được ở ⌨ Phím tắt); bắt cả mặt tường là nét trong xref / block. Gõ tắt mặc định **HT**.
- **Sau lệnh AutoCAD** (MOVE / COPY / ERASE / grip / ROTATE / MIRROR polyline hốc): lệnh tự chạy `TPA_NICHE_SYNC_AUTO` (Ctrl+Z một lần lùi cả thao tác).
- **Mặt cắt / mặt đứng CÔNG TRÌNH**: tường cắt qua hốc lõm từ bậu tới đỉnh, mặt bên hốc = nét thấy; mặt đứng thấy khung hốc phía có hốc. **Hình triển khai phòng** tự đánh dấu cần
  vẽ lại khi thêm / dời / sửa / xóa hốc.
- **Chưa làm**: khối lượng tường trừ hốc + lanh tô hốc trong bảng cấu kiện (người dùng: chưa cần); hatch "Gỗ mặt cắt 2" (người dùng tự sửa); hốc trên mô hình 3D.

## Bản đã code (18/12, lượt 3 — ĐÃ THAY bằng lượt 6 ở trên: hốc không còn là block)

- **Mọi hốc = MỘT block tool đứng riêng** `TPA_HOC_<rộng>x<sâu>` (xuyên `…_XUYEN`, hình tự do `TPA_HOC_TD_<băm>`; loại mới trong `ToolBlockNames.Kinds`), kể cả trên tường
  TP-Arch — KHÔNG thêm trường vào `WallOpening` (không cần migration). Trong block: wipeout che lòng hốc + quá mặt tường 20 mm (`NicheRules.MaskOverlap` — đủ che nửa nét đậm
  khi in), nét tường cắt (layer mép tường), polyline kín nét thấy (layer nét thấy), thuộc tính ẩn RONG / SAU / BAU / CAO / MA. Dữ liệu `WallNiche` (`tpa.niche` v1) trên bản
  chèn + vân tay `BimKinds.Niche`. Chỗ đặt = bản chèn (gốc = mép đầu miệng, trục X dọc miệng, trục Y vào tường): MOVE / ROTATE / MIRROR / SCALE là hốc theo
  (`NicheEntities.Placed` đọc lật / co giãn).
- **Hình triển khai** (mặt bằng / mặt cắt / mặt đứng phòng): bộ vẽ đọc mọi block hốc, `NicheRules.Attach` gắn vào BẢN CHÉP tường quanh phòng (`Wall.Niches` chỉ trong bộ nhớ,
  không ghi vào bản vẽ) → `WallGeometry` khoét mép + hatch + vữa, thêm polyline kín nét thấy; mặt cắt chia tường cắt theo sâu hốc + lanh tô; mặt đứng / tường thấy = khung hốc
  polyline kín nét thấy (`RoomOpening.Niche`). Nền đối tác / block nhóm (nét tường chỉ là bản chèn nền): thêm vùng che (`RoomViewDrawing.Masks` → wipeout) + nét cắt + nét thấy.
- **Đặt**: lần đầu bấm nút → panel "Đặt hốc" (nhớ `walls.niche.*` trong `ToolState`, cờ `walls.niche.sized`); dòng lệnh `[K Kích thước/F Lật mặt/V Vẽ khung/N Từ nét]`;
  bám mặt tường TP-Arch hoặc mọi đoạn thẳng LINE / PLINE ở không gian hiện tại (bề dày tường nét CAD = nét song song gần nhất phía trong ≤ 600, `NicheRules.Opposite`);
  không gần mặt nào → hốc tự do tại con trỏ. N: nét chọn nối thành một chuỗi hở (`NicheRules.Chain`) → hốc hình bất kỳ, nét gốc chuyển vào block (báo trên dòng lệnh, Ctrl+Z lấy lại).
- **Sửa**: chọn MỘT block hốc → mini panel (`TPA_NICHE_EDIT`, một bước UNDO mỗi lần đổi): Rộng · Sâu (mờ với hốc tự do) · Bậu · Cao · Đỉnh, Lật (xoay 180° sang mặt kia
  theo bề dày đã đo), Xóa, ▸ Lanh tô Trên / Dưới, Mã.
- **Chưa làm (để lượt sau)**: dim tạm 2 bên + Tab gõ số lúc rê; gõ tắt mặc định (`HT`); khối lượng tường trừ hốc + lanh tô hốc vào bảng cấu kiện; mặt cắt / mặt đứng CÔNG
  TRÌNH (chỉ mới hình triển khai phòng); bắt mặt tường trong xref / block lồng; hình triển khai cũ không tự đánh dấu cần vẽ lại khi thêm / sửa hốc — bấm ⟳.

## Hành vi

### Nút

- Tab Vẽ, nhóm **Tường**, ngay sau "Vẽ tường": icon `Tpa.Icon.Niche` (mới, lưới 20 × 20) + chữ **"Hốc tường"** — MỘT dòng `CommandButton("TPA_NICHE_ADD", "draw.walls",
  "Hốc tường", "Niche")` trong `CommandPlacements.Buttons` (AGENTS mục 9). Gõ tắt mặc định thêm vào `ShortcutRules.DefaultAliases` (đề xuất `HT`; tăng `ShortcutSet.CurrentVersion`
  + migration), đổi được ở ⌨ Phím tắt. Chú thích rê chuột "Hốc tường · HT".

### Đặt hốc (`TPA_NICHE_ADD`, jig — đi qua đường đặt cửa đã có)

1. Không bảng hỏi trước: hốc dùng số lần trước (`ToolCommandMemory`, mặc định Rộng 600 · Sâu 100 · Bậu 900 · Cao 600).
2. Rê chuột: gần tường nào (tường tool, hoặc cặp nét song song của tường nét CAD / nền đối tác / xref) → hốc **dính vào mặt tường phía con trỏ**, trượt dọc; hình tạm nét
   đứt cam (`TransientPreview.TentativeColor`); **2 dim tạm** từ mép hốc tới nách / mép cửa / mép hốc khác (`OpeningPlacementSolver`, `TempDims`); gần giữa → hút giữa, dim "EQ".
3. Dòng lệnh: `[R Rộng/S Sâu/B Bậu/C Cao/F Lật mặt/V Vẽ khung]` (`PromptKeywords.AddKey`) → gõ số, hình tạm đổi NGAY; số nhớ lại. **Tab** = gõ số trên dim tạm (như cửa).
4. **V Vẽ khung**: bấm điểm 1 trên mặt tường → bấm điểm 2 (rộng, chạy dọc mặt) → rê vào trong tường, bấm = sâu (hoặc gõ số). Xong quay lại chế độ rê như cửa với số vừa vẽ.
5. Bấm = đặt; tiếp tục đặt hốc khác. **Space / Enter / chuột phải = xong, Esc = hủy hốc đang rê.** Một hốc = một bước UNDO.
6. **Không có tường** dưới con trỏ (vùng trống) → vẫn đặt được: khung hốc đứng riêng (như cửa tự do FD1), hướng theo lần trước / phím F xoay mặt. Không bao giờ "phải
   vẽ tường trước" (AGENTS mục 34).

### Mini panel hốc (bấm hốc, không có lệnh đang chạy — `QuickPanelWindow`, giống panel cửa)

- **Lớp ngoài**: Rộng · Sâu · Bậu · Cao · **Đỉnh hốc** (= bậu + cao; sửa đỉnh → Cao tự tính, bậu giữ) · Lật mặt (sang mặt kia tường) · Xóa (thùng rác).
- **▸ Nâng cao** (`PanelMore`): Lanh tô trên (bật / tắt) · Đà dưới bậu (bật / tắt) · Mã / tên hốc.
- Đổi ô = áp ngay lên bản vẽ (mặt bằng + mọi hình triển khai đang có hốc này), không mở bảng, không gõ lệnh. Esc / bấm ra ngoài đóng. Panel lúc VẼ (đang rê) và lúc CHỌN
  cùng bố cục (AGENTS mục 32).
- Đổi rộng khi đã đặt: giữ khoảng cách tới nách GẦN hơn như cửa (`OpeningPlacementSolver.ResizeCenter`).
- Sửa tự do bằng AutoCAD (MOVE, grip, STRETCH, Properties, BEDIT) → tool đọc lại số mới, không trả về chỗ cũ (AGENTS mục 29, `EditSync`).

### Hình trên bản vẽ

- **Mặt bằng** (câu 2): luôn khoét mép tường + hatch tường theo hình hốc; khung hốc = MỘT polyline kín (cạnh ở mặt tường hở — mép tường liền với hai má hốc) trên layer
  dòng "Hốc tường" (câu 5). Sâu ≥ dày tường → hai mặt tường cùng hở (câu 3).
- **Mặt cắt** (triển khai phòng, mặt cắt công trình — dùng luật mục 30 đã có): đường cắt qua hốc → tường cắt bị lõm đúng sâu, từ bậu tới đỉnh; mỗi khối (tường phần
  dưới bậu, phần trên lanh tô, lanh tô) = một polyline kín, xếp vữa → gạch → bê tông; dầm lanh tô (câu 4) như lanh tô cửa; **dim chi tiết bậu + đỉnh hốc** vào hàng chi tiết
  như cửa; tường thấy phía sau có hốc → nét thấy khung hốc. Không tạo nét trùng (`RoomDeployRules.RemoveDuplicateLines`).
- **Mặt đứng / mặt đứng trải tường**: khung hốc (nét thấy), lanh tô không vẽ nét đứt (như cửa — spec room-deploy câu 18).
- **Khối lượng** (`WallQuantities`): xây trừ `Rộng × phần cao trong tường × Sâu` (sâu kẹp ≤ dày); trát mặt có hốc trừ `Rộng × cao`, cộng má hốc `2 × (Rộng + Cao) × Sâu`
  + đáy lòng hốc `Rộng × Cao`. Lanh tô hốc vào bảng cấu kiện (`ComponentSchedule`, mã LT theo rộng).

## Dữ liệu

- **Tường tool**: hốc = `WallOpening` với `Symbol = DoorSymbol.Niche` ("niche", mới) + trường mới **`NicheDepth`** (mm, có mặc định — schema tường giữ v1, chỉ thêm trường;
  KHÔNG dùng `WallOpening.Depth` — trường đó là vị trí cửa trong bề dày tường) + **`NicheSide`** ("left" | "right" theo chiều vẽ tường). Dùng lại `Station`, `Width`,
  `Height`, `SillHeight`, `LintelTop` (mặc định **true**), `LintelBottom` (mặc định **false** cho hốc — `LintelRules.HasBottom` thêm nhánh hốc), `Name`.
  Đi theo tường như cửa (dời / sửa / xóa tường thì hốc đi theo).
- **Tường nét CAD / nền đối tác / chỗ trống**: hốc = block tool đứng riêng **`TPA_HOC`** (loại mới trong `ToolBlockNames.Kinds`, tạo qua `ToolBlocks.Create`), thuộc tính ẩn
  RONG · SAU · BAU · CAO · MA (bảng `ParamMap`), JSON XRecord (id, mặt tường, lanh tô) + vân tay `Fingerprints.Stamp`. Triển khai phòng trên nền đối tác đọc block hốc
  giống cách đọc ô cửa đối tác (`PartnerOpening` / `RawPlanSolids`) để khoét mặt cắt.
- Thiết lập nhớ trên máy (mục 22): số lần trước qua `ToolCommandMemory` (khóa `niche.width` / `niche.depth` / `niche.sill` / `niche.height`).
- Layer: dòng mới `{ "id": "niche", "name": "Hốc tường", "layer": "A_Wall", ... }` trong `standards/layers.json` (+ đọc vào bảng ⚙ Layer, bộ tiêu chuẩn cũ thiếu dòng → mặc định).

## Quy tắc tính toán (Core, mỗi quy tắc một test)

- `NicheRules.Clamp` — rộng / cao ≥ 10; sâu ≥ 10; bậu ≥ 0; đỉnh = bậu + cao; sửa đỉnh → cao = đỉnh − bậu (≥ 10).
- `NicheRules.Through(depth, thickness)` — sâu ≥ dày − `Tolerance.Length` → xuyên (câu 3).
- `NicheRules.PlanOutline` — polyline kín của hốc trên mặt bằng từ đoạn tường, station, rộng, sâu, mặt; tường gấp khúc → chỉ trong một đoạn thẳng (giới hạn như cửa,
  `WallGeometry.SegmentLimits`).
- Khoét mép / hatch tường: dùng đường khoét cửa có sẵn, thêm nhánh "chỉ một mặt, tới sâu".
- `LintelRules.ForWall` — hốc có lanh tô trên: dài = rộng + 2 × gối, sâu = sâu hốc (không phải dày tường), đáy = đỉnh hốc.
- `WallQuantities` — trừ / cộng như mục Khối lượng.
- Mặt cắt: hàm cắt tường theo ô mở hiện có thêm trường hợp "lõm một phía" (khối tường chia: phần sau lưng hốc dày = dày − sâu, phần dưới bậu, phần trên lanh tô).

## Chặng

| Chặng | Việc | Xong khi |
| --- | --- | --- |
| HT1 | Core: `DoorSymbol.Niche`, `NicheDepth` / `NicheSide`, `NicheRules`, khoét mặt bằng, lanh tô, khối lượng + test | `dotnet test` xanh |
| HT2 | Nút + `TPA_NICHE_ADD` trên tường tool (rê như cửa, dim tạm, R/S/B/C/F/V, nhớ số) + vẽ mặt bằng + layer "Hốc tường" | Đặt được hốc, mặt bằng đúng (ảnh thử) |
| HT3 | Mini panel hốc + đọc lại sửa tay (grip / STRETCH / Properties) | Sửa ô → bản vẽ đổi ngay; Ctrl+Z một lần |
| HT4 | Mặt cắt / mặt đứng triển khai phòng + mặt cắt công trình: lõm + lanh tô + dim bậu / đỉnh | Mặt cắt qua hốc giống mẫu cửa đã duyệt |
| HT5 | Tường nét CAD / nền đối tác / chỗ trống: block `TPA_HOC` đứng riêng, mini panel chung, triển khai phòng đọc block hốc | Ảnh mặt bằng WC của người dùng đặt được 2 hốc, mặt cắt có hốc |

Câu 6 chốt lượt đầu làm đủ HT1–HT5 (có thể chia 2 PR: HT1–HT3, rồi HT4–HT5).

## Ca kiểm thử

| Ca | Đầu vào | Kết quả mong đợi |
| --- | --- | --- |
| 1 | Tường tool dày 200, hốc rộng 600 sâu 100 bậu 900 cao 600 mặt phải | Mặt bằng: mép phải hở 600, khung kín sâu 100, hatch khoét; mép trái liền |
| 2 | Như ca 1, sửa đỉnh = 1800 | Cao = 900, bậu 900 giữ |
| 3 | Sâu 250 trên tường 200 | Hốc xuyên, hai mặt hở, vẫn là hốc (mini panel hốc) |
| 4 | Hốc trên tường có cửa bên cạnh | Dim tạm tới mép cửa; không chồng cửa |
| 5 | Phím V: bấm 2 điểm cách 450, kéo vào 120 | Hốc rộng 450 sâu 120, số nhớ cho lần sau |
| 6 | Bấm vùng trống (không tường) | Khung hốc đứng riêng, không báo lỗi |
| 7 | Mặt cắt triển khai phòng qua hốc | Tường lõm sâu 100 từ 900 tới 1500, lanh tô trên, dim chi tiết 900 / 1500 |
| 8 | Khối lượng tường có hốc | Xây trừ 0,6 × 0,6 × 0,1 m³ |
| 9 | MOVE / grip hốc rồi ⟳ | Hốc giữ chỗ mới (mục 29) |
| 10 | Tường nét CAD nền đối tác (ảnh WC) | Đặt được hốc, mặt cắt phòng có hốc |

## Để sau

- Kệ ngang trong hốc (số kệ, dày kệ), đèn LED hắt ở đỉnh hốc (câu 7).
- Hốc đỉnh vòm / bo góc; hốc ở tường cong.
- Hốc trong bảng thống kê riêng (hiện chỉ vào khối lượng tường + lanh tô).

## File dự kiến

- `src/Core/TPArch.Core/Settings/DoorSymbol.cs`, `Walls/WallOpening.cs`, `Walls/NicheRules.cs` (mới), `Walls/WallQuantities.cs`, `Components/Lintels.cs`,
  `Palette/CommandPlacements.cs`, `Interop/ToolBlockNames.cs`, `Project/RoomDeployLayout.cs` (mặt cắt) + test `tests/TPArch.Core.Tests/Walls/NicheRulesTests.cs`…
- `src/Modules/TPArch.Module.Walls/Commands/WallCommands.Niches.cs` (mới), `Services/OpeningPlacementJig.cs` (nhánh hốc), `Services/NicheQuickPanelHost.cs` (mới)
- `src/UI/TPArch.UI/Themes/Dark.xaml` (`Tpa.Icon.Niche`), `standards/layers.json` (dòng "niche")
