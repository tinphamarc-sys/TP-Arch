# 23/12 — Claude — Đặt đồ, phần 2a đợt 2

Nhánh `claude/dat-do-dot-2` (nền `claude/bo-nut-gat` PR #156, bên dưới là PR #155 — đều chưa gộp). Người dùng: "lam tiep".

## Đã làm

- Core: `FurnitureModel` (gom cụm, nhận mặt, giãn, lật / xoay mặt, mã kế tiếp, tên block theo nội dung), `FurnitureMove` (hút khi dời), `LibraryFileCache`, xếp / chuyển loại / thêm phòng / hoàn tác trong `FurnitureLibraryRules`.
- Cad: `SampleDwg` tách từ thư viện cửa, `DoorLibraryDwg` dùng lại.
- Module Nội thất: `FurnitureModelDwg`, `FurnitureSampler`, `FurnitureMoveJig`, `FurnitureGripOverrule`, lệnh `TPA_FURNITURE_MOVE`, `FurnitureDisk.Change / Undo`, panel (kéo ô, sửa mặt, Giãn | Cố định, hàng Hoàn tác).

## Kiểm

- 2893 test, build 2021 + 2025. Dựng ảnh panel ngoài AutoCAD; chạy thật xếp / chuyển loại / thêm phòng / hoàn tác 4 bước trên thư mục giả.
- accoreconsole 2021: đọc nét từ block + nét rời → đúng ba mặt; ghi, đọc lại, ghi đè file; file hỏng báo lỗi gọn; dựng block, đổi cỡ theo dữ liệu trong block, thuộc tính, tâm tay nắm.
- CHƯA thử trong AutoCAD: F 2125–2146 (nhất là grip, kéo ô bằng chuột, chọn hình giữa lúc rê).

## Lưu ý cho AI sau

- Test bắt được lỗi mẫu nhận cỡ trong tên block mất ký tự `\` do sinh code bằng script — dùng `[0-9]` cho chắc.
- Duyệt `AttributeCollection` vẫn ra mã thuộc tính đã xóa: luôn lọc `IsErased`.
