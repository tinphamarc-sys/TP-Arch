# ADR-0021: Tường = nét tim mang dữ liệu + polyline kín / hatch liên kết theo vật liệu (thay block tường)

Trạng thái: Đề xuất (2026-11-10, người dùng chốt 5 câu — chờ duyệt kế hoạch W1–W5). Thay phần "tường" của ADR-0011 / I4 (block `TPA_TUONG_…`). Spec
`docs/specs/walls/wall-loose.md`.

## Bối cảnh

I4 (25/10) vẽ mỗi tường thành MỘT block có tên `TPA_TUONG_<kiểu>_<băm>` (hatch, mép, tim, trát + thuộc tính ẩn MA_KIEU, DAY, CAO, CAO_DO_CHAN). Người dùng
(10/11): "tường block thuộc tính rất khó điều chỉnh cho người không dùng tool" — đối tác chỉ dời / xoay / xóa được cả khối, muốn sửa hình phải vào Block Editor.
Muốn tường vẽ ra là polyline kín + hatch như người ta tự vẽ tay.

## Quyết định (người dùng chốt từng câu 10/11)

1. **Mỗi lớp cấu tạo = polyline kín + hatch LIÊN KẾT (associative)** trên layer của lớp (lõi, trát trong, trát ngoài…). Đối tác kéo grip polyline → hatch chạy theo.
2. **Gộp tường cùng vật liệu**: các tường nối nhau cùng lớp / vật liệu / layer / mẫu hatch → MỘT vùng (polyline ngoài + polyline lỗ) + một hatch — bản vẽ sạch, không
   đường nối giữa các tường. Vùng gộp trên cùng tầng (cùng không gian, cùng `LevelId`).
3. **Nét tim mỗi tường riêng** (Line / Polyline có cung theo đường vẽ, layer tim — tắt được theo layer) là **vật mang dữ liệu BIM**: envelope `tpa.wall` (XRecord) + vân
   tay kind `wall` (ADR-0011). COPY / xóa / dời nét tim = copy / xóa / dời tường (như block tường trước đây).
4. **Đọc lại sửa của đối tác = hiểu lại thành tường**: vùng gộp nhớ mỗi cạnh là mặt / đầu của tường nào (bảng cạnh trong XRecord của polyline vùng). Cạnh dời song
   song → mặt tường đó dời (cả hai mặt dời bằng nhau = tường dời; một mặt = đổi bề dày → kiểu tường cùng cấu tạo có bề dày đó, không có → báo); cạnh đầu tường kéo
   dọc → tường dài / ngắn lại; hình không hiểu được (cạnh mới xiên, răng cưa) → GIỮ hình đối tác, báo ở tab Thay đổi để áp / bỏ. Tool vẽ lại vùng + góc nối sau khi hiểu.
5. **Thông số (mã kiểu, cao, cao độ chân) chỉ sửa bằng tool** — không còn thuộc tính tường cho đối tác (tag tường vẫn là block thuộc tính như cũ).

Tự chọn (theo cách thông thường, ghi spec): gộp đa giác viết trong Core (các tường sau khi làm sạch góc chỉ CHẠM CẠNH, không chồng → gộp = bỏ cạnh trùng ngược
chiều + nối lại vòng; cung chia đoạn rồi `ArcFit` gộp lại thành cung) — không thêm thư viện; người dùng tool bấm vùng gộp / hatch → chọn tường gần chỗ bấm nhất (mini
panel, grip, lệnh F1 / TR1… như cũ); tường block cũ tự chuyển ở lần vẽ lại đầu.

## Hệ quả

- Đối tác sửa tường như vẽ tay (grip, STRETCH, MOVE nét, hatch tự theo). Tool đọc lại → tường BIM (khối lượng, mặt cắt, 3D, thống kê đúng hình mới).
- Mọi chỗ coi "tường = BlockReference" phải đổi: vẽ (`WallRenderer`), đọc (`WallReader`, `WallSelection`), chọn / mini panel / grip (`WallSelectionWatcher`,
  `WallGripOverrule` → trên nét tim), đồng bộ sau lệnh AutoCAD (EditSync), bộ áp đối tác, nhận nuôi, mặt cắt / trích đoạn / kịch bản / 3D / triển khai phòng (đọc
  `tpa.wall` từ nét tim), thống kê. Vùng gộp vẽ lại khi bất kỳ tường trong vùng đổi (vùng nhiều tường → mỗi lần sửa vẽ lại vài vùng, không phải cả tầng).
- Mất: đối tác không đổi được mã kiểu / cao bằng EATTEDIT (người dùng chấp nhận — câu 5).
- Dữ liệu tường giữ nguyên `tpa.wall` (không đổi schema) — chỉ đổi đối tượng mang nó; vùng gộp có envelope mới `tpa.wallregion` (bảng cạnh, mã tường, vân tay hình).

