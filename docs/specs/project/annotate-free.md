# Chú thích tự do — Dim / Tag / Ký hiệu (chặng V8) — spec

Trạng thái: **người dùng chốt 08/12** (5 câu, hỏi từng câu); **V8a (Dim quét chọn) đã code 08/12** — mục "Kết quả V8a" cuối mục 1 là bản ĐÚNG với code; V8b, V8c chưa làm. Kế thừa `annotations.md` (dim + tag tự động R6b — luật
xếp hàng dim, luật đặt tag VẪN ĐÚNG), `tags-v2.md` (ký hiệu tag), AGENTS mục 30 (quy chuẩn dim), 31 (ký hiệu đồng bộ), 32 (mini panel), 34 (vẽ trước, định nghĩa sau).
Thuộc kế hoạch "vẽ tự do" (`docs/specs/ui/free-drawing.md` mục 6 "Tag / ký hiệu", mục 8 chặng V8).

## Vì sao làm

Dim tự động, Tag tường, Tag cửa hiện chỉ chạy khi bản vẽ có LƯỚI TRỤC của mặt bằng (bấm vào mặt bằng → dim / tag cả lưới); bộ dim là một block (không sửa từng dim được). Trái
AGENTS mục 34 (mọi nút chạy được trên bản vẽ trống, trên đối tượng chưa chuẩn) và mục 29 (người dùng sửa tự do từng đối tượng).

## Các lựa chọn đã chốt (08/12)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| V8-1 | Dim tự động lấy phạm vi bằng cách nào khi không cần lưới? | **Quét chọn vùng**: bấm Dim → quét chọn tường / cửa / cột cần dim → tool dim đủ 4 phía quanh vùng đó theo quy chuẩn dim chung (chi tiết → trục → tổng; không trục → mặt ngoài → mặt ngoài). Cùng nhịp quét chọn của Triển khai phòng và Chuẩn hóa; chạy được trên bản vẽ trống |
| V8-2 | Sửa tường / cửa trong vùng sau khi dim thì bộ dim thế nào? | **Tự theo, giữ chỗ sửa tay**: bộ dim nhớ các đối tượng đã quét; sửa tường / cửa xong dim liên quan tự cập nhật (chỉ vẽ lại đoạn đổi); dim người dùng đã dời / sửa / xóa tay giữ nguyên. Mini panel bộ dim có nút gạt **Đồng bộ \| Riêng** để tắt tự theo |
| V8-3 | Tag tường / Tag cửa khi không cần lưới? | **Cả hai**: quét chọn = tag tự động cả vùng (luật đã duyệt: một tag mỗi mặt tường liền, tag vào phía trong nhà); bấm trúng đúng MỘT tường / cửa = rê chuột chọn chỗ đặt tag |
| V8-4 | Mẫu ký hiệu bấm từ CAD: tool hiểu chữ nào là mã bằng cách nào? | **Tự đoán, sửa trên panel**: nhận cả block có thuộc tính lẫn hình nét + chữ rời (quét chọn cả cụm); tool tự đoán chữ nào là mã / dòng phụ; mini panel hiện từng chữ của mẫu kèm ô chọn (Mã / Kích thước / Tên / Giữ nguyên) + hình xem trước; lưu thư viện cá nhân |
| V8-5 | Vùng quét có nét CAD / block CHƯA chuẩn hóa? | **Dim được, Tag gõ mã tay**: Dim lấy đầu nét / mép nét làm điểm dim (như QDIM) nhưng đủ 4 phía + hàng chi tiết + hàng tổng; Tag: bấm nét / block → gõ mã (nhớ mã lần trước) → đặt tag, tag này không tự theo. Chuẩn hóa vẫn là tùy chọn |

## Chặng

| Chặng | Nội dung | Người dùng thử được |
| --- | --- | --- |
| V8a | Dim quét chọn (mục 1): bộ dim = các dim AutoCAD RỜI, tự theo, giữ sửa tay, mini panel Bộ dim, nét CAD | Bản vẽ trống: vẽ vài tường + cửa → Dim → quét → ra dim 4 phía; dời tường → dim theo; dời một dim → giữ |
| V8b | Tag quét chọn + bấm từng cái + tag gõ mã tay (mục 2) — **ký hiệu cửa xong 09/12** (mục 2b), còn tag tường, tag gõ mã tay | Tag tường / cửa không cần lưới |
| V8c | Mẫu ký hiệu bấm từ CAD (mục 3) + Ghi cos dùng block mẫu chung (C2 phần mặt bằng, mục 31) | Bấm ký hiệu công ty làm mẫu tag / cos |

