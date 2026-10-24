# Transaction và khóa document

## Dùng helper của TP-Arch (TPArch.Cad.AutoCAD.DatabaseExtensions)

```csharp
// Trong [CommandMethod] bình thường — document đã được AutoCAD khóa sẵn
Database db = doc.Database;
db.Run(tr =>
{
    var line = new Line(p1, p2);
    line.LayerId = SymbolTables.EnsureLayer(tr, db, "TPA-WALL", 7);
    tr.AppendToCurrentSpace(db, line);
});

// Ngoài command context (palette, sự kiện, lệnh CommandFlags.Session) — tự khóa
doc.RunLocked(tr => { /* ... */ });
```

Helper luôn `Commit` khi xong; nếu có exception thì không Commit → AutoCAD hủy mọi thay đổi trong transaction.

## 5 quy tắc vàng

1. **Commit**: transaction bị dispose mà chưa Commit = hủy toàn bộ. Triệu chứng: lệnh chạy không lỗi nhưng bản vẽ không đổi.
2. **Entity mới**: `AppendEntity` rồi `AddNewlyCreatedDBObject(entity, true)` (helper `AppendToCurrentSpace` làm cả hai).
   Không bọc entity đã append trong `using`.
3. **Khóa document** khi chạy ngoài command context:

   | Ngữ cảnh | Tự khóa? |
   | --- | --- |
   | `[CommandMethod("X")]` (mặc định Modal) | Có |
   | `[CommandMethod("X", CommandFlags.Session)]` | Không → `RunLocked` |
   | Click nút WPF / palette | Không — và TP-Arch quy định nút chỉ gọi lệnh, không ghi bản vẽ |
   | Sự kiện (`DocumentActivated`, `ObjectModified`...) | Không → `RunLocked` |
   | `Application.Idle` | Không → `RunLocked` |

4. **`using`** cho `Transaction`, `DocumentLock`, `ResultBuffer`, entity tạo bằng `new` mà KHÔNG append (vd. hình tạm).
5. **Lưu `ObjectId`, không lưu Entity**: Entity chỉ hợp lệ trong transaction đã mở nó. Cần lại thì mở transaction mới
   và `tr.GetObject(id, OpenMode...)`.

## Mở đối tượng

- `OpenMode.ForRead` khi chỉ đọc (nhanh hơn, tránh ghi nhầm); cần sửa thì `obj.UpgradeOpen()`.
- `eNotOpenForWrite` = mở ForRead rồi sửa. `eWasOpenForWrite` = mở cùng đối tượng ForWrite ở transaction lồng nhau →
  truyền `Transaction` xuống hàm con thay vì mở transaction mới.

## Luồng (thread)

AutoCAD database không thread-safe. **Không luồng nền nào được đụng AutoCAD** (kể cả qua Dispatcher).
Việc nặng: đọc dữ liệu ra kiểu Core trên luồng chính → tính toán (có thể ở luồng nền, chỉ dùng Core) → ghi kết quả trên luồng chính.
