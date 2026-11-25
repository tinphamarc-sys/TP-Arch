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

            if (ToolBlocks.IsCopy(_tr, _db, reference, o => RoomReader.TryRead(_tr, o) != null))
            {
                room.Id = Guid.NewGuid().ToString("D");
            }

            Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(_tr, reference); // dòng tên / diện tích người dùng đã kéo grip → giữ (AGENTS.md mục 29)
            ObjectId blockId = EnsureBlock(room.LevelId);
            ObjectId oldId = reference.BlockTableRecord;
            if (oldId != blockId)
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
            EnvelopeStore.Write(_tr, reference, RoomStorage.Serializer.Wrap(room));
            Fingerprints.Stamp(_tr, reference, room.Id, BimKinds.Room);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Ẩn / hiện thật trên bản chèn → cờ của phòng (chỉ block tag có tên TPA_PHONG_…; tag *U rất cũ bỏ qua).</summary>
        public static void AdoptVisibility(Transaction tr, BlockReference reference, Room room)
        {
            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (!block.Name.StartsWith(InteriorObjects.RoomPrefix, StringComparison.Ordinal) || reference.AttributeCollection.Count == 0)
            {
                return;
            }

            HashSet<string> hidden = ToolBlocks.HiddenTags(tr, reference, RoomAttributeTags.Visible.Select(v => v.Tag));
            room.TagHideName = hidden.Contains(RoomAttributeTags.Name);
            room.TagHideArea = hidden.Contains(RoomAttributeTags.AreaLine);
        }

        public void Erase(BlockReference reference)
        {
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
            foreach ((ObjectId _, Wall wall) in TPArch.Cad.AutoCAD.Walls.WallEntities.InSpace(tr, db.CurrentSpaceId))
            {
                if (wall.LevelId.Length > 0 && levelId.Length > 0 && wall.LevelId != levelId)
                {
                    continue;
                }

                lines.AddRange(RoomRules.FaceLines(wall));
                extend = Math.Max(extend, wall.Thickness);
            }

            return (lines, extend);
        }

        /// <summary>Mọi tường trong không gian đang vẽ (đọc envelope tpa.wall) — để trừ cửa khỏi diện tích tường phòng (R6a).</summary>
        public static List<Wall> AllWalls(Transaction tr, Database db)
        {
            var result = new List<Wall>();
            foreach ((ObjectId _, Wall wall) in TPArch.Cad.AutoCAD.Walls.WallEntities.InSpace(tr, db.CurrentSpaceId))
            {
                result.Add(wall); // nét tim mới + block cũ (ADR-0021)
            }

            return result;
        }

        internal static Vector2 Apply(Vector2 p, Matrix3d transform)
        {
            Point3d q = new Point3d(p.X, p.Y, 0).TransformBy(transform);
            return new Vector2(q.X, q.Y);
        }

        /// <summary>
        /// Block tag phòng dùng chung theo cỡ chữ + layer (tag v2, 25/11): tên (đậm, Arial Bold) + diện tích HIỆN căn giữa quanh gốc (= điểm tag) + thông số ẩn (cos
        /// sàn là thuộc tính ẩn — cos mặt bằng là ký hiệu riêng). Nét trên layer 0 (theo layer của block reference). Ô chữ kéo grip được (mục 29).
        /// </summary>
        private ObjectId EnsureBlock(string? levelId)
        {
            double h = SettingsRules.TextHeight(_scales.Settings(_settings, levelId)); // cỡ chữ theo tỷ lệ tầng của phòng (B6c2)
            if (!(h > 0))
            {
                h = 250;
            }

            LayerDefinition definition = _settings.FindLayer(LayerIds.Room) ?? LayerIds.RoomFallback;
            string name = InteriorObjects.RoomBlockName(h, definition.Layer);
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            if (table.Has(name) && !table[name].IsErased)
            {
                return table[name];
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
                attribute.LayerId = _db.LayerZero;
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
            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (block.Name.StartsWith(InteriorObjects.RoomPrefix, StringComparison.OrdinalIgnoreCase))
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
