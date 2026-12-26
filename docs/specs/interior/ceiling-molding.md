# Chỉ trần — spec (demo 5 lượt, người dùng chốt 20/12)

Trạng thái: **Đã code lượt 1–4 (lượt 4: nét lưng / nét đỉnh, nhớ cách vẽ; lượt 3 code 21/12: chỉ nhiều điểm trên mặt cắt, che nét thấy, cung mịn, thư viện trong panel — chưa thử trong AutoCAD)** · Chặng: CT1–CT4 (`docs/plan.md`) · Nút: **Chỉ trần** (tab Vẽ, nhóm Trần, cạnh Khe LED)
· Lệnh: `TPA_CEILING_MOLDING` (vẽ), `TPA_CEILING_MOLDING_EDIT` (mini panel), `_PICK` (⌖ lấy biên dạng), `_BIND` (⌖ Nét trần), `_INSERT` (chèn biên dạng ra bản vẽ),
`_SYNC_AUTO` (đồng bộ sau lệnh AutoCAD) · Demo đã duyệt: `docs/reference/chi-tran/demo-chi-tran.html`, lượt 3: `demo-chi-tran-mat-cat.html` (chỉ nhiều điểm, che nét thấy, cung), `demo-thu-vien-chi.html` (panel + thư viện)

## Lời người dùng (20/12, kèm ảnh một đoạn chỉ trần thạch cao)

"Tạo nút chức năng thuộc công cụ vẽ trần, nút chức năng để vẽ chỉ trần thạch cao nhanh trên mặt bằng / mặt cắt, có minitab pick chọn model biên dạng chỉ, minitab có ô pick,
lưu thư viện phào chỉ để chọn nhanh, … thiết lập nhanh thông số, … cho tôi xem trước demo"

## Các lựa chọn đã chốt (qua 5 lượt demo, 20/12)

| # | Điểm | Chốt |
| --- | --- | --- |
| 1 | Cửa đi | Chỉ TRẦN, không phải len chân tường → vẽ quanh phòng (P) **không cắt** ở chỗ cửa. |
| 2 | Kích thước | Dòng **Cao · Rộng · 🔒 · Cos** trên MỘT hàng, nhãn sát ô. "Đổ ra" không chuẩn từ kỹ thuật → **Rộng**. 🔒 giữ tỷ lệ Cao / Rộng, **bật mặc định**. |
| 3 | Cos | Sửa tự do; hoặc gắn theo cos trần phòng (không bắt buộc). |
| 4 | Tự do / Phòng | Nút gạt **[Tự do \| Phòng]**, **Tự do mặc định** ("triết lí vẽ tự do hơn, không gò ép"). Chuyển: chọn chỉ → gạt Phòng → nút **⌖ Nét trần** bấm vào trần / trong phòng → cos nhảy đúng theo trần đó (vẫn sửa tự do sau). Phòng = có thông tin phòng + tự ra mặt cắt triển khai; chỉ trần **thay "Phào"** (dải chiều cao) đang có trong triển khai phòng. |
| 5 | Nét thấy | Trần gấp khúc / giật cấp: mặt cắt / mặt đứng phải có nét thấy của chỉ. |
| 6 | Chuột phải biên dạng | (Lượt 3, 21/12: BỎ menu chuột phải — thay bằng khối ▸ Thư viện, xem "Lượt 3".) Trước: **Dùng · Mặc định · Đổi tên · Thông tin · Lấy lại hình · Lật · Chèn ra bản vẽ · Nhân bản · Xóa**. Biên dạng của tool (CT1–CT4) chỉ Dùng / Mặc định / Thông tin / Chèn / Nhân bản. |
| 7 | Hình tạm | Màu cam, **nét đứt**, đủ gân như demo (nền cam nhạt trong dải chỉ). |
| 8 | Đơn giá, Mã NCC | Có nhưng không bắt buộc, thuộc ▸ Nâng cao — MỘT hàng `[Gân \| Viền] Mã [ ] Giá [đ/m]`. Vật liệu không nằm trên panel — thuộc biên dạng trong thư viện. |
| 9 | Mặt bằng | Mặc định **Gân** (đủ gân); ▸ Nâng cao đổi sang **Viền**. |
| 10 | Chữ / cỡ bảng | Chữ ngắn, tinh ("Cos", "Vát / Vuông", "Phòng"); bảng gọn, gộp hàng, bỏ dòng mô tả thừa. |

