using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Một bản COPY của trục: nét nằm ở đâu, tên ghi ở bóng chép.</summary>
    public sealed class AxisCopy
    {
        private readonly GridAxisLine? _line;
        private readonly Func<Vector2, Vector2>? _map;

        /// <param name="line">Nét bản chép so với hình của trục gốc.</param>
        /// <param name="name">Tên ghi ở bóng bản chép (null = chép riêng nét, không có bóng).</param>
        /// <param name="key">Handle nét chép; 0 = nét không có trong bản vẽ đang mở (file đối tác) → tool vẽ nét mới.</param>
        public AxisCopy(GridAxisLine line, string? name = null, long key = 0)
        {
            _line = line ?? throw new ArgumentNullException(nameof(line));
            Name = name;
            Key = key;
        }

        /// <summary>Chỉ biết phép chép (block trục cũ, file đối tác).</summary>
        public AxisCopy(Func<Vector2, Vector2> map, string? name = null, long key = 0)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            Name = name;
            Key = key;
        }

        public string? Name { get; }

        public long Key { get; }

        internal GridAxisLine Line(Curve2 original) => _line ?? GridAxisLine.Of(original, _map!);
    }

    /// <summary>Nét của trục ĐÃ BỊ XÓA khỏi lưới nay có lại trên bản vẽ (OOPS, cắt rồi dán).</summary>
    public sealed class RestoredAxis
    {
        public RestoredAxis(string axisId, Curve2 line, GridSystem before, GridSystem? after, long key = 0)
        {
            AxisId = axisId ?? throw new ArgumentNullException(nameof(axisId));
            Line = line ?? throw new ArgumentNullException(nameof(line));
            Before = before ?? throw new ArgumentNullException(nameof(before));
            After = after;
            Key = key;
        }

        public string AxisId { get; }

        /// <summary>Nét hiện tại (toạ độ bản vẽ).</summary>
        public Curve2 Line { get; }

        /// <summary>Lưới ngay trước / ngay sau khi trục bị xóa.</summary>
        public GridSystem Before { get; }

        public GridSystem? After { get; }

        public long Key { get; }
    }

    /// <summary>
    /// Hiện trạng một trục so với lúc tool vẽ: bị xóa, nét hiện tại, các bản COPY, tên đang ghi ở bóng. Lớp AutoCAD đọc nét → đưa vào <see cref="GridAxisSync.Apply"/>.
    /// </summary>
    public sealed class AxisObservation
    {
        public AxisObservation(string axisId)
        {
            AxisId = axisId ?? throw new ArgumentNullException(nameof(axisId));
        }

        public string AxisId { get; }

        public bool Erased { get; set; }

        /// <summary>Nét trên màn hình so với hình đã ghi (kể cả khi không đổi — để biết cả lưới có cùng dời / lật / phóng không).</summary>
        public GridAxisLine? Line { get; set; }

        /// <summary>Hình đã ghi vốn là hình người dùng sửa tay (khác hình lưới tính ra).</summary>
        public bool Hand { get; set; }

        /// <summary>Chỉ biết phép dời / xoay / lật (block trục cũ ADR-0012, file đối tác) — khi <see cref="Line"/> trống.</summary>
        public Func<Vector2, Vector2>? Moved { get; set; }

        public List<AxisCopy> Copies { get; } = new List<AxisCopy>();

        /// <summary>Chữ ở bóng đầu (<see cref="GridAxisObjects.NameTag"/>) / bóng cuối (<see cref="GridAxisObjects.EndNameTag"/>); null = không có bóng đó.</summary>
        public string? Name { get; set; }

        public string? EndName { get; set; }

        internal GridAxisLine? Reading(Curve2? original) => Line ?? (Moved is null || original is null ? null : GridAxisLine.Of(original, Moved));
    }

    /// <summary>Lật / phóng cả một chỗ đặt lưới Đồng bộ: đổi lưới chung hay chỉ chỗ đặt này.</summary>
    public enum GridReshapeScope
    {
        /// <summary>Chỉ chỗ đặt này: thành lưới Riêng, các tầng khác dùng lưới chung giữ nguyên (AGENTS mục 31).</summary>
        Placement,

        /// <summary>Mọi chỗ đặt Đồng bộ cùng lật / phóng như nhau (hoặc chỉ có một): đổi chính lưới chung.</summary>
        Shared,

        /// <summary>Lưới chung đã đổi ở chỗ đặt trước trong cùng lượt: chỉ đặt lại gốc và góc.</summary>
        AlreadyShared,
    }

    /// <summary>Chép cả lưới → chỗ đặt mới; các nét chép (mã trục → handle) thành nét của chính nó.</summary>
    public sealed class GridPlacementCopy
    {
        internal GridPlacementCopy(PlacedGrid grid, PlanarMap map, Dictionary<string, long> lines)
        {
            Grid = grid;
            Map = map;
            Lines = lines;
        }

        public PlacedGrid Grid { get; }

        /// <summary>Phép chép từ lưới gốc.</summary>
        public PlanarMap Map { get; }

        public Dictionary<string, long> Lines { get; }
    }

    /// <summary>Kết quả đọc lại sửa trên các trục của MỘT chỗ đặt lưới.</summary>
    public sealed class GridAxisSyncResult
    {
        public GridAxisSyncResult(GridSystem system, PlacedGrid placement)
        {
            System = system;
            Placement = placement;
        }

        /// <summary>Lưới sau khi áp: lưới chung, hoặc lưới của riêng chỗ đặt (<see cref="PlacedGrid.Own"/> / <see cref="BecameOwn"/>).</summary>
        public GridSystem System { get; set; }

        /// <summary>Chỗ đặt sau khi áp (đã dời nếu dời cả lưới).</summary>
        public PlacedGrid Placement { get; set; }

        public bool SystemChanged { get; set; }

        public bool PlacementMoved { get; set; }

        /// <summary>Chỗ đặt Đồng bộ vừa thành lưới Riêng (lật / phóng riêng nó) — <see cref="System"/> là lưới của riêng nó, lưới chung không đổi.</summary>
        public bool BecameOwn { get; set; }

        /// <summary>Mọi trục của chỗ đặt bị xóa → bỏ chỗ đặt.</summary>
        public bool PlacementRemoved { get; set; }

        /// <summary>Chép cả lưới → chỗ đặt mới.</summary>
        public List<GridPlacementCopy> NewPlacements { get; } = new List<GridPlacementCopy>();

        /// <summary>Nét chép / nét lấy lại (handle) → mã trục mới trong <see cref="System"/>: nét đó thành nét của trục, tool không vẽ nét khác thay.</summary>
        public Dictionary<long, string> Adopted { get; } = new Dictionary<long, string>();

        /// <summary>Nét chép không thành trục được (handle) — để lại làm nét thường.</summary>
        public List<long> Loose { get; } = new List<long>();

        /// <summary>Nét chép nằm đè đúng chỗ trục gốc (handle) — người gọi xóa.</summary>
        public List<long> Stacked { get; } = new List<long>();

        /// <summary>Số bản chép trục nằm đè đúng chỗ trục gốc đã bỏ (không thành chỗ đặt / trục mới).</summary>
        public int StackedCopiesRemoved { get; set; }

        public List<string> Messages { get; } = new List<string>();

        /// <summary>Sửa mà số liệu lưới không theo được (nét người dùng sửa vẫn GIỮ NGUYÊN — ADR-0025) — báo dòng lệnh / tab Đối tác.</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>Mã trục có nét vừa sửa khác hình lưới tính ra (lệch phương, gãy khúc, cung lệch tâm…): nét giữ đúng hình người dùng, tool không vẽ lại (ADR-0025).</summary>
        public HashSet<string> Kept { get; } = new HashSet<string>(StringComparer.Ordinal);

        public bool Changed => SystemChanged || PlacementMoved || PlacementRemoved || NewPlacements.Count > 0 || StackedCopiesRemoved > 0;
    }

    /// <summary>
    /// Đọc lại sửa trên nét trục thành sửa lưới (ADR-0012, ADR-0025; AGENTS mục 29, 37): nét trên màn hình là đúng, lưới tính lại cho khớp. Mọi trục cùng một phép dời / xoay / lật /
    /// phóng = cả chỗ đặt; còn lại từng trục theo đúng nét (<see cref="GridLineEdits"/>); xóa = bỏ trục; COPY = trục mới đúng nét chép; COPY mọi trục = chỗ đặt mới; sửa chữ ở
    /// bóng = đổi tên. Trục trong nhóm xoay lệch / dời cung khỏi tâm → số liệu lưới không theo (báo), nét vẫn giữ (ADR-0025). Thuần — test <c>GridAxisSyncTests</c>.
    /// </summary>
    public static class GridAxisSync
    {
        /// <summary>Sai số so hai phép biến đổi / "đã đúng chỗ" (mm).</summary>
        public const double Tolerance = GridAxisLine.Tolerance;

        /// <summary>
        /// Phép dời / xoay / lật / phóng mà người dùng áp lên CẢ chỗ đặt (mọi trục cùng một phép); đứng yên / mỗi trục một kiểu → null. Lưới một trục: chỉ nhận dời, xoay (lật, phóng
        /// một nét thẳng đọc theo hai đầu).
        /// </summary>
        public static PlanarMap? Whole(PlacedGrid placed, IReadOnlyList<AxisObservation> observations, GridLayoutOptions? options = null)
        {
            var byId = (observations ?? Array.Empty<AxisObservation>()).GroupBy(o => o.AxisId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
            GridLayoutResult drawn = placed.Layout(0, options?.Tolerances);
            var pairs = new List<(Vector2 From, Vector2 To)>();
            foreach (LaidOutAxis axis in drawn.Axes)
            {
                if (!byId.TryGetValue(axis.Id, out AxisObservation? o) || o.Erased || !(o.Reading(axis.Curve)?.Pairs is IReadOnlyList<(Vector2, Vector2)> own))
                {
                    return null;
                }

                pairs.AddRange(own);
            }

            PlanarMap? map = PlanarMap.Fit(pairs, Tolerance);
            return map is null || !pairs.Any(p => p.From.DistanceTo(p.To) > Tolerance) || (!map.IsRigid() && drawn.Axes.Count < 2) ? null : map;
        }

        public static GridAxisSyncResult Apply(GridSystem shared, PlacedGrid placed, IReadOnlyList<AxisObservation> observations, GridLayoutOptions? options = null,
            GridReshapeScope scope = GridReshapeScope.Placement, IReadOnlyList<RestoredAxis>? restored = null)
        {
            if (shared is null)
            {
                throw new ArgumentNullException(nameof(shared));
            }

            if (placed is null)
            {
                throw new ArgumentNullException(nameof(placed));
            }

            options ??= new GridLayoutOptions();
            var result = new GridAxisSyncResult(shared.Clone(), placed.With(shared));
            var byId = new Dictionary<string, AxisObservation>(StringComparer.Ordinal);
            foreach (AxisObservation o in observations ?? Array.Empty<AxisObservation>())
            {
                if (o != null && shared.FindAxis(o.AxisId) != null)
                {
                    byId[o.AxisId] = o;
                }
            }

            GridLayoutResult drawn = result.Placement.Layout(0, options.Tolerances);
            List<string> axisIds = drawn.Axes.Select(a => a.Id).ToList();
            if (axisIds.Count == 0 || (byId.Count == 0 && (restored is null || restored.Count == 0)))
            {
                return result;
            }

            // 1. Xóa mọi trục → bỏ chỗ đặt.
            if (axisIds.All(id => byId.TryGetValue(id, out AxisObservation? o) && o.Erased))
            {
                result.PlacementRemoved = true;
                result.Messages.Add("xóa mọi trục của một chỗ đặt lưới → bỏ chỗ đặt đó (lưới chung giữ nguyên)");
                return result;
            }

            // 2. Mọi trục cùng một phép → cả chỗ đặt. 3. Chép mọi trục cùng một phép → chỗ đặt mới.
            var lines = byId.Values.Where(o => !o.Erased).ToDictionary(o => o.AxisId, o => o.Reading(drawn.Axis(o.AxisId)?.Curve), StringComparer.Ordinal);
            HashSet<AxisCopy> used = StackedCopies(result, byId.Values, drawn);
            CopyWhole(result, placed.With(shared), byId, axisIds, drawn, used);
            bool whole = MoveWhole(result, placed, byId.Values.ToList(), options, scope);

            // 4. Trục vừa xóa nay có lại nét, rồi trục bị xóa.
            BringBack(result, restored, options);
            foreach (GridAxisDef def in shared.Axes.Where(a => byId.TryGetValue(a.Id, out AxisObservation? o) && o.Erased))
            {
                Step(result, GridAxisEdits.Remove(result.System, def.Id, options), Label(def), "xóa " + Label(def));
            }

            // 5. Từng trục theo đúng nét người dùng vừa sửa.
            if (!whole)
            {
                FollowLines(result, shared, byId, lines, options);
            }

            // 6. Bản chép từng trục, đổi tên.
            foreach (GridAxisDef def in shared.Axes)
            {
                if (!byId.TryGetValue(def.Id, out AxisObservation? o) || o.Erased)
                {
                    continue;
                }

                foreach (AxisCopy copy in o.Copies.Where(c => !used.Contains(c)))
                {
                    CopyOne(result, def, copy, drawn.Axis(def.Id), options);
                }

                string? rename = TypedName(def, o, out string? conflict);
                if (conflict != null)
                {
                    result.Errors.Add($"{Label(def)}: {conflict}");
                }
                else if (rename != null)
                {
                    Step(result, GridAxisEdits.Rename(result.System, def.Id, rename, false, options), Label(def), $"đổi tên {Label(def)} → {rename}");
                }
            }

            // 7. Nét vừa sửa mà khác hình lưới tính ra → giữ nét của người dùng.
            GridLayoutResult after = result.Placement.With(result.System).Layout(0, options.Tolerances);
            foreach (KeyValuePair<string, GridAxisLine?> line in lines.Where(l => l.Value != null && l.Value.Changed && byId[l.Key].Line != null))
            {
                if (line.Value!.Now is null || !(after.Axis(line.Key) is LaidOutAxis laid) || !GridAxisLine.Same(laid.Curve, line.Value.Now))
                {
                    result.Kept.Add(line.Key);
                }
            }

            return result;
        }

        private static bool MoveWhole(GridAxisSyncResult result, PlacedGrid placed, IReadOnlyList<AxisObservation> observations, GridLayoutOptions options, GridReshapeScope scope)
        {
            if (!(Whole(placed, observations, options) is PlanarMap map))
            {
                return false;
            }

            result.PlacementMoved = true;
            if (map.IsRigid())
            {
                result.Placement = result.Placement.Transform(map);
                result.Messages.Add("dời / xoay cả lưới (mọi trục) → chỗ đặt lưới mới");
                return true;
            }

            result.Placement = scope == GridReshapeScope.AlreadyShared ? placed.Transform(map, result.System) : result.Placement.Transform(map);
            string what = map.Mirrored ? "lật cả lưới" : $"phóng cả lưới ×{map.Factor:0.###}";
            if (scope == GridReshapeScope.Placement && !placed.Own)
            {
                result.Placement.Own = true;
                result.BecameOwn = true;
                result.Messages.Add(what + " → chỗ này thành lưới riêng, các chỗ khác giữ nguyên");
            }
            else
            {
                result.Messages.Add(what);
            }

            result.System = result.Placement.System.Clone();
            result.SystemChanged = scope != GridReshapeScope.AlreadyShared;
            return true;
        }

        /// <summary>
        /// Bản chép nằm ĐÈ ĐÚNG CHỖ trục gốc (nét trục thừa / COPY không dời) không có ý nghĩa: bỏ, KHÔNG thành chỗ đặt / trục mới (ảnh 23/11: lưới trục 16 lớp chồng nhau — mỗi lần
        /// đồng bộ thấy bộ trục thừa đè chỗ lại sinh thêm một chỗ đặt lưới tại đúng chỗ đó).
        /// </summary>
        private static HashSet<AxisCopy> StackedCopies(GridAxisSyncResult result, IEnumerable<AxisObservation> observations, GridLayoutResult drawn)
        {
            var used = new HashSet<AxisCopy>();
            foreach (AxisObservation o in observations)
            {
                if (!(drawn.Axis(o.AxisId) is LaidOutAxis laid) || o.Reading(laid.Curve)?.Changed == true)
                {
                    continue; // trục gốc đã đi chỗ khác: bản chép nằm ở chỗ cũ không đè lên gì
                }

                foreach (AxisCopy copy in o.Copies)
                {
                    if (!copy.Line(laid.Curve).Changed && used.Add(copy) && copy.Key != 0)
                    {
                        result.Stacked.Add(copy.Key);
                    }
                }
            }

            if (used.Count > 0)
            {
                result.StackedCopiesRemoved = used.Count;
                result.Messages.Add($"bỏ {used.Count} nét trục thừa nằm đè đúng chỗ trục gốc");
            }

            return used;
        }

        private static void CopyWhole(GridAxisSyncResult result, PlacedGrid original, Dictionary<string, AxisObservation> byId, List<string> axisIds, GridLayoutResult drawn,
            HashSet<AxisCopy> used)
        {
            if (axisIds.Count < 2 || axisIds.Any(id => !byId.ContainsKey(id)))
            {
                return; // lưới một trục: chép = thêm trục mới vào lưới
            }

            IReadOnlyList<(Vector2, Vector2)>? Pairs(string id, AxisCopy copy) => copy.Line(drawn.Axis(id)!.Curve).Pairs;
            foreach (AxisCopy head in byId[axisIds[0]].Copies.Where(c => !used.Contains(c)).ToList())
            {
                foreach (PlanarMap map in PlanarMap.Candidates(Pairs(axisIds[0], head) ?? Array.Empty<(Vector2, Vector2)>(), Tolerance))
                {
                    var picks = new Dictionary<string, AxisCopy>(StringComparer.Ordinal) { [axisIds[0]] = head };
                    foreach (string id in axisIds.Skip(1))
                    {
                        AxisCopy? same = byId[id].Copies.FirstOrDefault(c => !used.Contains(c) && Pairs(id, c) is IReadOnlyList<(Vector2, Vector2)> pairs && map.Matches(pairs, Tolerance));
                        if (same is null)
                        {
                            break;
                        }

                        picks[id] = same;
                    }

                    if (picks.Count < axisIds.Count)
                    {
                        continue;
                    }

                    used.UnionWith(picks.Values);
                    PlacedGrid copy = original.Transform(map);
                    copy.Own |= !map.IsRigid(); // bản lật / phóng không còn là lưới chung
                    result.NewPlacements.Add(new GridPlacementCopy(copy, map, picks.Where(p => p.Value.Key != 0).ToDictionary(p => p.Key, p => p.Value.Key, StringComparer.Ordinal)));
                    result.Messages.Add("chép cả lưới (mọi trục) → chỗ đặt lưới mới");
                    break;
                }
            }
        }

        private static void BringBack(GridAxisSyncResult result, IReadOnlyList<RestoredAxis>? restored, GridLayoutOptions options)
        {
            foreach (IGrouping<GridSystem, RestoredAxis> batch in (restored ?? Array.Empty<RestoredAxis>()).GroupBy(r => r.Before))
            {
                var lines = new Dictionary<string, Curve2>(StringComparer.Ordinal);
                foreach (RestoredAxis axis in batch.Where(a => result.System.FindAxis(a.AxisId) is null))
                {
                    lines[axis.AxisId] = result.Placement.ToLocal(axis.Line);
                }

                if (lines.Count == 0)
                {
                    continue;
                }

                string names = string.Join(", ", batch.Select(a => a.Before.FindAxis(a.AxisId)?.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct());
                Step(result, GridLineEdits.Restore(result.System, batch.Key, batch.First().After, lines, options), "trục " + names, "lấy lại trục " + names);
                foreach (RestoredAxis axis in batch.Where(a => a.Key != 0))
                {
                    if (result.System.FindAxis(axis.AxisId) != null && !result.Adopted.ContainsValue(axis.AxisId))
                    {
                        result.Adopted[axis.Key] = axis.AxisId;
                    }
                }
            }
        }

        private static void FollowLines(GridAxisSyncResult result, GridSystem shared, Dictionary<string, AxisObservation> byId, Dictionary<string, GridAxisLine?> lines,
            GridLayoutOptions options)
        {
            GridLayoutResult layout = GridLayout.Compute(result.System, options);
            var targets = new Dictionary<string, Curve2>(StringComparer.Ordinal);
            foreach (GridAxisDef def in shared.Axes)
            {
                if (!lines.TryGetValue(def.Id, out GridAxisLine? line) || line is null || !line.Changed || !(layout.Axis(def.Id) is LaidOutAxis laid))
                {
                    continue;
                }

                if (Target(result, laid, line, byId[def.Id].Hand, out string? why) is Curve2 target)
                {
                    if (!GridAxisLine.Same(laid.Curve, target))
                    {
                        targets[def.Id] = target;
                    }
                }
                else
                {
                    result.Errors.Add($"{Label(def)}: {why} — nét giữ như bạn đặt, số liệu lưới không đổi");
                }
            }

            if (targets.Count == 0)
            {
                return;
            }

            // Cả lượt trước (dời cả dãy không va nhau giữa chừng); vướng một trục thì áp lẻ, chỉ trục vướng ở lại.
            GridTableResult all = GridLineEdits.Place(result.System, targets, options);
            if (all.Ok || targets.Count == 1)
            {
                Step(result, all, Names(shared, targets.Keys), Told(shared, layout, targets));
                return;
            }

            foreach (KeyValuePair<string, Curve2> target in targets)
            {
                var one = new Dictionary<string, Curve2>(StringComparer.Ordinal) { [target.Key] = target.Value };
                Step(result, GridLineEdits.Place(result.System, one, options), Names(shared, one.Keys), Told(shared, layout, one));
            }
        }

        /// <summary>
        /// Nét (toạ độ lưới) mà lưới nhận cho trục: đúng nét người dùng khi còn giữ được quan hệ; nét lệch / gãy → hai đầu chiếu lên phương trục (người dùng chốt 27/11); cả nét xoay lệch
        /// → null (số liệu không đổi).
        /// </summary>
        private static Curve2? Target(GridAxisSyncResult result, LaidOutAxis laid, GridAxisLine line, bool hand, out string? why)
        {
            why = null;
            bool free = laid.Definition.Group is null; // trục lẻ: rời quan hệ thì thành trục cố định đúng nét
            Curve2? now = line.Now is null ? null : result.Placement.ToLocal(line.Now);
            if (now != null && (free || GridLineEdits.Keeps(result.System, laid, now)))
            {
                return now;
            }

            if (hand && line.Map is PlanarMap map && GridAxisLine.Through(result.Placement.ToWorld(laid.Curve), map.Apply) is Curve2 carried)
            {
                // Nét đang giữ hình sửa tay bị dời nguyên hình: trục (thẳng) của nó dời cùng phép đó.
                Curve2 local = result.Placement.ToLocal(carried);
                if (free || GridLineEdits.Keeps(result.System, laid, local))
                {
                    return local;
                }
            }

            if (line.Map != null)
            {
                why = laid.Curve.IsArc ? "cung không còn cùng tâm với nhóm" : "không còn song song với các trục cùng nhóm";
                return null;
            }

            Vector2 start = result.Placement.ToLocal(line.Start), end = result.Placement.ToLocal(line.End);
            Curve2? straight = GridAxisEdits.IsFixed(laid.Definition) && !laid.Curve.IsArc
                ? (start.DistanceTo(end) > Tolerance ? Curve2.Line(start, end) : null)
                : GridLineEdits.Straightened(laid, start, end);
            why = straight is null ? "hai đầu nét trùng nhau" : null;
            return straight;
        }

        private static void CopyOne(GridAxisSyncResult result, GridAxisDef def, AxisCopy copy, LaidOutAxis? original, GridLayoutOptions options)
        {
            string label = "bản chép " + Label(def);
            GridAxisLine? line = original is null ? null : copy.Line(original.Curve);
            Curve2? now = line?.Now ?? (line != null && line.Start.DistanceTo(line.End) > Tolerance ? Curve2.Line(line.Start, line.End) : null);
            if (now is null)
            {
                result.Errors.Add($"{label}: không đọc được hai đầu — để làm nét thường");
                Loosen(result, copy);
                return;
            }

            string? typed = string.IsNullOrWhiteSpace(copy.Name) || string.Equals(copy.Name!.Trim(), def.Name?.Trim(), StringComparison.OrdinalIgnoreCase) ? null : copy.Name.Trim();
            GridTableResult added = GridLineEdits.Copy(result.System, def.Id, result.Placement.ToLocal(now), typed, options);
            Step(result, added, label, "chép " + Label(def) + " → trục mới");
            if (!added.Ok || added.NewRowId is null)
            {
                Loosen(result, copy);
            }
            else if (copy.Key != 0)
            {
                result.Adopted[copy.Key] = added.NewRowId;
            }
        }

        private static void Loosen(GridAxisSyncResult result, AxisCopy copy)
        {
            if (copy.Key != 0)
            {
                result.Loose.Add(copy.Key);
            }
        }

        private static string Label(GridAxisDef def) => "trục " + (def.Name ?? string.Empty).Trim();

        private static string Names(GridSystem system, IEnumerable<string> ids) =>
            "trục " + string.Join(", ", ids.Select(id => (system.FindAxis(id)?.Name ?? string.Empty).Trim()));

        /// <summary>"dời trục 2" / "kéo đầu trục 2" cho dòng lệnh.</summary>
        private static string Told(GridSystem system, GridLayoutResult layout, Dictionary<string, Curve2> targets)
        {
            bool body = targets.Any(t => layout.Axis(t.Key) is LaidOutAxis laid && (laid.Curve.IsArc != t.Value.IsArc || (laid.Curve.IsArc
                ? Math.Abs(laid.Curve.Radius - t.Value.Radius) > Tolerance
                : Math.Abs((t.Value.PointAt(0.5) - laid.CarrierPoint).Cross(laid.CarrierDirection)) > Tolerance)));
            return (body ? "dời " : "kéo đầu ") + Names(system, targets.Keys);
        }

        /// <summary>Tên mới gõ ở bóng: một bóng khác tên hiện tại → tên đó; hai bóng ghi khác nhau → lỗi.</summary>
        private static string? TypedName(GridAxisDef def, AxisObservation o, out string? conflict)
        {
            conflict = null;
            string current = (def.Name ?? string.Empty).Trim();
            var typed = new[] { o.Name, o.EndName }
                .Where(n => n != null)
                .Select(n => n!.Trim())
                .Where(n => !string.Equals(n, current, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (typed.Count > 1)
            {
                conflict = $"hai bóng ghi khác nhau (\"{typed[0]}\" / \"{typed[1]}\") — sửa cho giống nhau";
                return null;
            }

            if (typed.Count == 1 && typed[0].Length == 0)
            {
                conflict = "tên trục không được để trống — tên trục giữ như cũ, gõ lại ở bóng";
                return null;
            }

            return typed.Count == 1 ? typed[0] : null;
        }

        private static void Step(GridAxisSyncResult result, GridTableResult done, string label, string message)
        {
            if (!done.Ok)
            {
                result.Errors.AddRange(done.Errors.Select(e => $"{label}: {e} — nét giữ như bạn đặt, số liệu lưới không đổi"));
                return;
            }

            result.System = done.System;
            result.SystemChanged = true;
            result.Messages.Add(message);
            result.Messages.AddRange(done.Messages);
        }
    }
}
