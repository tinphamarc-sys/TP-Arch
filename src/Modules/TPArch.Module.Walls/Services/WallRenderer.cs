using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vẽ tường ra bản vẽ (spec wall-draw.md mục "Vẽ ra bản vẽ"). Một tường = một BlockReference tại gốc toạ độ, trỏ tới một block CÓ TÊN
    /// <c>TPA_TUONG_&lt;mã&gt;_&lt;băm&gt;</c> (ADR-0011 I4) chứa hatch, mép, nắp đầu, tim, nét trát + thuộc tính ẩn MA_KIEU / DAY / CAO / CAO_DO_CHAN;
    /// dữ liệu JSON + vân tay nằm trên BlockReference.
    /// Mỗi CỬA là một block reference RIÊNG (block có tên <c>TPA_CUA_…</c> + thuộc tính ẩn MA_KIEU / RONG / CAO / CAO_DO, ADR-0011 I3) cùng
    /// không gian với tường — đối tác không có TP-Arch chọn / sửa được; dữ liệu cửa vẫn nằm trong <see cref="Wall.Openings"/>.
    /// Mọi nét sinh lại HOÀN TOÀN từ <see cref="Wall"/> — sửa tường / cửa = đổi dữ liệu rồi gọi <see cref="Update"/>.
    /// Gọi bên trong transaction của lệnh.
    /// </summary>
    internal sealed class WallRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly Dictionary<string, ObjectId> _layers = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
        private readonly HashSet<string> _hatchPatterns;
        private List<DoorType>? _doorTypes;

        /// <summary>Tham số động của block cửa động vừa xóa (mã lỗ mở → tên → giá trị) — giữ tham số ngoài bảng ánh xạ khi vẽ lại (I8c).</summary>
        private readonly Dictionary<string, Dictionary<string, string>> _keptDynamic =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        private List<WallType>? _wallTypes;
        private bool _purged;

        /// <summary>Cột theo không gian (đọc một lần mỗi renderer — một lệnh).</summary>
        private readonly Dictionary<ObjectId, IReadOnlyList<ColumnCutter>> _columns = new Dictionary<ObjectId, IReadOnlyList<ColumnCutter>>();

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
        public ObjectId Create(Wall wall) => Create(wall, ObjectId.Null);

        /// <summary>Tạo tường mới trong <paramref name="spaceId"/> (Null = không gian hiện tại).</summary>
        public ObjectId Create(Wall wall, ObjectId spaceId)
        {
            WallShape shape = Compute(wall, spaceId.IsNull ? _db.CurrentSpaceId : spaceId);
            string code = TypeCode(wall);
            ObjectId blockId = CreateBlock(WallObjects.BlockName(wall, code));
            Fill(blockId, wall, shape);
            AddAttributeDefinitions(blockId, wall);

            var reference = new BlockReference(Point3d.Origin, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.WallEdgeFor(_settings, wall.MaterialId));
            ObjectId id = spaceId.IsNull
                ? _tr.AppendToCurrentSpace(_db, reference)
                : _tr.AppendTo((BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite), reference);
            reference.SetByLayer();
            SetAttributes(reference, wall, code);
            wall.OpeningRefs.Clear();
            RenderOpenings(reference, wall, shape);
            EnvelopeStore.Write(_tr, reference, WallStorage.Serializer.Wrap(wall));
            Fingerprints.Stamp(_tr, reference, WallObjects.BimId(wall), BimKinds.Wall);
            return id;
        }

        /// <summary>
        /// Vẽ lại tường có sẵn theo dữ liệu <paramref name="wall"/> (BlockReference mở ForWrite). Bản COPY của AutoCAD (vân tay ghi handle khác)
        /// → thành tường mới (<see cref="WallObjects.MakeCopy"/>). Tường cũ (block ẩn danh *U) → chuyển sang block có tên (ADR-0011 I4).
        /// </summary>
        public void Update(BlockReference reference, Wall wall)
        {
            if (reference is null)
            {
                throw new ArgumentNullException(nameof(reference));
            }

            // Vân tay ghi handle khác: tường gốc còn → bản COPY (tường mới); gốc không còn (MIRROR xóa gốc / cắt + dán) → vẫn là tường đó.
            if (Fingerprints.Read(_tr, reference) is BimFingerprint stamped && stamped.Handle != reference.Handle.Value && IsLiveWall(stamped.Handle))
            {
                WallObjects.MakeCopy(wall);
            }

            WallShape shape = Compute(wall, reference.OwnerId);
            string code = TypeCode(wall);
            string name = WallObjects.BlockName(wall, code);
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);

            // Người dùng COPY tường / khung nhìn chép tường → nhiều BlockReference dùng chung một block: tách block riêng cho tường này.
            // Block ẩn danh cũ → block có tên mới.
            if (CountLiveReferences(block) > 1 || block.IsAnonymous || !block.Name.StartsWith(WallObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase))
            {
                ObjectId oldId = block.ObjectId;
                reference.BlockTableRecord = CreateBlock(name);
                PurgeUnused(oldId);
                PurgeOrphans(reference.BlockTableRecord);
            }
            else
            {
                block.UpgradeOpen();
                foreach (ObjectId id in block)
                {
                    _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                }

                if (!string.Equals(block.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    block.Name = FreeName(name, block.ObjectId);
                }
            }

            Fill(reference.BlockTableRecord, wall, shape);
            AddAttributeDefinitions(reference.BlockTableRecord, wall);

            // Biến đổi (move / rotate / mirror) đã được gộp vào wall.Path khi đọc (WallReader) → đặt lại về gốc.
            reference.Normal = Vector3d.ZAxis;
            reference.Position = Point3d.Origin;
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer(LayerIds.WallEdgeFor(_settings, wall.MaterialId));
            SetAttributes(reference, wall, code);
            EraseOpenings(reference, wall);
            RenderOpenings(reference, wall, shape);
            EnvelopeStore.Write(_tr, reference, WallStorage.Serializer.Wrap(wall));
            Fingerprints.Stamp(_tr, reference, WallObjects.BimId(wall), BimKinds.Wall);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Xóa tường (BlockReference mở ForWrite) và block của nó nếu không còn ai dùng.</summary>
        public void Erase(BlockReference reference)
        {
            try
            {
                if (WallReader.TryRead(_tr, reference, out Wall wall))
                {
                    EraseOpenings(reference, wall);
                }
            }
            catch (System.IO.InvalidDataException)
            {
                // Dữ liệu hỏng: chỉ xóa tường; block cửa (nếu có) thành block thường.
            }

            ObjectId blockId = reference.BlockTableRecord;
            reference.Erase();
            PurgeUnused(blockId);
        }

        private static int CountLiveReferences(BlockTableRecord block) =>
            block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(id => !id.IsErased);

        /// <summary>Block tường (có tên, theo <paramref name="name"/>; trùng tên block đang dùng → thêm hậu tố).</summary>
        private ObjectId CreateBlock(string name)
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord
            {
                Name = FreeName(name, ObjectId.Null),
                Origin = Point3d.Origin,
                Comments = "TP-Arch: tường (block có thuộc tính MA_KIEU / DAY / CAO / CAO_DO_CHAN — dữ liệu BIM trên block reference)",
            };
            ObjectId id = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);
            return id;
        }

        /// <summary>Tên chưa có block nào dùng: block cùng tên không còn tham chiếu → xóa đi; còn tham chiếu → thêm "_2", "_3"…</summary>
        private string FreeName(string name, ObjectId self)
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            string candidate = name;
            for (int i = 2; table.Has(candidate); i++)
            {
                ObjectId existing = table[candidate];
                if (existing == self || existing.IsErased)
                {
                    return candidate;
                }

                var other = (BlockTableRecord)_tr.GetObject(existing, OpenMode.ForRead);
                if (CountLiveReferences(other) == 0)
                {
                    other.UpgradeOpen();
                    other.Erase();
                    return candidate;
                }

                candidate = name + "_" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            return candidate;
        }

        /// <summary>Block tường (ẩn danh cũ hoặc <c>TPA_TUONG_…</c>) không còn ai dùng → xóa.</summary>
        private void PurgeUnused(ObjectId blockId)
        {
            if (blockId.IsNull || blockId.IsErased)
            {
                return;
            }

            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            if ((block.IsAnonymous || block.Name.StartsWith(WallObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase)) && CountLiveReferences(block) == 0)
            {
                block.UpgradeOpen();
                block.Erase();
            }
        }

        /// <summary>Dọn block tường có tên không còn ai dùng (khung nhìn chép tường cũ đã vẽ lại) — đối tác không thấy rác trong danh sách block.</summary>
        private void PurgeOrphans(ObjectId keep)
        {
            if (_purged)
            {
                return;
            }

            _purged = true;
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId id in table)
            {
                if (id == keep || id.IsErased)
                {
                    continue;
                }

                var block = (BlockTableRecord)_tr.GetObject(id, OpenMode.ForRead);
                if (block.Name.StartsWith(WallObjects.BlockPrefix, StringComparison.OrdinalIgnoreCase) && CountLiveReferences(block) == 0)
                {
                    block.UpgradeOpen();
                    block.Erase();
                }
            }
        }

        /// <summary>4 thuộc tính ẩn ở điểm đầu tường (layer 0, khóa vị trí).</summary>
        private void AddAttributeDefinitions(ObjectId blockId, Wall wall)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            Point3d at = wall.Path.Count > 0 ? new Point3d(wall.Path[0].X, wall.Path[0].Y, 0) : Point3d.Origin;
            foreach ((string tag, string prompt) in WallAttributeTags.All)
            {
                var attribute = new AttributeDefinition
                {
                    Tag = tag,
                    Prompt = prompt,
                    TextString = string.Empty,
                    Height = 50,
                    Invisible = true,
                    LockPositionInBlock = true,
                    Position = at,
                };
                attribute.SetDatabaseDefaults(_db);
                attribute.LayerId = _db.LayerZero;
                block.AppendEntity(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
            }
        }

        /// <summary>Thuộc tính trên block reference tường: xóa cái cũ, thêm theo ATTDEF của block, giá trị từ dữ liệu tường.</summary>
        private void SetAttributes(BlockReference reference, Wall wall, string code)
        {
            foreach (ObjectId id in reference.AttributeCollection.Cast<ObjectId>().ToList())
            {
                if (!id.IsErased)
                {
                    _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                }
            }

            Dictionary<string, string> values = WallObjects.AttributeValues(wall, code);
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            foreach (ObjectId entityId in block)
            {
                if (!(_tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition definition) || definition.Constant)
                {
                    continue;
                }

                var attribute = new AttributeReference();
                attribute.SetAttributeFromBlock(definition, reference.BlockTransform);
                attribute.TextString = values.TryGetValue(definition.Tag, out string? value) ? value : string.Empty;
                reference.AttributeCollection.AppendAttribute(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
            }
        }

        /// <summary>Handle trỏ tới block tường còn sống (tường gốc của một bản COPY).</summary>
        private bool IsLiveWall(long handle) =>
            _db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && WallReader.IsWall(_tr, _tr.GetObject(id, OpenMode.ForRead));

        private string TypeCode(Wall wall) => WallTypeRules.Find(WallTypes(), wall.TypeId)?.Code ?? string.Empty;

        private List<WallType> WallTypes() => _wallTypes ??= WallTypeStore.Read(_tr, _db, _settings, out _);

        /// <summary>
        /// Hình học tường + ký hiệu cửa theo kiểu trong Cài đặt (loại cửa không còn → đoán theo id); tường DỪNG Ở MẶT CỘT cùng tầng trong cùng không gian
        /// (người dùng chốt 07/11 — Core <see cref="WallColumnCut"/>; cột do module Cấu kiện cung cấp qua <see cref="WallCutters"/>).
        /// </summary>
        private WallShape Compute(Wall wall, ObjectId spaceId)
        {
            WallShape shape = WallGeometry.Compute(wall, doorTypeId => _settings.FindDoorType(doorTypeId)?.Symbol ?? DoorSymbol.Guess(doorTypeId));
            WallColumnCut.Apply(shape, ColumnsIn(spaceId).Where(c => WallColumnCut.SameLevel(wall.LevelId, c.LevelId)).Select(c => c.Outline));
            return shape;
        }

        private IReadOnlyList<ColumnCutter> ColumnsIn(ObjectId spaceId)
        {
            if (!_columns.TryGetValue(spaceId, out IReadOnlyList<ColumnCutter>? columns))
            {
                columns = WallCutters.Columns(_tr, _db, spaceId);
                _columns[spaceId] = columns;
            }

            return columns;
        }

        private void Fill(ObjectId blockId, Wall wall, WallShape shape)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);

            // Hatch trước để các nét nằm trên.
            AddHatch(block, wall, shape);

            // Tường BTCT → layer tường kết cấu (bảng layer công ty, 07/11), còn lại → mép tường.
            string edge = LayerIds.WallEdgeFor(_settings, wall.MaterialId);
            foreach (WallPiece piece in shape.LeftEdgePieces.Concat(shape.RightEdgePieces))
            {
                AddPolyline(block, piece.Points, piece.Closed, edge);
            }

            foreach (Segment2 cap in shape.EndCaps.Concat(shape.Jambs))
            {
                Add(block, EntityFactory.CreateLine(cap), edge);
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
        }

        /// <summary>
        /// Xóa các block cửa lần vẽ trước của tường này: chỉ đối tượng còn mang dữ liệu cửa ghi đúng handle block tường này (bản COPY của tường
        /// có handle khác → không đụng cửa của tường gốc).
        /// </summary>
        private void EraseOpenings(BlockReference wallReference, Wall wall)
        {
            long owner = wallReference.Handle.Value;
            foreach (long handle in wall.OpeningRefs.Values)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                    || !(_tr.GetObject(id, OpenMode.ForRead) is BlockReference door) || door.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, door);
                if (!OpeningRefStorage.IsOpeningRef(envelope))
                {
                    continue;
                }

                OpeningRef link;
                try
                {
                    link = OpeningRefStorage.Serializer.Unwrap(envelope!);
                    if (link.WallHandle != owner)
                    {
                        continue;
                    }
                }
                catch (System.Exception)
                {
                    continue;
                }

                if (door.IsDynamicBlock)
                {
                    _keptDynamic[link.OpeningId] = Fingerprints.Capture(_tr, door).Dynamic;
                }

                door.UpgradeOpen();
                door.Erase();
            }

            wall.OpeningRefs.Clear();
        }

        /// <summary>
        /// Mỗi cửa = một block reference riêng trong cùng không gian với tường: block <c>TPA_CUA_&lt;mã&gt;_&lt;băm&gt;</c> (hình cục bộ, nét trên
        /// layer 0 + thuộc tính ẩn), chèn tại điểm neo, xoay theo tường, layer cửa; mang dữ liệu <see cref="OpeningRef"/> + vân tay.
        /// </summary>
        private void RenderOpenings(BlockReference wallReference, Wall wall, WallShape shape)
        {
            var space = (BlockTableRecord)_tr.GetObject(wallReference.OwnerId, OpenMode.ForWrite);
            foreach (OpeningSymbol symbol in shape.Symbols)
            {
                WallOpening? opening = wall.Openings.FirstOrDefault(o => o.Id == symbol.OpeningId);
                (Vector2 Point, double Angle)? anchor = opening is null ? null : OpeningObjects.Anchor(wall, opening);
                if (opening is null || !anchor.HasValue)
                {
                    continue;
                }

                string code = DoorTypeRules.Find(DoorTypes(), opening.TypeId)?.Code ?? opening.Name;
                if (opening.Style.IsDynamic && symbol.Block != null)
                {
                    ObjectId dynamicBlock = DoorBlocks.Find(_tr, _db, symbol.Block.Name);
                    if (!dynamicBlock.IsNull)
                    {
                        RenderDynamicDoor(space, dynamicBlock, symbol.Block, wallReference, wall, opening, code);
                        continue;
                    }

                    Warnings.Add($"Tường {wall.Name}: thiếu block động {symbol.Block.Name} — vẽ cửa theo tham số.");
                }

                OpeningLocalSymbol local = OpeningObjects.ToLocal(symbol, anchor.Value.Point, anchor.Value.Angle);
                ObjectId definitionId = EnsureOpeningBlock(OpeningObjects.BlockName(code, local), local, wall);

                var door = new BlockReference(anchor.Value.Point.ToPoint3d(), definitionId) { Rotation = anchor.Value.Angle };
                door.SetDatabaseDefaults(_db);
                door.LayerId = Layer(LayerIds.Door);
                ObjectId doorId = _tr.AppendTo(space, door);
                door.SetByLayer();

                Dictionary<string, string> values = OpeningObjects.AttributeValues(opening, code);
                var definition = (BlockTableRecord)_tr.GetObject(definitionId, OpenMode.ForRead);
                foreach (ObjectId entityId in definition)
                {
                    if (!(_tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition attributeDefinition) || attributeDefinition.Constant)
                    {
                        continue;
                    }

                    var attribute = new AttributeReference();
                    attribute.SetAttributeFromBlock(attributeDefinition, door.BlockTransform);
                    attribute.TextString = values.TryGetValue(attributeDefinition.Tag, out string? value) ? value : string.Empty;
                    door.AttributeCollection.AppendAttribute(attribute);
                    _tr.AddNewlyCreatedDBObject(attribute, true);
                }

                EnvelopeStore.Write(_tr, door, OpeningRefStorage.Serializer.Wrap(new OpeningRef
                {
                    WallId = wall.Id,
                    WallHandle = wallReference.Handle.Value,
                    OpeningId = opening.Id,
                }));
                Fingerprints.Stamp(_tr, door, OpeningObjects.BimId(opening), BimKinds.Door);
                wall.OpeningRefs[opening.Id] = doorId.Handle.Value;
            }
        }

        /// <summary>
        /// Cửa vẽ bằng BLOCK ĐỘNG (ADR-0011 I8a): chèn CHÍNH block động ở cấp ngoài cùng theo quy ước block cửa (gốc = mép bản lề trên mặt tường phía
        /// mở, xoay / lật reference theo bản lề + hướng mở), đặt tham số rộng / góc mở, tham số lật = 0, thuộc tính ánh xạ (tên, kích thước) — đối tác
        /// kéo tay nắm / bấm đúp sửa được; dữ liệu <see cref="OpeningRef"/> + vân tay như block cửa thường.
        /// </summary>
        private void RenderDynamicDoor(BlockTableRecord space, ObjectId blockId, BlockPlacement placement, BlockReference wallReference, Wall wall,
            WallOpening opening, string code)
        {
            BlockReference door = DoorBlocks.CreateReference(blockId, placement);
            door.SetDatabaseDefaults(_db);
            door.LayerId = Layer(LayerIds.Door);
            ObjectId doorId = _tr.AppendTo(space, door);
            door.SetByLayer();

            Dictionary<string, string> values = DynamicDoors.Attributes(opening, opening.Style, code);
            var definition = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            foreach (ObjectId entityId in definition)
            {
                if (!(_tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition attributeDefinition) || attributeDefinition.Constant)
                {
                    continue;
                }

                var attribute = new AttributeReference();
                attribute.SetAttributeFromBlock(attributeDefinition, door.BlockTransform);
                string? mapped = values.FirstOrDefault(v => DynamicDoors.Is(attributeDefinition.Tag, v.Key)).Value;
                attribute.TextString = mapped ?? attributeDefinition.TextString;
                door.AttributeCollection.AppendAttribute(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
            }

            var warnings = new List<string>();
            Dictionary<string, double> parameters = DynamicDoors.Values(opening, opening.Style);
            if (_keptDynamic.TryGetValue(opening.Id, out Dictionary<string, string>? kept))
            {
                // Tham số ngoài bảng ánh xạ (vd. dày khuôn, kiểu tay nắm) người dùng / đối tác đã chỉnh → giữ như lần vẽ trước.
                DynamicBlocks.ApplyChanges(door, kept
                    .Where(p => !parameters.Keys.Any(k => DynamicDoors.Is(p.Key, k)))
                    .Select(p => new FieldChange { Field = ChangeFields.DynamicPrefix + p.Key, After = p.Value }), new List<string>());
            }

            DynamicBlocks.Set(door, parameters, warnings);
            foreach (string warning in warnings.Distinct())
            {
                Warnings.Add($"Cửa {opening.Name}: {warning}");
            }

            EnvelopeStore.Write(_tr, door, OpeningRefStorage.Serializer.Wrap(new OpeningRef
            {
                WallId = wall.Id,
                WallHandle = wallReference.Handle.Value,
                OpeningId = opening.Id,
            }));
            Fingerprints.Stamp(_tr, door, OpeningObjects.BimId(opening), BimKinds.Door);
            wall.OpeningRefs[opening.Id] = doorId.Handle.Value;
        }

        /// <summary>Định nghĩa block cửa theo hình cục bộ (cùng tên = cùng hình → dùng lại). Nét trên layer 0 (theo layer của block cửa).</summary>
        private ObjectId EnsureOpeningBlock(string name, OpeningLocalSymbol local, Wall wall)
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            if (table.Has(name))
            {
                return table[name];
            }

            table.UpgradeOpen();
            var block = new BlockTableRecord { Name = name, Origin = Point3d.Origin, Comments = "TP-Arch: cửa / cửa sổ (block có thuộc tính)" };
            ObjectId blockId = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);

            void AddToBlock(Entity entity)
            {
                entity.SetDatabaseDefaults(_db);
                entity.LayerId = _db.LayerZero;
                block.AppendEntity(entity);
                _tr.AddNewlyCreatedDBObject(entity, true);
            }

            bool drewBlock = false;
            if (local.Block != null)
            {
                // Block tự vẽ của model (đã nạp vào bản vẽ bởi DoorBlocks.Ensure); thiếu → vẽ hình tham số.
                ObjectId model = DoorBlocks.Find(_tr, _db, local.Block.Name);
                if (!model.IsNull)
                {
                    AddToBlock(DoorBlocks.CreateReference(model, local.Block));
                    drewBlock = true;
                }
                else
                {
                    Warnings.Add($"Tường {wall.Name}: thiếu block cửa {local.Block.Name} — vẽ theo tham số.");
                }
            }

            if (!drewBlock)
            {
                foreach (Segment2 line in local.Lines)
                {
                    AddToBlock(EntityFactory.CreateLine(line));
                }

                foreach (ArcData arc in local.Arcs)
                {
                    AddToBlock(new Arc(arc.Center.ToPoint3d(), arc.Radius, arc.StartAngle, arc.EndAngle));
                }
            }

            foreach ((string tag, string prompt) in OpeningAttributeTags.All)
            {
                var attribute = new AttributeDefinition
                {
                    Tag = tag,
                    Prompt = prompt,
                    TextString = string.Empty,
                    Height = 50,
                    Invisible = true,
                    LockPositionInBlock = true,
                    Position = Point3d.Origin,
                };
                AddToBlock(attribute);
            }

            return blockId;
        }

        private List<DoorType> DoorTypes() => _doorTypes ??= DoorTypeStore.Read(_tr, _db, _settings, out _);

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

            // Tỉ lệ tự tính theo mật độ trên giấy + tỷ lệ bản vẽ (ADR-0018), không dùng số cố định.
            double scale = HatchPatternCatalog.ScaleFor(_db, material.Hatch, material.HatchSpacing, _settings.DrawingScale, material.HatchScale);
            foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in shape.HatchRegions)
            {
                try
                {
                    _tr.AppendHatch(block, region, material.Hatch, scale, Layer(LayerIds.WallHatch));
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    Warnings.Add($"Tường {wall.Name}: không tạo được hatch ({ex.ErrorStatus}) — vẽ không hatch.");
                }
            }
        }

        private static string FinishLayer(WallFinish finish) =>
            finish.Type == FinishType.Outer ? LayerIds.FinishOuter : LayerIds.FinishInner;

        /// <summary>Nét tường: đoạn tường cong vẽ bằng cung thật (G5b — <see cref="EntityFactory.CreateArcPolyline"/>).</summary>
        private void AddPolyline(BlockTableRecord block, IReadOnlyList<Vector2> points, bool closed, string layerId) =>
            Add(block, EntityFactory.CreateArcPolyline(points, closed), layerId);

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
                layerId = SymbolTables.EnsureLayer(_tr, _db, definition);
                _layers[id] = layerId;
            }

            return layerId;
        }
    }
}