## Bố cục mini panel (demo lượt 5)

```
Chỉ trần CT1 · P.Khách 01                 ⇄  🗑  ✕
[Tự do|Phòng] ⌖            [Vát|Vuông]
[CT1][CT2][CT3][CT4]                   ⌖  ▤
Cao [80] Rộng [60] 🔒 Cos [+2.700]
▸ Nâng cao:  [Gân|Viền]  Mã [   ]  Giá [   ]
```

- ⇄ = lật phía (mặt bằng: chỉ sang phía kia của đường tường; mặt cắt: trái ↔ phải) — phím **F** trong lệnh; 🗑 chỉ hiện khi sửa.
- ⌖ cạnh [Tự do|Phòng] chỉ hiện khi đang sửa MỘT chỉ và gạt Phòng. ⌖ cạnh ô hình = lấy biên dạng mới từ polyline kín. ▤ = mở cả thư viện (lưới ô, chuột phải từng ô).
- Ô hình = hình thu nhỏ biên dạng (góc trần – tường ở trên trái); đang dùng = viền cam. Hàng ô = 4 biên dạng dùng gần nhất.
- [Vát|Vuông] và [Gân|Viền] chỉ có ở chỉ mặt bằng.
- Lưu biên dạng (sau ⌖) / Đổi tên / Thông tin = khung nhỏ ngay trong panel: Mã · Tên · Vật liệu (+ Mã NCC · Giá khi Thông tin / lưu mới), Hủy · **Lưu**.

## Cách vẽ (lệnh `TPA_CEILING_MOLDING`)

`Điểm đầu (theo mặt tường) [N Từ nét/P Phòng/C Mặt cắt/F Lật]:`

- **Bấm điểm** như PLINE dọc mặt tường (đường tường = đường bấm; chỉ nằm phía nhớ lần trước): `Điểm tiếp [F Lật/U Lùi]`, Enter / Space xong, Esc dừng (giữ đoạn đã bấm như PLINE).
- **N Từ nét**: chọn Line / Polyline / Arc làm mặt tường. Nét kín → chỉ nằm TRONG; nét hở → hiện chỉ tạm, `Phía chỉ [F Lật]` rồi Enter.
- **P Phòng**: bấm trong phòng → chỉ quanh mặt trong tường, KHÔNG cắt cửa: phòng TP-Arch → tường tool quanh điểm bấm (chưa cần tag) → vùng kín nét CAD, đã khép ô cửa (spec rooms.md
  "Phòng trên nét CAD"). Bấm tiếp phòng khác, Enter xong.
- **C Mặt cắt · D Mặt đứng** (25/12, spec `ui/draw-any-view.md` mục 10): bấm một lần giữa phòng là xong cả dải giữa hai mặt tường; bấm sát tường thì bắt đầu từ góc đó rồi bấm tiếp (lượt 3). Tab đang chọn Cắt / Đứng thì
  lệnh vào thẳng hình đó.
- Gạt **Phòng** lúc vẽ (nhớ trên máy): chỉ vẽ trong phòng TP-Arch tự gắn phòng đó, cos = cos trần phòng (vùng giật cấp cộng phần nâng).
- **Chưa có tag phòng** (24/12, AGENTS mục 34): chỉ vẽ ở chế độ Phòng thì CHỜ (`awaitRoom`, bảng nhỏ ghi "chờ tag phòng"); đặt phòng quanh nó → tự gắn, lấy cos theo phòng, lên triển khai. Triển khai
  thẳng phòng chưa có tag cũng thấy chỉ đang chờ. Nằm theo biên phòng từ 75% chiều dài mới gắn. Xóa tag → chỉ của nó chờ lại; COPY chỉ sang phòng khác → về phòng đó. Gạt Tự do → thôi chờ.
