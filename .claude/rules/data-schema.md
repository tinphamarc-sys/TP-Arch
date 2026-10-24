---
paths:
  - "src/**/Domain/**/*.cs"
  - "src/Core/TPArch.Core/Persistence/**/*.cs"
  - "src/Cad/TPArch.Cad.AutoCAD/EnvelopeStore.cs"
---

# Quy tắc dữ liệu lưu trong bản vẽ (ADR-0002)

- Kiểu lưu vào bản vẽ: `[DataContract]`, mọi trường `[DataMember(Name = "camelCase")]`. Không đổi `Name` đã phát hành.
- Mỗi loại đối tượng một `EnvelopeSerializer<T>("tpa.<loai>", version)` khai báo ở MỘT chỗ.
- Thêm trường có mặc định hợp lý → không tăng version.
  Đổi tên / đổi đơn vị / đổi nghĩa / xóa trường → tăng version + `AddMigration(cũ, json => ...)` + test migration
  dùng JSON mẫu của phiên bản cũ.
- Không bao giờ sửa migration đã phát hành; chỉ thêm migration mới.
- Hình vẽ (nét, hatch, tag, 3D) luôn sinh lại từ dữ liệu; không đọc hình vẽ để suy ngược thông số.
- Đổi định dạng lưu (`EnvelopeStore`, `PayloadChunker`) = thay đổi phá vỡ → cần ADR mới.
