using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using ColumnType = TPArch.Core.Components.ColumnType;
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
    /// Vẽ cột ra bản vẽ (spec docs/specs/components/columns.md). Một cột = một BlockReference ĐẶT TẠI TÂM cột, xoay theo góc cột,
    /// trỏ tới block ẩn danh (*U) chứa tiết diện (toạ độ cục bộ) + hatch; dữ liệu JSON nằm trên BlockReference.
    /// MOVE / ROTATE / COPY của AutoCAD dùng được: khi đọc lấy lại tâm + góc từ BlockReference (<see cref="ColumnReader"/>).
    /// Gọi bên trong transaction của lệnh.
    /// </summary>
    internal sealed class ColumnRenderer
    {
        /// <summary>Số cạnh của đa giác xấp xỉ biên hatch cột tròn.</summary>
        private const int RoundSegments = 48;

        /// <summary>Tỷ lệ mẫu hatch khác SOLID (bản vẽ đơn vị mm).</summary>
        private const double HatchScale = 10;

        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly Dictionary<string, ObjectId> _layers = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
        private readonly HashSet<string> _hatchPatterns;

        public ColumnRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _hatchPatterns = new HashSet<string>(HatchPatternCatalog.GetNames(db), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Cảnh báo không chặn việc vẽ (mẫu hatch không có…). Lệnh in ra dòng lệnh.</summary>
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Tạo cột mới trong không gian hiện tại. Trả về ObjectId của BlockReference.</summary>
        public ObjectId Create(Column column)
        {
            ObjectId blockId = CreateBlock();
            Fill(blockId, column);

            var reference = new BlockReference(new Point3d(column.X, column.Y, 0), blockId);
            reference.SetDatabaseDefaults(_db);
            reference.Rotation = column.Rotation;
            reference.LayerId = Layer(LayerIds.Column);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            EnvelopeStore.Write(_tr, reference, ColumnStorage.Serializer.Wrap(column));
            return id;
        }

        /// <summary>Vẽ lại cột có sẵn theo dữ liệu <paramref name="column"/> (BlockReference mở ForWrite).</summary>
        public void Update(BlockReference reference, Column column)
        {
            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);

            // COPY cột → nhiều BlockReference dùng chung một block: tách block riêng cho cột này.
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

            Fill(reference.BlockTableRecord, column);
            reference.Normal = Vector3d.ZAxis;
            reference.Position = new Point3d(column.X, column.Y, 0);
            reference.Rotation = column.Rotation;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer(LayerIds.Column);
            EnvelopeStore.Write(_tr, reference, ColumnStorage.Serializer.Wrap(column));
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Xóa cột (BlockReference mở ForWrite) và block ẩn danh nếu không còn ai dùng.</summary>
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

        /// <summary>Biên tiết diện trong toạ độ CỤC BỘ (tâm = gốc): chữ nhật 4 điểm, tròn = đa giác <see cref="RoundSegments"/> cạnh.</summary>
        public static List<Vector2> LocalOutline(Column column)
        {
            if (column.Shape != ColumnShape.Round)
            {
                return ColumnRules.LocalCorners(column);
            }

            double r = column.Width / 2;
            return Enumerable.Range(0, RoundSegments)
                .Select(i => 2 * Math.PI * i / RoundSegments)
                .Select(a => new Vector2(r * Math.Cos(a), r * Math.Sin(a)))
                .ToList();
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

        private void Fill(ObjectId blockId, Column column)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            List<Vector2> outline = LocalOutline(column);

            // Hatch trước để nét biên nằm trên.
            if (column.Hatch)
            {
                string pattern = string.IsNullOrWhiteSpace(column.HatchPattern) ? "SOLID" : column.HatchPattern.Trim();
                if (!_hatchPatterns.Contains(pattern))
                {
                    Warnings.Add($"Cột {Describe(column)}: không có mẫu hatch '{pattern}' — vẽ không hatch.");
                }
                else
                {
                    try
                    {
                        _tr.AppendHatch(block, new[] { (IReadOnlyList<Vector2>)outline }, pattern, HatchScale, Layer(LayerIds.Column));
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception ex)
                    {
                        Warnings.Add($"Cột {Describe(column)}: không tạo được hatch ({ex.ErrorStatus}) — vẽ không hatch.");
                    }
                }
            }

            if (column.Shape == ColumnShape.Round)
            {
                Add(block, new Circle(Point3d.Origin, Vector3d.ZAxis, column.Width / 2));
            }
            else
            {
                Add(block, EntityFactory.CreatePolyline(outline, true));
            }
        }

        private static string Describe(Column column) =>
            column.Mark.Length > 0 ? column.Mark : column.SizeText;

        private void Add(BlockTableRecord block, Entity entity)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = Layer(LayerIds.Column);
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

    /// <summary>Một cột đọc từ bản vẽ: id BlockReference + dữ liệu (tâm, góc đã gộp MOVE / ROTATE của AutoCAD).</summary>
    internal sealed class ColumnItem
    {
        public ColumnItem(ObjectId id, Column column)
        {
            Id = id;
            Column = column;
        }

        public ObjectId Id { get; }

        public long Handle => Id.Handle.Value;

        public Column Column { get; }
    }

    /// <summary>Đọc cột từ BlockReference (dữ liệu tpa.column) — tâm = Position, góc = Rotation của BlockReference.</summary>
    internal static class ColumnReader
    {
        public static Column? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!ColumnStorage.IsColumn(envelope))
            {
                return null;
            }

            Column column;
            try
            {
                column = ColumnStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null; // dữ liệu hỏng / bản mới hơn: bỏ qua cột này
            }

            column.X = reference.Position.X;
            column.Y = reference.Position.Y;

            // Mặt phẳng ngược (MIRROR theo trục Z) → góc đo theo chiều ngược lại.
            double rotation = reference.Normal.Z < 0 ? -reference.Rotation : reference.Rotation;
            column.Rotation = ColumnRules.NormalizeAngle(rotation);
            return column;
        }

        public static ColumnItem? TryRead(Transaction tr, ObjectId id)
        {
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass))
            {
                return null;
            }

            Column? column = TryRead(tr, tr.GetObject(id, OpenMode.ForRead));
            return column is null ? null : new ColumnItem(id, column);
        }

        /// <summary>Mọi cột trong không gian hiện tại.</summary>
        public static List<ColumnItem> All(Transaction tr, Database db)
        {
            var result = new List<ColumnItem>();
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (TryRead(tr, id) is ColumnItem item)
                {
                    result.Add(item);
                }
            }

            return result;
        }

        private static Autodesk.AutoCAD.Runtime.RXClass ReferenceClass =>
            Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
    }
}
