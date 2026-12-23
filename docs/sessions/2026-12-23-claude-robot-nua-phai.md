# 2026-12-23 — Claude Code (Claude 1) — robot chạy ở nửa phải màn hình

Nhánh: `claude1/robot-nua-trai` → `thu-nghiem` (tên nhánh đặt trước khi người dùng đổi ý sang nửa phải).

## Người dùng yêu cầu
- Robot dùng một nửa màn hình để người dùng làm việc ở nửa kia; chốt lại: robot ở nửa PHẢI. Gộp #155–#157 vào `main` (đã gộp).

## Đã làm
- Chuột + phím ảo: `Probe/VirtualHands`, `Robot/VirtualHands`, Core `VirtualMouse` (con trỏ ảo cho `CursorNudge`, chỗ hiện bảng nhỏ).
- Sửa theo nhận xét của Claude 2 ở PR #158: không ghi acad.pgp / Support Path / ui-state thật, chỉ nhả phím robot giữ, dò rê chuột từng bước, hỏi lại khi chưa có đối tượng, ảnh theo vị trí cửa sổ, kiểm bản cài.
- Kịch bản `dat-do-hut`, `dat-cua`; từ khóa `nho` / `$TEN`.
- Sửa lỗi thử ra: tên block mẫu đồ (`TPA_NTF_…`) có dấu tiếng Việt → bỏ dấu, bản vẽ cũ vẫn nhận.

## Kiểm tra
- AutoCAD 2021 thật: `dat-do` 11/11, `dat-do-hut` 5/5, `dat-cua` 7/7. Test Core + build 2021 + 2025 xanh.
- Chưa kiểm: kéo thả trong bảng (cần chuột thật), các mục F ngoài danh sách ở HANDOFF.

## Ghi nhớ
- Một lượt bị báo hết chỗ ổ C rồi tự hết; chưa rõ nguyên nhân (robot chỉ dùng 18 MB). Script giờ kiểm ≥ 5 GB.
