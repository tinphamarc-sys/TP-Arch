# ADR-0022: Mặt bằng gốc = block nhóm có tên; trích đoạn = bản chèn của chính block đó (XCLIP)

Trạng thái: Đề xuất (2026-11-11, người dùng chốt 7 câu — chờ duyệt kế hoạch B1–B7). Spec `docs/specs/project/room-deploy.md` mục "Workflow v3 — block gốc".
Thay một phần ADR-0016 (mặt bằng trong bộ triển khai không còn là nét rời sinh lại) và nới nguyên tắc 2 của ADR-0011 (tường / cửa / trục / đồ của tầng đã đóng block
nằm TRONG block nhóm, không còn ở cấp ngoài cùng của Model).

## Bối cảnh

Người dùng (11/11) mô tả cách tự làm triển khai khi không có tool: mặt bằng gốc gom tường + cửa + trục + cột thành MỘT block nhóm (gốc tại giao 2 trục đầu, vd. 1-A),
vật dụng thành block khác; mỗi trích đoạn chèn lại block đó, cắt theo đường bao nét đứt, xếp vào khung tên, dim + ghi chú. Người không có tool chỉ cần mở block sửa một
lần → mọi trích đoạn chứa block đổi theo. Muốn file tool tạo ra theo đúng quy trình đó. Hiện tại (ADR-0016) mặt bằng phòng là nét rời tool sinh lại — đối tác sửa
một chỗ không lan sang hình khác, và nhiều bản chép làm file nặng.

## Quyết định (người dùng chốt từng câu 11/11)

1. **Gốc là block**: mặt bằng gốc trên Model là bản chèn của block nhóm; MỌI trích đoạn là bản chèn của CHÍNH định nghĩa đó (một định nghĩa duy nhất / nhóm).
2. **Sửa bằng tool = mở block tại chỗ** (REFEDIT của AutoCAD): mọi công cụ tool dùng như hiện nay trên các đối tượng đang mở; Lưu → định nghĩa đổi → mọi trích đoạn đổi.
3. **Mỗi tầng 3 block**: Tường (tường, cửa, cột, dầm, sàn), Hệ trục (lưới trục), Vật dụng (đồ nội thất). Chú thích (dim, tag phòng, cos, ký hiệu hướng nhìn / trích đoạn,
   bóng trục ở mép trích đoạn) ở NGOÀI block — mỗi bản vẽ tự có theo tỷ lệ của nó.
4. **Tên block theo mẫu chỉnh được** (⚙ Tiêu chuẩn › Đặt tên), mặc định `{DA}-{VITRI}-{NHOM}`: KIMTON-MBT1-TUONG, KIMTON-MBT1-TRUC, KIMTON-MBT1-VATDUNG; `{DA}` = ô mới
   "Mã dự án" (tab Dự án; trống → rút từ tên dự án, không dấu, hoa).
5. **Trích đoạn = XCLIP theo đường bao nét đứt**; từ mặt ngoài tường ra: đường bao (cách chỉnh được ở mini panel nét đứt hiện có, mặc định 1d) → lớp dim 1 (+1d) → mỗi lớp
   dim +1d → bóng trục (+1d); d = dimspace theo tỷ lệ.
6. **Tỷ lệ + khổ giấy tool tự chọn** theo trích đoạn (ưu tiên mặt bằng và mặt cắt / mặt đứng của phòng cùng tỷ lệ); bấm khung tên → mini panel đổi khổ / tỷ lệ riêng
   từng bản vẽ.
7. **Mặt cắt / mặt đứng cũng là block nhóm** (vd. KIMTON-MCA-P1-TUONG, -VATDUNG), tool dựng từ mô hình; block bị sửa tay → không ghi đè, báo.
8. **Đóng block tự động khi Triển khai phòng lần đầu trên một tầng** (có nút "Đóng block tầng" làm trước); lệnh tool trên tầng đã đóng → tool tự mở block tại chỗ, thanh
   nhỏ "Đang sửa KIMTON-MBT1-TUONG · ✓ Lưu".

## Kiểm chứng kỹ thuật (AutoCAD 2021 thử, 11/11)

