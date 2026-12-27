using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ tag tường / cửa của một mặt bằng (spec tags-v2, ADR-0010): mỗi tag là MỘT block có thuộc tính đặt riêng ngoài Model, toạ độ thật — người không có TP-Arch bấm đúp sửa được chữ.
    /// ⟳ sửa ngay trên tag đang có: chỗ, chữ, màu, layer, cỡ, lật người dùng đã đổi thì giữ, tag đã xóa thì thôi vẽ (<see cref="TagKeeper"/>, AGENTS mục 29, 37).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Một tag đang có trong Model.</summary>
        private sealed class DrawnTag
        {
            public DrawnTag(ObjectId id, TagItem stored, string sourceId, long original)
            {
                Id = id;
                Stored = stored;
                SetId = stored.SetId;
                SourceId = sourceId;
                Original = original;
            }

            public ObjectId Id { get; }

            /// <summary>Đang ghi trên tag.</summary>
            public TagItem Stored { get; set; }

            /// <summary>Bộ tag nó thuộc về ở lượt này.</summary>
            public string SetId { get; set; }

            public string SourceId { get; }

            /// <summary>Handle trong vân tay: khác handle thật = bản chép.</summary>
            public long Original { get; }

            public bool IsCopy => Original != Id.Handle.Value;
        }

        private Dictionary<long, DrawnTag>? _drawnTags;
        private readonly HashSet<string> _tagSetIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, ObjectId> _tagBlocks = new Dictionary<string, ObjectId>(StringComparer.Ordinal);

        /// <summary>Mọi tag trong Model theo handle, đọc một lần mỗi lượt.</summary>
        private Dictionary<long, DrawnTag> DrawnTags()
        {
            if (_drawnTags != null)
            {
                return _drawnTags;
            }

            _drawnTags = new Dictionary<long, DrawnTag>();
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(_db), OpenMode.ForRead))
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                DBObject reference = _tr.GetObject(id, OpenMode.ForRead);
                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                try
                {
                    if (AnnotationStorage.IsTagSet(envelope))
                    {
                        _tagSetIds.Add(AnnotationStorage.TagSets.Unwrap(envelope!).Id);
                    }
                    else if (AnnotationStorage.IsTagItem(envelope) && Fingerprints.Read(_tr, reference) is BimFingerprint stamp && TagIds.TrySplit(stamp.BimId, out _, out string source))
                    {
                        _drawnTags[id.Handle.Value] = new DrawnTag(id, AnnotationStorage.TagItems.Unwrap(envelope!), source, stamp.Handle);
                    }
                }
                catch (System.IO.InvalidDataException)
                {
                    // Dữ liệu hỏng / bản mới hơn: để nguyên.
                }
            }

            return _drawnTags;
        }

        private BlockReference TagAt(DrawnTag tag) => (BlockReference)_tr.GetObject(tag.Id, OpenMode.ForRead);

        /// <summary>Tag của bộ <paramref name="set"/> mang mã nguồn này (bản của người dùng, để áp thay đổi của đối tác lên nó).</summary>
        internal ObjectId FindTag(AnnotationSet set, string sourceId, long handle)
        {
            List<DrawnTag> mine = DrawnTags().Values.Where(t => t.SetId == set.Id && !t.IsCopy && !t.Id.IsErased).ToList();
            return (mine.FirstOrDefault(t => t.SourceId == sourceId) ?? mine.FirstOrDefault(t => t.Id.Handle.Value == handle))?.Id ?? ObjectId.Null;
        }

        /// <summary>
        /// Các bộ dim / tag phải vẽ lại. Bộ chép theo cả mặt bằng → thành bộ riêng của lưới nó đứng trên (tag chép cùng giữ chỗ, chữ người dùng đã sửa); đứng ngoài mọi lưới thì để yên. Lưới
        /// của bộ không còn mà chỗ đó có lưới khác (xóa vẽ lại, EXPLODE khối trục) → theo lưới đó.
        /// </summary>
        internal List<(ObjectId Id, AnnotationSet Set)> OwnSets(IReadOnlyList<(ObjectId Id, AnnotationSet Set)> sets)
        {
            var result = new List<(ObjectId Id, AnnotationSet Set)>();
            foreach (List<(ObjectId Id, AnnotationSet Set)> same in sets.GroupBy(s => s.Set.Id).Select(g => g.ToList()))
            {
                ObjectId original = same.Count == 1 ? same[0].Id
                    : same.OrderBy(s => s.Set.Self == s.Id.Handle.Value ? 0 : 1).ThenBy(s => FromGrid(s.Id, GridByHandle(s.Set.GridHandle))).First().Id;
                var origin = (BlockReference)_tr.GetObject(original, OpenMode.ForRead);
                foreach ((ObjectId id, AnnotationSet set) in same)
                {
                    if (id == original && GridByHandle(set.GridHandle) != null)
                    {
                        result.Add((id, set));
                        continue;
                    }

                    var here = (BlockReference)_tr.GetObject(id, OpenMode.ForRead);
                    (ObjectId Id, PlacedGrid Grid)? under = AllGrids().Where(g => ViewRules.Contains(g.Grid, GridRenderer.BubbleRadius(_base, g.Grid), here.Position.ToVector2()))
                        .OrderBy(g => FromGrid(id, g.Grid)).Select(g => ((ObjectId Id, PlacedGrid Grid)?)g).FirstOrDefault();
                    long grid = under?.Id.Handle.Value ?? 0;
                    bool free = grid != 0 && !sets.Any(s => s.Id != id && s.Set.GridHandle == grid && s.Set.Content == set.Content);
                    if (id == original)
                    {
                        set.GridHandle = free ? grid : set.GridHandle; // không có lưới nào ở đây: UpdateAnnotation báo
                        result.Add((id, set));
                    }
                    else if (free && (here.BlockTransform * origin.BlockTransform.Inverse()).ToPlanarMap(origin.Position) is PlanarMap map)
                    {
                        set.Rehome(grid, map);
                        result.Add((id, set));
                    }
                }
            }

            return result;
        }

        private double FromGrid(ObjectId id, PlacedGrid? grid) =>
            grid is null ? double.MaxValue : ((BlockReference)_tr.GetObject(id, OpenMode.ForRead)).Position.ToVector2().DistanceTo(grid.Origin);

        private void UpdateTags(BlockReference anchor, AnnotationSet set, PlacedGrid placed, bool again)
        {
            using (AtScale(placed.Scale)) // B6c: tag theo tỷ lệ của lưới (= tỷ lệ tầng)
            {
                FillTags(anchor.OwnerId, set, placed, again);
            }

            if (anchor.Position.DistanceTo(placed.Origin.ToPoint3d()) > 1e-6 || Math.Abs(anchor.Rotation - placed.Angle) > 1e-9 || !anchor.ScaleFactors.IsEqualTo(new Scale3d(1)))
            {
                anchor = _tr.ForWriting(anchor);
                anchor.Position = placed.Origin.ToPoint3d();
                anchor.Rotation = placed.Angle;
                anchor.ScaleFactors = new Scale3d(1);
            }

            set.Self = anchor.Handle.Value;
            DataEnvelope data = AnnotationStorage.TagSets.Wrap(set);
            if (EnvelopeStore.Read(_tr, anchor)?.Payload != data.Payload)
            {
                EnvelopeStore.Write(_tr, _tr.ForWriting(anchor), data);
            }
        }

        private void FillTags(ObjectId ownerId, AnnotationSet set, PlacedGrid placed, bool again)
        {
            List<WallType> wallTypes = ReadWallTypes();
            List<DoorType> doorTypes = ReadDoorTypes();
            TagSymbolSettings symbols = _settings.TagSymbols ?? new TagSymbolSettings();
            double doorDepth = Math.Max(HalfDepth(symbols.Door), HalfDepth(symbols.Window));
            string DoorCode(WallOpening o) => DoorTypeRules.Find(doorTypes, o.TypeId)?.Code ?? (string.IsNullOrWhiteSpace(o.Name) ? string.Empty : o.Name);

            // Tag tường: một tag mỗi mặt tường liền, phía trong nhà (T1). Tag cửa: phía không mở cánh; tường ngoài → phía trong nhà (không đè số dim).
            var away = new List<Wall>();
            List<Wall> walls = PlanWalls(placed, away);
            var faces = new List<TagFace>();
            faces.AddRange(set.TagsWalls ? AnnotationRules.WallFaces(walls, w => WallCode(w, wallTypes), TextHeight, HalfDepth(symbols.Wall)) : new List<TagFace>());
            faces.AddRange(set.TagsDoors ? AnnotationRules.OpeningFaces(walls, DoorCode, TextHeight, doorDepth) : new List<TagFace>());

            int lost = OpenRecords(set);
            Dictionary<long, DrawnTag> drawn = DrawnTags();
            _tagSetIds.Add(set.Id);
            set.Records.RemoveAll(r => !r.IsCarried && drawn.TryGetValue(r.Handle, out DrawnTag? tag) && tag.SetId != set.Id); // bộ khác đã nhận tag này (tường của nó sang mặt bằng bên kia)
            var now = new Dictionary<long, TagPose>();
            foreach (TagRecord record in set.Records.Where(r => !r.IsCarried))
            {
                if (drawn.TryGetValue(record.Handle, out DrawnTag? tag) && !tag.Id.IsErased)
                {
                    now[record.Handle] = PoseOf(TagAt(tag));
                }
            }

            var here = new HashSet<string>(walls.Select(w => w.Id).Concat(walls.SelectMany(w => w.Openings).Select(o => o.Id)), StringComparer.Ordinal);
            var others = new List<TagSegment>();
            if (set.Records.Any(r => !here.Contains(TagKeeper.Owner(r.SourceId))))
            {
                others.AddRange(AnnotationRules.WallTagSegments(away)); // tường người dùng đã kéo ra ngoài mặt bằng: tag vẫn theo nó
                others.AddRange(AnnotationRules.OpeningFaces(away, _ => "x", TextHeight).SelectMany(f => f.Segments));
            }

            DropDoubles(set, now);
            TagKeepResult result = TagKeeper.Keep(set.Records, now, faces.Select(f => f.Placed(placed.Origin, placed.Angle)).ToList(), others, Strays(now, placed, walls, here), again, lost);
            foreach (long handle in result.Erase)
            {
                EraseTag(drawn[handle]);
            }

            foreach (TagKept kept in result.Shown)
            {
                TagSegment on = kept.Segment;
                if (on.Opening is WallOpening opening)
                {
                    // Cửa sổ / vách kính dùng ký hiệu cửa sổ.
                    DoorType? type = DoorTypeRules.Find(doorTypes, opening.TypeId);
                    DrawTag(ownerId, set, kept, symbols.For(TagSymbolRules.OpeningKind(OpeningSymbol(opening, type))), DoorCode(opening),
                        TagSymbolRules.OpeningValues(DoorCode(opening), opening.Width, opening.Height, opening.SillHeight, type?.Description), Layer(LayerIds.DoorTag));
                }
                else
                {
                    string code = WallCode(on.Wall, wallTypes);
                    DrawTag(ownerId, set, kept, symbols.Wall, code, TagSymbolRules.WallValues(code, on.Wall.Thickness, WallTypeRules.Find(wallTypes, on.Wall.TypeId)?.Description), Layer(LayerIds.WallTag));
                }
            }

            set.Records = result.Shown.Select(k => k.Record).Concat(result.Hidden).ToList();
            set.TagHandles = result.Shown.Select(k => k.Record.Handle).ToList();
        }

        /// <summary>Lập sổ cho bộ ghi bằng bản cũ: vân tay trên tag = chỗ tool đặt lần cuối; tag người dùng vừa xóa cũng còn đọc được.</summary>
        private int OpenRecords(AnnotationSet set) => set.OpenRecords(handle =>
        {
            if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && _tr.GetObject(id, OpenMode.ForRead, true) is BlockReference tag
                && Fingerprints.ReadAny(_tr, tag) is BimFingerprint stamp && TagIds.TrySplit(stamp.BimId, out string setId, out string source) && setId == set.Id)
            {
                return (source, PoseOf(stamp));
            }

            return null;
        });

        /// <summary>Bộ tag cũ (tường + cửa) tách đôi: phần <paramref name="content"/> sang bộ mới, mang theo các tag đang có cùng chỗ, chữ người dùng đã sửa.</summary>
        public AnnotationSet SplitTags(AnnotationSet set, string content)
        {
            OpenRecords(set);
            ILookup<bool, TagRecord> parts = set.Records.ToLookup(r => TagKeeper.IsWall(r.SourceId) == (content == TagContents.Walls));
            var other = new AnnotationSet { GridHandle = set.GridHandle, Content = content, Records = parts[true].ToList() };
            set.Records = parts[false].ToList();
            foreach (TagRecord record in other.Records)
            {
                if (DrawnTags().TryGetValue(record.Handle, out DrawnTag? tag))
                {
                    tag.SetId = other.Id;
                }
            }

            return other;
        }

        /// <summary>Bản cũ có lúc vẽ hai lớp tag chồng khít (⟳ sau khi chép cả bản vẽ): lớp không nằm trong sổ thì bỏ. Bản người dùng tự chép không tính.</summary>
        private void DropDoubles(AnnotationSet set, IReadOnlyDictionary<long, TagPose> now)
        {
            foreach (DrawnTag tag in DrawnTags().Values.Where(t => t.SetId == set.Id && !t.IsCopy && !t.Id.IsErased && !now.ContainsKey(t.Id.Handle.Value)).ToList())
            {
                TagPose pose = PoseOf(TagAt(tag));
                if (now.Values.Any(p => p.IsAt(pose)))
                {
                    EraseTag(tag);
                }
            }
        }

        /// <summary>Tag ngoài sổ của bộ này. Tag của bộ khác chỉ kể khi tường của nó đã sang mặt bằng này.</summary>
        private List<TagStray> Strays(IReadOnlyDictionary<long, TagPose> mine, PlacedGrid placed, IReadOnlyList<Wall> walls, ICollection<string> here)
        {
            var result = new List<TagStray>();
            foreach (KeyValuePair<long, DrawnTag> pair in DrawnTags())
            {
                DrawnTag tag = pair.Value;
                bool owned = !tag.IsCopy && _tagSetIds.Contains(tag.SetId);
                if (!mine.ContainsKey(pair.Key) && !tag.Id.IsErased && (!owned || (here.Contains(TagKeeper.Owner(tag.SourceId)) && LeftItsPlan(tag, placed, walls))))
                {
                    result.Add(new TagStray(pair.Key, PoseOf(TagAt(tag)), tag.SourceId, tag.Original, owned));
                }
            }

            return result;
        }

        private bool LeftItsPlan(DrawnTag tag, PlacedGrid placed, IReadOnlyList<Wall> walls)
        {
            string owner = TagKeeper.Owner(tag.SourceId);
            List<SectionSolid> solids = SectionSolids.FromWall(walls.First(w => w.Id == owner || w.Openings.Any(o => o.Id == owner)));
            return !(GridByHandle(tag.Stored.GridHandle) is PlacedGrid other) || solids.Count == 0
                || !ViewRules.Contains(other, GridRenderer.BubbleRadius(_base, other), placed.ToWorld(solids[0].Centroid));
        }

        /// <summary>Vẽ một tag, hoặc sửa tag đang có đúng phần đã khác: chỗ, chữ, khung ôm chữ. Không khác gì thì không đụng tới.</summary>
        private void DrawTag(ObjectId ownerId, AnnotationSet set, TagKept kept, TagSymbol symbol, string code, IReadOnlyDictionary<string, string> values, ObjectId layer)
        {
            TagRecord record = kept.Record;
            BlockReference? tag = record.Handle == 0 ? null : TagAt(DrawnTags()[record.Handle]);
            BimFingerprint? stamp = tag is null ? null : Fingerprints.Read(_tr, tag);
            List<TagRowContent> rows = TagSymbolRules.Rows(symbol, values);
            if (rows.Count == 0)
            {
                rows.Add(new TagRowContent(code, 1, "MA", "Mã"));
            }

            if (tag != null && stamp != null)
            {
                record.ReadTexts(stamp.Attributes, Fingerprints.Capture(_tr, tag).Attributes);
            }

            rows = record.Rows(rows);
            TagSymbolLayout shape = TagSymbolRules.Layout(symbol, rows, TextHeight);
            var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (TagRowLayout row in shape.Rows)
            {
                texts[row.Tag] = row.Text;
            }

            if (tag is null)
            {
                tag = new BlockReference(record.Pose.At.ToPoint3d(), EnsureTagBlock(shape)) { Rotation = record.Pose.Rotation };
                tag.SetDatabaseDefaults(_db);
                tag.LayerId = layer;
                _tr.AppendTo((BlockTableRecord)_tr.GetObject(ownerId, OpenMode.ForWrite), tag);
                tag.SetByLayer();
                ToolBlocks.SetAttributes(_tr, tag, texts);
                record.Handle = tag.Handle.Value;
                DrawnTags()[record.Handle] = new DrawnTag(tag.ObjectId, new TagItem(), record.SourceId, record.Handle);
            }
            else
            {
                // Khối người dùng đã đổi (khối riêng, khối động) thì giữ khối đó, chỉ cập nhật chữ.
                bool own = !tag.IsDynamicBlock && ToolBlocks.Is(Fingerprints.EffectiveName(_tr, tag), TagSymbolRules.BlockPrefix);
                if (own && EnsureTagBlock(shape) is ObjectId definition && definition != tag.BlockTableRecord)
                {
                    AttributeEdits moved = ToolBlocks.MovedAttributes(_tr, tag); // dòng chữ người dùng đã kéo giữ chỗ — đọc TRƯỚC khi đổi khối
                    tag = _tr.ForWriting(tag);
                    tag.BlockTableRecord = definition;
                    ToolBlocks.SetAttributes(_tr, tag, texts, moved);
                }
                else
                {
                    ToolBlocks.SetTexts(_tr, tag, texts);
                }

                if (kept.Moves)
                {
                    PlaceTag(tag = _tr.ForWriting(tag), record.Pose);
                }

                foreach (AttributeReference text in ToolBlocks.LiveAttributes(_tr, tag).Where(a => a.LockPositionInBlock || (own && a.LayerId == _db.LayerZero && a.Color.IsByLayer)).ToList())
                {
                    AttributeReference mended = _tr.ForWriting(text); // tag bản cũ: khóa chỗ chữ, chữ không theo màu của tag (AGENTS mục 29, 37)
                    mended.LockPositionInBlock = false;
                    if (own && mended.LayerId == _db.LayerZero && mended.Color.IsByLayer)
                    {
                        mended.SetByBlock();
                    }
                }
            }

            DrawnTag drawn = DrawnTags()[record.Handle];
            drawn.SetId = set.Id;
            if (drawn.Stored.SetId != set.Id || drawn.Stored.GridHandle != set.GridHandle)
            {
                drawn.Stored = new TagItem { SetId = set.Id, GridHandle = set.GridHandle };
                EnvelopeStore.Write(_tr, _tr.ForWriting(tag), AnnotationStorage.TagItems.Wrap(drawn.Stored));
            }

            // Vân tay = hiện trạng (ADR-0011): lần ⟳ sau và tab Đối tác so với nó.
            string bimId = TagIds.Make(set.Id, record.SourceId);
            if (stamp is null || stamp.BimId != bimId || stamp.Handle != record.Handle || !Fingerprints.OnLayer(_tr, tag, layer)
                || ChangeScanner.Diff(stamp, Fingerprints.Capture(_tr, tag, bimId, BimKinds.Tag)).Count > 0)
            {
                Fingerprints.StampOnLayer(_tr, _tr.ForWriting(tag), bimId, BimKinds.Tag, layer);
            }
        }

        /// <summary>Chỗ đứng của tag. Tag lật (MIRROR) thì AutoCAD vẫn để chữ đọc xuôi: hướng chữ lấy theo đó.</summary>
        private static TagPose PoseOf(Vector2 at, double rotation, double scaleX, double scaleY)
        {
            double along = scaleX < 0 ? rotation + Math.PI : rotation;
            return new TagPose(at, scaleX * scaleY < 0 ? AnnotationRules.Readable(along) : along);
        }

        private static TagPose PoseOf(BlockReference tag) => PoseOf(tag.Position.ToVector2(), tag.Rotation, tag.ScaleFactors.X, tag.ScaleFactors.Y);

        internal static TagPose PoseOf(BimFingerprint stamp) => PoseOf(new Vector2(stamp.X, stamp.Y), stamp.Rotation, stamp.ScaleX, stamp.ScaleY);

        /// <summary>Đưa tag (đang mở ghi) tới <paramref name="to"/>: thuộc tính đi theo, cỡ, lật, cao độ giữ nguyên.</summary>
        internal static void PlaceTag(BlockReference tag, TagPose to)
        {
            TagPose from = PoseOf(tag);
            Matrix3d turn = Matrix3d.Rotation(to.Rotation - from.Rotation, Vector3d.ZAxis, tag.Position);
            tag.TransformBy(Matrix3d.Displacement(new Vector3d(to.At.X - from.At.X, to.At.Y - from.At.Y, 0)) * turn);
        }

        private void EraseTag(DrawnTag tag)
        {
            if (!tag.Id.IsErased)
            {
                _tr.ForWriting(TagAt(tag)).Erase();
            }
        }

        /// <summary>Xóa các tag của bộ (bỏ hẳn bộ).</summary>
        private void EraseTags(AnnotationSet set)
        {
            var mine = new HashSet<long>(set.TagHandles.Concat(set.Records.Select(r => r.Handle)));
            foreach (DrawnTag tag in DrawnTags().Values.Where(t => t.SetId == set.Id && mine.Contains(t.Id.Handle.Value)))
            {
                EraseTag(tag);
            }
        }

        /// <summary>Còn tag nào của bộ trên bản vẽ.</summary>
        private bool HasTags(AnnotationSet set) => DrawnTags().Values.Any(t => t.SetId == set.Id && !t.Id.IsErased);

        /// <summary>Nửa bề sâu (vuông góc tường) của ký hiệu, đo trên giá trị mẫu — để tag đứng hở mặt tường.</summary>
        private double HalfDepth(TagSymbol symbol) =>
            TagSymbolRules.Layout(symbol, TagSymbolRules.Rows(symbol, TagSymbolRules.SampleValues), TextHeight).HalfHeight;

        /// <summary>Kiểu ký hiệu thật của lỗ mở: riêng của cửa → của kiểu cửa → của loại cửa trong Cài đặt → đoán theo id loại.</summary>
        private string OpeningSymbol(WallOpening opening, DoorType? type)
        {
            if (!string.IsNullOrEmpty(opening.Symbol))
            {
                return opening.Symbol;
            }

            if (!string.IsNullOrEmpty(type?.Symbol))
            {
                return type!.Symbol;
            }

            string? category = _settings.FindDoorType(opening.DoorTypeId)?.Symbol;
            return string.IsNullOrEmpty(category) ? DoorSymbol.Guess(opening.DoorTypeId) : category!;
        }

        /// <summary>
        /// Định nghĩa block có thuộc tính cho một hình tag (tên <see cref="TagSymbolRules.BlockName"/> — cùng hình dùng lại). Nét trên layer 0 (theo layer của tag), mỗi dòng một ATTDEF
        /// căn giữa, có lời nhắc tiếng Việt, không khóa chỗ: kéo riêng dòng chữ được (AGENTS mục 29).
        /// </summary>
        private ObjectId EnsureTagBlock(TagSymbolLayout shape)
        {
            string name = TagSymbolRules.BlockName(shape);
            if (_tagBlocks.TryGetValue(name, out ObjectId known))
            {
                return known;
            }

            ObjectId found = ToolBlocks.Find(_tr, _db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                foreach (ObjectId id in (BlockTableRecord)_tr.GetObject(found, OpenMode.ForRead))
                {
                    if (_tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition definition && definition.LockPositionInBlock)
                    {
                        _tr.ForWriting(definition).LockPositionInBlock = false; // khối tag bản cũ
                    }
                }

                ToolBlocks.FollowInsert(_tr, found, texts: true);
                return _tagBlocks[name] = found;
            }

            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForWrite);
            var block = new BlockTableRecord { Name = ToolBlocks.Real(_tr, _db, name), Origin = Point3d.Origin, Comments = "TP-Arch: ký hiệu tag (block có thuộc tính)" };
            ObjectId blockId = table.Add(block);
            _tr.AddNewlyCreatedDBObject(block, true);

            void AddToBlock(Entity entity)
            {
                entity.SetDatabaseDefaults(_db);
                entity.LayerId = _db.LayerZero;
                EntityFactory.ReadableText(_tr, _db, entity); // file đối tác: kiểu chữ hiện hành không có chữ Việt
                block.AppendEntity(entity);
                _tr.AddNewlyCreatedDBObject(entity, true);
                entity.SetByBlock(); // đổi màu tag là thấy ngay (AGENTS mục 37)
            }

            if (shape.Outline.Count > 1)
            {
                var outline = new Polyline();
                for (int i = 0; i < shape.Outline.Count; i++)
                {
                    outline.AddVertexAt(i, new Point2d(shape.Outline[i].X, shape.Outline[i].Y), shape.Bulges[i], 0, 0);
                }

                outline.Closed = true;
                AddToBlock(outline);
            }

            if (shape.CircleRadius > 0)
            {
                AddToBlock(new Circle(Point3d.Origin, Vector3d.ZAxis, shape.CircleRadius));
            }

            if (shape.EllipseA > 0 && shape.EllipseB > 0)
            {
                AddToBlock(new Ellipse(Point3d.Origin, Vector3d.ZAxis, new Vector3d(shape.EllipseA, 0, 0), shape.EllipseB / shape.EllipseA, 0, Math.PI * 2));
            }

            foreach (Segment2 line in shape.Dividers)
            {
                AddToBlock(EntityFactory.CreateLine(line));
            }

            foreach (TagRowLayout row in shape.Rows)
            {
                var attribute = new AttributeDefinition
                {
                    Tag = row.Tag,
                    Prompt = row.Prompt,
                    TextString = row.Text,
                    Height = row.Height,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                    LockPositionInBlock = false,
                };
                AddToBlock(attribute);
                attribute.Position = row.Center.ToPoint3d();
                attribute.AlignmentPoint = row.Center.ToPoint3d();
                attribute.AdjustAlignment(_db);
            }

            return _tagBlocks[name] = blockId;
        }
    }
}
