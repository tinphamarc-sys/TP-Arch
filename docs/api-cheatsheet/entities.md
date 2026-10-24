# Entity: tạo, sửa, lọc

Mọi ví dụ nằm trong `db.Run(tr => { ... })`. Đơn vị mm.

## Layer

```csharp
ObjectId layerId = SymbolTables.EnsureLayer(tr, db, "TPA-WALL", 7);
entity.LayerId = layerId;   // dùng LayerId, không gán bằng tên
```

## Polyline (tim / mép tường)

```csharp
var pl = new Polyline();
pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0);       // index, điểm, bulge, độ rộng đầu, độ rộng cuối
pl.AddVertexAt(1, new Point2d(3000, 0), 0, 0, 0);
pl.Closed = false;
tr.AppendToCurrentSpace(db, pl);
```

Bulge = tan(góc cung / 4); 0 = đoạn thẳng, 1 = nửa đường tròn. `pl.GetSegmentType(i)` cho biết thẳng hay cung.

## Hatch — thứ tự bắt buộc

```csharp
var hatch = new Hatch();
tr.AppendToCurrentSpace(db, hatch);           // 1. append TRƯỚC
hatch.SetDatabaseDefaults();
hatch.SetHatchPattern(HatchPatternType.PreDefined, "ANSI31");
hatch.PatternScale = 50;
hatch.Associative = false;
// 2. rồi mới thêm vòng biên — dùng vòng polyline bằng dữ liệu, không cần entity biên:
var vertices = new Point2dCollection { new Point2d(0, 0), new Point2d(3000, 0), new Point2d(3000, 110), new Point2d(0, 110), new Point2d(0, 0) };
var bulges = new DoubleCollection { 0, 0, 0, 0, 0 };
hatch.AppendLoop(HatchLoopTypes.Outermost | HatchLoopTypes.Polyline, vertices, bulges);
hatch.EvaluateHatch(true);
```

## Text

```csharp
var text = new DBText
{
    TextString = "T-1.2",
    Height = 250,
    HorizontalMode = TextHorizontalMode.TextCenter,
    VerticalMode = TextVerticalMode.TextVerticalMid,
};
text.AlignmentPoint = new Point3d(x, y, 0);     // đặt SAU khi đặt Mode
tr.AppendToCurrentSpace(db, text);
```

MText: `Contents` dùng `\P` để xuống dòng.

## Block ẩn danh (hình vẽ của đối tượng TP-Arch)

```csharp
var blockTable = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
var definition = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };   // "*U" = ẩn danh
ObjectId definitionId = blockTable.Add(definition);
tr.AddNewlyCreatedDBObject(definition, true);
// thêm nét / hatch vào definition: definition.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true);
var reference = new BlockReference(Point3d.Origin, definitionId);
tr.AppendToCurrentSpace(db, reference);
```

## Dimension

```csharp
var dim = new AlignedDimension(p1, p2, dimLinePoint, null, db.Dimstyle);
tr.AppendToCurrentSpace(db, dim);
```

## Sửa / xóa

```csharp
var ent = (Entity)tr.GetObject(id, OpenMode.ForWrite);
ent.TransformBy(Matrix3d.Displacement(new Vector3d(500, 0, 0)));
ent.Erase();
```

## Lọc nhanh trên bản vẽ lớn

```csharp
// Lọc ngay khi người dùng chọn
var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LWPOLYLINE") });
PromptSelectionResult psr = ed.GetSelection(filter);

// Duyệt không gian: lọc theo lớp trước khi mở đối tượng
RXClass polylineClass = RXObject.GetClass(typeof(Polyline));
foreach (ObjectId id in space)
{
    if (!id.ObjectClass.IsDerivedFrom(polylineClass)) continue;   // không tốn GetObject
    var pl = (Polyline)tr.GetObject(id, OpenMode.ForRead);
}
```

## Jig (kéo thả xem trước)

`EntityJig` cho một entity, `DrawJig` cho nhiều entity (vd. xem trước cả hai mép tường + hatch).
Sau `ed.Drag(jig)` trả `PromptStatus.OK` mới mở transaction để append.
