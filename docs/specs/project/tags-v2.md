# Tag tường / cửa v2 + ký hiệu theo công ty (T1–T4)

Trạng thái: **duyệt hướng 24/10** (người dùng chốt sau ảnh thử tag R6b); T1 đã code (sửa lần 2 cùng ngày theo ảnh thử); T2–T4 đã code 24/10
(PR #5, đã merge). **Sửa 25/10 theo ảnh thử bảng Ký hiệu tag** (nhánh `claude/tags-v3-block-attr`): viên thuốc xem trước bị lõm, thêm tam giác,
cỡ chữ riêng từng dòng, bỏ "block công ty", tag thành block có thuộc tính đặt riêng (ADR-0010). Chờ thử mục F 276–286.
Nền: R6b (`docs/specs/project/annotations.md`). Code chính: Core `TPArch.Core.Project/Annotations.cs` (`AnnotationRules`), module
`TPArch.Module.Project` `Services/AnnotationRenderer.cs`, `Commands/ProjectCommands.Annotations.cs`.

## Quyết định đã chốt (24/10)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Tag tường thừa (12 tag T100 cho nhà 3 phòng) | **Một tag cho mỗi mặt tường liền cùng kiểu** ("đầy đủ"). Kiểu "gọn" (chỉ tag kiểu khác + ghi chú) làm 24/10 rồi **bỏ** cùng ngày theo yêu cầu người dùng |
| 1b | Nút tag (24/10 lần 2) | **Tách hai nút**: ⌗ Tag tường (`TPA_TAG_WALL`) và ⌗ Tag cửa (`TPA_TAG_DOOR`) — hai bộ tag riêng mỗi mặt bằng |
| 2 | Tag tường ngoài lúc trong lúc ngoài nhà | Luôn đặt **vào phía trong nhà** (không va trục, dim, tên bản vẽ). Tag cửa / cửa sổ ở tường ngoài cũng vào trong (24/10 lần 5: S1 đè số dim) |
| 3 | Đổi kiểu tường ngoài sang dày hơn | **Giữ mặt ngoài cố định**, tường dày thêm vào trong (như Revit); tường trong giữ tim (T2). Đoạn T200 lệch trong ảnh thử là người dùng cố ý vẽ |
| 4 | Ký hiệu theo công ty | Có: mẫu của tool (chọn hình + nội dung), block riêng có thuộc tính, lưu trong hồ sơ ⚙ Tiêu chuẩn (T3) + **người dùng tự thiết kế ký hiệu trên tool, có ảnh xem trước, lưu thư viện cá nhân** (T4) |

## T1 — Tag theo mặt tường liền + tag vào trong nhà

**Đoạn tường** = mỗi đoạn thẳng của đường vẽ tường, kèm mã kiểu (kiểu đã xóa / chưa có kiểu → "T" + dày, như R6b).
**Mặt tường liền** = các đoạn cùng mã, song song (≤ 0,01°), cùng đường giữa bề dày (đường vẽ dời `CenterOffset`, lệch ≤ 1 mm) và nối / chồng
nhau theo phương đoạn (khe ≤ 1 mm) — kể cả đoạn của các tường khác nhau. **Một tag mỗi mặt liền**, trên đoạn có khoảng tường liền (không lỗ
mở) dài nhất, giữa khoảng đó (`AnnotationRules.WallTags`).

- **Phía đặt tag tường**: thử bên TRÁI đường vẽ (như R6b); từ điểm đó đi theo pháp tuyến ra xa tường mà không gặp đường giữa của tường nào,
  còn phía phải thì gặp → đó là phía ngoài nhà → đặt bên PHẢI (vào trong). Tường trong / tường đứng riêng: bên trái như cũ.
- **Tag cửa** (`AnnotationRules.OpeningTags`): phía không mở cánh; phía đó là ngoài nhà (cùng phép thử) → phía trong.
- **Hai nút / hai lệnh**: `TPA_TAG_WALL` (⌗ Tag tường) và `TPA_TAG_DOOR` (⌗ Tag cửa). Bộ tag `tpa.tagset` thêm `content` (`walls` | `doors`;
  thiếu / rỗng = cả hai — bộ tag tạo trước, lệnh cũ `TPA_TAG_AUTO`). Trường `tagMode` (kiểu gọn đã bỏ) giữ để không mất dữ liệu, không dùng.
  Thêm trường có mặc định → không tăng version. Tag một phần trên lưới có bộ cũ → bộ cũ giữ phần đó, phần kia tách sang bộ mới.
- Giới hạn: góc trong của nhà chữ L (đi ra vẫn gặp cánh kia) coi như tường trong → tag có thể nằm ngoài; sửa khi có `RegionFinder` cho
  khối nhà (sau).

Ca kiểm thử (Core, `AnnotationTests`):

| Ca | Kết quả |
| --- | --- |
| Nhà 3 nhịp, tường ngoài kín + 2 tường trong, cùng T100 | 6 tag (4 mặt ngoài + 2 tường trong), mọi tag trong nhà |
| Ảnh thử 24/10: thêm đoạn T200 ngoài + tường trong T200 | 2 tag T200 + các tag T100 |
| Mặt ngoài ghép từ 2 tường cùng kiểu | 1 tag |
| Tường đứng riêng có cửa ở 1000 | tag giữa khoảng liền dài nhất (3725), bên trái |
| Cửa ở tường trong | phía không mở cánh (mở phải → trái, mở trái → phải) |
| Cửa sổ ở tường ngoài vẽ phải → trái | tag vào trong nhà |
| Bộ tag cũ (không có `content`) | cả tường + cửa; `tagMode` cũ giữ nguyên |

Thử tay: `docs/user-guide/test-autocad-2021.md` mục F 266–272.

Ảnh thử 24/10 lần 2 xác nhận: bản vẽ kịch bản chép vùng lưới + 2 × chữ rồi XCLIP → dim ngoài bóng trục bị cắt. Đã hết khi dim chuyển vào
trong bóng trục (annotations.md); đoạn thò ngắn → tool cảnh báo.

## T2 — Giữ mặt ngoài khi đổi kiểu tường ngoài (đã code 24/10)

- **Phía ngoài nhà** (`TPArch.Core.Walls.WallExterior.ExteriorSide`, cùng phép thử T1): mỗi đoạn tường, đứng sát mặt trái / phải (nửa dày
  + 1 mm) đi thẳng ra theo pháp tuyến — mặt nào đi ra không gặp đường giữa tường nào còn mặt kia đi vào có gặp là mặt NGOÀI. Bỏ phiếu theo
  chiều dài đoạn, cần hơn nửa chiều dài tường: +1 = mặt trái (theo chiều vẽ) là mặt ngoài, −1 = mặt phải, 0 = tường trong / đứng riêng.
  Chỉ xét tường **cùng tầng** (`ExteriorSideOnLevel`, `LevelId`); bản đọc lại cùng Id của chính tường không tính là tường bên cạnh.
- **Đổi bề dày** (`WallTypeRules.ApplyTo(type, wall, exteriorSide)`): tường ngoài → căn giữa mới = mặt ngoài cũ ∓ dày mới / 2 (mặt ngoài
  đứng yên, dày thêm vào trong); tường trong (0) → giữ tim như trước.
- Nối vào: mini panel tường (đổi kiểu, ✔) — đọc mọi tường trước khi sửa; bảng Kiểu tường (`TPA_WALLTYPES`, sửa bề dày kiểu) — phía ngoài
  tính trên bản chép mọi tường TRƯỚC khi sửa tường nào. Sau đó AutoJoin tính lại góc như cũ; cửa giữ trạm (station) trên đường vẽ.
- Giới hạn như T1: góc trong nhà chữ L coi như tường trong (giữ tim).

Test Core: `WallExteriorTests` (hộp kín vẽ ngược chiều kim → mặt phải ngoài; tường vẽ thuận → mặt trái; tường trong / đứng riêng → 0; khác
tầng bỏ qua; bản đọc lại cùng Id; T100 → T200 giữ mặt ngoài cả hai phía; tường trong giữ tim). Thử tay: F 273–275.

## T3 — Ký hiệu theo công ty (code 24/10, sửa 25/10)

- Dữ liệu: `ProjectSettings.TagSymbols` (`tagSymbols`, Order 11; thêm trường có mặc định nên không tăng version) = một `TagSymbol` cho mỗi
  loại `wall` / `door` / `window`. Cửa sổ và vách kính dùng `window` (`TagSymbolRules.OpeningKind`).
- Mặc định nằm trong `standards/symbols.json` (hồ sơ công ty): tường là mã trong khung chữ nhật, cửa / cửa sổ chỉ ghi mã.
- `TagSymbol` gồm:
  - `shape`: `none` / `rect` / `circle` / `ellipse` / `hexagon` / `capsule` / `triangle` (25/10).
  - `lines`: 1–3 dòng mẫu `{ma}` `{rong}` `{cao}` `{caodo}` `{ten}` `{day}`. Dòng điền xong mà rỗng hoặc chỉ còn "x" thì bỏ.
  - `lineScales`: **cỡ chữ từng dòng** × chữ chuẩn, 0,1 – 5 (25/10).
  - `padding`: × cỡ chữ lớn nhất.
  - `dividers`: kẻ ngang giữa các dòng.
- Trường cũ `textScale` (cỡ chung, bản 24/10) khi đọc được nhân vào `lineScales` rồi đặt về 1. Trường `block` / `drawnScale` (block công
  ty) bỏ 25/10; JSON cũ có trường này vẫn đọc được (bỏ qua).
- Giá trị điền vào:
  - Tường: `{ma}` mã kiểu, `{day}` bề dày, `{ten}` mô tả kiểu.
  - Cửa: `{ma}` mã kiểu cửa, `{rong}` `{cao}` kích thước ô cửa, `{caodo}` cao đáy cửa so với sàn (vd. 900), `{ten}` mô tả kiểu cửa.
- Dựng hình (`TagSymbolRules.Layout`, toạ độ cục bộ, tâm chữ tại gốc, trục X theo hướng chữ):
  - Mỗi dòng cao = hệ số × chữ chuẩn. Khe giữa hai dòng = 0,4 × (0,7 × khi kẻ ngang) dòng cao hơn.
  - Chữ nhật / lục giác / viên thuốc ôm dòng dài nhất + khoảng đệm. Tròn / elip / tam giác đều (đỉnh lên) đủ chứa góc của mọi dòng.
  - Vạch ngang cắt đúng mép khung.
  - Bề rộng chữ ước 0,8 × cao mỗi ký tự (25/10: 0,75 làm số "1200x1500" sát vòng tròn). Tên dài toàn chữ hoa ("TUONG NGAN") rộng hơn thế thì khung rộng theo chữ thật
    (26/12); mã ngắn giữ khung như cũ.
  - Viên thuốc: bulge dương nên hai đầu nửa tròn lồi ra ngoài. Ảnh xem trước 24/10 bị lõm do chiều cung WPF sai, đã sửa.
- Tag đặt cách mặt tường `max(1,4 × chữ, nửa bề sâu ký hiệu + 0,5 × chữ)` (`AnnotationRules.Reach`), nên ký hiệu to không đè tường.
- **Mẫu ký hiệu cửa của người dùng (24/10)**: tròn 3 tầng D1 / 1200x1500 / 900 = mẫu tool "tròn 3 dòng mã / kích thước / cao độ".
- **Block có thuộc tính đặt riêng (ADR-0010, 25/10)**:
  - Mỗi tag là một block reference cấp ngoài cùng ở Model, tại vị trí thật theo lưới, xoay theo tường (chữ không lộn ngược).
  - Block `TPA_TAG_<hex>` = khung + vạch + chữ trên layer 0, màu theo bản chèn (26/12: đổi màu tag là thấy ngay), mỗi dòng một ATTDEF căn giữa. Tên thuộc tính theo mẫu dòng: một khoá → MA / CAODO /
    DAY / TEN / RONG / CAO; `{rong}x{cao}` → KICHTHUOC; khác → DONG1–3. Lời nhắc tiếng Việt. Trùng tên thì thêm số dòng.
  - Người không có TP-Arch bấm đúp vào tag là sửa được chữ.
  - Mỗi tag mang envelope `tpa.tag` (`setId`, `gridHandle`); bộ tag lưu `tagHandles` và sổ từng tag `records`. ⟳ sửa ngay trên tag đang có (mục "Sửa tay").
  - Bản vẽ kịch bản chép các tag theo `gridHandle`.
  - Block neo của bộ tag (`tpa.tagset`) để trống. Bộ cũ (tag lồng trong block) tự chuyển ở lần ⟳ đầu.
- Đổi ký hiệu (bấm Lưu ở bảng) → ghi vào cài đặt bản vẽ, rồi tự chạy ⟳ `TPA_VIEW_UPDATE`.

Test Core:
- `TagSymbolTests`:
  - điền mẫu, bỏ dòng thiếu;
  - tròn chứa mọi dòng, vạch ngang nằm trên đường tròn;
  - chữ nhật ôm chữ; viên thuốc lồi; lục giác; elip; tam giác chứa góc mọi dòng;
  - cỡ chữ từng dòng + khe; `textScale` cũ → `lineScales`;
  - tên / lời nhắc thuộc tính, trùng tên;
  - tên block theo hình (không theo chữ);
  - mặc định như trước T3; JSON cũ; file standards thật.
- `AnnotationTests`: `Big_Symbol_Moves_Tag_Clear_Of_Wall_Face`, `Tag_To_World_Follows_Grid_And_Stays_Readable`,
  `Tag_Set_Keeps_Tag_Handles_And_Tag_Item_Round_Trips`.

Thử tay: F 276–284.

## Sửa tay — ⟳ không xóa đi vẽ lại (26/12, AGENTS mục 29, 37)

- Dời, xoay, lật, phóng, đổi màu, đổi layer, gõ chữ, kéo riêng dòng chữ, đổi sang khối khác: ⟳ giữ nguyên. Tag đã xóa thì thôi vẽ, tới khi bấm **Tag tường** lại.
- Tag chưa ai đụng vẫn theo chỗ tự động, và chỉ dời khi chỗ tự động thật sự đổi (tường dài ra, đổi kiểu, nối, cắt).
- Tag đã dời tay đi theo tường của nó, giữ đúng chỗ so với tường. Kéo về đúng chỗ tự động thì lại là tag tự động.
- Chữ gõ tay giữ, dòng khác vẫn theo tường. Gõ lại đúng chữ của tường thì dòng đó theo tường trở lại.
- COPY một tag, đặt cạnh tường của mặt bằng này: thành tag thứ hai của tường đó. Đặt chỗ khác: tool để yên.
- Chép, lật cả mặt bằng: bản chép có bộ tag riêng, giữ chỗ và chữ đã sửa. Cắt dán cạnh tường: vẫn là tag đó.
- Xóa tường thì tag của nó đi theo. Hai mặt tường gộp làm một: còn một tag tự động; tag dời tay, tag chép thêm vẫn còn.
- Tag lật (MIRROR): chữ đọc xuôi, nằm đúng ô của nó trong hình lật.
- Core `TagKeeper` (`TagKeeping.cs`): sổ `TagRecord` ghi tag bám đoạn tường nào, đoạn đó nằm ở đâu, tool đặt tag ở đâu lần ⟳ trước; so với bản vẽ hiện tại là biết ai đã đổi gì. Bộ ghi bằng
  bản cũ chưa có sổ: lập từ vân tay trên từng tag. Vẽ: `TagRenderer.cs`. Test `TagKeepingTests`. Robot `tu-do-tag-tuong`, `-2`, `-3`, `-4`.

Thử tay: F 2284–2286.

## T4 — Tự thiết kế ký hiệu trên tool (code 24/10, sửa 25/10)

- Lệnh `TPA_TAG_SYMBOLS` (nút ✎ *Thiết kế ký hiệu tag…*, mục "6. Ký hiệu tag" của tab ⚙ Tiêu chuẩn) mở **bảng giữa màn hình**
  (`TPArch.Module.Settings/Views/TagSymbolsDialog`). Người dùng chốt 25/10: "một chỗ tự tạo, điều chỉnh, lưu vào thư viện cá nhân từ ký
  hiệu mẫu".
- Bố cục bảng:
  - Trái: 3 loại tag.
  - Giữa:
    - **1. Tạo từ mẫu**: mẫu tool + ★ thư viện cá nhân → *Dùng mẫu này*.
    - **2. Chỉnh hình + nội dung**: Tên, Hình, Dòng 1–3 mỗi dòng có ô **cỡ ×**, Khoảng đệm ×, Kẻ ngang.
  - Phải: **Xem trước · 3. Lưu**.
    - Ô xem trước nền #1E1E1E, vẽ bằng chính `TagSymbolRules.Layout` với giá trị mẫu D1 / 1200 / 1500 / 900, đổi ngay khi gõ.
    - ★ *Lưu vào thư viện* (theo Tên) ghi vào `%AppData%\TPArch\Symbols\tag-symbols.json`. Dùng cho mọi dự án trên máy; chép thư mục
      sang máy khác để dùng chung.
    - − *Xóa khỏi thư viện*.
- Sửa bất cứ gì trên một mẫu tool thì tên tự đổi thành "Ký hiệu <loại> của tôi", để lưu được và không nhầm với mẫu gốc.
- *Lưu & vẽ lại tag* = ghi vào bản vẽ (một bước UNDO) + ⟳. Hủy = không đổi gì.
- Mục "Block công ty / Lấy block trong bản vẽ" (bản 24/10) **bỏ** 25/10.

Thử tay: F 285–286.
