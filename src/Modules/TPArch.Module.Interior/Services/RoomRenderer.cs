using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Vẽ phòng (R4a, spec docs/specs/interior/rooms.md): BlockReference tại GỐC, block <c>*U</c> chỉ chứa TAG (3 dòng chữ tại điểm đặt) —
    /// biên phòng KHÔNG vẽ (bấm mép tường không chọn nhầm phòng); chọn tag → biên sáng tạm (<see cref="RoomHighlight"/>).
    /// </summary>
    internal sealed class RoomRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private ObjectId _layer;

        public RoomRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public ObjectId Create(Room room)
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);
            Fill(block, room);

            var reference = new BlockReference(Point3d.Origin, block.ObjectId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer();
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            EnvelopeStore.Write(_tr, reference, RoomStorage.Serializer.Wrap(room));
            return id;
        }

        public void Update(BlockReference reference, Room room)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(id => !id.IsErased) > 1)
            {
                var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
                block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
                table.Add(block);
                _tr.AddNewlyCreatedDBObject(block, true);
                reference.BlockTableRecord = block.ObjectId;
            }
            else
            {
                block.UpgradeOpen();
                foreach (ObjectId id in block)
                {
                    _tr.GetObject(id, OpenMode.ForWrite).Erase();
                }
            }

            Fill(block, room);
            reference.Normal = Vector3d.ZAxis;
            reference.Position = Point3d.Origin;
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer();
            EnvelopeStore.Write(_tr, reference, RoomStorage.Serializer.Wrap(room));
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
        /// Nét mặt tường cùng tầng (tường chưa có tầng cũng tính) + độ kéo dài = bề dày lớn nhất. Đọc envelope tpa.wall trực tiếp
        /// (module Tường không cần được tham chiếu), gộp MOVE / ROTATE chưa vẽ lại của BlockReference.
        /// </summary>
        public static (List<Segment2> Lines, double Extend) FaceLines(Transaction tr, Database db, string levelId)
        {
            var lines = new List<Segment2>();
            double extend = 0;
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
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

                if (wall.LevelId.Length > 0 && levelId.Length > 0 && wall.LevelId != levelId)
                {
                    continue;
                }

                Matrix3d transform = reference.BlockTransform;
                foreach (Segment2 line in RoomRules.FaceLines(wall))
                {
                    lines.Add(transform.IsEqualTo(Matrix3d.Identity) ? line : new Segment2(Apply(line.Start, transform), Apply(line.End, transform)));
                }

                extend = Math.Max(extend, wall.Thickness);
            }

            return (lines, extend);
        }

        /// <summary>Mọi tường trong không gian đang vẽ (đọc envelope tpa.wall) — để trừ cửa khỏi diện tích tường phòng (R6a).</summary>
        public static List<Wall> AllWalls(Transaction tr, Database db)
        {
            var result = new List<Wall>();
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, tr.GetObject(id, OpenMode.ForRead));
                if (!WallStorage.IsWall(envelope))
                {
                    continue;
                }

                try
                {
                    result.Add(WallStorage.Serializer.Unwrap(envelope!));
                }
                catch (System.Exception)
                {
                    // Tường hỏng dữ liệu: bỏ qua.
                }
            }

            return result;
        }

        internal static Vector2 Apply(Vector2 p, Matrix3d transform)
        {
            Point3d q = new Point3d(p.X, p.Y, 0).TransformBy(transform);
            return new Vector2(q.X, q.Y);
        }

        private void Fill(BlockTableRecord block, Room room)
        {
            double h = SettingsRules.TextHeight(_settings);
            if (!(h > 0))
            {
                h = 250;
            }

            IReadOnlyList<string> lines = RoomRules.TagLines(room);
            double[] heights = { h * 1.2, h, h * 0.85 };
            double gap = h * 0.45;
            double total = heights.Sum() + (gap * (lines.Count - 1));
            double y = room.LabelY + (total / 2);
            for (int i = 0; i < lines.Count; i++)
            {
                y -= heights[i] / 2;
                var text = new DBText();
                text.SetDatabaseDefaults(_db);
                text.LayerId = Layer();
                _tr.AppendTo(block, text);
                text.SetByLayer();
                text.TextString = lines[i];
                text.Height = heights[i];
                text.HorizontalMode = TextHorizontalMode.TextCenter;
                text.VerticalMode = TextVerticalMode.TextVerticalMid;
                var at = new Point3d(room.LabelX, y, 0);
                text.Position = at;
                text.AlignmentPoint = at;
                text.AdjustAlignment(_db);
                y -= (heights[i] / 2) + gap;
            }
        }

        private ObjectId Layer()
        {
            if (_layer.IsNull)
            {
                LayerDefinition definition = _settings.FindLayer(LayerIds.Room) ?? LayerIds.RoomFallback;
                _layer = SymbolTables.EnsureLayer(_tr, _db, definition.Layer, definition.Color);
            }

            return _layer;
        }
    }

    internal sealed class RoomItem
    {
        public RoomItem(ObjectId id, Room room)
        {
            Id = id;
            Room = room;
        }

        public ObjectId Id { get; }

        public long Handle => Id.Handle.Value;

        public Room Room { get; }
    }

    /// <summary>Đọc phòng (tpa.room); MOVE / ROTATE của BlockReference gộp vào điểm tag + biên.</summary>
    internal static class RoomReader
    {
        public static Room? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!RoomStorage.IsRoom(envelope))
            {
                return null;
            }

            Room room;
            try
            {
                room = RoomStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }

            Matrix3d transform = reference.BlockTransform;
            if (!transform.IsEqualTo(Matrix3d.Identity))
            {
                room.Label = RoomRenderer.Apply(room.Label, transform);
                List<Vector2> points = room.Points.Select(p => RoomRenderer.Apply(p, transform)).ToList();
                if (points.Count >= 3)
                {
                    RoomRules.SetBoundary(room, points);
                }
            }

            return room;
        }

        public static RoomItem? TryRead(Transaction tr, ObjectId id)
        {
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(BlockReference))))
            {
                return null;
            }

            Room? room = TryRead(tr, tr.GetObject(id, OpenMode.ForRead));
            return room is null ? null : new RoomItem(id, room);
        }

        public static List<RoomItem> All(Transaction tr, Database db)
        {
            var result = new List<RoomItem>();
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (TryRead(tr, id) is RoomItem item)
                {
                    result.Add(item);
                }
            }

            return result;
        }
    }
}
