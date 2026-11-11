# 2026-11-11 — Claude Code (Opus 5.5) — Triển khai theo block gốc: hỏi thiết kế + spec + ADR-0022

Nhánh: `claude/trien-khai-block-goc` (từ `main` 0.3.1) — chỉ tài liệu, chưa code.

## Người dùng yêu cầu
- Ảnh: khung BV-01 "MẶT BẰNG PHÒNG P1" + mặt bằng tầng có nét đứt đỏ bao phòng. "Quy trình cho tool để tạo ra các bản vẽ triển khai phòng sẽ như cách tôi mô tả công việc
  triển khai khi không có tool…": block tường / cửa / trục / cột thành một block nhóm gốc 1-A, tên theo dự án → mặt bằng / mc / mđ → nhóm; vật dụng một block nhóm;
  trích đoạn = đường bao nét đứt cắt block, xếp vào khung tên, dim, ghi chú; đường bao cách đều tường ngoài → lớp dim → bóng trục, cách đều theo dimspace; tỷ lệ tự
  tính, ưu tiên mặt bằng và mặt cắt cùng tỷ lệ.

## Người dùng chốt (hỏi từng câu)
1. Gốc là block; mọi trích đoạn là bản chèn của chính block đó (một định nghĩa); tool có thể sửa xuyên block / hoặc mở block sửa bằng tool.
2. Sửa = mở block tại chỗ (REFEDIT).
3. 3 block mỗi tầng: Tường, Hệ trục, Vật dụng; chú thích ở ngoài.
4. Tên theo mẫu chỉnh được (mặc định `{DA}-{VITRI}-{NHOM}`).
5. XCLIP theo nét đứt, các lớp cách đều d; khoảng cách nét đứt → tường chỉnh ở mini panel nét đứt hiện có.
6. Tool tự chọn tỷ lệ + khổ giấy theo trích đoạn; bấm khung tên → mini panel đổi khổ / tỷ lệ từng bản vẽ.
7. Mặt cắt / mặt đứng cũng là block nhóm (Tường + Vật dụng mỗi mặt cắt).
8. Tự đóng block khi triển khai lần đầu, tự mở khi dùng lệnh tool sửa.

## Đã làm
- Thử kỹ thuật trong AutoCAD 2021 thử (LISP, không lưu file): `-BLOCK` 25 đối tượng tường → handle đổi (tool sẽ dùng `AssumeOwnershipOf`); `-REFEDIT` → đối tượng chép
  ra Model với handle MỚI; MOVE một vùng rồi `REFCLOSE` Lưu → định nghĩa giữ handle GỐC. Mẹo kịch bản: chọn bản chèn cho -REFEDIT bằng ĐIỂM (không bằng tên đối tượng),
  trình tự `pt "_O" "_A"` rồi `"_N"` nếu còn hỏi thuộc tính; `wcmatch` coi `[` `]` là ký tự đặc biệt.
- ADR-0022, spec room-deploy mục "Workflow v3 — block gốc" (chốt + thiết kế + chặng B1–B7), plan, glossary, HANDOFF.

## Việc tiếp theo
- Chờ người dùng duyệt kế hoạch B1–B7 rồi code B1 (Core: mẫu tên, mã dự án, gốc 1-A, phân loại nhóm). B4 dùng kiểu dim mẫu của nhánh `claude/kieu-dim-mau` → merge nhánh đó
  trước.
