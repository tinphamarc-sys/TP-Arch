# Tag tường / cửa v2 + ký hiệu theo công ty (T1–T4)

Trạng thái: **duyệt hướng 24/10** (người dùng chốt sau ảnh thử tag R6b); T1 đã code (sửa lần 2 cùng ngày theo ảnh thử), T2–T4 chưa code.
Nền: R6b (`docs/specs/project/annotations.md`). Code chính: Core `TPArch.Core.Project/Annotations.cs` (`AnnotationRules`), module
`TPArch.Module.Project` `Services/AnnotationRenderer.cs`, `Commands/ProjectCommands.Annotations.cs`.

## Quyết định đã chốt (24/10)

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Tag tường thừa (12 tag T100 cho nhà 3 phòng) | Hai kiểu ghi, chọn khi tag: **Đầy đủ** (mặc định — đổi 24/10 lần 2) = một tag cho mỗi mặt tường liền cùng kiểu; **Gọn** = chỉ tag kiểu khác kiểu phổ biến nhất + ghi chú "Tường không ghi ký hiệu là T100" |
| 1b | Nút tag (24/10 lần 2) | **Tách hai nút**: ⌗ Tag tường (`TPA_TAG_WALL`) và ⌗ Tag cửa (`TPA_TAG_DOOR`) — hai bộ tag riêng mỗi mặt bằng |
| 2 | Tag tường ngoài lúc trong lúc ngoài nhà | Luôn đặt **vào phía trong nhà** (không va trục, dim, tên bản vẽ) |
| 3 | Đổi kiểu tường ngoài sang dày hơn | **Giữ mặt ngoài cố định**, tường dày thêm vào trong (như Revit); tường trong giữ tim (T2). Đoạn T200 lệch trong ảnh thử là người dùng cố ý vẽ |
| 4 | Ký hiệu theo công ty | Có: mẫu của tool (chọn hình + nội dung), block riêng có thuộc tính, lưu trong hồ sơ ⚙ Tiêu chuẩn (T3) + **người dùng tự thiết kế ký hiệu trên tool, có ảnh xem trước, lưu thư viện cá nhân** (T4) |

## T1 — Gọn / Đầy đủ + tag vào trong nhà

**Đoạn tường** = mỗi đoạn thẳng của đường vẽ tường, kèm mã kiểu (kiểu đã xóa / chưa có kiểu → "T" + dày, như R6b).
**Mặt tường liền** = các đoạn cùng mã, song song (≤ 0,01°), cùng đường giữa bề dày (đường vẽ dời `CenterOffset`, lệch ≤ 1 mm) và nối / chồng
nhau theo phương đoạn (khe ≤ 1 mm) — kể cả đoạn của các tường khác nhau. Tag của một mặt liền đặt trên đoạn có khoảng tường liền (không
lỗ mở) dài nhất, giữa khoảng đó (như R6b).

- **Đầy đủ** (mặc định): mỗi mặt liền một tag.
- **Gọn**: mã chủ đạo = mã có tổng chiều dài đoạn lớn nhất (bằng nhau → mã gặp trước); chỉ tag mặt liền KHÁC mã chủ đạo;
  ghi chú "Tường không ghi ký hiệu là &lt;mã chủ đạo&gt;" (cao 1 × chữ) dưới tên + tỷ lệ của khung mặt bằng có bộ tag. Chỉ một mã →
  chỉ ghi chú, không tag tường.
- **Phía đặt tag**: thử bên TRÁI đường vẽ (như R6b); từ điểm đó đi theo pháp tuyến ra xa tường mà không gặp đường giữa của tường nào →
  đó là phía ngoài nhà → đặt bên PHẢI (vào trong). Tường trong (hai phía đều gặp tường) / tường đứng riêng: bên trái như cũ.
- Tag cửa không đổi (phía không mở cánh).
- **Hai nút / hai lệnh**: `TPA_TAG_WALL` (⌗ Tag tường; lựa chọn **K** = đổi kiểu ghi Đầy đủ ↔ Gọn) và `TPA_TAG_DOOR` (⌗ Tag cửa). Bộ tag
  `tpa.tagset` thêm `tagMode` (`full` | `compact`; thiếu = `full`) và `content` (`walls` | `doors`; thiếu / rỗng = cả hai — bộ tag tạo trước,
  lệnh cũ `TPA_TAG_AUTO`). Thêm trường có mặc định → không tăng version. Tag một phần trên lưới có bộ cũ → bộ cũ giữ phần đó, phần kia tách
  sang bộ mới (tag đang có giữ nguyên).
