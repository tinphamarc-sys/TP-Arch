# Quản lý mã cửa (14/12)

Trạng thái: **đã viết code, chờ người dùng thử** (F 1726–1737).

## Lời người dùng

"tạo nút bên cạch nút đặt cửa với chức năng là mở ra danh sánh quản lí các mã cửa đang được sử dụng, với đầy đủ các chức năng, thông tin của toàn bộ mã cửa, đặc biệt là biết cửa nào
đang sử dụng với số lượng bao nhiêu, có thể xóa,đổi tên,... được mã cửa đang sử dụng, xóa được cửa đang không dùng trong bảng vẽ"

## Các lựa chọn đã chốt (hỏi từng câu)

1. **Bảng nào** → "Nâng cấp bảng cũ": bảng Kiểu cửa (`TPA_DOORTYPES`, spec `door-types.md`) thành bảng **Mã cửa**. Nút mới "Mã cửa" trên tab Vẽ › Cửa (ngay sau
   Đặt cửa) và ⚙ trên mini panel cửa mở CÙNG một bảng. Ngoại lệ có chủ ý của AGENTS mục 32 ("kiểu / bảng chỉ ở panel") — người dùng yêu cầu nút trên tab.
2. **Đếm** → "Chia cột theo nguồn": File (cửa trên tường + cửa kéo ra ở Model) · Block (cửa trong block, nhân số bản chèn) · Xref (cửa cùng mã trong các bản chèn xref) · Tổng.
   Hình mặt đứng / mặt cắt kéo ra và hình triển khai / trích đoạn KHÔNG tính.
3. **Xóa mã đang dùng** → "Hỏi: chuyển mã / xóa cửa": bấm xóa → dòng hỏi trong bảng: [Chuyển sang mã … ▾] (cửa giữ chỗ, đổi theo mã mới) hoặc [Xóa n cửa] (ô tường khép lại).
4. **Thao tác thêm** → "Nhân bản mã", "Dọn mã không dùng" (không chọn: chọn trên bản vẽ, gộp mã).
5. **Bố cục** → "Danh sách + khung chi tiết": trái danh sách gọn (hình nhỏ, mã, cỡ, tổng; mã không dùng chữ mờ); phải mã đang chọn (3 ô mẫu, ô sửa, số lượng từng nguồn).
   Bảng giữa màn hình: Lưu mới áp, MỘT bước UNDO.

## Hệ quả (AI tự quyết)

- Đếm (Core `DoorCodeRules.Tally`): cửa khớp kiểu theo mã kiểu (`TypeId`), không có thì theo tên mã. Block: cửa trong định nghĩa × số bản chèn (bản chèn trong block vô danh —
  hình chép của tool — không tính; block lồng nhân dồn). Định nghĩa chưa chèn vẫn ghi "có trong định nghĩa" (`Defined`) để Dọn không xóa mất kiểu của nó. Cửa trong xref theo
  từng bản chèn xref.
- Mã chỉ có trong xref (file tổng chưa có kiểu) hiện cuối danh sách, chỉ xem (sửa ở panel cửa xref).
- Đổi tên mã = đổi `Code` → mọi cửa cùng kiểu (file, block) đổi tên; tag cửa tự theo; bảng thống kê vẽ lại; xref dùng kiểu đó → ghi chờ "Cập nhật xref" (nối mã hai chiều).
  Trùng mã đã có → báo lỗi (không gộp).
- Xóa: mã chỉ có cửa trong xref → xóa thẳng (cửa xref giữ mã của file xref). Mã có cửa trong file / block → dòng hỏi. Chuyển sang mã đã bị xóa tiếp → đi theo chuỗi tới mã cuối
  (Core `DoorCodeRules.Resolve`). Hình mặt đứng / mặt cắt kéo ra của mã: chuyển → theo mã mới; xóa → xóa luôn.
- Dọn (icon chổi): bỏ mọi mã Tổng 0 và không có trong định nghĩa block nào (luôn giữ ít nhất 1 mã), Lưu → xóa thêm block cửa (`…_CUA_…`) không còn bản chèn nào.
- Sửa nhanh trong bảng: Mã, Mô tả, Rộng × Cao, Bậu; "Thông số cửa…" cho loại / ký hiệu / model. Mẫu 3 mặt chỉ xem (sửa / quét ở mini panel cửa).
- Ô tìm theo mã / mô tả.
- Nơi đếm: cửa ở Model / layout / block nhóm tầng của tool (mặt bằng đã đóng block tầng) = File; block thường (kể cả block người dùng đã biến thành block động — bản chèn `*U`)
  = Block. Mã đích của "Chuyển" bị bỏ sau đó → đi theo chuỗi; không còn mã đích → cửa giữ mã cũ + cảnh báo.
- Lỗi theo ô (FieldError): Mã trống / trùng (không phân biệt hoa thường), Rộng / Cao ≤ 0, Bậu âm, chữ không phải số → viền đỏ + câu ngắn; Lưu bị chặn, chân bảng báo mã lỗi.
- Lưu: một lệnh — ghi kiểu, chuyển / xóa cửa, cập nhật cửa của mã đổi, vẽ lại bảng thống kê, RỒI mới dọn block (không dọn nhầm block bảng vừa dùng). Ctrl+Z một lần lùi cả.

## Giới hạn

- Cửa Riêng (không theo kiểu) có cùng tên mã được đếm vào mã đó nhưng không bị chuyển / xóa theo mã.
- Cửa xref không bị xóa / chuyển từ file tổng (thuộc file xref).
- Cửa trong block người dùng đã biến thành block động: đếm theo mọi bản chèn `*U`, nhưng chuyển / xóa chỉ sửa định nghĩa gốc (như các lệnh sửa kiểu cửa khác).

## Đã kiểm (AI, AutoCAD 2021 riêng, 14/12)

Bản vẽ thử: 2 tường + 2 cửa D1 đóng block chèn 2 lần, tường Model có D2 + D1, 2 cửa D1 kéo ra từ xref + 1 hình mặt đứng, xref 2 cửa D1. Đếm D1 = File 3 · Block 4 · Xref 2 = 9,
D2 = 1. Xóa D2 (xóa cửa) → hết D2; UNDO → về đủ; Chuyển D2 → D1 (File 4); đổi D1 → DX: 7 cửa + block `_DX_` / `_DX_MD`; Nhân bản DX → DX1; Dọn → bỏ DT, S1, L1, DX1, dọn 3 block
thừa. Chụp bảng (danh sách, khung hỏi xóa, Dọn, lỗi trùng mã, tìm không ra) — đúng bố cục. Chưa kiểm bằng chuột: F 1726–1737.
