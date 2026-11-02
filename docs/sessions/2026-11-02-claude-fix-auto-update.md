# 2026-11-02 — Claude Code (web) — sửa tự cập nhật không cài khi tắt AutoCAD

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau phát hành 0.2.2), PR mới

## Người dùng báo (ảnh)
- Đã bấm tải cập nhật 0.2.2 ("Đã sẵn sàng"), tắt AutoCAD mở lại vẫn 0.2.1.
- Nút "⬆ 0.2.2" ở đầu khung bị cắt chữ ("fix").

## Nguyên nhân (suy luận — máy chủ không chạy được Windows)
- Bản 0.2.1 chỉ chạy `apply.ps1` lúc `PluginApp.Terminate`: không có `apply.log` (không có dòng "chưa cài được") → script không chạy / bị đóng theo AutoCAD
  (tiến trình con của acad.exe; Terminate có thể không được gọi; chính sách máy có thể chặn file .ps1).

## Đã làm
- Core `Updates/UpdateApplyScript` (+ test): script thay gói dựng sẵn chuỗi, `-EncodedCommand`, trình khởi chạy qua WMI `Win32_Process.Create` (dự phòng Start-Process),
  mutex `Global\TPArchUpdate`, log từng bước, đọc log (`ReadLog`, nhận cả dạng cũ).
- Host `UpdateService.StartApplier`: chạy ngay sau khi tải xong + lúc mở AutoCAD còn bản chờ; bỏ cài lúc Terminate. Nút ⬆ chỉ icon (`UpdateChip`).
- ADR-0014 (đoạn sửa 02/11), hướng dẫn cap-nhat-tu-dong, CHANGELOG, F 686–688, HANDOFF.

## Kiểm tra
- Test Core 925 xanh; biên dịch thử sạch AutoCAD 2025. Chưa chạy thật trên Windows.

## Còn dở / việc tiếp theo
- Người dùng: phát hành bản mới (0.2.3), cài tay một lần trên máy đang 0.2.1 / 0.2.2, rồi thử cập nhật lên bản sau nữa (F 687–688).
