# 2026-11-03 — Claude Code (web) — Tự cập nhật: chưa cài ở lần mở lại đầu

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau 0.2.5), PR mới.

## Người dùng yêu cầu
- (03/11) Máy khác chạy THU-NHANH báo NU1100 → thêm `NuGet.Config` (đã vào PR #43, phát hành 0.2.5).
- (03/11) Cập nhật 0.2.4 → 0.2.5: tải xong, tắt / mở AutoCAD vẫn 0.2.4. Gửi apply.log (chỉ `13:21:33 waiting`) + log tool (13:21:32 chạy tiến trình chờ, 13:22:29
  AutoCAD mở lại, 13:22:33 chạy lại — không có dòng waiting thứ hai ⇒ tiến trình đầu vẫn sống giữ mutex). 0.2.3 → 0.2.4 cũng phải tắt / mở hai lần.

## Đã làm
- Core `UpdateApplyScript.Applier`: log `waiting acad <mã>` và `acad <mã…>` khi danh sách acad.exe đổi; hết acad → kiểm lại sau 2 giây rồi mới thay gói. Test thêm.
- Host `UpdateService.FinishPreviousInstall`: còn chờ (log Waiting) → dòng lệnh "đã tải nhưng CHƯA cài — tắt HẾT, đợi 15 giây". Lời nhắc bảng cập nhật / chip / dòng lệnh đổi theo.
- Tài liệu: CHANGELOG, cap-nhat-tu-dong.md, HANDOFF, F mới.

## Kiểm tra
- Test Core 985 xanh; biên dịch thử xanh. Người dùng thử: cần một lần phát hành mới (bản đang cài 0.2.4 vẫn dùng script cũ — lần này tắt hết, đợi 15 giây là lên 0.2.5).

## Còn dở / việc tiếp theo
- Nếu log cho thấy acad.exe treo lâu sau khi tắt: làm DLL nạp nhỏ (loader) tự chuyển sang thư mục bản mới lúc AutoCAD khởi động (không cần chờ AutoCAD đóng).
