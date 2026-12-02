using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using ColumnType = TPArch.Core.Components.ColumnType;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Vẽ cột ra bản vẽ (spec docs/specs/components/columns.md). Một cột = một BlockReference ĐẶT TẠI TÂM cột, xoay theo góc cột,
    /// trỏ tới block CÓ TÊN <c>TPA_COT_&lt;mã&gt;_&lt;băm&gt;</c> dùng chung theo tiết diện (toạ độ cục bộ) + hatch + thuộc tính ẩn (ADR-0011 I5);
    /// dữ liệu JSON + vân tay nằm trên BlockReference.
    /// MOVE / ROTATE / COPY của AutoCAD dùng được: khi đọc lấy lại tâm + góc từ BlockReference (<see cref="ColumnReader"/>).
    /// Gọi bên trong transaction của lệnh.
    /// </summary>
    internal sealed class ColumnRenderer
    {
        /// <summary>Số cạnh của đa giác xấp xỉ biên hatch cột tròn.</summary>
        private const int RoundSegments = 48;

        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly LevelAnnotationScale _scales;
        private readonly Dictionary<string, ObjectId> _layers = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
        private readonly HashSet<string> _hatchPatterns;
        private List<ColumnType>? _types;

        public ColumnRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _scales = new LevelAnnotationScale(tr, db);
            _hatchPatterns = new HashSet<string>(HatchPatternCatalog.GetNames(db), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Cảnh báo không chặn việc vẽ (mẫu hatch không có…). Lệnh in ra dòng lệnh.</summary>
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Tạo cột mới trong không gian hiện tại. Trả về ObjectId của BlockReference.</summary>
        public ObjectId Create(Column column) => Create(column, ObjectId.Null);

        /// <summary>Tạo cột mới trong <paramref name="spaceId"/> (Null = không gian hiện tại).</summary>
        public ObjectId Create(Column column, ObjectId spaceId)
        {
            string code = TypeCode(column);
            ObjectId blockId = EnsureBlock(column, code);

            var reference = new BlockReference(new Point3d(column.X, column.Y, 0), blockId);
            reference.SetDatabaseDefaults(_db);
            reference.Rotation = column.Rotation;
            reference.LayerId = Layer(LayerIds.Column);
            ObjectId id = spaceId.IsNull
                ? _tr.AppendToCurrentSpace(_db, reference)
                : _tr.AppendTo((BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite), reference);
            reference.SetByLayer();
            ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.ColumnValues(column, code));
            EnvelopeStore.Write(_tr, reference, ColumnStorage.Serializer.Wrap(column));
            Fingerprints.Stamp(_tr, reference, column.Id, BimKinds.Column);
            RefreshWalls(reference.OwnerId, new[] { WorldOutline(column) });
            return id;
        }

        /// <summary>
        /// Vẽ lại cột có sẵn theo dữ liệu <paramref name="column"/> (BlockReference mở ForWrite). Block tiết diện DÙNG CHUNG theo tên
        /// (<see cref="ComponentObjects.ColumnBlockName"/>); bản COPY của AutoCAD → cột mới (mã mới). ADR-0011 I5.
        /// </summary>
        public void Update(BlockReference reference, Column column)
        {
            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            List<IReadOnlyList<Vector2>> before = OldOutlines(reference, out string oldLevel);
            if (ComponentBlocks.IsCopy(_tr, _db, reference, o => ColumnReader.TryRead(_tr, o) != null))
            {
                column.Id = ComponentObjects.NewId();
            }

            bool own = ComponentShapes.IsUserBlock(_tr, reference);
            Column? drawn = own ? ColumnReader.TryRead(_tr, reference) : null;
            own = drawn != null && drawn.Shape == column.Shape && Math.Abs(drawn.Width - column.Width) <= 0.5 && Math.Abs(drawn.Depth - column.Depth) <= 0.5;
            TakeType(column, allowTurn: !own);
            string code = TypeCode(column);

            // Block người dùng tự sửa (block động, thêm nét, dời gốc) mà hình đúng kích thước cột → GIỮ block đó, chỉ ghi dữ liệu (người dùng 02/12: "bấm cập nhật xong block động bị
            // biến thành block thường"). Đổi kích thước bằng mini panel → block tool mới.
            if (own)
            {
                if (drawn!.Center.DistanceTo(column.Center) > 1e-6 || Math.Abs(Math.IEEERemainder(drawn.Rotation - column.Rotation, 2 * Math.PI)) > 1e-9)
                {
                    // Cột phải đi theo lưới / lệnh tool: dời + xoay cả block của người dùng.
                    Vector2 d = column.Center - drawn.Center;
                    reference.TransformBy(Matrix3d.Displacement(new Vector3d(d.X, d.Y, 0)));
                    reference.TransformBy(Matrix3d.Rotation(column.Rotation - drawn.Rotation, Vector3d.ZAxis, new Point3d(column.X, column.Y, 0)));
                }

                if (!Unchanged(reference, column)
                    || (Fingerprints.Read(_tr, reference) is BimFingerprint print && ComponentEditSync.Relevant(print, Fingerprints.Capture(_tr, reference, print.BimId, print.Kind)).Count > 0))
                {
                    ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.ColumnValues(column, code));
                    Write(reference, column);
                }

                RefreshIfMoved(reference, column, before, oldLevel);
                return;
            }

            ObjectId blockId = EnsureBlock(column, code);
            ObjectId oldId = reference.BlockTableRecord;
            if (oldId == blockId && reference.LayerId == Layer(LayerIds.Column) && reference.ScaleFactors.IsEqualTo(new Scale3d(1)) && reference.Normal.Z > 0
                && reference.Position.DistanceTo(new Point3d(column.X, column.Y, 0)) <= 1e-6
                && Math.Abs(Math.IEEERemainder(reference.Rotation - column.Rotation, 2 * Math.PI)) <= 1e-9 && Unchanged(reference, column))
            {
                return; // không đổi gì → không đụng tới (⟳ chỉ vẽ lại thứ thay đổi)
            }

            if (oldId != blockId)
            {
                reference.BlockTableRecord = blockId;
                ComponentBlocks.PurgeUnused(_tr, oldId, ComponentObjects.ColumnPrefix);
            }

            reference.Normal = Vector3d.ZAxis;
            reference.Position = new Point3d(column.X, column.Y, 0);
            reference.Rotation = column.Rotation;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer(LayerIds.Column);
            ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.ColumnValues(column, code));
            Write(reference, column);
            reference.RecordGraphicsModified(true);
            RefreshIfMoved(reference, column, before, oldLevel);
        }

        private void Write(BlockReference reference, Column column)
        {
            EnvelopeStore.Write(_tr, reference, ColumnStorage.Serializer.Wrap(column));
            Fingerprints.Stamp(_tr, reference, column.Id, BimKinds.Column);
        }

        /// <summary>Dữ liệu trên bản chèn đã đúng <paramref name="column"/> và không có sửa tay chưa đồng bộ.</summary>
        private bool Unchanged(BlockReference reference, Column column) =>
            EnvelopeStore.Read(_tr, reference) is DataEnvelope stored
            && string.Equals(stored.Payload, ColumnStorage.Serializer.Wrap(column).Payload, StringComparison.Ordinal)
            && Fingerprints.Read(_tr, reference) is BimFingerprint print && print.Handle == reference.Handle.Value && !ComponentBlocks.HasPendingEdits(_tr, reference);

        /// <summary>Cột chưa có kiểu (kích thước đổi theo hình người dùng sửa) → kiểu đúng kích thước có sẵn, chưa có thì tự tạo mã theo tiết diện (C300x500…).</summary>
        private void TakeType(Column column, bool allowTurn)
        {
            if (!string.IsNullOrEmpty(column.TypeId))
            {
                return;
            }

            List<ColumnType> types = ColumnTypes();
            var traced = new TracedColumn(column.Shape, column.Center, column.Width, column.Depth, column.Rotation, WorldOutline(column).ToList());
            ColumnType type = XrefColumns.TypeFor(types, traced, out bool created, out bool turned);
            if (turned && !allowTurn)
            {
                // Block của người dùng: giữ đúng chiều rộng × sâu đang vẽ → kiểu riêng, không xoay.
                type = ColumnRules.Duplicate(types, type);
                type.Width = column.Width;
                type.Depth = column.Depth;
                type.Code = ColumnRules.NextCode(types, column.Shape, column.Width, column.Depth);
                type.Description = "Cột " + ColumnRules.SizeText(column.Shape, column.Width, column.Depth);
                types.Add(type);
                created = true;
            }
            else if (turned)
            {
                (column.Width, column.Depth) = (column.Depth, column.Width);
                column.Rotation = ColumnRules.NormalizeAngle(column.Rotation + (Math.PI / 2));
            }

            if (created)
            {
                type.MaterialId = column.MaterialId;
                type.Hatch = column.Hatch;
                type.Concrete = column.Concrete;
                ColumnTypeStore.Write(_tr, _db, types);
                TypesChanged = true;
            }

            column.TypeId = type.Id;
        }

        /// <summary>Đã tự tạo kiểu cột mới trong bản vẽ.</summary>
        public bool TypesChanged { get; private set; }

        private void RefreshIfMoved(BlockReference reference, Column column, List<IReadOnlyList<Vector2>> before, string oldLevel)
        {
            // Tiết diện / chỗ / tầng không đổi (vd. ⟳, đổi vật liệu) → tường không phải vẽ lại.
            IReadOnlyList<Vector2> after = WorldOutline(column);
            if (before.Count != 1 || !SameOutline(before[0], after) || !string.Equals(oldLevel, column.LevelId, StringComparison.Ordinal))
            {
                before.Add(after);
                RefreshWalls(reference.OwnerId, before);
            }
        }

        /// <summary>
        /// Cột bị MOVE / ROTATE / đổi tầng chưa đồng bộ (chỗ trên bản vẽ khác dữ liệu lưu) — vẽ lại cột này sẽ kéo theo vẽ lại tường quanh nó. Bộ theo tỷ lệ tầng (B6c2) bỏ qua
        /// cột như vậy (đồng bộ / ⟳ sau sẽ vẽ đúng).
        /// </summary>
        public bool HasUnsyncedMove(BlockReference reference, Column column)
        {
            List<IReadOnlyList<Vector2>> before = OldOutlines(reference, out string level);
            return before.Count != 1 || !SameOutline(before[0], WorldOutline(column)) || !string.Equals(level, column.LevelId, StringComparison.Ordinal);
        }

        /// <summary>Xóa cột (BlockReference mở ForWrite) và block của nó nếu không còn ai dùng.</summary>
        public void Erase(BlockReference reference)
        {
            ObjectId blockId = reference.BlockTableRecord;
            ObjectId spaceId = reference.OwnerId;
            List<IReadOnlyList<Vector2>> before = OldOutlines(reference, out _);
            reference.Erase();
            ComponentBlocks.PurgeUnused(_tr, blockId, ComponentObjects.ColumnPrefix);
            RefreshWalls(spaceId, before); // cột mất → tường liền lại
        }

        /// <summary>
        /// Tiết diện cột trong toạ độ bản vẽ, dùng để cắt tường: chữ nhật = 4 góc; tròn = đa giác 48 cạnh NGOẠI TIẾP (nét tường không lấn vào trong đường tròn).
        /// </summary>
        public static IReadOnlyList<Vector2> WorldOutline(Column column)
        {
            if (column.Shape != ColumnShape.Round)
            {
                return ColumnRules.Corners(column);
            }

            double r = column.Width / 2 / Math.Cos(Math.PI / RoundSegments);
            return Enumerable.Range(0, RoundSegments)
                .Select(i => 2 * Math.PI * i / RoundSegments)
                .Select(a => column.Center + new Vector2(r * Math.Cos(a), r * Math.Sin(a)))
                .ToList();
        }

        /// <summary>Tường cùng không gian chạm các vùng này vẽ lại (dừng ở mặt cột) — cùng transaction (người dùng chốt 07/11).</summary>
        private void RefreshWalls(ObjectId spaceId, IReadOnlyList<IReadOnlyList<Vector2>> areas)
        {
            if (areas.Count > 0)
            {
                WallCutters.Refresh(_tr, _db, spaceId, areas, Warnings);
            }
        }

        /// <summary>
        /// Chỗ cột TRƯỚC khi sửa: theo dữ liệu đã lưu (trước MOVE / ROTATE của AutoCAD) và theo BlockReference hiện tại (sau MOVE) — tường quanh cả hai chỗ phải
        /// vẽ lại. Trùng nhau thì chỉ một.
        /// </summary>
        private List<IReadOnlyList<Vector2>> OldOutlines(BlockReference reference, out string level)
        {
            level = string.Empty;
            var result = new List<IReadOnlyList<Vector2>>();
            DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
            if (ColumnStorage.IsColumn(envelope))
            {
                try
                {
                    Column saved = ColumnStorage.Serializer.Unwrap(envelope!);
                    level = saved.LevelId;
                    result.Add(WorldOutline(saved));
                }
                catch (System.Exception)
                {
                    // dữ liệu hỏng: chỉ dùng chỗ hiện tại
                }
            }

            if (ColumnReader.TryRead(_tr, reference) is Column current)
            {
                IReadOnlyList<Vector2> now = WorldOutline(current);
                if (result.Count == 0 || !SameOutline(result[0], now))
                {
                    result.Add(now);
                }
            }

            return result;
        }

        private static bool SameOutline(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b) =>
            a.Count == b.Count && a.Zip(b, (p, q) => p.IsEqualTo(q)).All(x => x);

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

        /// <summary>Block tiết diện theo tên (cùng tiết diện + hatch + layer → dùng chung); chưa có → tạo, vẽ, thêm thuộc tính ẩn tại tâm.</summary>
        private ObjectId EnsureBlock(Column column, string code)
        {
            // Hatch theo VẬT LIỆU của kiểu cột (người dùng chốt 07/11) — mẫu + tỉ lệ tự tính theo mật độ vật liệu và tỷ lệ bản vẽ (ADR-0018) nằm trong khóa
            // → đổi vật liệu / mật độ / tỷ lệ bản vẽ / layer thì block tiết diện vẽ lại.
            (MaterialDefinition? material, double scale) = HatchOf(column);
            string hatch = material is null ? "-" : material.Hatch + "@" + scale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            string style = _settings.GetLayer(LayerIds.Column).Layer + "|" + _settings.GetLayer(LayerIds.WallHatch).Layer + "|" + hatch;
            string name = ComponentObjects.ColumnBlockName(column, code, style);
            ObjectId found = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                return found;
            }

            ObjectId blockId = ComponentBlocks.Create(_tr, _db, name, "TP-Arch: cột (block có thuộc tính — dữ liệu BIM trên block reference)");
            Fill(blockId, column, material, scale);
            ComponentBlocks.AddAttributeDefinitions(_tr, _db, blockId, ComponentAttributeTags.Column, Point3d.Origin);
            return blockId;
        }

        /// <summary>
        /// Vật liệu hatch của cột (id trên cột → vật liệu bản vẽ / dùng sẵn; không còn → bê tông cốt thép) + tỉ lệ tự tính. null = không hatch (tắt hatch,
        /// vật liệu không có mẫu, máy chưa có mẫu — cảnh báo ở <see cref="Fill"/>).
        /// </summary>
        private (MaterialDefinition? Material, double Scale) HatchOf(Column column)
        {
            if (!column.Hatch)
            {
                return (null, 0);
            }

            MaterialDefinition? material = ConstructionMaterials.Find(_settings.Materials, column.MaterialId)
                ?? ConstructionMaterials.Find(_settings.Materials, ConstructionMaterials.Concrete);
            if (material is null || !material.HasHatch || !_hatchPatterns.Contains(material.Hatch))
            {
                return (null, 0);
            }

            return (material, HatchPatternCatalog.ScaleFor(_db, material.Hatch, material.HatchSpacing, _scales.Scale(_settings, column.LevelId), material.HatchScale)); // tỷ lệ tầng (B6c2)
        }

        private string TypeCode(Column column) => ColumnRules.Find(ColumnTypes(), column.TypeId)?.Code ?? string.Empty;

        private List<ColumnType> ColumnTypes() => _types ??= ColumnTypeStore.Read(_tr, _db, out _);

        private void Fill(ObjectId blockId, Column column, MaterialDefinition? material, double scale)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            List<Vector2> outline = LocalOutline(column);

            // Hatch trước để nét biên nằm trên; hatch nằm trên layer "Hatch vật liệu" như tường (người dùng chốt 07/11).
            if (material != null)
            {
                try
                {
                    _tr.AppendHatch(block, new[] { (IReadOnlyList<Vector2>)outline }, material.Hatch, scale, Layer(LayerIds.WallHatch), material.HatchAngleRadians);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    Warnings.Add($"Cột {Describe(column)}: không tạo được hatch ({ex.ErrorStatus}) — vẽ không hatch.");
                }
            }
            else if (column.Hatch)
            {
                MaterialDefinition? wanted = ConstructionMaterials.Find(_settings.Materials, column.MaterialId)
                    ?? ConstructionMaterials.Find(_settings.Materials, ConstructionMaterials.Concrete);
                if (wanted != null && wanted.HasHatch)
                {
                    Warnings.Add($"Cột {Describe(column)}: máy chưa có mẫu hatch '{wanted.Hatch}' — vẽ không hatch.");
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
                layerId = SymbolTables.EnsureLayer(_tr, _db, definition);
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
            ComponentShapes.Adopt(tr, reference, column); // kích thước theo hình thật (block động, BEDIT, SCALE — người dùng 02/12)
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
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, db, db.CurrentSpaceId)) // + block nhóm (ADR-0022)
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
