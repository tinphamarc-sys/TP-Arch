# Lưu dữ liệu TP-Arch trong bản vẽ

Quyết định: ADR-0002. Code: `TPArch.Core.Persistence` (thuần) + `TPArch.Cad.AutoCAD.EnvelopeStore` (ghi XRecord).

```csharp
// Khai báo một lần cho mỗi loại đối tượng
internal static class WallStorage
{
    public static readonly EnvelopeSerializer<Wall> Serializer =
        new EnvelopeSerializer<Wall>("tpa.wall", currentVersion: 1);
        // khi lên v2: new EnvelopeSerializer<Wall>("tpa.wall", 2).AddMigration(1, json => ...);
}

// Ghi
db.Run(tr =>
{
    var owner = (Entity)tr.GetObject(wallBlockRefId, OpenMode.ForWrite);
    EnvelopeStore.Write(tr, owner, WallStorage.Serializer.Wrap(wall));
});

// Đọc
Wall? wall = db.Run(tr =>
{
    var owner = (Entity)tr.GetObject(id, OpenMode.ForRead);
    DataEnvelope? envelope = EnvelopeStore.Read(tr, owner);
    return envelope?.Type == "tpa.wall" ? WallStorage.Serializer.Unwrap(envelope) : null;
});
```

## Kiểu dữ liệu

```csharp
[DataContract]
public sealed class Wall
{
    [DataMember(Name = "name")] public string Name { get; set; } = "";
    [DataMember(Name = "thickness")] public double Thickness { get; set; }
}
```

- Luôn đặt `Name` cho `DataMember`: đổi tên property không làm hỏng bản vẽ cũ.
- Thêm trường mới có giá trị mặc định hợp lý → không cần tăng version. Đổi tên / đổi nghĩa / xóa trường → tăng version + migration + test.

## Ghi chú

- XData (giới hạn 16 KB / entity) chỉ dùng cho cờ nhỏ; dữ liệu chính dùng XRecord.
- Dictionary dữ liệu chung của bản vẽ (cài đặt dự án): Named Objects Dictionary, khóa bắt đầu bằng `TPA_`.
- Dữ liệu của một ĐỊNH NGHĨA block (mẫu đồ, 23/12): `EnvelopeStore.WriteKey` lên `BlockTableRecord` — đi theo block khi copy sang file khác; kiểm bằng accoreconsole 2021.
- Dictionary mồ côi (không gắn vào NOD hoặc đối tượng) bị xóa khi lưu file.
