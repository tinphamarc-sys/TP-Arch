using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Vẽ lưới trục (spec plan-walls.md mục 1; ADR-0012 — mỗi trục một block riêng):
    /// <list type="bullet">
    /// <item><b>Block neo</b> <c>TPA_LUOI_…</c> tại gốc toạ độ, KHÔNG có nét, mang dữ liệu <see cref="PlacedGrid"/> (lưới + chỗ đặt + handle các trục) và
    /// vân tay <c>grid</c>. Mọi tham chiếu <c>gridHandle</c> (khung mặt bằng, bộ dim / tag) trỏ vào neo.</item>
    /// <item><b>Mỗi trục</b> MỘT Polyline (người dùng chốt 27/11, spec grid-v2 "Trục = Polyline" — trước đây block <c>TPA_TRUC_…</c>, ADR-0012) trên layer tim tường: envelope
    /// <c>tpa.gridaxis</c> (+ hình đã vẽ <see cref="GridAxisRef.Shape"/>), vân tay <c>gridaxis</c>, dấu XData <see cref="GridAxisCarrier.App"/>; đường gãy = Polyline riêng
    /// (<see cref="GridAxisRef.Leaders"/>). Nét người dùng sửa thành hình khác (<see cref="GridAxisRef.Hand"/>) giữ nguyên khi vẽ lại. MỖI BÓNG một block <c>TPA_BONG_TRUC_…</c>
    /// riêng (ADR-0020, Scale = tỷ lệ, thuộc tính HIỆN <c>TEN</c> = tên trục, envelope <c>tpa.gridbubble</c>, vân tay <c>gridbubble</c>). Đối tác bấm đúp bóng là sửa tên đúng
    /// trục; MOVE / ERASE / COPY / STRETCH từng trục có nghĩa BIM (đọc lại ở module Công trình).</item>
    /// </list>
    /// Hình tính bằng <see cref="GridLayout"/> (trục thẳng = line, cung = arc). Gọi trong transaction của lệnh.
    /// </summary>
    public sealed class GridRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _base;

        /// <summary>Cài đặt của chỗ đặt đang vẽ — tỷ lệ bản vẽ = tỷ lệ riêng của lưới (<see cref="PlacedGrid.Scale"/>, B6c), không có → Cài đặt.</summary>
        private ProjectSettings _settings;

        public GridRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _base = settings ?? throw new ArgumentNullException(nameof(settings));
            _settings = _base;
        }

        private const string Comment = "TP-Arch: neo chỗ đặt lưới trục (dữ liệu BIM trên block reference; nét trục ở các block TPA_TRUC_…)";

        /// <param name="spaceId">Không gian chèn (null = không gian hiện tại; đồng bộ / bộ áp đối tác chèn thẳng vào Model).</param>
        public ObjectId Create(PlacedGrid grid, ObjectId? spaceId = null)
        {
            _settings = LevelScales.With(_base, grid.Scale);
            string bimId = GridObjects.NewBimId();
            ObjectId blockId = ToolBlocks.Create(_tr, _db, GridObjects.BlockName(bimId), Comment);
            var reference = new BlockReference(Point3d.Origin, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.WallAxis);
            ObjectId id = spaceId is ObjectId space
                ? _tr.AppendTo((BlockTableRecord)_tr.GetObject(space, OpenMode.ForWrite), reference)
                : _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            PlaceAnchor(reference, grid);
            WriteAnchor(reference, bimId, grid, RenderAxes(reference, bimId, grid, new Dictionary<string, long>()));
            return id;
        }

        /// <summary>
        /// Vẽ lại một chỗ đặt lưới theo <paramref name="grid"/> (gốc + góc đã gộp từ MOVE / ROTATE — <see cref="GridReader"/>): neo về gốc toạ độ, block trục
        /// vẽ lại / thêm / bỏ theo lưới. Bản vẽ cũ (neo còn nét + thuộc tính TRUC_…) → dọn neo, tách trục ra block riêng. Bản COPY của neo → mã BIM mới.
        /// </summary>
        public void Update(BlockReference reference, PlacedGrid grid)
        {
            _settings = LevelScales.With(_base, grid.Scale);
            string bimId = BimIdOf(reference);
            Dictionary<string, long> stored = StoredAxisRefs(reference);
            // Bản chép lồng trong khung nhìn (trích đoạn, kịch bản) phải giữ block cũ tới khi khung nhìn vẽ lại → Prepare tạo block mới nếu còn người dùng.
            ToolBlocks.Prepare(_tr, _db, reference, GridObjects.BlockName(bimId), GridObjects.BlockPrefix, Comment);
            PlaceAnchor(reference, grid);
            ToolBlocks.SetAttributes(_tr, reference, new Dictionary<string, string>()); // bản vẽ cũ: bỏ thuộc tính bóng TRUC_… trên neo
            WriteAnchor(reference, bimId, grid, RenderAxes(reference, bimId, grid, stored));
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Xóa một chỗ đặt lưới: neo + mọi block trục + mọi block bóng của nó.</summary>
        public void Erase(BlockReference reference)
        {
            string bimId = BimIdOf(reference);
            foreach (long handle in StoredAxisRefs(reference).Values)
            {
                if (LiveAxis(handle, bimId, null) is Entity axis)
                {
                    EraseAxis(axis);
                }
            }

            SweepBubbles((BlockTableRecord)_tr.GetObject(reference.OwnerId, OpenMode.ForRead), bimId, new HashSet<long>());

            ObjectId blockId = reference.BlockTableRecord;
            reference.UpgradeOpen();
            reference.Erase();
            ToolBlocks.PurgeUnused(_tr, blockId, GridObjects.BlockPrefix);
        }

        /// <summary>
        /// Xóa một chỗ đặt lưới nằm CHỒNG đúng chỗ chỗ đặt khác (gộp lưới chồng — ảnh 23/11): neo + block trục + bóng nó giữ, TRỪ handle trong
        /// <paramref name="keep"/> (block của chỗ đặt giữ lại — bản COPY neo trỏ chung block trục với bản gốc). Không quét theo mã BIM (bản COPY trùng mã với chỗ giữ lại).
        /// </summary>
        public void EraseStacked(BlockReference reference, ISet<long> keep)
        {
            foreach (long handle in StoredAxisRefs(reference).Values)
            {
                if (keep.Contains(handle) || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                    || !(_tr.GetObject(id, OpenMode.ForRead) is Entity axis) || !(GridAxisReader.TryRead(_tr, axis) is GridAxisRef data))
                {
                    continue;
                }

                foreach (long bubbleHandle in data.Bubbles.Values)
                {
                    if (!keep.Contains(bubbleHandle) && _db.TryGetObjectId(new Handle(bubbleHandle), out ObjectId bubbleId) && !bubbleId.IsErased
                        && _tr.GetObject(bubbleId, OpenMode.ForWrite, false, true) is BlockReference bubble && GridAxisReader.TryReadBubble(_tr, bubble) != null)
                    {
                        ObjectId bubbleBlock = bubble.BlockTableRecord;
                        bubble.Erase();
                        ToolBlocks.PurgeUnused(_tr, bubbleBlock, GridBubble.BlockPrefix);
                    }
                }

                EraseAxis(axis);
            }

            ObjectId blockId = reference.BlockTableRecord;
            reference.UpgradeOpen();
            reference.Erase();
            ToolBlocks.PurgeUnused(_tr, blockId, GridObjects.BlockPrefix);
        }

        /// <summary>Handle mọi block trục + bóng mà neo <paramref name="reference"/> đang giữ.</summary>
        public HashSet<long> HeldHandles(BlockReference reference)
        {
            var result = new HashSet<long>();
            foreach (long handle in StoredAxisRefs(reference).Values)
            {
                result.Add(handle);
                if (_db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is Entity axis
                    && GridAxisReader.TryRead(_tr, axis) is GridAxisRef data)
                {
                    result.UnionWith(data.Bubbles.Values);
                    result.UnionWith(data.Leaders ?? new List<long>());
                }
            }

            return result;
        }

        /// <summary>Lỗi dựng lưới (vòng lặp gắn, nút gắn không cắt nhau…) — người gọi in ra dòng lệnh.</summary>
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Mã BIM của block neo: giữ mã cũ; chưa có (bản vẽ cũ) / bản COPY → mã mới.</summary>
        public string BimIdOf(BlockReference reference)
        {
            if (Fingerprints.Read(_tr, reference) is BimFingerprint stamped && !string.IsNullOrEmpty(stamped.BimId)
                && !ToolBlocks.IsCopy(_tr, _db, reference, o => GridReader.TryRead(_tr, o) != null))
            {
                return stamped.BimId;
            }

            return GridObjects.NewBimId();
        }

        /// <summary>
        /// Khoảng đầu nét trục → tâm bóng (ADR-0020): đầu vạch bóng = 5 mm giấy × tỷ lệ bản vẽ (1/100: 500). Dùng cho bố trí lưới, khung bao, bấm chọn bóng.
        /// </summary>
        public static double BubbleRadius(ProjectSettings settings) => GridBubble.Reach(settings.DrawingScale);

        /// <summary>Như <see cref="BubbleRadius(ProjectSettings)"/>, theo tỷ lệ riêng của chỗ đặt lưới (B6c — lưới của mặt bằng tầng mang tỷ lệ tầng).</summary>
        public static double BubbleRadius(ProjectSettings settings, PlacedGrid? grid) =>
            GridBubble.Reach(grid is null ? settings.DrawingScale : grid.ScaleOr(settings.DrawingScale));

        /// <summary>Scale của block bóng = tỷ lệ bản vẽ (1/100 → 100).</summary>
        public static double BubbleScale(ProjectSettings settings) => settings.DrawingScale > 0 ? settings.DrawingScale : 1;

        /// <summary>Handle các block trục đang ghi trên neo (dữ liệu thô, chưa gộp tư thế).</summary>
        public Dictionary<string, long> StoredAxisRefs(BlockReference reference)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
            if (!GridStorage.IsGrid(envelope))
            {
                return new Dictionary<string, long>(StringComparer.Ordinal);
            }

            try
            {
                Dictionary<string, long>? refs = PlacedGridStorage.Serializer.Unwrap(envelope!).AxisRefs;
                return refs is null ? new Dictionary<string, long>(StringComparer.Ordinal) : new Dictionary<string, long>(refs, StringComparer.Ordinal);
            }
            catch (System.Exception)
            {
                return new Dictionary<string, long>(StringComparer.Ordinal);
            }
        }

        /// <summary>
        /// Neo đặt tại điểm đặt hệ trục = giao 2 trục đầu (vd. 1-A — người dùng 26/11), xoay theo góc lưới, tỷ lệ 1: grip điểm chèn (Ctrl+A, block nhóm Hệ trục mở BEDIT)
        /// nằm đúng nút 1-A, không ở gốc toạ độ. Tư thế ghi vào dữ liệu (<see cref="PlacedGrid.AnchorPose"/>) để <see cref="GridReader"/> đo độ dời.
        /// </summary>
        private static void PlaceAnchor(BlockReference reference, PlacedGrid grid)
        {
            reference.Normal = Vector3d.ZAxis;
            reference.Position = grid.FirstNode().ToPoint3d();
            reference.Rotation = grid.Angle;
            reference.ScaleFactors = new Scale3d(1);
        }

        private void WriteAnchor(BlockReference reference, string bimId, PlacedGrid grid, Dictionary<string, long> axisRefs)
        {
            var data = new PlacedGrid(grid.System.Clone(), grid.OriginX, grid.OriginY, grid.Angle)
            {
                AxisRefs = axisRefs,
                Scale = grid.Scale,
                Own = grid.Own, // lưới Riêng (V4) — thiếu dòng này lưới vẽ nhanh / đã lưu / quét bị đọc thành Đồng bộ → bấm trục không ra mini panel (ảnh 06/12)
                AnchorPose = new List<double> { reference.Position.X, reference.Position.Y, reference.Rotation },
            };
            EnvelopeStore.Write(_tr, reference, PlacedGridStorage.Serializer.Wrap(data));
            Fingerprints.Stamp(_tr, reference, bimId, BimKinds.Grid);
        }

        /// <summary>Vẽ / cập nhật block của mọi trục; bỏ block của trục không còn. Trả về mã trục → handle.</summary>
        private Dictionary<string, long> RenderAxes(BlockReference anchor, string bimId, PlacedGrid grid, Dictionary<string, long> stored)
        {
            GridLayoutResult layout = grid.Layout(BubbleRadius(_settings), _settings.Grid);
            foreach (string error in layout.Errors)
            {
                Warnings.Add("Lưới trục: " + error);
            }

            var space = (BlockTableRecord)_tr.GetObject(anchor.OwnerId, OpenMode.ForWrite);
            var result = new Dictionary<string, long>(StringComparer.Ordinal);
            var keptBubbles = new HashSet<long>();
            ObjectId bubbleBlock = GridBubbleBlocks.Ensure(_tr, _db, _settings);
            ObjectId bubbleLayer = Layer(LayerIds.WallTag); // layer ký hiệu (A_Symbol) — vòng mảnh + vạch ByBlock
            double bubbleScale = BubbleScale(_settings);
            var oldBubbleBlocks = new HashSet<ObjectId>();
            ObjectId axisLayer = Layer(LayerIds.WallAxis);
            double ltScale = GridScales.LinetypeScale(_settings.DrawingScale, _db.Ltscale);
            var keptLeaders = new HashSet<long>();
            foreach (LaidOutAxis axis in layout.Axes)
            {
                string axisBimId = GridAxisObjects.BimId(bimId, axis.Id);
                Entity? existing = stored.TryGetValue(axis.Id, out long handle) ? LiveAxis(handle, bimId, axis.Id) : null;
                GridAxisRef? oldData = existing is null ? null : GridAxisReader.TryRead(_tr, existing);
                Dictionary<string, long> oldBubbles = oldData?.Bubbles ?? new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                List<BulgePoint> tool = GridAxisPolyline.Of(axis.Curve, out bool closed);
                bool hand = false;
                Polyline line;
                bool created = false;
                if (existing is Polyline kept)
                {
                    line = (Polyline)_tr.GetObject(kept.ObjectId, OpenMode.ForWrite, false, true); // layer trục khóa vẫn vẽ lại được
                    hand = oldData?.Hand == true;
                    if (!hand)
                    {
                        GridAxisCarrier.Write(line, tool, closed); // giữ handle: khung nhìn / bộ dim / bản sao đối tác vẫn trỏ đúng
                    }
                    else if (oldData?.Tool != null && GridAxisPolyline.Follow(GridAxisPolyline.Unpack(oldData.Tool), tool) is (Vector2 pivot, double turn, Vector2 shift))
                    {
                        // Nét giữ hình sửa tay đi theo lưới khi tool dời / xoay / đổi khoảng (MOVE block nhóm Hệ trục, bảng lưới…) — không tách khỏi lưới.
                        line.TransformBy(Matrix3d.Displacement(new Vector3d(shift.X, shift.Y, 0)) * Matrix3d.Rotation(turn, Vector3d.ZAxis, pivot.ToPoint3d()));
                    }
                }
                else
                {
                    if (existing is BlockReference legacy)
                    {
                        EraseAxis(legacy); // block trục cũ (ADR-0012) → Polyline (27/11); bóng giữ nguyên
                    }

                    line = EntityFactory.CreateCurvePolyline(axis.Curve);
                    line.SetDatabaseDefaults(_db);
                    _tr.AppendTo(space, line);
                    created = true;
                }

                if (created)
                {
                    line.LayerId = axisLayer; // chỉ lúc tạo: người dùng đổi layer / màu nét trục thì giữ (AGENTS.md mục 29)
                    line.SetByLayer();
                }

                if (!hand)
                {
                    LayerLinetypeScales.Set(_tr, line, ltScale > 0 ? ltScale : 1); // nét đứt theo tỷ lệ bản vẽ của lưới × độ giãn nét của layer (17/12)
                }

                GridAxisCarrier.Mark(_tr, line);
                EraseLeaders(oldData?.Leaders);
                var leaders = new List<long>();
                foreach (Segment2 leader in axis.Leaders)
                {
                    Polyline stroke = EntityFactory.CreateCurvePolyline(Curve2.Line(leader)); // bóng bị đẩy ra (chồng nhau) — đường gãy ngắn tới đầu trục (G4)
                    Add(space, stroke, axisLayer, ltScale);
                    GridAxisCarrier.MarkLeader(_tr, stroke, bimId);
                    leaders.Add(stroke.Handle.Value);
                    keptLeaders.Add(stroke.Handle.Value);
                }

                var data = new GridAxisRef
                {
                    Grid = bimId,
                    Axis = axis.Id,
                    Shape = GridAxisPolyline.Pack(hand ? GridAxisCarrier.Read(line, out _) : tool),
                    Closed = hand ? line.Closed : closed,
                    Hand = hand,
                    Tool = GridAxisPolyline.Pack(tool),
                    Leaders = leaders.Count > 0 ? leaders : null,
                };

                // Bóng (ADR-0020): mỗi bóng một block reference riêng, Scale = tỷ lệ bản vẽ, một vạch trùng phương trục.
                List<string> tags = GridAxisObjects.BubbleTags(axis);
                for (int i = 0; i < axis.Bubbles.Count && i < tags.Count; i++)
                {
                    bool atEnd = tags[i] == GridAxisObjects.EndNameTag;
                    double rotation = GridBubble.Rotation(axis.Curve.TangentAt(atEnd ? 1 : 0));
                    BlockReference? bubble = oldBubbles.TryGetValue(tags[i], out long bubbleHandle) ? LiveBubble(bubbleHandle, bimId, axis.Id, tags[i]) : null;
                    if (bubble != null)
                    {
                        bubble.UpgradeOpen();
                        if (bubble.BlockTableRecord != bubbleBlock)
                        {
                            oldBubbleBlocks.Add(bubble.BlockTableRecord);
                            bubble.BlockTableRecord = bubbleBlock; // quy chuẩn / layer chữ đổi → block bóng mới
                        }

                        GridBubbleBlocks.Place(_tr, bubble, axis.Bubbles[i], bubbleScale, rotation, axis.Name.Trim(), bubbleLayer);
                    }
                    else
                    {
                        bubble = GridBubbleBlocks.Insert(_tr, _db, space, bubbleBlock, axis.Bubbles[i], bubbleScale, rotation, axis.Name.Trim(), bubbleLayer);
                    }

                    EnvelopeStore.Write(_tr, bubble, GridBubble.Serializer.Wrap(new GridBubbleRef { Grid = bimId, Axis = axis.Id, End = tags[i] }));
                    Fingerprints.Stamp(_tr, bubble, GridBubble.BimId(axisBimId, tags[i]), BimKinds.GridBubble);
                    bubble.RecordGraphicsModified(true);
                    data.Bubbles[tags[i]] = bubble.Handle.Value;
                    keptBubbles.Add(bubble.Handle.Value);
                }

                EnvelopeStore.Write(_tr, line, GridAxisObjects.Serializer.Wrap(data));
                Fingerprints.Stamp(_tr, line, axisBimId, BimKinds.GridAxis, GridAxisPolyline.Describe(tool, closed)); // "Hình" = hình tool vẽ → nét sửa tay hiện ở tab Thay đổi
                line.RecordGraphicsModified(true);
                result[axis.Id] = line.Handle.Value;
            }

            foreach (KeyValuePair<string, long> old in stored)
            {
                if (!result.ContainsKey(old.Key) && LiveAxis(old.Value, bimId, old.Key) is Entity gone)
                {
                    EraseAxis(gone); // trục đã xóa khỏi lưới chung
                }
            }

            SweepStackedAxes(space, bimId, result, keptLeaders); // nét trục thừa đè đúng chỗ (ảnh 23/11) + đường gãy mồ côi
            SweepBubbles(space, bimId, keptBubbles); // bóng của trục đã xóa / bản COPY bóng / trục tắt bóng
            foreach (ObjectId old in oldBubbleBlocks)
            {
                ToolBlocks.PurgeUnused(_tr, old, GridBubble.BlockPrefix); // định nghĩa bóng cũ (đổi quy chuẩn / layer chữ) không còn ai dùng
            }

            return result;
        }

        /// <summary>Block bóng còn sống, đúng chỗ đặt + trục + đầu — không thì null.</summary>
        private BlockReference? LiveBubble(long handle, string gridBimId, string axisId, string end)
        {
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                || !(_tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                || !(GridAxisReader.TryReadBubble(_tr, reference) is GridBubbleRef data)
                || data.Grid != gridBimId || data.Axis != axisId || data.End != GridBubble.Normalize(end))
            {
                return null;
            }

            return reference;
        }

        /// <summary>Xóa mọi block bóng của chỗ đặt <paramref name="gridBimId"/> (trong cùng không gian) không nằm trong <paramref name="keep"/>.</summary>
        private void SweepBubbles(BlockTableRecord space, string gridBimId, HashSet<long> keep)
        {
            // Chỉ đọc tham chiếu của các định nghĩa bóng (không quét cả Model — UpdateBlocks gọi cho từng neo).
            var gone = new List<ObjectId>();
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId blockId in table)
            {
                var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
                if (block.IsLayout || block.IsAnonymous || !TPArch.Cad.AutoCAD.Interop.ToolBlocks.Is(block.Name, GridBubble.BlockPrefix))
                {
                    continue;
                }

                foreach (ObjectId id in block.GetBlockReferenceIds(true, false))
                {
                    if (!id.IsErased && !keep.Contains(id.Handle.Value) && _tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                        && reference.OwnerId == space.ObjectId
                        && GridAxisReader.TryReadBubble(_tr, reference) is GridBubbleRef data && data.Grid == gridBimId)
                    {
                        gone.Add(id);
                    }
                }
            }

            foreach (ObjectId id in gone)
            {
                var reference = (BlockReference)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                ObjectId blockId = reference.BlockTableRecord;
                reference.Erase();
                ToolBlocks.PurgeUnused(_tr, blockId, GridBubble.BlockPrefix);
            }
        }

        /// <summary>
        /// Dọn nét trục của chỗ đặt <paramref name="gridBimId"/> (cùng không gian) mà neo KHÔNG giữ nhưng nằm ĐÈ ĐÚNG nét đang giữ của cùng trục (cùng hình) — bản thừa không
        /// có ý nghĩa (COPY không dời / vẽ lại mà bản cũ không dọn; ảnh 23/11). Block trục cũ (ADR-0012) không còn được giữ → bỏ luôn (lưới đã chuyển sang Polyline 27/11).
        /// Bản chép ở chỗ KHÁC giữ nguyên: đó là sửa của người dùng chờ đồng bộ (<c>GridAxisEditSync</c>).
        /// </summary>
        private void SweepStackedAxes(BlockTableRecord space, string gridBimId, Dictionary<string, long> held, HashSet<long> keptLeaders)
        {
            var heldShape = new Dictionary<string, List<BulgePoint>>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, long> entry in held)
            {
                if (_db.TryGetObjectId(new Handle(entry.Value), out ObjectId id) && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is Polyline kept)
                {
                    heldShape[entry.Key] = GridAxisCarrier.Read(kept, out _);
                }
            }

            var heldHandles = new HashSet<long>(held.Values);
            var gone = new List<ObjectId>();
            Autodesk.AutoCAD.Runtime.RXClass polylineClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Polyline));
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (id.IsErased || heldHandles.Contains(id.Handle.Value))
                {
                    continue;
                }

                bool isLine = id.ObjectClass.IsDerivedFrom(polylineClass);
                if (!isLine && !id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                DBObject obj = _tr.GetObject(id, OpenMode.ForRead);
                if (isLine && GridAxisCarrier.LeaderGrid(obj) is string leaderGrid)
                {
                    if (leaderGrid == gridBimId && !keptLeaders.Contains(id.Handle.Value))
                    {
                        gone.Add(id); // đường gãy của trục đã xóa / bản chép / lần vẽ trước sót lại
                    }

                    continue;
                }

                if (isLine && !GridAxisCarrier.Is(obj))
                {
                    continue;
                }

                if (!(GridAxisReader.TryRead(_tr, obj) is GridAxisRef data) || data.Grid != gridBimId || !held.ContainsKey(data.Axis))
                {
                    continue;
                }

                // Block trục cũ (ADR-0012) không còn được giữ: bỏ nếu là bản gốc / bản thừa (vân tay đúng handle); bản COPY (vân tay handle khác) để đồng bộ đọc thành trục mới.
                if ((obj is BlockReference legacy && Fingerprints.Read(_tr, legacy) is BimFingerprint legacyStamp && legacyStamp.Handle == legacy.Handle.Value)
                    || (obj is Polyline line && heldShape.TryGetValue(data.Axis, out List<BulgePoint>? shape)
                        && GridAxisPolyline.Read(shape, false, GridAxisCarrier.Read(line, out _), false).Change == AxisShapeChange.None))
                {
                    gone.Add(id);
                }
            }

            foreach (ObjectId id in gone)
            {
                var entity = (Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (GridAxisCarrier.IsLeader(entity))
                {
                    entity.Erase();
                    continue;
                }

                EraseAxis(entity);
            }
        }

        /// <summary>Nét trục (Polyline; bản vẽ cũ: block trục) còn sống, đúng chỗ đặt <paramref name="gridBimId"/> (và đúng trục, nếu có) — không thì null.</summary>
        private Entity? LiveAxis(long handle, string gridBimId, string? axisId)
        {
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased
                || !(_tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                || !(GridAxisReader.TryRead(_tr, entity) is GridAxisRef data)
                || data.Grid != gridBimId || (axisId != null && data.Axis != axisId))
            {
                return null;
            }

            return entity;
        }

        /// <summary>Xóa một trục: Polyline + các đường gãy của nó; block trục cũ → + định nghĩa block nếu không còn ai dùng. Vd. bản COPY trục đã đọc xong.</summary>
        public void EraseAxis(Entity axis)
        {
            if (GridAxisReader.TryRead(_tr, axis) is GridAxisRef data)
            {
                EraseLeaders(data.Leaders);
            }

            Entity target = axis.IsWriteEnabled ? axis : (Entity)_tr.GetObject(axis.ObjectId, OpenMode.ForWrite, false, true);
            if (target is BlockReference block)
            {
                ObjectId blockId = block.BlockTableRecord;
                block.Erase();
                ToolBlocks.PurgeUnused(_tr, blockId, GridAxisObjects.BlockPrefix);
                return;
            }

            target.Erase();
        }

        private void EraseLeaders(IEnumerable<long>? handles)
        {
            foreach (long handle in handles ?? Enumerable.Empty<long>())
            {
                if (handle != 0 && _db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
                    && GridAxisCarrier.IsLeader(_tr.GetObject(id, OpenMode.ForRead)))
                {
                    _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // chỉ đúng đường gãy (bản dán sang file khác: handle có thể trỏ nét khác)
                }
            }
        }

        /// <summary>
        /// Vẽ lưới CHỈ HÌNH (nét trục + đường gãy + bóng, không dữ liệu BIM / vân tay / block có tên riêng) vào <paramref name="owner"/> theo tỷ lệ <see cref="PlacedGrid.Scale"/>
        /// — cho bản chép có tỷ lệ riêng (kịch bản B6c3: bóng trục theo tỷ lệ kịch bản). Toạ độ = toạ độ thật của lưới.
        /// </summary>
        public void DrawPlain(BlockTableRecord owner, PlacedGrid grid)
        {
            ProjectSettings before = _settings;
            _settings = LevelScales.With(_base, grid.Scale);
            try
            {
                GridLayoutResult layout = grid.Layout(BubbleRadius(_settings), _settings.Grid);
                ObjectId axisLayer = Layer(LayerIds.WallAxis);
                ObjectId bubbleBlock = GridBubbleBlocks.Ensure(_tr, _db, _settings);
                ObjectId bubbleLayer = Layer(LayerIds.WallTag);
                double bubbleScale = BubbleScale(_settings);
                double ltScale = GridScales.LinetypeScale(_settings.DrawingScale, _db.Ltscale);
                foreach (LaidOutAxis axis in layout.Axes)
                {
                    Add(owner, EntityFactory.CreateCurvePolyline(axis.Curve), axisLayer, ltScale); // nét trục = pline (người dùng 27/11)
                    foreach (Segment2 leader in axis.Leaders)
                    {
                        Add(owner, EntityFactory.CreateCurvePolyline(Curve2.Line(leader)), axisLayer, ltScale);
                    }

                    List<string> tags = GridAxisObjects.BubbleTags(axis);
                    for (int i = 0; i < axis.Bubbles.Count && i < tags.Count; i++)
                    {
                        double rotation = GridBubble.Rotation(axis.Curve.TangentAt(tags[i] == GridAxisObjects.EndNameTag ? 1 : 0));
                        GridBubbleBlocks.Insert(_tr, _db, owner, bubbleBlock, axis.Bubbles[i], bubbleScale, rotation, axis.Name.Trim(), bubbleLayer);
                    }
                }
            }
            finally
            {
                _settings = before;
            }
        }

        private void Add(BlockTableRecord block, Entity entity, ObjectId layer, double? linetypeScale = null)
        {
            entity.SetDatabaseDefaults(_db);
            entity.LayerId = layer;
            _tr.AppendTo(block, entity);
            entity.SetByLayer();
            if (linetypeScale.HasValue && linetypeScale.Value > 0)
            {
                LayerLinetypeScales.Set(_tr, entity, linetypeScale.Value);
            }
        }

        private ObjectId Layer(string id)
        {
            LayerDefinition definition = _settings.GetLayer(id);
            return SymbolTables.EnsureLayer(_tr, _db, definition);
        }
    }

    /// <summary>
    /// Đọc chỗ đặt lưới từ BlockReference (<c>tpa.grid</c> v2; bản vẽ cũ v1 đọc qua migration); MOVE / ROTATE của AutoCAD gộp vào điểm gốc + góc
    /// xoay (<see cref="PlacedGrid.Transform"/> — lật / co giãn không giữ).
    /// </summary>
    public static class GridReader
    {
        public static PlacedGrid? TryRead(Transaction tr, DBObject obj)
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

            PlacedGrid grid;
            try
            {
                grid = PlacedGridStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null; // dữ liệu hỏng / bản TP-Arch mới hơn: bỏ block này, không làm hỏng cả lệnh
            }

            Matrix3d transform = Shift(reference, grid);
            return transform.IsEqualTo(Matrix3d.Identity, new Autodesk.AutoCAD.Geometry.Tolerance(1e-9, 1e-6))
                ? grid
                : grid.Transform(p =>
                {
                    Point3d q = new Point3d(p.X, p.Y, 0).TransformBy(transform);
                    return new Vector2(q.X, q.Y);
                });
        }

        /// <summary>
        /// Dữ liệu chỗ đặt lưu trên neo, KHÔNG gộp độ dời của neo (chỗ đặt lúc tool ghi — các block trục được đóng vân tay theo chỗ này). Đồng bộ sau MOVE so trục với
        /// chỗ này (Ctrl+A dời cả neo lẫn trục không bị cộng hai lần).
        /// </summary>
        public static PlacedGrid? TryReadStored(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference) || !(EnvelopeStore.Read(tr, reference) is DataEnvelope envelope) || !GridStorage.IsGrid(envelope))
            {
                return null;
            }

            try
            {
                return PlacedGridStorage.Serializer.Unwrap(envelope);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Độ dời của neo so với tư thế lúc tool ghi (<see cref="PlacedGrid.AnchorPose"/>; bản vẽ cũ: gốc toạ độ, góc 0).</summary>
        private static Matrix3d Shift(BlockReference reference, PlacedGrid grid)
        {
            List<double>? pose = grid.AnchorPose;
            if (pose is null || pose.Count < 3)
            {
                return reference.BlockTransform;
            }

            Matrix3d written = Matrix3d.Displacement(new Vector3d(pose[0], pose[1], 0)) * Matrix3d.Rotation(pose[2], Vector3d.ZAxis, Point3d.Origin);
            return reference.BlockTransform * written.Inverse();
        }

        /// <summary>Mọi lưới trục trong không gian hiện tại (để chọn lưới khi mở form).</summary>
        public static List<(ObjectId Id, PlacedGrid Grid)> All(Transaction tr, Database db) => In(tr, db, db.CurrentSpaceId);

        /// <summary>Mọi lưới trục trong Model (đồng bộ / bộ áp đối tác — không phụ thuộc đang ở layout nào).</summary>
        public static List<(ObjectId Id, PlacedGrid Grid)> InModel(Transaction tr, Database db) =>
            In(tr, db, SymbolUtilityServices.GetBlockModelSpaceId(db));

        private static List<(ObjectId Id, PlacedGrid Grid)> In(Transaction tr, Database db, ObjectId spaceId)
        {
            var result = new List<(ObjectId, PlacedGrid)>();
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, db, spaceId)) // + block nhóm Hệ trục (ADR-0022)
            {
                if (id.ObjectClass.IsDerivedFrom(referenceClass) && TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is PlacedGrid grid)
                {
                    result.Add((id, grid));
                }
            }

            return result;
        }
    }

    /// <summary>
    /// Đọc block trục (ADR-0012): dữ liệu <see cref="GridAxisRef"/> + tìm block neo của nó. Chỗ đặt lưới đọc qua neo (<see cref="GridReader"/>).
    /// </summary>
    public static class GridAxisReader
    {
        /// <summary>Dữ liệu trục trên nét trục Polyline (27/11) hoặc block trục cũ (ADR-0012); khác → null.</summary>
        public static GridAxisRef? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference || obj is Polyline) || obj.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, obj);
            if (!GridAxisObjects.IsAxis(envelope))
            {
                return null;
            }

            try
            {
                return GridAxisObjects.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Dữ liệu block bóng trục (ADR-0020); không phải bóng → null.</summary>
        public static GridBubbleRef? TryReadBubble(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference) || reference.ExtensionDictionary.IsNull)
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!GridBubble.IsBubble(envelope))
            {
                return null;
            }

            try
            {
                return GridBubble.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Block neo (cùng không gian) có mã BIM <paramref name="gridBimId"/>; không có → null.</summary>
        public static (ObjectId Id, PlacedGrid Grid)? FindAnchor(Transaction tr, ObjectId spaceId, string gridBimId)
        {
            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (!id.IsErased && id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                    if (Fingerprints.Read(tr, obj) is BimFingerprint stamped && stamped.Kind == BimKinds.Grid && stamped.BimId == gridBimId
                        && GridReader.TryRead(tr, obj) is PlacedGrid grid)
                    {
                        return (id, grid);
                    }
                }
            }

            return null;
        }

        /// <summary>Nét trục (Polyline / block trục cũ) / block bóng → (neo, chỗ đặt lưới, mã trục); không phải trục / bóng hoặc mất neo → null.</summary>
        public static (ObjectId Anchor, PlacedGrid Grid, string AxisId)? AnchorOf(Transaction tr, Entity reference)
        {
            (string Grid, string Axis)? owner = TryRead(tr, reference) is GridAxisRef data ? (data.Grid, data.Axis)
                : TryReadBubble(tr, reference) is GridBubbleRef bubble ? (bubble.Grid, bubble.Axis)
                : ((string, string)?)null;
            if (!(owner is (string grid, string axis)) || !(FindAnchor(tr, reference.OwnerId, grid) is (ObjectId, PlacedGrid) anchor))
            {
                return null;
            }

            return (anchor.Id, anchor.Grid, axis);
        }
    }
}