- Tên phòng trên bảng nhỏ và cột Phòng của bảng thống kê đọc theo tag hiện tại (đổi tên / số phòng là đổi theo).
- Đổi ô trên panel trong lúc vẽ → hình tạm đổi NGAY (AGENTS mục 16), số nhớ cho lần sau (mục 22).

## Hình vẽ ra (polyline thường — cùng hướng Hốc tường, ADR-0032)

- **Mặt bằng**: MỘT polyline mép chỉ (hở / kín) mang dữ liệu `tpa.molding` + vân tay `molding` + dấu XData `TPA_CT` (handle, mã, vân hình, handle nét gân). Gân / đầu chỉ / nét vát góc
  = polyline riêng dấu `TPA_CT_NET`, gân nét mảnh 0,09. Layer dòng **"Phào"** (A_Phao) của ⚙ Tiêu chuẩn. Có nét LƯNG chỉ ở mặt tường (21/12 — ảnh "thiếu nét": chỉ vẽ ở chỗ trống vẫn kín hình; nét tường và chỉ là hai đối tượng khác nhau, như biên dạng cắt dán tường).
  Hình triển khai phòng (đã có nét tường) không vẽ nét lưng.
  Đầu hở: Vát = mép chỉ ngắn lại một bề Rộng, gân dài dần, nét vát 45° từ đầu mép tới đầu đường tường; Vuông = cắt thẳng.
- **Mặt cắt**: MỘT polyline kín biên dạng, đỉnh đầu = góc trần – tường.
- Hàng chỉ dài / ít: dữ liệu ghi cỡ (Rộng × Cao), cos, biên dạng (đủ đỉnh), phòng, Mã NCC, đơn giá.

## Bấm chọn (26/12, AGENTS mục 37)

- **Bấm vào BẤT KỲ nét nào = chọn cả dải**: mép, gân, nét lưng, nét góc; trên mặt cắt là nét đáy, biên dạng hai đầu, nét ngang, góc gấp. Bảng nhỏ của dải hiện ra. Delete, MOVE, COPY, đổi
  màu, đổi layer… làm trên cả dải như một món, không sót nét. Trong lệnh sửa nguyên món (ERASE, MOVE, COPY, ROTATE, MIRROR, SCALE, EXPLODE, CHPROP…) gõ trước rồi mới bấm cũng vậy.
- **Quét khung trúng mép chỉ** (nét ngoài cùng về phía phòng; mặt cắt: nét đáy) cũng lấy cả dải: quét ngang giữa dải rồi Delete thì nét góc, nét khép đầu nằm ngoài khung không bị sót lại.
  Trừ STRETCH: khung của nó chọn từng đỉnh.
- **Muốn đúng một nét**: quét khung trúng riêng nét gân đó; hoặc Shift + bấm để bỏ nét khác ra khỏi vùng chọn. Lệnh làm trên từng nét (TRIM, EXTEND, JOIN, OFFSET, FILLET, HATCH, PEDIT) bấm nét nào lấy
  đúng nét đó.
- **Tay nắm** chỉ hiện ở mép (mặt cắt: ở nét đáy) khi cả dải đang được chọn: tay nắm của gân nằm sát mép, kéo nhầm là chỉ kéo riêng nét ấy. Chọn riêng một nét thì nét đó có tay nắm của nó.
- Cách làm: nét còn lại của dải được thêm ngay trong lúc AutoCAD nhận lần bấm (`MoldingPicker`), không đặt lại vùng chọn → tường, cửa đang chọn cùng vẫn nhớ chỗ bấm (xóa đúng bức tường
  được bấm). Core `MoldingPickRules`.