## Thiết kế (AI chốt theo các câu trên + "tận dụng cái đã làm"; người dùng duyệt khi thử)

### 1. Dim quét chọn (V8a)

- **Lệnh** `TPA_DIM_AUTO` (giữ tên, nút Dim tự động ở Triển khai › Chú thích): `Quét chọn tường / cửa / nét cần dim, Enter xong` (nhận cả vùng chọn sẵn) → vẽ ngay, một bước
  UNDO. Không còn bấm vào lưới, không còn từ khóa "Mọi mặt bằng" / "Đổi phía" (phía dim đổi trên mini panel).
- **Đối tượng dim được**: tường tool (kể cả trong block tầng / block đối tác đang đóng — đọc xuyên block), cột tool, nét CAD thường (LINE, polyline, ARC theo dây cung) và block
  thường (khung bao). Thứ khác trong vùng quét (dim, chữ, hatch, ký hiệu, hình triển khai) bỏ qua.
- **Luật xếp dim = luật đã duyệt của dim tự động** (Core `AnnotationRules.SideChains` dùng chung — kết quả trên một mặt bằng có lưới GIỐNG bản cũ): mỗi phía tối đa 3 hàng từ
  trong ra chi tiết → trục → tổng; hàng trong cùng cách mặt ngoài 1,5 × dimspace, các hàng cách 1 × dimspace; chân gióng 1 × dimspace; dim tới mặt lớp vữa; số luôn giữa đoạn.
  - **Trục**: lưới trục của tool đi qua vùng (trục thẳng, song song phương dim) → hàng trục + hàng tổng trục đầu → trục cuối; không có lưới / chưa đủ 2 trục → hàng tổng mặt
    ngoài → mặt ngoài (2 hàng). Lưới chỉ là GỢI Ý: tool KHÔNG tự sửa đoạn thò trục như bản cũ (mục 29, 34) — bóng trục đè dim thì người dùng kéo đầu trục.
  - **Nét CAD chưa chuẩn hóa**: đầu nét / đỉnh polyline / hai đầu cung / khung tròn / góc khung block là điểm dim của phía GẦN nó hơn (kiểu QDIM), cộng hàng tổng. (V8a KHÔNG
    ghép nét đôi thành khối tường tạm — bản nháp có ghi `RawPlanSolids`; nét tường đôi cho ra đúng các mép nên không cần. Muốn dim "như tường" thì chuẩn hóa thành tường.)
  - **Phương dim**: theo UCS lúc quét (mặt bằng xoay → đặt UCS theo mặt bằng rồi dim); nhớ trong bộ dim.
- **Bộ dim** = các `RotatedDimension` RỜI trong Model (layer dim + kiểu dim mẫu `M-Dim_1.<tỷ lệ>` của ⚙ Tiêu chuẩn), mỗi dim mang dấu XData `TPA_DIMSET` (mã bộ). Dữ liệu bộ
  ở NOD `TPA_DIM_REGIONS` (`tpa.dimregions` v1): đối tượng đã quét (handle), phía, góc, cờ đứng yên (bản cũ), từng dim (khóa đoạn đo, handle, chữ ký hình tool vẽ).
  Đối tác không có tool: dim AutoCAD thường, sửa / xóa bình thường.
- **Tự theo** (V8-2): sau mỗi lệnh có sửa một đối tượng đã quét (MOVE, grip, đổi kiểu tường, thêm / xóa / đổi cửa trên tường đó…) → lệnh theo sau `TPA_DIM_SYNC_AUTO`
  (`Services/DimRegionWatcher` + `EditSync.SendFollowUp` — Ctrl+Z một lần lùi cả hai) tính lại bộ dim liên quan:
  - dim tool vẽ, người dùng chưa đụng, đoạn đo + chỗ không đổi → GIỮ NGUYÊN (không mở ghi — mục 33);
  - dim tool vẽ, đoạn đo hết còn / đổi chỗ → xóa, vẽ đoạn mới;
  - dim người dùng đã dời / kéo / sửa chữ / đổi kiểu (hình khác chữ ký tool ghi) → **không đụng**; đoạn đo của nó còn → tool không vẽ đè; đoạn đo hết còn → tool thả dim đó
    thành dim thường của người dùng (không xóa);
  - dim người dùng đã XÓA → không vẽ lại đoạn đó (tới khi đoạn đo đổi);
  - dời NGUYÊN cả mặt bằng lẫn dim (khung bao giữ cỡ, mọi thứ lệch cùng một vectơ) → coi như không đổi, không vẽ lại.
  - Đối tượng đã quét bị xóa hết → bộ dim tự bỏ khỏi sổ, dim còn lại thành dim thường.
  - Tường mới vẽ thêm trong vùng KHÔNG tự vào bộ (bộ = danh sách đối tượng đã quét): chạy lại Dim, quét cả tường cũ lẫn mới → bộ cũ có chung đối tượng được GỘP + cập nhật
    (không tạo bộ thứ hai đè lên).
