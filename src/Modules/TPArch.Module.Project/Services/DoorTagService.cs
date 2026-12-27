using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Ký hiệu cửa quét chọn (V8b, người dùng chốt 09/12 — spec <c>docs/specs/project/annotate-free.md</c> mục 2b): block có thuộc tính đặt riêng ngoài Model (ADR-0010), hình mm
    /// giấy, bản chèn có tỷ lệ = mẫu số tỷ lệ (AGENTS mục 31). Dữ liệu trên bản chèn (<see cref="DoorTagLink"/>) + cách hiện chung trong NOD (<see cref="DoorTagRules.NodKey"/>).
    /// Luật thuần ở Core (<see cref="DoorTagRules"/>).
    /// </summary>
    internal static class DoorTagService
    {
        /// <summary>Cửa được quét: mã ô cửa, tường chứa nó (toạ độ bản vẽ này), handle tường tool (0 = cửa xref), số liệu ghi lên ký hiệu.</summary>
        internal sealed class Door
        {
            public Door(string id, Wall wall, WallOpening opening, long wallHandle, DoorTagValues values)
            {
                Id = id;
                Wall = wall;
                Opening = opening;
                WallHandle = wallHandle;
                Values = values;
            }

            public string Id { get; }

            public Wall Wall { get; }

            public WallOpening Opening { get; }

            public long WallHandle { get; }

            public DoorTagValues Values { get; }
        }

        // ---------- Cách hiện chung ----------

        public static DoorTagLook ReadLook(Transaction tr, Database db)
        {
            try
            {
                return EnvelopeStore.ReadNamed(tr, db, DoorTagRules.NodKey) is DataEnvelope envelope && envelope.Type == DoorTagRules.LookType
                    ? DoorTagRules.Looks.Unwrap(envelope)
                    : new DoorTagLook();
            }
            catch (System.Exception)
            {
                return new DoorTagLook(); // hỏng / bản mới hơn: mặc định (không ghi đè trừ khi người dùng đổi)
            }
        }

        public static void WriteLook(Transaction tr, Database db, DoorTagLook look) =>
            EnvelopeStore.WriteNamed(tr, db, DoorTagRules.NodKey, DoorTagRules.Looks.Wrap(look ?? new DoorTagLook()));

        public static double DrawingScale(ProjectSettings settings) => settings?.DrawingScale > 0 ? settings.DrawingScale : 100;

        // ---------- Số liệu cửa ----------

        /// <summary>Bộ kiểu cửa của bản vẽ (đã lưu; chưa có → mặc định).</summary>
        public static List<DoorType> DoorTypes(Transaction tr, Database db, ProjectSettings settings)
        {
            try
            {
                if (EnvelopeStore.ReadNamed(tr, db, DoorTypeStorage.Key) is DataEnvelope envelope && envelope.Type == DoorTypeStorage.DataType)
                {
                    List<DoorType> types = DoorTypeStorage.Serializer.Unwrap(envelope).Types;
                    if (types.Count > 0)
                    {
                        return types;
                    }
                }
            }
            catch (System.Exception)
            {
                // Hỏng / bản mới hơn: mặc định.
            }

            return DoorTypeRules.Defaults(settings);
        }

        /// <summary>Số liệu cửa tool vẽ: mã của kiểu (kiểu đã xóa → tên ô cửa).</summary>
        public static DoorTagValues ToolValues(WallOpening opening, IReadOnlyCollection<DoorType> types) =>
            new DoorTagValues(DoorTypeRules.Find(types, opening.TypeId)?.Code ?? opening.Name ?? string.Empty, opening.Width, opening.Height, opening.SillHeight);

        /// <summary>Tường tool đọc từ bản chèn / nét mang dữ liệu tường; không phải tường → null.</summary>
        public static Wall? ReadWall(Transaction tr, Entity entity)
        {
            if (entity is null || entity.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, entity);
            if (!WallStorage.IsWall(envelope))
            {
                return null;
            }

            try
            {
                return WallStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Tường tool theo handle; handle của CỬA TỰ DO (10/12) → tường mang ảo của nó (mã ô cửa giữ nguyên) — ký hiệu / bảng cửa đọc như cửa trên tường.</summary>
        public static Wall? WallByHandle(Transaction tr, Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Entity entity
                ? ReadWall(tr, entity) ?? FreeDoorEntities.PlacedWall(tr, entity)
                : null;

        /// <summary>
        /// Đọc số liệu cửa cho nhiều ký hiệu trong MỘT giao dịch: tường đọc một lần theo handle, xref + bộ kiểu cửa đã lưu đọc một lần khi cần (AGENTS mục 33 — không đọc dữ liệu
        /// trong vòng lặp từng ký hiệu).
        /// </summary>
        public sealed class DoorReader
        {
            private readonly Transaction _tr;
            private readonly Database _db;
            private readonly IReadOnlyCollection<DoorType> _types;
            private readonly Dictionary<long, Wall?> _walls = new Dictionary<long, Wall?>();
            private IReadOnlyList<XrefModel>? _models;
            private List<DoorType>? _stored;
            private bool _storedRead;
            private DoorBuildSet? _builds;

            public DoorReader(Transaction tr, Database db, IReadOnlyCollection<DoorType> types)
            {
                _tr = tr;
                _db = db;
                _types = types;
            }

            /// <summary>Số liệu hiện tại của cửa mà ký hiệu ghi; cửa đã xóa / xref chưa tải → null (ký hiệu giữ nguyên chữ — người dùng chốt câu 3).</summary>
            public DoorTagValues? Values(DoorTagLink link)
            {
                if (link is null || link.DoorId.Length == 0)
                {
                    return null;
                }

                if (link.WallHandle != 0)
                {
                    if (!_walls.TryGetValue(link.WallHandle, out Wall? wall))
                    {
                        wall = WallByHandle(_tr, _db, link.WallHandle);
                        _walls[link.WallHandle] = wall;
                    }

                    WallOpening? opening = wall?.Openings.FirstOrDefault(o => o.Id == link.DoorId);
                    return opening is null ? null : ToolValues(opening, _types);
                }

                _models ??= XrefModels.ReadDeep(_tr, _db); // kể cả xref trong block / lồng xref (14/12)
                if (!(XrefModels.FindOpening(_models, link.DoorId) is (XrefModel _, WallOpening door)))
                {
                    return null;
                }

                if (!_storedRead)
                {
                    _stored = Commands.ProjectCommands.ReadStoredDoorTypes(_tr, _db);
                    _storedRead = true;
                }

                PartnerOpeningState state = XrefDoorEdits.State(door, _stored);
                return new DoorTagValues(state.Code, door.Width, state.Height, state.Sill);
            }

            /// <summary>
            /// Số liệu một cột bảng cửa (spec project/door-board.md B2 / B4): mã, tên + cấu tạo của kiểu, cỡ, bậu, dày tường, mẫu mặt đứng / mặt bằng (mẫu riêng của ô cửa trước,
            /// rồi của kiểu). Cửa đã xóa / xref chưa tải → null.
            /// </summary>
            public DoorBoardDoor? BoardDoor(string doorId, long wallHandle)
            {
                if (string.IsNullOrEmpty(doorId))
                {
                    return null;
                }

                if (wallHandle != 0)
                {
                    if (!_walls.TryGetValue(wallHandle, out Wall? wall))
                    {
                        wall = WallByHandle(_tr, _db, wallHandle);
                        _walls[wallHandle] = wall;
                    }

                    WallOpening? opening = wall?.Openings.FirstOrDefault(o => o.Id == doorId);
                    if (wall is null || opening is null)
                    {
                        return null;
                    }

                    DoorType? type = DoorTypeRules.Find(_types, opening.TypeId);
                    string toolCode = type?.Code ?? opening.Name ?? string.Empty;
                    return Board(toolCode, type, opening.Width, opening.Height, opening.SillHeight, wall.Thickness, opening.Style, type?.Style, Build(toolCode, type));
                }

                _models ??= XrefModels.ReadDeep(_tr, _db); // kể cả xref trong block / lồng xref (14/12)
                if (!(XrefModels.FindOpening(_models, doorId) is (XrefModel model, WallOpening door)))
                {
                    return null;
                }

                if (!_storedRead)
                {
                    _stored = Commands.ProjectCommands.ReadStoredDoorTypes(_tr, _db);
                    _storedRead = true;
                }

                PartnerOpeningState state = XrefDoorEdits.State(door, _stored);
                DoorType? byCode = (_stored ?? Enumerable.Empty<DoorType>()).Concat(_types)
                    .FirstOrDefault(t => string.Equals(t.Code, state.Code, StringComparison.OrdinalIgnoreCase));
                string raw = model.RawId(door.Id);
                double depth = model.DoorWalls.FirstOrDefault(w => w.Openings.Any(o => o.Id == doorId || o.Id == raw))?.Thickness ?? 0;
                return Board(state.Code, byCode, door.Width, state.Height, state.Sill, depth, state.Style, byCode?.Style, Build(state.Code, byCode));
            }

            /// <summary>Cấu tạo của mã (panel cửa ▸ Cấu tạo — 10/12, theo mã); chưa gõ → cấu tạo của kiểu (dữ liệu cũ). Bộ cấu tạo đọc MỘT lần (mục 33).</summary>
            private string Build(string code, DoorType? type)
            {
                _builds ??= DoorBuildStore.Read(_tr, _db);
                string text = DoorBuildRules.Get(_builds, code);
                return text.Length > 0 ? text : type?.Construction ?? string.Empty;
            }

            private static DoorBoardDoor Board(string code, DoorType? type, double width, double height, double sill, double depth, OpeningStyle? own, OpeningStyle? typeStyle, string build) =>
                new DoorBoardDoor
                {
                    Code = code,
                    Name = type?.Description ?? string.Empty,
                    Construction = build,
                    Width = width,
                    Height = height,
                    Sill = sill,
                    Depth = depth,
                    Elevation = own?.Sample(DoorViewKind.Elevation) ?? typeStyle?.Sample(DoorViewKind.Elevation),
                    Plan = own?.Sample(DoorViewKind.Plan) ?? typeStyle?.Sample(DoorViewKind.Plan),
                };
        }

        // ---------- Ký hiệu trong bản vẽ ----------

        public static bool IsTag(DBObject obj)
        {
            using (ResultBuffer? data = obj?.GetXDataForApplication(DoorTagRules.XDataApp))
            {
                return data != null;
            }
        }

        public static DoorTagLink? Link(Transaction tr, Entity entity)
        {
            if (entity is null || entity.ExtensionDictionary.IsNull)
            {
                return null;
            }

            try
            {
                DataEnvelope? envelope = EnvelopeStore.Read(tr, entity);
                return DoorTagRules.IsLink(envelope) ? DoorTagRules.Links.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Mọi ký hiệu cửa của bản vẽ (duyệt bản chèn của các block ký hiệu — không duyệt cả Model). Bản chèn mở để đọc.</summary>
        public static List<(BlockReference Reference, DoorTagLink Link)> Tags(Transaction tr, Database db)
        {
            var result = new List<(BlockReference, DoorTagLink)>();
            foreach (ObjectId recordId in (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))
            {
                var record = (BlockTableRecord)tr.GetObject(recordId, OpenMode.ForRead);
                if (record.IsLayout || record.IsFromExternalReference || !ToolBlocks.Is(record.Name, DoorTagRules.BlockPrefix))
                {
                    continue;
                }

                var ids = new List<ObjectId>();
                ids.AddRange(record.GetBlockReferenceIds(true, false).Cast<ObjectId>());
                foreach (ObjectId anonymousId in record.GetAnonymousBlockIds())
                {
                    // Người dùng BEDIT thành block động: bản chèn trỏ block *U — vẫn là ký hiệu cửa (chữ theo cửa, không tag trùng).
                    ids.AddRange(((BlockTableRecord)tr.GetObject(anonymousId, OpenMode.ForRead)).GetBlockReferenceIds(true, false).Cast<ObjectId>());
                }

                foreach (ObjectId id in ids)
                {
                    if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && Link(tr, reference) is DoorTagLink link)
                    {
                        result.Add((reference, link));
                    }
                }
            }

            return result;
        }

        /// <summary>Mã các cửa đã có ký hiệu (không tag hai lần).</summary>
        public static HashSet<string> TaggedDoors(Transaction tr, Database db) =>
            new HashSet<string>(Tags(tr, db).Select(t => t.Link.DoorId).Where(id => id.Length > 0), StringComparer.Ordinal);

        // ---------- Vẽ ----------

        /// <summary>Định nghĩa block cho hình <paramref name="shape"/> (cùng hình dùng lại; người dùng BEDIT block thì giữ bản của họ).</summary>
        public static ObjectId EnsureBlock(Transaction tr, Database db, DoorTagShape shape)
        {
            string name = DoorTagRules.BlockName(shape);
            ObjectId found = ToolBlocks.Find(tr, db, name);
            if (!found.IsNull)
            {
                ToolBlocks.FollowInsert(tr, found, texts: false);
                return found;
            }

            ObjectId blockId = ToolBlocks.Create(tr, db, name, "TP-Arch: ký hiệu cửa (block có thuộc tính, mm giấy × tỷ lệ)");
            var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForWrite);

            void Add(Entity entity)
            {
                entity.SetDatabaseDefaults(db);
                entity.LayerId = db.LayerZero;
                EntityFactory.ReadableText(tr, db, entity);
                block.AppendEntity(entity);
                tr.AddNewlyCreatedDBObject(entity, true);
            }

            if (shape.Wipeout && shape.CircleRadius > 0)
            {
                AddWipeout(tr, db, block, shape.CircleRadius);
            }

            if (shape.Outline.Count > 1)
            {
                var outline = new Polyline();
                for (int i = 0; i < shape.Outline.Count; i++)
                {
                    outline.AddVertexAt(i, new Point2d(shape.Outline[i].X, shape.Outline[i].Y), i < shape.Bulges.Count ? shape.Bulges[i] : 0, 0, 0);
                }

                outline.Closed = true;
                Add(outline);
            }

            if (shape.CircleRadius > 0)
            {
                Add(new Circle(Point3d.Origin, Vector3d.ZAxis, shape.CircleRadius));
            }

            if (shape.EllipseA > 0 && shape.EllipseB > 0)
            {
                Add(new Ellipse(Point3d.Origin, Vector3d.ZAxis, new Vector3d(shape.EllipseA, 0, 0), shape.EllipseB / shape.EllipseA, 0, Math.PI * 2));
            }

            foreach (TPArch.Core.Geometry.Segment2 line in shape.Dividers)
            {
                Add(EntityFactory.CreateLine(line));
            }

            foreach (DoorTagRow row in shape.Rows)
            {
                var attribute = new AttributeDefinition
                {
                    Tag = row.Tag,
                    Prompt = row.Prompt,
                    TextString = row.Sample,
                    Height = row.Height,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = row.Baseline ? TextVerticalMode.TextBase : TextVerticalMode.TextVerticalMid,
                    LockPositionInBlock = false, // người dùng kéo grip từng dòng được (AGENTS mục 29)
                };
                Add(attribute);
                attribute.WidthFactor = row.WidthFactor;
                Point3d at = new Point3d(row.Anchor.X, row.Anchor.Y, 0);
                attribute.Position = at;
                attribute.AlignmentPoint = at;
                attribute.AdjustAlignment(db);
            }

            ToolBlocks.FollowInsert(tr, blockId, texts: false); // đổi màu ký hiệu là thấy ngay; chữ theo layer chữ
            return blockId;
        }

        /// <summary>Che nền trong vòng tròn như block mẫu (wipeout 60 cạnh). Không tạo được (bản AutoCAD thiếu lớp wipeout) → chỉ vòng tròn.</summary>
        private static void AddWipeout(Transaction tr, Database db, BlockTableRecord block, double radius)
        {
            try
            {
                var points = new Point2dCollection();
                for (int i = 0; i <= 60; i++)
                {
                    double a = 2 * Math.PI * i / 60;
                    points.Add(new Point2d(radius * Math.Cos(a), radius * Math.Sin(a)));
                }

                var wipeout = new Wipeout();
                wipeout.SetDatabaseDefaults(db);
                wipeout.SetFrom(points, Vector3d.ZAxis);
                wipeout.LayerId = db.LayerZero;
                block.AppendEntity(wipeout);
                tr.AddNewlyCreatedDBObject(wipeout, true);
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Không tạo được wipeout cho ký hiệu cửa.", ex);
            }
        }

        /// <summary>
        /// Ký hiệu cửa KHÔNG gắn cửa (đầu cột bảng cửa — spec project/door-board.md): cùng block + chữ như ký hiệu trên mặt bằng (AGENTS mục 31), không XData / dữ liệu ký hiệu →
        /// không tính là tag (không chặn tag cửa trên mặt bằng, không bị đồng bộ ký hiệu đụng tới).
        /// </summary>
        public static BlockReference InsertPlain(Transaction tr, Database db, BlockTableRecord space, DoorTagShape shape, Point3d at, double scale, ObjectId layer, ObjectId textLayer,
            DoorTagValues values)
        {
            ObjectId definition = EnsureBlock(tr, db, shape);
            var reference = new BlockReference(at, definition) { ScaleFactors = new Scale3d(scale) };
            reference.SetDatabaseDefaults(db);
            reference.LayerId = layer;
            tr.AppendTo(space, reference);
            reference.SetByLayer();
            Dictionary<string, string> texts = DoorTagRules.Texts(shape, values);
            ToolBlocks.SetAttributes(tr, reference, texts);
            TextLayer(tr, reference, textLayer);
            FitTexts(tr, reference, shape, texts.Keys);
            return reference;
        }

        /// <summary>Chèn một ký hiệu cửa (một bước của lệnh đang chạy). Trả handle bản chèn.</summary>
        public static long Insert(Transaction tr, Database db, DoorTagShape shape, Point3d at, double rotation, double scale, ObjectId layer, ObjectId textLayer,
            DoorTagValues values, DoorTagLink link)
        {
            ObjectId definition = EnsureBlock(tr, db, shape);
            var reference = new BlockReference(at, definition) { Rotation = rotation, ScaleFactors = new Scale3d(scale) };
            reference.SetDatabaseDefaults(db);
            reference.LayerId = layer;
            tr.AppendToCurrentSpace(db, reference);
            reference.SetByLayer();
            SymbolTables.EnsureRegApp(tr, db, DoorTagRules.XDataApp);
            using (var mark = new ResultBuffer(new TypedValue((int)DxfCode.ExtendedDataRegAppName, DoorTagRules.XDataApp),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, 1))) // chỉ tên app không có giá trị = AutoCAD xóa XData
            {
                reference.XData = mark;
            }
            Dictionary<string, string> texts = DoorTagRules.Texts(shape, values);
            ToolBlocks.SetAttributes(tr, reference, texts);
            TextLayer(tr, reference, textLayer);
            FitTexts(tr, reference, shape, texts.Keys);
            link.Written = new Dictionary<string, string>(texts, StringComparer.OrdinalIgnoreCase);
            EnvelopeStore.Write(tr, reference, DoorTagRules.Links.Wrap(link));
            Fingerprints.Stamp(tr, reference, "doortag:" + link.DoorId, BimKinds.Tag); // vân tay để quét file đối tác (ADR-0011)
            return reference.Handle.Value;
        }

        /// <summary>Chữ (thuộc tính) lên layer chữ của bảng ⚙ Tiêu chuẩn — như block mẫu (vòng tròn layer ký hiệu, chữ layer chữ).</summary>
        private static void TextLayer(Transaction tr, BlockReference reference, ObjectId textLayer)
        {
            if (textLayer.IsNull)
            {
                return;
            }

            foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference).ToList())
            {
                if (attribute.LayerId != textLayer)
                {
                    var write = (AttributeReference)tr.GetObject(attribute.ObjectId, OpenMode.ForWrite, false, true);
                    write.LayerId = textLayer;
                }
            }
        }

        /// <summary>Chữ ký hiệu theo cửa hiện tại; chữ người dùng gõ tay giữ (<see cref="DoorTagRules.Changes"/>). true = có đổi.</summary>
        public static bool RefreshTexts(Transaction tr, BlockReference reference, DoorTagLink link, DoorTagLook effective, DoorTagValues values)
        {
            Dictionary<string, string> wanted = DoorTagRules.Texts(DoorTagRules.Shape(effective), values);
            var current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference))
            {
                current[attribute.Tag] = attribute.TextString;
            }

            foreach (string tag in wanted.Keys.Where(k => !current.ContainsKey(k)).ToList())
            {
                wanted.Remove(tag); // dòng đã bỏ khỏi block (người dùng BEDIT) — không thêm lại
            }

            Dictionary<string, string> changes = DoorTagRules.Changes(wanted, current, link.Written);
            if (changes.Count == 0)
            {
                return false;
            }

            reference = OpenWrite(tr, reference); // ký hiệu trên layer khóa vẫn cập nhật (UpgradeOpen ném eOnLockedLayer)
            foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference).ToList())
            {
                if (changes.TryGetValue(attribute.Tag, out string? text))
                {
                    var write = (AttributeReference)tr.GetObject(attribute.ObjectId, OpenMode.ForWrite, false, true);
                    write.TextString = text;
                    if (write.Justify != AttachmentPoint.BaseLeft)
                    {
                        write.AdjustAlignment(reference.Database);
                    }

                    link.Written[attribute.Tag] = text;
                }
            }

            FitTexts(tr, reference, DoorTagRules.Shape(effective), changes.Keys);

            EnvelopeStore.Write(tr, reference, DoorTagRules.Links.Wrap(link));
            return true;
        }

        /// <summary>
        /// Đổi hình (mẫu / ẩn hiện dòng) và tỷ lệ theo cách hiện <paramref name="effective"/>, giữ chỗ bản chèn: đổi tỷ lệ = phóng quanh điểm chèn (thuộc tính đi theo — không gán
        /// ScaleFactors), đổi hình = thay định nghĩa + dựng lại thuộc tính (chữ theo cửa; cửa không còn → giữ chữ cũ). true = có đổi.
        /// </summary>
        public static bool Restyle(Transaction tr, Database db, BlockReference reference, DoorTagLink link, DoorTagLook effective, DoorTagValues? values,
            ObjectId textLayer, bool rescale)
        {
            bool changed = false;
            DoorTagShape shape = DoorTagRules.Shape(effective);
            ObjectId definition = EnsureBlock(tr, db, shape);
            reference = OpenWrite(tr, reference);

            // Block người dùng BEDIT thành block động: KHÔNG gán lại định nghĩa gốc (mất tham số động — I8c, AGENTS mục 29).
            if (!reference.IsDynamicBlock && reference.BlockTableRecord != definition)
            {
                AttributeEdits moved = ToolBlocks.MovedAttributes(tr, reference); // dòng chữ người dùng đã kéo giữ chỗ — đọc TRƯỚC khi đổi block
                var old = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference))
                {
                    old[attribute.Tag] = attribute.TextString;
                }

                Dictionary<string, string> tool = values != null ? DoorTagRules.Texts(shape, values) : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var texts = new Dictionary<string, string>(tool, StringComparer.OrdinalIgnoreCase);
                foreach (KeyValuePair<string, string> pair in old)
                {
                    // Dòng người dùng gõ tay (khác chữ tool ghi) giữ nguyên khi đổi mẫu.
                    if (texts.ContainsKey(pair.Key) && link.Written.TryGetValue(pair.Key, out string? before) && !string.Equals(before, pair.Value, StringComparison.Ordinal))
                    {
                        texts[pair.Key] = pair.Value;
                    }
                    else if (!texts.ContainsKey(pair.Key) && values is null)
                    {
                        texts[pair.Key] = pair.Value;
                    }
                }

                reference.BlockTableRecord = definition;
                ToolBlocks.SetAttributes(tr, reference, texts, moved);
                TextLayer(tr, reference, textLayer);
                FitTexts(tr, reference, shape, texts.Keys);
                foreach (KeyValuePair<string, string> pair in texts)
                {
                    if (tool.TryGetValue(pair.Key, out string? computed))
                    {
                        link.Written[pair.Key] = computed; // chữ tool tính; dòng người dùng gõ tay vẫn khác chữ này → lần sau vẫn giữ
                    }
                    else if (!link.Written.ContainsKey(pair.Key))
                    {
                        link.Written[pair.Key] = pair.Value;
                    }
                }

                changed = true;
            }

            // Chỉ phóng khi người dùng VỪA đổi tỷ lệ (hoặc về Đồng bộ) — ký hiệu đã SCALE tay giữ cỡ khi chỉ đổi mẫu / ẩn dòng (AGENTS mục 29).
            double scale = DoorTagRules.ScaleOf(effective);
            double now = Math.Abs(reference.ScaleFactors.X);
            if (rescale && now > 1e-9 && Math.Abs(now - scale) > 1e-6)
            {
                reference.TransformBy(Matrix3d.Scaling(scale / now, reference.Position)); // thuộc tính phóng theo, chỗ chữ người dùng đã dời giữ tương đối
                changed = true;
            }

            if (changed)
            {
                EnvelopeStore.Write(tr, reference, DoorTagRules.Links.Wrap(link));
            }

            return changed;
        }

        /// <summary>Bản chèn còn dùng block mẫu chuẩn bản đầu (khóa "CHUAN-", trước bản thu nhỏ 09/12)?</summary>
        public static bool IsOldStandard(Transaction tr, BlockReference reference)
        {
            if (reference.IsDynamicBlock)
            {
                return false;
            }

            string name = ((BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead)).Name;
            return ToolBlocks.Is(name, DoorTagRules.BlockPrefix + DoorTagRules.OldStandardKey);
        }

        /// <summary>
        /// Dòng chữ tool vừa ghi (<paramref name="tags"/>) dài quá vòng tròn → co hệ số rộng cho vừa; ngắn lại → về hệ số chuẩn của dòng (người dùng 09/12: "3150x1500" tràn vòng).
        /// Đo bằng chính chữ trên bản vẽ (font thật của kiểu chữ).
        /// </summary>
        private static void FitTexts(Transaction tr, BlockReference reference, DoorTagShape shape, IEnumerable<string> tags)
        {
            double scale = Math.Abs(reference.ScaleFactors.X);
            var wanted = new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase);
            if (scale < 1e-9 || wanted.Count == 0)
            {
                return;
            }

            foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference).ToList())
            {
                DoorTagRow? row = shape.Rows.FirstOrDefault(r => string.Equals(r.Tag, attribute.Tag, StringComparison.OrdinalIgnoreCase));
                if (row is null || row.MaxWidth <= 0 || !wanted.Contains(attribute.Tag) || string.IsNullOrEmpty(attribute.TextString))
                {
                    continue;
                }

                bool upright = Math.Abs(Math.Sin(attribute.Rotation)) < 1e-9 && Math.Cos(attribute.Rotation) > 0;
                AttributeReference probe = upright ? attribute : (AttributeReference)tr.GetObject(attribute.ObjectId, OpenMode.ForWrite, false, true); // chữ xoay: phải xoay tạm để đo
                double measured = TextWidth(probe);
                double factor = DoorTagRules.FitWidthFactor(row.WidthFactor, probe.WidthFactor, measured, row.MaxWidth * scale);
                if (measured > 0 && Math.Abs(factor - probe.WidthFactor) > 1e-3)
                {
                    var write = (AttributeReference)tr.GetObject(attribute.ObjectId, OpenMode.ForWrite, false, true);
                    write.WidthFactor = factor;
                    write.AdjustAlignment(reference.Database);
                }
            }
        }

        /// <summary>Bề rộng chữ theo phương chữ (chữ xoay theo UCS: xoay về 0 để đo rồi xoay lại). Không đo được → 0.</summary>
        private static double TextWidth(AttributeReference attribute)
        {
            try
            {
                double angle = attribute.Rotation;
                if (Math.Abs(Math.Sin(angle)) < 1e-9 && Math.Cos(angle) > 0)
                {
                    Extents3d box = attribute.GeometricExtents;
                    return box.MaxPoint.X - box.MinPoint.X;
                }

                Matrix3d back = Matrix3d.Rotation(-angle, attribute.Normal, attribute.Position);
                attribute.TransformBy(back);
                try
                {
                    Extents3d box = attribute.GeometricExtents;
                    return box.MaxPoint.X - box.MinPoint.X;
                }
                finally
                {
                    attribute.TransformBy(back.Inverse());
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return 0;
            }
        }

        /// <summary>Mở ghi kể cả trên layer khóa (mở lại trong cùng giao dịch — dùng bản trả về).</summary>
        private static BlockReference OpenWrite(Transaction tr, BlockReference reference) =>
            reference.IsWriteEnabled ? reference : (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite, false, true);

        /// <summary>Chỗ đặt mặc định (toạ độ bản vẽ) cho các cửa đã quét — luật tag cửa đã duyệt.</summary>
        public static Dictionary<string, Vector2> Places(IReadOnlyList<Door> doors, IReadOnlyList<Wall> context, DoorTagShape shape, double scale)
        {
            var walls = context.ToList();
            foreach (Wall wall in doors.Select(d => d.Wall))
            {
                if (!walls.Any(w => ReferenceEquals(w, wall)))
                {
                    walls.Add(wall);
                }
            }

            return DoorTagRules.Places(walls, new HashSet<string>(doors.Select(d => d.Id), StringComparer.Ordinal), shape, scale);
        }
    }
}