## Sửa bằng lệnh AutoCAD (AGENTS mục 29, 37 — viết lại 26/12)

Hình sau lệnh giữ nguyên, số liệu đọc theo hình (Core `MoldingEditRules.Read`), các nét của dải nắn lại TẠI CHỖ (màu, layer, nét in người dùng đổi còn nguyên). Ctrl+Z một lần lùi cả thao tác.

| Người dùng làm | Kết quả |
|---|---|
| MOVE, ROTATE, MIRROR, SCALE cả dải | Mọi nét giữ đúng chỗ. Lật → số liệu đổi phía tường theo; phóng → Rộng × Cao theo tỷ lệ. Mặt cắt: dải nằm nghiêng, dựng đứng, lộn ngược đều được. |
| Cũng lệnh đó, chỉ trên mép (nét đáy) | Các nét khác đi theo mép. |
| Kéo grip, STRETCH | Dải dài ra, ngắn lại, gập góc theo; mặt cắt kéo xiên một đầu thì dải nghiêng theo. |
| Sửa hoặc xóa RIÊNG một nét | Nét ấy thành của người dùng, tool không vẽ lại nét đó nữa, kể cả khi dải dời hay đổi cỡ. Đổi biên dạng hoặc gạt [Gân \| Viền] thì vẽ lại đủ bộ gân. Mặt cắt: kéo góc gấp dọc theo dải = góc ấy ở chỗ mới. |
| TRIM, BREAK ngang cả dải | Hai dải riêng; đầu mới đúng chỗ người dùng cắt, thẳng hay chéo đều giữ (`cutStart` / `cutEnd`), tool chỉ thêm nét khép đầu. Mặt cắt: đầu mới là đầu cụt. |
| JOIN các dải nối đầu nhau | Một dải, đủ nét. Chọn cả dải (bấm, quét) hay chỉ chọn mép đều được: AutoCAD nối nhầm mép với nét đầu của chính dải ấy thì tool xếp lại theo đường cũ. Dải đang chọn mà không nối được với dải nào thì đứng yên. |
| COPY, dán | Bản chép là dải riêng (mã mới), nhận các nét chép theo; chép sang phòng khác → của phòng đó. Chép rồi xóa bản gốc (cắt, dán) → vẫn là dải cũ. Chép riêng một nét → nét thường. |
| Delete cả dải | Mất hết. Có chừa lại nét nào (Shift + bấm bỏ ra) thì nét đó ở lại, thành nét thường. OOPS đưa cả dải về đúng như trước. |
| EXPLODE, đóng block | Mọi nét ở lại đúng chỗ, thành nét thường. |
| Mặt cắt: bẻ gãy, uốn cong nét đáy | Không còn là dải chỉ: mọi nét ở lại thành nét thường, báo một dòng. |

- Bảng nhỏ (đổi ô = lệnh `_EDIT`, một bước UNDO): đổi biên dạng → cỡ theo biên dạng mới; đổi Cao / Rộng (🔒 giữ tỷ lệ); mặt bằng giữ đường tường, mặt cắt giữ góc + hướng. Đầu đang cắt chéo
  bằng tay thì cả hai ô [Vát | Vuông] đều tắt; bấm một ô = đặt lại cả hai đầu.
- Lấy lại nét đã xóa riêng: Ctrl+Z, hoặc gạt [Gân | Viền] hai lần.

## Thư viện biên dạng