- **Mini panel "Bộ dim"** (bấm một dim của bộ; mục 32): 4 ô phía (Trên · Dưới · Trái · Phải — bật / tắt từng phía, áp ngay; không tắt hết được) · (nút gạt Đồng bộ | Riêng bỏ 23/12 — dim luôn tự theo, ADR-0033) ·
  ⟳ Cập nhật (vẽ lại theo mô hình, GIỮ dim sửa tay) · thùng rác (xóa cả bộ); **▸ Nâng cao**: Gốc (bỏ mọi sửa tay của bộ, vẽ lại hết — ít dùng nên không đặt cạnh Cập nhật).
  Lệnh `TPA_DIM_SET_EDIT`. Phía nhớ trên máy (`annotate.dim.sides`).
- **Bộ dim cũ theo lưới** (block, bản vẽ trước V8): vẫn hiển thị và vẫn theo ⟳ như cũ. Quét chọn trúng tường của mặt bằng có bộ dim cũ → tool xóa bộ cũ của lưới đó (báo
  "thay bộ dim cũ") rồi vẽ bộ mới — không có hai bộ đè nhau.
- **Để sau**: dim quạt / cung của lưới (bộ cũ vẫn có); dim xiên theo nhóm trục xiên (đặt UCS rồi quét từng phần); bản vẽ kịch bản chép bộ dim mới; khoảng chừa tên mặt bằng
  dưới bộ dim mới.
- Code: Core `Project/DimRegions.cs` (`DimRegion`, `DimRegionRules`: AxisStations / Wanted / Reconcile / WholeMove / ChangedDims / CommonTurn / Rebase — test
  `DimRegionsTests`), `AnnotationRules.FreeDimChains(solids, loose, xs, ys, …)` (dùng chung `SideRows` với dim tự động cũ); module Công trình `Services/DimRegionRenderer.cs`
  (partial `ViewRenderer`), `Services/DimRegionStore.cs`, `Services/DimRegionWatcher.cs`, `Services/DimRegionPanelHost.cs`, `Views/DimSetQuickPanel`,
  `Commands/ProjectCommands.DimRegions.cs`.

#### Kết quả V8a (08/12 — bản đúng với code)

- **Đối tượng đo**: tường tool (bấm nét bao / hatch / nét trát / nét tim đều ra TƯỜNG — nhớ handle nét tim, bền qua các lần vẽ lại), cửa (đo theo tường chứa nó — mép ô cửa
  vào hàng chi tiết), cột tool (4 góc), bản chèn block nhóm (tầng / block đối tác đã chuẩn hóa: tường + cột bên trong, gộp phép dời của bản chèn), nét / block CAD. Bỏ qua: dim,
  chữ, leader, bảng, hatch rời, nét hình triển khai (`TPA_REPR`), dim của bộ dim khác, trục lưới, trục cos, mọi đối tượng tool khác (ký hiệu, tag, khung…).
- **Tỷ lệ / kiểu dim**: tỷ lệ tầng của lưới chứa tâm vùng (B6c1), không lưới → tỷ lệ ⚙ Tiêu chuẩn; kiểu dim mẫu `M-Dim_1.<tỷ lệ>`, layer dim của bảng ⚙ Tiêu chuẩn. Dim vẽ
  vào không gian của đối tượng đã quét (Model / layout).
- **Chữ ký sửa tay** của một dim: hai gốc gióng + khoảng đường dim (đo NGANG đường dim — AutoCAD tự trượt điểm đường dim dọc theo nó) + chỗ chữ (khi đặt riêng) so với gốc
  gióng thứ nhất, góc, chữ ghi đè, layer + kiểu dim (theo handle — đổi TÊN layer / kiểu dim không phải sửa tay). Dim dời riêng (không cùng cả hình) cũng là sửa tay.
