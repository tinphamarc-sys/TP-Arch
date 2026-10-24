using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vẽ tường ra bản vẽ (spec wall-draw.md mục "Vẽ ra bản vẽ"). Một tường = một BlockReference tại gốc toạ độ, trỏ tới
    /// một block ẩn danh (*U) chứa hatch, mép, nắp đầu, tim, nét trát; dữ liệu JSON nằm trên BlockReference.
    /// Mọi nét sinh lại HOÀN TOÀN từ <see cref="Wall"/> (kể cả cửa) — sửa tường / cửa = đổi dữ liệu rồi gọi <see cref="Update"/>.
    /// Gọi bên trong transaction của lệnh.
    /// </summary>
    internal sealed class WallRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly Dictionary<string, ObjectId> _layers = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
        private readonly HashSet<string> _hatchPatterns;

        public WallRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _hatchPatterns = new HashSet<string>(HatchPatternCatalog.GetNames(db), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Cảnh báo không chặn việc vẽ (vật liệu không còn, mẫu hatch không có...). Lệnh in ra dòng lệnh.</summary>
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Tạo tường mới trong không gian hiện tại. Trả về ObjectId của BlockReference.</summary>
        public ObjectId Create(Wall wall)
        {
            WallShape shape = Compute(wall);
            ObjectId blockId = CreateBlock();
            Fill(blockId, wall, shape);

            var reference = new BlockReference(Point3d.Origin, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.WallEdge);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            EnvelopeStore.Write(_tr, reference, WallStorage.Serializer.Wrap(wall));
            return id;
        }

        /// <summary>Vẽ lại tường có sẵn theo dữ liệu <paramref name="wall"/> (BlockReference mở ForWrite).</summary>
        public void Update(BlockReference reference, Wall wall)
        {
            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            WallShape shape = Compute(wall);
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);

            // Người dùng COPY tường → nhiều BlockReference dùng chung một block: tách block riêng cho tường này.
            if (CountLiveReferences(block) > 1)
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

            Fill(reference.BlockTableRecord, wall, shape);

            // Biến đổi (move / rotate / mirror) đã được gộp vào wall.Path khi đọc (WallReader) → đặt lại về gốc.
            reference.Normal = Vector3d.ZAxis;
            reference.Position = Point3d.Origin;
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer(LayerIds.WallEdge);
            EnvelopeStore.Write(_tr, reference, WallStorage.Serializer.Wrap(wall));
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Xóa tường (BlockReference mở ForWrite) và block ẩn danh nếu không còn ai dùng.</summary>
        public void Erase(BlockReference reference)
        {
            ObjectId blockId = reference.BlockTableRecord;
            reference.Erase();
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            if (block.IsAnonymous && CountLiveReferences(block) == 0)
            {
                block.UpgradeOpen();
                block.Erase();
            }
        }

        private static int CountLiveReferences(BlockTableRecord block) =>
            block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(id => !id.IsErased);

        private ObjectId CreateBlock()
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = "*U", Origin = Point3d.Origin };
            ObjectId id = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);
            return id;
        }

        /// <summary>Hình học tường + ký hiệu cửa theo kiểu trong Cài đặt (loại cửa không còn → đoán theo id).</summary>
        private WallShape Compute(Wall wall) =>
            WallGeometry.Compute(wall, doorTypeId => _settings.FindDoorType(doorTypeId)?.Symbol ?? DoorSymbol.Guess(doorTypeId));

        private void Fill(ObjectId blockId, Wall wall, WallShape shape)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);

            // Hatch trước để các nét nằm trên.
            AddHatch(block, wall, shape);

            foreach (WallPiece piece in shape.LeftEdgePieces.Concat(shape.RightEdgePieces))
            {
                AddPolyline(block, piece.Points, piece.Closed, LayerIds.WallEdge);
            }

            foreach (Segment2 cap in shape.EndCaps.Concat(shape.Jambs))
            {
                Add(block, EntityFactory.CreateLine(cap), LayerIds.WallEdge);
            }

            AddPolyline(block, shape.Axis, shape.Closed, LayerIds.WallAxis);

            foreach (WallPiece piece in shape.LeftFinishPieces)
            {
                AddPolyline(block, piece.Points, piece.Closed, FinishLayer(wall.Finishes.Left));
            }

            foreach (WallPiece piece in shape.RightFinishPieces)
            {
                AddPolyline(block, piece.Points, piece.Closed, FinishLayer(wall.Finishes.Right));
            }

            foreach ((Segment2 cap, bool left) in shape.FinishCaps)
            {
                Add(block, EntityFactory.CreateLine(cap), FinishLayer(left ? wall.Finishes.Left : wall.Finishes.Right));
            }

            foreach (OpeningSymbol symbol in shape.Symbols)
            {
                if (symbol.Block != null)
                {
                    // Block tự vẽ của model (đã nạp vào bản vẽ bởi DoorBlocks.Ensure); thiếu → vẽ hình tham số.
                    ObjectId blockDefinition = DoorBlocks.Find(_tr, _db, symbol.Block.Name);
                    if (!blockDefinition.IsNull)
                    {
                        Add(block, DoorBlocks.CreateReference(blockDefinition, symbol.Block), LayerIds.Door);
                        continue;
                    }

                    Warnings.Add($"Tường {wall.Name}: thiếu block cửa {symbol.Block.Name} — vẽ theo tham số.");
                }

                foreach (Segment2 line in symbol.Lines)
                {
                    Add(block, EntityFactory.CreateLine(line), LayerIds.Door);
                }

                foreach (ArcData arc in symbol.Arcs)
                {
                    Add(block, new Arc(arc.Center.ToPoint3d(), arc.Radius, arc.StartAngle, arc.EndAngle), LayerIds.Door);
                }
            }
        }

        private void AddHatch(BlockTableRecord block, Wall wall, WallShape shape)
        {
            if (!wall.Hatch)
            {
                return;
            }

            MaterialDefinition? material = _settings.FindMaterial(wall.MaterialId);
            if (material is null)
            {
                Warnings.Add($"Tường {wall.Name}: vật liệu không còn trong Cài đặt — vẽ không hatch.");
                return;
            }

            if (!material.HasHatch)
            {
                return; // Vật liệu chưa chọn mẫu hatch (vd. Tấm tường, Panel) → không hatch, không cảnh báo.
            }

            if (!_hatchPatterns.Contains(material.Hatch))
            {
                Warnings.Add($"Tường {wall.Name}: không có mẫu hatch '{material.Hatch}' — vẽ không hatch.");
                return;
            }

            foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in shape.HatchRegions)
            {
                try
                {
                    _tr.AppendHatch(block, region, material.Hatch, material.HatchScale, Layer(LayerIds.WallHatch));
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    Warnings.Add($"Tường {wall.Name}: không tạo được hatch ({ex.ErrorStatus}) — vẽ không hatch.");
                }
            }
        }

        private static string FinishLayer(WallFinish finish) =>
            finish.Type == FinishType.Outer ? LayerIds.FinishOuter : LayerIds.FinishInner;

        private void AddPolyline(BlockTableRecord block, IReadOnlyList<Vector2> points, bool closed, string layerId) =>
            Add(block, EntityFactory.CreatePolyline(points, closed), layerId);

        private void Add(BlockTableRecord block, Entity entity, string layerId)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = Layer(layerId);
            _tr.AppendTo(block, entity);
            entity.SetByLayer();
        }

        private ObjectId Layer(string id)
        {
            if (!_layers.TryGetValue(id, out ObjectId layerId))
            {
                LayerDefinition definition = _settings.GetLayer(id);
                layerId = SymbolTables.EnsureLayer(_tr, _db, definition.Layer, definition.Color);
                _layers[id] = layerId;
            }

            return layerId;
        }
    }
}
