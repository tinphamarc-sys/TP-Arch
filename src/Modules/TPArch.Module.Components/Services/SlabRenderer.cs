using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Vẽ sàn (R3c, spec docs/specs/components/slabs.md). Một sàn = BlockReference, khối riêng <c>TPA_SAN_…</c> (ADR-0011 I5, + thuộc tính ẩn) chứa biên (polyline kín) + nhãn "S1 · S120 · +3.600".
    /// Người dùng dời / xoay bản chèn thì bản chèn ở nguyên thế đó: biên, nhãn, dữ liệu ghi theo toạ độ TRONG KHỐI nên không phải vẽ lại gì. Lật / phóng thì phép đó chuyển vào nội dung khối
    /// (<see cref="Straighten"/>), hình không đổi. Tool chỉ sửa tại chỗ nét biên và chữ nhãn; mọi thứ khác trong khối là của người dùng.
    /// </summary>
    internal sealed class SlabRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly LevelAnnotationScale _scales;
        private readonly IReadOnlyList<SlabType> _types;
        private ObjectId _layer;

        public SlabRenderer(Transaction tr, Database db, ProjectSettings settings, IReadOnlyList<SlabType> types)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _scales = new LevelAnnotationScale(tr, db);
            _types = types ?? Array.Empty<SlabType>();
        }

        public ObjectId Create(Slab slab) => Create(slab, ObjectId.Null);

        /// <summary>Tạo sàn mới trong <paramref name="spaceId"/> (Null = không gian hiện tại).</summary>
        public ObjectId Create(Slab slab, ObjectId spaceId)
        {
            string code = TypeCode(slab);
            ObjectId blockId = ComponentBlocks.Create(_tr, _db, ComponentObjects.BlockName(ComponentObjects.SlabPrefix, code, slab.Id), BlockComment);
            Point3d at = slab.Label.ToPoint3d();
            ((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite)).Origin = at; // điểm chèn nằm ngay nhãn: STRETCH, tay nắm, bắt điểm Insert không phải tìm ở gốc toạ độ
            Fill(blockId, slab, code, true);
            ComponentBlocks.AddAttributeDefinitions(_tr, _db, blockId, ComponentAttributeTags.Slab, at);
            var reference = new BlockReference(at, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer();
            ObjectId id = spaceId.IsNull
                ? _tr.AppendToCurrentSpace(_db, reference)
                : _tr.AppendTo((BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite), reference);
            reference.SetByLayer();
            ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.SlabValues(slab, code));
            EnvelopeStore.Write(_tr, reference, SlabStorage.Serializer.Wrap(slab));
            Fingerprints.Stamp(_tr, reference, slab.Id, BimKinds.Slab);
            return id;
        }

        /// <summary>
        /// Vẽ lại sàn theo <paramref name="slab"/> (toạ độ bản vẽ, từ <see cref="SlabReader"/>); bản COPY của AutoCAD → sàn mới (mã mới, khối riêng). Không khác gì → không đụng tới (AGENTS mục 33).
        /// </summary>
        public void Update(BlockReference reference, Slab slab)
        {
            bool copy = ComponentBlocks.IsCopy(_tr, _db, reference, o => SlabReader.TryRead(_tr, o) != null);
            if (copy)
            {
                slab.Id = ComponentObjects.NewId();
            }

            string code = TypeCode(slab);
            if (SlabReader.TryRead(_tr, reference) is Slab shown && SlabRules.RigidTurn(shown, slab) is double turn)
            {
                ComponentBlocks.Carry(_tr, reference, shown.Label, 0, slab.Label, turn); // áp file đối tác: cả miếng dời / xoay → dời bản chèn, trong khối không phải vẽ lại
            }

            if (reference.IsDynamicBlock)
            {
                // Người dùng tự đổi block sàn thành block động → giữ block, chỉ ghi dữ liệu (02/12). Bản chèn giữ nguyên biến đổi → dữ liệu ghi theo toạ độ block (bộ đọc nhân lại biến đổi, không cộng dồn).
                Write(reference, ToBlock(reference, slab), code, copy);
                return;
            }

            ObjectId blockId = ToolBlocks.Own(_tr, _db, reference, ComponentObjects.BlockName(ComponentObjects.SlabPrefix, code, slab.Id), ComponentObjects.SlabPrefix, BlockComment);
            bool redrawn = Straighten(reference, blockId);
            Slab local = ToBlock(reference, slab);
            redrawn |= Fill(blockId, local, code, false);
            if (redrawn)
            {
                ComponentShapes.Forget(_tr, blockId);
                _tr.ForWriting(reference).RecordGraphicsModified(true);
            }

            ToolBlocks.EnsureAttributeDefinitions(_tr, _db, blockId, ComponentAttributeTags.Slab, ((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead)).Origin);
            Write(reference, local, code, redrawn || copy);
        }

        private void Write(BlockReference reference, Slab local, string code, bool always)
        {
            DataEnvelope data = SlabStorage.Serializer.Wrap(local);
            Dictionary<string, string> values = ComponentObjects.SlabValues(local, code);
            if (always || !ComponentBlocks.UpToDate(_tr, reference, data, values, Layer()))
            {
                ComponentBlocks.Write(_tr, reference, data, values, local.Id, BimKinds.Slab, Layer());
            }
        }

        /// <summary>Sàn theo toạ độ trong khối; số nào không lệch so với dữ liệu đang lưu thì lấy đúng số đang lưu (nhân đi nhân lại không sinh sai số lẻ).</summary>
        private Slab ToBlock(BlockReference reference, Slab slab)
        {
            Slab local = slab.Clone();
            Matrix3d transform = reference.BlockTransform;
            if (!transform.IsEqualTo(Matrix3d.Identity) && Math.Abs(transform.GetDeterminant()) > 1e-9)
            {
                Matrix3d inverse = transform.Inverse();
                List<Vector2> points = Transform(slab.Points, inverse);
                if (Polyline2.SignedArea(points) < 0)
                {
                    points.Reverse();
                }

                local.Boundary = points.Select(p => new SlabVertex(p.X, p.Y)).ToList();
                local.Label = Transform(new[] { slab.Label }, inverse)[0];
            }

            if (EnvelopeStore.Read(_tr, reference) is DataEnvelope envelope && SlabStorage.IsSlab(envelope) && SlabReader.Stored(envelope) is Slab stored)
            {
                if (stored.Boundary.Count == local.Boundary.Count && stored.Points.Zip(local.Points, (a, b) => a.DistanceTo(b)).All(d => d <= SameNumber))
                {
                    local.Boundary = stored.Boundary;
                }

                if (stored.Label.DistanceTo(local.Label) <= SameNumber)
                {
                    local.Label = stored.Label;
                }
            }

            return local;
        }

        /// <summary>Lệch dưới mức này (mm) là sai số nhân ma trận, không phải sửa.</summary>
        private const double SameNumber = 1e-4;

        /// <summary>
        /// Bản chèn bị lật (MIRROR) hoặc phóng (SCALE) → chuyển phép đó vào NỘI DUNG khối, bản chèn chỉ còn chỗ + góc: hình trên bản vẽ không đổi một nét, mà lần sau đọc, trim, áp file đối tác khỏi phải xét
        /// lật / phóng. Chữ nhãn phóng theo và luôn đọc xuôi. Trả true nếu đã đổi.
        /// </summary>
        private bool Straighten(BlockReference reference, ObjectId blockId)
        {
            if (!ComponentBlocks.Distorted(reference))
            {
                return false;
            }

            Matrix3d old = reference.BlockTransform;
            Vector2 zero = Point3d.Origin.TransformBy(old).ToVector2();
            Vector2 x = new Point3d(1, 0, 0).TransformBy(old).ToVector2() - zero;
            Vector2 y = new Point3d(0, 1, 0).TransformBy(old).ToVector2() - zero;
            double area = x.Cross(y);
            Content content = Read(blockId);
            double tilt = content.Label?.Rotation ?? 0;
            Vector2 along = (x * Math.Cos(tilt)) + (y * Math.Sin(tilt));
            if (along.Length < 1e-9 || Math.Abs(area) < 1e-12)
            {
                return false; // khối bị bẹp thành nét: không có thế nào để đưa về
            }

            double height = Math.Abs(area) / along.Length;
            if (area < 0 && (along.X < -1e-9 || (Math.Abs(along.X) <= 1e-9 && along.Y < 0)))
            {
                along = -along; // lật: chữ không chổng ngược
            }

            if (content.Label is DBText label && Math.Abs(height - 1) > 1e-9)
            {
                _tr.ForWriting(label).Height = label.Height * height;
            }

            ComponentBlocks.Straighten(_tr, _tr.ForWriting(reference), reference.Position, ColumnRules.NormalizeAngle(along.Angle - tilt), content.Others);
            return true;
        }

        /// <summary>Thứ có trong khối sàn: nét biên (đa giác kín lớn nhất), chữ nhãn (chữ đầu tiên), còn lại là của người dùng (+ định nghĩa thuộc tính).</summary>
        private sealed class Content
        {
            public Polyline? Outline { get; set; }

            public DBText? Label { get; set; }

            public List<Entity> Others { get; } = new List<Entity>();
        }

        /// <summary>Người dùng kéo góc, cạnh, nhãn sàn (tay nắm, STRETCH): sửa đúng nét biên / chữ đó trong khối; dữ liệu nhận lại ở bước đồng bộ sau lệnh.</summary>
        /// <param name="loop">Biên mới (toạ độ trong khối); null = biên giữ nguyên.</param>
        /// <param name="labelMove">Nhãn dời bao nhiêu (toạ độ trong khối); null = nhãn đứng yên.</param>
        public static void Reshape(Transaction tr, ObjectId blockId, IReadOnlyList<BulgePoint>? loop, Vector2? labelMove)
        {
            Content content = Read(tr, blockId);
            if (loop != null && content.Outline is Polyline outline)
            {
                PolylineShapes.SetLoop(tr.ForWriting(outline), loop);
            }

            if (labelMove is Vector2 move && content.Label is DBText label)
            {
                tr.ForWriting(label).TransformBy(Matrix3d.Displacement(new Vector3d(move.X, move.Y, 0)));
            }
        }

        private Content Read(ObjectId blockId) => Read(_tr, blockId);

        private static Content Read(Transaction tr, ObjectId blockId)
        {
            var content = new Content();
            double area = 0;
            var all = new List<Entity>();
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                {
                    continue;
                }

                all.Add(entity);
                if (content.Label is null && entity is DBText text && !(entity is AttributeDefinition))
                {
                    content.Label = text;
                }
                else if (entity is Polyline polyline && polyline.NumberOfVertices >= 2 && (polyline.Closed || polyline.StartPoint.DistanceTo(polyline.EndPoint) < 0.5) && Math.Abs(polyline.Area) > area)
                {
                    area = Math.Abs(polyline.Area);
                    content.Outline = polyline;
                }
            }

            content.Others.AddRange(all.Where(e => !ReferenceEquals(e, content.Outline) && !ReferenceEquals(e, content.Label)));
            return content;
        }

        public void Erase(BlockReference reference)
        {
            ObjectId blockId = reference.BlockTableRecord;
            _tr.ForWriting(reference).Erase();
            ComponentBlocks.PurgeUnused(_tr, blockId, ComponentObjects.SlabPrefix);
        }

        /// <summary>
        /// Nét biên cho "bấm trong vùng": tim tường + trục dầm CÙNG TẦNG trong không gian hiện tại (tường chưa có tầng cũng tính), và
        /// độ kéo dài đầu nét = bề dày tường lớn nhất (tường vẽ theo mép).
        /// </summary>
        public static (List<Segment2> Lines, double Extend) BoundaryLines(Transaction tr, Database db, string levelId)
        {
            var lines = new List<Segment2>();
            double extend = 0;
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass curveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, db, db.CurrentSpaceId)) // + block nhóm (ADR-0022)
            {
                bool isReference = id.ObjectClass.IsDerivedFrom(referenceClass);
                if (!isReference && !id.ObjectClass.IsDerivedFrom(curveClass))
                {
                    continue;
                }

                var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (entity.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, entity);
                if (WallStorage.IsWall(envelope))
                {
                    Wall wall;
                    try
                    {
                        // Tường nét rời (nét tim, ADR-0021) hoặc block tường cũ — phép dời / xoay đã gộp vào đường vẽ.
                        if (!TPArch.Cad.AutoCAD.Walls.WallEntities.TryRead(tr, entity, out wall))
                        {
                            continue;
                        }
                    }
                    catch (System.Exception)
                    {
                        continue;
                    }

                    if (wall.LevelId.Length > 0 && levelId.Length > 0 && wall.LevelId != levelId)
                    {
                        continue;
                    }

                    List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                    if (path.Count < 2)
                    {
                        continue;
                    }

                    List<Vector2> center = Polyline2.Offset(path, wall.Closed, wall.CenterOffset, 4 * Math.Max(wall.Thickness, 1));
                    lines.AddRange(Polyline2.Segments(center, wall.Closed));
                    extend = Math.Max(extend, wall.Thickness);
                }
                else if (isReference && BeamStorage.IsBeam(envelope) && BeamReader.TryRead(tr, (BlockReference)entity) is Beam beam && beam.LevelId == levelId)
                {
                    lines.AddRange(Polyline2.Segments(BeamRules.AxisPoints(beam, beam.Offset), false)); // dầm cong: dây cung (G5b)
                    extend = Math.Max(extend, beam.Width);
                }
            }

            return (lines, extend);
        }

        internal static List<Vector2> Transform(IReadOnlyList<Vector2> points, Matrix3d transform)
        {
            if (transform.IsEqualTo(Matrix3d.Identity))
            {
                return points.ToList();
            }

            return points.Select(p => new Point3d(p.X, p.Y, 0).TransformBy(transform)).Select(p => new Vector2(p.X, p.Y)).ToList();
        }

        private const string BlockComment = "TP-Arch: sàn (block có thuộc tính — dữ liệu BIM trên block reference)";

        private string TypeCode(Slab slab) => SlabRules.Find(_types, slab.TypeId)?.Code ?? string.Empty;

        /// <summary>
        /// Biên + nhãn trong khối đúng theo <paramref name="slab"/> (toạ độ trong khối), sửa NGAY TRÊN nét và chữ đang có: màu, layer, kiểu chữ, chỗ chữ người dùng chỉnh khi mở khối còn nguyên. Người dùng tự
        /// gõ chữ khác / phóng chữ / xóa chữ thì để yên (<see cref="SlabRules.NextLabel"/>). Trả true nếu có gì đổi.
        /// </summary>
        /// <param name="fresh">Khối vừa tạo, chưa có gì.</param>
        private bool Fill(ObjectId blockId, Slab slab, string code, bool fresh)
        {
            Content content = fresh ? new Content() : Read(blockId);
            bool changed = false;
            List<BulgePoint> loop = ArcFit.Compress(slab.Points, true); // biên theo tường / dầm cong: cung thật (G5b)
            if (content.Outline is null)
            {
                Add(blockId, EntityFactory.CreatePolyline(loop, true));
                changed = true;
            }
            else
            {
                changed |= Restyle(content.Outline);
                if (!content.Outline.Closed || !(SlabReader.SameOutline(ComponentShapes.Points(content.Outline), slab.Points) || SameLoop(PolylineShapes.Loop(content.Outline), loop)))
                {
                    Polyline outline = _tr.ForWriting(content.Outline);
                    PolylineShapes.SetLoop(outline, loop);
                    outline.Closed = true;
                    outline.Plinegen = loop.Any(v => v.Bulge != 0);
                    changed = true;
                }
            }

            double height = SettingsRules.TextHeight(_scales.Settings(_settings, slab.LevelId)); // tỷ lệ tầng (B6c2)
            height = height > 0 ? height : 250;
            string wanted = SlabRules.LabelText(slab, code);
            if (fresh)
            {
                var text = new DBText();
                Add(blockId, text);
                text.TextString = wanted;
                text.Height = height;
                text.HorizontalMode = TextHorizontalMode.TextCenter;
                text.VerticalMode = TextVerticalMode.TextVerticalMid;
                text.Position = slab.Label.ToPoint3d();
                text.AlignmentPoint = slab.Label.ToPoint3d();
                text.AdjustAlignment(_db);
                changed = true;
            }
            else if (content.Label is DBText label)
            {
                changed |= Restyle(label);
                string shown = SlabRules.NextLabel(label.TextString, slab.LabelText, wanted);
                double size = SlabRules.NextLabelHeight(label.Height, slab.LabelHeight, height);
                Vector2 move = slab.Label - ComponentShapes.Anchor(label);
                if (!string.Equals(shown, label.TextString, StringComparison.Ordinal) || Math.Abs(size - label.Height) > 1e-6 || move.Length > SameNumber)
                {
                    DBText text = _tr.ForWriting(label);
                    if (move.Length > SameNumber)
                    {
                        text.TransformBy(Matrix3d.Displacement(new Vector3d(move.X, move.Y, 0)));
                    }

                    text.TextString = shown;
                    text.Height = size;
                    if (text.Justify != AttachmentPoint.BaseLeft)
                    {
                        text.AdjustAlignment(_db);
                    }

                    changed = true;
                }
            }

            slab.LabelText = wanted;
            slab.LabelHeight = height;
            return changed;
        }

        private static bool SameLoop(IReadOnlyList<BulgePoint> a, IReadOnlyList<BulgePoint> b) =>
            a.Count == b.Count && a.Zip(b, (p, q) => p.Point.DistanceTo(q.Point) <= SameNumber && Math.Abs(p.Bulge - q.Bulge) <= 1e-7).All(same => same);

        /// <summary>Nét của bản cũ nằm hẳn trên layer sàn, đổi màu / layer bản chèn không thấy gì → về layer 0, theo bản chèn. Người dùng đã chỉnh màu / layer trong khối thì để yên.</summary>
        private bool Restyle(Entity part)
        {
            if (part.LayerId != Layer() || part.ColorIndex != 256)
            {
                return false;
            }

            part = _tr.ForWriting(part);
            part.LayerId = _db.LayerZero;
            part.SetByBlock();
            return true;
        }

        /// <summary>Nét, chữ trong khối: layer 0, theo màu và layer của bản chèn — người dùng đổi màu / layer sàn là thấy ngay (AGENTS mục 37).</summary>
        private void Add(ObjectId blockId, Entity entity)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = _db.LayerZero;
            _tr.AppendTo((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), entity);
            entity.SetByBlock();
        }

        private ObjectId Layer()
        {
            if (_layer.IsNull)
            {
                LayerDefinition definition = _settings.FindLayer(LayerIds.Slab) ?? LayerIds.SlabFallback;
                _layer = SymbolTables.EnsureLayer(_tr, _db, definition);
            }

            return _layer;
        }
    }

    internal sealed class SlabItem
    {
        public SlabItem(ObjectId id, Slab slab)
        {
            Id = id;
            Slab = slab;
        }

        public ObjectId Id { get; }

        public long Handle => Id.Handle.Value;

        public Slab Slab { get; }
    }

    /// <summary>Đọc sàn (tpa.slab) ra toạ độ bản vẽ: biên + nhãn trong khối nhân với thế đứng của bản chèn (MOVE / ROTATE / MIRROR / SCALE).</summary>
    internal static class SlabReader
    {
        public static Slab? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!SlabStorage.IsSlab(envelope))
            {
                return null;
            }

            if (!(Stored(envelope!) is Slab slab))
            {
                return null;
            }

            // Biên, nhãn người dùng sửa thẳng trong block (BEDIT / REFEDIT, STRETCH, tay nắm) → theo hình đó (02/12).
            ComponentShapes.LocalShape shape = ComponentShapes.Read(tr, reference.BlockTableRecord);
            if (LabelMoved(reference, shape, slab))
            {
                slab.Label = shape.Label!.Value;
            }

            if (OutlineEdited(reference, shape, slab))
            {
                slab.Boundary = Turned(shape.Outline).Select(p => new SlabVertex(p.X, p.Y)).ToList();
            }

            Matrix3d transform = reference.BlockTransform;
            if (!transform.IsEqualTo(Matrix3d.Identity))
            {
                List<Vector2> points = SlabRenderer.Transform(slab.Points, transform);
                if (Polyline2.SignedArea(points) < 0)
                {
                    points.Reverse();
                }

                slab.Boundary = points.Select(p => new SlabVertex(p.X, p.Y)).ToList();
                slab.Label = SlabRenderer.Transform(new[] { slab.Label }, transform)[0];
            }

            return slab;
        }

        /// <summary>Dữ liệu đúng như đang lưu (toạ độ trong khối); hỏng / bản mới hơn → null.</summary>
        public static Slab? Stored(DataEnvelope envelope)
        {
            try
            {
                return SlabStorage.Serializer.Unwrap(envelope);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Hình trong khối khác dữ liệu đang lưu: người dùng vừa sửa nét biên / dời nhãn ngay trong khối.</summary>
        public static bool Reshaped(Transaction tr, BlockReference reference, DataEnvelope data) =>
            Stored(data) is Slab slab && ComponentShapes.Read(tr, reference.BlockTableRecord) is ComponentShapes.LocalShape shape && (LabelMoved(reference, shape, slab) || OutlineEdited(reference, shape, slab));

        private static bool LabelMoved(BlockReference reference, ComponentShapes.LocalShape shape, Slab slab) =>
            !reference.IsDynamicBlock && shape.Label is Vector2 label && label.DistanceTo(slab.Label) > SameSpot;

        /// <summary>Đỉnh theo ngược chiều kim đồng hồ như dữ liệu sàn.</summary>
        private static IReadOnlyList<Vector2> Turned(IReadOnlyList<Vector2> drawn) => Polyline2.SignedArea(drawn) < 0 ? drawn.Reverse().ToList() : drawn;

        /// <summary>Biên đang vẽ (cung chia dây cung) đúng là biên dữ liệu đọc ra từ chính nét đó → nét giữ nguyên, kể cả cung nhỏ hay cung lớn mà tool sẽ chia đỉnh khác.</summary>
        public static bool SameOutline(IReadOnlyList<Vector2> drawn, IReadOnlyList<Vector2> data) =>
            drawn.Count == data.Count && Turned(drawn).Zip(data, (a, b) => a.DistanceTo(b)).All(d => d <= SameSpot);

        /// <summary>
        /// So với biên đọc ra từ chính nét đó, rồi với đúng nét tool vẽ từ dữ liệu (cung nhận lại từ dây cung) → người dùng kéo một góc vài mm cũng nhận ra, còn cung chia dây cung khác nhau thì không nhầm.
        /// </summary>
        private static bool OutlineEdited(BlockReference reference, ComponentShapes.LocalShape shape, Slab slab)
        {
            if (reference.IsDynamicBlock || shape.Outline.Count < 3 || SameOutline(shape.Outline, slab.Points))
            {
                return false;
            }

            List<BulgePoint> drawn = ArcFit.Compress(slab.Points, true);
            return drawn.Count != shape.Loop.Count || drawn.Zip(shape.Loop, (a, b) => a.Point.DistanceTo(b.Point) > SameSpot || Math.Abs(a.Bulge - b.Bulge) > 1e-5).Any(different => different);
        }

        /// <summary>Lệch dưới mức này (mm) là sai số tính.</summary>
        private const double SameSpot = 0.01;

        public static SlabItem? TryRead(Transaction tr, ObjectId id)
        {
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference))))
            {
                return null;
            }

            Slab? slab = TryRead(tr, tr.GetObject(id, OpenMode.ForRead));
            return slab is null ? null : new SlabItem(id, slab);
        }

        public static List<SlabItem> All(Transaction tr, Database db)
        {
            var result = new List<SlabItem>();
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, db, db.CurrentSpaceId)) // + block nhóm (ADR-0022)
            {
                if (TryRead(tr, id) is SlabItem item)
                {
                    result.Add(item);
                }
            }

            return result;
        }
    }
}
