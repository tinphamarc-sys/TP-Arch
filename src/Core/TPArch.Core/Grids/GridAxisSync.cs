using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Hiện trạng một block trục (ADR-0012) so với lúc tool vẽ: bị xóa, bị dời (phép biến đổi phẳng từ tư thế tool ghi → hiện tại, toạ độ bản vẽ), các
    /// bản COPY, tên đang ghi ở bóng. Lớp AutoCAD đọc vân tay → đưa vào <see cref="GridAxisSync.Apply"/>.
    /// </summary>
    public sealed class AxisObservation
    {
        public AxisObservation(string axisId)
        {
            AxisId = axisId ?? throw new ArgumentNullException(nameof(axisId));
        }

        public string AxisId { get; }

        public bool Erased { get; set; }

        /// <summary>Dời / xoay (null = đứng yên).</summary>
        public Func<Vector2, Vector2>? Moved { get; set; }

        /// <summary>Bị lật (MIRROR) — không nhận.</summary>
        public bool Mirrored { get; set; }

        /// <summary>Các bản COPY: phép biến đổi từ trục gốc → bản sao + tên ghi ở bóng bản sao (null = không đọc).</summary>
        public List<(Func<Vector2, Vector2> Map, string? Name)> Copies { get; } = new List<(Func<Vector2, Vector2> Map, string? Name)>();

        /// <summary>Chữ ở bóng đầu (<see cref="GridAxisObjects.NameTag"/>) / bóng cuối (<see cref="GridAxisObjects.EndNameTag"/>); null = không có bóng đó.</summary>
        public string? Name { get; set; }

        public string? EndName { get; set; }

        /// <summary>
        /// Trục Polyline bị sửa hai đầu (STRETCH, PEDIT, đối tác kéo đỉnh — spec grid-v2 "Trục = Polyline"): đầu đầu / đầu cuối mới (toạ độ bản vẽ). Lưới lấy theo hai đầu này
        /// (chiếu lên phương trục); null = không.
        /// </summary>
        public (Vector2 Start, Vector2 End)? Ends { get; set; }

        /// <summary>Nét giữ hình người sửa tay (gãy khúc / lệch phương) — lớp AutoCAD không vẽ thẳng lại.</summary>
        public bool HandShaped { get; set; }
    }

    /// <summary>Kết quả đọc lại sửa trên các block trục của MỘT chỗ đặt lưới.</summary>
    public sealed class GridAxisSyncResult
    {
        public GridAxisSyncResult(GridSystem system, PlacedGrid placement)
        {
            System = system;
            Placement = placement;
        }

        /// <summary>Lưới chung sau khi áp.</summary>
        public GridSystem System { get; set; }

        /// <summary>Chỗ đặt sau khi áp (đã dời nếu dời cả lưới).</summary>
        public PlacedGrid Placement { get; set; }

        public bool SystemChanged { get; set; }

        public bool PlacementMoved { get; set; }

        /// <summary>Mọi trục của chỗ đặt bị xóa → bỏ chỗ đặt.</summary>
        public bool PlacementRemoved { get; set; }

        /// <summary>Chép cả lưới → chỗ đặt mới.</summary>
        public List<PlacedGrid> NewPlacements { get; } = new List<PlacedGrid>();

        /// <summary>Số bản chép trục nằm đè đúng chỗ trục gốc đã bỏ (không thành chỗ đặt / trục mới — người gọi xóa block của chúng).</summary>
        public int StackedCopiesRemoved { get; set; }

        public List<string> Messages { get; } = new List<string>();

        /// <summary>Sửa lưới không nhận (dữ liệu lưới giữ như cũ, nét người sửa GIỮ NGUYÊN — ADR-0025) — báo dòng lệnh / tab Đối tác.</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>Mã trục có sửa hình / dời lưới không nhận được — dữ liệu lưới giữ như cũ, nét Polyline của trục đó GIỮ ĐÚNG hình người sửa (tool không kéo về — ADR-0025).</summary>
        public HashSet<string> Refused { get; } = new HashSet<string>(StringComparer.Ordinal);

        public bool Changed => SystemChanged || PlacementMoved || PlacementRemoved || NewPlacements.Count > 0 || StackedCopiesRemoved > 0;
    }

    /// <summary>
    /// Đọc lại sửa trên block trục thành sửa LƯỚI CHUNG (ADR-0012): đổi tên ở bóng; MOVE một trục = kéo grip thân (đổi khoảng / bước / bán kính); MOVE mọi trục
    /// cùng phép = dời chỗ đặt; ERASE một trục = xóa trục, mọi trục = bỏ chỗ đặt; COPY một trục = trục phụ song song; COPY mọi trục cùng phép = chỗ đặt mới.
    /// Xoay riêng một trục / lật / dời trục cung → lưới không nhận (báo), nét giữ đúng chỗ người sửa (ADR-0025). Thuần — test <c>GridAxisSyncTests</c>.
    /// </summary>
    public static class GridAxisSync
    {
        /// <summary>Sai số so hai phép biến đổi / "đã đúng chỗ" (mm).</summary>
        public const double Tolerance = 0.5;

        public static GridAxisSyncResult Apply(GridSystem shared, PlacedGrid placed, IReadOnlyList<AxisObservation> observations, GridLayoutOptions? options = null)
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

            List<string> axisIds = result.Placement.Layout(0, options.Tolerances).Axes.Select(a => a.Id).ToList();
            if (axisIds.Count == 0 || byId.Count == 0)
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

            Vector2 probe = result.Placement.Origin;
            var consumedMoves = new HashSet<string>(StringComparer.Ordinal);

            // 2. Dời mọi trục cùng một phép → dời chỗ đặt.
            if (axisIds.All(id => byId.TryGetValue(id, out AxisObservation? o) && o.Moved != null && !o.Erased))
            {
                Func<Vector2, Vector2> first = byId[axisIds[0]].Moved!;
                if (axisIds.All(id => SameMap(byId[id].Moved!, first, probe)))
                {
                    if (axisIds.Any(id => byId[id].Mirrored))
                    {
                        result.Errors.Add("lưới trục không lật được — giữ hình bạn sửa, lưới không đổi");
                    }
                    else
                    {
                        result.Placement = result.Placement.Transform(first);
                        result.PlacementMoved = true;
                        result.Messages.Add("dời / xoay cả lưới (mọi trục) → chỗ đặt lưới mới");
                    }

                    consumedMoves.UnionWith(axisIds);
                }
            }

            // 3. Chép mọi trục cùng một phép → chỗ đặt mới.
            var consumedCopies = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);

            // 3a. Bản chép nằm ĐÈ ĐÚNG CHỖ trục gốc (phép đồng nhất — block trục thừa / COPY không dời) không có ý nghĩa: bỏ, KHÔNG thành chỗ đặt / trục mới
            //     (ảnh 23/11: lưới trục 16 lớp chồng nhau — mỗi lần đồng bộ thấy bộ trục thừa đè chỗ lại sinh thêm một chỗ đặt lưới tại đúng chỗ đó).
            int stacked = 0;
            foreach (KeyValuePair<string, AxisObservation> entry in byId)
            {
                for (int i = 0; i < entry.Value.Copies.Count; i++)
                {
                    if (IsIdentity(entry.Value.Copies[i].Map, probe))
                    {
                        if (!consumedCopies.TryGetValue(entry.Key, out HashSet<int>? used))
                        {
                            consumedCopies[entry.Key] = used = new HashSet<int>();
                        }

                        used.Add(i);
                        stacked++;
                    }
                }
            }

            if (stacked > 0)
            {
                result.StackedCopiesRemoved = stacked;
                result.Messages.Add($"bỏ {stacked} block trục thừa nằm đè đúng chỗ trục gốc");
            }

            if (byId.TryGetValue(axisIds[0], out AxisObservation? head))
            {
                foreach ((Func<Vector2, Vector2> map, _) in head.Copies)
                {
                    if (IsIdentity(map, probe))
                    {
                        continue;
                    }

                    var picks = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (string id in axisIds)
                    {
                        int index = byId.TryGetValue(id, out AxisObservation? o) ? o.Copies.FindIndex(c => SameMap(c.Map, map, probe)) : -1;
                        if (index < 0 || (consumedCopies.TryGetValue(id, out HashSet<int>? used) && used.Contains(index)))
                        {
                            picks = null!;
                            break;
                        }

                        picks[id] = index;
                    }

                    if (picks is null)
                    {
                        continue;
                    }

                    foreach (KeyValuePair<string, int> pick in picks)
                    {
                        if (!consumedCopies.TryGetValue(pick.Key, out HashSet<int>? used))
                        {
                            consumedCopies[pick.Key] = used = new HashSet<int>();
                        }

                        used.Add(pick.Value);
                    }

                    result.NewPlacements.Add(result.Placement.Transform(map));
                    result.Messages.Add("chép cả lưới (mọi trục) → chỗ đặt lưới mới");
                }
            }

            // 4. Từng trục theo thứ tự lưới: xóa → dời → chép → đổi tên.
            foreach (GridAxisDef def in shared.Axes)
            {
                if (!byId.TryGetValue(def.Id, out AxisObservation? o))
                {
                    continue;
                }

                string label = "trục " + (def.Name ?? string.Empty).Trim();
                if (o.Erased)
                {
                    Step(result, GridAxisEdits.Remove(result.System, def.Id, options), label, "xóa " + label);
                    continue;
                }

                if (o.Moved != null && !consumedMoves.Contains(def.Id) && !IsIdentity(o.Moved, probe))
                {
                    if (o.Mirrored)
                    {
                        result.Errors.Add($"{label}: không lật được — giữ hình bạn sửa, lưới không đổi");
                        result.Refused.Add(def.Id);
                    }
                    else if (Target(result, def.Id, o.Moved, options, out Vector2 local, out string? why))
                    {
                        if (!AlreadyAt(result, def.Id, local, options))
                        {
                            Step(result, GridAxisEdits.MoveBody(result.System, def.Id, local, options, chain: false), label, "dời " + label, def.Id);
                        }
                    }
                    else
                    {
                        result.Errors.Add($"{label}: {why} — giữ hình bạn sửa, lưới không đổi");
                        result.Refused.Add(def.Id);
                    }
                }

                if (o.Ends is (Vector2 start, Vector2 end) && o.Moved is null && !consumedMoves.Contains(def.Id))
                {
                    ApplyEnds(result, def.Id, start, end, options, label);
                }

                for (int i = 0; i < o.Copies.Count; i++)
                {
                    if (consumedCopies.TryGetValue(def.Id, out HashSet<int>? used) && used.Contains(i))
                    {
                        continue;
                    }

                    (Func<Vector2, Vector2> map, string? name) = o.Copies[i];
                    if (!Target(result, def.Id, map, options, out Vector2 local, out string? why))
                    {
                        result.Errors.Add($"bản chép {label}: {why} — bỏ bản chép");
                        continue;
                    }

                    GridLayoutResult layout = GridLayout.Compute(result.System, options);
                    double distance = GridAxisEdits.SignedDistance(result.System, layout, def.Id, local);
                    string? typed = string.IsNullOrWhiteSpace(name) || string.Equals(name!.Trim(), def.Name?.Trim(), StringComparison.OrdinalIgnoreCase)
                        ? null
                        : name.Trim();
                    Step(result, GridAxisEdits.AddOffset(result.System, def.Id, distance, typed, options), "bản chép " + label, "chép " + label + " → trục mới");
                }

                string? rename = TypedName(def, o, out string? conflict);
                if (conflict != null)
                {
                    result.Errors.Add($"{label}: {conflict}");
                }
                else if (rename != null)
                {
                    Step(result, GridAxisEdits.Rename(result.System, def.Id, rename, false, options), label, $"đổi tên {label} → {rename}");
                }
            }

            return result;
        }

        /// <summary>
        /// Hai đầu mới của trục Polyline (toạ độ bản vẽ) → sửa lưới: chiếu lên phương trục — lệch ngang (trung bình hai đầu) = dời thân (đổi khoảng / góc / bán kính), dọc
        /// phương = kéo dài / rút ngắn từng đầu. Đầu nào đã đúng chỗ thì bỏ qua.
        /// </summary>
        private static void ApplyEnds(GridAxisSyncResult result, string axisId, Vector2 start, Vector2 end, GridLayoutOptions options, string label)
        {
            Vector2 s = result.Placement.ToLocal(start), e = result.Placement.ToLocal(end);
            LaidOutAxis? laid = GridLayout.Compute(result.System, options).Axis(axisId);
            if (laid is null)
            {
                result.Errors.Add($"{label}: không còn trục này");
                result.Refused.Add(axisId);
                return;
            }

            Curve2 curve = laid.Curve;
            if (!curve.IsArc)
            {
                Vector2 mid = (s + e) / 2;
                Vector2 d = laid.CarrierDirection.Normalized();
                if (Math.Abs((mid - laid.CarrierPoint).Cross(d)) > Tolerance)
                {
                    Step(result, GridAxisEdits.MoveBody(result.System, axisId, mid, options, chain: false), label, "dời " + label, axisId);
                }
            }
            else
            {
                double radius = ((s - curve.Center).Length + (e - curve.Center).Length) / 2;
                if (Math.Abs(radius - curve.Radius) > Tolerance)
                {
                    double angle = curve.StartAngle + (curve.Sweep / 2);
                    Vector2 to = curve.Center + (Angles.Direction(angle) * radius);
                    Step(result, GridAxisEdits.MoveBody(result.System, axisId, to, options, chain: false), label, "dời " + label, axisId);
                }
            }

            foreach ((bool atEnd, Vector2 target) in new[] { (false, s), (true, e) })
            {
                LaidOutAxis? now = GridLayout.Compute(result.System, options).Axis(axisId);
                if (now is null)
                {
                    return;
                }

                Vector2 current = atEnd ? now.Curve.End : now.Curve.Start;
                if (Project(now, target).DistanceTo(current) > Tolerance)
                {
                    Step(result, GridAxisEdits.MoveEnd(result.System, axisId, atEnd, target, options), label, (atEnd ? "kéo đầu cuối " : "kéo đầu ") + label, axisId);
                }
            }
        }

        /// <summary>Hình chiếu của điểm lên đường chứa trục (cung: theo góc).</summary>
        private static Vector2 Project(LaidOutAxis axis, Vector2 point)
        {
            if (axis.Curve.IsArc)
            {
                return axis.Curve.Center + (Angles.Direction((point - axis.Curve.Center).Angle) * axis.Curve.Radius);
            }

            Vector2 d = axis.CarrierDirection.Normalized();
            return axis.CarrierPoint + (d * (point - axis.CarrierPoint).Dot(d));
        }

        /// <summary>Hai phép biến đổi trùng nhau (so ảnh của hai điểm cách 1000 mm).</summary>
        public static bool SameMap(Func<Vector2, Vector2> a, Func<Vector2, Vector2> b, Vector2 at)
        {
            Vector2 x = at + new Vector2(1000, 0);
            return a(at).DistanceTo(b(at)) <= Tolerance && a(x).DistanceTo(b(x)) <= Tolerance;
        }

        private static bool IsIdentity(Func<Vector2, Vector2> map, Vector2 at) => SameMap(map, p => p, at);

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
                conflict = "tên trục không được để trống — trả về như cũ";
                return null;
            }

            return typed.Count == 1 ? typed[0] : null;
        }

        /// <summary>
        /// Điểm đích (toạ độ lưới) cho một trục bị dời / chép bằng <paramref name="map"/>: ảnh điểm giữa thân trục. Trục thẳng phải còn song song; trục cung
        /// không nhận.
        /// </summary>
        private static bool Target(GridAxisSyncResult result, string axisId, Func<Vector2, Vector2> map, GridLayoutOptions options, out Vector2 local,
            out string? why)
        {
            local = Vector2.Zero;
            why = null;
            LaidOutAxis? laid = result.Placement.With(result.System).Layout(0, options.Tolerances).Axis(axisId);
            if (laid is null)
            {
                why = "không còn trục này";
                return false;
            }

            Curve2 body = laid.Core ?? laid.Curve;
            if (body.IsArc)
            {
                why = "trục cung chỉ sửa bằng bảng lưới / grip";
                return false;
            }

            Vector2 before = (body.End - body.Start).Normalized();
            Vector2 after = (map(body.End) - map(body.Start)).Normalized();
            if (Math.Abs(before.Cross(after)) > 1e-4)
            {
                why = "chỉ dời song song (không xoay riêng một trục)";
                return false;
            }

            local = result.Placement.ToLocal(map(body.PointAt(0.5)));
            return true;
        }

        /// <summary>Trục đã nằm đúng đích (vd. bước trước đã dời cả nhóm theo) → bỏ qua.</summary>
        private static bool AlreadyAt(GridAxisSyncResult result, string axisId, Vector2 local, GridLayoutOptions options)
        {
            LaidOutAxis? laid = GridLayout.Compute(result.System, options).Axis(axisId);
            return laid != null && laid.Curve.DistanceTo(local) <= Tolerance
                || (laid != null && !laid.Curve.IsArc && Math.Abs((local - laid.CarrierPoint).Cross(laid.CarrierDirection)) <= Tolerance);
        }

        private static void Step(GridAxisSyncResult result, GridTableResult done, string label, string message, string? axisId = null)
        {
            if (!done.Ok)
            {
                result.Errors.AddRange(done.Errors.Select(e => $"{label}: {e} — giữ hình bạn sửa, lưới không đổi"));
                if (axisId != null)
                {
                    result.Refused.Add(axisId);
                }

                return;
            }

            result.System = done.System;
            result.SystemChanged = true;
            result.Messages.Add(message);
            result.Messages.AddRange(done.Messages);
        }
    }
}