- Biên dạng = các đỉnh (mm) của mặt cắt chỉ, gốc (0, 0) = góc trần – tường, x dọc trần, y xuống dọc tường; Rộng = x lớn nhất, Cao = y lớn nhất.
- Mẫu tool trong Core (`MoldingProfiles.BuiltIn`): CT1 Cổ điển PU 60×80 · CT2 Bậc thạch cao 40×60 · CT3 Ogee PU 80×100 · CT4 Vát thạch cao 50×50.
- Mẫu người dùng: mỗi mẫu một file JSON trong **TP Arch › Thư viện › Chỉ trần** (`TpaFolder.MoldingsFolder`, ADR-0031) — mang theo khi chép thư mục TP Arch.
- ⌖ lấy biên dạng: chọn polyline kín vẽ trên mặt cắt → bấm góc trần – tường (Enter = góc trên trái khung bao) → mã kế tiếp (CT5…) → khung Lưu biên dạng. Lưu xong dùng ngay
  (đang sửa chỉ → chỉ đó đổi sang; đang vẽ → vẽ tiếp bằng nó).
- Lật = đổi Cao ↔ Rộng (lật qua đường chéo góc). Chèn ra bản vẽ = polyline kín cỡ thật để sửa, rồi Lấy lại hình.

## Lượt 2 (code 21/12 — người dùng "làm tiếp" 6 việc còn lại)

- **Triển khai phòng (CT3)**: chỉ **Phòng** (mặt bằng, gắn phòng) tự vẽ trên bộ triển khai của phòng đó và **THAY "Phào"** dải chiều cao: phòng có chỉ → không vẽ phào (mặt cắt lẫn nét
  phào mặt bằng; nét phào không đọc ngược). Phòng không có chỉ → như cũ. Mặt bằng triển khai: mép + gân như mô hình, layer Phào, hiện cùng nét trần (mặt bằng trần luôn hiện; mặt bằng
  khác bật mắt "Nét trần"). Mặt cắt / mặt đứng: **biên dạng cắt** (polyline kín, nét cắt) ở chỗ đường cắt qua chỉ — tường xiên → bề rộng giãn theo góc (tối đa ×3); **nét thấy
  ngang** mỗi bậc nằm ngang của biên dạng + đáy chỉ trên mặt tường nhìn thấy phía trước đường cắt (tường xiên / gấp khúc chiếu lên; mép trần giật cấp = mỗi chỉ theo cos riêng). Ẩn
  cùng mắt **Phào** của hình. Nguồn nét `molding` + mã chỉ → bấm nét chỉ trên hình = mini panel của chỉ trong mô hình (sửa thẳng mô hình, mọi hình cập nhật). Core
  `DeployMoldingRules`, đầu vào `RoomDeployInput.Moldings`.
- **⌖ Nét trần trên mặt cắt**: bấm trong phòng (mặt bằng) HOẶC bấm nét trần trên mặt cắt triển khai (kể cả trong block mặt cắt) → gắn phòng của nét đó; cos = cao mặt dưới tấm trần
  được bấm so với sàn hoàn thiện của hình, làm tròn về cao trần gần nhất của phòng (trần chính / vùng giật cấp, lệch ≤ 50 mm — `MoldingRules.SnapCeilingElevation`).
- **Phím một chạm F** (bảng ⌨ Phím tắt, thao tác "Lật" chung với cửa / hốc): lật ngay khi đang rê (mặt bằng: phía chỉ; mặt cắt: trái / phải), không cần Enter. Tắt trong câu hỏi
  phía của N / P (vẫn gõ F). Lõi phím một chạm chuyển về lớp CAD (`OneTouchKeys`, `CursorNudge`) — tường / cửa / hốc dùng chung.
- **Thống kê (CT4)**: nút **Bảng chỉ trần** ở tab Thống kê (`TPA_CEILING_MOLDING_SCHEDULE`) — AutoCAD Table như bảng đồ: STT · Mã · Tên (· vật liệu) · Mã NCC · Cao×Rộng · Phòng ·
  Dài (m) · Đơn giá (đ/m) · Thành tiền + dòng TỔNG. Gộp dòng theo mã + cỡ + Mã NCC + đơn giá. **Dài đo theo mặt tường** (lưng chỉ — cạnh dài nhất, đúng lượng mua); chỉ biên dạng
  trên mặt cắt không tính. Chưa có đơn giá → ô trống. Vẽ / sửa / xóa / MOVE / COPY chỉ → bảng tự cập nhật.
  **Gõ Mã NCC, đơn giá thẳng vào bảng cũng được** (26/12): mọi chỉ của dòng đó nhận, thành tiền tự tính; chữ không phải số ("báo giá sau") thì chỉ bảng đó giữ. Bảng len cũng vậy.
