# 2026-12-10 — Claude Code (Opus 5.5) — Mẫu cửa lệch chỗ: hai block xref cùng một file

Nhánh / PR: `claude/xref-cung-file` (xếp chồng trên `claude/cua-tu-do` PR #95)

## Người dùng báo
- Ảnh: mini panel cửa xref D3 (mẫu mặt đứng chọn từ model) — trên mặt cắt ở khung thứ 3, block mẫu cửa nằm lệch ra ngoài hình; khung thứ 2 cửa đúng chỗ.
- "tôi nghĩ nguyên nhân là do vấn đề trong 1 file tổng autocad tồn tại cùng lúc 2 xref có cùng đường dẫn"

## Gốc lỗi
- Đọc bản sao file tổng (accoreconsole, chỉ LISP): hai block xref `MB_KT_T1_v2` và `KIMTON_T1_MB` cùng đường dẫn `..\..\1.KIMTON_XREF\KIMTON_T1_MB.dwg`, mỗi block nhiều bản chèn.
- `XrefModels.Collect` đếm bản chèn theo BlockTableRecord → bản đầu của MỖI block giữ mã gốc (`XrefModelRules.Suffix(0)` = rỗng) → cửa D3 ở hai chỗ cùng mã; mọi chỗ tra cửa theo mã
  (`FindOpening` / `FindOwner`, bộ triển khai, Tag cửa) lấy cửa đầu tiên — có thể là của bản chèn kia.

## Đã làm
- Core `XrefModelRules.FileKey` (khóa file: đường dẫn tìm thấy → đường dẫn lưu → tên block) + `DoorEdits` (sửa cửa chờ ghi của block + của block khác cùng file, của chính block
  trước). Test 2 ca trong `XrefModelsTests`.
- Cad `XrefModels.Collect`: đếm bản chèn theo khóa file; áp sửa cửa một lần cho mỗi block, gộp theo file.
- Tài liệu: spec xref-normalize (ghi chú X5), CHANGELOG, HANDOFF, F 1609–1610.

## Kiểm tra
- Test Core 2150 xanh; build 2021 + 2025 xanh.
- AutoCAD 2021 thử riêng: file xref tự dựng (tường + cửa D3 qua chuẩn hóa cửa), file tổng gắn 2 lần dưới tên `x_v2` (đổi tên) và `x` → Tag cửa quét cả hai. Code CŨ: 1 ký hiệu
  (cửa thứ hai bị coi là "đã có ký hiệu" vì trùng mã); code MỚI: 2 ký hiệu, mã `…` và `…@2AE`, đúng chỗ từng cửa.
- CHƯA: mở file KIMTON thật trong AutoCAD thử (lần mở bản sao bị kẹt — có thể hộp thoại thiếu font; người dùng dừng lượt chạy) → F 1609–1610.
