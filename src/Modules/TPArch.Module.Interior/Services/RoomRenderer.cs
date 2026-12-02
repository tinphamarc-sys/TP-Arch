using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Vẽ phòng (R4a, spec docs/specs/interior/rooms.md): BlockReference TẠI ĐIỂM TAG, block dùng chung <c>TPA_PHONG_…</c> chỉ chứa TAG (3 thuộc
    /// tính hiện + thông số ẩn, ADR-0011 I6) —
    /// biên phòng KHÔNG vẽ (bấm mép tường không chọn nhầm phòng); chọn tag → biên sáng tạm (<see cref="RoomHighlight"/>).
    /// </summary>
    internal sealed class RoomRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly LevelAnnotationScale _scales;
        private ObjectId _layer;

        public RoomRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _scales = new LevelAnnotationScale(tr, db);
        }

        public ObjectId Create(Room room) => Create(room, ObjectId.Null);

        /// <summary>Tạo phòng trong <paramref name="spaceId"/> (Null = không gian hiện tại): block tag dùng chung đặt tại điểm tag.</summary>
        public ObjectId Create(Room room, ObjectId spaceId)
        {
            var reference = new BlockReference(room.Label.ToPoint3d(), EnsureBlock(room.LevelId));
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer();
            ObjectId id = spaceId.IsNull
                ? _tr.AppendToCurrentSpace(_db, reference)
                : _tr.AppendTo((BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite), reference);
            reference.SetByLayer();
            ToolBlocks.SetAttributes(_tr, reference, InteriorObjects.RoomValues(room));
            ToolBlocks.SetHidden(_tr, reference, RoomAttributeTags.Visible.Select(v => v.Tag), RoomAttributeTags.HiddenLines(room));
            room.LevelMarkHandle = string.Empty; // phòng mới: cos riêng của nó
            SyncLevelMark(reference, room, null);
            EnvelopeStore.Write(_tr, reference, RoomStorage.Serializer.Wrap(room));
            Fingerprints.Stamp(_tr, reference, room.Id, BimKinds.Room);
            return id;
        }

        /// <summary>
        /// Vẽ lại phòng: block tag DÙNG CHUNG <c>TPA_PHONG_&lt;cỡ chữ&gt;_&lt;băm&gt;</c> (chỉ có thuộc tính: 3 dòng hiện + thông số ẩn, ADR-0011 I6) đặt tại
        /// điểm tag; bản COPY của AutoCAD → phòng mới (mã mới). Tag cũ (block *U tại gốc) chuyển ở lần vẽ lại đầu.
        /// </summary>
        public void Update(BlockReference reference, Room room) => Update(reference, room, true);

        /// <summary>
        /// Vẽ lại phòng. <paramref name="adoptVisibility"/> = true: dòng tên / diện tích người dùng / đối tác đã ẩn / hiện bằng Properties (AttributeReference.Invisible khác cờ
        /// của phòng) được nhận vào phòng trước khi vẽ (AGENTS.md mục 29, ADR-0011 — không đè im lặng). Nút mắt trên mini panel gọi <see cref="AdoptVisibility"/> TRƯỚC khi áp
        /// thay đổi của panel rồi vẽ với false.
        /// </summary>
        public void Update(BlockReference reference, Room room, bool adoptVisibility)
        {
            if (adoptVisibility)
            {
                AdoptVisibility(_tr, reference, room);
            }

            string? copiedFrom = null;
            if (ToolBlocks.IsCopy(_tr, _db, reference, o => RoomReader.TryRead(_tr, o) != null))
            {
                copiedFrom = room.Id;
                room.Id = Guid.NewGuid().ToString("D");
            }

            Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(_tr, reference); // dòng tên / diện tích người dùng đã kéo grip → giữ (AGENTS.md mục 29)
            ObjectId blockId = EnsureBlock(room.LevelId);
            ObjectId oldId = reference.BlockTableRecord;
            if (ToolBlocks.DefinitionOf(reference) != blockId) // người dùng đổi block tag thành block động → giữ (02/12)
            {
                reference.BlockTableRecord = blockId;
                ToolBlocks.PurgeUnused(_tr, oldId, InteriorObjects.RoomPrefix);
            }

            reference.Normal = Vector3d.ZAxis;
            reference.Position = room.Label.ToPoint3d();
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer();
            ToolBlocks.SetAttributes(_tr, reference, InteriorObjects.RoomValues(room), moved);
            ToolBlocks.SetHidden(_tr, reference, RoomAttributeTags.Visible.Select(v => v.Tag), RoomAttributeTags.HiddenLines(room)); // nút mắt mini panel phòng
            SyncLevelMark(reference, room, copiedFrom);
            EnvelopeStore.Write(_tr, reference, RoomStorage.Serializer.Wrap(room));
            Fingerprints.Stamp(_tr, reference, room.Id, BimKinds.Room);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>
        /// Ký hiệu cos mặt bằng dưới tag (R2, spec room-deploy câu 23 — cùng block mẫu tròn chia 4 với bộ triển khai, mục 31): block riêng cạnh tag, căn giữa dưới dòng diện
        /// tích. Đi theo tag theo Core <see cref="RoomLevelMarkRules.Place"/> (không dời hai lần khi MOVE cả hai; dời riêng → giữ chỗ người dùng). Chữ sửa bằng EATTEDIT giữ
        /// (<see cref="RoomLevelMarkRules.CosText"/>). Cờ ẩn → xóa cos. <paramref name="copiedFrom"/> = mã phòng gốc khi tag là bản COPY (nhận cos chép theo).
        /// </summary>
        private void SyncLevelMark(BlockReference tag, Room room, string? copiedFrom)
        {
            if (room.TagHideLevel && string.IsNullOrEmpty(room.LevelMarkHandle) && copiedFrom is null)
            {
                return; // ẩn, không còn cos — không quét không gian mỗi lần cập nhật
            }

            BlockReference? mark = ResolveLevelMark(_tr, _db, tag, room, copiedFrom);
            if (room.TagHideLevel)
            {
                mark?.Erase();
                room.LevelMarkHandle = string.Empty;
                return;
            }

            ProjectSettings levelSettings = _scales.Settings(_settings, room.LevelId);
            double scale = levelSettings.DrawingScale > 0 ? levelSettings.DrawingScale : 100;
            double h = SettingsRules.TextHeight(levelSettings);
            if (!(h > 0))
            {
                h = 250;
            }

            string autoCos = ProjectRules.FormatCos(room.FloorElevation);
            DeploySymbol symbol = LevelMarkTemplates.Build(LevelMarkTemplates.Circle, Vector2.Zero, autoCos, string.Empty, false, false, scale);
            ObjectId blockId = SymbolBlocks.Ensure(_tr, _db, symbol, StandardLayer(DeployLayers.Text));
            (double _, double tagHeight) = InteriorObjects.TagSize(room, h);
            Vector2 home = room.Label + LevelMarkTemplates.UnderTag(symbol, Vector2.Zero, tagHeight, h * InteriorObjects.LineGap);
            var values = symbol.Attributes.ToDictionary(a => a.Tag, a => a.Value, StringComparer.OrdinalIgnoreCase);
            bool userPlaced = false;
            if (mark is null)
            {
                mark = new BlockReference(home.ToPoint3d(), blockId) { ScaleFactors = new Scale3d(scale) };
                mark.SetDatabaseDefaults(_db);
                mark.LayerId = StandardLayer(DeployLayers.Symbol);
                _tr.AppendTo((BlockTableRecord)_tr.GetObject(tag.OwnerId, OpenMode.ForWrite), mark);
                mark.SetByLayer();
                ToolBlocks.SetAttributes(_tr, mark, values);
            }
            else
            {
                RoomLevelMark? last = RoomLevelMarkStorage.TryRead(EnvelopeStore.Read(_tr, mark));
                Vector2 current = new Vector2(mark.Position.X, mark.Position.Y);
                (Vector2 target, bool placed) = last is null ? (current, true) : RoomLevelMarkRules.Place(current, last, room.Label, home);
                userPlaced = placed;
                if (target.DistanceTo(current) > TPArch.Core.Geometry.Tolerance.Length)
                {
                    Vector2 d = target - current;
                    mark.TransformBy(Matrix3d.Displacement(new Vector3d(d.X, d.Y, 0))); // thuộc tính đi theo (không gán Position — mục 29)
                }

                values[LevelMarkTemplates.CosTag] = RoomLevelMarkRules.CosText(AttributeText(mark, LevelMarkTemplates.CosTag), last, autoCos);
                Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(_tr, mark);
                if (ToolBlocks.DefinitionOf(mark) != blockId)
                {
                    mark.BlockTableRecord = blockId;
                }

                if (Math.Abs(mark.ScaleFactors.X - scale) > 1e-9 && Math.Abs(mark.ScaleFactors.X - mark.ScaleFactors.Y) < 1e-9)
                {
                    mark.ScaleFactors = new Scale3d(scale); // đổi tỷ lệ tầng (B6c) — người dùng tự co giãn lệch tỷ lệ X / Y thì giữ
                }

                ToolBlocks.SetAttributes(_tr, mark, values, moved);
            }

            EnvelopeStore.Write(_tr, mark, RoomLevelMarkStorage.Serializer.Wrap(new RoomLevelMark
            {
                RoomId = room.Id,
                LabelX = room.Label.X,
                LabelY = room.Label.Y,
                MarkX = mark.Position.X,
                MarkY = mark.Position.Y,
                UserPlaced = userPlaced,
                Cos = autoCos,
            }));
            room.LevelMarkHandle = mark.Handle.ToString();
        }

        private string AttributeText(BlockReference reference, string tag)
        {
            foreach (ObjectId id in reference.AttributeCollection)
            {
                if (!id.IsErased && _tr.GetObject(id, OpenMode.ForRead, false, true) is AttributeReference attribute
                    && string.Equals(attribute.Tag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    return attribute.TextString;
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// Cos của phòng, mở GHI (layer khóa vẫn được): theo handle lưu trong phòng (đúng mã phòng); không có → tìm trong không gian chứa tag cos mang mã phòng (cắt / dán,
        /// MIRROR xóa gốc, dán từ bản vẽ khác → handle mới) hoặc mã phòng gốc khi là bản COPY (cos chép theo, trừ cos của phòng gốc) — gần tag nhất.
        /// </summary>
        private static BlockReference? ResolveLevelMark(Transaction tr, Database db, BlockReference tag, Room room, string? copiedFrom)
        {
            ObjectId own = copiedFrom is null ? HandleMark(tr, db, room.LevelMarkHandle) : ObjectId.Null; // ObjectId là struct: "is ObjectId" luôn đúng — phải xét IsNull
            if (!own.IsNull && Owner(tr, own) == room.Id)
            {
                return (BlockReference)tr.GetObject(own, OpenMode.ForWrite, false, true);
            }

            string wanted = copiedFrom ?? room.Id;
            string exclude = copiedFrom != null ? room.LevelMarkHandle : string.Empty;
            ObjectId best = ObjectId.Null;
            double bestDistance = double.MaxValue;
            foreach ((ObjectId id, Vector2 at) in MarksOf(tr, tag.OwnerId, wanted))
            {
                double distance = at.DistanceTo(room.Label);
                if (id.Handle.ToString() != exclude && distance < bestDistance)
                {
                    best = id;
                    bestDistance = distance;
                }
            }

            return best.IsNull ? null : (BlockReference)tr.GetObject(best, OpenMode.ForWrite, false, true);
        }

        /// <summary>Cos (còn sống) theo handle hex; không có → Null.</summary>
        private static ObjectId HandleMark(Transaction tr, Database db, string handle) =>
            !string.IsNullOrEmpty(handle) && long.TryParse(handle, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out long value)
            && db.TryGetObjectId(new Handle(value), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is BlockReference
                ? id
                : ObjectId.Null;

        /// <summary>Mã phòng ghi trên cos (rỗng = không phải cos phòng).</summary>
        private static string Owner(Transaction tr, ObjectId id) =>
            !id.IsNull && !id.IsErased && tr.GetObject(id, OpenMode.ForRead, false, true) is BlockReference mark && RoomLevelMarkStorage.TryRead(EnvelopeStore.Read(tr, mark)) is RoomLevelMark data
                ? data.RoomId
                : string.Empty;

        /// <summary>Các cos phòng trong không gian <paramref name="spaceId"/> (mã phòng <paramref name="roomId"/>; null = mọi cos).</summary>
        internal static IEnumerable<(ObjectId Id, Vector2 At)> MarksOf(Transaction tr, ObjectId spaceId, string? roomId)
        {
            RXClass referenceClass = RXObject.GetClass(typeof(BlockReference));
            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead, false, true);
                if (RoomLevelMarkStorage.TryRead(EnvelopeStore.Read(tr, reference)) is RoomLevelMark data && (roomId is null || data.RoomId == roomId))
                {
                    yield return (id, new Vector2(reference.Position.X, reference.Position.Y));
                }
            }
        }

        /// <summary>
        /// Xóa cos mồ côi trong không gian (phòng đã bị xóa bằng ERASE chỉ tag) — gọi cuối TPA_ROOM_UPDATE. <paramref name="roomIds"/> = mã các phòng còn sống.
        /// </summary>
        internal static int EraseOrphanMarks(Transaction tr, ObjectId spaceId, ICollection<string> roomIds)
        {
            int count = 0;
            foreach ((ObjectId id, Vector2 _) in MarksOf(tr, spaceId, null).ToList())
            {
                if (!roomIds.Contains(Owner(tr, id)))
                {
                    tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                    count++;
                }
            }

            return count;
        }

        /// <summary>Layer chuẩn của bảng ⚙ Tiêu chuẩn cho vai trò (ký hiệu / chữ).</summary>
        /// Chưa có trong bảng → CÙNG layer TPA_TK_* mà bộ triển khai dùng (tag / cos ở hai nơi không lệch layer — mục 31).
        private ObjectId StandardLayer(string role)
        {
            if (DeployLayers.SettingsLayerFor(role) is string id && _settings.FindLayer(id) is LayerDefinition definition)
            {
                return SymbolTables.EnsureLayer(_tr, _db, definition);
            }

            DeployLayerStyle style = DeployLayers.For(role);
            return SymbolTables.EnsureLayer(_tr, _db, style.Name, style.Color);
        }

        /// <summary>Ẩn / hiện thật trên bản chèn → cờ của phòng (chỉ block tag có tên TPA_PHONG_…; tag *U rất cũ bỏ qua).</summary>
        public static void AdoptVisibility(Transaction tr, BlockReference reference, Room room)
        {
            var block = (BlockTableRecord)tr.GetObject(TPArch.Cad.AutoCAD.Interop.ToolBlocks.DefinitionOf(reference), OpenMode.ForRead);
            if (!TPArch.Cad.AutoCAD.Interop.ToolBlocks.Is(block.Name, InteriorObjects.RoomPrefix) || reference.AttributeCollection.Count == 0)
            {
                return;
            }

            HashSet<string> hidden = ToolBlocks.HiddenTags(tr, reference, RoomAttributeTags.Visible.Select(v => v.Tag));
            room.TagHideName = hidden.Contains(RoomAttributeTags.Name);
            room.TagHideArea = hidden.Contains(RoomAttributeTags.AreaLine);

            // Cos dưới tag bị người dùng XÓA (handle còn trong bản vẽ nhưng đã xóa, không còn cos nào mang mã phòng — cắt / dán thì có) → ẩn cos, không tự vẽ lại (mục 29).
            if (!room.TagHideLevel && !string.IsNullOrEmpty(room.LevelMarkHandle)
                && long.TryParse(room.LevelMarkHandle, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out long value)
                && reference.Database.TryGetObjectId(new Handle(value), out ObjectId markId) && markId.IsErased && !MarksOf(tr, reference.OwnerId, room.Id).Any())
            {
                room.TagHideLevel = true;
            }
        }

        public void Erase(BlockReference reference)
        {
            if (RoomReader.TryRead(_tr, reference) is Room room && ResolveLevelMark(_tr, _db, reference, room, null) is BlockReference mark)
            {
                mark.Erase(); // xóa phòng → xóa cos của nó
            }

            ObjectId blockId = reference.BlockTableRecord;
            reference.Erase();
            ToolBlocks.PurgeUnused(_tr, blockId, InteriorObjects.RoomPrefix);
        }

        /// <summary>
        /// Nét mặt tường cùng tầng (tường chưa có tầng cũng tính) + độ kéo dài = bề dày lớn nhất. Đọc envelope tpa.wall trực tiếp
        /// (module Tường không cần được tham chiếu), gộp MOVE / ROTATE chưa vẽ lại của BlockReference.
        /// </summary>
        public static (List<Segment2> Lines, double Extend) FaceLines(Transaction tr, Database db, string levelId)
        {
            var lines = new List<Segment2>();
            double extend = 0;
            // Tường nét rời (nét tim, ADR-0021) + block tường cũ — phép dời / xoay đã gộp vào đường vẽ khi đọc.
            foreach (Wall wall in SpaceWalls(tr, db))
            {
                if (wall.LevelId.Length > 0 && levelId.Length > 0 && wall.LevelId != levelId)
                {
                    continue;
                }

                lines.AddRange(RoomRules.FaceLines(wall));
                extend = Math.Max(extend, wall.Thickness);
            }

            // X5: tường chuẩn hóa từ mặt bằng đối tác (trong xref) DỪNG ở mặt cột → mặt cột tool của xref cũng là biên phòng.
            if (db.CurrentSpaceId == SymbolUtilityServices.GetBlockModelSpaceId(db))
            {
                foreach (XrefModel xref in XrefModels.Read(tr, db).Where(x => x.OnLevel(levelId)))
                {
                    foreach (IReadOnlyList<Vector2> column in xref.ColumnOutlines)
                    {
                        lines.AddRange(Polyline2.Segments(column, true));
                    }
                }
            }

            return (lines, extend);
        }

        /// <summary>Mọi tường trong không gian đang vẽ (đọc envelope tpa.wall) — để trừ cửa khỏi diện tích tường phòng (R6a).</summary>
        public static List<Wall> AllWalls(Transaction tr, Database db)
        {
            var result = new List<Wall>();
            result.AddRange(SpaceWalls(tr, db)); // nét tim mới + block cũ (ADR-0021) + tường trong xref (X5)
            return result;
        }

        /// <summary>
        /// Tường của không gian đang vẽ + (đang ở Model) tường trong các xref đã chuẩn hóa — toạ độ file tổng, tầng theo xref (X5: đặt phòng / triển khai phòng trên file tổng
        /// dò phòng từ tường trong xref).
        /// </summary>
        private static IEnumerable<Wall> SpaceWalls(Transaction tr, Database db)
        {
            IEnumerable<Wall> own = TPArch.Cad.AutoCAD.Walls.WallEntities.InSpace(tr, db.CurrentSpaceId).Select(w => w.Wall);
            return db.CurrentSpaceId == SymbolUtilityServices.GetBlockModelSpaceId(db) ? own.Concat(XrefModels.Walls(tr, db)) : own;
        }

        internal static Vector2 Apply(Vector2 p, Matrix3d transform)
        {
            Point3d q = new Point3d(p.X, p.Y, 0).TransformBy(transform);
            return new Vector2(q.X, q.Y);
        }

        /// <summary>
        /// Block tag phòng dùng chung theo cỡ chữ + layer (tag v2, 25/11): tên (đậm, Arial Bold) + diện tích HIỆN căn giữa quanh gốc (= điểm tag) + thông số ẩn (cos
        /// sàn là thuộc tính ẩn — cos mặt bằng là ký hiệu riêng). Chữ trên layer chữ chuẩn (cùng tag của bộ triển khai), hệ số rộng 0,8. Ô chữ kéo grip được (mục 29).
        /// </summary>
        private ObjectId EnsureBlock(string? levelId)
        {
            double h = SettingsRules.TextHeight(_scales.Settings(_settings, levelId)); // cỡ chữ theo tỷ lệ tầng của phòng (B6c2)
            if (!(h > 0))
            {
                h = 250;
            }

            LayerDefinition definition = _settings.FindLayer(LayerIds.Room) ?? LayerIds.RoomFallback;
            string textLayer = _settings.FindLayer(LayerIds.Text)?.Layer ?? string.Empty;
            string name = InteriorObjects.RoomBlockName(h, definition.Layer + "|" + textLayer); // đổi layer chữ chuẩn → định nghĩa mới
            ObjectId found = ToolBlocks.Find(_tr, _db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                return found;
            }

            ObjectId blockId = ToolBlocks.Create(_tr, _db, name, "TP-Arch: tag phòng (thuộc tính TEN_PHONG… — dữ liệu BIM trên block reference)");
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            List<(double OffsetY, double Height)> layout = InteriorObjects.TagLayout(h, RoomAttributeTags.Visible.Count);
            for (int i = 0; i < RoomAttributeTags.Visible.Count; i++)
            {
                (string tag, string prompt) = RoomAttributeTags.Visible[i];
                var at = new Point3d(0, layout[i].OffsetY, 0);
                var attribute = new AttributeDefinition
                {
                    Tag = tag,
                    Prompt = prompt,
                    TextString = string.Empty,
                    Height = layout[i].Height,
                    LockPositionInBlock = false,
                };
                attribute.SetDatabaseDefaults(_db);
                string style = RoomAttributeTags.StyleOf(tag);
                attribute.TextStyleId = SymbolTables.EnsureTextStyle(_tr, _db, style, RoomAttributeTags.FontFor(style));
                attribute.WidthFactor = InteriorObjects.WidthFactor;
                attribute.LayerId = StandardLayer(DeployLayers.Text); // chữ tag lên layer chữ chuẩn — CÙNG layer với tag trên bộ triển khai (người dùng 25/11 "đồng bộ, layer")
                attribute.ColorIndex = 256;
                attribute.HorizontalMode = TextHorizontalMode.TextCenter;
                attribute.VerticalMode = TextVerticalMode.TextVerticalMid;
                attribute.Position = at;
                attribute.AlignmentPoint = at;
                block.AppendEntity(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
                attribute.AdjustAlignment(_db);
            }

            ToolBlocks.AddAttributeDefinitions(_tr, _db, blockId, RoomAttributeTags.Hidden, Point3d.Origin);
            return blockId;
        }

        private ObjectId Layer()
        {
            if (_layer.IsNull)
            {
                LayerDefinition definition = _settings.FindLayer(LayerIds.Room) ?? LayerIds.RoomFallback;
                _layer = SymbolTables.EnsureLayer(_tr, _db, definition);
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

            // Tag mới (I6): block TPA_PHONG_… đặt tại điểm tag → biến đổi tính từ tư thế lúc vẽ (dời tới điểm tag). Tag cũ: block *U tại gốc.
            Matrix3d transform = reference.BlockTransform;
            var block = (BlockTableRecord)tr.GetObject(TPArch.Cad.AutoCAD.Interop.ToolBlocks.DefinitionOf(reference), OpenMode.ForRead);
            if (TPArch.Cad.AutoCAD.Interop.ToolBlocks.Is(block.Name, InteriorObjects.RoomPrefix))
            {
                transform = transform * Matrix3d.Displacement(new Vector3d(-room.LabelX, -room.LabelY, 0));
            }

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