- **Chọn nhiều chỉ**: quét chọn nhiều chỉ (hoặc nét gân của chúng) → MỘT panel "Chỉ trần · n chỉ"; ô hiện số của chỉ đầu, đổi ô / Lật / ⌖ Nét trần / Xóa = áp cho cả nhóm (một
  bước UNDO).

## Lượt 3 (người dùng chốt 21/12 qua demo, "oke bắt đầu code")

### Chỉ nhiều điểm trên mặt cắt (C Mặt cắt)

- Bấm **góc trần** → bấm các **góc gấp của tường** (điểm giữa) → **điểm cuối**, Enter xong. Một điểm + Enter = MỘT biên dạng cắt như trước.
- **Mọi điểm khóa ở cao độ điểm đầu** (người dùng chọn **B — giữ một cao độ**, 21/12; trần giật cấp = vẽ đoạn khác). Chỉ chạy theo trục X của bản vẽ.
- Trong lúc bấm: **F** lật biên dạng ở góc vừa bấm (chưa có góc → lật trái / phải như cũ; phím một chạm F vẫn dùng được), **C** đổi đầu đang kéo **cắt → thấy → cụt**, **U** lùi một
  điểm (lùi hết → bấm lại góc trần), Esc bỏ đoạn đang vẽ. Hình tạm nét đứt cam như mọi hình tạm.
- Hình ra (Core `MoldingRunRules.Build`):
  - hai đầu: **cắt** = biên dạng kín (nét cắt, theo layer) · **thấy** = viền ngoài biên dạng (bỏ cạnh dán trần + cạnh dán tường) · **cụt** = một nét đứng trần → đáy chỉ;
  - **nét thấy ngang** mỗi bậc nằm ngang của biên dạng, dừng ở biên dạng đầu chỉ (đầu cụt: chạy tới nét đứng);
  - mỗi **góc gấp** = **biên dạng THẤY đúng hình phào** (không phải nét thẳng — người dùng 21/12), mặc định "trụ lồi": góc lẻ quay về đoạn trước, góc chẵn về đoạn sau; F lật.
- **Polyline mang dữ liệu = nét thấy đáy chỉ** (kiểu `run`, dữ liệu `CeilingMolding.Run` — `MoldingRun`: gốc X / Y, góc nghiêng `turn` (26/12), các trạm theo trục của dải, mặt từng góc
  gấp, kiểu hai đầu; trường mới không bắt buộc, dữ liệu cũ đọc như trước, `schemaVersion` giữ 1). Sửa bằng lệnh AutoCAD: bảng ở mục "Sửa bằng lệnh AutoCAD". Kéo một đầu thì góc gấp giữa
  đứng yên (góc tường không đổi chỗ); đầu vượt qua góc gấp nào thì góc ấy mất.
- Mini panel khi chọn chỉ nhiều điểm: **hình của dải**, bấm nửa trái / nửa phải để đổi đầu đó Cắt → Thấy → Cụt (25/12, AI tự chốt; trước là hai ô chữ "Đầu"), nằm ở chỗ [Vát | Vuông]; ⇄ Lật = đổi mọi góc gấp (trụ lồi ↔ hốc lõm). Không vào bảng chỉ trần (như biên dạng
  mặt cắt).

### Chỉ che nét thấy cạnh tường ("phào phải che được nét thấy của cạnh tường")

