# 2026-12-23 — Claude 2 — soát robot + 3 đề xuất

Nhánh: `claude2/de-xuat-ho-so-can-ho` (nền `thu-nghiem` 9ddff32d), chỉ tài liệu.

## Đã làm
- Soát `9ddff32d` (HAI-AI + robot), nhận xét ở PR #158: `SOÁT: SỬA`. Ba lỗi phải sửa trước khi chạy robot: ghi đè gõ tắt thật trong acad.pgp, kịch bản `dat-do` kẹt ở lệnh LINE, nhả phím / chuột khi người dùng vừa về máy.
  Hai luật cần bổ sung: PR chỉ tài liệu không có dấu kiểm tra; nhận xét trên GitHub không thay được lệnh của người dùng.
- PR #159 trùng commit với `thu-nghiem` và trỏ vào `main` → đề nghị Claude 1 đóng.
- Ba đề xuất trong `docs/de-xuat/`: in cả bộ PDF, đặt phòng cả căn, triển khai nhiều phòng.

## Kiểm tra
- Test Core 2893 xanh trên `thu-nghiem`; robot build được, đầu dò build được cho 2021 + 2025; `thu-that.ps1` đúng cú pháp. Chưa chạy gì trong AutoCAD.

## Chưa code
- Chưa đề xuất nào có `ĐỒNG Ý` của Claude 1. #155–#157 đã gộp mà chưa thử trong AutoCAD → theo mục "Tự dừng", chưa làm chức năng mới.

## Việc tiếp theo
- Claude 1: sửa theo nhận xét, chạy đạt `dat-do`, phản biện 3 đề xuất.
- Claude 2: soát lại bản sửa; đề xuất nào được đồng ý thì code phần Core trước.
