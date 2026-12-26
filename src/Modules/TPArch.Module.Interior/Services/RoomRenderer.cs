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

        /// <summary>Số chỉ trần / len vẽ trước tag đã gắn vào các phòng bộ vẽ này vừa tạo (<see cref="MoldingRoomBinder"/>).</summary>
        public int AdoptedMoldings { get; private set; }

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
            room.TagLayer = reference.Layer;
            room.LevelMarkHandle = string.Empty; // phòng mới: cos riêng của nó
            SyncLevelMark(reference, room, null, false, null);
            EnvelopeStore.Write(_tr, reference, RoomStorage.Serializer.Wrap(room));
            Fingerprints.Stamp(_tr, reference, room.Id, BimKinds.Room);
            AdoptedMoldings += MoldingRoomBinder.Adopt(_tr, _db, _settings, room, null); // chỉ trần / len vẽ trước khi có tag (24/12)
            return id;
        }

        /// <summary>
        /// Viết lại tag phòng theo dữ liệu: đổi chữ ngay trên thuộc tính đang có; chỗ chỉ đổi khi điểm tag đổi. Góc xoay, lật, cỡ, layer, màu, dòng chữ kéo riêng, block người dùng tự thay đều giữ
        /// (AGENTS mục 29, 37). Cỡ chữ / layer chữ chuẩn đổi → sang định nghĩa <c>TPA_PHONG_…</c> mới. Bản COPY của AutoCAD → phòng mới (mã mới). Tag trước I6 (block *U đặt tại gốc) → dựng lại.
        /// </summary>
        /// <param name="adoptVisibility">true: dòng tên / diện tích, cos người dùng / đối tác đã ẩn, xóa thì nhận vào phòng trước khi vẽ (không đè im lặng). Nút mắt trên mini panel gọi
        /// <see cref="AdoptVisibility"/> TRƯỚC khi áp thay đổi của panel rồi vẽ với false.</param>
        /// <param name="scope">Các thứ người dùng vừa sửa (handle); null = không phải sau một lệnh AutoCAD.</param>
        public void Update(BlockReference reference, Room room, bool adoptVisibility = true, ICollection<long>? scope = null)
        {
            BringLevelMarkBack(room);
            if (adoptVisibility)
            {
                AdoptVisibility(_tr, reference, room);
            }

            BimFingerprint? stamp = Fingerprints.Read(_tr, reference);
            string? copiedFrom = null;
            if (ToolBlocks.IsCopy(_tr, _db, reference, o => RoomReader.TryRead(_tr, o) != null) || (RoomPose.IsPasted(reference, stamp) && HasTwin(reference, room.Id)))
            {
                copiedFrom = room.Id;
                room.Id = Guid.NewGuid().ToString("D");
            }

            bool redrawn = WriteTag(reference, room, stamp);
            SyncLevelMark(reference, room, copiedFrom, redrawn, scope);
            EnvelopeStore.Write(_tr, reference, RoomStorage.Serializer.Wrap(room));
            Fingerprints.Stamp(_tr, reference, room.Id, BimKinds.Room);
            reference.RecordGraphicsModified(true);
            if (copiedFrom != null)
            {
                AdoptedMoldings += MoldingRoomBinder.Adopt(_tr, _db, _settings, room, copiedFrom); // chép cả phòng: chỉ / len chép theo thuộc phòng MỚI, không còn của phòng gốc
            }
        }

        /// <summary>Cắt một lần dán nhiều lần: tag gốc không còn, nhưng bản dán trước đã mang mã phòng này.</summary>
        private bool HasTwin(BlockReference reference, string roomId) => RoomReader.All(_tr, _db).Any(r => r.Id != reference.ObjectId && r.Room.Id == roomId);

        /// <returns>true = tag vừa sang định nghĩa khác (tỷ lệ tầng / cỡ chữ chuẩn đổi).</returns>
        private bool WriteTag(BlockReference reference, Room room, BimFingerprint? stamp)
        {
            ObjectId wanted = EnsureBlock(room.LevelId), current = ToolBlocks.DefinitionOf(reference), drawn = reference.BlockTableRecord;
            var definition = (BlockTableRecord)_tr.GetObject(current, OpenMode.ForRead);
            Dictionary<string, string> values = InteriorObjects.RoomValues(room);
            bool swap = current != wanted && (definition.IsAnonymous || ToolBlocks.Is(definition.Name, InteriorObjects.RoomPrefix));
            if (definition.IsAnonymous)
            {
                reference.BlockTableRecord = wanted;
                reference.Normal = Vector3d.ZAxis;
                reference.Position = room.Label.ToPoint3d();
                reference.Rotation = 0;
                reference.ScaleFactors = new Scale3d(1);
                ToolBlocks.SetAttributes(_tr, reference, values);
            }
            else
            {
                Vector2 shift = room.Label - reference.Position.ToVector2();
                if (shift.Length > TPArch.Core.Geometry.Tolerance.Length)
                {
                    reference.TransformBy(Matrix3d.Displacement(new Vector3d(shift.X, shift.Y, 0))); // thuộc tính đi theo (không gán Position — mục 29)
                }

                if (swap)
                {
                    Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(_tr, reference); // dòng tên / diện tích người dùng đã kéo grip → giữ (AGENTS.md mục 29)
                    reference.BlockTableRecord = wanted;
                    ToolBlocks.SetAttributes(_tr, reference, values, moved);
                }
                else
                {
                    ToolBlocks.SetTexts(_tr, reference, values);
                }
            }

            if (swap)
            {
                ToolBlocks.PurgeUnused(_tr, drawn, InteriorObjects.RoomPrefix);
            }

            ToolBlocks.SetHidden(_tr, reference, RoomAttributeTags.Visible.Select(v => v.Tag), RoomAttributeTags.HiddenLines(room)); // nút mắt mini panel phòng

            // Layer: tag còn ở layer tool đặt → theo ⚙ Tiêu chuẩn; người dùng đã chuyển layer → để yên.
            string last = room.TagLayer ?? stamp?.Layer ?? reference.Layer;
            if (string.Equals(reference.Layer, last, StringComparison.OrdinalIgnoreCase))
            {
                if (reference.LayerId != Layer())
                {
                    reference.LayerId = Layer();
                }

                last = reference.Layer;
            }

            room.TagLayer = last;
            return swap;
        }

        /// <summary>
        /// Ký hiệu cos mặt bằng dưới tag (R2, spec room-deploy câu 23 — cùng block mẫu tròn chia 4 với bộ triển khai, mục 31): block riêng cạnh tag, căn giữa dưới dòng diện
        /// tích. Đi theo tag (dời, xoay, lật, phóng) theo Core <see cref="RoomLevelMarkRules.Follow"/>: chọn cả hai thì không làm hai lần, sửa riêng cos → giữ chỗ, góc, cỡ người dùng để. Chữ sửa bằng
        /// EATTEDIT giữ (<see cref="RoomLevelMarkRules.CosText"/>). Cờ ẩn → xóa cos. <paramref name="copiedFrom"/> = mã phòng gốc khi tag là bản COPY (nhận cos chép theo).
        /// </summary>
        /// <param name="redrawn">Tag vừa sang định nghĩa khác — bản vẽ trước 26/12 chưa ghi tỷ lệ của cos: đưa cos về đúng tỷ lệ tầng như hồi đó.</param>
        private void SyncLevelMark(BlockReference tag, Room room, string? copiedFrom, bool redrawn, ICollection<long>? scope)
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
            DeploySymbol Symbol(bool left) => LevelMarkTemplates.Build(LevelMarkTemplates.Circle, Vector2.Zero, autoCos, string.Empty, false, left, scale);
            ObjectId Definition(bool left) => SymbolBlocks.Ensure(_tr, _db, Symbol(left), StandardLayer(DeployLayers.Text));
            DeploySymbol symbol = Symbol(false);
            (double _, double tagHeight) = InteriorObjects.TagSize(room, h);
            Vector2 home = LevelMarkTemplates.UnderTag(symbol, Vector2.Zero, tagHeight, h * InteriorObjects.LineGap); // so với điểm tag, khi tag đứng thẳng cỡ 1
            var values = symbol.Attributes.ToDictionary(a => a.Tag, a => a.Value, StringComparer.OrdinalIgnoreCase);
            BlockPose pose = tag.ToPose();
            var last = new RoomLevelMark();
            double rescale = 1;
            bool touched = false;
            if (mark is null)
            {
                mark = new BlockReference((room.Label + home).ToPoint3d(), Definition(false)) { ScaleFactors = new Scale3d(scale) };
                mark.SetDatabaseDefaults(_db);
                mark.LayerId = StandardLayer(DeployLayers.Symbol);
                _tr.AppendTo((BlockTableRecord)_tr.GetObject(tag.OwnerId, OpenMode.ForWrite), mark);
                mark.SetByLayer();
                ToolBlocks.SetAttributes(_tr, mark, values);
                last.Remember(new BlockPose(room.Label), mark.ToPose(), scale); // vẽ cho tag đứng thẳng, rồi đi theo góc và cỡ thật của tag như mọi cos khác
            }
            else if (RoomLevelMarkStorage.TryRead(EnvelopeStore.Read(_tr, mark)) is RoomLevelMark stored)
            {
                last = stored;
                touched = scope is null || scope.Contains(mark.Handle.Value);
                BlockPose now = mark.ToPose();
                rescale = last.Scale > 0 ? scale / last.Scale : redrawn && now.Uniform && now.Size > 0 ? scale / now.Size : 1;
                values[LevelMarkTemplates.CosTag] = RoomLevelMarkRules.CosText(AttributeText(mark, LevelMarkTemplates.CosTag), last, autoCos);
            }
            else
            {
                last.UserPlaced = true; // dữ liệu cos hỏng: để yên chỗ của nó
                last.Remember(pose, mark.ToPose(), scale);
            }

            if (!ToolBlocks.Is(((BlockTableRecord)_tr.GetObject(ToolBlocks.DefinitionOf(tag), OpenMode.ForRead)).Name, InteriorObjects.RoomPrefix))
            {
                pose = pose.Sized(last.TagScaleX == 0 ? 1 : Math.Sqrt(Math.Abs(last.TagScaleX * last.TagScaleY))); // block người dùng tự thay: cỡ của nó là đơn vị riêng
            }

            (PlanarMap move, bool placed) = RoomLevelMarkRules.Follow(mark.ToPose(), last, pose, home, rescale, touched);
            if (!move.IsIdentity(TPArch.Core.Geometry.Tolerance.Length))
            {
                mark.TransformBy(move.ToMatrix3d()); // thuộc tính đi theo
            }

            LevelSymbols.Dress(_tr, mark, Definition, values);
            var data = new RoomLevelMark { RoomId = room.Id, UserPlaced = placed, Cos = autoCos };
            data.Remember(pose, mark.ToPose(), scale);
            EnvelopeStore.Write(_tr, mark, RoomLevelMarkStorage.Serializer.Wrap(data));
            room.LevelMarkHandle = mark.Handle.ToString();
        }

        /// <summary>Khóa sổ <see cref="EditSync.NoteRemoved"/> của cos tool xóa theo tag.</summary>
        private static string LevelMarkKey(string roomId) => "roomcos:" + roomId;

        /// <summary>
        /// Tag vừa bị XÓA → cos của nó mất theo, nhớ lại để OOPS / cắt dán lấy lại đúng cos cũ. Tag EXPLODE / đóng block → cos ở lại, thành block thường của người dùng.
        /// </summary>
        /// <param name="tag">Tag đã xóa (mở openErased).</param>
        public static bool ReleaseLevelMark(Transaction tr, Database db, BlockReference tag, Room room, bool erase)
        {
            if (!(ResolveLevelMark(tr, db, tag, room, null) is BlockReference mark))
            {
                return false;
            }

            if (erase)
            {
                EditSync.NoteRemoved(db, LevelMarkKey(room.Id), mark);
                mark.Erase();
            }
            else
            {
                EnvelopeStore.StripData(tr, mark);
            }

            return true;
        }

        /// <summary>Phòng (tag còn hay vừa bị xóa) đang có cos trên bản vẽ — chỉ đọc.</summary>
        public static bool HasLevelMark(Transaction tr, Database db, BlockReference tag, Room room) => !LevelMarkId(tr, db, tag, room, null).IsNull;

        /// <summary>Cos tool đã xóa theo tag của phòng này (tag vừa OOPS / dán lại thì lấy lại); không có → false.</summary>
        public static bool HasRemovedLevelMark(Database db, Room room) => !EditSync.Removed(db, LevelMarkKey(room.Id)).IsNull;

        private void BringLevelMarkBack(Room room)
        {
            ObjectId id = EditSync.Removed(_db, LevelMarkKey(room.Id));
            if (!id.IsNull && !room.TagHideLevel)
            {
                _tr.GetObject(id, OpenMode.ForWrite, true, true).Erase(false);
                room.LevelMarkHandle = id.Handle.ToString();
            }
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

        /// <summary>Cos của phòng, mở GHI (layer khóa vẫn được); không có → null.</summary>
        private static BlockReference? ResolveLevelMark(Transaction tr, Database db, BlockReference tag, Room room, string? copiedFrom)
        {
            ObjectId id = LevelMarkId(tr, db, tag, room, copiedFrom);
            return id.IsNull ? null : (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
        }

        /// <summary>
        /// Cos của phòng: theo handle lưu trong phòng (đúng mã phòng); không có → tìm trong không gian chứa tag cos mang mã phòng (cắt / dán,
        /// MIRROR xóa gốc, dán từ bản vẽ khác → handle mới) hoặc mã phòng gốc khi là bản COPY (cos chép theo, trừ cos của phòng gốc) — gần tag nhất.
        /// </summary>
        private static ObjectId LevelMarkId(Transaction tr, Database db, BlockReference tag, Room room, string? copiedFrom)
        {
            ObjectId own = copiedFrom is null ? HandleMark(tr, db, room.LevelMarkHandle) : ObjectId.Null; // ObjectId là struct: "is ObjectId" luôn đúng — phải xét IsNull
            if (!own.IsNull && Owner(tr, own) == room.Id)
            {
                return own;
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

            return best;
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

        /// <summary>Layer chuẩn của vai trò (ký hiệu / chữ) — cùng layer với bộ triển khai (<see cref="RoleLayers"/>).</summary>
        private ObjectId StandardLayer(string role) => RoleLayers.Ensure(_tr, _db, _settings, role);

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
        public static (List<Segment2> Lines, double Extend) FaceLines(Transaction tr, Database db, string levelId) => FaceLines(tr, db, levelId, SpaceWalls(tr, db));

        /// <summary>Như trên, tường đã đọc sẵn (<see cref="AllWalls"/>) — lệnh cần cả mặt tường lẫn cửa thì đọc bản vẽ một lần.</summary>
        public static (List<Segment2> Lines, double Extend) FaceLines(Transaction tr, Database db, string levelId, IEnumerable<Wall> walls)
        {
            var lines = new List<Segment2>();
            double extend = 0;
            // Tường nét rời (nét tim, ADR-0021) + block tường cũ — phép dời / xoay đã gộp vào đường vẽ khi đọc.
            foreach (Wall wall in walls)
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
        public static Room? TryRead(Transaction tr, DBObject obj) =>
            obj is BlockReference reference && Stored(tr, reference) is Room room ? RoomPose.Apply(tr, reference, room) : null; // tag dời / dán chưa ghi lại → phòng theo chỗ tag (dùng chung với bộ triển khai)

        /// <summary>Phòng đúng như lúc tool ghi, chưa tính tag vừa dời đi đâu.</summary>
        public static Room? Stored(Transaction tr, BlockReference reference) => Decode(EnvelopeStore.Read(tr, reference));

        /// <summary>Phòng của một tag vừa bị xóa (mở openErased).</summary>
        public static Room? Erased(Transaction tr, BlockReference reference) => Decode(EnvelopeStore.ReadErased(tr, reference));

        private static Room? Decode(DataEnvelope? envelope)
        {
            if (!RoomStorage.IsRoom(envelope))
            {
                return null;
            }

            try
            {
                return RoomStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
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