- Vùng che = giữa hai đầu chỉ (không tính đúng hai đầu — mặt tường cắt), từ trần xuống đáy chỉ. Nét thấy có một đầu trong vùng che và đi xuống ra dưới đáy chỉ → đầu đó dừng ở đáy chỉ
  (Core `MoldingRunRules.TrimEnd`). Nét nằm ngang / ngoài vùng / cao hơn trần không đụng.
- **Hình tool vẽ (bộ triển khai phòng)**: mặt cắt / mặt đứng tự cắt nét thấy sau chỉ Phòng mỗi lần vẽ lại (`DeployMoldingRules.HideBehind`).
- **Nét CAD thường của người dùng** (Line / polyline hở, không phải nét tool, layer không khóa / tắt): chỉ nhiều điểm cắt và **TỰ NHỚ** toạ độ gốc trong dấu của chỉ ("t:" trong XData
  `TPA_CT`). **Xóa chỉ → nét tự trở lại** (người dùng 21/12); sửa chỉ (Cao, dời, kéo dài…) → trả lại rồi cắt lại theo chỗ mới; cùng một bước Ctrl+Z. Người dùng đã tự sửa đầu nét đó
  → GIỮ như người dùng sửa, báo một dòng "Giữ n nét bạn đã tự sửa sau chỉ". Nét tool (khung, tường triển khai…) không đụng — tự vẽ lại theo dữ liệu.
- Dời, xoay, lật, phóng, chép CẢ hình cắt (dải chỉ cùng nét tường phía sau) → nét tường vẫn bị che ở chỗ mới, tool nhớ chỗ mới: xóa dải (kể cả bản chép) thì nét ấy hiện lại đủ dài
  (26/12). OOPS đưa dải về → che lại. Dải đứng yên (OOPS, sửa riêng một nét phụ, đổi màu) thì chỉ che lại đúng những nét đang nhớ, không che thêm nét người dùng vẽ sau.

### Cung tròn mịn (mặt bằng + biên dạng)

- Tường / nét người dùng có cung (polyline bulge, Arc): mép chỉ + gân là **cung đồng tâm thật** (polyline có bulge), không gãy dây cung 10° như trước; **nét vát góc chỉ ở góc THẬT**
  (không nét bán kính ở điểm dây cung). Cách làm: đọc cung chia rất mịn (võng ≤ 0,02 mm — `MoldingRules.Dense`), dời mép / gân, ghi ra nhận lại cung (`MoldingRules.Smooth`, sai số
  0,08 mm); góc thật = đỉnh còn lại sau khi nhận cung mà tiếp tuyến hai bên lệch (`MoldingRules.Corners`).
- Biên dạng có bán kính (kể cả biên dạng người dùng lấy từ polyline có cung) giữ là cung: biên dạng cắt / thấy, "Chèn ra bản vẽ" vẽ bằng cung. Mẫu tool **CT1 = cung tròn R42** thật
  (trước là elip), CT3 mịn hơn.

### Mini panel + thư viện (demo "demo-thu-vien-chi-v2", 304 px — người dùng duyệt 21/12)

- Đầu bảng "Chỉ trần CT1 · Cổ điển", dòng dưới "PU · 80×60 · Mẫu tool" (+ phòng). Hàng [Tự do | Phòng] … [Vát | Vuông]. Hàng **5 ô dùng gần đây** có mã dưới hình; ô đang dùng viền
  + nét cam. Cao / Rộng / 🔒 / Cos. Màu: KHÔNG vàng; hình thu nhỏ xám trung tính, đang dùng = cam nhấn.
