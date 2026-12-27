# 2026-12-27 — Claude Code (Claude 1) — bảng nhỏ "Khung nhìn"

Nhánh: `claude1/bang-khung-nhin` (nền #185) → `thu-nghiem`. Spec: `docs/specs/project/view-panel.md`. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 32: mọi thứ tool vẽ ra đều có bảng nhỏ. Đường cắt, mặt cắt, mặt đứng, vùng trích, trích đoạn chưa có: đổi tỷ lệ phải gõ vào chữ dưới hình, bật tắt trục hay dim thì không có cách nào.
- Người dùng 06/12 (V6): "chỉnh sâu trên mini panel ký hiệu cắt"; 24/12: bảng nhỏ nhiều hình, ít chữ, nhìn vào là làm được.

## Đã làm
- **Một bảng cho cả cặp**: bấm đường cắt hay bấm hình đều ra bảng đó. Trên cùng là hình nhỏ của đúng đường cắt đang chọn (hướng, chỗ gãy, phía nhìn); gõ thẳng chữ hai đầu và chiều dài trên hình. Vùng trích: rộng, cao, tên.
- Tỷ lệ bấm sẵn hoặc gõ; bốn nút bật tắt cấu kiện, trục, cos, dim; nút lật, nút nhảy qua lại giữa đường cắt và hình, nút xóa cả cặp.
- **Sửa chỉ đổi hình đang chọn**; đổi tỷ lệ hay lớp xong thì có nút "Áp cho N mặt cắt khác". Chọn nhiều hình thì đổi hết các hình đang chọn.
- **Lỡ xóa một nửa** (hoặc chép riêng đường cắt): bảng có nút vẽ nửa còn thiếu.
- Nâng cao: tên riêng, tầng nào có trong hình (mặt bằng đã quét), vẽ lại từ đầu, trả chữ về của tool.
- **Vẽ mặt cắt, mặt đứng không hỏi tên nữa**: tên tự ra, vẽ xong bảng mở sẵn. Hình mới lấy tỷ lệ của hình cùng loại vẽ gần nhất.
- Trích đoạn đầu tiên lấy tỷ lệ chẵn, phóng ít nhất 4 lần (mặt bằng 1:50 → 1:10; trước ra 1:12).
- `DimFigure` có thêm chữ gõ được trên hình (`FigureLabel`), các bảng nhỏ khác dùng lại được.

## Tự chốt (người dùng đổi lại được)
- Nút lan chỉ lan tỷ lệ và bật tắt lớp; chữ, kích thước, tên, tầng là của riêng từng hình.
- Gõ dài đường cắt: đầu đứng yên, cuối đi. Gõ rộng, cao vùng trích: tâm đứng yên.
- Đường cắt gãy: chiều dài trên bảng chỉ để đọc, kéo tay nắm để sửa.

## Kiểm tra
- Core: 4702 bài đạt. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot): 6 kịch bản mới, 83 lượt kiểm (`bang-khung-nhin`, `-2` … `-5`, `bang-ky-hieu-cua`); 9 kịch bản cũ của mặt cắt, trích đoạn, 117 lượt kiểm. Đạt hết.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật; phím Tab giữa các ô trên hình.

## Việc tiếp
Chèn, dán cả nhà (cửa ra hai khối chồng nhau); trích đoạn lấy từ mặt cắt, mặt đứng. Rồi hốc tường, trần trên mặt bằng, tờ, bộ triển khai.
