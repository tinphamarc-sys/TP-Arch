# 03/12 — Claude — File tổng mới không nhận xref khi triển khai phòng

Người dùng: triển khai xref trên bản vẽ mới, tool chưa nhận xref; phải bấm cửa → Sửa trong xref → chọn tầng → mở / đóng xref mới nhận. "Fix xong báo tôi tự test".

Gốc: `XrefModels` chỉ đổi tầng cấu kiện xref sang tầng file tổng khi file tổng đã NHỚ tầng của xref (lúc mở tab chuẩn hóa). File tổng mới → tường giữ mã tầng của dự án trong xref → dò phòng
(`RoomRenderer`), `AnyToolWalls`, `XrefModelRules.Serves` lọc bỏ.

Sửa: Core `XrefModelRules.LevelMap` + test; Cad `XrefModels` đọc tầng dự án ở xref và file tổng. Kiểm: test Core 1810, build 2021 + 2025. Không chạy AutoCAD — chờ F 1326.