- **Dời / xoay / lật cả hình** (mục 29 — AI bổ sung sau khi soát code):
  - MOVE cả hình + dim → không vẽ lại gì (chỉ ghi lại chỗ); MOVE hình mà để dim lại → dim tool vẽ được vẽ lại ở chỗ mới, dim sửa tay đứng yên chỗ người dùng để.
  - **ROTATE cả hình + dim** → tool NHẬN LẠI: khung dim của bộ xoay theo, mọi dim giữ nguyên (cùng handle); dim quét sót (không xoay theo) được vẽ lại ở chỗ mới.
  - **MIRROR / SCALE cả hình + dim** (tool không nhận lại được): dim GIỮ NGUYÊN, bộ chuyển **Riêng**, báo "Bộ dim không còn khớp hình — giữ nguyên, đã chuyển Riêng" —
    KHÔNG thả dim cũ rồi vẽ bộ mới đè lên. Bấm Cập nhật / Gốc trên panel (hoặc quét Dim lại) → vẽ lại cho khớp hình mới.
  - Nhận biết: PHẦN LỚN dim của bộ (≥ 2 và ≥ một nửa) cùng khác lúc tool vẽ trong một lượt (Core `ChangedDims` / `BulkChange`; xoay = mọi dim đó lệch cùng một góc + hình
    giữ nguyên cỡ trong khung xoay theo — `CommonTurn`, `SameSize`).
  - ROTATE hình mà KHÔNG xoay dim: dim tool vẽ được vẽ lại theo phương cũ quanh hình đã xoay; muốn dim theo phương mới → đặt UCS theo hình rồi quét Dim lại (quét lại khi UCS
    khác lúc trước = bộ lấy phương UCS hiện tại, vẽ lại hết dim tool vẽ).
- **Block tầng / block đối tác**: thành viên của bộ gồm bản chèn VÀ từng tường / cột bên trong → Mở block (nội dung ra Model, handle cũ), Lưu, Trả block đều không làm mất bộ
  dim; sửa tường lúc block đang mở dim vẫn theo. Xóa bản chèn block → dim của block đó đi theo.
- **Ngoài lệnh / ngoài tầm theo dõi**: sửa bằng bảng Properties / LISP → xét lúc AutoCAD rảnh; đang REFEDIT / BEDIT → không vẽ (dim sẽ lọt vào block đang sửa), đóng xong thì
  theo; ⟳ chung (`TPA_VIEW_UPDATE`) soát mọi bộ đang Đồng bộ. Layer dim bị khóa vẫn cập nhật được.
- **Tốc độ đo trong AutoCAD 2021 thử** (bản vẽ nhỏ): quét lần đầu 140–170 ms (gồm tạo kiểu dim), tự theo 2–30 ms; sự kiện bản vẽ chỉ ghi handle (mục 33).
- **Khác bản nháp**: không tự sửa đoạn thò trục; nét CAD không ghép khối tường tạm; "Gốc" nằm trong ▸ Nâng cao; nút trên tab tên **Dim** (bỏ chữ "tự động").
- **Giới hạn đã biết**: tường MỚI vẽ / tường tách ra bằng BR1 không tự vào bộ (quét lại — gộp vào bộ cũ; trong block tầng thì tự vào); tường bị dời ra khỏi chỗ giao → phía
  đó còn một hàng; UNDO lùi cả dim lẫn sổ bộ (không đồng bộ lại sau U / REDO); nhiều bộ dim chung một tường → quét lại gộp thành một.

### 2. Tag quét chọn + bấm từng cái (V8b)

#### 2b. Ký hiệu cửa (V8b phần cửa — xong 09/12)

