# ADR-0005: Cài đặt dự án lưu trong bản vẽ, mặc định từ standards/

Trạng thái: Đã chốt (2026-10-18)

## Bối cảnh

Tab "Cài đặt" của palette gốc chứa tỷ lệ bản vẽ, vật liệu, loại cửa, cao độ / chiều cao tường, layer và màu. Mọi module
(Walls, Components, ghi chú, khối lượng) đều đọc các thông số này. Một bản vẽ gửi cho người khác phải ra đúng kết quả.

## Quyết định

- Giá trị mặc định: các file JSON trong `standards/` (đóng gói vào `.bundle` → `Contents/standards/`).
- Khi người dùng sửa ở tab Cài đặt: lưu toàn bộ cài đặt vào Named Objects Dictionary của bản vẽ, khóa `TPA_SETTINGS`,
  dạng `DataEnvelope("tpa.settings", version)` như mọi dữ liệu khác (ADR-0002).
- Đọc cài đặt: bản vẽ có `TPA_SETTINGS` → dùng; không có → dùng mặc định từ `standards/`.
- Kiểu dữ liệu và quy tắc tính (chiều cao tường, cao chữ, đáy dầm) nằm trong `TPArch.Core` (thuần, có test);
  việc đọc / ghi file và bản vẽ nằm ở project hạ tầng `TPArch.Standards` (P1). Tab Cài đặt là module `TPArch.Module.Settings`.
- Layer dùng tiền tố `TPA_`, không dùng `SXC_` của sản phẩm gốc.

## Hệ quả

- Module khác lấy cài đặt qua một interface trong Abstractions (thêm ở P1), không đọc JSON trực tiếp.
- Đổi cài đặt KHÔNG tự vẽ lại đối tượng cũ; có lệnh / nút "áp dụng lại cho bản vẽ" (spec settings).
