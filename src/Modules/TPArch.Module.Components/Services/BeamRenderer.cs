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
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Vẽ dầm (R3b, spec docs/specs/components/beams.md). Một dầm = BlockReference ĐẶT TẠI ĐIỂM ĐẦU trục, xoay theo hướng dầm; block
    /// <c>*U</c> chứa các cạnh thân dầm NÉT ĐỨT (dầm nằm dưới sàn) ở toạ độ cục bộ, ĐÃ TRIM theo dầm khác + cột cùng tầng
    /// (<see cref="BeamRules.VisibleEdges"/>). Gọi trong transaction của lệnh; sau mọi thay đổi dầm / cột gọi <see cref="RetrimAll"/>.
    /// </summary>
    internal sealed class BeamRenderer
    {
        /// <summary>Nét đứt dài khoảng 3 mm trên giấy (acadiso.lin DASHED = 12,7 mm × tỷ lệ này × tỷ lệ bản vẽ).</summary>
        private const double DashPaperFactor = 0.25;
        private const string DashedLinetype = "DASHED";

        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private ObjectId _layer;
        private bool? _hasDashed;

        public BeamRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Tạo dầm mới (chưa trim — gọi <see cref="RetrimAll"/> sau khi thêm xong).</summary>
        public ObjectId Create(Beam beam)
        {
            ObjectId blockId = CreateBlock();
            Fill(blockId, beam, BeamRules.Edges(beam));

            var reference = new BlockReference(new Point3d(beam.X, beam.Y, 0), blockId);
            reference.SetDatabaseDefaults(_db);
            reference.Rotation = beam.Angle;
            reference.LayerId = Layer();
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            EnvelopeStore.Write(_tr, reference, BeamStorage.Serializer.Wrap(beam));
            return id;
        }

        /// <summary>Ghi dữ liệu + vẽ lại một dầm với các cạnh nhìn thấy <paramref name="visible"/> (toạ độ bản vẽ).</summary>
        public void Update(BlockReference reference, Beam beam, IReadOnlyList<Segment2> visible)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(id => !id.IsErased) > 1)
            {
                reference.BlockTableRecord = CreateBlock(); // COPY dùng chung block → tách
            }
            else
            {
                block.UpgradeOpen();
                foreach (ObjectId id in block)
                {
                    _tr.GetObject(id, OpenMode.ForWrite).Erase();
                }
            }

            Fill(reference.BlockTableRecord, beam, visible);
            reference.Normal = Vector3d.ZAxis;
            reference.Position = new Point3d(beam.X, beam.Y, 0);
            reference.Rotation = beam.Angle;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer();
            EnvelopeStore.Write(_tr, reference, BeamStorage.Serializer.Wrap(beam));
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
        /// Trim lại MỌI dầm trong không gian hiện tại: vật che của một dầm = thân các dầm khác + tiết diện cột CÙNG TẦNG. Dầm đã có
        /// dữ liệu mới trong <paramref name="changed"/> (theo handle) thì ghi dữ liệu đó. Trả về số dầm vẽ lại.
        /// </summary>
        public int RetrimAll(IReadOnlyDictionary<long, Beam>? changed = null)
        {
            List<BeamItem> beams = BeamReader.All(_tr, _db);
            if (changed != null)
            {
                foreach (BeamItem item in beams)
                {
                    if (changed.TryGetValue(item.Handle, out Beam? beam))
                    {
                        item.Beam = beam;
                    }
                }
            }

            List<ColumnItem> columns = ColumnReader.All(_tr, _db);
            var outlines = beams.Select(b => (Item: b, Corners: (IReadOnlyList<Vector2>)BeamRules.Corners(b.Beam), Box: Box(BeamRules.Corners(b.Beam)))).ToList();
            var columnOutlines = columns.Select(c => (Level: c.Column.LevelId, Outline: (IReadOnlyList<Vector2>)BeamRules.ColumnOutline(c.Column)))
                .Select(c => (c.Level, c.Outline, Box: Box(c.Outline))).ToList();

            foreach (var current in outlines)
            {
                string level = current.Item.Beam.LevelId;
                var obstacles = new List<IReadOnlyList<Vector2>>();
                foreach (var other in outlines)
                {
                    if (!ReferenceEquals(other.Item, current.Item) && other.Item.Beam.LevelId == level && Overlaps(current.Box, other.Box))
                    {
                        obstacles.Add(other.Corners);
                    }
                }

                foreach (var column in columnOutlines)
                {
                    if (column.Level == level && Overlaps(current.Box, column.Box))
                    {
                        obstacles.Add(column.Outline);
                    }
                }

                var reference = (BlockReference)_tr.GetObject(current.Item.Id, OpenMode.ForWrite, false, true);
                Update(reference, current.Item.Beam, BeamRules.VisibleEdges(current.Item.Beam, obstacles));
            }

            return beams.Count;
        }

        /// <summary>Vật che dùng để tính dài thông thủy của dầm: tiết diện cột cùng tầng.</summary>
        public static List<IReadOnlyList<Vector2>> ColumnObstacles(Transaction tr, Database db, string levelId) =>
            ColumnReader.All(tr, db).Where(c => c.Column.LevelId == levelId)
                .Select(c => (IReadOnlyList<Vector2>)BeamRules.ColumnOutline(c.Column)).ToList();

        private static (double MinX, double MinY, double MaxX, double MaxY) Box(IReadOnlyList<Vector2> points) =>
            (points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));

        private static bool Overlaps((double MinX, double MinY, double MaxX, double MaxY) a, (double MinX, double MinY, double MaxX, double MaxY) b) =>
            a.MinX <= b.MaxX + 1 && b.MinX <= a.MaxX + 1 && a.MinY <= b.MaxY + 1 && b.MinY <= a.MaxY + 1;

        private ObjectId CreateBlock()
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            ObjectId id = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);
            return id;
        }

        /// <summary>Thêm các cạnh (toạ độ bản vẽ) vào block, đổi sang toạ độ cục bộ của dầm (gốc = điểm đầu, trục X = hướng dầm).</summary>
        private void Fill(ObjectId blockId, Beam beam, IEnumerable<Segment2> segments)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            Vector2 origin = beam.Start;
            Vector2 Local(Vector2 p) => ColumnRules.Rotate(p - origin, -beam.Angle);
            bool dashed = HasDashed();
            double scale = DashPaperFactor * Math.Max(1, _settings.DrawingScale) / Math.Max(1e-6, _db.Ltscale);
            foreach (Segment2 segment in segments)
            {
                var line = EntityFactory.CreateLine(new Segment2(Local(segment.Start), Local(segment.End)));
                line.SetDatabaseDefaults(_db);
                line.LayerId = Layer();
                _tr.AppendTo(block, line);
                line.SetByLayer();
                if (dashed)
                {
                    line.Linetype = DashedLinetype;
                    line.LinetypeScale = scale;
                }
            }
        }

        private bool HasDashed()
        {
            if (_hasDashed.HasValue)
            {
                return _hasDashed.Value;
            }

            var table = (LinetypeTable)_tr.GetObject(_db.LinetypeTableId, OpenMode.ForRead);
            if (!table.Has(DashedLinetype))
            {
                try
                {
                    _db.LoadLineTypeFile(DashedLinetype, _db.Measurement == MeasurementValue.Metric ? "acadiso.lin" : "acad.lin");
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không có file .lin: vẽ nét liền.
                }
            }

            table = (LinetypeTable)_tr.GetObject(_db.LinetypeTableId, OpenMode.ForRead);
            _hasDashed = table.Has(DashedLinetype);
            return _hasDashed.Value;
        }

        private ObjectId Layer()
        {
            if (_layer.IsNull)
            {
                LayerDefinition definition = _settings.GetLayer(LayerIds.Beam);
                _layer = SymbolTables.EnsureLayer(_tr, _db, definition.Layer, definition.Color);
            }

            return _layer;
        }
    }

    /// <summary>Một dầm đọc từ bản vẽ.</summary>
    internal sealed class BeamItem
    {
        public BeamItem(ObjectId id, Beam beam)
        {
            Id = id;
            Beam = beam;
        }

        public ObjectId Id { get; }

        public long Handle => Id.Handle.Value;

        public Beam Beam { get; set; }
    }

    /// <summary>Đọc dầm từ BlockReference (tpa.beam) — điểm đầu = Position, hướng = Rotation (gộp MOVE / ROTATE của AutoCAD).</summary>
    internal static class BeamReader
    {
        public static Beam? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!BeamStorage.IsBeam(envelope))
            {
                return null;
            }

            Beam beam;
            try
            {
                beam = BeamStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }

            beam.X = reference.Position.X;
            beam.Y = reference.Position.Y;
            double rotation = reference.Normal.Z < 0 ? -reference.Rotation : reference.Rotation;
            if (reference.ScaleFactors.X < 0)
            {
                // MIRROR: trục X cục bộ đổi chiều → dầm đi ngược lại, phía trái / phải đổi chỗ.
                rotation += Math.PI;
                beam.Offset = -beam.Offset;
            }

            beam.Angle = ColumnRules.NormalizeAngle(rotation);
            return beam;
        }

        public static BeamItem? TryRead(Transaction tr, ObjectId id)
        {
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference))))
            {
                return null;
            }

            Beam? beam = TryRead(tr, tr.GetObject(id, OpenMode.ForRead));
            return beam is null ? null : new BeamItem(id, beam);
        }

        public static List<BeamItem> All(Transaction tr, Database db)
        {
            var result = new List<BeamItem>();
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (TryRead(tr, id) is BeamItem item)
                {
                    result.Add(item);
                }
            }

            return result;
        }
    }
}
