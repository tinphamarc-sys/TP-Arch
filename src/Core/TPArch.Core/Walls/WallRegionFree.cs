using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// SỬA TƯỜNG TỰ DO (người dùng chốt 02/12: "các đối tượng do tool vẽ ra người dùng có thể điều chỉnh tự do tuỳ ý… tool không được chặn, tự động undo"; spec walls/wall-loose.md
    /// "Sửa tự do"): vùng gộp bị sửa kiểu <see cref="WallRegionApply"/> không hiểu (kéo xiên một góc, thêm / bớt đỉnh, kéo một đoạn mặt, vùng có cửa chia…) → đúng các tường bị sửa
    /// thành TƯỜNG TỰ DO (<see cref="Wall.Outline"/>) theo hình người dùng vẽ, tường không bị sửa giữ nguyên. Tường gấp khúc → tách từng đoạn trước (chỉ đoạn bị sửa đổi). Hình mới
    /// vẫn là chữ nhật (hai mặt song song) → tường chuẩn, kiểu tự tìm / tự tạo. Thuần — test <c>WallRegionFreeTests</c>.
    /// </summary>
    public static class WallRegionFree
    {
        /// <summary>Đỉnh gần nhau dưới mức này (mm) chập làm một khi hợp / trừ đa giác.</summary>
        private const double Snap = 0.1;

        /// <summary>Mảnh nhỏ hơn mức này (mm²) hoặc mỏng hơn 1 mm là răng cưa — bỏ.</summary>
        private const double MinArea = 400;

        /// <param name="walls">Mọi tường cùng không gian + cùng tầng (kể cả ngoài vùng), theo mã — không bị sửa.</param>
        /// <param name="types">Bộ kiểu tường của bản vẽ; kiểu mới (tường chuẩn đổi bề dày) được thêm vào đây.</param>
        /// <param name="compute">Hình tường như tool đang vẽ (đã nối góc, đã cắt cột).</param>
        public static WallRegionApplyResult Convert(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?> current, IReadOnlyDictionary<string, Wall> walls,
            List<WallType> types, Func<Wall, WallShape> compute)
        {
            if (data is null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            if (walls is null)
            {
                throw new ArgumentNullException(nameof(walls));
            }

            try
            {
                List<string> affected = Affected(data, current, walls);
                if (affected.Count == 0)
                {
                    return new WallRegionApplyResult { Unchanged = true };
                }

                return Exploded(data, current, walls, types, compute, affected) ?? ToFree(data, current, walls, types, compute, affected);
            }
            catch (ArgumentException ex)
            {
                return new WallRegionApplyResult { Reason = ex.Message }; // tường dữ liệu hỏng
            }
        }

        /// <summary>Vòng của polyline hiện tại (cung chia dây cung); null → vòng lúc vẽ.</summary>
        internal static List<Vector2> Points(WallRegionLoop drawn, IReadOnlyList<BulgePoint>? current)
        {
            if (current is null)
            {
                return drawn.Points.ToList();
            }

            var points = new List<Vector2>();
            for (int i = 0; i < current.Count; i++)
            {
                BulgePoint a = current[i];
                BulgePoint b = current[(i + 1) % current.Count];
                points.Add(a.Point);
                if (Math.Abs(a.Bulge) > 1e-9)
                {
                    points.AddRange(ArcFit.Densify(a.Point, b.Point, a.Bulge).Skip(1).Where(p => !p.IsEqualTo(b.Point)));
                }
            }

            return Polyline2.RemoveDuplicates(points, true);
        }

        /// <summary>
        /// Mã các tường bị sửa hình: khớp cạnh mới với cạnh cũ (cùng đường thẳng, chồng nhau — dài / ngắn ra vẫn khớp); đoạn cạnh mới không khớp thuộc các tường của những cạnh cũ bị
        /// thay ở đó (không có cạnh bị thay → hai tường kề).
        /// </summary>
        internal static List<string> Affected(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?> current, IReadOnlyDictionary<string, Wall> walls)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            for (int l = 0; l < data.Loops.Count; l++)
            {
                WallRegionLoop old = data.Loops[l].ToLoop();
                IReadOnlyList<BulgePoint>? drawn = current != null && l < current.Count ? current[l] : null;
                if (drawn is null || WallRegionEdits.InterpretDrawn(old, drawn).Unchanged)
                {
                    continue;
                }

                List<Vector2> now = Points(old, drawn);
                int m = now.Count, n = old.Points.Count;
                string WallOf(int edge) => edge < old.Sources.Count ? WallRegionRoles.Parse(old.Sources[edge]).WallId : string.Empty;
                void Add(int edge)
                {
                    if (WallOf(edge) is { Length: > 0 } id && walls.ContainsKey(id))
                    {
                        result.Add(id);
                    }
                }

                int[] match = Enumerable.Range(0, m).Select(k => Match(new Segment2(now[k], now[(k + 1) % m]), old)).ToArray();
                int first = Array.FindIndex(match, i => i >= 0);
                if (first < 0)
                {
                    for (int e = 0; e < n; e++)
                    {
                        Add(e);
                    }

                    continue;
                }

                int p = first;
                for (int step = 1; step <= m; step++)
                {
                    int k = (first + step) % m;
                    if (match[k] < 0)
                    {
                        continue;
                    }

                    int unmatched = ((k - p + m) % m == 0 ? m : (k - p + m) % m) - 1;
                    int from = match[p], to = match[k];
                    if (from == to && (unmatched > 0 || m == 1 || match.Count(x => x >= 0) == 1))
                    {
                        Add(from);
                        if (match.Count(x => x >= 0) == 1)
                        {
                            for (int e = 0; e < n; e++)
                            {
                                Add(e);
                            }
                        }
                    }
                    else if (from != to)
                    {
                        int skipped = 0;
                        for (int e = (from + 1) % n; e != to && skipped <= n; e = (e + 1) % n)
                        {
                            Add(e);
                            skipped++;
                        }

                        if (skipped == 0 && unmatched > 0)
                        {
                            Add(from);
                            Add(to);
                        }
                    }

                    p = k;
                }
            }

            return result.ToList();
        }

        private static int Match(Segment2 edge, WallRegionLoop old)
        {
            if (edge.Length <= WallRegionEdits.Tolerance)
            {
                return -1;
            }

            int best = -1;
            double bestOverlap = Math.Min(1, edge.Length / 2);
            int n = old.Points.Count;
            for (int i = 0; i < n; i++)
            {
                var was = new Segment2(old.Points[i], old.Points[(i + 1) % n]);
                if (was.Length <= WallRegionEdits.Tolerance || was.Direction.Dot(edge.Direction) < 0.99 || Math.Abs(was.Direction.Cross(edge.Start - was.Start)) > WallRegionEdits.Tolerance
                    || Math.Abs(was.Direction.Cross(edge.End - was.Start)) > WallRegionEdits.Tolerance)
                {
                    continue;
                }

                double a = (edge.Start - was.Start).Dot(was.Direction), b = (edge.End - was.Start).Dot(was.Direction);
                double overlap = Math.Min(was.Length, b) - Math.Max(0, a);
                if (overlap > bestOverlap)
                {
                    bestOverlap = overlap;
                    best = i;
                }
            }

            return best;
        }

        // ---------- Tường gấp khúc: tách từng đoạn rồi đọc lại ----------

        private static WallRegionApplyResult? Exploded(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?> current, IReadOnlyDictionary<string, Wall> walls,
            List<WallType> types, Func<Wall, WallShape> compute, List<string> affected)
        {
            List<string> bent = affected.Where(id => !walls[id].IsFree && (walls[id].Closed || walls[id].Path.Count > 2)).ToList();
            if (bent.Count == 0)
            {
                return null;
            }

            var all = walls.ToDictionary(w => w.Key, w => WallStorage.Clone(w.Value), StringComparer.Ordinal);
            var added = new List<string>();
            var notes = new List<string>();
            foreach (string id in bent)
            {
                WallSplitResult split = WallSplit.Explode(all[id]);
                if (!split.Ok)
                {
                    return null;
                }

                for (int k = 0; k < split.Pieces.Count; k++)
                {
                    Wall piece = split.Pieces[k];
                    all[piece.Id] = piece;
                    if (k != split.KeepIndex)
                    {
                        added.Add(piece.Id);
                    }
                }

                notes.AddRange(split.Notes);
            }

            Rejoin(all.Values.ToList());
            if (!Redrawn(data, all, compute, out WallRegionData? fresh, out HashSet<string> elsewhere))
            {
                return null; // nối góc khác hình đang vẽ (cột / tường khác xen vào) → đổi cả tường
            }

            WallRegionApplyResult result = WallRegionApply.Apply(fresh!, current, all, types, elsewhere, types);
            if (result.Unknown)
            {
                List<string> again = Affected(fresh!, current, all);
                result = again.Count == 0 ? result : ToFree(fresh!, current, all, types, compute, again);
            }

            if (result.Unknown)
            {
                return result;
            }

            // Mọi đoạn tách ra đều phải ghi (kể cả đoạn không bị sửa).
            foreach (string id in bent.Where(id => !result.Updated.ContainsKey(id) && !result.Removed.Contains(id)))
            {
                result.Updated[id] = all[id];
            }

            foreach (string id in added)
            {
                if (result.Updated.TryGetValue(id, out Wall? piece))
                {
                    result.Updated.Remove(id);
                    result.Added.Add(piece);
                }
                else if (!result.Removed.Remove(id))
                {
                    result.Added.Add(all[id]);
                }
            }

            result.Unchanged = false;
            result.Notes.AddRange(notes);
            return result;
        }

        /// <summary>Vùng dựng lại từ <paramref name="walls"/> đúng hình vùng cũ → dữ liệu vùng với nguồn cạnh mới (đỉnh xếp theo thứ tự cũ).</summary>
        private static bool Redrawn(WallRegionData data, IReadOnlyDictionary<string, Wall> walls, Func<Wall, WallShape> compute, out WallRegionData? fresh, out HashSet<string> elsewhere)
        {
            fresh = null;
            elsewhere = new HashSet<string>(StringComparer.Ordinal);
            List<WallRegion> regions = WallRegions.Build(walls.Values.Where(w => WallRegions.KeyOf(w) == data.Key).Select(w => WallRegions.PieceOf(w, compute(w))));
            List<WallRegionLoop> old = data.Loops.Select(l => l.ToLoop()).ToList();
            WallRegion? hit = null;
            List<WallRegionLoop>? ordered = null;
            foreach (WallRegion region in regions)
            {
                ordered = Align(old, region.Loops);
                if (ordered != null)
                {
                    hit = region;
                    break;
                }
            }

            if (hit is null || ordered is null)
            {
                return false;
            }

            fresh = WallRegionData.From(new WallRegion(data.Key, ordered), data.LevelId);
            foreach (string id in regions.Where(r => !ReferenceEquals(r, hit)).SelectMany(r => r.WallIds))
            {
                elsewhere.Add(id);
            }

            return true;
        }

        /// <summary>
        /// Nguồn mới cho từng cạnh vòng cũ: cạnh của vùng dựng lại nằm trên cạnh cũ (đoạn dài nhất quyết định — đầu tường chập trên mặt tường kia ở góc chỉ là đoạn ngắn). Cạnh cũ không
        /// được phủ trọn / hai vùng khác diện tích → null.
        /// </summary>
        private static List<WallRegionLoop>? Align(List<WallRegionLoop> old, List<WallRegionLoop> candidates)
        {
            double Area(List<WallRegionLoop> loops) => loops.Sum(l => (l.IsHole ? -1 : 1) * Math.Abs(Polyline2.SignedArea(l.Points)));
            if (Math.Abs(Area(old) - Area(candidates)) > Math.Max(MinArea, Area(old) * 1e-4))
            {
                return null;
            }

            var result = new List<WallRegionLoop>();
            foreach (WallRegionLoop loop in old)
            {
                int n = loop.Points.Count;
                var sources = new List<string>(n);
                for (int i = 0; i < n; i++)
                {
                    var edge = new Segment2(loop.Points[i], loop.Points[(i + 1) % n]);
                    double covered = 0, best = 0;
                    string source = string.Empty;
                    foreach (WallRegionLoop candidate in candidates)
                    {
                        for (int k = 0; k < candidate.Points.Count; k++)
                        {
                            var other = new Segment2(candidate.Points[k], candidate.Points[(k + 1) % candidate.Points.Count]);
                            if (edge.Length <= Tolerance.Length || other.Length <= Tolerance.Length || edge.Direction.Dot(other.Direction) < 0.99
                                || Math.Abs(edge.Direction.Cross(other.Start - edge.Start)) > WallRegionEdits.Tolerance
                                || Math.Abs(edge.Direction.Cross(other.End - edge.Start)) > WallRegionEdits.Tolerance)
                            {
                                continue;
                            }

                            double overlap = Math.Min(edge.Length, (other.End - edge.Start).Dot(edge.Direction)) - Math.Max(0, (other.Start - edge.Start).Dot(edge.Direction));
                            if (overlap <= 0)
                            {
                                continue;
                            }

                            covered += overlap;
                            if (overlap > best)
                            {
                                best = overlap;
                                source = candidate.Sources[k];
                            }
                        }
                    }

                    if (covered < edge.Length - 1)
                    {
                        return null;
                    }

                    sources.Add(source);
                }

                result.Add(new WallRegionLoop(loop.Points.ToList(), sources, loop.IsHole));
            }

            return result;
        }

        private static void Rejoin(IReadOnlyList<Wall> walls)
        {
            WallJoinResult joins = WallJoiner.Compute(walls);
            foreach (Wall wall in walls)
            {
                wall.Joins = joins.Joins.TryGetValue(wall.Id, out WallJoins? found) ? found : new WallJoins();
            }
        }

        // ---------- Hình bất kỳ → tường tự do ----------

        private static WallRegionApplyResult ToFree(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?> current, IReadOnlyDictionary<string, Wall> walls,
            List<WallType> types, Func<Wall, WallShape> compute, List<string> affected)
        {
            var result = new WallRegionApplyResult();
            string failed = "Hình mới của vùng tường tự cắt / hở — chưa đọc được.";
            var oldRegion = new List<SourcedLoop>();
            var newRegion = new List<SourcedLoop>();
            for (int l = 0; l < data.Loops.Count; l++)
            {
                WallRegionLoop loop = data.Loops[l].ToLoop();
                oldRegion.Add(Loop(loop.Points, outer: !loop.IsHole));
                List<Vector2> now = Points(loop, current != null && l < current.Count ? current[l] : null);
                if (now.Count < 3)
                {
                    result.Reason = failed;
                    return result;
                }

                newRegion.Add(Loop(now, outer: !loop.IsHole));
            }

            // Hình tường sau khi các tường bị sửa không còn nối góc với chúng.
            var after = walls.ToDictionary(w => w.Key, w => WallStorage.Clone(w.Value), StringComparer.Ordinal);
            foreach (string id in affected)
            {
                after[id].NoJoin = true;
            }

            Rejoin(after.Values.ToList());

            // Phần của tường KHÔNG bị sửa (thuộc nó cả trước lẫn sau khi bỏ nối) không chuyển cho tường bị sửa.
            var keep = new List<SourcedLoop>();
            foreach (string id in data.WallIds.Where(id => !affected.Contains(id) && walls.ContainsKey(id)))
            {
                List<SourcedLoop> before = Body(compute(walls[id]));
                List<SourcedLoop> later = Body(compute(after[id]));
                if (!Difference(before, later, out List<SourcedLoop> only) || !Difference(before, only, out List<SourcedLoop> both))
                {
                    result.Reason = failed;
                    return result;
                }

                keep.AddRange(both);
            }

            if (!Regions(newRegion, keep, out List<SourcedRegion> freed))
            {
                result.Reason = failed;
                return result;
            }

            var bodies = affected.ToDictionary(id => id, id => Body(compute(walls[id])), StringComparer.Ordinal);

            // Cả vùng bị dời / xoay mà tường còn mảnh ở vùng khác: so phần hình với thân tường đã dời theo.
            WallRegionEdit outer = current != null && current.Count > 0 && current[0] != null ? WallRegionEdits.InterpretDrawn(data.Loops[0].ToLoop(), current[0]!) : new WallRegionEdit();
            Dictionary<string, List<SourcedLoop>> where = outer.Moved
                ? bodies.ToDictionary(b => b.Key, b => b.Value.Select(l => Loop(l.Points.Select(outer.Map).ToList(), l.SignedArea >= 0)).ToList(), StringComparer.Ordinal)
                : bodies;
            Dictionary<string, List<SourcedLoop>> territory = Share(freed, where);
            foreach (string id in affected)
            {
                Wall wall = walls[id];
                var parts = new List<SourcedLoop>(territory.TryGetValue(id, out List<SourcedLoop>? own) ? own : new List<SourcedLoop>());

                // Phần thân tường nằm ngoài vùng bị sửa (cửa / cột chia tường thành nhiều vùng) + chỗ cửa.
                List<SourcedLoop> whole = wall.IsFree ? new List<SourcedLoop> { Loop(WallFree.Points(wall), true) } : bodies[id];
                if (!Difference(whole, oldRegion, out List<SourcedLoop> rest))
                {
                    result.Reason = failed;
                    return result;
                }

                parts.AddRange(rest);
                if (!wall.IsFree)
                {
                    parts.AddRange(Doorways(wall)); // tường tự do: đường bao đã gồm chỗ cửa
                }

                if (!Assemble(wall, parts, types, result, failed))
                {
                    return result;
                }
            }

            result.Unchanged = result.Updated.Count + result.Added.Count + result.Removed.Count == 0;
            return result;
        }

        /// <summary>
        /// Vùng gộp bị XÓA (người dùng 02/12 — không tự vẽ lại thứ người dùng đã xóa): tường của vùng mất phần thân đó; còn mảnh khác (bên kia cửa / cột) → giữ mảnh còn lại; hết thân →
        /// xóa tường. Cửa nằm ở phần thân đã xóa mất theo.
        /// </summary>
        public static WallRegionApplyResult Erase(IReadOnlyList<WallRegion> erased, IReadOnlyDictionary<string, Wall> walls, List<WallType> types, Func<Wall, WallShape> compute)
        {
            var result = new WallRegionApplyResult();
            List<SourcedLoop> gone = (erased ?? Array.Empty<WallRegion>()).SelectMany(r => r.Loops).Select(l => Loop(l.Points, !l.IsHole)).ToList();
            foreach (string id in (erased ?? Array.Empty<WallRegion>()).SelectMany(r => r.WallIds).Distinct(StringComparer.Ordinal).Where(id => walls != null && walls.ContainsKey(id)))
            {
                Wall wall = walls![id];
                if (!Difference(Body(compute(wall)), gone, out List<SourcedLoop> rest))
                {
                    result.Reason = "Không trừ được phần tường đã xóa.";
                    return result;
                }

                if (rest.Count == 0)
                {
                    result.Removed.Add(id);
                    continue;
                }

                rest.AddRange(Doorways(wall).Where(d => Touches(d, rest)));
                if (!Assemble(wall, rest, types, result, "Không dựng được phần tường còn lại."))
                {
                    return result;
                }
            }

            result.Unchanged = result.Updated.Count + result.Removed.Count == 0;
            return result;
        }

        /// <summary>
        /// Bản chép (COPY / MIRROR / ARRAY…) của một vùng gộp → tường mới. <paramref name="complete"/> = các tường mà MỌI vùng của nó đều được chép cùng phép dời → chép nguyên tường
        /// (kèm cửa); tường khác → chỉ phần thân nằm trong vùng.
        /// </summary>
        public static WallRegionApplyResult Copy(WallRegion region, Func<Vector2, Vector2> map, bool mirrored, IReadOnlyCollection<string> complete, ICollection<string> done,
            IReadOnlyDictionary<string, Wall> walls, List<WallType> types, Func<Wall, WallShape> compute)
        {
            var result = new WallRegionApplyResult();
            foreach (string id in region.WallIds.Where(id => walls.ContainsKey(id)))
            {
                Wall copy = WallStorage.Clone(walls[id]);
                if (!complete.Contains(id))
                {
                    // Phần thân trong vùng = thân − (thân − vùng).
                    List<SourcedLoop> body = Body(compute(walls[id]));
                    if (!Difference(body, region.Loops.Select(l => Loop(l.Points, !l.IsHole)).ToList(), out List<SourcedLoop> outside)
                        || !Difference(body, outside, out List<SourcedLoop> inside) || inside.Count == 0)
                    {
                        continue;
                    }

                    copy.Openings.Clear();
                    var part = new WallRegionApplyResult();
                    if (!Assemble(copy, inside, types, part, "Không dựng được bản chép.") || part.Updated.Count == 0)
                    {
                        continue;
                    }

                    copy = part.Updated.Values.First();
                    result.TypesChanged |= part.TypesChanged;
                }
                else if (!Once(done, id))
                {
                    continue; // tường đã chép ở vùng khác của cùng bản chép
                }

                WallTransform.Apply(copy, map, mirrored);
                WallObjects.MakeCopy(copy);
                copy.Joins = new WallJoins();
                copy.Host = null;
                result.Added.Add(copy);
            }

            return result;
        }

        private static bool Once(ICollection<string> done, string id)
        {
            if (done.Contains(id))
            {
                return false;
            }

            done.Add(id);
            return true;
        }

        private static bool Touches(SourcedLoop doorway, List<SourcedLoop> rest) =>
            doorway.Points.Any(p => rest.Any(l => Polyline2.Segments(l.Points, true).Any(s => s.DistanceTo(p) <= 1)));

        /// <summary>Ghép các mảnh thân thành tường: mảnh lớn nhất giữ mã tường, mảnh rời → tường mới; chữ nhật → tường chuẩn, còn lại tường tự do. false = <see cref="WallRegionApplyResult.Reason"/>.</summary>
        private static bool Assemble(Wall wall, List<SourcedLoop> parts, List<WallType> types, WallRegionApplyResult result, string failed)
        {
            if (parts.Count == 0)
            {
                result.Removed.Add(wall.Id);
                result.Notes.Add($"tường {wall.Name}: hình đã gộp vào tường bên cạnh");
                return true;
            }

            if (!PolygonBoolean.TryUnion(parts, out List<SourcedRegion> joined, Snap))
            {
                result.Reason = failed;
                return false;
            }

            List<List<Vector2>> outlines = joined.Where(Real).SelectMany(r => Simple(r, 0)).OrderByDescending(o => Math.Abs(Polyline2.SignedArea(o))).ToList();
            if (outlines.Count == 0)
            {
                result.Removed.Add(wall.Id);
                return true;
            }

            WallPathFrame frame = WallGripRules.FrameOf(wall);
            for (int i = 0; i < outlines.Count; i++)
            {
                Wall copy = WallStorage.Clone(wall);
                if (i > 0)
                {
                    List<string> doors = copy.Openings.Select(o => o.Id).ToList();
                    WallObjects.MakeCopy(copy);
                    for (int o = 0; o < doors.Count; o++)
                    {
                        copy.Openings[o].Id = doors[o]; // cửa CHUYỂN sang mảnh này (mảnh chính bỏ nó) — vẫn là cửa cũ, giữ mã ô cửa như lệnh tách tường
                    }
                }

                for (int o = copy.Openings.Count - 1; o >= 0; o--)
                {
                    // Cửa ở mảnh nào theo mảnh đó (mảnh chính giữ cửa không thuộc mảnh nào khác).
                    Vector2? center = WallGripRules.PointAtStation(frame, copy.Openings[o].Station, wall.CenterOffset);
                    bool here = center.HasValue && WallRegions.Contains(outlines[i], center.Value);
                    bool other = center.HasValue && outlines.Where((_, j) => j != i).Any(x => WallRegions.Contains(x, center.Value));
                    if (i == 0 ? (other && !here) : !here)
                    {
                        copy.Openings.RemoveAt(o);
                    }
                }

                if (!Standardize(copy, outlines[i], types, result))
                {
                    WallFree.Reshape(copy, outlines[i]);
                }

                IReadOnlyList<string> errors = WallValidator.Validate(copy);
                if (errors.Count > 0)
                {
                    result.Updated.Clear();
                    result.Added.Clear();
                    result.Removed.Clear();
                    result.Notes.Clear();
                    result.Reason = $"Tường {copy.Name}: {errors[0]}";
                    return false;
                }

                if (i == 0)
                {
                    result.Updated[wall.Id] = copy;
                }
                else
                {
                    result.Added.Add(copy);
                }
            }

            return true;
        }

        /// <summary>Hình mới là chữ nhật (hai mặt song song, hai đầu vuông) → tường CHUẨN: trục giữa cùng chiều cũ, bề dày đúng hình, kiểu tự tìm / tự tạo. Cửa giữ chỗ.</summary>
        internal static bool Standardize(Wall wall, IReadOnlyList<Vector2> outline, List<WallType>? types, WallRegionApplyResult result)
        {
            List<Vector2> clean = WallFree.Clean(outline, WallFree.EditTolerance);
            if (clean.Count != 4 || wall.Path.Count < 2 || wall.Path.Any(v => Math.Abs(v.Bulge) > 1e-9))
            {
                return false;
            }

            for (int i = 0; i < 4; i++)
            {
                Vector2 u = (clean[(i + 1) % 4] - clean[i]).Normalized();
                Vector2 v = (clean[(i + 2) % 4] - clean[(i + 1) % 4]).Normalized();
                if (Math.Abs(u.Dot(v)) > WallRegionEdits.AngleTolerance)
                {
                    return false;
                }
            }

            var first = new Vector2(wall.Path[0].X, wall.Path[0].Y);
            var last = new Vector2(wall.Path[wall.Path.Count - 1].X, wall.Path[wall.Path.Count - 1].Y);
            Vector2 old = last - first;
            if (wall.Closed || old.Length <= Tolerance.Length || (wall.Path.Count > 2 && !wall.IsFree))
            {
                return false;
            }

            Vector2 side0 = clean[1] - clean[0], side1 = clean[2] - clean[1];
            bool along0 = Math.Abs(side0.Normalized().Dot(old.Normalized())) >= Math.Abs(side1.Normalized().Dot(old.Normalized()));
            Vector2 a = along0 ? (clean[0] + clean[3]) / 2 : (clean[0] + clean[1]) / 2;
            Vector2 b = along0 ? (clean[1] + clean[2]) / 2 : (clean[2] + clean[3]) / 2;
            double thickness = (along0 ? side1 : side0).Length;
            if ((b - a).Dot(old) < 0)
            {
                (a, b) = (b, a);
            }

            Vector2 dir = (b - a).Normalized();
            var moved = new List<double>();
            WallPathFrame frame = WallGripRules.FrameOf(wall);
            foreach (WallOpening opening in wall.Openings)
            {
                Vector2? at = WallGripRules.PointAtStation(frame, opening.Station, wall.CenterOffset);
                if (!at.HasValue || Math.Abs(dir.Cross(old.Normalized())) > WallRegionEdits.AngleTolerance)
                {
                    return false; // tường có cửa đã xoay khỏi hướng cũ — giữ tường tự do (cửa đứng yên)
                }

                moved.Add((at.Value - a).Dot(dir));
            }

            for (int i = 0; i < moved.Count; i++)
            {
                wall.Openings[i].Station = moved[i];
            }

            bool thicker = Math.Abs(thickness - wall.Thickness) > WallRegionEdits.Tolerance || string.IsNullOrEmpty(wall.TypeId);
            bool wasFree = wall.IsFree;
            wall.Outline = null;
            wall.Closed = false;
            wall.Path = new List<WallVertex> { new WallVertex(a.X, a.Y), new WallVertex(b.X, b.Y) };
            wall.Justification = WallJustification.Center;
            wall.AxisOffset = 0;
            wall.CornerFills = null;
            wall.Joins = new WallJoins();
            wall.Host = null;
            wall.NoJoin = wasFree ? false : wall.NoJoin;
            if (Math.Abs(thickness - wall.Thickness) > WallRegionEdits.Tolerance)
            {
                wall.Thickness = Math.Round(thickness, 1);
            }

            if (thicker)
            {
                WallRegionApply.TakeType(wall, types, types, result);
            }

            return true;
        }

        /// <summary>Chia phần hình được sửa cho các tường bị sửa: một tường → hết; nhiều tường → cắt theo đường ranh cũ giữa chúng, mảnh thuộc tường nó chồng nhiều nhất.</summary>
        private static Dictionary<string, List<SourcedLoop>> Share(List<SourcedRegion> regions, Dictionary<string, List<SourcedLoop>> bodies)
        {
            var result = bodies.Keys.ToDictionary(id => id, id => new List<SourcedLoop>(), StringComparer.Ordinal);
            List<SourcedRegion> real = regions.Where(Real).ToList();
            if (bodies.Count == 1)
            {
                result[bodies.Keys.First()].AddRange(real.SelectMany(Loops));
                return result;
            }

            foreach (SourcedRegion region in real)
            {
                var pieces = new List<SourcedRegion> { region };
                string[] ids = bodies.Keys.ToArray();
                for (int i = 0; i < ids.Length; i++)
                {
                    for (int j = i + 1; j < ids.Length; j++)
                    {
                        if (Seam(bodies[ids[i]], bodies[ids[j]]) is Segment2 seam)
                        {
                            pieces = pieces.SelectMany(p => Split(p, seam, bodies[ids[i]], bodies[ids[j]])).ToList();
                        }
                    }
                }

                foreach (SourcedRegion piece in pieces.Where(Real))
                {
                    string owner = ids.OrderByDescending(id => Overlap(piece, bodies[id])).First();
                    result[owner].AddRange(Loops(piece));
                }
            }

            return result;
        }

        /// <summary>Đoạn ranh dài nhất giữa hai thân tường (cạnh trùng ngược chiều).</summary>
        private static Segment2? Seam(List<SourcedLoop> a, List<SourcedLoop> b)
        {
            Segment2? best = null;
            double length = 1;
            foreach (Segment2 s in a.SelectMany(l => Polyline2.Segments(l.Points, true)))
            {
                foreach (Segment2 t in b.SelectMany(l => Polyline2.Segments(l.Points, true)))
                {
                    if (s.Length <= 1 || t.Length <= 1 || Math.Abs(s.Direction.Cross(t.Direction)) > 1e-3 || Math.Abs(s.Direction.Cross(t.Start - s.Start)) > 1)
                    {
                        continue;
                    }

                    double p = (t.Start - s.Start).Dot(s.Direction), q = (t.End - s.Start).Dot(s.Direction);
                    double overlap = Math.Min(s.Length, Math.Max(p, q)) - Math.Max(0, Math.Min(p, q));
                    if (overlap > length)
                    {
                        length = overlap;
                        best = s;
                    }
                }
            }

            return best;
        }

        /// <summary>Cắt <paramref name="piece"/> dọc đường thẳng của ranh; chỉ cắt khi mảnh chạm cả hai thân tường.</summary>
        private static IEnumerable<SourcedRegion> Split(SourcedRegion piece, Segment2 seam, List<SourcedLoop> a, List<SourcedLoop> b)
        {
            if (Overlap(piece, a) < MinArea || Overlap(piece, b) < MinArea)
            {
                return new[] { piece };
            }

            return Halves(piece, seam.Start, seam.Direction) ?? new List<SourcedRegion> { piece };
        }

        private static List<SourcedRegion>? Halves(SourcedRegion piece, Vector2 at, Vector2 direction)
        {
            double reach = piece.Outer.Points.Max(p => p.DistanceTo(at)) + 1000;
            Vector2 n = direction.PerpendicularLeft();
            List<SourcedLoop> Quad(double side) => new List<SourcedLoop>
            {
                Loop(new List<Vector2>
                {
                    at - (direction * reach), at + (direction * reach), at + (direction * reach) + (n * reach * side), at - (direction * reach) + (n * reach * side),
                }, true),
            };
            var result = new List<SourcedRegion>();
            foreach (double side in new[] { 1.0, -1.0 })
            {
                if (!Regions(Loops(piece).ToList(), Quad(side), out List<SourcedRegion> half))
                {
                    return null;
                }

                result.AddRange(half);
            }

            return result;
        }

        /// <summary>Đường bao đơn (không lỗ) của một mảnh — mảnh có lỗ cắt đôi qua giữa lỗ.</summary>
        private static IEnumerable<List<Vector2>> Simple(SourcedRegion region, int depth)
        {
            List<SourcedLoop> holes = region.Holes.Where(h => Math.Abs(h.SignedArea) > MinArea).ToList();
            if (holes.Count == 0 || depth > 8)
            {
                return new[] { region.Outer.Points };
            }

            Vector2 center = Polyline2.Centroid(holes[0].Points);
            double width = region.Outer.Points.Max(p => p.X) - region.Outer.Points.Min(p => p.X);
            double height = region.Outer.Points.Max(p => p.Y) - region.Outer.Points.Min(p => p.Y);
            List<SourcedRegion>? halves = Halves(region, center, width >= height ? new Vector2(0, 1) : new Vector2(1, 0));
            return halves is null ? new[] { region.Outer.Points } : halves.Where(Real).SelectMany(h => Simple(h, depth + 1));
        }

        /// <summary>Chỗ cửa trên thân tường (đúng bề dày) — nối hai mảnh thân hai bên cửa thành một đường bao.</summary>
        private static IEnumerable<SourcedLoop> Doorways(Wall wall)
        {
            if (wall.Openings.Count == 0)
            {
                yield break;
            }

            var layout = new WallLayout(wall);
            foreach (WallOpening opening in wall.Openings)
            {
                if (layout.Frame.Locate(opening.Station, out int segment, out double center))
                {
                    double half = (opening.Width / 2) + layout.JambCoat(opening) + Snap;
                    yield return Loop(new List<Vector2>
                    {
                        layout.Frame.PointAt(segment, center - half, layout.RightFace), layout.Frame.PointAt(segment, center + half, layout.RightFace),
                        layout.Frame.PointAt(segment, center + half, layout.LeftFace), layout.Frame.PointAt(segment, center - half, layout.LeftFace),
                    }, true);
                }
            }
        }

        private static bool Real(SourcedRegion region)
        {
            double area = region.Area;
            double perimeter = Polyline2.Length(region.Outer.Points, true);
            return area > MinArea && perimeter > 0 && area / perimeter > 0.5;
        }

        private static double Overlap(SourcedRegion region, List<SourcedLoop> body) =>
            Regions(Loops(region).ToList(), body, out List<SourcedRegion> rest) ? Math.Max(0, region.Area - rest.Sum(r => r.Area)) : 0;

        internal static List<SourcedLoop> Body(WallShape shape)
        {
            var loops = new List<SourcedLoop>();
            foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in shape.HatchRegions)
            {
                for (int r = 0; r < region.Count; r++)
                {
                    loops.Add(Loop(region[r], r == 0));
                }
            }

            return loops;
        }

        private static IEnumerable<SourcedLoop> Loops(SourcedRegion region) => new[] { region.Outer }.Concat(region.Holes);

        private static SourcedLoop Loop(IReadOnlyList<Vector2> points, bool outer) =>
            PolygonBoolean.Oriented(new SourcedLoop(Polyline2.RemoveDuplicates(points, true)), outer);

        private static bool Regions(List<SourcedLoop> subject, List<SourcedLoop> cutters, out List<SourcedRegion> result)
        {
            result = new List<SourcedRegion>();
            return subject.Count == 0 || PolygonBoolean.TryDifference(subject, cutters, out result, Snap);
        }

        private static bool Difference(List<SourcedLoop> subject, List<SourcedLoop> cutters, out List<SourcedLoop> result)
        {
            bool ok = Regions(subject, cutters, out List<SourcedRegion> regions);
            result = regions.Where(Real).SelectMany(Loops).ToList();
            return ok;
        }
    }
}
