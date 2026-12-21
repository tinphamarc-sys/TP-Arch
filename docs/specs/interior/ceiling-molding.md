# Chỉ trần — spec (demo 5 lượt, người dùng chốt 20/12)

Trạng thái: **Đã code lượt 1 (21/12, chưa thử trong AutoCAD)** · Chặng: CT1–CT4 (`docs/plan.md`) · Nút: **Chỉ trần** (tab Vẽ, nhóm Trần, cạnh Khe LED)
· Lệnh: `TPA_CEILING_MOLDING` (vẽ), `TPA_CEILING_MOLDING_EDIT` (mini panel), `_PICK` (⌖ lấy biên dạng), `_BIND` (⌖ Nét trần), `_INSERT` (chèn biên dạng ra bản vẽ),
`_SYNC_AUTO` (đồng bộ sau lệnh AutoCAD) · Demo đã duyệt: `docs/reference/chi-tran/demo-chi-tran.html`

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
| 6 | Chuột phải biên dạng | **Dùng · Mặc định · Đổi tên · Thông tin · Lấy lại hình · Lật · Chèn ra bản vẽ · Nhân bản · Xóa**. Biên dạng của tool (CT1–CT4) chỉ Dùng / Mặc định / Thông tin / Chèn / Nhân bản. |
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
- **P Phòng**: bấm trong phòng → chỉ quanh mặt trong tường (phòng TP-Arch; không có thì vùng kín nét CAD như BOUNDARY), KHÔNG cắt cửa. Bấm tiếp phòng khác, Enter xong.
- **C Mặt cắt**: con trỏ = góc trần – tường; F lật trái / phải; mỗi lần bấm đặt một biên dạng; Enter về lời nhắc chính.
- Gạt **Phòng** lúc vẽ (nhớ trên máy): chỉ vẽ trong phòng TP-Arch tự gắn phòng đó, cos = cos trần phòng (vùng giật cấp cộng phần nâng).
- Đổi ô trên panel trong lúc vẽ → hình tạm đổi NGAY (AGENTS mục 16), số nhớ cho lần sau (mục 22).

## Hình vẽ ra (polyline thường — cùng hướng Hốc tường, ADR-0032)

- **Mặt bằng**: MỘT polyline mép chỉ (hở / kín) mang dữ liệu `tpa.molding` + vân tay `molding` + dấu XData `TPA_CT` (handle, mã, vân hình, handle nét gân). Gân / đầu chỉ / nét vát góc
  = polyline riêng dấu `TPA_CT_NET`, gân nét mảnh 0,09. Layer dòng **"Phào"** (A_Phao) của ⚙ Tiêu chuẩn. Không vẽ nét ở mặt tường (đã có nét tường — không nét trùng).
  Đầu hở: Vát = mép chỉ ngắn lại một bề Rộng, gân dài dần, nét vát 45° từ đầu mép tới đầu đường tường; Vuông = cắt thẳng.
- **Mặt cắt**: MỘT polyline kín biên dạng, đỉnh đầu = góc trần – tường.
- Hàng chỉ dài / ít: dữ liệu ghi cỡ (Rộng × Cao), cos, biên dạng (đủ đỉnh), phòng, Mã NCC, đơn giá.

## Sửa tự do (AGENTS mục 29)

- Bấm polyline chỉ HOẶC một nét gân → mini panel của chỉ đó. Đổi ô = lệnh `_EDIT` (một bước UNDO): đổi biên dạng → cỡ theo biên dạng mới; đổi Cao / Rộng (🔒 giữ tỷ lệ);
  mặt bằng giữ nguyên đường tường, vẽ lại mép + gân; mặt cắt giữ góc + hướng (kể cả đã xoay / soi gương / SCALE).
- MOVE / ROTATE / MIRROR / SCALE / grip / STRETCH polyline chỉ → sau lệnh tool vẽ lại gân theo hình mới (mặt cắt bị SCALE → cỡ trong dữ liệu theo). COPY → bản chép là chỉ riêng
  (mã mới); nét gân chép theo bị bỏ, bản chép có nét riêng (không nét trùng). ERASE polyline chỉ → xóa gân. Ctrl+Z một lần lùi cả thao tác (`EditSync`).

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
- **Chọn nhiều chỉ**: quét chọn nhiều chỉ (hoặc nét gân của chúng) → MỘT panel "Chỉ trần · n chỉ"; ô hiện số của chỉ đầu, đổi ô / Lật / ⌖ Nét trần / Xóa = áp cho cả nhóm (một
  bước UNDO).

## Còn để sau

- Ô giá trị khác nhau giữa các chỉ trong nhóm chưa hiện "—" (hiện số của chỉ đầu).
