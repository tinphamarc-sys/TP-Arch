# 03/12 — Claude — File tổng mới không nhận xref khi triển khai phòng

Người dùng: triển khai xref trên bản vẽ mới, tool chưa nhận xref; phải bấm cửa → Sửa trong xref → chọn tầng → mở / đóng xref mới nhận. "Fix xong báo tôi tự test".

Gốc: `XrefModels` chỉ đổi tầng cấu kiện xref sang tầng file tổng khi file tổng đã NHỚ tầng của xref (lúc mở tab chuẩn hóa). File tổng mới → tường giữ mã tầng của dự án trong xref → dò phòng
(`RoomRenderer`), `AnyToolWalls`, `XrefModelRules.Serves` lọc bỏ.

Sửa: Core `XrefModelRules.LevelMap` + test; Cad `XrefModels` đọc tầng dự án ở xref và file tổng. Kiểm: test Core 1810, build 2021 + 2025. Không chạy AutoCAD — chờ F 1326.

Lượt 2 (người dùng: vẫn lỗi ở file KIMTON_T3, "xử lí triệt để"): đọc bản chép file tổng + xref bằng accoreconsole (LISP). File tổng KHÔNG có TPA_PROJECT (tầng tạm legacy-level-1), không có TPA_XREF_NORMALIZE; tường xref mang mã tầng 0b003098… — không có trong dự án của xref (legacy-level-1/2), tức mã của file tổng lúc chuẩn hóa. Lượt 1 giữ mã khi file tổng chưa lưu tầng → vẫn lệch. Sửa: mã tầng không đáng tin → mọi tầng. Test 1810, build 2021 + 2025; chờ F 1326–1327.

Lượt 3 (người dùng, ảnh KIMTON_T3: bộ P1 tự dựng tường 6420 × 2100 thay mặt bằng xref — "khắc phục triệt để việc tool triển khai phòng không bắt file xref"): người dùng đang thử nhánh
`claude/du-lieu-chung` (chưa có lượt 1–2). Chuỗi lỗi: tường xref bị lọc tầng → `HasWallsAround` = không → bảng hỏi dựng tường bao → tường tool ở file tổng. Sửa thêm: Core
`XrefModelRules.RememberedLevel` (tầng nhớ lỗi thời → tự suy) + test; `ViewRenderer.OnXref` chặn dựng tường tool trên xref. Gộp nhánh vào `claude/du-lieu-chung`. Test 1811, build 2021 + 2025;
chờ F 1326–1328.