- **▸ THƯ VIỆN gộp TRONG panel** (như Nâng cao, nhớ đóng / mở — không mở bảng bên cạnh làm hết chỗ vẽ): ô tìm (mã, tên, vật liệu, mã NCC, không phân biệt dấu) + ô **Bộ** (Tất cả bộ ·
  Mẫu tool 🔒 · Của tôi · các bộ khác · ＋ Bộ mới…); **bộ = thư mục con** của TP Arch › Thư viện › Chỉ trần (file ngay trong thư mục = "Của tôi"); chip **★ Hay dùng · PU · Thạch
  cao · Gỗ** (bật một chip, bấm lại tắt — không có chip "Tất cả"); lưới 5 cột, ô đầu **＋ Từ bản vẽ** (viền đứt cam); **bấm ô = dùng ngay**.
- Thông tin biên dạng ĐANG DÙNG dưới lưới: mã + cỡ + bộ (mẫu tool: "chỉ xem"), ô **Tên** / **V.liệu** đổi là lưu (mẫu tool khóa); nút ☆/★ hay dùng (nhớ trên máy, mẫu tool cũng
  đánh dấu được) · ⧉ Nhân bản vào "Của tôi" (dùng ngay bản sao, sửa được) · ⤓ Chèn ra bản vẽ · ⟲ Lấy lại hình · 🗑 Xóa (mẫu tool khóa; chỉ đã vẽ giữ nguyên bản chép) · 📁 mở thư mục.
- **＋ Từ bản vẽ**: chọn polyline kín → bấm góc trần – tường (Enter = góc trên trái) → TỰ LƯU vào "Của tôi" mã kế tiếp, dùng ngay (đang sửa → chỉ đó đổi; đang vẽ → vẽ tiếp), đặt tên ở
  ô Tên. (Không tự đưa con trỏ vào ô Tên: panel không lấy phím của AutoCAD lúc đang vẽ — quy tắc 27.)
- Đổi Tên / V.liệu chỉ đổi THƯ VIỆN; chỉ đã vẽ giữ bản chép biên dạng của nó (bản vẽ không phụ thuộc thư viện).
- ▸ NÂNG CAO giữ [Gân | Viền] + Mã NCC + Giá. Bỏ menu chuột phải trên ô hình.

## Lượt 4 (21/12, ảnh thử "fix thiếu nét" + "phải ghi nhớ các thiết lập trước đó")

- Mặt bằng: thêm nét lưng chỉ ở mặt tường (`MoldingRules.PlanLines(…, back: true)`), nét vát góc / đầu chỉ chạm đúng nét lưng.
- Mặt cắt nhiều điểm: thêm nét đỉnh dán trần giữa hai đầu chỉ (dừng ở biên dạng đầu cắt / thấy, chạy tới nét đứng ở đầu cụt).
- Lệnh vẽ NHỚ cách vẽ lần trước (`interior.molding.mode`: mặt bằng / N Từ nét / P Phòng / C Mặt cắt) — gọi lại lệnh vào thẳng cách đó; lời nhắc đầu mỗi cách có
  từ khóa đổi `[M Mặt bằng/N Từ nét/P Phòng/C Mặt cắt]` (trừ cách đang dùng), Enter / Esc ở lời nhắc đầu = xong lệnh. Từ nét / Phòng giờ lặp (chọn nét / bấm phòng tiếp).
  Đầu chỉ chọn bằng phím C (cắt / thấy / cụt) cũng nhớ (`interior.molding.runEnd`). Quy luật đưa vào AGENTS mục 22.

## Còn để sau

- Ô giá trị khác nhau giữa các chỉ trong nhóm chưa hiện "—" (hiện số của chỉ đầu).
- Chỉ nhiều điểm vẽ trên hình triển khai của tool không cắt nét của hình đó (hình tự vẽ lại theo dữ liệu); góc gấp trên mặt cắt triển khai phòng chưa vẽ biên dạng thấy.
- LÚC VẼ, chỉ nhiều điểm chỉ chạy ngang theo trục X của bản vẽ (mặt cắt xoay trong UCS chưa hỗ trợ); vẽ xong thì xoay được tùy ý.
- Cắt CHÉO dải chỉ trên mặt cắt: tool đọc là cắt đứng ở nét đáy, các nét ngang nắn về đó.
