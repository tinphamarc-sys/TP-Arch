using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Vẽ lưới trục (spec plan-walls.md mục 1): một BlockReference tại gốc toạ độ + block có tên <c>TPA_LUOI_…</c> (ADR-0011 I7c) chứa đường
    /// trục (layer tim tường) và bóng tên trục (vòng tròn, layer chữ); tên trục là thuộc tính HIỆN <c>TRUC_D1… / TRUC_N1…</c> — đối tác bấm đúp
    /// sửa được. Dữ liệu <see cref="AxisGrid"/> + vân tay nằm trên BlockReference → mở form sửa lại được. Gọi trong transaction của lệnh.
    /// </summary>
    public sealed class GridRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;

        public GridRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        private const string Comment = "TP-Arch: lưới trục (thuộc tính TRUC_D… / TRUC_N… = tên trục — dữ liệu BIM trên block reference)";

        /// <param name="spaceId">Không gian chèn (null = không gian hiện tại; đồng bộ / bộ áp đối tác chèn thẳng vào Model).</param>
        public ObjectId Create(AxisGrid grid, ObjectId? spaceId = null)
        {
            string bimId = GridObjects.NewBimId();
            ObjectId blockId = ToolBlocks.Create(_tr, _db, GridObjects.BlockName(bimId), Comment);
            Dictionary<string, string> values = Fill((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), grid);
            var reference = new BlockReference(Point3d.Origin, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.WallAxis);
            ObjectId id = spaceId is ObjectId space
                ? _tr.AppendTo((BlockTableRecord)_tr.GetObject(space, OpenMode.ForWrite), reference)
                : _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, GridStorage.Serializer.Wrap(grid));
            Fingerprints.Stamp(_tr, reference, bimId, BimKinds.Grid);
            return id;
        }

        /// <summary>
        /// Vẽ lại block lưới theo <paramref name="grid"/> (gốc + góc đã gộp từ MOVE / ROTATE — <see cref="GridReader"/>), đưa block reference về
        /// gốc toạ độ. Bản COPY (vân tay ghi handle khác, bản gốc còn) → mã BIM mới.
        /// </summary>
        public void Update(BlockReference reference, AxisGrid grid)
        {
            string bimId = BimIdOf(reference);
            // Nét lưới là toạ độ thật → bản chép lồng trong khung nhìn (trích đoạn, kịch bản) phải giữ block cũ tới khi khung nhìn vẽ lại.
            ObjectId blockId = ToolBlocks.Prepare(_tr, _db, reference, GridObjects.BlockName(bimId), GridObjects.BlockPrefix, Comment);
            Dictionary<string, string> values = Fill((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), grid);
            reference.Normal = Vector3d.ZAxis;
            reference.Position = Point3d.Origin;
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            ToolBlocks.SetAttributes(_tr, reference, values);
            EnvelopeStore.Write(_tr, reference, GridStorage.Serializer.Wrap(grid));
            Fingerprints.Stamp(_tr, reference, bimId, BimKinds.Grid);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Mã BIM của block lưới: giữ mã cũ; chưa có (bản vẽ cũ) / bản COPY → mã mới.</summary>
        public string BimIdOf(BlockReference reference)
        {
            if (Fingerprints.Read(_tr, reference) is BimFingerprint stamped && !string.IsNullOrEmpty(stamped.BimId)
                && !ToolBlocks.IsCopy(_tr, _db, reference, o => GridReader.TryRead(_tr, o) != null))
            {
                return stamped.BimId;
            }

            return GridObjects.NewBimId();
        }

        /// <summary>Bán kính bóng tên = 1,2 × cao chữ (cao chữ = 2,5 mm × tỷ lệ bản vẽ).</summary>
        public static double BubbleRadius(ProjectSettings settings) => SettingsRules.TextHeight(settings) * 1.2;

        /// <summary>Đường trục + vòng bóng + thuộc tính tên trục (căn giữa vòng); trả về giá trị thuộc tính.</summary>
        private Dictionary<string, string> Fill(BlockTableRecord block, AxisGrid grid)
        {
            double textHeight = SettingsRules.TextHeight(_settings);
            GridShape shape = GridGeometry.Compute(grid, BubbleRadius(_settings));
            ObjectId axisLayer = Layer(LayerIds.WallAxis);
            ObjectId textLayer = Layer(LayerIds.Text);

            foreach (Segment2 line in shape.Lines)
            {
                Add(block, EntityFactory.CreateLine(line), axisLayer);
            }

            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < shape.Bubbles.Count; i++)
            {
                (Vector2 center, string name) = shape.Bubbles[i];
                string tag = shape.BubbleTags[i];
                Add(block, new Circle(center.ToPoint3d(), Vector3d.ZAxis, BubbleRadius(_settings)), textLayer);
                var attribute = new AttributeDefinition
                {
                    Tag = tag,
                    Prompt = GridObjects.BubblePrompt(tag),
                    TextString = string.Empty,
                    Height = textHeight,
                    LockPositionInBlock = true,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                };
                Add(block, attribute, textLayer);
                attribute.AlignmentPoint = center.ToPoint3d();
                attribute.AdjustAlignment(_db);
                values[tag] = name;
            }

            return values;
        }

        private void Add(BlockTableRecord block, Entity entity, ObjectId layer)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = layer;
            _tr.AppendTo(block, entity);
            entity.SetByLayer();
        }

        private ObjectId Layer(string id)
        {
            LayerDefinition definition = _settings.GetLayer(id);
            return SymbolTables.EnsureLayer(_tr, _db, definition.Layer, definition.Color);
        }
    }

    /// <summary>Đọc lưới trục từ BlockReference; MOVE / ROTATE của AutoCAD gộp vào điểm gốc + góc xoay.</summary>
    public static class GridReader
    {
        public static AxisGrid? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!GridStorage.IsGrid(envelope))
            {
                return null;
            }

            AxisGrid grid = GridStorage.Serializer.Unwrap(envelope!);
            Matrix3d transform = reference.BlockTransform;
            if (!transform.IsEqualTo(Matrix3d.Identity))
            {
                Point3d origin = new Point3d(grid.OriginX, grid.OriginY, 0).TransformBy(transform);
                Vector3d x = new Vector3d(Math.Cos(grid.Angle), Math.Sin(grid.Angle), 0).TransformBy(transform); // ảnh phương lưới (như GridObjects.Transform)
                grid.OriginX = origin.X;
                grid.OriginY = origin.Y;
                grid.Angle = Math.Atan2(x.Y, x.X);
            }

            return grid;
        }

        /// <summary>Mọi lưới trục trong không gian hiện tại (để chọn lưới khi mở form).</summary>
        public static List<(ObjectId Id, AxisGrid Grid)> All(Transaction tr, Database db) => In(tr, db.CurrentSpaceId);

        /// <summary>Mọi lưới trục trong Model (đồng bộ / bộ áp đối tác — không phụ thuộc đang ở layout nào).</summary>
        public static List<(ObjectId Id, AxisGrid Grid)> InModel(Transaction tr, Database db) =>
            In(tr, SymbolUtilityServices.GetBlockModelSpaceId(db));

        private static List<(ObjectId Id, AxisGrid Grid)> In(Transaction tr, ObjectId spaceId)
        {
            var result = new List<(ObjectId, AxisGrid)>();
            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (id.ObjectClass.IsDerivedFrom(referenceClass) && TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is AxisGrid grid)
                {
                    result.Add((id, grid));
                }
            }

            return result;
        }
    }
}
