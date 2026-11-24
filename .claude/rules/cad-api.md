---
paths:
  - "src/Cad/**/*.cs"
  - "src/Host/**/*.cs"
  - "src/Modules/**/*.cs"
---

# Quy tắc code gọi AutoCAD API

Mẫu code chi tiết: `docs/api-cheatsheet/` (đọc `pitfalls.md` đầu tiên khi gặp lỗi lạ).

- Ghi bản vẽ chỉ qua `db.Run(tr => ...)` (trong lệnh) hoặc `doc.RunLocked(tr => ...)` (ngoài lệnh). Không tự viết
  `StartTransaction` / `Commit` rời rạc.
- CHỈ ĐỌC ngoài lệnh (sự kiện, palette, Idle) → `doc.ReadOnly(tr => ...)` (OpenCloseTransaction, không khóa). KHÔNG `RunLocked` / `LockDocument` để đọc:
  mỗi lần khóa ngoài lệnh AutoCAD ghi một bước UNDO rỗng → Ctrl+Z phải bấm nhiều lần (AGENTS.md mục 20).
- Entity mới: `tr.AppendToCurrentSpace(db, entity)`. Không bọc entity đã append trong `using`.
- Gán layer bằng `LayerId` từ `SymbolTables.EnsureLayer`, không gán bằng tên.
- Chỉ lưu `ObjectId` / handle giữa các transaction; không giữ `Entity`, `DBObject`, `Transaction` trong field.
- `using` cho `ResultBuffer`, `DocumentLock`, entity tạm không append.
- Mỗi file chứa `[CommandMethod]` phải có `[assembly: CommandClass(typeof(...))]`. Tên lệnh lấy từ hằng `<Module>CommandNames`.
- Thân lệnh bọc `try/catch (System.Exception)`: ghi log + `ed.WriteMessage` tiếng Việt. Không để exception thoát ra AutoCAD.
- Luôn kiểm tra `PromptStatus` sau mỗi lần hỏi người dùng; ESC = thoát êm, không báo lỗi.
- Đổi biến hệ thống → lưu giá trị cũ, trả lại trong `finally`.
- Nút palette / ribbon: chỉ gửi lệnh (`ICommandSender` / `CommandInvoker.Send`). Không mở transaction trong ViewModel hay click handler.
- Không gọi AutoCAD từ luồng nền / `Task.Run` / Dispatcher. Không dùng `Autodesk.AutoCAD.Internal.*`.
- Đối tượng COM (Excel) → `Marshal.ReleaseComObject` trong `finally`.
- Code chỉ chạy trên một phiên bản: `#if ACAD2021` / `#if NET8_0_OR_GREATER`. Ưu tiên API có trên cả 2021 và 2026.
- Logic tính toán (hình học, khối lượng, đặt tên) KHÔNG viết ở đây — đưa vào `src/Core` và viết test.
- Sửa được một lỗi AutoCAD khó → thêm một dòng vào mục "Bài học" của `docs/api-cheatsheet/pitfalls.md`.
- Tự do vẽ (AGENTS.md mục 29): vẽ lại KHÔNG đặt lại chỗ người dùng đã dời — thuộc tính: `ToolBlocks.MovedAttributes` trước khi đổi rồi `SetAttributes(…, moved)`; ATTDEF hiện
  `LockPositionInBlock = false`; dời bản chèn có thuộc tính bằng `TransformBy(Matrix3d.Displacement(…))`, không gán `Position`. Dim: AGENTS.md mục 30.
