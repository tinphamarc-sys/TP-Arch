using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Vẽ sàn (R3c, spec docs/specs/components/slabs.md). Một sàn = BlockReference tại GỐC, block <c>*U</c> chứa biên (polyline kín) +
    /// nhãn "S1 · S120 · +3.600" (toạ độ bản vẽ, như tường). MOVE / ROTATE của AutoCAD gộp vào biên khi đọc (<see cref="SlabReader"/>).
    /// </summary>
    internal sealed class SlabRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly IReadOnlyList<SlabType> _types;
        private ObjectId _layer;

        public SlabRenderer(Transaction tr, Database db, ProjectSettings settings, IReadOnlyList<SlabType> types)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _types = types ?? Array.Empty<SlabType>();
        }

        public ObjectId Create(Slab slab)
        {
            ObjectId blockId = CreateBlock();
            Fill(blockId, slab);
            var reference = new BlockReference(Point3d.Origin, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer();
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            EnvelopeStore.Write(_tr, reference, SlabStorage.Serializer.Wrap(slab));
            return id;
        }

        public void Update(BlockReference reference, Slab slab)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(id => !id.IsErased) > 1)
            {
                reference.BlockTableRecord = CreateBlock();
            }
            else
            {
                block.UpgradeOpen();
                foreach (ObjectId id in block)
                {
                    _tr.GetObject(id, OpenMode.ForWrite).Erase();
                }
            }

            Fill(reference.BlockTableRecord, slab);
            reference.Normal = Vector3d.ZAxis;
            reference.Position = Point3d.Origin;
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer();
            EnvelopeStore.Write(_tr, reference, SlabStorage.Serializer.Wrap(slab));
            reference.RecordGraphicsModified(true);
        }

        public void Erase(BlockReference reference)
        {
            ObjectId blockId = reference.BlockTableRecord;
            reference.Erase();
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            if (block.IsAnonymous && block.GetBlockReferenceIds(true, false).Cast<ObjectId>().All(id => id.IsErased))
            {
                block.UpgradeOpen();
                block.Erase();
            }
        }

        /// <summary>
        /// Nét biên cho "bấm trong vùng": tim tường + trục dầm CÙNG TẦNG trong không gian hiện tại (tường chưa có tầng cũng tính), và
        /// độ kéo dài đầu nét = bề dày tường lớn nhất (tường vẽ theo mép).
        /// </summary>
        public static (List<Segment2> Lines, double Extend) BoundaryLines(Transaction tr, Database db, string levelId)
        {
            var lines = new List<Segment2>();
            double extend = 0;
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                if (WallStorage.IsWall(envelope))
                {
                    Wall wall;
                    try
                    {
                        wall = WallStorage.Serializer.Unwrap(envelope!);
                    }
                    catch (System.Exception)
                    {
                        continue;
                    }

                    if (wall.LevelId.Length > 0 && levelId.Length > 0 && wall.LevelId != levelId)
                    {
                        continue;
                    }

                    List<Vector2> path = Transform(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), reference.BlockTransform);
                    if (path.Count < 2)
                    {
                        continue;
                    }

                    List<Vector2> center = Polyline2.Offset(path, wall.Closed, wall.CenterOffset, 4 * Math.Max(wall.Thickness, 1));
                    lines.AddRange(Polyline2.Segments(center, wall.Closed));
                    extend = Math.Max(extend, wall.Thickness);
                }
                else if (BeamStorage.IsBeam(envelope) && BeamReader.TryRead(tr, reference) is Beam beam && beam.LevelId == levelId)
                {
                    Vector2 n = beam.Direction.PerpendicularLeft() * beam.Offset;
                    lines.Add(new Segment2(beam.Start + n, beam.End + n));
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

        private ObjectId CreateBlock()
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            ObjectId id = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);
            return id;
        }

        private void Fill(ObjectId blockId, Slab slab)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            Polyline outline = EntityFactory.CreatePolyline(slab.Points, true);
            Add(block, outline);

            double height = SettingsRules.TextHeight(_settings);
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
                _layer = SymbolTables.EnsureLayer(_tr, _db, definition.Layer, definition.Color);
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
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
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
