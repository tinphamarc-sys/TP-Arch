using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Chú thích tự động của một mặt bằng (R6b, spec docs/specs/project/annotations.md): bộ dim (3 lớp mỗi phía, dim AutoCAD thật theo
    /// kiểu dim mẫu M-Dim_1.&lt;tỷ lệ&gt;) và bộ tag (mã kiểu tường có khung, mã kiểu cửa). Block đặt tại gốc + góc của lưới, nội dung toạ độ lưới,
    /// đọc tường thuộc lưới đó (tâm nằm trong khung bao lưới). ⟳ = vẽ lại, bám lưới nếu người dùng dời mặt bằng.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Lưới có khung bao chứa điểm (toàn cục), kèm id block lưới.</summary>
        public (ObjectId Id, PlacedGrid Grid)? GridAt(Vector2 point)
        {
            foreach (var entry in AllGrids())
            {
                if (ViewRules.Contains(entry.Grid, GridRenderer.BubbleRadius(_base, entry.Grid), point))
                {
                    return entry;
                }
            }

            return null;
        }

        /// <summary>Mọi block lưới cấp ngoài cùng của Model.</summary>
        public List<(ObjectId Id, PlacedGrid Grid)> PlanGrids() => AllGrids().ToList();

        public ObjectId CreateAnnotation(AnnotationSet set, bool dims, PlacedGrid placed)
        {
            BlockTableRecord block = NewBlock();
            var reference = new BlockReference(placed.Origin.ToPoint3d(), block.ObjectId) { Rotation = placed.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(dims ? LayerIds.Dim : LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            FillAnnotation(block, set, dims, placed);
            EnvelopeStore.Write(_tr, reference, (dims ? AnnotationStorage.DimSets : AnnotationStorage.TagSets).Wrap(set));
            return id;
        }

        /// <summary>
        /// Bộ dim CHỈ HÌNH (không dữ liệu bộ dim) vẽ vào <paramref name="owner"/> theo tỷ lệ <see cref="PlacedGrid.Scale"/> của <paramref name="placed"/> — bản chép có tỷ lệ
        /// riêng (kịch bản B6c3). Trả đoạn thò trục cần cho dim ở tỷ lệ đó (người gọi vẽ lưới chỉ hình theo) — không cảnh báo "chạy lại Dim tự động".
        /// </summary>
        internal GridOverhangNeeds AddPlainDims(BlockTableRecord owner, AnnotationSet set, PlacedGrid placed)
        {
            BlockTableRecord block = NewBlock();
            var reference = new BlockReference(placed.Origin.ToPoint3d(), block.ObjectId) { Rotation = placed.Angle };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Dim);
            _tr.AppendTo(owner, reference);
            reference.SetByLayer();
            var needs = new GridOverhangNeeds();
            _plainDimNeeds = needs;
            try
            {
                FillAnnotation(block, set, true, placed);
            }
            finally
            {
                _plainDimNeeds = null;
            }

            return needs;
        }

        /// <summary>Đang vẽ bộ dim chỉ hình (<see cref="AddPlainDims"/>): đoạn thò cần ghi vào đây, không vào <see cref="DimOverhangNeeds"/>, không cảnh báo.</summary>
        private GridOverhangNeeds? _plainDimNeeds;

        /// <summary>Vẽ lại theo mô hình + bám vị trí / góc lưới. Lưới đã xóa → giữ nguyên + cảnh báo.</summary>
        public void UpdateAnnotation(BlockReference reference, AnnotationSet set, bool dims)
        {
            PlacedGrid? placed = GridByHandle(set.GridHandle);
            if (placed is null)
            {
                Warnings.Add((dims ? "Bộ dim" : "Bộ tag") + " tự động: lưới trục của mặt bằng đã bị xóa — xóa bộ này hoặc tạo lại.");
                return;
            }

            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            int users = block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(i => !i.IsErased);
            if (users > 1)
            {
                block = NewBlock();
                reference.BlockTableRecord = block.ObjectId;
            }
            else
            {
                Clear(block);
            }

            reference.Position = placed.Origin.ToPoint3d();
            reference.Rotation = placed.Angle;
            reference.ScaleFactors = new Scale3d(1);
            FillAnnotation(block, set, dims, placed);
            EnvelopeStore.Write(_tr, reference, (dims ? AnnotationStorage.DimSets : AnnotationStorage.TagSets).Wrap(set));
            reference.RecordGraphicsModified(true);
        }

        private void FillAnnotation(BlockTableRecord block, AnnotationSet set, bool dims, PlacedGrid placed)
        {
            using (AtScale(placed.Scale)) // B6c: dim / tag theo tỷ lệ của lưới (= tỷ lệ tầng)
            {
                FillAnnotationAtScale(block, set, dims, placed);
            }
        }

        private void FillAnnotationAtScale(BlockTableRecord block, AnnotationSet set, bool dims, PlacedGrid placed)
        {
            List<Wall> walls = PlanWalls(placed);
            if (dims)
            {
                FillDims(block, set, placed.System, walls); // G2b: theo nhóm song song (lưới vuông góc: y hệt trước)
            }
            else
            {
                FillTags(walls, set, placed); // block bộ tag để trống: tag là block có thuộc tính đặt riêng ngoài Model (ADR-0010)
            }
        }

        private void FillDims(BlockTableRecord block, AnnotationSet set, GridSystem local, List<Wall> walls)
        {
            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            List<SectionSolid> solids = walls.SelectMany(SectionSolids.FromWallFinished).ToList(); // dim tới mặt lớp vữa (24/11)
            double space = _settings.Dim.Spacing(scale);
            var options = new GridLayoutOptions { Tolerances = _settings.Grid };
            List<DimChain> chains = AnnotationRules.DimChains(local, solids, space, set.Sides, options);
            List<FanDim> fans = AnnotationRules.FanDims(local, space, options); // G4: quạt = dim góc, cung = dim bán kính
            if (local.Axes.Any(a => string.IsNullOrEmpty(a.Group)))
            {
                Warnings.Add("Dim tự động: trục lẻ (trục phụ, trục xoay quanh nút, nét CAD lẻ) không có dim — dim tay nếu cần.");
            }

            ObjectId style = EnsureDimStyle(scale);
            ObjectId layer = Layer(LayerIds.Dim);
            double foot = space; // chân đường gióng dài 1 × dimspace về phía công trình (người dùng 24/10)
            double t = DimStyles.TextHeight(_tr, style, TextHeight); // cỡ chữ THẬT của kiểu dim (kiểu có sẵn trong bản vẽ có thể khác mẫu)
            GridOverhangNeeds need = AnnotationRules.RequiredAxisOverhangs(local, chains, space, options);
            AnnotationRules.RequiredFanOverhangs(local, fans, space, need, options);
            if (_plainDimNeeds != null)
            {
                _plainDimNeeds.Raise(need);
            }
            else
            {
                DimOverhangNeeds.Raise(need);
            }

            if (_plainDimNeeds is null && need.Short(local, AnnotationRules.Merge))
            {
                Warnings.Add("Dim tự động: đoạn thò trục chưa đủ để dim nằm trong bóng trục — chạy lại ⊢ Dim tự động để tool tự chỉnh đoạn thò.");
            }

            foreach (DimChain chain in chains)
            {
                // Chữ "trên" đường dim theo DIMTAD: dim ngang → +Y, dim đứng (xoay 90°) → −X — trong khung của chuỗi (dim xiên: khung nhóm, G2b).
                double rotation = (chain.Horizontal ? 0 : Math.PI / 2) + chain.FrameAngle;
                Vector2 up = TPArch.Core.Geometry.Angles.Direction(rotation + (Math.PI / 2));
                List<(double At, int Row)> texts = AnnotationRules.DimTextPositions(chain.Stations, t);
                for (int i = 0; i + 1 < chain.Stations.Count; i++)
                {
                    double a = chain.Stations[i];
                    double b = chain.Stations[i + 1];
                    double mid = (a + b) / 2;
                    double footAt = chain.Line + (chain.Toward * foot);
                    var dimension = new RotatedDimension(rotation, chain.Local(a, footAt).ToPoint3d(), chain.Local(b, footAt).ToPoint3d(),
                        chain.Local(mid, chain.Line).ToPoint3d(), string.Empty, style);
                    Add(block, dimension, layer);
                    dimension.DimensionStyle = style; // SetDatabaseDefaults (trong Add) đã đặt về kiểu dim hiện hành
                    dimension.Dimtix = true; // số luôn giữa hai đường gióng — AutoCAD không tự đẩy số ra ngoài đoạn hẹp (ảnh thử 24/10)
                    (double at, int row) = texts[i];
                    if (row > 0 || Math.Abs(at - mid) > AnnotationRules.Merge)
                    {
                        // Đoạn ngắn: số đặt ra ngoài / lên hàng 2 (AnnotationRules.DimTextPositions), không kèm leader, không dời đường dim.
                        Vector2 position = chain.Local(at, chain.Line) + (up * ((0.8 * scale) + (t / 2) + (row * t * 1.2)));
                        dimension.Dimtmove = 2;
                        dimension.TextPosition = position.ToPoint3d();
                    }

                    // Dựng ngay khối hình của dim: bản vẽ kịch bản chép bộ dim trong CÙNG lượt ⟳ cần khung bao của nó.
                    dimension.RecomputeDimensionBlock(true);
                }
            }

            foreach (FanDim fan in fans)
            {
                Dimension dimension = fan.Angular
                    ? new Point3AngularDimension(fan.Center.ToPoint3d(), fan.A.ToPoint3d(), fan.B.ToPoint3d(), fan.At.ToPoint3d(), string.Empty, style)
                    : (Dimension)new AlignedDimension(fan.A.ToPoint3d(), fan.B.ToPoint3d(), fan.At.ToPoint3d(), string.Empty, style);
                Add(block, dimension, layer);
                dimension.DimensionStyle = style;
                dimension.RecomputeDimensionBlock(true);
            }
        }

        /// <summary>
        /// Tag của một mặt bằng (spec tags-v2 T1 + T3, ADR-0010): xóa các tag bộ này vẽ lần trước (<see cref="AnnotationSet.TagHandles"/>) rồi chèn
        /// mỗi tag thành MỘT block có thuộc tính đặt riêng ngoài Model, toạ độ thật theo lưới — người không có TP-Arch bấm đúp sửa được chữ.
        /// </summary>
        private void FillTags(List<Wall> walls, AnnotationSet set, PlacedGrid placed)
        {
            EraseTags(set);
            List<WallType> wallTypes = ReadWallTypes();
            List<DoorType> doorTypes = ReadDoorTypes();
            ObjectId wallLayer = Layer(LayerIds.WallTag);
            ObjectId doorLayer = Layer(LayerIds.DoorTag);
            double t = TextHeight;
            TagSymbolSettings symbols = _settings.TagSymbols ?? new TagSymbolSettings();

            // Tag tường: một tag mỗi mặt tường liền, phía trong nhà (T1); ký hiệu theo hồ sơ Tiêu chuẩn (T3).
            if (set.TagsWalls)
            {
                foreach (TagPlacement tag in AnnotationRules.WallTags(walls, w => WallCode(w, wallTypes), t, HalfDepth(symbols.Wall)))
                {
                    if (!AnnotationRules.ApplyOverride(tag, set.OverrideFor(tag.SourceId)))
                    {
                        continue; // đối tác xóa tag này, người dùng đã chấp nhận (ADR-0011)
                    }

                    WallType? type = tag.Wall is null ? null : WallTypeRules.Find(wallTypes, tag.Wall.TypeId);
                    var values = TagSymbolRules.WallValues(tag.Text, tag.Wall?.Thickness ?? 0, type?.Description);
                    InsertTag(set, placed, tag, wallLayer, symbols.Wall, values);
                }
            }

            // Tag cửa: phía không mở cánh; tường ngoài → phía trong nhà (không đè số dim). Cửa sổ / vách kính dùng ký hiệu cửa sổ.
            if (set.TagsDoors)
            {
                foreach (TagPlacement door in AnnotationRules.OpeningTags(walls, o =>
                    DoorTypeRules.Find(doorTypes, o.TypeId)?.Code ?? (string.IsNullOrWhiteSpace(o.Name) ? string.Empty : o.Name), t,
                    Math.Max(HalfDepth(symbols.Door), HalfDepth(symbols.Window))))
                {
                    if (!AnnotationRules.ApplyOverride(door, set.OverrideFor(door.SourceId)))
                    {
                        continue;
                    }

                    WallOpening? opening = door.Opening;
                    DoorType? type = opening is null ? null : DoorTypeRules.Find(doorTypes, opening.TypeId);
                    string kind = TagSymbolRules.OpeningKind(OpeningSymbol(opening, type));
                    var values = opening is null
                        ? TagSymbolRules.OpeningValues(door.Text, 0, 0, 0, null)
                        : TagSymbolRules.OpeningValues(door.Text, opening.Width, opening.Height, opening.SillHeight, type?.Description);
                    InsertTag(set, placed, door, doorLayer, symbols.For(kind), values);
                }
            }
        }

        /// <summary>Bỏ hẳn một bộ dim / tag (vd. bộ thứ hai trên lưới chồng vừa gộp): tag của bộ + block reference bộ.</summary>
        internal void DropAnnotation(BlockReference reference, AnnotationSet set, bool dims)
        {
            if (!dims)
            {
                EraseTags(set);
            }

            reference.UpgradeOpen();
            reference.Erase();
        }

        /// <summary>Xóa các tag bộ này vẽ lần trước (chỉ đối tượng còn đúng là tag của bộ này — handle cũ có thể đã thành thứ khác).</summary>
        private void EraseTags(AnnotationSet set)
        {
            foreach (long handle in set.TagHandles)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                    || !(_tr.GetObject(id, OpenMode.ForRead) is BlockReference reference) || reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (!AnnotationStorage.IsTagItem(envelope))
                {
                    continue;
                }

                try
                {
                    if (AnnotationStorage.TagItems.Unwrap(envelope!).SetId != set.Id)
                    {
                        continue;
                    }
                }
                catch (System.Exception)
                {
                    continue; // hỏng / bản mới hơn: để nguyên
                }

                reference.UpgradeOpen();
                reference.Erase();
            }

            set.TagHandles.Clear();
        }

        /// <summary>Nửa bề sâu (vuông góc tường) của ký hiệu, đo trên giá trị mẫu — để tag đứng hở mặt tường.</summary>
        private double HalfDepth(TagSymbol symbol) =>
            TagSymbolRules.Layout(symbol, TagSymbolRules.Rows(symbol, TagSymbolRules.SampleValues), TextHeight).HalfHeight;

        /// <summary>Kiểu ký hiệu thật của lỗ mở: riêng của cửa → của kiểu cửa → của loại cửa trong Cài đặt → đoán theo id loại.</summary>
        private string OpeningSymbol(WallOpening? opening, DoorType? type)
        {
            if (opening is null)
            {
                return DoorSymbol.Door1;
            }

            if (!string.IsNullOrEmpty(opening.Symbol))
            {
                return opening.Symbol;
            }

            if (!string.IsNullOrEmpty(type?.Symbol))
            {
                return type!.Symbol;
            }

            string? category = _settings.FindDoorType(opening.DoorTypeId)?.Symbol;
            return string.IsNullOrEmpty(category) ? DoorSymbol.Guess(opening.DoorTypeId) : category!;
        }

        /// <summary>
        /// Chèn một tag: block có thuộc tính (định nghĩa theo hình, <see cref="EnsureTagBlock"/>) tại vị trí thật, xoay theo tag, mỗi dòng một thuộc
        /// tính điền chữ; gắn <see cref="TagItem"/> để ⟳ tìm lại và bản vẽ kịch bản chép theo lưới.
        /// </summary>
        private void InsertTag(AnnotationSet set, PlacedGrid placed, TagPlacement tag, ObjectId layer, TagSymbol symbol, IReadOnlyDictionary<string, string> values)
        {
            List<TagRowContent> rows = TagSymbolRules.Rows(symbol, values);
            if (rows.Count == 0)
            {
                rows.Add(new TagRowContent(tag.Text, 1, "MA", "Mã"));
            }

            // Chữ đối tác sửa tay mà người dùng đã chấp nhận (TagOverride) thay chữ tính từ mô hình.
            TagOverride? manual = set.OverrideFor(tag.SourceId);
            if (manual != null && manual.Texts.Count > 0)
            {
                rows = rows.Select(r => manual.TextFor(r.Tag) is string text ? new TagRowContent(text, r.Scale, r.Tag, r.Prompt) : r).ToList();
            }

            TagSymbolLayout shape = TagSymbolRules.Layout(symbol, rows, TextHeight);
            ObjectId definitionId = EnsureTagBlock(shape);
            (Vector2 at, double rotation) = AnnotationRules.ToWorld(tag, placed.Origin, placed.Angle);
            var reference = new BlockReference(at.ToPoint3d(), definitionId) { Rotation = rotation };
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = layer;
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();

            var definition = (BlockTableRecord)_tr.GetObject(definitionId, OpenMode.ForRead);
            foreach (ObjectId entityId in definition)
            {
                if (!(_tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition attributeDefinition) || attributeDefinition.Constant)
                {
                    continue;
                }

                var attribute = new AttributeReference();
                attribute.SetAttributeFromBlock(attributeDefinition, reference.BlockTransform);
                TagRowLayout? row = shape.Rows.FirstOrDefault(r => string.Equals(r.Tag, attributeDefinition.Tag, StringComparison.OrdinalIgnoreCase));
                attribute.TextString = row?.Text ?? string.Empty;
                reference.AttributeCollection.AppendAttribute(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
                if (!attribute.IsDefaultAlignment)
                {
                    attribute.AdjustAlignment(_db); // chữ căn giữa: tính lại vị trí sau khi đổi chữ
                }
            }

            EnvelopeStore.Write(_tr, reference, AnnotationStorage.TagItems.Wrap(new TagItem { SetId = set.Id, GridHandle = set.GridHandle }));
            Fingerprints.Stamp(_tr, reference, TagIds.Make(set.Id, tag.SourceId), BimKinds.Tag); // vân tay để quét file đối tác (ADR-0011)
            set.TagHandles.Add(id.Handle.Value);
        }

        /// <summary>
        /// Định nghĩa block có thuộc tính cho một hình tag (tên <see cref="TagSymbolRules.BlockName"/> — cùng hình dùng lại). Nét trên layer 0
        /// (theo layer của tag), mỗi dòng một ATTDEF căn giữa, có lời nhắc tiếng Việt.
        /// </summary>
        private ObjectId EnsureTagBlock(TagSymbolLayout shape)
        {
            string name = TagSymbolRules.BlockName(shape);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            ObjectId found = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                return found;
            }

            table.UpgradeOpen();
            var block = new BlockTableRecord { Name = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Real(_tr, _db, name), Origin = Point3d.Origin, Comments = "TP-Arch: ký hiệu tag (block có thuộc tính)" };
            ObjectId blockId = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);

            void AddToBlock(Entity entity)
            {
                entity.SetDatabaseDefaults(_db);
                entity.LayerId = _db.LayerZero;
                EntityFactory.ReadableText(_tr, _db, entity); // file đối tác: kiểu chữ hiện hành không có chữ Việt
                block.AppendEntity(entity);
                _tr.AddNewlyCreatedDBObject(entity, true);
            }

            if (shape.Outline.Count > 1)
            {
                var outline = new Polyline();
                for (int i = 0; i < shape.Outline.Count; i++)
                {
                    outline.AddVertexAt(i, new Point2d(shape.Outline[i].X, shape.Outline[i].Y), shape.Bulges[i], 0, 0);
                }

                outline.Closed = true;
                AddToBlock(outline);
            }

            if (shape.CircleRadius > 0)
            {
                AddToBlock(new Circle(Point3d.Origin, Vector3d.ZAxis, shape.CircleRadius));
            }

            if (shape.EllipseA > 0 && shape.EllipseB > 0)
            {
                AddToBlock(new Ellipse(Point3d.Origin, Vector3d.ZAxis, new Vector3d(shape.EllipseA, 0, 0), shape.EllipseB / shape.EllipseA, 0, Math.PI * 2));
            }

            foreach (Segment2 line in shape.Dividers)
            {
                AddToBlock(EntityFactory.CreateLine(line));
            }

            foreach (TagRowLayout row in shape.Rows)
            {
                var attribute = new AttributeDefinition
                {
                    Tag = row.Tag,
                    Prompt = row.Prompt,
                    TextString = row.Text,
                    Height = row.Height,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                    LockPositionInBlock = true,
                };
                AddToBlock(attribute);
                attribute.Position = row.Center.ToPoint3d();
                attribute.AlignmentPoint = row.Center.ToPoint3d();
                attribute.AdjustAlignment(_db);
            }

            return blockId;
        }

        /// <summary>Kiểu dim mẫu theo tỷ lệ (M-Dim_1.&lt;tỷ lệ&gt; — người dùng chốt 11/11); bản vẽ có sẵn kiểu cùng tên → dùng nguyên.</summary>
        private ObjectId EnsureDimStyle(double scale) => DimStyles.Ensure(_tr, _db, _settings.Dim?.Style ?? new DimStyleSpec(), scale);

        /// <summary>Tường có tâm (đoạn đầu) nằm trong khung bao của lưới — đổi sang toạ độ lưới.</summary>
        private List<Wall> PlanWalls(PlacedGrid placed)
        {
            var result = new List<Wall>();
            Func<Vector2, bool> inside = ViewRules.Containment(placed, GridRenderer.BubbleRadius(_base, placed)); // khung bao tính một lần
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve)); // tường nét rời: nét tim (ADR-0021)
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(_tr, _db)) // + block nhóm (ADR-0022)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass) && !id.ObjectClass.IsDerivedFrom(curveClass))
                {
                    continue;
                }

                var reference = (Entity)_tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (!WallStorage.IsWall(envelope))
                {
                    continue;
                }

                Wall wall;
                try
                {
                    wall = WallStorage.Serializer.Unwrap(envelope!);
                }
                catch (System.Exception)
                {
                    continue;
                }

                List<SectionSolid> solids = SectionSolids.FromWall(wall);
                if (solids.Count == 0 || !inside(solids[0].Centroid))
                {
                    continue;
                }

                Wall local = WallStorage.Clone(wall);
                local.Path = wall.Path.Select(v =>
                {
                    Vector2 p = ToLocal(new Vector2(v.X, v.Y), placed.Origin, placed.Angle);
                    return new WallVertex(p.X, p.Y, v.Bulge);
                }).ToList();
                result.Add(local);
            }

            return result;
        }

        /// <summary>
        /// Khoảng chừa dưới lưới cho dim tự động phía dưới của mặt bằng có lưới <paramref name="gridHandle"/> (toạ độ lưới, mm) — để tên
        /// bản vẽ không đè lên dim. 0 nếu lưới chưa có bộ dim hoặc bộ dim không có phía dưới.
        /// </summary>
        /// <summary>Mã tag của tường: mã kiểu; kiểu đã xóa / chưa có kiểu → "T" + dày.</summary>
        private static string WallCode(Wall wall, List<WallType> wallTypes) =>
            WallTypeRules.Find(wallTypes, wall.TypeId)?.Code ?? "T" + wall.Thickness.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Đoạn thò trục vừa khít dim của từng nhóm, lớn nhất trong các bộ dim đã vẽ bằng renderer này (mm; null = đầu không có dim).</summary>
        internal GridOverhangNeeds DimOverhangNeeds { get; } = new GridOverhangNeeds();

        internal double BottomDimReserve(long gridHandle)
        {
            PlacedGrid? placed = GridByHandle(gridHandle);
            AnnotationSet? set = placed is null
                ? null
                : ViewReader.All(_tr, _db).DimSets.Select(s => s.Set).FirstOrDefault(s => s.GridHandle == gridHandle);
            if (set is null || (set.Sides ?? DimSides.All).IndexOf(DimSides.Bottom, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return 0;
            }

            double radius = GridRenderer.BubbleRadius(_settings);
            List<SectionSolid> solids = PlanWalls(placed!).SelectMany(SectionSolids.FromWallFinished).ToList(); // dim tới mặt lớp vữa (24/11)
            double scale = _settings.DrawingScale > 0 ? _settings.DrawingScale : 100;
            List<DimChain> chains = AnnotationRules.DimChains(placed!.System, solids, _settings.Dim.Spacing(scale), set.Sides,
                new GridLayoutOptions { Tolerances = _settings.Grid });
            (Vector2 gmin, _) = ViewRules.GridBounds(placed.System, radius);
            List<FanDim> fans = AnnotationRules.FanDims(placed.System, _settings.Dim.Spacing(scale), new GridLayoutOptions { Tolerances = _settings.Grid });
            return AnnotationRules.BottomReserve(chains, fans, gmin.Y, TextHeight); // G7: chừa cả dim quạt / cung
        }

        internal PlacedGrid? GridByHandle(long handle)
        {
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
            {
                return null;
            }

            return GridReader.TryRead(_tr, _tr.GetObject(id, OpenMode.ForRead));
        }

        internal List<WallType> ReadWallTypes()
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(_tr, _db, WallTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, WallTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<WallType> types = WallTypeStorage.Serializer.Unwrap(envelope).Types;
                    if (types.Count > 0)
                    {
                        return types;
                    }
                }
                catch (System.Exception)
                {
                    // Hỏng / bản mới hơn: mặc định.
                }
            }

            return WallTypeRules.Defaults(_settings);
        }

        private List<DoorType> ReadDoorTypes()
        {
            DataEnvelope? envelope = EnvelopeStore.ReadNamed(_tr, _db, DoorTypeStorage.Key);
            if (envelope != null && string.Equals(envelope.Type, DoorTypeStorage.DataType, StringComparison.Ordinal))
            {
                try
                {
                    List<DoorType> types = DoorTypeStorage.Serializer.Unwrap(envelope).Types;
                    if (types.Count > 0)
                    {
                        return types;
                    }
                }
                catch (System.Exception)
                {
                    // Hỏng / bản mới hơn: mặc định.
                }
            }

            return DoorTypeRules.Defaults(_settings);
        }
    }
}
