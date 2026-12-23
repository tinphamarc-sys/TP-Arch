# ADR-0033: Sửa chỉ đổi món đang chọn, lan bằng nút "Áp cho N … khác" (bỏ nút gạt Đồng bộ | Riêng)

Trạng thái: Chấp nhận (2026-12-23). Thay phần "nút gạt [Đồng bộ | Riêng]" của AGENTS mục 31 (24/11).

## Bối cảnh

Mặc định "Đồng bộ" làm một lần sửa đổi cả những đối tượng người dùng không nhìn thấy. Người dùng 23/12: "rất dễ khiến người dùng mất kiểm soát, tool dễ thay đổi đối tượng khác khi vô tình
bị dính đồng bộ". Đồ nội thất đã bỏ trước (PR #155); hỏi có bỏ luôn ở ký hiệu / cos / dim / tag cửa không → "có bỏ nút gạt".

## Quyết định

1. Mini panel sửa CHỈ đối tượng đang chọn. Lần sửa đầu, đối tượng chép cách đang thấy thành của riêng nó.
2. Lệnh sửa xong đếm đối tượng khác sẽ đổi theo đúng thông số đó → nút "Áp cho N … khác" (`SpreadOffer` / `SpreadButton` ở UI, `SpreadControl<T>` ở module Dự án). Rê chuột → khung vàng mảnh
   quanh các món đó; bấm → một lệnh, một bước UNDO, chỉ đổi thông số vừa sửa. Chọn món khác / đóng panel → thôi mời.
3. Không còn món nào khác → thông số thành kiểu chung luôn (món tạo sau ra giống vậy). Đối tượng tạo sau lấy kiểu chung (lần lan gần nhất).
4. Đối tượng chưa ai sửa vẫn tự theo MÔ HÌNH (tên phòng, cos tầng, hoàn thiện, tường, cửa). Đó là cập nhật theo dữ liệu, không phải lan một lần sửa.
5. Dữ liệu cũ đọc được nguyên: cờ Riêng cũ = "đã sửa riêng"; không tăng phiên bản (chỉ thêm `LevelAxis.Template`, mặc định rỗng = theo mẫu chung).

| Đối tượng | Sửa đổi gì | Nút lan |
| --- | --- | --- |
| Ký hiệu cửa | tỷ lệ, mẫu, dòng | Áp cho N ký hiệu cửa khác (cả bảng thống kê cửa) |
| Ký hiệu cos phòng | mẫu, phía · tên, số | N ký hiệu cos khác (cả trục cos, mặt cắt công trình) · N ký hiệu cùng cao độ |
| Trục cos | tên, cos → tách khỏi tầng · mẫu | Áp cho cả tầng "…" (ghi Bảng cao độ) · N ký hiệu cos khác; "Theo bảng" = theo lại |
| Ghi chú vật liệu | chữ · đầu, dáng leader | N ghi chú khác của phòng (ghi ô hoàn thiện) · N ghi chú khác; ↺ = theo hoàn thiện của phòng |
| Hướng nhìn, trích đoạn | mẫu (mặt bằng gốc và trích đoạn tách nhau) | N ký hiệu khác |
| Nét đứt bao phòng | cách, bo, nét | N phòng khác |
| Bộ dim | luôn tự theo tường, cửa; phía là của từng bộ | không có. Bộ cũ đặt Riêng đứng yên tới khi bấm Cập nhật |

## Hệ quả

- Sửa cos trên một trục cos không còn đổi cả công trình; muốn đổi tầng thì bấm nút lan hoặc sửa trong Bảng cao độ.
- Chưa đổi, chờ người dùng: panel Cửa (kiểu cửa), Lưới trục, Cùng phía | Riêng của bóng / ký hiệu hai đầu trục.
