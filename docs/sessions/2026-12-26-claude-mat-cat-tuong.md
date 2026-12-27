# 2026-12-26 — Claude Code (Claude 1) — mặt cắt, mặt đứng công trình, mô hình 3D có lại tường

Nhánh: `claude1/mat-cat-tuong` (nền #183) → `thu-nghiem`. Spec: `docs/specs/project/sections.md`. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- Đo khung mặt cắt để chuẩn bị rà "tự do" phần 8 thì thấy: mặt cắt, mặt đứng công trình và mô hình 3D **không có bức tường nào**. Lỗi có từ 01/12, khi nét tim tường (nơi giữ dữ liệu tường) thành nét luôn ẩn: chỗ đọc mô hình bỏ qua mọi thứ đang ẩn. **Bản phát hành 0.6.x cũng bị.**
- Trước nay không có kịch bản robot nào dùng mặt cắt công trình nên không ai thấy; các kịch bản triển khai phòng đọc tường bằng đường khác.

## Đã làm
- Đọc tường không xét ẩn hiện nữa; khối cột, dầm, sàn bị người dùng ẩn thì vẫn bỏ như trước.
- **Mặt đứng đủ nét hai góc nhà**: trước đây tường trước và tường hông cùng kết thúc ở góc nên che mất nét của nhau. Hai đoạn tường nối thẳng hàng, cột bằng mặt tường vẫn liền mạch, không có vạch nối.
- **Chân nhà một nét**: nét chân tường nằm trùng đường mặt đất thì bỏ (AGENTS mục 30).
- **Tường rời vẫn kín góc**: khối tường của mặt cắt và 3D lấy đúng chỗ nối như trên mặt bằng. Tách một phòng thành bốn tường, hình không đổi một nét.
- Kịch bản mới `mat-cat-tuong`, helper `_dem-khung` (đọc nét tường trong khung mặt cắt).

## Biết trước
- Đường cắt dừng giữa nhà thì mép hình có một nét đứng ở chỗ dừng (có từ trước, để lần sau).

## Kiểm tra
- Core: 4.538/4.538. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot): 9 kịch bản, 122 bước kiểm, đạt hết: `mat-cat-tuong` (5 bước) và 8 kịch bản cũ có dùng khung mặt cắt, triển khai phòng (117 bước).
- Mở lại mã nguồn các bản phát hành 0.6.0 đến 0.6.3: đều có điều kiện gây lỗi.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

## Việc tiếp
TD phần 8: đường cắt, khung mặt cắt, vùng trích, trích đoạn (đang làm).
