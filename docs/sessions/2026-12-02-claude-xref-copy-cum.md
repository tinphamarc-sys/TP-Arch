# 02/12 — Claude — Mặt bằng trích đoạn là chính xref + COPY cụm hình triển khai

Người dùng (sau PR #69): 3 điều chỉnh — mặt bằng trích đoạn phải chính là xref; COPY cả cụm mặt bằng (hình, dim, viền) phải được và dùng y hệt; panel viền của cụm chép độc lập. "Không cần test
trực tiếp CAD, để tôi tự test".

Làm (cùng nhánh `claude/xref-mini-panel`): xem HANDOFF + spec xref-normalize "Mặt bằng trích đoạn là chính xref" + room-deploy "COPY cụm hình triển khai". Gốc lỗi COPY: neo chép cùng mã bộ giành nét
của hình gốc; nét chép mang thẻ bộ gốc nên viền chép điều khiển hình gốc.

Kiểm: test Core 1809 (DeployCopiesTests mới), build 2021 + 2025. CHƯA chạy AutoCAD (người dùng tự thử) — chờ F 1317–1325. Rủi ro chưa kiểm: XCLIP thẳng lên bản chèn xref (trước nay bọc block),
xref lật, xref chèn hai lần.