Người dùng (09/12, ảnh mini panel cửa xref D301 + block mẫu "Ky hieu cua" trong file mẫu): "nút tag cửa: chọn nút, quét chọn qua các cửa, tool tự tạo ra kí hiệu cửa như trong
ảnh, kí hiệu trong file cad mẫu, có minitab điều chỉnh, có thể chỉnh tỉ lệ tự do, đúng quy chuẩn nét tỉ lệ". Hỏi 4 câu, chốt:

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| V8b-1 | Ký hiệu lấy từ đâu? | **Tool dựng giống hệt block mẫu** (tròn R6 mm giấy, wipeout, 2 vạch ngang, 3 dòng chữ: mã 2,5 · kích thước 1,8 · cos 1,8, hệ số rộng 0,8) làm mẫu mặc định; các mẫu tag tool đã có vẫn chọn được ở ▸ Nâng cao |
| V8b-2 | Dòng 3 ghi gì? | **Bậu so với sàn** viết như cos, đơn vị m: cửa đi `±0.000`, cửa sổ bậu 900 → `+0.900` |
| V8b-3 | Cửa đổi / dời / xóa thì ký hiệu thế nào? | **Chữ tự theo, chỗ giữ**: đổi mã / rộng / cao / bậu → chữ đổi theo (chữ người dùng gõ tay giữ nguyên); ký hiệu đứng ở chỗ đặt / chỗ người dùng dời; xóa cửa → ký hiệu và chữ giữ nguyên |
| V8b-4 | Mini panel có gì? | **Tỷ lệ gõ tự do** (mặc định tỷ lệ bản vẽ) + **Đồng bộ | Riêng** (Đồng bộ: đổi tỷ lệ / mẫu → mọi ký hiệu cửa đồng bộ cùng đổi; Riêng: chỉ ký hiệu này — **23/12 bỏ nút gạt**: sửa chỉ đổi ký hiệu đang chọn + nút "Áp cho N ký hiệu cửa khác", ADR-0033) + bật / tắt dòng kích thước, dòng cos + Xóa; ▸ Nâng cao: chọn mẫu |

Đã làm:
- **Quét xuyên block / xref (14/12, người dùng: "tag cửa đang lỗi không thể quét xuyên qua xref/block")** — Tag cửa + Bảng cửa (chung bộ chọn `DoorsIn`): (1) cửa tool trong
  BLOCK NHÓM (mặt bằng đã đóng block — ADR-0022): khung quét → mọi cửa có tâm trong khung; bấm một điểm trên block → cửa gần điểm bấm; (2) xref nằm trong block (lồng nhiều cấp,
  tối đa 8) và xref lồng xref: Cad `XrefModels.ReadDeep` (toạ độ qua cả chuỗi bản chèn; mã cửa thêm hậu tố chuỗi handle `XrefModelRules.NestedSuffix` — block chèn 2 lần không
  trùng mã; xref chèn thẳng ở Model giữ mã cũ). Bộ triển khai / mặt cắt vẫn đọc như cũ (`XrefModels.Read`). (3) Không ra cửa mà có xref chèn tỷ lệ khác 1 (đơn vị hai file
  khác nhau) → báo tên xref + tỷ lệ (`XrefModelRules.ScaleNote`) thay vì chỉ "không có cửa". Chưa làm: block thường (không phải block nhóm) chứa tường tool.
- Nút **Tag cửa** (`TPA_TAG_DOOR`, tab Triển khai › Chú thích — nút cũ, thay ruột): quét chọn (hoặc chọn trước) qua cửa tool vẽ / cửa xref đã chuẩn hóa → mỗi cửa một ký hiệu, chỗ
  đặt theo luật tag cửa đã duyệt (`AnnotationRules.OpeningTags`: phía không có cánh mở, tường ngoài → phía trong nhà); quét trúng đúng MỘT cửa → rê chuột xem trước chỗ đặt, bấm
  (Enter = chỗ mặc định). Cửa đã có ký hiệu bỏ qua (bấm ký hiệu để chỉnh). Một lệnh = một bước U.
- Ký hiệu = block có thuộc tính `<mã dự án>_TAG_CUA_<mẫu>` (MA / KICHTHUOC / CAODO), block mm giấy × tỷ lệ (mục 31); vòng tròn / vạch trên layer ký hiệu, chữ trên layer chữ
  (bảng ⚙ Tiêu chuẩn); XData `TPA_DOORTAG` + liên kết JSON (`tpa.doortag`: id cửa, handle tường — 0 = xref, Riêng + kiểu riêng, chữ tool đã ghi) + vân tay. Kiểu đồng bộ của bản
  vẽ: NOD `TPA_DOOR_TAG_LOOK`. Luật ở Core `DoorTagRules` (hình mẫu chuẩn, chữ, tỷ lệ "1/75" / "1:50" / "75", chữ gõ tay giữ — `Changes`), test `DoorTagsTests`.
