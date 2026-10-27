# ADR-0012: Mỗi trục lưới là một block riêng, có thuộc tính

Trạng thái: Đã chốt (2026-10-27). Người dùng chọn "Tách đủ" sau ảnh EATTEDIT của block lưới `TPA_LUOI_…`, trong đó mọi bóng trục chung một hộp thoại.
Bổ sung ADR-0011 (I7c), không thay thế.

## Bối cảnh

Từ I7c, một chỗ đặt lưới là MỘT block `TPA_LUOI_<băm>`. Block này chứa nét mọi trục cùng mọi bóng tên, mỗi bóng là một thuộc tính (`TRUC_D1`,
`TRUC_D1_2`…). Đối tác không có TP-Arch gặp hai vấn đề:

- Sửa tên một trục phải tìm đúng dòng trong danh sách dài.
- Không thể dời, xóa hay chép MỘT trục. MOVE / ERASE / COPY tác động lên cả lưới.

## Quyết định

- **Mỗi trục của mỗi chỗ đặt lưới là một block reference riêng** trong Model: block có tên `TPA_TRUC_<tên trục>_<8 hex băm mã>`.
  - Block chứa nét trục (line / arc / circle), đường gãy của bóng bị đẩy, và vòng bóng.
  - Tên trục là thuộc tính HIỆN: `TEN` ở bóng đầu trục, `TEN_2` ở bóng cuối trục. Lời nhắc là "Tên trục" / "Tên trục (đầu kia)".
  - Điểm chèn đặt ở đầu trục, góc 0.
  - Envelope `tpa.gridaxis` gồm mã chỗ đặt lưới + mã trục. Vân tay kind `gridaxis`, mã BIM `<mã lưới>/<mã trục>`.
- **Block lưới `TPA_LUOI_…` vẫn giữ, làm "neo" chỗ đặt.** Mọi tham chiếu `gridHandle` (khung mặt bằng, bộ dim / tag, kịch bản) không đổi.
  - Neo giữ dữ liệu `PlacedGrid` (lưới + gốc + góc) và danh sách handle của các trục (`axisRefs`).
  - Neo KHÔNG còn nét, nên không bấm chọn được. Neo vẫn nằm trên layer tim tường.
- **Lưới chung vẫn là nguồn chuẩn** (quy tắc 5). Sửa của đối tác / lệnh AutoCAD trên block trục được đọc lại thành sửa lưới chung. Mọi chỗ đặt
  vẽ lại, cấu kiện gắn lưới đi theo (G6). Cách đọc:
  - sửa `TEN` / `TEN_2` → đổi tên trục;
  - MOVE một trục → như kéo grip thân trục: đổi khoảng / bước góc / bán kính, trục sau đi theo;
  - MOVE MỌI trục của một chỗ đặt cùng một phép dời / xoay → dời / xoay chỗ đặt lưới đó;
  - ERASE một trục → xóa trục khỏi lưới chung; ERASE mọi trục của chỗ đặt → bỏ chỗ đặt đó;
  - COPY một trục → thêm trục song song (trục phụ) cách trục gốc đúng khoảng chép;
  - COPY mọi trục cùng lúc → chỗ đặt lưới mới;
  - xoay riêng một trục, lật, co giãn → không nhận, trả về như cũ và báo.
- Bản vẽ cũ (block lưới có nét + `TRUC_D…`) tự chuyển ở lần vẽ lại lưới tiếp theo. Sửa bóng cũ chưa quét vẫn được giữ, như I7c.

## Hệ quả

- Đối tác bấm đúp bóng thì chỉ thấy tên của đúng trục đó. MOVE / ERASE / COPY từng trục đều có nghĩa BIM.
- Số block reference tăng: mỗi trục × mỗi chỗ đặt. Mỗi trục có block định nghĩa riêng; PURGE dọn được block không dùng.
- Chọn lưới, grip trục, Áp tường lên lưới, kịch bản chép lưới: đọc block trục → neo.
- Dời cả lưới bằng MOVE phải chọn mọi trục, nên chọn cửa sổ là đủ. Chỉ chọn một phần trục và dời cùng phép thì là đổi khoảng của các trục đó.
