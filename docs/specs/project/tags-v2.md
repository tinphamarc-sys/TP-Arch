# Tag tường / cửa v2 + ký hiệu theo công ty (T1–T4)

Trạng thái: **duyệt hướng 24/10** (người dùng chốt sau ảnh thử tag R6b); T1 đã code (sửa lần 2 cùng ngày theo ảnh thử); T2–T4 đã code 24/10
(nhánh `claude/tags-t2-t4`), chờ thử mục F 273–282.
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

## T3 — Ký hiệu theo công ty (đã code 24/10)

- Dữ liệu: `ProjectSettings.TagSymbols` (`tagSymbols`, Order 11 — thêm trường có mặc định, không tăng version) = một `TagSymbol` cho mỗi
  loại `wall` / `door` / `window` (cửa sổ + vách kính dùng `window`, `TagSymbolRules.OpeningKind`). Mặc định trong file mới
  `standards/symbols.json` (hồ sơ công ty): tường = mã trong khung chữ nhật, cửa / cửa sổ = chỉ mã (như trước T3).
- `TagSymbol`: `shape` (`none` / `rect` / `circle` / `ellipse` / `hexagon` / `capsule`), `lines` 1–3 dòng mẫu `{ma}` `{rong}` `{cao}`
  `{caodo}` `{ten}` `{day}` (dòng điền xong rỗng hoặc chỉ còn "x" thì bỏ), `textScale` (× chữ chuẩn), `padding` (× cỡ chữ), `dividers`
  (kẻ ngang giữa dòng), `block` + `drawnScale` (block công ty có thuộc tính).
- Giá trị: tường `{ma}` mã kiểu, `{day}` dày, `{ten}` mô tả kiểu; cửa `{ma}` mã kiểu cửa, `{rong}` `{cao}` kích thước ô cửa, `{caodo}` cao
  đáy cửa so sàn (vd. 900), `{ten}` mô tả kiểu cửa.
- Dựng hình (`TagSymbolRules.Layout`, cục bộ tâm tag, X theo hướng chữ): chữ nhật / lục giác / viên thuốc ôm dòng dài nhất + đệm; tròn /
  elip đủ chứa góc mọi dòng; vạch ngang cắt đúng mép khung. Tag đặt cách mặt tường `max(1,4 × chữ, nửa bề sâu ký hiệu + 0,5 × chữ)`
  (`AnnotationRules.Reach`) → ký hiệu to không đè tường.
- **Mẫu ký hiệu cửa của người dùng (24/10)**: block "Ky hieu cua", tròn 3 tầng D1 / 1200x1500 / 900, thuộc tính `Kyhieucua`, `Kich thuoc`,
  `Cao do`. Có sẵn mẫu tool tương đương "tròn 3 dòng mã / kích thước / cao độ"; hoặc dùng chính block đó.
- **Block công ty**: thuộc tính điền theo TÊN (bỏ dấu, khoảng trắng, không phân biệt hoa thường — `TagSymbolRules.AttributeTemplate`):
  KICHTHUOC / SIZE / KT → `{rong}x{cao}`; CAODO / COS / SILL / BAU → `{caodo}`; RONG / WIDTH; CAO / HEIGHT; DAY / THICK; TEN / NAME /
  MOTA; KYHIEU… / MA… / CODE / SOHIEU / KH / TAG → `{ma}`; tên lạ → giữ giá trị mặc định của block. Điểm chèn block = tâm ký hiệu, xoay
  theo tag, phóng `tỷ lệ bản vẽ / drawnScale`. Lấy block: bảng Ký hiệu tag → *Lấy block trong bản vẽ…* → bấm block đã chèn → gõ tỷ lệ
  lúc vẽ → định nghĩa block ghi ra `%AppData%\TPArch\Symbols\<tên>.dwg` (chung thư mục ký hiệu cos); bản vẽ khác thiếu block → tool tự nạp
  từ thư viện trước khi vẽ tag (`ViewUpdater.Prepare`), không có file → cảnh báo + vẽ theo hình dự phòng.
- Đổi ký hiệu (Lưu ở bảng) → ghi cài đặt bản vẽ + tự chạy ⟳ `TPA_VIEW_UPDATE` → vẽ lại mọi bộ tag (cả bản vẽ kịch bản).

Test Core: `TagSymbolTests` (điền mẫu, bỏ dòng thiếu, tròn chứa mọi dòng + vạch ngang trên đường tròn, chữ nhật ôm chữ, viên thuốc / lục
giác / elip, ánh xạ tên thuộc tính gồm đúng 3 thuộc tính của người dùng, cửa sổ / kính, mặc định như trước T3, JSON cũ thiếu trường, giá trị
lạ chuẩn hoá, file standards thật), `AnnotationTests.Big_Symbol_Moves_Tag_Clear_Of_Wall_Face`. Thử tay: F 276–280.

## T4 — Tự thiết kế ký hiệu trên tool (đã code 24/10)

Lệnh `TPA_TAG_SYMBOLS` (nút ✎ *Thiết kế ký hiệu tag…* ở mục "6. Ký hiệu tag" của tab ⚙ Tiêu chuẩn) mở **bảng giữa màn hình**
(`TPArch.Module.Settings/Views/TagSymbolsDialog`): trái = 3 loại tag; giữa = *Chọn mẫu* (mẫu tool + ★ thư viện cá nhân) → *Dùng mẫu*, Tên,
Hình, Dòng 1–3, Cỡ chữ ×, Khoảng đệm ×, Kẻ ngang, Block công ty (Lấy block… / Bỏ block); phải = **ô xem trước #1E1E1E** vẽ bằng chính
`TagSymbolRules.Layout` với giá trị mẫu D1 / 1200 / 1500 / 900, đổi ngay khi gõ; ★ *Lưu vào thư viện* (theo Tên, không lưu tên "Mẫu tool…")
→ `%AppData%\TPArch\Symbols\tag-symbols.json` (dùng cho mọi dự án trên máy, chép thư mục sang máy khác để dùng chung); − *Xóa khỏi thư
viện*. *Lưu & vẽ lại tag* = ghi vào bản vẽ (một bước UNDO) + ⟳; Hủy = không đổi gì.
Thử tay: F 281–282.
