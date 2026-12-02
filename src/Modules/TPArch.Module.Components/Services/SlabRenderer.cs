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
    /// Vẽ sàn (R3c, spec docs/specs/components/slabs.md). Một sàn = BlockReference tại GỐC, block có tên <c>TPA_SAN_…</c> (ADR-0011 I5, + thuộc
    /// tính ẩn tại nhãn) chứa biên (polyline kín) +
    /// nhãn "S1 · S120 · +3.600" (toạ độ bản vẽ, như tường). MOVE / ROTATE của AutoCAD gộp vào biên khi đọc (<see cref="SlabReader"/>).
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
            Fill(blockId, slab);
            ComponentBlocks.AddAttributeDefinitions(_tr, _db, blockId, ComponentAttributeTags.Slab, slab.Label.ToPoint3d());
            var reference = new BlockReference(Point3d.Origin, blockId);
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

        /// <summary>Vẽ lại sàn (block riêng có tên <c>TPA_SAN_…</c>, ADR-0011 I5); bản COPY của AutoCAD → sàn mới (mã mới).</summary>
        public void Update(BlockReference reference, Slab slab)
        {
            if (ComponentBlocks.IsCopy(_tr, _db, reference, o => SlabReader.TryRead(_tr, o) != null))
            {
                slab.Id = ComponentObjects.NewId();
            }

            string code = TypeCode(slab);
            if (reference.IsDynamicBlock)
            {
                // Người dùng tự đổi block sàn thành block động → giữ block, chỉ ghi dữ liệu (02/12).
                ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.SlabValues(slab, code));

                // Bản chèn giữ nguyên biến đổi → dữ liệu ghi theo toạ độ block (bộ đọc nhân lại biến đổi, không cộng dồn).
                Slab local = JsonCodec.Deserialize<Slab>(JsonCodec.Serialize(slab));
                Matrix3d inverse = reference.BlockTransform.Inverse();
                local.Boundary = Transform(slab.Points, inverse).Select(p => new SlabVertex(p.X, p.Y)).ToList();
                local.Label = Transform(new[] { slab.Label }, inverse)[0];
                EnvelopeStore.Write(_tr, reference, SlabStorage.Serializer.Wrap(local));
                Fingerprints.Stamp(_tr, reference, slab.Id, BimKinds.Slab);
                return;
            }

            ObjectId blockId = ComponentBlocks.Prepare(_tr, _db, reference, ComponentObjects.BlockName(ComponentObjects.SlabPrefix, code, slab.Id),
                ComponentObjects.SlabPrefix, BlockComment);
            Fill(blockId, slab);
            ComponentShapes.Forget(_tr, blockId);
            ComponentBlocks.AddAttributeDefinitions(_tr, _db, blockId, ComponentAttributeTags.Slab, slab.Label.ToPoint3d());
            reference.Normal = Vector3d.ZAxis;
            reference.Position = Point3d.Origin;
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer();
            ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.SlabValues(slab, code));
            EnvelopeStore.Write(_tr, reference, SlabStorage.Serializer.Wrap(slab));
            Fingerprints.Stamp(_tr, reference, slab.Id, BimKinds.Slab);
            reference.RecordGraphicsModified(true);
        }

        public void Erase(BlockReference reference)
        {
            ObjectId blockId = reference.BlockTableRecord;
            reference.Erase();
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

        private void Fill(ObjectId blockId, Slab slab)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            Polyline outline = EntityFactory.CreateArcPolyline(slab.Points, true); // biên theo tường / dầm cong: cung thật (G5b)
            Add(block, outline);

            double height = SettingsRules.TextHeight(_scales.Settings(_settings, slab.LevelId)); // tỷ lệ tầng (B6c2)
            string code = SlabRules.Find(_types, slab.TypeId)?.Code ?? string.Empty;
            var text = new DBText();
            Add(block, text);
            text.TextString = SlabRules.LabelText(slab, code);
            text.Height = height > 0 ? height : 250;
            text.HorizontalMode = TextHorizontalMode.TextCenter;
            text.VerticalMode = TextVerticalMode.TextVerticalMid;
            text.Position = slab.Label.ToPoint3d();
            text.AlignmentPoint = slab.Label.ToPoint3d();
            text.AdjustAlignment(_db);
        }

        private void Add(BlockTableRecord block, Entity entity)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = Layer();
            _tr.AppendTo(block, entity);
            entity.SetByLayer();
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

    /// <summary>Đọc sàn (tpa.slab); biến đổi của BlockReference (MOVE / ROTATE / MIRROR) gộp vào biên + nhãn.</summary>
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

            Slab slab;
            try
            {
                slab = SlabStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }

            // Biên sàn người dùng sửa thẳng trong block (BEDIT / REFEDIT) → theo hình đó (02/12).
            List<Vector2> drawn = ComponentShapes.Read(tr, reference.BlockTableRecord).Outline;
            if (!reference.IsDynamicBlock && drawn.Count >= 3 && !SameShape(drawn, slab.Points))
            {
                slab.Boundary = (Polyline2.SignedArea(drawn) < 0 ? Enumerable.Reverse(drawn) : drawn).Select(p => new SlabVertex(p.X, p.Y)).ToList();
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

        /// <summary>Cùng hình: diện tích bằng nhau và mọi đỉnh của hình này nằm trên biên hình kia (cung chia dây cung khác nhau vẫn bằng).</summary>
        private static bool SameShape(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b) =>
            Math.Abs(Math.Abs(Polyline2.SignedArea(a)) - Math.Abs(Polyline2.SignedArea(b))) <= Math.Max(1000, Math.Abs(Polyline2.SignedArea(b)) * 1e-4)
            && a.All(p => Polyline2.Segments(b, true).Any(s => s.DistanceTo(p) <= 2));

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
