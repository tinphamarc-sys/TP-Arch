# ADR-0002: Dữ liệu JSON có phiên bản trong XRecord

Trạng thái: Đã chốt (2026-10-18)

## Bối cảnh

Mỗi đối tượng TP-Arch (tường, lỗ mở...) có nhiều thông số (vật liệu, trát 4 mặt, danh sách cửa...). Cấu trúc sẽ thay đổi
qua các phiên bản, và bản vẽ cũ phải mở được bằng TP-Arch mới.

## Quyết định

- Mỗi đối tượng lưu một `DataEnvelope { type, schemaVersion, payload(JSON) }` trong XRecord khóa `TPA_DATA`
  của Extension Dictionary (`EnvelopeStore`). JSON dài được chia đoạn (`PayloadChunker`).
- Đọc qua `EnvelopeSerializer<T>`: tự chạy chuỗi migration vN → vN+1; bản vẽ có schema mới hơn bản đang chạy → báo
  người dùng cập nhật TP-Arch thay vì đọc sai.
- Serializer: `DataContractJsonSerializer` có sẵn trong .NET (net48 và net8). Kiểu dữ liệu đánh dấu `[DataContract]` /
  `[DataMember(Name = "...")]` để tên trường JSON không đổi khi đổi tên property.
- Không dùng Newtonsoft.Json / System.Text.Json: AutoCAD tự nạp Newtonsoft.Json phiên bản riêng, và System.Text.Json trên
  net48 kéo theo nhiều DLL (System.Memory...) — cả hai dễ xung đột phiên bản trong tiến trình AutoCAD.

## Hệ quả

- Mọi thay đổi schema: tăng `CurrentVersion`, thêm `AddMigration`, thêm test migration (rule data-schema).
- Hình vẽ luôn được sinh lại từ dữ liệu; không đọc ngược hình vẽ để suy ra thông số.
