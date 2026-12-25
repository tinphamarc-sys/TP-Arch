using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>Kết quả áp sửa trục: lưới chung mới (null = không đổi) + chỗ đặt lưới TRƯỚC khi đổi (để cấu kiện đi theo — G6).</summary>
    internal sealed class GridAxisApplyOutcome
    {
        public GridSystem? Shared { get; set; }

        public List<PlacedGrid> Before { get; } = new List<PlacedGrid>();

        public bool Any { get; set; }

        /// <summary>Có sửa nào được nhận (đổi lưới chung / dời / thêm / bỏ chỗ đặt).</summary>
        public bool Changed { get; set; }

        /// <summary>Lưới chung đổi vì từng trục được dời / thêm / bỏ → cấu kiện gắn trục đi theo. Dời, lật, phóng CẢ lưới: chỉ lưới đổi, tường / cột đứng yên (người dùng chốt 26/11).</summary>
        public bool Follow { get; set; }

        /// <summary>Sửa mà số liệu lưới không theo được (nét trên bản vẽ vẫn giữ như người dùng đặt).</summary>
        public List<string> Errors { get; } = new List<string>();
    }

    /// <summary>
    /// Sửa lưới trục bằng lệnh AutoCAD / file đối tác (ADR-0012, ADR-0025; AGENTS mục 29, 37): đọc nét + bóng trên bản vẽ (<see cref="GridAxisObserver"/>) → lưới tính lại cho khớp
    /// (<see cref="GridAxisSync"/>) → mọi chỗ đặt + khung nhìn vẽ theo, đồ người dùng vừa đặt giữ nguyên chỗ. Gọi trong giao dịch của lệnh đồng bộ (<c>TPA_SYMBOL_SYNC(_AUTO)</c>) / bộ áp
    /// đối tác.
    /// </summary>
    internal static class GridAxisEditSync
    {
        // ---------------------------------------------------------------- có gì để đồng bộ không (lúc AutoCAD rảnh, chỉ đọc)

        /// <summary>Trong các đối tượng vừa sửa có nét trục / bóng dời, chép, lật, dán, sửa chữ, xóa, OOPS không.</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long> scope)
        {
            var held = new HeldLines(tr, db);
            bool erased = false;
            foreach (long handle in scope)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id))
                {
                    continue;
                }

                if (id.IsErased)
                {
                    erased = true;
                }
                else if (IsEdited(tr, db, id, held))
                {
                    return true;
                }
            }

            return erased && held.HasLost(scope);
        }

        private static bool IsEdited(Transaction tr, Database db, ObjectId id, HeldLines held)
        {
            bool isLine = id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Polyline)));
            if (!isLine && !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference))))
            {
                return false;
            }

            var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
            if (isLine && !GridAxisCarrier.Is(entity))
            {
                return GridAxisCarrier.ReadLeader(entity) is GridLeaderMark leader && leader.Original && (leader.EditedSince((Polyline)entity)
                    || (EditSync.WasRestored(db, id.Handle.Value) && held.Data(leader.Grid, leader.Axis)?.Leaders?.Contains(id.Handle.Value) == false));
            }

            if (entity.ExtensionDictionary.IsNull || !(Fingerprints.Read(tr, entity) is BimFingerprint stamp))
            {
                return entity is Polyline piece && IsLive(db, GridAxisCarrier.SourceOf(piece)); // khúc BREAK / TRIM vừa cắt ra: chỉ còn dấu
            }

            long handle = id.Handle.Value;
            if (GridAxisReader.TryRead(tr, entity) is GridAxisRef data)
            {
                return stamp.Handle != handle || Changed(tr, entity, stamp, data) || (EditSync.WasRestored(db, handle) && !held.Whole(data, handle));
            }

            if (!(entity is BlockReference block) || !(GridAxisReader.TryReadBubble(tr, block) is GridBubbleRef bubble))
            {
                return false;
            }

            return GridAxisReader.Moved(stamp, block) || ToolBlocks.RelevantChanges(stamp, Fingerprints.Capture(tr, block, stamp.BimId, stamp.Kind)).Count > 0
                || (EditSync.WasRestored(db, handle) && held.Data(bubble.Grid, bubble.Axis)?.Bubbles.ContainsValue(handle) != true);
        }

        /// <summary>Neo nào đang giữ nét nào — đọc một lần cho cả lượt kiểm, và chỉ khi có đồ bị xóa / OOPS (AGENTS mục 33).</summary>
        private sealed class HeldLines
        {
            private readonly Transaction _tr;
            private readonly Database _db;
            private Dictionary<string, Dictionary<string, long>>? _grids;

            public HeldLines(Transaction tr, Database db)
            {
                _tr = tr;
                _db = db;
            }

            private Dictionary<string, Dictionary<string, long>> Grids => _grids ??= Read();

            /// <summary>Handle nét còn sống của trục; không có → 0.</summary>
            public long Line(string grid, string axisId) =>
                Grids.TryGetValue(grid, out Dictionary<string, long>? refs) && refs.TryGetValue(axisId, out long handle) && IsLive(_db, handle) ? handle : 0;

            public GridAxisRef? Data(string grid, string axisId) => Data(Line(grid, axisId));

            /// <summary>Nét OOPS / Undo đưa lại (<paramref name="handle"/>) đang đúng là nét, hoặc một khúc, của trục và trục đủ khúc, bóng, đường gãy → không có gì để đồng bộ.</summary>
            public bool Whole(GridAxisRef line, long handle)
            {
                long main = Line(line.Grid, line.Axis);
                return Data(main) is GridAxisRef now && (main == handle || now.Pieces?.Contains(handle) == true)
                    && now.Bubbles.Values.Concat(now.Leaders ?? new List<long>()).Concat(now.Pieces ?? new List<long>()).All(h => h <= 0 || IsLive(_db, h));
            }

            /// <summary>Nét trục (kể cả một khúc của nó) / bóng lưới đang giữ vừa mất (trong <paramref name="scope"/>).</summary>
            public bool HasLost(ICollection<long> scope) => Grids.Values.SelectMany(refs => refs.Values)
                .Any(line => IsLive(_db, line) ? Data(line) is GridAxisRef data && data.Bubbles.Values.Concat(data.Pieces ?? new List<long>()).Any(h => h != 0 && scope.Contains(h) && !IsLive(_db, h))
                    : scope.Contains(line));

            private GridAxisRef? Data(long line) => IsLive(_db, line) && _db.TryGetObjectId(new Handle(line), out ObjectId id) ? GridAxisReader.TryRead(_tr, _tr.GetObject(id, OpenMode.ForRead)) : null;

            private Dictionary<string, Dictionary<string, long>> Read()
            {
                var result = new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
                foreach ((ObjectId id, PlacedGrid _) in GridReader.InModel(_tr, _db))
                {
                    DBObject anchor = _tr.GetObject(id, OpenMode.ForRead);
                    if (Fingerprints.Read(_tr, anchor) is BimFingerprint stamp && GridReader.TryReadStored(_tr, anchor)?.AxisRefs is Dictionary<string, long> refs
                        && (stamp.Handle == id.Handle.Value || !result.ContainsKey(stamp.BimId))) // neo gốc trước bản chép
                    {
                        result[stamp.BimId] = refs;
                    }
                }

                return result;
            }
        }

        private static bool IsLive(Database db, long handle) => handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased;

        /// <summary>Nét trục đổi hình so với hình đã ghi / block trục cũ có dời, lật, sửa chữ so với vân tay.</summary>
        private static bool Changed(Transaction tr, Entity axis, BimFingerprint stamp, GridAxisRef data)
        {
            if (axis is Polyline line)
            {
                return Reshaped(line, data);
            }

            if (!(axis is BlockReference block))
            {
                return false;
            }

            BimFingerprint actual = Fingerprints.Capture(tr, block, stamp.BimId, stamp.Kind);
            return ToolBlocks.RelevantChanges(stamp, actual).Count > 0 || GridSync.Tilted(stamp, actual);
        }

        private static bool Reshaped(Polyline line, GridAxisRef data) =>
            GridAxisLine.Read(GridAxisPolyline.Unpack(data.Shape), data.Closed, GridAxisCarrier.Read(line, out bool closed), closed)?.Changed == true;

        /// <summary>Lưới có sửa chưa đọc (chữ bóng, nét — file đối tác): vẽ lại hàng loạt phải bỏ qua neo này.</summary>
        public static bool HasPendingAxisText(Transaction tr, Database db, BlockReference anchor)
        {
            foreach (long handle in GridReader.TryReadStored(tr, anchor)?.AxisRefs?.Values ?? Enumerable.Empty<long>())
            {
                if (!IsLive(db, handle) || !db.TryGetObjectId(new Handle(handle), out ObjectId id))
                {
                    continue;
                }

                var axis = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!(GridAxisReader.TryRead(tr, axis) is GridAxisRef data))
                {
                    continue;
                }

                if (axis is BlockReference block ? ViewUpdater.HasPendingText(tr, block) : Fingerprints.Read(tr, axis) is BimFingerprint stamp && Changed(tr, axis, stamp, data))
                {
                    return true; // nét trục đổi hình chưa đọc: không được vẽ đè mất (spec grid-v2 "Trục = Polyline" câu 3)
                }

                if ((data.Pieces ?? new List<long>()).Any(p => p != handle && !(IsLive(db, p) && db.TryGetObjectId(new Handle(p), out ObjectId piece) && tr.GetObject(piece, OpenMode.ForRead) is Polyline line
                    && GridAxisReader.TryRead(tr, line) is GridAxisRef own && !Reshaped(line, own))))
                {
                    return true; // một khúc của nét bị cắt vừa sửa / xóa
                }

                if (data.Bubbles.Any(b => GridAxisReader.LiveBubble(tr, db, b.Value, data.Grid, data.Axis, b.Key) is BlockReference bubble && ViewUpdater.HasPendingText(tr, bubble)))
                {
                    return true; // chữ bóng (ADR-0020) sửa chưa quét
                }
            }

            return false;
        }

        // ---------------------------------------------------------------- đọc + áp

        /// <summary>Hiện trạng các chỗ đặt lưới có sửa (phạm vi null = cả bản vẽ).</summary>
        public static List<AxisObservationSet> Observe(Transaction tr, Database db, ICollection<long>? scope) => GridAxisObserver.Observe(tr, db, scope);

        /// <summary>Kéo grip trên nét đang giữ hình sửa tay → bỏ cờ: nét vẽ thẳng lại theo lưới mới (grip đặt theo lưới, không theo nét).</summary>
        public static void ReleaseHand(Transaction tr, Database db, long anchorHandle, IEnumerable<string> axisIds)
        {
            if (!db.TryGetObjectId(new Handle(anchorHandle), out ObjectId anchorId) || anchorId.IsErased || !(tr.GetObject(anchorId, OpenMode.ForRead) is BlockReference anchor))
            {
                return;
            }

            Dictionary<string, long> stored = new GridRenderer(tr, db, new ProjectSettings()).StoredAxisRefs(anchor);
            foreach (string axisId in axisIds.Distinct())
            {
                if (stored.TryGetValue(axisId, out long handle) && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
                    && tr.GetObject(id, OpenMode.ForRead) is Polyline line && GridAxisReader.TryRead(tr, line) is GridAxisRef data && data.Hand)
                {
                    data.Hand = false;
                    EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite, false, true), GridAxisObjects.Serializer.Wrap(data));
                }
            }
        }

        /// <summary>Bật lại bóng người dùng đã xóa tay ở một chỗ đặt lưới (mini panel trục): lần vẽ sau có bóng + đường gãy của nó.</summary>
        public static void ShowBubbles(Transaction tr, Database db, long anchorHandle, IEnumerable<(string AxisId, bool End)> bubbles)
        {
            if (!db.TryGetObjectId(new Handle(anchorHandle), out ObjectId anchorId) || anchorId.IsErased
                || !(GridReader.TryReadStored(tr, tr.GetObject(anchorId, OpenMode.ForRead))?.AxisRefs is Dictionary<string, long> refs))
            {
                return;
            }

            foreach (IGrouping<string, (string AxisId, bool End)> axis in bubbles.GroupBy(b => b.AxisId))
            {
                if (!refs.TryGetValue(axis.Key, out long handle) || !IsLive(db, handle) || !db.TryGetObjectId(new Handle(handle), out ObjectId id)
                    || !(tr.GetObject(id, OpenMode.ForRead) is Entity line) || !(GridAxisReader.TryRead(tr, line) is GridAxisRef data))
                {
                    continue;
                }

                HashSet<string> hidden = GridAxisReader.PartsOf(tr, line, data).Hidden;
                List<string> back = axis.Select(b => b.End ? GridAxisObjects.EndNameTag : GridAxisObjects.NameTag).Where(hidden.Contains).ToList();
                if (back.Count == 0)
                {
                    continue;
                }

                foreach (string key in data.Bubbles.Keys.Where(k => back.Contains(GridBubble.Normalize(k))).ToList())
                {
                    data.Bubbles.Remove(key);
                }

                for (int i = 0; i < (data.Leaders?.Count ?? 0); i++)
                {
                    bool shown = back.Contains(i == 0 ? GridAxisObjects.NameTag : GridAxisObjects.EndNameTag);
                    data.Leaders![i] = shown && data.Leaders[i] == GridLeaders.Erased ? GridLeaders.None : data.Leaders[i];
                }

                EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite, false, true), GridAxisObjects.Serializer.Wrap(data));
            }
        }

        /// <summary>
        /// Áp các hiện trạng: lưới chung (hoặc lưới riêng của chỗ đặt) → nét, bóng của người dùng thành của lưới tại đúng chỗ đang nằm → mọi chỗ đặt khác vẽ theo. Chép cả lưới → chỗ đặt mới
        /// dùng chính nét chép; xóa mọi trục → bỏ neo. Lưới đổi → khung công trình ĐÃ LƯU + khung nhìn. Thông báo vào <paramref name="messages"/>.
        /// </summary>
        public static GridAxisApplyOutcome Apply(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, IReadOnlyList<AxisObservationSet> sets,
            List<string> messages) => sets.Count == 0 ? new GridAxisApplyOutcome() : new Pass(tr, db, settings, project, sets, messages).Run();

        /// <summary>Một lượt áp.</summary>
        private sealed class Pass
        {
            private readonly Transaction _tr;
            private readonly Database _db;
            private readonly ProjectSettings _settings;
            private readonly ProjectModel _project;
            private readonly IReadOnlyList<AxisObservationSet> _sets;
            private readonly List<string> _messages;
            private readonly GridRenderer _renderer;
            private readonly GridLayoutOptions _options;
            private readonly GridRemovals _removals;
            private readonly GridAxisApplyOutcome _outcome = new GridAxisApplyOutcome { Any = true };

            /// <summary>Các chỗ đặt không có sửa trong lượt này.</summary>
            private readonly List<(ObjectId Id, PlacedGrid Grid)> _others;

            /// <summary>Chỗ đặt có sửa → lưới mới + đồ của từng trục.</summary>
            private readonly List<(ObjectId Anchor, PlacedGrid Grid, Dictionary<string, GridAxisParts> Parts)> _placements =
                new List<(ObjectId, PlacedGrid, Dictionary<string, GridAxisParts>)>();

            private readonly List<(AxisObservationSet Set, GridPlacementCopy Copy)> _clones = new List<(AxisObservationSet, GridPlacementCopy)>();
            private GridSystem _shared;
            private bool _sharedChanged;

            public Pass(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, IReadOnlyList<AxisObservationSet> sets, List<string> messages)
            {
                _tr = tr;
                _db = db;
                _settings = settings;
                _project = project;
                _sets = sets;
                _messages = messages;
                _renderer = new GridRenderer(tr, db, settings);
                _options = new GridLayoutOptions { Tolerances = settings.Grid };
                _removals = EditSync.Session<GridRemovals>(db);
                _shared = project.Grid.Clone();
                var mine = new HashSet<ObjectId>(sets.Select(s => s.Anchor).Concat(sets.SelectMany(s => s.AnchorCopies).Select(c => c.Id)));
                _others = GridReader.InModel(tr, db).Where(g => !mine.Contains(g.Id)).ToList();
            }

            public GridAxisApplyOutcome Run()
            {
                _outcome.Before.AddRange(_sets.Select(s => s.Placed).Concat(_others.Select(o => o.Grid)));
                ReadAll();
                if (_sharedChanged)
                {
                    _removals.Note(string.Empty, _project.Grid, _shared);
                    SaveShared();
                }

                foreach ((ObjectId anchor, PlacedGrid grid, Dictionary<string, GridAxisParts> parts) in _placements)
                {
                    _renderer.Update((BlockReference)_tr.GetObject(anchor, OpenMode.ForWrite, false, true), grid.Follow(_shared), parts);
                }

                PlaceClones();
                if (_sharedChanged)
                {
                    GridSync.UpdateBlocks(_tr, _db, _renderer, _others, _shared, _messages);
                }

                _messages.AddRange(_renderer.Warnings.Distinct());
                foreach (long handle in _sets.SelectMany(s => s.Parts.Values.Concat(s.Extra.Values)).SelectMany(p => p.Bubbles.Values.Concat(p.Leaders.Values).Concat(p.Pieces).Append(p.Line)).Where(id => !id.IsNull)
                    .Select(id => id.Handle.Value))
                {
                    EditSync.ForgetRestored(_db, handle); // đồ OOPS đã nhận lại: lần sửa sau là sửa thường
                }

                if (_outcome.Changed)
                {
                    ViewUpdater.UpdateAll(_tr, _db, _project, _settings, _messages); // tên trục / vị trí trục trên khung mặt bằng, mặt cắt, trích đoạn
                }

                return _outcome;
            }

            /// <summary>Đọc từng chỗ đặt vào lưới (Core).</summary>
            private void ReadAll()
            {
                bool everywhere = IsWholeSharedGrid();
                bool reshaped = false; // lưới chung đã lật / phóng ở chỗ đặt trước trong lượt này
                foreach (AxisObservationSet set in _sets)
                {
                    PlacedGrid placed = Standing(set);
                    bool own = placed.Own;
                    GridSystem source = own ? placed.System : _shared;
                    GridReshapeScope scope = own ? GridReshapeScope.Shared : !everywhere ? GridReshapeScope.Placement
                        : reshaped ? GridReshapeScope.AlreadyShared : GridReshapeScope.Shared;
                    GridAxisSyncResult result = GridAxisSync.Apply(source, placed, set.Axes.Values.ToList(), _options, scope, set.Restored);
                    reshaped |= everywhere && !own;
                    _messages.AddRange(result.Messages.Concat(result.Errors).Select(m => "lưới trục: " + m));
                    _outcome.Errors.AddRange(result.Errors);
                    _outcome.Changed |= result.Changed;
                    LeaveAlone(set, result);
                    if (result.PlacementRemoved)
                    {
                        _renderer.Erase((BlockReference)_tr.GetObject(set.Anchor, OpenMode.ForWrite, false, true));
                        continue;
                    }

                    if (own)
                    {
                        _removals.Note(set.Grid, source, result.System); // lưới riêng (V4-1): sửa trục đổi lưới của RIÊNG nó
                    }
                    else if (result.SystemChanged && !result.BecameOwn)
                    {
                        _shared = result.System;
                        _sharedChanged = true;
                        _outcome.Follow |= !result.PlacementMoved;
                    }

                    var parts = new Dictionary<string, GridAxisParts>(set.Parts, StringComparer.Ordinal);
                    foreach (KeyValuePair<long, string> adopted in result.Adopted)
                    {
                        if (set.Extra.TryGetValue(adopted.Key, out GridAxisParts? extra))
                        {
                            parts[adopted.Value] = extra;
                        }
                    }

                    _placements.Add((set.Anchor, own || result.BecameOwn ? result.Placement.With(result.System) : result.Placement, parts));
                    _clones.AddRange(result.NewPlacements.Select(c => (set, c)));
                }
            }

            /// <summary>Lưới Đồng bộ dán từ bản vẽ khác, lưới chung ở đây lại khác → giữ đúng hình của nó làm lưới Riêng.</summary>
            private PlacedGrid Standing(AxisObservationSet set)
            {
                if (!set.Pasted || set.Placed.Own || GridLineEdits.SameData(set.Placed.System, _project.Grid))
                {
                    return set.Placed;
                }

                PlacedGrid own = set.Placed.Clone();
                own.Own = true;
                return own;
            }

            /// <summary>Mọi chỗ đặt Đồng bộ cùng bị lật / phóng một kiểu (thường: bản vẽ chỉ có một lưới) → đổi chính lưới chung thay vì tách ra lưới riêng.</summary>
            private bool IsWholeSharedGrid()
            {
                if (_others.Any(o => !o.Grid.Own))
                {
                    return false;
                }

                PlanarMap? first = null;
                foreach (AxisObservationSet set in _sets.Where(s => !Standing(s).Own))
                {
                    if (!(GridAxisSync.Whole(set.Placed, set.Axes.Values.ToList(), _options) is PlanarMap map) || map.IsRigid()
                        || (first != null && (first.Mirrored != map.Mirrored || Math.Abs(first.Factor - map.Factor) > 1e-6)))
                    {
                        return false;
                    }

                    first ??= map;
                }

                return first != null;
            }

            /// <summary>Món không thuộc trục nào → đồ thường, ở nguyên chỗ; nét chép nằm đè đúng nét gốc → bỏ (người dùng chốt 23/11).</summary>
            private void LeaveAlone(AxisObservationSet set, GridAxisSyncResult result)
            {
                foreach (ObjectId id in set.Plain)
                {
                    MakePlain(id);
                }

                foreach (long handle in result.Loose)
                {
                    if (set.Extra.TryGetValue(handle, out GridAxisParts? loose))
                    {
                        foreach (ObjectId id in loose.Live())
                        {
                            MakePlain(id);
                        }
                    }
                }

                foreach (long handle in result.Stacked)
                {
                    if (set.Extra.TryGetValue(handle, out GridAxisParts? stacked))
                    {
                        Drop(stacked);
                    }
                }
            }

            private void MakePlain(ObjectId id)
            {
                if (id.IsNull || id.IsErased)
                {
                    return;
                }

                DBObject obj = _tr.GetObject(id, OpenMode.ForWrite, false, true); // cả khi layer đang khóa
                if (obj is Polyline line)
                {
                    GridAxisCarrier.Release(_tr, line);
                }
                else
                {
                    EnvelopeStore.StripData(_tr, obj);
                }
            }

            private void Drop(GridAxisParts parts)
            {
                foreach (ObjectId id in parts.Live())
                {
                    _tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                }
            }

            /// <summary>Chép cả lưới: neo chép + nét chép + bóng chép thành chỗ đặt mới, không vẽ bộ khác.</summary>
            private void PlaceClones()
            {
                List<PlacedGrid> standing = _placements.Select(p => p.Grid).Concat(_others.Select(o => o.Grid)).Select(g => g.Follow(_shared)).ToList();
                foreach ((AxisObservationSet set, GridPlacementCopy copy) in _clones)
                {
                    PlacedGrid grid = copy.Grid.Follow(_shared);
                    Dictionary<string, GridAxisParts> parts = copy.Lines.Where(l => set.Extra.ContainsKey(l.Value)).ToDictionary(l => l.Key, l => set.Extra[l.Value], StringComparer.Ordinal);
                    ObjectId anchor = set.AnchorCopies.Where(a => a.At.DistanceTo(copy.Map.Apply(set.AnchorHome)) <= 1).Select(a => a.Id).FirstOrDefault();
                    if (GridStacking.AnyAt(standing, grid))
                    {
                        // Không bao giờ đặt lưới mới đè lên lưới có sẵn (ảnh 23/11: 16 lưới chồng nhau).
                        foreach (GridAxisParts part in parts.Values)
                        {
                            Drop(part);
                        }

                        _messages.Add("lưới trục: bỏ bản chép nằm đè đúng chỗ một lưới đang có");
                        continue;
                    }

                    if (anchor.IsNull)
                    {
                        _renderer.Create(grid, SymbolUtilityServices.GetBlockModelSpaceId(_db), parts);
                    }
                    else
                    {
                        _renderer.Update((BlockReference)_tr.GetObject(anchor, OpenMode.ForWrite, false, true), grid, parts, copied: true);
                        set.AnchorCopies.RemoveAll(a => a.Id == anchor);
                    }

                    standing.Add(grid);
                }

                foreach (ObjectId spare in _sets.SelectMany(s => s.AnchorCopies).Select(a => a.Id).Where(id => !id.IsErased))
                {
                    _tr.GetObject(spare, OpenMode.ForWrite, false, true).Erase(); // neo chép kèm vài trục lẻ: block trống không ai dùng
                }
            }

            private void SaveShared()
            {
                _project.Grid = _shared.Clone();
                DataEnvelope? envelope = EnvelopeStore.ReadNamed(_tr, _db, ProjectStorage.Key);
                if (ProjectStorage.IsProject(envelope))
                {
                    ProjectModel stored = ProjectStorage.Serializer.Unwrap(envelope!);
                    stored.Grid = _shared.Clone();
                    ProjectService.Write(_tr, _db, stored);
                }

                _outcome.Shared = _shared.Clone();
            }
        }
    }
}