- Tạo / cập nhật bộ tag → vẽ lại khung mặt bằng của lưới đó (ghi chú). Bản vẽ theo kịch bản có hạng mục "Chữ, cos, ghi chú" cũng có ghi chú
  dưới tên (khung bản vẽ chừa thêm một dòng).
- Giới hạn: góc trong của nhà chữ L (đi ra vẫn gặp cánh kia) coi như tường trong → tag có thể nằm ngoài; sửa khi có `RegionFinder` cho
  khối nhà (sau).

Ca kiểm thử (Core, `AnnotationTests`):

| Ca | Kết quả |
| --- | --- |
| Nhà 3 nhịp, tường ngoài kín + 2 tường trong, cùng T100, Gọn | 0 tag tường, ghi chú "Tường không ghi ký hiệu là T100" |
| Bộ tag cũ (không có `tagMode`, `content`) | đọc ra Đầy đủ, cả tường + cửa |
| Như trên, Đầy đủ | một tag mỗi mặt liền: 4 mặt ngoài + 2 tường trong = 6 |
| Ảnh thử 24/10: thêm đoạn T200 ngoài (trục 2–3 phía trên) + tường trong T200 (trục 2), Gọn | 2 tag T200, ghi chú T100 |
| Mặt ngoài ghép từ 2 tường cùng kiểu | 1 tag (Đầy đủ) |
| Tag tường ngoài trên (vẽ trái → phải) và tường ngoài dưới | đều nằm trong nhà |
| Tường đứng riêng | bên trái đường vẽ |

Thử tay: `docs/user-guide/test-autocad-2021.md` mục F 266–272.

Ảnh thử 24/10 lần 2 xác nhận: bản vẽ kịch bản chép vùng lưới + 2 × chữ rồi XCLIP → dim ngoài bóng trục bị cắt. Đã hết khi dim chuyển vào
trong bóng trục (annotations.md); đoạn thò ngắn → tool cảnh báo.

## T2 — Giữ mặt ngoài khi đổi kiểu tường ngoài (chưa làm)

Đổi kiểu (mini panel tường, `TPA_WALLTYPES` sửa bề dày kiểu) → tường ngoài (phía ngoài xác định như T1) dời `CenterOffset` để mặt ngoài
đứng yên, bề dày tăng / giảm về phía trong; tường trong giữ tim. Một bước UNDO. Cần spec chi tiết (nối tường, cửa, dim tạm) trước khi code.

## T3 — Ký hiệu theo công ty (chưa làm)

- File mới `standards/symbols.json` + mục **Ký hiệu** trong ⚙ Tiêu chuẩn (thuộc hồ sơ công ty, nguyên tắc giao diện 3).
- Mỗi loại tag (tường, cửa đi, cửa sổ; sau: cột, phòng): **hình** (không khung / chữ nhật / tròn / elip / lục giác / viên thuốc), **nội
  dung** theo mẫu `{ma}`, `{ma} {rong}x{cao}`, `{ten}` (1–2 dòng), cỡ chữ (× chữ chuẩn).
- Hoặc **block riêng** có thuộc tính `MA`, `RONG`, `CAO`, `TEN` (tool điền), lấy từ thư viện cá nhân `%AppData%\TPArch\Symbols\*.dwg`
  hoặc block trong bản vẽ — như ký hiệu cos (*Mẫu của tool / Tạo từ nét vẽ / Thư mục*).
- Đổi hồ sơ → ⟳ vẽ lại mọi tag.

## T4 — Tự thiết kế ký hiệu trên tool (chưa làm)

Bảng giữa màn hình: chọn hình, kích thước, nội dung, cỡ chữ, khoảng đệm; **ô xem trước** (#1E1E1E) với giá trị mẫu ("D1", "900x2200");
**Lưu vào thư viện cá nhân** (`%AppData%\TPArch\Symbols\<tên>.json`) để dùng cho mọi dự án, hoặc vào hồ sơ Tiêu chuẩn của bản vẽ.