- Chữ tự theo: sau lệnh sửa cửa / tường tool (`DimRegionWatcher` → `TPA_DIM_SYNC_AUTO`, cùng bước U), sau sửa cửa xref (`TPA_PARTNER_OPENING`) và ⟳ — chỉ ghi ký hiệu có chữ
  khác (`DoorTagsStale` đọc trước, không mở ghi khi không đổi).
- Mini panel **Ký hiệu cửa** (`TPA_DOOR_TAG_EDIT`): Tỷ lệ · Hiện: Kích thước / Cao độ · nút "Áp cho N ký hiệu cửa khác" (23/12) · Xóa · ▸ Mẫu. Đổi tỷ lệ = `TransformBy(Scaling)` quanh điểm chèn (thuộc tính
  đi theo, chỗ dời tay giữ tương đối); đổi mẫu / ẩn dòng = đổi định nghĩa block, giữ chữ gõ tay.
- **Lượt 2 (người dùng 09/12, ảnh W301)**: "giảm đồng bộ kích thước mặc định 1/100 chữ mã phòng 200, kích thước và cote bậu 150, thêm sẵn các tỉ lệ 1/10, 20, 25, 50, 100, 200,
  mặc định tool ban đầu để 1/100" → mẫu chuẩn thu đều × 0,8 (Ø9,6 mm giấy, vạch ±1,2, chữ mã 2 / dòng dưới 1,5 — ở 1/100 = 200 / 150), khóa block `CHUAN2-` (ký hiệu dùng block
  `CHUAN-` cũ đổi sang khi ⟳, giữ tỷ lệ / chữ gõ tay / chỗ dời); tỷ lệ chưa đặt = 1/100 (không theo tỷ lệ bản vẽ nữa — `DoorTagRules.DefaultScale`); panel thêm hàng nút
  10 · 20 · 25 · 50 · 100 · 200 dưới ô Tỷ lệ (`ScalePresets`, ô vẫn gõ tự do). Chữ dài hơn dây cung vòng tròn (chừa 0,1 R mỗi bên) → tool co hệ số rộng (≥ 0,4), ngắn lại → về
  0,8 (`DoorTagRow.MaxWidth`, `FitWidthFactor`; đo bằng chữ thật trên bản vẽ) — chỉ dòng tool vừa ghi.
- Mini panel cửa xref / nền đối tác: thêm ô **Rộng (mm)** (cửa xref; nền đối tác rộng theo nét đối tác — khóa). Đồng bộ đổi rộng kiểu, Riêng chỉ cửa đó; áp vào file xref khi bấm
  Cập nhật xref (`XrefDoorEdit.Width`).

Giới hạn đã biết: cửa trên nền đối tác (nét CAD) chưa tag được; tường tool bị tách / gộp (đổi handle) → ký hiệu thôi theo cửa, giữ chữ; tag gõ mã tay cho nét / block CAD (V8-5) chưa làm; cửa tool nằm trong block tầng đang đóng chưa quét được; panel
cửa của tool (`DoorQuickPanel`) chưa có ô Rộng. Tag tường quét chọn (V8-3 phần tường) còn lại.

#### 2a. Tag tường (V8b phần tường — chưa làm)

- `TPA_TAG_WALL` / `TPA_TAG_DOOR`: quét chọn → tag cả vùng theo `AnnotationRules.WallTags` / `OpeningTags`; vùng chọn đúng MỘT tường / cửa → rê chuột chọn chỗ → bấm. Tag =
  block có thuộc tính đặt riêng (ADR-0010) như cũ; tag tự theo khi đổi kiểu, tag người dùng dời giữ chỗ (đã có `TagOverride`).
- Nét / block CAD chưa chuẩn hóa: bấm → gõ mã (nhớ mã lần trước) → đặt tag; không tự theo.

### 3. Mẫu ký hiệu bấm từ CAD (V8c — chưa làm)

- Mini panel ký hiệu (tag tường, tag cửa, cos) → **Thư viện** → bấm block / quét cụm nét + chữ trong CAD → tool đoán vai trò từng chữ → panel cho sửa (Mã / Kích thước / Tên /
  Giữ nguyên) + xem trước → lưu thư viện cá nhân `%AppData%\TPArch\Symbols`. Khối "Ký hiệu cos / tag" trên tab Triển khai bỏ (mỗi chức năng một chỗ).
- Ghi cos (`TPA_LEVELMARK`) dùng block mẫu chung + mini panel cos (C2 phần mặt bằng — spec room-deploy câu 22).
