using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vẽ tường ra bản vẽ — TƯỜNG NÉT RỜI (ADR-0021, người dùng chốt 10/11; spec <c>docs/specs/walls/wall-loose.md</c>):
    /// <list type="bullet">
    /// <item>Mỗi tường = MỘT <b>nét tim</b> (Polyline, layer tim) mang dữ liệu <c>tpa.wall</c> + vân tay + mốc biến đổi (<see cref="WallEntities"/>) — COPY / xóa / dời nét tim
    /// = copy / xóa / dời tường.</item>
    /// <item>Thân tường các tường nối nhau cùng vật liệu (cùng tầng, cùng không gian) GỘP thành vùng: polyline kín biên ngoài + polyline lỗ trên layer mép + hatch LIÊN KẾT
    /// (Core <see cref="WallRegions"/>); nét trát / nắp trát là nét rời theo từng tường. Dựng lại theo tầng ở <see cref="FlushRegions"/> (cuối lệnh) — mọi nơi tạo
    /// renderer phải gọi.</item>
    /// <item>Mỗi CỬA là block reference riêng (I3, không đổi); dữ liệu cửa vẫn trong <see cref="Wall.Openings"/>.</item>
    /// </list>
    /// Tường block cũ (I4 <c>TPA_TUONG_…</c> / <c>*U</c>) → chuyển sang nét tim ở lần vẽ lại đầu (cả tầng đó khi dựng lại vùng). Gọi bên trong transaction của lệnh.
    /// </summary>
    internal sealed class WallRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly Dictionary<string, ObjectId> _layers = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
        private readonly HashSet<string> _hatchPatterns;
        private readonly LevelAnnotationScale _scales;
        private List<DoorType>? _doorTypes;

        /// <summary>Tham số động của block cửa động vừa xóa (mã lỗ mở → tên → giá trị) — giữ tham số ngoài bảng ánh xạ khi vẽ lại (I8c).</summary>
        private readonly Dictionary<string, Dictionary<string, string>> _keptDynamic =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        /// <summary>Cột theo không gian (đọc một lần mỗi renderer — một lệnh).</summary>
        private readonly Dictionary<ObjectId, IReadOnlyList<ColumnCutter>> _columns = new Dictionary<ObjectId, IReadOnlyList<ColumnCutter>>();
        private readonly Dictionary<ObjectId, List<PlacedNiche>> _niches = new Dictionary<ObjectId, List<PlacedNiche>>();

        /// <summary>Tầng (theo không gian) cần dựng lại vùng gộp ở <see cref="FlushRegions"/>.</summary>
        private readonly HashSet<(ObjectId Space, string Level)> _dirty = new HashSet<(ObjectId, string)>();

        /// <summary>Tầng giữ nguyên vùng người dùng sửa (không hiểu — W4) trừ khi có tường của tầng đó thật sự đổi trong lệnh này (<see cref="_changed"/>).</summary>
        private readonly HashSet<(ObjectId Space, string Level)> _kept = new HashSet<(ObjectId, string)>();

        private readonly HashSet<(ObjectId Space, string Level)> _changed = new HashSet<(ObjectId, string)>();

        private readonly List<((ObjectId Space, string Level) Key, string Reason)> _keptReasons = new List<((ObjectId, string), string)>();

        /// <summary>Hình vừa tính của tường (handle nét tim → hình) — dựng vùng không tính lại. Theo handle: bản COPY chưa đồng bộ trùng mã tường.</summary>
        private readonly Dictionary<long, WallShape> _shapes = new Dictionary<long, WallShape>();

        /// <summary>Tường block cũ đã chuyển sang nét tim trong lệnh này: handle cũ → handle nét tim (lệnh / phiên sửa đổi theo).</summary>
        public Dictionary<long, long> Replaced { get; } = new Dictionary<long, long>();

        /// <summary>Vẽ đè cả hình người dùng đã sửa (chỉ khi người dùng chủ động chọn: tab Thay đổi › Áp "vẽ lại vùng theo tường").</summary>
        public bool OverwriteEdits { get; set; }

        /// <summary>Handle hiện tại của tường (đã chuyển → nét tim mới).</summary>
        public long Current(long handle) => Replaced.TryGetValue(handle, out long fresh) ? fresh : handle;

        private bool _flushing;

        public WallRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _hatchPatterns = new HashSet<string>(HatchPatternCatalog.GetNames(db), StringComparer.OrdinalIgnoreCase);
            _scales = new LevelAnnotationScale(tr, db);
        }

        /// <summary>Cảnh báo không chặn việc vẽ (vật liệu không còn, mẫu hatch không có...). Lệnh in ra dòng lệnh.</summary>
        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Tạo tường mới trong không gian hiện tại. Trả về ObjectId của nét tim.</summary>
        public ObjectId Create(Wall wall) => Create(wall, ObjectId.Null);

        /// <summary>Tạo tường mới trong <paramref name="spaceId"/> (Null = không gian hiện tại). Trả về ObjectId của nét tim.</summary>
        public ObjectId Create(Wall wall, ObjectId spaceId)
        {
            ObjectId owner = spaceId.IsNull ? _db.CurrentSpaceId : spaceId;
            WallShape shape = Compute(wall, owner);
            var space = (BlockTableRecord)_tr.GetObject(owner, OpenMode.ForWrite);
            Polyline carrier = EntityFactory.CreateArcPolyline(shape.Axis, wall.Closed);
            carrier.SetDatabaseDefaults(_db);
            carrier.LayerId = CenterLayer();
            ObjectId id = _tr.AppendTo(space, carrier);
            carrier.SetByLayer();
            wall.OpeningRefs.Clear();
            RenderOpenings(owner, carrier.Handle.Value, wall, shape);
            WriteCarrier(carrier, wall, shape);
            return id;
        }

        /// <summary>
        /// Vẽ lại tường có sẵn theo dữ liệu <paramref name="wall"/> (nét tim mở ForWrite). Bản COPY của AutoCAD (vân tay ghi handle khác, tường gốc còn) → tường mới
        /// (<see cref="WallObjects.MakeCopy"/>). Tường block cũ (I4) → chuyển sang nét tim (đối tượng mới). Trả về ObjectId nét tim.
        /// </summary>
        public ObjectId Update(Entity carrier, Wall wall)
        {
            if (carrier is null)
            {
                throw new ArgumentNullException(nameof(carrier));
            }

            if (Fingerprints.Read(_tr, carrier) is BimFingerprint stamped && stamped.Handle != carrier.Handle.Value && IsLiveWall(stamped.Handle))
            {
                WallObjects.MakeCopy(wall);
            }

            if (!(carrier is Polyline polyline))
            {
                return Replace(carrier, wall); // block tường cũ / nét tim bị đổi loại
            }

            if (!polyline.IsWriteEnabled)
            {
                polyline.UpgradeOpen();
            }

            try
            {
                WallChanged(polyline.OwnerId, WallEntities.TryRead(_tr, polyline, out Wall before) ? before.LevelId : wall.LevelId); // tầng cũ (đổi tầng → dựng lại cả hai)
            }
            catch (System.IO.InvalidDataException)
            {
                // Dữ liệu cũ hỏng: chỉ dựng tầng mới.
            }
            WallShape shape = Compute(wall, polyline.OwnerId);
            SetGeometry(polyline, shape.Axis, wall.Closed);
            polyline.LayerId = CenterLayer();
            Dictionary<string, BlockReference> doors = TakeOpenings(polyline.Handle.Value, wall);
            RenderOpenings(polyline.OwnerId, polyline.Handle.Value, wall, shape, doors);
            EraseDoors(doors.Values);
            WriteCarrier(polyline, wall, shape);
            polyline.RecordGraphicsModified(true);
            return polyline.ObjectId;
        }

        /// <summary>Tường vừa bị xóa (mã tường → dữ liệu) — Ctrl+X rồi Ctrl+V dán lại thành tường. Nhớ trong phiên AutoCAD, có giới hạn.</summary>
        public static readonly Dictionary<string, Wall> Gone = new Dictionary<string, Wall>(StringComparer.Ordinal);

        public static void Remember(Wall wall)
        {
            if (Gone.Count > 500)
            {
                Gone.Clear();
            }

            Gone[wall.Id] = WallStorage.Clone(wall);
        }

        /// <summary>Tường lúc còn mang cửa vừa bị xóa (mã ô cửa → tường). Nhớ trong phiên AutoCAD, có giới hạn.</summary>
        private static readonly Dictionary<string, Wall> GoneDoors = new Dictionary<string, Wall>(StringComparer.Ordinal);

        /// <summary>Người dùng xóa / cắt block cửa: gọi TRƯỚC khi bỏ <paramref name="opening"/> khỏi <paramref name="wall"/>.</summary>
        public static void RememberDoor(Wall wall, WallOpening opening)
        {
            if (GoneDoors.Count > 500)
            {
                GoneDoors.Clear();
            }

            GoneDoors[opening.Id] = WallStorage.Clone(wall);
        }

        /// <summary>Tường còn mang cửa đã xóa (xóa riêng cửa, hoặc cả tường) — Ctrl+X rồi Ctrl+V, OOPS: biết lại kiểu, bản lề, phía mở. Null = không nhớ.</summary>
        public static Wall? WithGoneDoor(string wallId, string openingId) =>
            GoneDoors.TryGetValue(openingId, out Wall? wall) || (Gone.TryGetValue(wallId, out wall) && wall.Openings.Any(o => o.Id == openingId)) ? wall : null;

        /// <summary>Xóa tường (nét tim / block cũ mở ForWrite) + block cửa của nó; vùng gộp dựng lại ở <see cref="FlushRegions"/>.</summary>
        public void Erase(Entity carrier)
        {
            try
            {
                if (WallEntities.TryRead(_tr, carrier, out Wall wall))
                {
                    Remember(wall);
                    EraseOpenings(carrier.Handle.Value, wall);
                    WallChanged(carrier.OwnerId, wall.LevelId);
                }
            }
            catch (System.IO.InvalidDataException)
            {
                // Dữ liệu hỏng: chỉ xóa tường; block cửa (nếu có) thành block thường.
            }

            if (!carrier.IsWriteEnabled)
            {
                carrier.UpgradeOpen();
            }

            ObjectId blockId = carrier is BlockReference reference ? reference.BlockTableRecord : ObjectId.Null;
            carrier.Erase();
            PurgeUnused(blockId);
        }

        /// <summary>
        /// Dựng lại vùng gộp (polyline + hatch liên kết) và nét trát rời của mọi tầng có tường vừa vẽ / xóa. Gọi MỘT lần cuối mỗi lệnh (sau mọi Create / Update / Erase).
        /// </summary>
        public void FlushRegions()
        {
            if (_flushing)
            {
                return;
            }

            _flushing = true;
            try
            {
                while (_dirty.Count > 0)
                {
                    (ObjectId space, string level) = _dirty.First();
                    _dirty.Remove((space, level));
                    if (_kept.Contains((space, level)) && !_changed.Contains((space, level)))
                    {
                        continue; // giữ hình người dùng sửa (không hiểu) — chỉ vẽ lại khi tường tầng này đổi
                    }

                    RebuildRegions(space, level);
                    if (space != SymbolUtilityServices.GetBlockModelSpaceId(_db))
                    {
                        GroupBlockSpaces.RefreshChain(_tr, space); // vùng trong block nhóm (ADR-0022) / block người dùng (14/12): bản chèn vẽ lại ngay (layout: bỏ qua)
                    }
                }

                foreach (((ObjectId, string) key, string reason) in _keptReasons)
                {
                    Warnings.Add(_changed.Contains(key)
                        ? $"{reason} — giữ hình bạn sửa (trừ chỗ tường vừa đổi trong cùng lệnh)."
                        : $"{reason} — giữ hình bạn sửa.");
                }

                _keptReasons.Clear();
            }
            finally
            {
                _flushing = false;
            }
        }

        /// <summary>
        /// Dựng lại vùng gộp của một tầng trong không gian (vùng bị xóa / chép, nét tim bị xóa / dời bằng lệnh AutoCAD — W4) — kể cả tầng đang giữ hình
        /// (<see cref="Keep"/>): hình trên bản vẽ đã khác dữ liệu, phải vẽ lại.
        /// </summary>
        public void TouchLevel(ObjectId spaceId, string level)
        {
            if (IsLayout(spaceId))
            {
                WallChanged(spaceId, level);
            }
        }

        /// <summary>
        /// Giữ vùng gộp người dùng sửa của tầng (không hiểu — W4): lệnh này không dựng lại tầng đó trừ khi có tường của tầng thật sự đổi. Lệnh sau dựng lại tầng (tường
        /// tầng đó vẽ lại, ⟳ Vẽ lại tường) → vùng về theo dữ liệu.
        /// </summary>
        public void Keep(ObjectId spaceId, string level, string reason)
        {
            if (!spaceId.IsNull)
            {
                (ObjectId, string) key = (spaceId, level ?? string.Empty);
                _kept.Add(key);
                _keptReasons.Add((key, reason));
            }
        }

        /// <summary>
        /// Không gian Model / Layout hoặc định nghĩa block nhóm (ADR-0022 — mặt bằng gốc đã đóng block); định nghĩa block khác (chép từ bản vẽ khác) không dựng lại.
        /// </summary>
        private bool IsLayout(ObjectId spaceId) => GroupBlockSpaces.IsModelSpace(_tr, spaceId);

        /// <summary>
        /// Đánh dấu mọi tầng có vùng gộp trong không gian <paramref name="spaceId"/> cần dựng lại. <paramref name="force"/> = nét tim bị ERASE (tường thật sự mất — vẽ lại
        /// cả tầng đang giữ hình); không = gõ đồng bộ tay quét cả bản vẽ (tầng đang giữ hình <see cref="Keep"/> vẫn giữ).
        /// </summary>
        public void TouchSpace(ObjectId spaceId, bool force = false)
        {
            if (!IsLayout(spaceId))
            {
                return;
            }

            var space = (BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (!id.IsErased && (id.ObjectClass.IsDerivedFrom(CurveClass) || id.ObjectClass.IsDerivedFrom(HatchClass))
                    && WallEntities.RegionTag(_tr.GetObject(id, OpenMode.ForRead)) is { } tag)
                {
                    if (force)
                    {
                        WallChanged(spaceId, tag.Level);
                    }
                    else
                    {
                        Dirty(spaceId, tag.Level);
                    }
                }
            }
        }

        // ---------- Nét tim ----------

        private void WriteCarrier(Entity carrier, Wall wall, WallShape shape)
        {
            // Nét tim LUÔN ẩn (người dùng 02/12: "nét tim tường luôn ẩn, tool tự lưu ngầm, chỉ khi chọn tường nào thì tường đó mới hiện" — bật layer cũng không hiện): đối tượng
            // không hiển thị (Visible = false), vẫn mang dữ liệu; chọn tường → WallAxisGlow vẽ tim nét đứt cam của đúng tường đó.
            if (carrier.Visible)
            {
                carrier.Visible = false;
            }

            EnvelopeStore.Write(_tr, carrier, WallStorage.Serializer.Wrap(wall));
            Fingerprints.Stamp(_tr, carrier, WallObjects.BimId(wall), BimKinds.Wall);
            WallEntities.Mark(_tr, carrier, shape.Axis.Count > 0 ? shape.Axis[0] : Vector2.Zero);
            _shapes[carrier.Handle.Value] = shape;
            WallChanged(carrier.OwnerId, wall.LevelId);
        }

        /// <summary>Đổi đỉnh polyline giữ nguyên handle: thêm đỉnh mới ở cuối rồi bỏ đỉnh cũ.</summary>
        private static void SetGeometry(Polyline polyline, IReadOnlyList<Vector2> axis, bool closed)
        {
            Polyline fresh = EntityFactory.CreateArcPolyline(axis, closed);
            int old = polyline.NumberOfVertices;
            for (int i = 0; i < fresh.NumberOfVertices; i++)
            {
                polyline.AddVertexAt(polyline.NumberOfVertices, fresh.GetPoint2dAt(i), fresh.GetBulgeAt(i), 0, 0);
            }

            for (int i = 0; i < old; i++)
            {
                polyline.RemoveVertexAt(0);
            }

            polyline.Closed = closed;
            polyline.Plinegen = fresh.Plinegen;
            polyline.Elevation = 0;
            polyline.Normal = Vector3d.ZAxis;
            fresh.Dispose();
        }

        /// <summary>Block tường cũ / đối tượng khác loại → nét tim mới cùng không gian (handle mới), xóa cái cũ.</summary>
        private ObjectId Replace(Entity old, Wall wall)
        {
            if (!old.IsWriteEnabled)
            {
                old.UpgradeOpen();
            }

            ObjectId space = old.OwnerId;
            long oldHandle = old.Handle.Value;
            EraseOpenings(oldHandle, wall);
            ObjectId blockId = old is BlockReference reference ? reference.BlockTableRecord : ObjectId.Null;
            old.Erase();
            PurgeUnused(blockId);
            ObjectId fresh = Create(wall, space);
            Replaced[oldHandle] = fresh.Handle.Value;
            return fresh;
        }

        private void Dirty(ObjectId space, string? level)
        {
            if (!space.IsNull)
            {
                _dirty.Add((space, level ?? string.Empty));
            }
        }

        private void WallChanged(ObjectId space, string? level)
        {
            Dirty(space, level);
            if (!space.IsNull)
            {
                _changed.Add((space, level ?? string.Empty));
            }
        }

        /// <summary>Block tường cũ (ẩn danh / <c>TPA_TUONG_…</c>) không còn ai dùng → xóa.</summary>
        private void PurgeUnused(ObjectId blockId)
        {
            if (blockId.IsNull || blockId.IsErased)
            {
                return;
            }

            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead);
            if ((block.IsAnonymous || TPArch.Cad.AutoCAD.Interop.ToolBlocks.Is(block.Name, WallObjects.BlockPrefix))
                && block.GetBlockReferenceIds(true, false).Cast<ObjectId>().All(id => id.IsErased))
            {
                block.UpgradeOpen();
                block.Erase();
            }
        }

        /// <summary>Handle trỏ tới tường còn sống (tường gốc của một bản COPY).</summary>
        private bool IsLiveWall(long handle) =>
            _db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && WallEntities.IsWall(_tr, _tr.GetObject(id, OpenMode.ForRead));

        /// <summary>
        /// Hình học tường + ký hiệu cửa theo kiểu trong Cài đặt (loại cửa không còn → đoán theo id); tường DỪNG Ở MẶT CỘT cùng tầng trong cùng không gian
        /// (người dùng chốt 07/11 — Core <see cref="WallColumnCut"/>; cột do module Cấu kiện cung cấp qua <see cref="WallCutters"/>).
        /// </summary>
        private WallShape Compute(Wall wall, ObjectId spaceId)
        {
            // Hốc tường (spec walls/niche.md, 18/12): polyline hốc gắn tường này → tường tự khoét (gắn LÚC TÍNH, không ghi vào dữ liệu tường).
            List<WallNicheHost>? saved = wall.Niches;
            List<PlacedNiche> niches = wall.IsFree ? new List<PlacedNiche>() : NichesIn(spaceId);
            if (niches.Count > 0)
            {
                wall.Niches = null;
                NicheRules.Attach(new[] { wall }, niches);
                RealignNiches(wall, niches);
            }

            try
            {
                WallShape shape = WallGeometry.Compute(wall, doorTypeId => _settings.FindDoorType(doorTypeId)?.Symbol ?? DoorSymbol.Guess(doorTypeId));
                WallColumnCut.Apply(shape, ColumnsIn(spaceId).Where(c => WallColumnCut.SameLevel(wall.LevelId, c.LevelId)).Select(c => c.Outline));
                return shape;
            }
            finally
            {
                wall.Niches = saved;
            }
        }

        /// <summary>
        /// Hốc vẽ trước 19/12 bám mặt lõi tường có trát (người dùng: "hốc tường tool tạo ra lệch với tường") → ghi lại polyline hốc ra mặt hoàn thiện, một lần (thay trong danh sách
        /// đã đọc để các lần tính sau dùng hình mới).
        /// </summary>
        private void RealignNiches(Wall wall, List<PlacedNiche> niches)
        {
            foreach (WallNicheHost host in wall.Niches ?? new List<WallNicheHost>())
            {
                if (!(host.Realigned is PlacedNiche realigned))
                {
                    continue;
                }

                int index = niches.FindIndex(n => n.Handle == realigned.Handle);
                if (index < 0)
                {
                    continue;
                }

                try
                {
                    NicheWriter.Realign(_tr, _db, realigned);
                    niches[index] = realigned;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    Warnings.Add("Không dời được hốc ra mặt vữa: " + ex.Message);
                }
            }
        }

        /// <summary>Hốc gắn tường TP-Arch trong không gian (đọc một lần mỗi lệnh).</summary>
        private List<PlacedNiche> NichesIn(ObjectId spaceId)
        {
            if (spaceId.IsNull)
            {
                return new List<PlacedNiche>();
            }

            if (!_niches.TryGetValue(spaceId, out List<PlacedNiche>? niches))
            {
                niches = NicheEntities.InSpace(_tr, spaceId).Where(n => NicheHosts.Of(n.Niche.Host) == NicheHosts.Wall).ToList();
                _niches[spaceId] = niches;
            }

            return niches;
        }

        /// <summary>
        /// Hình tường đúng như đang vẽ: nối góc, dừng ở mặt cột, dừng ở mặt tường tự do <paramref name="free"/> cùng tầng (<see cref="WallFreeCut"/>).
        /// </summary>
        public WallShape Shape(Wall wall, ObjectId spaceId, IEnumerable<Wall> free)
        {
            WallShape shape = Compute(wall, spaceId);
            if (!wall.IsFree)
            {
                WallFreeCut.Apply(shape, free.Where(f => f.IsFree && f.Id != wall.Id).Select(f => (IReadOnlyList<Vector2>)WallFree.Points(f)));
            }

            return shape;
        }

        /// <summary>Mặt bằng cột cùng tầng (cắt nét trát).</summary>
        public IEnumerable<IReadOnlyList<Vector2>> ColumnOutlines(ObjectId spaceId, string level) =>
            ColumnsIn(spaceId).Where(c => WallColumnCut.SameLevel(level, c.LevelId)).Select(c => c.Outline);

        private IReadOnlyList<ColumnCutter> ColumnsIn(ObjectId spaceId)
        {
            if (!_columns.TryGetValue(spaceId, out IReadOnlyList<ColumnCutter>? columns))
            {
                columns = WallCutters.Columns(_tr, _db, spaceId);
                _columns[spaceId] = columns;
            }

            return columns;
        }

        // ---------- Vùng gộp ----------

        private void RebuildRegions(ObjectId spaceId, string level)
        {
            if (spaceId.IsErased)
            {
                return;
            }

            var space = (BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForRead);
            var walls = new List<(ObjectId Id, Wall Wall)>();
            var oldBlocks = new List<(ObjectId Id, Wall Wall)>();
            var stale = new List<ObjectId>();
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !(id.ObjectClass.IsDerivedFrom(CurveClass) || id.ObjectClass.IsDerivedFrom(HatchClass) || id.ObjectClass.IsDerivedFrom(ReferenceClass)))
                {
                    continue;
                }

                DBObject obj = _tr.GetObject(id, OpenMode.ForRead);
                if (WallEntities.RegionTag(obj) is { } tag)
                {
                    if (tag.Level == level)
                    {
                        stale.Add(id);
                    }

                    continue;
                }

                try
                {
                    if (WallEntities.TryRead(_tr, obj, out Wall wall) && (wall.LevelId ?? string.Empty) == level)
                    {
                        (obj is BlockReference ? oldBlocks : walls).Add((id, wall));
                        if (obj is Polyline carrier && carrier.Visible)
                        {
                            // Bản vẽ cũ (nét tim còn hiện, kể cả khi bật layer A_Wall_Center) → ẩn hẳn (02/12).
                            if (!carrier.IsWriteEnabled)
                            {
                                carrier.UpgradeOpen();
                            }

                            carrier.Visible = false;
                        }
                    }
                }
                catch (System.IO.InvalidDataException)
                {
                    // Tường hỏng dữ liệu: bỏ qua (không gộp).
                }
            }

            // Tường block cũ cùng tầng → nét tim (một lần) để vùng gộp gồm đủ tường.
            foreach ((ObjectId id, Wall wall) in oldBlocks)
            {
                ObjectId carrier = Replace((Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true), wall);
                walls.Add((carrier, wall));
            }

            // Chỉ vẽ lại vùng ĐỔI (người dùng 01/12: "tường nào vẽ lại / cập nhật mới tác động, còn tường không ảnh hưởng giữ nguyên"; mục 33): vùng cũ cùng dữ liệu, cùng
            // hình, cùng layer + hatch → GIỮ nguyên đối tượng (không xóa / tạo lại); còn lại xóa SAU khi dựng xong vùng mới.
            Dictionary<long, OldRegion> old = OldRegions(stale);
            var erase = new HashSet<ObjectId>(stale);
            _newCore.Clear();
            _newFinish.Clear();
            _newHatch.Clear();
            if (!space.IsWriteEnabled)
            {
                space.UpgradeOpen();
            }
            var pieces = new List<WallRegionPiece>();
            var sample = new Dictionary<string, Wall>(StringComparer.Ordinal);
            var computed = new List<(Wall Wall, WallShape Shape)>();
            List<IReadOnlyList<Vector2>> freeOutlines = walls.Where(w => w.Wall.IsFree).Select(w => (IReadOnlyList<Vector2>)WallFree.Points(w.Wall)).ToList();
            foreach ((ObjectId carrierId, Wall wall) in walls)
            {
                WallShape shape;
                try
                {
                    shape = _shapes.TryGetValue(carrierId.Handle.Value, out WallShape? cached) ? cached : Compute(wall, spaceId);
                }
                catch (ArgumentException ex)
                {
                    Warnings.Add($"Tường {wall.Name}: {ex.Message}");
                    continue;
                }

                if (!wall.IsFree && freeOutlines.Count > 0)
                {
                    WallFreeCut.Apply(shape, freeOutlines); // dừng ở mặt tường tự do (không nối góc)
                }

                WallRegionPiece piece = WallRegions.PieceOf(wall, shape);
                pieces.Add(piece);
                if (!sample.ContainsKey(piece.Key))
                {
                    sample[piece.Key] = wall;
                }

                computed.Add((wall, shape));
                if (shape.FinishRegionsUnsupported)
                {
                    DrawFinishes(space, wall, shape, level); // bo góc đặc có trát: nét trát rời như trước
                }
            }

            // Lớp trát = một nét liền theo mặt ngoài vữa (người dùng 02/12): vỏ trát − lõi − cột, bỏ cạnh trùng lõi.
            IEnumerable<IReadOnlyList<Vector2>> columns = ColumnsIn(spaceId).Where(c => WallColumnCut.SameLevel(level, c.LevelId)).Select(c => c.Outline);
            var fallback = new HashSet<string>(StringComparer.Ordinal);
            List<WallRegion> finishes = WallRegions.BuildFinishes(computed, columns, fallback);
            if (fallback.Count > 0)
            {
                // Phép trừ đa giác không dựng trọn (hình lạ) → nét trát rời như trước cho các tường đó, không vẽ vùng sai.
                foreach ((Wall wall, WallShape shape) in computed.Where(c => fallback.Contains(c.Wall.Id) && !c.Shape.FinishRegionsUnsupported))
                {
                    DrawFinishes(space, wall, shape, level);
                }

                Warnings.Add($"Lớp trát tầng {level}: chưa dựng được vùng kín cho {fallback.Count} tường — vẽ nét trát rời.");
            }

            foreach (WallRegion region in finishes)
            {
                ObjectId layerId = Layer(WallRegions.FinishTypeOf(region.Key) == FinishType.Outer ? LayerIds.FinishOuter : LayerIds.FinishInner);
                if (!TryKeep(old, region, level, layerId, null, erase))
                {
                    _newFinish.AddRange(DrawLoops(space, region, layerId, level));
                }
            }

            foreach (WallRegion region in WallRegions.Build(pieces))
            {
                if (sample.TryGetValue(region.Key, out Wall? wall)
                    && !TryKeep(old, region, level, Layer(LayerIds.WallEdgeFor(_settings, wall.MaterialId)), ExpectedHatch(wall, level), erase))
                {
                    DrawRegion(space, region, wall, level);
                }
            }

            foreach (ObjectId id in erase.Where(i => !i.IsErased).OrderBy(i => i.ObjectClass.IsDerivedFrom(HatchClass) ? 0 : 1)) // hatch liên kết trước, biên sau
            {
                _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // layer khóa vẫn xóa được
            }

            SendBack(space);
            _dirty.Remove((spaceId, level)); // tường cũ vừa chuyển đã đánh dấu lại tầng này — đã dựng xong
        }

        /// <summary>Đối tượng vùng vừa vẽ trong lần dựng tầng này — đưa xuống DƯỚI CÙNG (<see cref="SendBack"/>).</summary>
        private readonly List<ObjectId> _newCore = new List<ObjectId>();

        private readonly List<ObjectId> _newFinish = new List<ObjectId>();

        private readonly List<ObjectId> _newHatch = new List<ObjectId>();

        /// <summary>
        /// Tường vẽ ra mặc định DRAWORDER = Back (người dùng chốt 01/12): vùng vừa vẽ xuống dưới mọi đối tượng khác của không gian (cửa, đồ, cột, chữ nằm trên); trong tường:
        /// hatch dưới cùng → lớp trát → biên lõi (nét lõi nằm trên chỗ trùng, như W5b). Vùng giữ nguyên không đụng tới.
        /// </summary>
        private void SendBack(BlockTableRecord space)
        {
            if (_newCore.Count + _newFinish.Count + _newHatch.Count == 0)
            {
                return;
            }

            var order = (DrawOrderTable)_tr.GetObject(space.DrawOrderTableId, OpenMode.ForWrite);
            foreach (List<ObjectId> ids in new[] { _newCore, _newFinish, _newHatch })
            {
                ObjectId[] live = ids.Where(i => !i.IsErased).ToArray();
                if (live.Length > 0)
                {
                    order.MoveToBottom(new ObjectIdCollection(live)); // lần sau xuống dưới lần trước → hatch dưới cùng
                }
            }
        }

        /// <summary>Một vùng gộp đang có trên bản vẽ: các vòng (số thứ tự → polyline), hatch liên kết, dữ liệu vùng (JSON) trên biên ngoài.</summary>
        private sealed class OldRegion
        {
            public Dictionary<int, ObjectId> Loops { get; } = new Dictionary<int, ObjectId>();

            public ObjectId Hatch { get; set; } = ObjectId.Null;

            public bool Broken { get; set; }

            public bool Used { get; set; }

            public IEnumerable<ObjectId> Ids => Hatch.IsNull ? Loops.Values : Loops.Values.Concat(new[] { Hatch });
        }

        /// <summary>Gom vùng cũ theo handle biên ngoài (thẻ vòng W4). Bản COPY (handle trong thẻ khác handle thật), nét trát rời, vòng lạ → không gom (xóa, vẽ lại như cũ).</summary>
        private Dictionary<long, OldRegion> OldRegions(IEnumerable<ObjectId> stale)
        {
            var groups = new Dictionary<long, OldRegion>();
            var hatches = new List<Hatch>();
            foreach (ObjectId id in stale)
            {
                DBObject obj = _tr.GetObject(id, OpenMode.ForRead);
                if (obj is Hatch hatch)
                {
                    hatches.Add(hatch);
                    continue;
                }

                if (obj is Polyline && WallEntities.RegionLoopTag(obj) is { } loop && loop.Self == obj.Handle.Value && loop.Index >= 0)
                {
                    if (!groups.TryGetValue(loop.Outer, out OldRegion? group))
                    {
                        group = new OldRegion();
                        groups[loop.Outer] = group;
                    }

                    if (group.Loops.ContainsKey(loop.Index))
                    {
                        group.Broken = true;
                    }

                    group.Loops[loop.Index] = id;
                }
            }

            foreach (Hatch hatch in hatches)
            {
                OldRegion? owner = null;
                foreach (ObjectId loopId in hatch.GetAssociatedObjectIds().Cast<ObjectId>())
                {
                    owner = groups.Values.FirstOrDefault(g => g.Loops.ContainsValue(loopId));
                    if (owner != null)
                    {
                        break;
                    }
                }

                if (owner is null)
                {
                    continue; // hatch mồ côi → xóa
                }

                if (!owner.Hatch.IsNull)
                {
                    owner.Broken = true;
                }

                owner.Hatch = hatch.ObjectId;
            }

            return groups;
        }

        /// <summary>Hatch tường sẽ vẽ cho vùng của <paramref name="wall"/> (mẫu, tỷ lệ, góc); null = không hatch (như <see cref="DrawRegion"/>).</summary>
        private (string Pattern, double Scale, double Angle)? ExpectedHatch(Wall wall, string level)
        {
            MaterialDefinition? material = wall.Hatch ? _settings.FindMaterial(wall.MaterialId) : null;
            if (material is null || !material.HasHatch || !_hatchPatterns.Contains(material.Hatch))
            {
                return null;
            }

            double scale = HatchPatternCatalog.ScaleFor(_db, material.Hatch, material.HatchSpacing, _scales.Scale(_settings, level), material.HatchScale);
            return (material.Hatch, scale > 0 ? scale : 1, material.HatchAngleRadians);
        }

        /// <summary>
        /// Vùng mới <paramref name="region"/> trùng một vùng cũ chưa dùng (cùng dữ liệu vùng, cùng số vòng, mỗi vòng cùng đỉnh / cung và layer, hatch đúng mẫu / tỷ lệ / góc hoặc
        /// cùng không hatch) → giữ vùng cũ (bỏ khỏi danh sách xóa), trả true.
        /// </summary>
        private bool TryKeep(Dictionary<long, OldRegion> old, WallRegion region, string level, ObjectId layerId, (string Pattern, double Scale, double Angle)? hatch,
            HashSet<ObjectId> erase)
        {
            if (old.Count == 0)
            {
                return false;
            }

            string json = JsonCodec.Serialize(WallRegionData.From(region, level));
            foreach (OldRegion group in old.Values)
            {
                if (group.Used || group.Broken || group.Loops.Count != region.Loops.Count || !group.Loops.TryGetValue(0, out ObjectId outerId))
                {
                    continue;
                }

                WallRegionData? data = WallEntities.ReadRegion(_tr, _tr.GetObject(outerId, OpenMode.ForRead));
                if (data is null || !string.Equals(JsonCodec.Serialize(data), json, StringComparison.Ordinal)
                    || !(HandEdited(group, data) || (SameLoops(group, region, layerId) && SameHatch(group, hatch))))
                {
                    continue;
                }

                group.Used = true;
                erase.ExceptWith(group.Ids);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Người dùng đã sửa hình nét này (khác lúc tool vẽ) mà tường của nó không đổi → GIỮ hình người dùng, không vẽ đè (02/12: "không được tự động undo của người dùng"; chỉ vẽ lại khi
        /// chính tường đó đổi).
        /// </summary>
        private bool HandEdited(OldRegion group, WallRegionData data)
        {
            if (OverwriteEdits)
            {
                return false;
            }

            for (int index = 0; index < data.Loops.Count; index++)
            {
                if (!group.Loops.TryGetValue(index, out ObjectId id) || !(_tr.GetObject(id, OpenMode.ForRead) is Polyline polyline))
                {
                    return false;
                }

                var vertices = new List<BulgePoint>();
                for (int i = 0; i < polyline.NumberOfVertices; i++)
                {
                    Point3d point = polyline.GetPoint3dAt(i);
                    vertices.Add(new BulgePoint(new Vector2(point.X, point.Y), polyline.GetBulgeAt(i)));
                }

                if (!WallRegionEdits.InterpretDrawn(data.Loops[index].ToLoop(), vertices).Unchanged)
                {
                    return true;
                }
            }

            return false;
        }

        private bool SameLoops(OldRegion group, WallRegion region, ObjectId layerId)
        {
            for (int index = 0; index < region.Loops.Count; index++)
            {
                if (!group.Loops.TryGetValue(index, out ObjectId id) || !(_tr.GetObject(id, OpenMode.ForRead) is Polyline polyline) || polyline.LayerId != layerId
                    || polyline.Closed == region.Loops[index].Open)
                {
                    return false;
                }

                using (Polyline fresh = EntityFactory.CreateArcPolyline(region.Loops[index].Points, !region.Loops[index].Open))
                {
                    if (fresh.NumberOfVertices != polyline.NumberOfVertices)
                    {
                        return false;
                    }

                    for (int i = 0; i < fresh.NumberOfVertices; i++)
                    {
                        if (fresh.GetPoint2dAt(i).GetDistanceTo(polyline.GetPoint2dAt(i)) > 1e-6 || Math.Abs(fresh.GetBulgeAt(i) - polyline.GetBulgeAt(i)) > 1e-9)
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        private bool SameHatch(OldRegion group, (string Pattern, double Scale, double Angle)? expected)
        {
            if (expected is null)
            {
                return group.Hatch.IsNull;
            }

            if (group.Hatch.IsNull || !(_tr.GetObject(group.Hatch, OpenMode.ForRead) is Hatch hatch))
            {
                return false;
            }

            (string pattern, double scale, double angle) = expected.Value;
            return hatch.LayerId == Layer(LayerIds.WallHatch) && hatch.Associative && hatch.NumberOfLoops == group.Loops.Count
                && string.Equals(hatch.PatternName, pattern, StringComparison.OrdinalIgnoreCase)
                && Math.Abs(hatch.PatternScale - scale) <= 1e-9 * Math.Max(1, scale) && Math.Abs(hatch.PatternAngle - angle) <= 1e-9;
        }

        private static readonly Autodesk.AutoCAD.Runtime.RXClass CurveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
        private static readonly Autodesk.AutoCAD.Runtime.RXClass HatchClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Hatch));
        private static readonly Autodesk.AutoCAD.Runtime.RXClass ReferenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));

        /// <summary>
        /// Polyline kín các vòng của một vùng gộp trên <paramref name="layerId"/>: thẻ vòng (handle chính nó + biên ngoài + số vòng — W4), dữ liệu vùng trên biên ngoài.
        /// </summary>
        private List<ObjectId> DrawLoops(BlockTableRecord space, WallRegion region, ObjectId layerId, string level)
        {
            var loopIds = new List<ObjectId>();
            long outer = 0;
            for (int index = 0; index < region.Loops.Count; index++)
            {
                WallRegionLoop loop = region.Loops[index];
                Polyline polyline = EntityFactory.CreateArcPolyline(loop.Points, !loop.Open); // nét trát một mặt = nét hở (02/12)
                polyline.SetDatabaseDefaults(_db);
                polyline.LayerId = layerId;
                loopIds.Add(_tr.AppendTo(space, polyline));
                polyline.SetByLayer();
                if (index == 0)
                {
                    outer = polyline.Handle.Value;
                }

                // Vòng thứ index + handle biên ngoài: đọc lại vùng bị kéo grip / STRETCH / MOVE bằng lệnh AutoCAD (W4).
                WallEntities.TagRegion(_tr, polyline, level, region.Key, loop.IsHole ? WallEntities.RoleHole : WallEntities.RoleOuter, string.Empty, outer, index);
                if (!loop.IsHole)
                {
                    EnvelopeStore.Write(_tr, polyline, WallRegionStorage.Serializer.Wrap(WallRegionData.From(region, level)));
                }
            }

            return loopIds;
        }

        /// <summary>Một vùng gộp: polyline kín biên ngoài (mang dữ liệu vùng) + polyline lỗ trên layer mép, hatch liên kết các polyline đó (dưới cùng).</summary>
        private void DrawRegion(BlockTableRecord space, WallRegion region, Wall wall, string level)
        {
            List<ObjectId> loopIds = DrawLoops(space, region, Layer(LayerIds.WallEdgeFor(_settings, wall.MaterialId)), level);
            _newCore.AddRange(loopIds);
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

            // Tỉ lệ tự tính theo mật độ trên giấy + tỷ lệ của TẦNG (ADR-0018, B6c2), không dùng số cố định.
            double scale = HatchPatternCatalog.ScaleFor(_db, material.Hatch, material.HatchSpacing, _scales.Scale(_settings, level), material.HatchScale);
            var hatch = new Hatch();
            hatch.SetDatabaseDefaults(_db);
            hatch.LayerId = Layer(LayerIds.WallHatch);
            ObjectId hatchId = _tr.AppendTo(space, hatch);
            hatch.SetByLayer();
            try
            {
                hatch.PatternScale = scale > 0 ? scale : 1;
                hatch.SetHatchPattern(HatchPatternCatalog.TypeOf(material.Hatch), material.Hatch);
                hatch.PatternAngle = material.HatchAngleRadians; // SAU SetHatchPattern (đặt trước = mất hatch — pitfalls 25/11)
                hatch.Associative = true; // đối tác kéo grip polyline → hatch chạy theo (người dùng chốt 10/11)
                for (int i = 0; i < loopIds.Count; i++)
                {
                    hatch.AppendLoop(i == 0 ? HatchLoopTypes.Outermost : HatchLoopTypes.Default, new ObjectIdCollection { loopIds[i] });
                }

                hatch.EvaluateHatch(true);
                WallEntities.TagRegion(_tr, hatch, level, region.Key, WallEntities.RoleHatch);
                _newHatch.Add(hatchId); // dưới nét — SendBack cuối lần dựng tầng
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                hatch.Erase();
                Warnings.Add($"Tường {wall.Name}: không tạo được hatch ({ex.ErrorStatus}) — vẽ không hatch.");
            }
        }

        /// <summary>Nét trát / nắp trát / vữa bọc má cửa của một tường — nét rời trên layer trát, vẽ lại cùng vùng.</summary>
        private void DrawFinishes(BlockTableRecord space, Wall wall, WallShape shape, string level)
        {
            void Add(Entity entity, string layerId)
            {
                entity.SetDatabaseDefaults(_db);
                entity.LayerId = Layer(layerId);
                _newFinish.Add(_tr.AppendTo(space, entity));
                entity.SetByLayer();
                WallEntities.TagRegion(_tr, entity, level, WallRegions.KeyOf(wall), WallEntities.RoleFinish, wall.Id);
            }

            foreach (WallPiece piece in shape.LeftFinishPieces)
            {
                Add(EntityFactory.CreateArcPolyline(piece.Points, piece.Closed), FinishLayer(wall.Finishes.Left));
            }

            foreach (WallPiece piece in shape.RightFinishPieces)
            {
                Add(EntityFactory.CreateArcPolyline(piece.Points, piece.Closed), FinishLayer(wall.Finishes.Right));
            }

            foreach ((Segment2 cap, bool left) in shape.FinishCaps)
            {
                Add(EntityFactory.CreateLine(cap), FinishLayer(left ? wall.Finishes.Left : wall.Finishes.Right));
            }
        }

        private static string FinishLayer(WallFinish finish) =>
            finish.Type == FinishType.Outer ? LayerIds.FinishOuter : LayerIds.FinishInner;

        // ---------- Cửa (I3 — không đổi, chủ = handle nét tim) ----------

        /// <summary>
        /// Xóa các block cửa lần vẽ trước của tường này: chỉ đối tượng còn mang dữ liệu cửa ghi đúng handle tường này (bản COPY của tường
        /// có handle khác → không đụng cửa của tường gốc).
        /// </summary>
        private void EraseOpenings(long owner, Wall wall) => EraseDoors(TakeOpenings(owner, wall).Values);

        private static void EraseDoors(IEnumerable<BlockReference> doors)
        {
            foreach (BlockReference door in doors.Where(d => !d.IsErased))
            {
                Writable(door).Erase();
            }
        }

        /// <summary>Mở ghi cả khi layer bị khóa.</summary>
        private static BlockReference Writable(BlockReference door) => door.IsWriteEnabled
            ? door
            : (BlockReference)door.Database.TransactionManager.TopTransaction.GetObject(door.ObjectId, OpenMode.ForWrite, false, true);

        /// <summary>Block cửa đang có của tường (mã lỗ mở → block) — vẽ lại giữ cái không đổi, xóa cái còn lại (02/12: chỉ vẽ lại thứ thay đổi, giữ block người dùng đã sửa).</summary>
        private Dictionary<string, BlockReference> TakeOpenings(long owner, Wall wall)
        {
            var taken = new Dictionary<string, BlockReference>(StringComparer.Ordinal);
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

                if (taken.ContainsKey(link.OpeningId))
                {
                    EraseDoors(new[] { door }); // hai block cùng một lỗ mở: chỉ giữ một
                }
                else
                {
                    taken[link.OpeningId] = door;
                }
            }

            wall.OpeningRefs.Clear();
            return taken;
        }

        /// <summary>
        /// Block cửa cũ dùng lại được: đúng định nghĩa, chỗ, góc, layer, thuộc tính → không đụng tới. Người dùng tự sửa block cửa thành BLOCK ĐỘNG → giữ block đó, chỉ đặt lại chỗ theo
        /// tường (người dùng 02/12: cập nhật không được biến block động thành block thường).
        /// </summary>
        private bool KeepDoor(BlockReference door, ObjectId definitionId, Vector2 anchor, double angle, Dictionary<string, string> values)
        {
            var at = new Point3d(anchor.X, anchor.Y, 0);
            bool placed = door.Position.DistanceTo(at) <= 1e-6 && Math.Abs(Math.IEEERemainder(door.Rotation - angle, 2 * Math.PI)) <= 1e-9;
            if (door.IsDynamicBlock)
            {
                // Định nghĩa gốc đúng là ký hiệu cửa hiện tại (đổi rộng / kiểu / bản lề bằng tool → định nghĩa khác → vẽ lại).
                if (door.DynamicBlockTableRecord != definitionId)
                {
                    return false;
                }

                if (!placed)
                {
                    BlockReference moved = Writable(door);
                    moved.TransformBy(Matrix3d.Displacement(at - moved.Position));
                    if (moved.ScaleFactors.X > 0 && moved.ScaleFactors.Y > 0 && moved.Normal.Z > 0)
                    {
                        moved.TransformBy(Matrix3d.Rotation(angle - moved.Rotation, Vector3d.ZAxis, at)); // đã lật (MIRROR): giữ góc người dùng đặt
                    }
                }

                foreach (ObjectId id in door.AttributeCollection)
                {
                    if (!id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is AttributeReference text && values.TryGetValue(text.Tag, out string? fresh)
                        && !string.Equals(text.TextString, fresh, StringComparison.Ordinal))
                    {
                        ((AttributeReference)_tr.GetObject(id, OpenMode.ForWrite, false, true)).TextString = fresh;
                    }
                }

                return true;
            }

            if (!placed || door.BlockTableRecord != definitionId || door.LayerId != Layer(LayerIds.Door) || !door.ScaleFactors.IsEqualTo(new Scale3d(1)) || door.Normal.Z < 0)
            {
                return false;
            }

            foreach (ObjectId id in door.AttributeCollection)
            {
                if (!id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is AttributeReference attribute && values.TryGetValue(attribute.Tag, out string? value)
                    && !string.Equals(attribute.TextString, value, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Mỗi cửa = một block reference riêng trong cùng không gian với tường: block <c>TPA_CUA_&lt;mã&gt;_&lt;băm&gt;</c> (hình cục bộ, nét trên
        /// layer 0 + thuộc tính ẩn), chèn tại điểm neo, xoay theo tường, layer cửa; mang dữ liệu <see cref="OpeningRef"/> + vân tay.
        /// </summary>
        private void RenderOpenings(ObjectId spaceId, long owner, Wall wall, WallShape shape, Dictionary<string, BlockReference>? existing = null)
        {
            var space = (BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite);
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
                        RenderDynamicDoor(space, dynamicBlock, symbol.Block, owner, wall, opening, code);
                        continue;
                    }

                    Warnings.Add($"Tường {wall.Name}: thiếu block động {symbol.Block.Name} — vẽ cửa theo tham số.");
                }

                OpeningLocalSymbol local = OpeningObjects.ToLocal(symbol, anchor.Value.Point, anchor.Value.Angle);
                local.DashScale = DashScale(wall.LevelId);
                ObjectId definitionId = EnsureOpeningBlock(OpeningObjects.BlockName(code, local), local, wall, opening.Id);
                if (existing != null && existing.TryGetValue(opening.Id, out BlockReference? old)
                    && KeepDoor(old, definitionId, anchor.Value.Point, anchor.Value.Angle, OpeningObjects.AttributeValues(opening, code)))
                {
                    existing.Remove(opening.Id);
                    Fingerprints.Stamp(_tr, Writable(old), OpeningObjects.BimId(opening), BimKinds.Door);
                    wall.OpeningRefs[opening.Id] = old.Handle.Value;
                    continue;
                }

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
                    WallHandle = owner,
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
        private void RenderDynamicDoor(BlockTableRecord space, ObjectId blockId, BlockPlacement placement, long owner, Wall wall, WallOpening opening, string code)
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
                WallHandle = owner,
                OpeningId = opening.Id,
            }));
            Fingerprints.Stamp(_tr, door, OpeningObjects.BimId(opening), BimKinds.Door);
            wall.OpeningRefs[opening.Id] = doorId.Handle.Value;
        }

        /// <summary>Định nghĩa block cửa đã xét thông tin đọc ngược BEDIT trong giao dịch này.</summary>
        private HashSet<ObjectId>? _doorInfoChecked;

        /// <summary>
        /// Định nghĩa block cửa theo hình cục bộ (cùng tên = cùng hình → dùng lại). Nét trên layer 0 (theo layer của block cửa). Ký hiệu nét (không phải block thư viện) → ghi khung mẫu
        /// mặt bằng + vân tay nội dung (<see cref="DoorBlockRecords"/>, 14/12): người dùng sửa block bằng BEDIT → đóng lại thì nét mới thành mẫu mặt bằng của mã <paramref name="openingId"/>.
        /// </summary>
        private ObjectId EnsureOpeningBlock(string name, OpeningLocalSymbol local, Wall wall, string openingId)
        {
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            ObjectId found = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(_tr, _db, name); // tên theo mã dự án (27/11)
            if (!found.IsNull)
            {
                if (local.PlanFrame != null && local.Block is null && (_doorInfoChecked ??= new HashSet<ObjectId>()).Add(found))
                {
                    var record = (BlockTableRecord)_tr.GetObject(found, OpenMode.ForRead);
                    if (DoorBlockRecords.Read(_tr, record) is null)
                    {
                        // Block vẽ trước bản này: ghi khung + vân tay một lần (từ giờ BEDIT đọc lại được). Nội dung hiện có coi là gốc.
                        record.UpgradeOpen();
                        DoorBlockRecords.Write(_tr, record, DoorBlockInfo.ForSymbol(openingId, local.PlanFrame, local.PlanShift));
                    }
                }

                return found;
            }

            table.UpgradeOpen();
            var block = new BlockTableRecord { Name = TPArch.Cad.AutoCAD.Interop.ToolBlocks.Real(_tr, _db, name), Origin = Point3d.Origin, Comments = "TP-Arch: cửa / cửa sổ (block có thuộc tính)" };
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
                // Nét đứt của mẫu (cung mở cửa nét đứt như bảng thống kê cửa — 10/12): kiểu nét của layer nét khuất ⚙ Tiêu chuẩn, gạch theo tỷ lệ bản vẽ như block mẫu bảng cửa.
                ObjectId dash = local.HiddenLines.Count + local.HiddenArcs.Count > 0
                    ? SymbolTables.Linetype(_tr, _db, _settings.GetLayer(LayerIds.Hidden).Linetype)
                    : ObjectId.Null;
                void Dashed(Entity entity)
                {
                    if (!dash.IsNull)
                    {
                        entity.LinetypeId = dash;
                        LayerLinetypeScales.Set(_tr, _db, entity, local.DashScale > 0 ? local.DashScale : 1, _settings.GetLayer(LayerIds.Hidden).Layer); // × độ giãn nét layer nét khuất (17/12)
                    }
                }

                for (int i = 0; i < local.Lines.Count; i++)
                {
                    Entity line = EntityFactory.CreateLine(local.Lines[i]);
                    AddToBlock(line);
                    if (local.HiddenLines.Contains(i))
                    {
                        Dashed(line);
                    }
                }

                for (int i = 0; i < local.Arcs.Count; i++)
                {
                    ArcData arc = local.Arcs[i];
                    var curve = new Arc(arc.Center.ToPoint3d(), arc.Radius, arc.StartAngle, arc.EndAngle);
                    AddToBlock(curve);
                    if (local.HiddenArcs.Contains(i))
                    {
                        Dashed(curve);
                    }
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

            if (!drewBlock && local.PlanFrame != null)
            {
                DoorBlockRecords.Write(_tr, block, DoorBlockInfo.ForSymbol(openingId, local.PlanFrame, local.PlanShift)); // vân tay nội dung VỪA vẽ — khác sau này = có người sửa
                (_doorInfoChecked ??= new HashSet<ObjectId>()).Add(blockId);
            }

            return blockId;
        }

        private List<DoorType> DoorTypes() => _doorTypes ??= DoorTypeStore.Read(_tr, _db, _settings, out _);

        /// <summary>Block nhóm có cửa tự do vừa vẽ lại trong giao dịch này (đã báo bản chèn vẽ lại).</summary>
        private HashSet<ObjectId>? _freeDoorGroups;

        /// <summary>
        /// Định nghĩa block của cửa tự do: mặt bằng → block ký hiệu <c>TPA_CUA_&lt;mã&gt;_&lt;băm&gt;</c> (dựng trên tường ảo, như cửa trên tường); mặt đứng / mặt cắt kéo ra từ ô mẫu (14/12)
        /// → CÙNG block mẫu <c>&lt;Mã&gt;_CUA_&lt;mã&gt;_MD/MC</c> với hình triển khai / bảng cửa (<see cref="DoorViewBlocks"/>). Không dựng được → Null + cảnh báo.
        /// </summary>
        public ObjectId FreeDoorBlock(FreeDoor door)
        {
            WallOpening opening = (door ?? throw new ArgumentNullException(nameof(door))).Opening;
            string code = DoorTypeRules.Find(DoorTypes(), opening.TypeId)?.Code ?? opening.Name;
            string view = FreeDoors.ViewOf(door);
            if (view != DoorViewKind.Plan)
            {
                DoorSample? sample = opening.Style?.Sample(view);
                if (sample is null || sample.Width <= 1)
                {
                    Warnings.Add($"Cửa {code}: chưa có mẫu {(view == DoorViewKind.Section ? "mặt cắt" : "mặt đứng")} — giữ hình cũ.");
                    return ObjectId.Null;
                }

                var request = new DoorViewBlockRequest { Code = code, View = view, Sample = sample, Width = opening.Width, Height = opening.Height, OpeningId = opening.Id };
                ObjectId viewBlock = DoorViewBlocks.Ensure(_tr, _db, request);
                Warnings.AddRange(request.Warnings);
                return viewBlock;
            }

            OpeningLocalSymbol? local = FreeDoors.LocalSymbol(door, doorTypeId => _settings.FindDoorType(doorTypeId)?.Symbol ?? DoorSymbol.Guess(doorTypeId));
            if (local is null)
            {
                Warnings.Add($"Cửa tự do {opening.Name}: thông số không hợp lệ — giữ hình cũ.");
                return ObjectId.Null;
            }

            local.DashScale = DashScale(null);
            return EnsureOpeningBlock(OpeningObjects.BlockName(code, local), local, FreeDoors.Carrier(door), opening.Id);
        }

        /// <summary>
        /// Vẽ / vẽ lại CỬA TỰ DO (10/12 — spec normalize "Cửa tự do"): block <c>TPA_CUA_&lt;mã&gt;_&lt;băm&gt;</c> như cửa trên tường (cùng ký hiệu, cùng thuộc tính, layer cửa, vân tay)
        /// dựng trên tường ảo của Core <see cref="FreeDoors"/>; mang dữ liệu <see cref="FreeDoor"/>. Có bản chèn cũ → GIỮ nguyên chỗ / góc / lật người dùng đặt, chỉ thay định nghĩa +
        /// thuộc tính khi hình đổi (không đổi thì không đụng). Mới → chèn ở <paramref name="at"/>, góc <paramref name="angle"/>. Trả id bản chèn (Null = thông số hỏng, không vẽ).
        /// </summary>
        public ObjectId RenderFreeDoor(ObjectId spaceId, FreeDoor door, BlockReference? existing, Vector2 at, double angle, bool mirrored = false)
        {
            _freeDoorGroups ??= new HashSet<ObjectId>();
            ObjectId definitionId = FreeDoorBlock(door);
            if (definitionId.IsNull)
            {
                return existing?.ObjectId ?? ObjectId.Null;
            }

            WallOpening opening = door.Opening;
            string code = DoorTypeRules.Find(DoorTypes(), opening.TypeId)?.Code ?? opening.Name;
            Dictionary<string, string> values = OpeningObjects.AttributeValues(opening, code);
            BlockReference reference;
            if (existing != null && !existing.IsErased)
            {
                reference = existing;
                if (reference.BlockTableRecord != definitionId)
                {
                    Writable(reference).BlockTableRecord = definitionId;
                }
            }
            else
            {
                var space = (BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite);
                reference = new BlockReference(at.ToPoint3d(), definitionId) { Rotation = angle, ScaleFactors = new Scale3d(mirrored ? -1 : 1, 1, 1) }; // mirrored: cửa mới lật như MIRROR (kéo từ ô mẫu, phím L)
                reference.SetDatabaseDefaults(_db);
                reference.LayerId = Layer(LayerIds.Door);
                _tr.AppendTo(space, reference);
                reference.SetByLayer();
            }

            // Thuộc tính: đủ thẻ theo định nghĩa (bản chèn cũ thiếu thẻ → thêm), chữ theo thông số cửa; chữ đã đúng thì không mở ghi.
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId id in reference.AttributeCollection)
            {
                if (id.IsErased || !(_tr.GetObject(id, OpenMode.ForRead) is AttributeReference attribute))
                {
                    continue;
                }

                present.Add(attribute.Tag);
                if (values.TryGetValue(attribute.Tag, out string? value) && !string.Equals(attribute.TextString, value, StringComparison.Ordinal))
                {
                    ((AttributeReference)_tr.GetObject(id, OpenMode.ForWrite, false, true)).TextString = value;
                }
            }

            var definition = (BlockTableRecord)_tr.GetObject(definitionId, OpenMode.ForRead);
            foreach (ObjectId entityId in definition)
            {
                if (!(_tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition attributeDefinition) || attributeDefinition.Constant || present.Contains(attributeDefinition.Tag))
                {
                    continue;
                }

                BlockReference target = Writable(reference);
                var attribute = new AttributeReference();
                attribute.SetAttributeFromBlock(attributeDefinition, target.BlockTransform);
                attribute.TextString = values.TryGetValue(attributeDefinition.Tag, out string? value) ? value : string.Empty;
                target.AttributeCollection.AppendAttribute(attribute);
                _tr.AddNewlyCreatedDBObject(attribute, true);
            }

            string json = JsonCodec.Serialize(door);
            if (!(EnvelopeStore.Read(_tr, reference) is DataEnvelope old) || !FreeDoorStorage.IsFreeDoor(old)
                || !string.Equals(JsonCodec.Serialize(FreeDoorStorage.Serializer.Unwrap(old)), json, StringComparison.Ordinal))
            {
                EnvelopeStore.Write(_tr, Writable(reference), FreeDoorStorage.Serializer.Wrap(door));
                Fingerprints.Stamp(_tr, Writable(reference), OpeningObjects.BimId(opening), BimKinds.Door);
            }

            ObjectId owner = reference.OwnerId;
            if (owner != SymbolUtilityServices.GetBlockModelSpaceId(_db) && _freeDoorGroups.Add(owner))
            {
                GroupBlockSpaces.RefreshChain(_tr, owner); // cửa tự do trong block nhóm / block người dùng: bản chèn vẽ lại ngay (một lần mỗi block — vẽ lại lúc commit)
            }

            return reference.ObjectId;
        }

        /// <summary>
        /// Layer nét tim (vật mang dữ liệu, <see cref="LayerIds.WallCenter"/>): tạo lần đầu thì TẮT sẵn (không hiện / không in — tim chỉ hiện nét cam đứt khi chọn tường, người
        /// dùng chốt 01/12) và chuyển mọi nét tim cũ của bản vẽ (trên layer lưới trục) sang — một lần. Người dùng / đối tác tự bật layer thì tool giữ (không tắt lại).
        /// </summary>
        private ObjectId CenterLayer()
        {
            if (_layers.TryGetValue(LayerIds.WallCenter, out ObjectId layerId))
            {
                return layerId;
            }

            LayerDefinition definition = _settings.FindLayer(LayerIds.WallCenter) ?? LayerIds.WallCenterFallback;
            var table = (LayerTable)_tr.GetObject(_db.LayerTableId, OpenMode.ForRead);
            bool existed = table.Has(definition.Layer);
            layerId = SymbolTables.EnsureLayer(_tr, _db, definition);
            _layers[LayerIds.WallCenter] = layerId;
            if (!existed)
            {
                var layer = (LayerTableRecord)_tr.GetObject(layerId, OpenMode.ForWrite);
                layer.IsOff = true;
                foreach (WallItem item in WallSelection.All(_tr, _db, new List<string>()))
                {
                    if (_tr.GetObject(item.Id, OpenMode.ForRead) is Polyline old && old.LayerId != layerId)
                    {
                        if (!old.IsWriteEnabled)
                        {
                            old.UpgradeOpen(); // nét tim đang vẽ lại đã mở ghi sẵn
                        }

                        old.LayerId = layerId;
                    }
                }
            }

            return layerId;
        }

        /// <summary>Tỷ lệ kiểu nét của nét đứt trong block cửa (cung mở cửa) — như block mẫu bảng cửa (<see cref="DoorSamples.SwingLinetypeScale"/>).</summary>
        private double DashScale(string? levelId) => DoorSamples.SwingLinetypeScale(_scales.Scale(_settings, levelId));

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
