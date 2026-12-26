using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Vùng gộp tường bị đổi bằng lệnh AutoCAD (W4).</summary>
    internal enum RegionChange
    {
        /// <summary>Vòng bị kéo grip / STRETCH / MOVE / ROTATE — đọc lại thành tường.</summary>
        Edited,

        /// <summary>Biên ngoài / lỗ bị ERASE → vẽ lại (tường không bị xóa).</summary>
        Erased,

        /// <summary>Bản COPY của vòng vùng → bỏ, vẽ lại (muốn chép tường thì chép nét tim).</summary>
        Copy,
    }

    internal sealed class RegionState
    {
        public RegionState(RegionChange change, ObjectId space, string level, long outer = 0)
        {
            Change = change;
            Space = space;
            Level = level;
            Outer = outer;
        }

        /// <summary>Handle polyline biên ngoài (<see cref="RegionChange.Edited"/>) / polyline bị xóa / bản chép (vòng đầu tiên tìm thấy).</summary>
        public long Outer { get; }

        /// <summary>
        /// Vùng khác CÙNG LOẠI cùng không gian + tầng: handle biên ngoài → mã tường (vùng lõi — tường bị cửa / cột chia thành nhiều vùng) hoặc mặt trát "mã tường|trái / phải"
        /// (vùng trát — W5b).
        /// </summary>
        public Dictionary<long, IReadOnlyList<string>> Neighbours { get; } = new Dictionary<long, IReadOnlyList<string>>();

        /// <summary>Dữ liệu các vùng trong <see cref="Neighbours"/> — đọc kéo giãn phải biết cả cụm tường dính nhau (Core <see cref="WallRegionStretch"/>).</summary>
        public Dictionary<long, WallRegionData> NeighbourData { get; } = new Dictionary<long, WallRegionData>();

        public RegionChange Change { get; }

        public ObjectId Space { get; }

        public string Level { get; }

        /// <summary>Dữ liệu vùng lúc vẽ (chỉ <see cref="RegionChange.Edited"/>).</summary>
        public WallRegionData? Data { get; set; }

        /// <summary>Polyline hiện tại từng vòng (cùng thứ tự <see cref="WallRegionData.Loops"/>).</summary>
        public List<IReadOnlyList<BulgePoint>?> Current { get; } = new List<IReadOnlyList<BulgePoint>?>();

        /// <summary>Nét kín bị cắt hở (BREAK, TRIM, PEDIT › Open): không đọc thành tường được — giữ hình người dùng.</summary>
        public bool Opened { get; set; }

        /// <summary>Hatch đang tô riêng, không liên kết (<see cref="RegionDrawn.Loose"/>): nét đã đủ, đúng hình lại (OOPS, JOIN, kéo khép) → nối liên kết lại.</summary>
        public bool Loose { get; set; }

        /// <summary>Có vòng khác lúc vẽ.</summary>
        public bool Changed =>
            Change != RegionChange.Edited || Opened
            || (Data != null && Data.Loops.Select((loop, i) => i < Current.Count && Current[i] != null
                && !WallRegionEdits.InterpretDrawn(loop.ToLoop(), Current[i]!).Unchanged).Any(changed => changed));
    }

    /// <summary>Bản chép / vùng bị xóa bằng lệnh AutoCAD (02/12 — sửa tường tự do): đọc riêng từng cái.</summary>
    internal sealed class TouchedRegions
    {
        /// <summary>Bản chép biên ngoài vùng lõi: id, không gian, tầng, dữ liệu vùng gốc, đỉnh hiện tại.</summary>
        public List<(ObjectId Id, ObjectId Space, string Level, WallRegionData Data, IReadOnlyList<BulgePoint> Vertices)> Copies { get; } =
            new List<(ObjectId, ObjectId, string, WallRegionData, IReadOnlyList<BulgePoint>)>();

        /// <summary>Bản chép nét trát / lỗ / biên không đọc được dữ liệu.</summary>
        public List<(ObjectId Id, ObjectId Space, string Level)> OtherCopies { get; } = new List<(ObjectId, ObjectId, string)>();

        /// <summary>Nét, hatch bị xóa.</summary>
        public List<ErasedLine> Erased { get; } = new List<ErasedLine>();
    }

    /// <summary>Một nét biên / nét trong / nét trát / hatch của vùng tường vừa bị xóa.</summary>
    internal sealed class ErasedLine
    {
        public ErasedLine(long handle, ObjectId space, string level, IReadOnlyList<BulgePoint> vertices)
        {
            Handle = handle;
            Space = space;
            Level = level;
            Vertices = vertices;
        }

        public long Handle { get; }

        public ObjectId Space { get; }

        public string Level { get; }

        /// <summary>Đỉnh lúc xóa; rỗng = hatch, nét trát rời.</summary>
        public IReadOnlyList<BulgePoint> Vertices { get; }

        public bool Finish { get; set; }

        /// <summary>Biên ngoài của vùng.</summary>
        public bool Outer { get; set; }

        public bool Hatch { get; set; }

        /// <summary>Dữ liệu vùng (biên ngoài, hatch); null = không đọc được.</summary>
        public WallRegionData? Data { get; set; }

        /// <summary>Handle biên ngoài của vùng nó thuộc về (0 = không rõ).</summary>
        public long Around { get; set; }
    }

    /// <summary>
    /// Tìm vùng gộp tường (ADR-0021) bị sửa bằng lệnh AutoCAD: polyline biên ngoài / lỗ có thẻ vòng (<see cref="WallEntities.RegionLoopTag"/>). Phạm vi = handle EditSync nhớ;
    /// null = cả bản vẽ (gõ TPA_OPENING_SYNC). Chỉ đọc.
    /// </summary>
    internal static class WallRegionScanner
    {
        private static readonly Autodesk.AutoCAD.Runtime.RXClass CurveClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Curve));
        private static readonly Autodesk.AutoCAD.Runtime.RXClass HatchClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Hatch));

        /// <param name="erase">Lần xóa vừa rồi: hatch bị bấm / quét trúng cũng là chỉ vào tường (<see cref="WallEraseSelection.MeansWall"/>).</param>
        public static List<RegionState> Find(Transaction tr, Database db, ICollection<long>? scope, WallEraseSelection? erase = null)
        {
            var result = new List<RegionState>();
            var outers = new HashSet<long>();
            var touched = new HashSet<(ObjectId, string, RegionChange)>();

            void Add(RegionChange change, ObjectId space, string level, long handle)
            {
                if (touched.Add((space, level, change)))
                {
                    result.Add(new RegionState(change, space, level, handle));
                }
            }

            IEnumerable<(ObjectId Id, bool Erased)> candidates = scope is null ? AllLoops(tr, db) : ScopeLoops(db, scope);
            foreach ((ObjectId id, bool erased) in candidates)
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead, true);
                if (!(obj is Curve) || !(WallEntities.RegionLoopTag(obj) is { } loop) || !(WallEntities.RegionTag(obj) is { } tag) || !IsLayout(tr, obj.OwnerId))
                {
                    continue; // vùng trong định nghĩa block (chép từ bản vẽ khác) — không phải vùng tool quản lý
                }

                if (erased)
                {
                    Add(RegionChange.Erased, obj.OwnerId, tag.Level, obj.Handle.Value);
                }
                else if (loop.Self != obj.Handle.Value)
                {
                    Add(RegionChange.Copy, obj.OwnerId, tag.Level, obj.Handle.Value);
                }
                else
                {
                    outers.Add(loop.Outer);
                }
            }

            if (scope != null && erase != null)
            {
                foreach ((Hatch hatch, long _) in ErasedHatches(tr, db, scope).Where(h => erase.MeansWall(h.Hatch.Handle.Value)))
                {
                    Add(RegionChange.Erased, hatch.OwnerId, WallEntities.RegionTag(hatch)?.Level ?? string.Empty, hatch.Handle.Value);
                }
            }

            var spaceLoops = new Dictionary<ObjectId, List<(ObjectId Id, (long Self, long Outer, int Index) Tag)>>();
            var spaceRegions = new Dictionary<ObjectId, Dictionary<long, (string Level, bool Finish, IReadOnlyList<string> WallIds, WallRegionData Data)>>();
            foreach (long handle in outers)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId outerId))
                {
                    continue;
                }

                DBObject outer = tr.GetObject(outerId, OpenMode.ForRead, true);
                if (!IsLayout(tr, outer.OwnerId) || !(WallEntities.RegionLoopTag(outer) is { } outerTag) || outerTag.Index != 0)
                {
                    continue;
                }

                string level = WallEntities.RegionTag(outer)?.Level ?? string.Empty;
                if (outerId.IsErased)
                {
                    Add(RegionChange.Erased, outer.OwnerId, level, handle);
                    continue;
                }

                WallRegionData? data = WallEntities.ReadRegion(tr, outer);
                if (data is null || data.Loops.Count == 0)
                {
                    continue;
                }

                if (!spaceLoops.TryGetValue(outer.OwnerId, out var loops))
                {
                    loops = LoopsIn(tr, outer.OwnerId);
                    spaceLoops[outer.OwnerId] = loops;
                }

                var state = new RegionState(RegionChange.Edited, outer.OwnerId, level, handle) { Data = data, Loose = WallEntities.Drawn(outer)?.Loose == true };
                for (int i = 0; i < data.Loops.Count; i++)
                {
                    ObjectId loopId = loops.FirstOrDefault(l => l.Tag.Outer == handle && l.Tag.Index == i).Id;
                    DBObject? line = loopId.IsNull ? null : tr.GetObject(loopId, OpenMode.ForRead);
                    state.Current.Add(line is null ? null : Vertices(line));
                    state.Opened |= line is Polyline { Closed: false } polyline && !data.Loops[i].Open && polyline.StartPoint.DistanceTo(polyline.EndPoint) > WallRegionEdits.Tolerance;
                }

                if (state.Current.Skip(1).Any(c => c is null))
                {
                    Add(RegionChange.Erased, outer.OwnerId, level, handle); // lỗ bị xóa
                    continue;
                }

                if (state.Current[0] is null)
                {
                    continue; // biên ngoài không phải polyline (EXPLODE…) — để bước vẽ lại sau
                }

                if (!spaceRegions.TryGetValue(outer.OwnerId, out var others))
                {
                    others = RegionsIn(tr, loops);
                    spaceRegions[outer.OwnerId] = others;
                }

                foreach (KeyValuePair<long, (string Level, bool Finish, IReadOnlyList<string> WallIds, WallRegionData Data)> other in others)
                {
                    if (other.Key != handle && other.Value.Level == level && other.Value.Finish == WallRegions.IsFinishKey(data.Key)) // cùng loại: lõi với lõi, trát với trát (W5b)
                    {
                        state.Neighbours[other.Key] = other.Value.WallIds;
                        state.NeighbourData[other.Key] = other.Value.Data;
                    }
                }

                result.Add(state);
            }

            return result;
        }

        /// <summary>Nét vùng bị chép / bị xóa trong phạm vi <paramref name="scope"/> (null = chỉ bản chép của cả bản vẽ).</summary>
        public static TouchedRegions Touched(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new TouchedRegions();
            foreach ((ObjectId id, bool erased) in scope is null ? AllLoops(tr, db) : ScopeLoops(db, scope))
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead, true);
                if (!(obj is Curve) || !(WallEntities.RegionLoopTag(obj) is { } loop) || !(WallEntities.RegionTag(obj) is { } tag) || !IsLayout(tr, obj.OwnerId))
                {
                    continue;
                }

                if (erased)
                {
                    if (loop.Self == obj.Handle.Value && Vertices(obj) is { } gone)
                    {
                        result.Erased.Add(new ErasedLine(obj.Handle.Value, obj.OwnerId, tag.Level, gone)
                        {
                            Finish = WallRegions.IsFinishKey(tag.Key),
                            Outer = loop.Index == 0,
                            Data = loop.Index == 0 ? WallEntities.ReadRegion(tr, obj) : null,
                            Around = loop.Outer,
                        });
                    }
                }
                else if (loop.Self != obj.Handle.Value)
                {
                    WallRegionData? data = loop.Index == 0 && !WallRegions.IsFinishKey(tag.Key) ? WallEntities.ReadRegion(tr, obj) : null;
                    if (data != null && data.Loops.Count > 0 && Vertices(obj) is { } vertices)
                    {
                        result.Copies.Add((id, obj.OwnerId, tag.Level, data, vertices));
                    }
                    else
                    {
                        result.OtherCopies.Add((id, obj.OwnerId, tag.Level));
                    }
                }
            }

            foreach ((Hatch hatch, long around) in ErasedHatches(tr, db, scope ?? System.Array.Empty<long>()))
            {
                result.Erased.Add(new ErasedLine(hatch.Handle.Value, hatch.OwnerId, WallEntities.RegionTag(hatch)?.Level ?? string.Empty, System.Array.Empty<BulgePoint>())
                {
                    Hatch = true,
                    Data = db.TryGetObjectId(new Handle(around), out ObjectId outer) ? WallEntities.ReadRegion(tr, tr.GetObject(outer, OpenMode.ForRead, true)) : null,
                    Around = around,
                });
            }

            // Nét trát rời của vùng bị xóa (không có thẻ vòng): chỉ cần biết chỗ để tìm tường đã bấm.
            foreach (long handle in scope ?? System.Array.Empty<long>())
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && id.IsErased && id.ObjectClass.IsDerivedFrom(CurveClass) && result.Erased.All(e => e.Handle != handle)
                    && tr.GetObject(id, OpenMode.ForRead, true) is Entity entity && WallEntities.RegionTag(entity) is { } tag && IsLayout(tr, entity.OwnerId))
                {
                    result.Erased.Add(new ErasedLine(handle, entity.OwnerId, tag.Level, System.Array.Empty<BulgePoint>()));
                }
            }

            return result;
        }

        /// <summary>
        /// Handle trong <paramref name="scope"/> là nét vùng tool vẽ (không phải bản chép) vừa bị xóa, kèm hatch mất cùng nét biên của nó hoặc mất vì người dùng chỉ vào tường
        /// (<paramref name="erase"/>): phần tường còn lại vẽ theo màu, layer, mẫu của chúng. Người dùng xóa riêng hatch thì không kể: chỗ đó để trống.
        /// </summary>
        public static List<long> ErasedLines(Transaction tr, Database db, ICollection<long> scope, WallEraseSelection? erase)
        {
            List<long> lines = ScopeLoops(db, scope).Where(l => l.Erased).Select(l => tr.GetObject(l.Id, OpenMode.ForRead, true))
                .Where(o => WallEntities.RegionLoopTag(o)?.Self == o.Handle.Value && IsLayout(tr, o.OwnerId)).Select(o => o.Handle.Value).ToList();
            lines.AddRange(ErasedHatches(tr, db, scope).Where(h => lines.Contains(h.Around) || erase?.MeansWall(h.Hatch.Handle.Value) == true).Select(h => h.Hatch.Handle.Value).ToList());
            return lines;
        }

        /// <summary>Hatch tool tô cho thân tường (không phải bản chép) vừa bị xóa + handle biên ngoài của vùng nó tô (0 = không rõ).</summary>
        private static List<(Hatch Hatch, long Around)> ErasedHatches(Transaction tr, Database db, ICollection<long> scope)
        {
            var result = new List<(Hatch, long)>();
            foreach (long handle in scope)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !id.IsErased || !id.ObjectClass.IsDerivedFrom(HatchClass)
                    || !(tr.GetObject(id, OpenMode.ForRead, true) is Hatch hatch) || WallEntities.RegionTag(hatch) is null || !IsLayout(tr, hatch.OwnerId))
                {
                    continue;
                }

                RegionDrawn? drawn = WallEntities.Drawn(hatch);
                if (drawn != null && drawn.Self != handle)
                {
                    continue; // bản chép
                }

                long around = drawn?.Outer ?? hatch.GetAssociatedObjectIds().Cast<ObjectId>().Where(i => !i.IsNull)
                    .Select(i => WallEntities.RegionLoopTag(tr.GetObject(i, OpenMode.ForRead, true))?.Outer ?? 0).FirstOrDefault(o => o != 0); // vẽ trước 25/12: thẻ chưa ghi biên
                result.Add((hatch, around));
            }

            return result;
        }

        /// <summary>Không gian, tầng có nét vùng vừa được OOPS đưa lại.</summary>
        public static List<(ObjectId Space, string Level)> Restored(Transaction tr, Database db, ICollection<long> scope) => ScopeLoops(db, scope)
            .Where(l => !l.Erased && EditSync.WasRestored(db, l.Id.Handle.Value)).Select(l => tr.GetObject(l.Id, OpenMode.ForRead)).OfType<Curve>()
            .Where(c => WallEntities.RegionLoopTag(c) != null && IsLayout(tr, c.OwnerId)).Select(c => (c.OwnerId, WallEntities.RegionTag(c)?.Level ?? string.Empty)).Distinct().ToList();

        /// <summary>
        /// Biên ngoài các vùng có nét vừa được OOPS đưa lại mà không tường nào của vùng đó còn (tool đã thôi quản: đóng block rồi OOPS…) → nét thường, không thì lần vẽ lại sau tool dọn mất.
        /// </summary>
        public static List<(ObjectId Space, string Level, long Outer)> Strays(Transaction tr, Database db, ICollection<long> scope, IEnumerable<WallItem> walls)
        {
            var result = new List<(ObjectId, string, long)>();
            HashSet<(ObjectId, string)>? alive = null;
            foreach ((ObjectId id, bool erased) in ScopeLoops(db, scope))
            {
                if (erased || !EditSync.WasRestored(db, id.Handle.Value) || !(tr.GetObject(id, OpenMode.ForRead) is Curve line) || !(WallEntities.RegionLoopTag(line) is { } loop)
                    || !IsLayout(tr, line.OwnerId))
                {
                    continue;
                }

                alive ??= new HashSet<(ObjectId, string)>(walls.Select(w => (tr.GetObject(w.Id, OpenMode.ForRead).OwnerId, w.Wall.Id)));
                WallRegionData? data = db.TryGetObjectId(new Handle(loop.Outer), out ObjectId outer) && !outer.IsErased ? WallEntities.ReadRegion(tr, tr.GetObject(outer, OpenMode.ForRead)) : null;
                if (data?.WallIds.Any(w => alive.Contains((line.OwnerId, w))) != true)
                {
                    result.Add((line.OwnerId, WallEntities.RegionTag(line)?.Level ?? string.Empty, loop.Outer));
                }
            }

            return result.Distinct().ToList();
        }

        /// <summary>
        /// Mã tường có vùng gộp theo tầng trong không gian <paramref name="spaceId"/> — file đã lưu không còn vòng bị ERASE nên vùng bị xóa chỉ nhận ra qua tường không còn
        /// vùng nào (W4b, quét file đang mở).
        /// </summary>
        public static Dictionary<string, HashSet<string>> WallIdsByLevel(Transaction tr, ObjectId spaceId)
        {
            var byLevel = new Dictionary<string, HashSet<string>>(System.StringComparer.Ordinal);
            // Vùng lõi góp mã tường; vùng trát góp mặt trát "mã tường|trái / phải" (W5b) — hai dạng khác nhau, chung một tập.
            foreach ((string level, bool _, IReadOnlyList<string> wallIds, WallRegionData _) in RegionsIn(tr, LoopsIn(tr, spaceId)).Values)
            {
                if (!byLevel.TryGetValue(level, out HashSet<string>? ids))
                {
                    byLevel[level] = ids = new HashSet<string>(System.StringComparer.Ordinal);
                }

                ids.UnionWith(wallIds);
            }

            return byLevel;
        }

        /// <summary>(Không gian Model / Layout, tầng) có vùng gộp chứa tường <paramref name="wallId"/> — dựng lại khi nét tim của tường đó đã bị xóa (W4b).</summary>
        public static List<(ObjectId Space, string Level)> LevelsOf(Transaction tr, Database db, string wallId)
        {
            var levels = new List<(ObjectId, string)>();
            if (string.IsNullOrEmpty(wallId))
            {
                return levels;
            }

            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId blockId in table)
            {
                if (!GroupBlockSpaces.IsModelSpace(tr, blockId)) // Model / Layout + block nhóm (ADR-0022)
                {
                    continue;
                }

                foreach ((string level, bool _, IReadOnlyList<string> wallIds, WallRegionData _) in RegionsIn(tr, LoopsIn(tr, blockId)).Values)
                {
                    if (wallIds.Contains(wallId) && !levels.Contains((blockId, level)))
                    {
                        levels.Add((blockId, level));
                    }
                }
            }

            return levels;
        }

        /// <summary>Mọi vùng của không gian (đọc envelope một lần): handle biên ngoài → tầng + mã tường + dữ liệu lúc vẽ.</summary>
        private static Dictionary<long, (string Level, bool Finish, IReadOnlyList<string> WallIds, WallRegionData Data)> RegionsIn(Transaction tr,
            List<(ObjectId Id, (long Self, long Outer, int Index) Tag)> loops)
        {
            var regions = new Dictionary<long, (string, bool, IReadOnlyList<string>, WallRegionData)>();
            foreach ((ObjectId id, (long Self, long Outer, int Index) tag) in loops)
            {
                if (tag.Index != 0)
                {
                    continue;
                }

                DBObject outer = tr.GetObject(id, OpenMode.ForRead);
                if (WallEntities.ReadRegion(tr, outer) is WallRegionData data)
                {
                    // Vùng trát (W5b): ghi các MẶT trát ("mã tường|trái / phải") — đổi trát một mặt không đụng mặt kia của cùng tường.
                    bool finish = WallRegions.IsFinishKey(data.Key);
                    IReadOnlyList<string> members = finish
                        ? data.Loops.SelectMany(l => l.Sources).Where(s => WallRegionRoles.Parse(s).Role != WallRegionRoles.End && WallRegionRoles.Parse(s).WallId.Length > 0).Distinct().ToList()
                        : (IReadOnlyList<string>)data.WallIds;
                    regions[tag.Self] = (WallEntities.RegionTag(outer)?.Level ?? string.Empty, finish, members, data);
                }
            }

            return regions;
        }

        /// <summary>Model / Layout hoặc định nghĩa block nhóm (ADR-0022).</summary>
        private static bool IsLayout(Transaction tr, ObjectId spaceId) => GroupBlockSpaces.IsModelSpace(tr, spaceId);

        /// <summary>Đỉnh + bulge của polyline phẳng (null nếu không phải polyline 2D trên mặt XY).</summary>
        private static IReadOnlyList<BulgePoint>? Vertices(DBObject obj)
        {
            if (!(obj is Polyline polyline) || !polyline.Normal.IsParallelTo(Vector3d.ZAxis))
            {
                return null;
            }

            bool flipped = polyline.Normal.Z < 0; // OCS ngược (MIRROR3D…): đổi dấu x, bulge
            var points = new List<BulgePoint>();
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Point3d point = polyline.GetPoint3dAt(i);
                points.Add(new BulgePoint(new Vector2(point.X, point.Y), flipped ? -polyline.GetBulgeAt(i) : polyline.GetBulgeAt(i)));
            }

            return points;
        }

        private static IEnumerable<(ObjectId Id, bool Erased)> ScopeLoops(Database db, ICollection<long> scope)
        {
            foreach (long handle in scope)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && id.ObjectClass.IsDerivedFrom(CurveClass))
                {
                    yield return (id, id.IsErased);
                }
            }
        }

        private static IEnumerable<(ObjectId, bool)> AllLoops(Transaction tr, Database db)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            foreach (ObjectId blockId in table)
            {
                var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                if (!block.IsLayout && !GroupBlockSpaces.IsGroup(tr, blockId)) // + block nhóm (ADR-0022)
                {
                    continue;
                }

                foreach (ObjectId id in block)
                {
                    if (!id.IsErased && id.ObjectClass.IsDerivedFrom(CurveClass) && WallEntities.RegionLoopTag(tr.GetObject(id, OpenMode.ForRead)) != null)
                    {
                        yield return (id, false); // cả bản sao (handle lúc vẽ khác) — Find nhận ra
                    }
                }
            }
        }

        private static List<(ObjectId Id, (long Self, long Outer, int Index) Tag)> LoopsIn(Transaction tr, ObjectId spaceId)
        {
            var list = new List<(ObjectId, (long, long, int))>();
            var space = (BlockTableRecord)tr.GetObject(spaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(CurveClass))
                {
                    continue;
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (WallEntities.RegionLoopTag(obj) is { } tag && tag.Self == obj.Handle.Value)
                {
                    list.Add((id, tag));
                }
            }

            return list;
        }
    }
}
