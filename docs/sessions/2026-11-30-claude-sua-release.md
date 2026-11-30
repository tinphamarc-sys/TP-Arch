# 30/11 — Claude — sửa phát hành bị chặn

Người dùng muốn đóng gói 0.3.5, Actions → release đỏ. Log (gh, người dùng cho đăng nhập): test + build + đóng gói xanh, hỏng ở `actions/upload-artifact`:
"Artifact storage quota has been hit". Kho hiện chỉ còn 3 file (~19 MB) → hạn mức tính theo kỳ cước (suy đoán, chưa xem được trang Billing); xóa file không giúp.
Sửa `.github/workflows/release.yml`: lưu gói thử chỉ cho pull request, giữ 3 ngày, `continue-on-error`. Phát hành đăng zip thẳng lên Releases nên không phụ thuộc kho này.
Chưa phát hành (người dùng tự bấm).
