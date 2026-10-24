# ADR-0006: Khung công trình (tầng + lưới trục chung + khung nhìn) là xương sống của bản vẽ

Trạng thái: Đã chốt (2026-10-19, người dùng duyệt kế hoạch P2c)

## Bối cảnh

Nhà phố cần vẽ mặt bằng nhiều tầng, mặt cắt, trích đoạn (phòng ngủ, WC…) với lưới trục và cos cao độ luôn khớp nhau.
Trước P2c: lưới trục là các block rời (mỗi lần vẽ một lưới), cao độ nằm ở tab Cài đặt (một bộ: chân tường, sàn trên, dầm).

## Quyết định

- **Một công trình = một file DWG** (chốt 19/10): mọi tầng đặt cạnh nhau trong Model.
- Dữ liệu khung = `ProjectModel` (Core, thuần, có test): thông tin chung, danh sách tầng (tên, cos sàn so với ±0.000,
  cao dầm), lưới trục chung (`AxisGrid`), tầng đang vẽ, ký hiệu cos (mẫu tool hoặc block trong thư viện cá nhân).
  Lưu trong NOD khóa `TPA_PROJECT`, `DataEnvelope("tpa.project", 1)` (ADR-0002). Bản vẽ chưa có → tạo từ cao độ cũ ở Cài đặt.
- Module mới `TPArch.Module.Project` (tab **"Công trình"**, đứng đầu palette) cung cấp `IProjectService` (Abstractions);
  module khác chỉ ĐỌC qua interface. Ghi chỉ qua lệnh `TPA_PROJECT_SAVE` (nút chỉ gửi lệnh).
- Chiều cao / chân tường mặc định lấy theo **tầng đang vẽ**: chân = cos tầng, cao = cos tầng trên − cos tầng − cao dầm.
  Module Walls bọc `ISettingsService` để các công thức cũ (SettingsRules.WallHeight) tự dùng số của tầng.
- Lưới trục: một lưới chung. Form lưới (UI) dời sang `TPArch.UI.Grids`, vẽ / đọc block lưới dời sang `TPArch.Cad.AutoCAD.Grids`
  để module Project và Walls dùng chung. Sửa lưới chung → cập nhật mọi block lưới trong bản vẽ (giữ điểm gốc / góc của từng block).
- Khung nhìn (P2c-3…5): mặt bằng tầng, trích đoạn, mặt cắt = vùng trên bản vẽ có dữ liệu (loại, tầng, khung cắt, tỷ lệ);
  nút Cập nhật vẽ lại phần "khung" (lưới, cos, tên) từ `ProjectModel`, không đụng nét người dùng vẽ thêm.

## Hệ quả

- Nhóm "Chiều cao tường" của tab Cài đặt chỉ còn chế độ nhập tay; cao độ chuyển sang tab Công trình.
- Cấu kiện (P3), 3D / mặt cắt (P5) đọc tầng từ `IProjectService` thay vì Cài đặt.
- Nhiều file DWG dùng chung khung: xuất / nhập `ProjectModel` (.json) — sau P2c.