- `-REFEDIT` một block 25 đối tượng tường (nét tim + vùng + hatch có XData): lúc mở, đối tượng được CHÉP ra Model với **handle mới**; MOVE một vùng rồi `REFCLOSE` Lưu
  → định nghĩa giữ **nguyên handle gốc** (AutoCAD ánh xạ ngược). ⇒ Quan hệ lưu bằng handle (cửa ↔ tường `OpeningRefs`, trục ↔ lưới, nguồn bộ triển khai) đúng sau khi
  đóng; TRONG lúc mở tool phải tra theo mã BIM (envelope `id` / `openingId`) — mỗi phiên mở dựng bảng mã BIM → handle tạm.
- Đóng block bằng .NET dùng `BlockTableRecord.AssumeOwnershipOf` (chuyển đối tượng giữ nguyên handle) — KHÔNG dùng `-BLOCK` (chép, đổi handle).
- B3 (11/11): tool KHÔNG dùng REFEDIT để sửa (handle tạm khác trong lúc mở). "Mở để sửa" = `AssumeOwnershipOf` nội dung về Model (giữ handle) + bản chụp hình cũ
  `<tên>$TAM` cho trích đoạn; "Lưu" = đóng lại theo quy tắc chọn của Đóng block tầng. Đối tác không có tool vẫn dùng REFEDIT / BEDIT của AutoCAD. (`LongTransactionManager`
  có `CheckOut` / `ActiveIdMap` / `OriginObject` nếu sau này cần theo dõi REFEDIT.)

## Hệ quả

- Đối tác không có tool: mở block (REFEDIT / BEDIT) sửa một lần → mọi trích đoạn đổi; file nhẹ (một định nghĩa).
- Mọi bộ đọc mô hình đang quét Model cấp ngoài cùng (thống kê, mặt cắt, 3D, triển khai, nối tường, vân tay / đối tác, nhận nuôi) phải đọc cả nội dung block nhóm
  (biến đổi theo bản chèn GỐC của tầng). Đây là phần việc lớn nhất (B2).
- Grip / mini panel / F1… chỉ dùng khi block đang mở (chốt câu 2); sửa xuyên block để sau nếu người dùng cần.
- Bộ triển khai cũ (ADR-0016, nét rời) tự chuyển sang bản chèn + XCLIP ở lần ⟳ đầu sau khi tầng đã đóng block.

## Ghi chú B4 (12/11)

- Mặt bằng triển khai = bản chèn block nhóm cấp ngoài cùng ở Model + XCLIP. Bộ lọc `SpatialFilter` tạo mới cho bản chèn mới trong cùng giao dịch không có hiệu lực trong
  phiên (dữ liệu DXF đúng; bản COPY thì cắt) → XCLIP rồi `DeepCloneObjects` một bản, xóa bản gốc (`DetailRenderer.CloneClipped`). Gán `Definition` sau khi bộ lọc vào
  bản vẽ cũng cắt (AutoCAD tự ghi ma trận ngược của bản chèn, đường cắt khi đó theo toạ độ không gian chứa) nhưng làm AutoCAD 2021 sập thất thường — không dùng.
- Đơn vị `BlockTableRecord.Units` của block nhóm = `Insunits` của bản vẽ.

## Ghi chú B5 (16/11)

- Mặt cắt phòng = block nhóm KHÁC LOẠI (`viewKind = section`): nội dung là HÌNH (toạ độ hình − gốc trục × cos sàn), không phải mô hình → `GroupBlockSpaces.Read` /
  bộ đọc mô hình bỏ qua. Sửa tay được phát hiện bằng băm vân tay nội dung; đọc ngược qua nét đo có khóa "&lt;đích&gt;@&lt;giá trị lúc vẽ&gt;"; hai chiều qua `TPA_DEPLOY_MATCH`.
- AutoCAD đưa mọi đối tượng tạo trong phiên REFEDIT vào block đang sửa → lệnh tool tạo nét chú thích phải hoãn khi `REFEDITNAME` ≠ "" / `BLOCKEDITOR` = 1
  (`EditSync.DeferDuringBlockEdit`).