## Bổ sung 01/12 — nét tim ẩn (người dùng chốt)

"Từ giờ xóa nét tim tường ra khỏi tool, tim tường chỉ hiện nét mảnh cam đứt khi chọn tường" — hỏi 1 câu, người dùng chọn **ẩn + bấm vùng**: nét tim VẪN là vật mang dữ liệu
(mục 3 không đổi) nhưng nằm trên layer riêng `A_Wall_Center` (`LayerIds.WallCenter`), tạo lần đầu thì TẮT sẵn và chuyển nét tim cũ (trước chung layer lưới trục A_Grid).
Bấm vào tường (vùng gộp) → tim hiện nét đứt cam mảnh (hình tạm) + mini panel; bấm tường rồi Delete → xóa đúng tường đó (vùng dựng lại); dời vùng = dời tường (W4 như cũ);
chép tường bằng CO1. Đối tác bật layer lên thì sửa bằng nét tim như cũ (mục 3).

## Bổ sung 02/12 — nét tim LUÔN ẩn (người dùng chốt)

"Nét tim tường luôn ẩn, tool tự lưu ngầm, chỉ khi chọn tường nào thì tường đó mới hiện, hiện tại khi người dùng LAYON thì nét đó lại hiện hết ra": nét tim (vật mang dữ liệu, mục 3)
là đối tượng KHÔNG HIỂN THỊ (`Entity.Visible = false`, ghi mỗi lần vẽ / vẽ lại; bản vẽ cũ ẩn khi tầng dựng lại vùng). Bật layer `A_Wall_Center` cũng không hiện; người dùng /
đối tác sửa tường qua vùng gộp (W4) và mini panel; chọn tường → `WallAxisGlow` (tim nét đứt cam). Bỏ cách "đối tác bật layer sửa bằng nét tim" của bổ sung 01/12.

## Bổ sung 01/12 (lượt 2) — chỉ vẽ lại vùng đổi, tường nằm dưới cùng (người dùng chốt)

- "Tường nào vẽ lại / cập nhật mới tác động, còn tường không ảnh hưởng giữ nguyên" (cùng mục 33 AGENTS): dựng lại tầng KHÔNG còn xóa cả tầng — vùng gộp cũ cùng dữ liệu vùng
  (`tpa.wallregion`), cùng đỉnh / cung, cùng layer và hatch (mẫu, tỷ lệ, góc) → GIỮ nguyên đối tượng (cùng handle); chỉ vùng đổi bị xóa + vẽ mới (`WallRenderer.TryKeep`).
- "Tường vẽ ra mặc định có draworder → back": vùng vừa vẽ đưa xuống dưới mọi đối tượng của không gian (hatch dưới cùng → lớp trát → biên lõi) — cột, cửa, đồ, chữ nằm trên.
  Nét đối tác còn lại (vd. block cột) cũng nằm trên tường.

## Bổ sung 02/12 (lượt 2) — sửa tự do, vữa một nét liền (người dùng chốt)

Câu "không hiểu → giữ hình tới lần vẽ lại" và "ERASE / COPY vùng → vẽ lại / bỏ" (quyết định 10/11) được THAY: mọi sửa tay được nhận lại (tường tự do / tường chuẩn + kiểu tự tạo / tường mới / xóa tường), phần
không nhận được thì giữ nguyên hình, không vẽ đè. Lớp trát là một nét liền thay vùng kín W5b. Chi tiết: spec walls/wall-loose.md "Sửa tự do".

## Bổ sung 26/12 — dùng lại nét đang có; tách ra thì tool thôi quản (AGENTS mục 29, 37)

- Câu "chỉ vùng đổi bị xóa + vẽ mới" (01/12, lượt 2) được THAY: vùng đổi được sửa NGAY TRÊN polyline, hatch đang có (cùng handle). Màu, layer, kiểu nét, bề rộng, mẫu hatch người dùng đặt, dim bám góc, GROUP còn nguyên.
- EXPLODE, đóng block, REGION… nét tường: đoạn đó thôi là tường, nét ở lại là của người dùng (trước đây tool vẽ tường mới đè lên). Cửa của nó thành cửa đứng riêng đúng chỗ.
- Cắt hở nét (BREAK, TRIM, PEDIT) hoặc xóa riêng nét trong: giữ hình đang thấy, tường vẫn còn dữ liệu.
- Giữ như cũ: ERASE = xóa tường, COPY = tường mới, kéo thành hình bất kỳ = tường tự do. OOPS đưa lại đúng tường, cửa, hatch cũ.

Chi tiết: spec walls/wall-loose.md bảng "Sửa tự do" và mục "Dùng lại nét đang có".
