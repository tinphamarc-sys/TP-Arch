using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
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
    internal sealed partial class WallRenderer
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly Dictionary<string, ObjectId> _layers = new Dictionary<string, ObjectId>(StringComparer.Ordinal);
        private readonly HashSet<string> _hatchPatterns;
        private readonly LevelAnnotationScale _scales;
        private List<DoorType>? _doorTypes;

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

        /// <summary>Nét vùng người dùng vừa xóa trong lượt đồng bộ này (handle): phần tường còn lại vẽ theo màu, layer, hatch của nét đó.</summary>
        public HashSet<long> Erased { get; } = new HashSet<long>();

        /// <summary>Nét tim, nét vùng, hatch, block cửa tool vừa tự xóa trong lượt này (kể cả lúc <see cref="FlushRegions"/>) — OOPS lấy lại đúng đối tượng cũ.</summary>
        public List<ObjectId> Swept { get; } = new List<ObjectId>();

        /// <summary>Hatch vừa mất nét biên vì người dùng xóa nét đó → handle biên ngoài cũ (OOPS nối lại — <see cref="Rebind"/>).</summary>
        public List<(ObjectId Hatch, long Outer)> LostHatches { get; } = new List<(ObjectId, long)>();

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
            Faces = EditSync.Session<WallFaceChanges>(db);
        }

        /// <summary>Sổ mặt tường vừa đổi của bản vẽ: phòng cạnh đó tính lại biên, diện tích (module Nội thất đọc lúc rảnh).</summary>
        public WallFaceChanges Faces { get; }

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

            BimFingerprint? stamp = Fingerprints.Read(_tr, carrier);
            bool pasted = stamp != null && stamp.Handle != carrier.Handle.Value;
            if (pasted && IsLiveWall(stamp!.Handle))
            {
                WallObjects.MakeCopy(wall);
            }

            if (!(carrier is Polyline polyline))
            {
                return Replace(carrier, wall); // block tường cũ / nét tim bị đổi loại
            }

            polyline = _tr.ForWriting(polyline);
            Wall? before = WallEntities.ReadRaw(_tr, polyline);
            WallChanged(polyline.OwnerId, before?.LevelId ?? wall.LevelId); // tầng cũ (đổi tầng → dựng lại cả hai)
            WallShape shape = Compute(wall, polyline.OwnerId);
            SetGeometry(polyline, shape.Axis, wall.Closed);
            polyline.LayerId = CenterLayer();
            Dictionary<string, BlockReference> doors = TakeOpenings(polyline.Handle.Value, wall);
            RenderOpenings(polyline.OwnerId, polyline.Handle.Value, wall, shape, doors);
            SpareDoors(doors);
            WriteCarrier(polyline, wall, shape, pasted ? null : before); // bản chép / dán: dữ liệu nó mang theo là chỗ của tường gốc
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

            ObjectId blockId = carrier is BlockReference reference ? reference.BlockTableRecord : ObjectId.Null;
            Remove(carrier);
            PurgeUnused(blockId);
        }

        /// <summary>Tool tự xóa một đối tượng của tường (layer khóa vẫn xóa được), ghi vào <see cref="Swept"/>.</summary>
        public void Remove(DBObject obj)
        {
            if (WallEntities.ReadRaw(_tr, obj) is Wall gone)
            {
                Faces.Note(gone, null);
            }

            Swept.Add(obj.ObjectId);
            _tr.ForWriting(obj).Erase();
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

            SweepSpares();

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

        /// <param name="before">Tường lần ghi trước của đúng nét tim này; null = tường mới.</param>
        private void WriteCarrier(Entity carrier, Wall wall, WallShape shape, Wall? before = null)
        {
            Faces.Note(before, wall);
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
            ObjectId space = old.OwnerId;
            long oldHandle = old.Handle.Value;
            EraseOpenings(oldHandle, wall);
            ObjectId blockId = old is BlockReference reference ? reference.BlockTableRecord : ObjectId.Null;
            _tr.ForWriting(old).Erase();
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
                && block.GetBlockReferenceIds(true, false).Cast<ObjectId>().All(id => id.IsErased) && !EditSync.MayComeBack(blockId))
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
                shape.KeepApart = !WallsRuntime.AutoJoin;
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

        // ---------- Cửa (I3 — không đổi, chủ = handle nét tim) ----------

        /// <summary>
        /// Tường này thôi giữ các block cửa của nó: chỉ đối tượng còn mang dữ liệu cửa ghi đúng handle tường này (bản COPY của tường có handle khác → không đụng cửa của tường gốc).
        /// </summary>
        private void EraseOpenings(long owner, Wall wall) => SpareDoors(TakeOpenings(owner, wall));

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
                if (!_db.TryGetObjectId(new Handle(_swapped.TryGetValue(handle, out long now) ? now : handle), out ObjectId id) || id.IsErased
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

                if (taken.ContainsKey(link.OpeningId))
                {
                    Remove(door); // hai block cùng một lỗ mở: chỉ giữ một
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
        /// Block cửa cũ còn đúng: định nghĩa, chỗ, góc, thuộc tính → không đụng tới. Người dùng tự sửa block cửa thành BLOCK ĐỘNG → giữ block đó, chỉ đặt lại chỗ theo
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

            if (!placed || door.BlockTableRecord != definitionId || !door.ScaleFactors.IsEqualTo(new Scale3d(1)) || door.Normal.Z < 0)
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
        /// layer 0 + thuộc tính ẩn), chèn tại điểm neo, xoay theo tường, layer cửa; mang dữ liệu <see cref="OpeningRef"/> + vân tay. Cửa đang có block → sửa ngay trên block đó
        /// (<c>WallRenderer.Doors.cs</c>).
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
                BlockReference? old = TakeDoor(existing, spaceId, opening.Id, anchor.Value.Point);
                if (opening.Style.IsDynamic && symbol.Block != null)
                {
                    ObjectId dynamicBlock = DoorBlocks.Find(_tr, _db, symbol.Block.Name);
                    if (!dynamicBlock.IsNull)
                    {
                        Link(RenderDynamicDoor(space, dynamicBlock, symbol.Block, opening, code, old), owner, wall, opening, old);
                        continue;
                    }

                    Warnings.Add($"Tường {wall.Name}: thiếu block động {symbol.Block.Name} — vẽ cửa theo tham số.");
                }

                OpeningLocalSymbol local = OpeningObjects.ToLocal(symbol, anchor.Value.Point, anchor.Value.Angle);
                local.DashScale = DashScale(wall.LevelId);
                ObjectId definitionId = EnsureOpeningBlock(OpeningObjects.BlockName(code, local), local, wall, opening.Id);
                Dictionary<string, string> values = OpeningObjects.AttributeValues(opening, code);
                if (old != null && (KeepDoor(old, definitionId, anchor.Value.Point, anchor.Value.Angle, values)
                    || PlaceDoor(old, definitionId, anchor.Value.Point.ToPoint3d(), anchor.Value.Angle, 1, values)))
                {
                    Link(old, owner, wall, opening, old);
                    continue;
                }

                var door = new BlockReference(anchor.Value.Point.ToPoint3d(), definitionId) { Rotation = anchor.Value.Angle };
                door.SetDatabaseDefaults(_db);
                door.LayerId = Layer(LayerIds.Door);
                _tr.AppendTo(space, door);
                door.SetByLayer();

                ToolBlocks.SetAttributes(_tr, door, values);
                Link(door, owner, wall, opening, old);
            }
        }

        /// <summary>
        /// Cửa vẽ bằng BLOCK ĐỘNG (ADR-0011 I8a): chèn CHÍNH block động ở cấp ngoài cùng theo quy ước block cửa (gốc = mép bản lề trên mặt tường phía
        /// mở, xoay / lật reference theo bản lề + hướng mở), đặt tham số rộng / góc mở, tham số lật = 0, thuộc tính ánh xạ (tên, kích thước) — đối tác
        /// kéo tay nắm / bấm đúp sửa được.
        /// </summary>
        /// <param name="old">Block đang có của cửa này: cùng block động → sửa ngay trên nó; tham số ngoài bảng ánh xạ (vd. dày khuôn, kiểu tay nắm) người dùng / đối tác đã chỉnh → giữ (I8c).</param>
        private BlockReference RenderDynamicDoor(BlockTableRecord space, ObjectId blockId, BlockPlacement placement, WallOpening opening, string code, BlockReference? old)
        {
            Dictionary<string, string> mapped = DynamicDoors.Attributes(opening, opening.Style, code);
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (ObjectId entityId in (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForRead))
            {
                if (_tr.GetObject(entityId, OpenMode.ForRead) is AttributeDefinition definition && mapped.FirstOrDefault(v => DynamicDoors.Is(definition.Tag, v.Key)).Value is string text)
                {
                    values[definition.Tag] = text;
                }
            }

            BlockReference door = DoorBlocks.CreateReference(blockId, placement);
            bool same = old?.IsDynamicBlock == true && old.DynamicBlockTableRecord == blockId;
            if (same)
            {
                BlockReference kept = Writable(old!);
                Place(kept, door.Position, door.Rotation, door.ScaleFactors, values);
                door.Dispose();
                door = kept;
            }
            else
            {
                door.SetDatabaseDefaults(_db);
                door.LayerId = Layer(LayerIds.Door);
                _tr.AppendTo(space, door);
                door.SetByLayer();
                ToolBlocks.SetAttributes(_tr, door, values);
            }

            var warnings = new List<string>();
            Dictionary<string, double> parameters = DynamicDoors.Values(opening, opening.Style);
            if (!same && old?.IsDynamicBlock == true)
            {
                DynamicBlocks.ApplyChanges(door, Fingerprints.Capture(_tr, old).Dynamic
                    .Where(p => !parameters.Keys.Any(k => DynamicDoors.Is(p.Key, k)))
                    .Select(p => new FieldChange { Field = ChangeFields.DynamicPrefix + p.Key, After = p.Value }), new List<string>());
            }

            DynamicBlocks.Set(door, parameters, warnings);
            foreach (string warning in warnings.Distinct())
            {
                Warnings.Add($"Cửa {opening.Name}: {warning}");
            }

            return door;
        }

        /// <summary>Định nghĩa block cửa đã xét thông tin đọc ngược BEDIT trong giao dịch này.</summary>
        private HashSet<ObjectId>? _doorInfoChecked;

        /// <summary>
        /// Định nghĩa block cửa theo hình cục bộ (cùng tên = cùng hình → dùng lại). Nét trên layer 0, ByBlock: đổi layer, màu, kiểu nét của cửa là thấy ngay. Ký hiệu nét (không phải block thư viện) → ghi khung mẫu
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
                entity.SetByBlock();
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
        /// <param name="place">Đặt lại cả bản chèn cũ theo <paramref name="at"/>, <paramref name="angle"/>, <paramref name="mirrored"/> (cửa vừa phóng: bề rộng đã vào thông số, bản chèn về cỡ 1).</param>
        /// <param name="like">Block cửa mà bản chèn mới thay thế: lấy lại màu, layer, kiểu nét người dùng đã đặt.</param>
        public ObjectId RenderFreeDoor(ObjectId spaceId, FreeDoor door, BlockReference? existing, Vector2 at, double angle, bool mirrored = false, bool place = false, BlockReference? like = null)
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
                _spares.RemoveAll(s => s.Door.ObjectId == reference.ObjectId); // vừa rời tường, nay đứng riêng
                if (place)
                {
                    PlaceDoor(reference, definitionId, at.ToPoint3d(), angle, mirrored ? -1 : 1, values);
                }
                else if (ToolBlocks.DefinitionOf(reference) != definitionId)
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
                if (like != null)
                {
                    reference.SetPropertiesFrom(like);
                }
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
                Fingerprints.StampOnLayer(_tr, Writable(reference), OpeningObjects.BimId(opening), BimKinds.Door, Layer(LayerIds.Door), like is null ? null : Fingerprints.Read(_tr, like));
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
                        _tr.ForWriting(old).LayerId = layerId;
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
