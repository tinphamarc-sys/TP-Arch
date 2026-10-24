# AutoCAD .NET API — cheatsheet TP-Arch

Mẫu code đã chọn lọc và kiểm chứng. Đọc file đúng chủ đề thay vì tự suy luận lại API.
Khi Claude sửa được một lỗi AutoCAD API khó, ghi thêm vào file tương ứng (mục "Bài học").

| File | Khi nào đọc |
| --- | --- |
| [versions.md](versions.md) | Chọn target framework, DLL tham chiếu, `.bundle` theo phiên bản |
| [transactions-and-locking.md](transactions-and-locking.md) | Mọi code đọc / ghi bản vẽ |
| [entities.md](entities.md) | Tạo / sửa Line, Polyline, Hatch, Text, Block, Dimension; lọc đối tượng |
| [commands-and-ui.md](commands-and-ui.md) | `[CommandMethod]`, nhập liệu, palette, ribbon |
| [data-storage.md](data-storage.md) | Lưu dữ liệu TP-Arch vào bản vẽ |
| [excel-com.md](excel-com.md) | Excel đang mở (Soi / Bám theo Excel) |
| [pitfalls.md](pitfalls.md) | Lỗi khó hiểu: không thấy entity, `eLockViolation`, NETLOAD thất bại... — đọc ĐẦU TIÊN khi gặp lỗi |
