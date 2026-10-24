---
paths:
  - "src/Core/**/*"
  - "tests/**/*"
---

# Quy tắc cho Core và test

- `src/Core/*` là `netstandard2.0`, KHÔNG tham chiếu `Autodesk.*`, WPF, WinForms, hay gói NuGet nào.
  Cần kiểu hình học → dùng `TPArch.Core.Geometry` (Vector2, Segment2...), không dùng Point3d của AutoCAD.
- C# phải biên dịch được trên netstandard2.0: không `record`, không `init`, không `HashCode.Combine`,
  không `System.Text.Json`, không `Span<T>` API mới. Dùng lớp bất biến có constructor.
- Mọi hàm public mới có test trong `tests/TPArch.Core.Tests` (thư mục test mirror thư mục nguồn).
- So sánh hình học dùng `Tolerance.Length` / `Tolerance.Unit`; test số thực dùng `Assert.Equal(expected, actual, precision)`.
- Đơn vị mm. Chuỗi thông báo lỗi tiếng Việt có dấu.
- Sau khi sửa: chạy `dotnet test tests/TPArch.Core.Tests` — phải xanh trước khi báo xong.
- Tên test: `Hanh_Vi_Khi_Dieu_Kien` bằng tiếng Anh (vd. `Offset_Positive_Moves_Left`).