- `BlockTableRecord.GetBlockReferenceIds` bỏ sót bản chèn tạo trong cùng giao dịch → xác định block còn dùng bằng cách quét bản chèn.
- **Bổ sung 07/12 (V7c)**: thêm loại block nhóm **"đối tác"** (`GroupBlockGroups.Partner`) — block mặt bằng của đối tác mở tại chỗ để chuẩn hóa: dùng chung `GroupBlockSpaces`
  (Open / bản chụp `$TAM` / đọc xuyên block) nhưng KHÔNG tầng, KHÔNG lưới, giữ tên block của đối tác, đứng ngoài mọi việc theo tầng (`GroupBlockPacker.Levels`). Đóng lại
  bằng `GroupBlockSpaces.Return` (đối tượng cũ + đối tượng sinh trong phiên nằm trong vùng — Core `PartnerBlockRules.Joins`). Spec `project/normalize.md` mục 4.

## Ghi chú 25/12 — sửa khối đang đóng bằng lệnh AutoCAD (AGENTS mục 29, 37)

- Khối Hệ trục dời / xoay / lật / phóng: phép của bản chèn gốc được chuyển vào nội dung (`GridBlockContent.Transform`), bản chèn về tư thế thẳng tại nút 1-A mới — màn hình không đổi, định nghĩa
  vẫn giữ toạ độ thật như câu chốt 11/11. Bản chèn khác của cùng khối (trích đoạn, triển khai) được bù ngược nên đứng yên.
- "Còn là mô hình" = bản chèn gốc còn trên bản vẽ (`GroupBlockSpaces.Standing`). Người dùng xóa khối → nội dung thôi được đọc; bản người dùng chép ra chỉ là hình, tới khi bản gốc không còn mà bản
  chép bị sửa thì nó thành bản gốc (`GroupBlockInserts.Heir`).
- EXPLODE khối → các món ở Model là lưới thật (giữ mã BIM); định nghĩa cũ thành block thường; mặt bằng đó coi như người dùng tự tách khối (Triển khai phòng không tự đóng lại).
- Khối TUONG / VATDUNG: ghi chú 26/12 dưới đây.

## Ghi chú 26/12 — khối Tường, khối Vật dụng đang đóng (AGENTS mục 29, 37)

- Cùng cách với khối Hệ trục: phép của bản chèn gốc chuyển vào nội dung (`GroupBlockContent.Transform`), bản chèn về tư thế thẳng, gốc block đi theo nội dung (`GroupBlockInserts.Rebase`) → màn hình
  không đổi; trích đoạn, bộ triển khai chèn cùng định nghĩa vẫn vẽ đúng phòng. Mở khối rồi đóng lại: điểm chèn lại về nút 1-A.
- Chạy TRƯỚC mọi bộ đồng bộ khác (`TPA_GROUP_MOVE_AUTO`, `EditSync.RegisterFirst`) rồi đưa các món vừa đổi chỗ vào phạm vi: tường, cột, phòng, đồ đọc y như khi người dùng dời các món rời. Một lần Ctrl+Z.
- Dời riêng khối Tường thì lưới, đồ đứng yên: người dùng chọn cái gì thì cái đó đi (cùng tinh thần câu chốt 26/11 "dời lưới thì tường đứng yên").
- EXPLODE: món tách ra mang handle mới → mọi quan hệ ghi bằng handle (cửa ↔ tường, nét gộp, dim, bộ triển khai) đổi theo (Core `HandleMap`, Cad `HandleLinks.Follow`): món ở Model LÀ tường, cửa cũ, không
  phải bản chép.
- Xóa khối: tường, cửa trong đó thôi được đếm (`GroupBlockSpaces.IsLive`), bảng thống kê cập nhật ngay; OOPS thì đếm lại.
- Phóng hai chiều khác nhau: giữ hình, số liệu trong khối giữ như cũ, báo một dòng.
- Khối tường của mặt cắt phòng (`…-MCA-…`) là hình của bộ triển khai, không phải mặt bằng tầng: vẫn như trước.
