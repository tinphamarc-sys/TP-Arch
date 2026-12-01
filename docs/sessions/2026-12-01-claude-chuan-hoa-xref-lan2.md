# 01/12 (lượt 2) — Claude — nắn nét đối tác, nét thấy, 5 việc chung của tường

Người dùng gửi 2 ảnh (mẩu răng mỏng ở cột 2/B; chỗ tường gãy khúc góc phải hở + nét chia) + yêu cầu: nét tường / cửa / cột đối tác hở, lệch dưới 1 mm → tự làm tròn bắt nét;
nét tường tham chiếu làm gốc, hatch chỉ vẽ theo nét đã chuẩn hóa; chuẩn hóa nét thấy (bệ cửa sổ, nét pick). Cùng 5 việc chung: dim ảo tới mặt vữa; chỉ vẽ lại tường đổi; mini
panel vẽ nhớ bước trước (vữa đầu); bảng kiểu nhảy đúng kiểu đang chọn; tường draworder back. Hỏi 2 câu (nét thấy → "Polyline chuẩn"; cách chọn → "Pick mẫu + pick thêm").

Tìm gốc (dump đường dò trên dữ liệu thật + vẽ PNG): mặt trong tường sau xiên 2,8 mm / 6,6 m → dày 201,388 → răng 1,388 × 50; mặt tường dưới chỗ gãy khúc lệch 0,08–0,2 mm →
dày 199,838; bộ nối góc nối thẳng hai đoạn 200 lệch tim 100 và ghép góc L theo thứ tự duyệt (đầu nào duyệt trước lấy mất) → hở 2 mẩu 50 × 100, nét chia; tường 200 → 100 bị kéo
sang tim vách hộp kỹ thuật → hai thân chồng (lỗ 76 × 100).

Làm: Core `LineSnap` (nắn hướng / gộp mặt ≤ 2 mm / bắt đầu nét, Map cho hatch, bề dày lệch số tròn ≤ 1 mm làm tròn), `LineFaces` (ô kín của nét, gộp theo cạnh chung) →
tường vùng tự do theo nét; `WallTrace` (dải theo nét mặt chạy qua chỗ giao, không kéo đầu đã nối tiếp, `Snapped` để xóa nét gốc đã nắn); `WallJoiner` (nối thẳng chỉ khi
thẳng hàng / phẳng một mặt, góc L theo cặp gần nhất); `SeenLineRules` + lệnh `TPA_XREF_SEEN` / `TPA_SEEN_EDIT` + mini panel Loại nét + nút Nét thấy; `TempDimRules` mặt vữa;
`WallDrawState` vữa đầu; `PendingSelect` bảng kiểu tường / cửa; `WallRenderer` giữ vùng không đổi + SendBack. Test: 1726 Core (LineSnapTests, LineFacesTests, SeenLineTests,
jog / dim vữa / nét xiên); test file thật: hatch đối tác phủ kín 100 % (trước hở ~2,5 m²).

AI thử AutoCAD 2021 (AutoCAD thử riêng, bản chép, AutoCAD của người dùng đang mở không đụng): 28 tường + 2 vùng tự do, nắn 121 nét, xóa 74 / giữ 1 (nét gãy cầu thang); gãy khúc
liền; vùng tường nằm dưới cùng (thứ tự vẽ 0–16, đối tượng khác từ 17); xóa một tường → chỉ 1 / 6 hatch vẽ lại; nét thấy 13 polyline từ 14 nét. Lỗi gặp khi thử: nét gốc xiên bị
giữ (xét phủ trên nét gốc) → xét trên nét đã nắn; bấm mẫu ở zoom toàn bản vẽ trúng nét layer cửa (chỉ là cách thử). Chưa kiểm (UI): mini panel Loại nét, vữa đầu lúc vẽ, bảng
kiểu chọn sẵn — F 1245–1256.

Sửa thêm sau khi đẩy: kiểm tra `core-tests` (chạy Linux) của PR đỏ TỪ X1 do `XrefNormalize.Resolve` / `BackupName` tách đường dẫn theo hệ đang chạy (2 test) — đã sửa; lượt trước chỉ nhìn mục `release`, từ nay xem đủ mọi mục kiểm tra.
