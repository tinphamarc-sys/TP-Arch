# Entity: tạo, sửa, lọc

Mọi ví dụ nằm trong `db.Run(tr => { ... })`. Đơn vị mm.

## Layer

```csharp
ObjectId layerId = SymbolTables.EnsureLayer(tr, db, "TPA-WALL", 7);
entity.LayerId = layerId;   // dùng LayerId, không gán bằng tên
```

- `LayerTableRecord` KHÔNG có độ giãn nét (linetype scale): chỉ có LTSCALE của bản vẽ và `Entity.LinetypeScale` từng nét. Độ giãn nét "theo layer" của ⚙ Tiêu chuẩn
  (17/12) = hệ số lưu ở XData `TPA_LTF` của layer, nhân vào nét tool lúc thêm (`LayerLinetypeScales.ApplyNew` trong `AppendTo` / `AppendToCurrentSpace`). Chỗ tool tự đặt độ
  giãn theo tỷ lệ → `LayerLinetypeScales.Set(tr, entity, base)`, đừng gán `entity.LinetypeScale = …` trần (mất hệ số layer).
- Gán `layer.XData = new ResultBuffer(new TypedValue(1001, app))` (chỉ tên RegApp) = XÓA XData của app đó trên đối tượng.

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

## Table (bảng thống kê / danh mục — ADR-0011 I7d; đo trên AutoCAD 2021 ngày 26/12)

Dùng chung qua `TPArch.Cad.AutoCAD.Interop.ToolTables` (Create / Render) — không tự viết lại. Những chỗ AutoCAD làm khác tài liệu (nét, lề, cỡ chữ ô trống,
thêm bớt hàng cột, lưu rồi mở lại): `docs/specs/interop/README.md` mục "Bảng: sửa tay".

```csharp
var table = new Table();
table.SetDatabaseDefaults(db);
table.TableStyle = db.Tablestyle;
table.Position = topLeft;                       // góc trái TRÊN (bảng chảy xuống)
tr.AppendToCurrentSpace(db, table);             // append TRƯỚC khi ghi XRecord / đổ ô
table.SetSize(rows, columns);
table.Columns[c].Width = w; table.Rows[r].Height = h;
Cell cell = table.Cells[r, c];
cell.TextString = "…";                          // chữ TRƯỚC, cỡ chữ SAU: ghi chữ trống là ô mất cỡ chữ
cell.TextStyleId = db.Textstyle; cell.TextHeight = 250; cell.Alignment = CellAlignment.MiddleCenter;
table.MergeCells(CellRange.Create(table, 0, 0, 0, columns - 1));   // hàng tiêu đề (gộp SAU khi đổ chữ)
table.Cells[r, c].Borders.Top.LineWeight = LineWeight.LineWeight018;   // từng ô: đặt cho cả CellRange thì ô nào trong vùng cũng bị kẻ
table.GenerateLayout(); table.RecomputeTableBlock(true);
bool covered = table.Cells[r, c].GetMergeRange() is CellRange m && (m.TopRow != r || m.LeftColumn != c);   // Cell.IsMerged chỉ đúng ở ô đầu vùng gộp
string text = TableText.Read(table.Cells[r, c].TextString);   // GetTextString(IgnoreMtextFormat) nuốt mất \ { } của người dùng
```

`Table` KẾ THỪA `BlockReference` → mọi vòng lặp `is BlockReference` / `IsDerivedFrom(BlockReference)` cũng gặp bảng (lọc theo dữ liệu TPA_DATA);
`BlockTableRecord` của Table là block ẩn danh `*T…` (không so tên block trong vân tay — `TableObjects.BlockName`).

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
