# 2026-12-09 — Claude Code (Opus 5.5) — Ctrl+V bộ triển khai kèm xref

Nhánh: `claude/dan-ctrl-v` (nền main 0.3.9).

## Người dùng yêu cầu
- "xử lí vấn đề coppy bản vẽ cùng xref từ file a qua b … yêu cầu coppy tự do, không lỗi" + 2 ảnh: file A (KIMTON_T3) mặt bằng xref + một hàng 5 khung; file B (`test coppy xref.dwg`, có
  sẵn xref KIMTON_MB_TANG 3 ở (23300, 22000)) sau Ctrl+V: bộ dán đúng chỗ NHƯNG 5 hình của bộ hiện thêm (4 mặt đứng dưới mặt bằng của B, mặt bằng phòng phía trên) + nét
  chú thích kéo dài từ xa.

## Tìm gốc
- Bản cài trên máy người dùng = main bc34a6c (đã có PR #89). Thử lại bằng `-INSERT "*file"` (cách thử của PR #89) trên bản sao A / B — KHÔNG ra lỗi.
- Nhật ký tool trên máy người dùng (`%LocalAppData%\TP-Arch\logs`): 11:36:57 `eWasErased` trong `ViewRenderer.FindDeployCopies` (bộ theo dõi lúc rảnh), 2 giây sau "Vẽ lại bộ
  (232 đối tượng, giữ nguyên 0) … xoa=0" → bước nhận bộ vừa dán bị bỏ, đồng bộ vẽ lại theo dữ liệu file A, không xóa nét dán.
- Lý do: Ctrl+V (PASTECLIP) dán vào block tạm, tách ra Model, xóa block tạm trong cùng lệnh → `ObjectAppended` có cả nét trong block tạm; nét chưa xóa nhưng block chủ đã xóa →
  `GetObject(ownerId, mode)` ném. Giả Ctrl+V trong script: MỘT biểu thức LISP `-INSERT` (thành block) → `EXPLODE` → `-PURGE` → tái hiện đúng (lỗi, 486 nét chồng, nét tới
  x −10 369, khung tên còn handle file A). PASTECLIP thật trong AutoCAD thử chạy ngầm không dán được gì (đã lưu / trả lại ảnh trong clipboard của người dùng).
- Bản lưu tự động của file A đang mở trên máy người dùng đã được nâng khung cắt (5/5 liên kết chặt) — khung cắt không phải vấn đề lần này.

## Đã làm
- `Services/DeployOwners.InLayout` (mới): đối tượng nằm thẳng trong Model / Layout còn sống (mở chủ với `openErased`, xét `IsErased`). `FindDeployCopies` dùng + try/catch từng đối
  tượng; `IsLoose` của `ViewRenderer` dùng (trước ném lỗi tương tự với handle cũ trỏ vào block tạm).
- Lớp chặn thứ hai `ViewRenderer.AdoptMissedPaste` (gọi đầu `UpdateRoomDeploy`): neo lệch dữ liệu + không handle nào của danh sách nét trỏ tới nét của bộ → coi là bộ dán chưa
  nhận → mọi nét mang thẻ bộ + khung tên trong Model / Layout = lần dán → `AdoptPasted`. Lệnh đồng bộ đếm cả bộ nhận theo đường này cho thông báo "Đã nhận bộ triển khai vừa dán".

## Người dùng đã chốt (trong chat)
- Không có câu hỏi mới (sửa lỗi theo ảnh). Ghi vào spec room-deploy "Chép bộ triển khai sang bản vẽ khác" (mục Ctrl+V thật).

## Kiểm tra
- Test Core 2088 xanh; build 2021 + 2025.
- AutoCAD 2021 thử riêng (AutoCAD người dùng đang mở, không đụng; chỉ đóng PID của mình), nguồn = bản lưu tự động KIMTON_T3, chọn cửa sổ mặt bằng + hàng khung giữa, dán vào bản
  sao B lệch (90 000, 0):
  - bản cũ: lỗi `eWasErased`, 486 nét (chồng), nét tới x −10 369, khung tên handle cũ — khớp ảnh người dùng (ảnh in PNG);
  - bản sửa: không lỗi, không vẽ lại, 262/262 nét giữ, 2/2 khung cắt, neo + khung tên đúng chỗ dán (ảnh in PNG sạch);
  - dán bằng Core Console (không tool) → lưu → mở bằng tool, `TPA_ROOM_DEPLOY_SYNC` → nhận đúng chỗ (lớp chặn thứ hai), 262/262 nét giữ.
  - file A đã lưu (chưa nâng khung cắt): không lỗi, bộ nhận rồi vẽ lại một lần tại chỗ dán (237 nét, không chồng).
- Chưa kiểm: Ctrl+V thật bằng tay, Ctrl+Z sau dán, mini panel trên bộ vừa dán → F 1568–1570.
- Nhật ký có "Lỗi khi dừng module walls" lúc AutoCAD thử đóng hẳn (TransientManager không còn) — lỗi cũ, chỉ ghi log, không thuộc lần sửa này.

## Còn dở / việc tiếp theo
- Người dùng thử F 1568–1570 (và F 1560–1567 còn chờ).
- Nhánh V8b `claude/v8b-tag` trên máy người dùng vẫn chưa commit.
