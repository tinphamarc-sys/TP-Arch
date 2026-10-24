# ADR-0009: Lưới trục v2 — nhóm trục lưu tường minh, gắn vào nút / trục, cấu kiện gắn theo cặp mã trục

Trạng thái: Đã chốt (2026-10-24) — thay quyết định 1 (23/10) trong `docs/specs/project/grid-v2.md`

## Bối cảnh

Bản 23/10 của lưới trục v2: trục tự do như Revit, **dãy trục không lưu mà tool suy ra mỗi lần đọc** (song song / cùng tâm / hướng tâm).
Rà lại 24/10 thấy suy ra mỗi lần không ổn định:
- trục lệch rất nhỏ (kéo tay) tự rơi khỏi dãy → sửa khoảng không dịch theo nữa;
- hai cánh cùng phương lúc gộp nhầm, lúc tách nhầm (phải thêm luật "tách dãy" mà vẫn còn ca mập mờ);
- gợi ý tên, dim tự động đổi bất ngờ khi thêm một trục.
Revit cũng không đoán: nó giữ ràng buộc (khóa khoảng, EQ). Lưới phức tạp ngoài thực tế (chữ L xoay, quạt, mặt tiền cong) là nhiều
lưới đơn giản đặt theo nhau — cần lưu quan hệ đó để sửa khối chính thì khối phụ đi theo.

## Quyết định

- `GridSystem` = **nhóm** (`parallel` / `radial` / `concentric`, lưu thông số: khoảng, bước góc, bán kính) + **trục**. Vị trí trục trong
  nhóm tính từ nhóm. Nhập nhanh "4x3600", "3x15°" tạo nhóm.
- Mỗi nhóm / trục lẻ có **điểm gắn**: điểm (chỉ nhóm đầu), nút (cặp mã trục), hoặc cách một trục. Trục lẻ mặc định tương đối
  (song song cách / xoay quanh nút). Giải theo đồ thị phụ thuộc, vòng lặp = lỗi, xóa trục gắn = đóng băng tại chỗ.
- Suy dãy giữ lại làm **gợi ý** (`GridSuggest`): bảng lưới hỏi "gộp thành nhóm?", Nét CAD → trục đề xuất nhóm; không bao giờ tự đổi dữ liệu.
- Nút lưới khóa theo **cặp mã trục** (`GridNodeRef`). Cột lưu nút + độ lệch tâm (cột biên sát mép); dầm / tường lưu trục + đoạn
  nút–nút + độ lệch. Bắt đầu lưu từ G2, đi theo lưới ở G6.
- Nét CAD → trục và Kiểm tra lưới (`GridLint`) làm ở G2.
- `tpa.grid` v1 → v2: hai nhóm `parallel` gắn gốc v1 (khớp đúng mô hình cũ).

## Hệ quả

- Sửa một khoảng / góc là chính xác, không phụ thuộc ngưỡng đoán; quan hệ giữa các khối có trong dữ liệu (kiểu BIM).
- G1a nặng hơn (giải phụ thuộc, `GridSuggest`, `GridLint`): ước 2–3 lượt thay 2; G2 thêm Nét CAD → trục, lưu `host`: 2–3 lượt.
- Domain cột / dầm / tường thêm trường `host` tùy chọn ở G2 → tăng `schemaVersion` + migration (trống = chưa gắn).
- Không viết bộ giải ràng buộc tổng quát: chỉ có quan hệ "gắn vào" một chiều (cây phụ thuộc), đủ cho mọi dạng trong spec.
