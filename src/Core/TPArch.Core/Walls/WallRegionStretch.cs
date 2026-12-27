using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một vùng gộp của tầng: dữ liệu lúc tool vẽ + polyline hiện tại từng vòng (null = lệnh vừa rồi không đụng vùng này).</summary>
    public sealed class WallRegionNow
    {
        public WallRegionNow(WallRegionData data, IReadOnlyList<IReadOnlyList<BulgePoint>?>? current = null)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            Current = current;
        }

        public WallRegionData Data { get; }

        public IReadOnlyList<IReadOnlyList<BulgePoint>?>? Current { get; }
    }

    /// <summary>Kết quả đọc kéo giãn của một tầng.</summary>
    public sealed class WallRegionStretchResult
    {
        /// <summary>Tường đã đổi (bản sao), theo mã tường.</summary>
        public Dictionary<string, Wall> Updated { get; } = new Dictionary<string, Wall>(StringComparer.Ordinal);

        /// <summary>Vùng bị sửa đã đọc xong; vùng không có ở đây để cách đọc khác lo.</summary>
        public List<WallRegionNow> Read { get; } = new List<WallRegionNow>();
    }

    /// <summary>
    /// KÉO GIÃN tường (STRETCH nửa phòng, kéo grip một góc, dời cụm cửa dọc tường — AGENTS 37, 25/12): góc tường nào bị kéo thì đỉnh đường vẽ ở góc đó đi theo đúng khoảng kéo, cửa đi
    /// theo hai má của nó / theo block cửa người dùng vừa dời, kéo riêng một má → cửa rộng / hẹp theo. Đoán xong thì KIỂM: dựng lại vùng gộp của cụm tường dính nhau, phải trùng hình người dùng vẽ mới nhận — không trùng → để
    /// <see cref="WallRegionApply"/> (kéo mặt = đổi bề dày) rồi <see cref="WallRegionFree"/> (hình bất kỳ) đọc. Nhờ vậy tường kín vẫn là một tường kín, tường nối góc vẫn nối góc, không bị
    /// xé thành từng đoạn. Thuần — test <c>WallRegionStretchTests</c>.
    /// </summary>
    public static class WallRegionStretch
    {
        /// <summary>Hình dựng lại lệch hình người dùng vẽ quá mức này (mm) → không nhận.</summary>
        private const double Match = WallRegionEdits.Tolerance * 2;

        /// <param name="regions">Mọi vùng LÕI của tầng: vùng bị sửa có <see cref="WallRegionNow.Current"/>, vùng khác để null.</param>
        /// <param name="walls">Mọi tường của tầng theo mã — không bị sửa (kết quả là bản sao).</param>
        /// <param name="compute">Hình một tường như tool đang vẽ (đã nối góc, đã cắt cột / tường tự do); tham số sau = mọi tường của tầng lúc đó.</param>
        /// <param name="doors">Block cửa người dùng vừa dời trong cùng lệnh: mã ô cửa → khoảng dời.</param>
        public static WallRegionStretchResult Apply(IReadOnlyList<WallRegionNow> regions, IReadOnlyDictionary<string, Wall> walls,
            Func<Wall, IReadOnlyCollection<Wall>, WallShape> compute, IReadOnlyDictionary<string, Vector2>? doors = null)
        {
            if (regions is null)
            {
                throw new ArgumentNullException(nameof(regions));
            }

            if (walls is null)
            {
                throw new ArgumentNullException(nameof(walls));
            }

            if (compute is null)
            {
                throw new ArgumentNullException(nameof(compute));
            }

            var result = new WallRegionStretchResult();
            foreach ((List<WallRegionNow> group, List<string> ids) in Clusters(regions, walls))
            {
                List<WallRegionNow> edited = group.Where(r => r.Current != null).ToList();
                if (edited.Count == 0)
                {
                    continue;
                }

                try
                {
                    if (Read(group, ids, walls, compute, doors) is Dictionary<string, Wall> updated)
                    {
                        result.Read.AddRange(edited);
                        foreach (KeyValuePair<string, Wall> wall in updated)
                        {
                            result.Updated[wall.Key] = wall.Value;
                        }
                    }
                }
                catch (ArgumentException)
                {
                    // Cửa không còn chỗ, tường quá ngắn… → cách đọc khác lo.
                }
            }

            return result;
        }

        /// <summary>Tường của một cụm sau khi kéo; null = không phải kéo giãn.</summary>
        private static Dictionary<string, Wall>? Read(List<WallRegionNow> regions, List<string> ids, IReadOnlyDictionary<string, Wall> walls,
            Func<Wall, IReadOnlyCollection<Wall>, WallShape> compute, IReadOnlyDictionary<string, Vector2>? doors)
        {
            List<Corner>? corners = Corners(regions);
            if (corners is null)
            {
                return null; // thêm / bớt đỉnh, sửa cung
            }

            var updated = new Dictionary<string, Wall>(StringComparer.Ordinal);
            if (!corners.Any(c => c.Moved))
            {
                return updated;
            }

            var recut = new List<Vector2>(); // má cửa cũ mà cả mảnh tường bị kéo khỏi cửa: cửa đứng yên, tường liền tới cửa

            foreach (string id in corners.Where(c => c.Moved).SelectMany(c => c.Walls).Distinct(StringComparer.Ordinal).Where(walls.ContainsKey))
            {
                Wall wall = WallStorage.Clone(walls[id]);
                bool? changed = Follow(wall, corners, doors, recut);
                if (changed is null)
                {
                    return null;
                }

                if (changed == true)
                {
                    updated[id] = wall;
                }
            }

            return updated.Count > 0 && SameDrawing(regions, corners.Where(c => !Near(recut, c.Was)).ToList(), ids, walls, updated, compute) ? updated : null;
        }

        /// <summary>
        /// Cụm tường dính nhau (cùng vùng gộp, hoặc đang nối góc / chạm nhau dù khác vật liệu) + các vùng của cụm. Mỗi cụm đọc riêng: cụm lạ không cản cụm khác, và chỗ chạm MỚI với cụm khác
        /// chưa nối vội (người dùng vẽ hai cụm chồng nhau; nối là việc của bước nối góc sau đó).
        /// </summary>
        private static IEnumerable<(List<WallRegionNow> Regions, List<string> Walls)> Clusters(IReadOnlyList<WallRegionNow> regions, IReadOnlyDictionary<string, Wall> walls)
        {
            var parent = walls.Keys.ToDictionary(id => id, id => id, StringComparer.Ordinal);
            string Root(string id)
            {
                while (parent[id] != id)
                {
                    parent[id] = parent[parent[id]];
                    id = parent[id];
                }

                return id;
            }

            void Link(string a, string b)
            {
                if (parent.ContainsKey(a) && parent.ContainsKey(b))
                {
                    parent[Root(a)] = Root(b);
                }
            }

            foreach (WallRegionNow region in regions)
            {
                foreach (string id in region.Data.WallIds.Skip(1))
                {
                    Link(region.Data.WallIds[0], id);
                }
            }

            foreach (KeyValuePair<string, Wall> wall in walls.Where(w => w.Value.Joins != null))
            {
                WallJoins joins = wall.Value.Joins;
                foreach (string? other in new[] { joins.Start?.OtherId, joins.End?.OtherId }.Concat(joins.Gaps.Select(g => g.OtherId)).Concat(joins.HatchGaps.Select(g => g.OtherId)))
                {
                    Link(wall.Key, other ?? string.Empty);
                }
            }

            return regions.Where(r => r.Data.WallIds.Any(walls.ContainsKey)).GroupBy(r => Root(r.Data.WallIds.First(walls.ContainsKey)), StringComparer.Ordinal)
                .Select(g => (g.ToList(), walls.Keys.Where(id => Root(id) == g.Key).ToList())).ToList();
        }

        /// <summary>Một góc của vùng gộp: chỗ cũ, chỗ mới, tường của hai cạnh kề.</summary>
        private sealed class Corner
        {
            public Corner(Vector2 was, Vector2 now, bool edited, bool flat, string before, string after)
            {
                Was = was;
                Now = now;
                Edited = edited;
                Flat = flat;
                Walls = before == after ? new[] { before } : new[] { before, after };
            }

            public Vector2 Was { get; }

            public Vector2 Now { get; }

            /// <summary>Thuộc vùng bị sửa trong lệnh này.</summary>
            public bool Edited { get; }

            /// <summary>Đỉnh nằm giữa một nét thẳng (chỗ hai tường nối tiếp nhau): nó đứng yên không nói gì về việc góc tường ở đó có bị kéo hay không.</summary>
            public bool Flat { get; }

            public string[] Walls { get; }

            public Vector2 Shift => Now - Was;

            public bool Moved => Shift.Length > WallRegionEdits.Tolerance;
        }

        /// <summary>Góc cũ ↔ góc mới của mọi vùng; null = có vòng thêm / bớt đỉnh hoặc sửa cung (không phải kéo giãn).</summary>
        private static List<Corner>? Corners(IReadOnlyList<WallRegionNow> regions)
        {
            var corners = new List<Corner>();
            foreach (WallRegionNow region in regions)
            {
                for (int l = 0; l < region.Data.Loops.Count; l++)
                {
                    WallRegionLoop drawn = WallRegionEdits.Drawn(region.Data.Loops[l].ToLoop(), out List<double> bulges);
                    int n = drawn.Points.Count;
                    List<Vector2> now = drawn.Points;
                    if (region.Current != null)
                    {
                        if (l >= region.Current.Count || !(region.Current[l] is IReadOnlyList<BulgePoint> loop))
                        {
                            return null;
                        }

                        List<BulgePoint> clean = Trim(loop);
                        if (clean.Count != n || Enumerable.Range(0, n).Any(i => Math.Abs(clean[i].Bulge - bulges[i]) > 1e-4))
                        {
                            return null;
                        }

                        now = clean.Select(v => v.Point).ToList();
                    }

                    string WallOf(int edge) => edge < drawn.Sources.Count ? WallRegionRoles.Parse(drawn.Sources[edge]).WallId : string.Empty;
                    for (int i = 0; i < n; i++)
                    {
                        int before = (i + n - 1) % n;
                        bool flat = Math.Abs(bulges[before]) <= WallPath.StraightBulge && Math.Abs(bulges[i]) <= WallPath.StraightBulge
                            && Between(drawn.Points[before], drawn.Points[i], drawn.Points[(i + 1) % n]);
                        corners.Add(new Corner(drawn.Points[i], now[i], region.Current != null, flat, WallOf(before), WallOf(i)));
                    }
                }
            }

            return corners;
        }

        private static bool Between(Vector2 a, Vector2 point, Vector2 b) => (point - a).Dot(b - point) > 0 && new Segment2(a, b).DistanceTo(point) <= WallRegionEdits.Tolerance;

        /// <summary>Polyline kín vẽ lặp đỉnh đầu → bỏ đỉnh lặp.</summary>
        private static List<BulgePoint> Trim(IReadOnlyList<BulgePoint> loop)
        {
            List<BulgePoint> points = loop.ToList();
            if (points.Count > 1 && points[0].Point.DistanceTo(points[points.Count - 1].Point) <= WallRegionEdits.Tolerance)
            {
                points.RemoveAt(points.Count - 1);
            }

            return points;
        }

        /// <summary>Đưa tường theo các góc bị kéo. true = tường đổi, false = không, null = không phải kéo giãn (hai mặt dời khác nhau, tường cong, cửa không còn chỗ).</summary>
        private static bool? Follow(Wall wall, List<Corner> corners, IReadOnlyDictionary<string, Vector2>? doors, List<Vector2> recut)
        {
            if (wall.IsFree)
            {
                return FollowOutline(wall, corners);
            }

            if (wall.Path.Any(v => Math.Abs(v.Bulge) > WallPath.StraightBulge))
            {
                return null;
            }

            WallShape shape = WallGeometry.Compute(wall);
            int n = shape.Path.Count;
            if (shape.LeftEdge.Count != n || shape.RightEdge.Count != n)
            {
                return null;
            }

            var shifts = new Vector2[n];
            for (int k = 0; k < n; k++)
            {
                Vector2 left = ShiftAt(shape.LeftEdge[k], wall.Id, corners), right = ShiftAt(shape.RightEdge[k], wall.Id, corners);
                if (left.DistanceTo(right) > WallRegionEdits.Tolerance)
                {
                    // Vách chung hai phòng: mặt kia của góc nằm giữa nét ngoài chạy thẳng qua hai phòng, khung kéo không cần bắt tới → góc đi theo mặt đã kéo.
                    bool freeLeft = Slides(shape.LeftEdge[k], wall.Id, corners), freeRight = Slides(shape.RightEdge[k], wall.Id, corners);
                    if (freeLeft == freeRight)
                    {
                        return null; // hai mặt dời khác nhau: đổi bề dày / hình khác
                    }

                    left = freeLeft ? right : left;
                }

                shifts[k] = left.Length > WallRegionEdits.Tolerance ? left : Vector2.Zero;
            }

            List<Placed>? placed = Doors(new WallLayout(wall), shifts, corners, doors, recut);
            if (placed is null)
            {
                return null;
            }

            bool reshaped = shifts.Any(s => s.Length > 0);
            if (!reshaped && !placed.Any(p => p.Changed))
            {
                return false;
            }

            if (reshaped)
            {
                wall.Path = shape.Path.Select((p, k) => new WallVertex(p.X + shifts[k].X, p.Y + shifts[k].Y)).ToList();
                if (!wall.Closed && WallGripRules.CloseLoop(WallStorage.Clone(wall), wall.Thickness))
                {
                    return null; // kéo hai đầu chạm nhau = tường kín, góc liền — WallRegionApply lo
                }
            }

            wall.Joins = new WallJoins(); // tính lại cho cả tầng
            WallPathFrame frame = WallGripRules.FrameOf(wall);
            foreach (Placed door in placed)
            {
                door.Opening.Station = frame.Project(door.Center, out _);
                door.Opening.Width = door.Width;
            }

            return WallValidator.Validate(wall).Count == 0 ? true : (bool?)null;
        }

        /// <summary>Tường vùng tự do: đỉnh đường bao đi theo góc vùng trùng nó.</summary>
        private static bool? FollowOutline(Wall wall, List<Corner> corners)
        {
            var moved = new List<Vector2>();
            var shifts = new List<Vector2>();
            foreach (Vector2 point in WallFree.Points(wall))
            {
                if (!(CornerAt(point, wall.Id, corners) is Corner corner))
                {
                    return null; // đỉnh nằm khuất trong tường khác
                }

                shifts.Add(corner.Moved ? corner.Shift : Vector2.Zero);
                moved.Add(point + shifts[shifts.Count - 1]);
            }

            if (shifts.All(s => s.Length <= 0))
            {
                return false;
            }

            if (shifts.All(s => s.DistanceTo(shifts[0]) <= WallRegionEdits.Tolerance))
            {
                WallTransform.Apply(wall, p => p + shifts[0], false); // dời nguyên khối: trục, cửa đi cùng
            }
            else
            {
                WallFree.Reshape(wall, moved);
            }

            return WallValidator.Validate(wall).Count == 0 ? true : (bool?)null;
        }

        /// <summary>Góc vùng trùng <paramref name="point"/>, ưu tiên góc của chính tường <paramref name="wallId"/>.</summary>
        private static Corner? CornerAt(Vector2 point, string wallId, List<Corner> corners) => corners
            .Where(c => c.Was.DistanceTo(point) <= Match)
            .OrderBy(c => c.Walls.Contains(wallId) ? 0 : 1).ThenBy(c => c.Was.DistanceTo(point)).FirstOrDefault();

        /// <summary>Mặt tường ở chỗ này trượt được dọc nét: không phải góc thật của vùng (đỉnh giữa nét thẳng, hoặc khuất trong tường khác), và người dùng không kéo nó.</summary>
        private static bool Slides(Vector2 point, string wallId, List<Corner> corners) => !(CornerAt(point, wallId, corners) is Corner corner) || (corner.Flat && !corner.Moved);

        /// <summary>Góc tường (đầu mút một mặt) bị kéo bao nhiêu; đầu tường khuất trong cột → theo góc gần nhất của chính tường đó (mép cột).</summary>
        private static Vector2 ShiftAt(Vector2 point, string wallId, List<Corner> corners) =>
            (CornerAt(point, wallId, corners) ?? corners.Where(c => c.Walls.Contains(wallId)).OrderBy(c => c.Was.DistanceTo(point)).FirstOrDefault())?.Shift ?? Vector2.Zero;

        /// <summary>Chỗ mới của một cửa.</summary>
        private sealed class Placed
        {
            public Placed(WallOpening opening, Vector2 center, double width, bool changed)
            {
                Opening = opening;
                Center = center;
                Width = width;
                Changed = changed;
            }

            public WallOpening Opening { get; }

            public Vector2 Center { get; }

            public double Width { get; }

            public bool Changed { get; }
        }

        /// <summary>
        /// Cửa của tường đi đâu: block cửa vừa dời → theo block (má đứng yên thì tường khép / mở lại sát cửa); hai má cùng bị kéo → theo má; kéo cả mảnh tường (tới đầu tường) khỏi cửa mà cửa
        /// đứng yên → cửa đứng yên, tường liền tới cửa (<paramref name="recut"/>); kéo riêng một má / trụ giữa hai cửa → cửa rộng / hẹp theo má. null = má bị kéo xiên, kéo ngang.
        /// </summary>
        private static List<Placed>? Doors(WallLayout layout, Vector2[] shifts, List<Corner> corners, IReadOnlyDictionary<string, Vector2>? doors, List<Vector2> recut)
        {
            var result = new List<Placed>();
            List<Jambs> found = JambsIn(layout);
            foreach (Jambs door in found)
            {
                door.Own = doors != null && doors.TryGetValue(door.Opening.Id, out Vector2 own) ? own : (Vector2?)null;
                door.StartShift = door.Own ?? Common(door.Start, layout.Wall.Id, corners);
                door.EndShift = door.Own ?? Common(door.End, layout.Wall.Id, corners);
            }

            int n = shifts.Length;
            foreach (Jambs door in found)
            {
                Vector2 middle = layout.Frame.PointAt(door.Segment, door.At, 0);
                if (door.Own is Vector2 moved)
                {
                    recut.AddRange(door.Start.Concat(door.End).Where(p => (CornerAt(p, layout.Wall.Id, corners)?.Shift ?? moved).DistanceTo(moved) > WallRegionEdits.Tolerance));
                    result.Add(new Placed(door.Opening, middle + moved, door.Opening.Width, moved.Length > WallRegionEdits.Tolerance));
                    continue;
                }

                if (!(door.StartShift is Vector2 start) || !(door.EndShift is Vector2 end))
                {
                    return null;
                }

                if (start.DistanceTo(end) > WallRegionEdits.Tolerance)
                {
                    if (start.Length > WallRegionEdits.Tolerance && Carried(found.Where(d => d.Segment == door.Segment && d.At < door.At).OrderByDescending(d => d.At), shifts[door.Segment], start))
                    {
                        recut.AddRange(door.Start);
                        start = Vector2.Zero;
                    }

                    if (end.Length > WallRegionEdits.Tolerance && Carried(found.Where(d => d.Segment == door.Segment && d.At > door.At).OrderBy(d => d.At), shifts[(door.Segment + 1) % n], end))
                    {
                        recut.AddRange(door.End);
                        end = Vector2.Zero;
                    }
                }

                Vector2 along = layout.Frame.Segments[door.Segment].Direction;
                Vector2 wider = end - start;
                if (Math.Abs(along.Cross(wider)) > WallRegionEdits.Tolerance)
                {
                    return null;
                }

                double width = Math.Round(door.Opening.Width + along.Dot(wider), 1);
                result.Add(new Placed(door.Opening, middle + ((start + end) / 2), width, Math.Max(start.Length, end.Length) > WallRegionEdits.Tolerance));
            }

            return result;
        }

        private static List<Jambs> JambsIn(WallLayout layout)
        {
            var found = new List<Jambs>();
            foreach (WallOpening opening in layout.Wall.Openings)
            {
                if (layout.Frame.Locate(opening.Station, out int segment, out double at))
                {
                    found.Add(new Jambs(layout, opening, segment, at));
                }
            }

            return found;
        }

        /// <summary>Từ má cửa ra tới đầu cạnh tường, mọi thứ (cửa khác, đỉnh tường) đều đi cùng khoảng <paramref name="shift"/> — cả mảnh tường bị kéo, không phải kéo riêng má.</summary>
        private static bool Carried(IEnumerable<Jambs> beyond, Vector2 vertex, Vector2 shift)
        {
            bool Same(Vector2? s) => s.HasValue && s.Value.DistanceTo(shift) <= WallRegionEdits.Tolerance;
            return beyond.All(d => Same(d.StartShift) && Same(d.EndShift)) && Same(vertex);
        }

        /// <summary>Hai góc của một má bị kéo cùng khoảng nào; null = khác nhau (má xiên). Góc khuất trong tường khác → đứng yên.</summary>
        private static Vector2? Common(Vector2[] jamb, string wallId, List<Corner> corners)
        {
            Vector2 a = CornerAt(jamb[0], wallId, corners)?.Shift ?? Vector2.Zero, b = CornerAt(jamb[1], wallId, corners)?.Shift ?? Vector2.Zero;
            return a.DistanceTo(b) <= WallRegionEdits.Tolerance ? a : (Vector2?)null;
        }

        /// <summary>Bốn góc lõi tường ở hai má một cửa (đã lùi lớp vữa bọc má), theo chiều vẽ tường.</summary>
        private sealed class Jambs
        {
            public Jambs(WallLayout layout, WallOpening opening, int segment, double at)
            {
                Opening = opening;
                Segment = segment;
                At = at;
                double half = (opening.Width / 2) + layout.JambCoat(opening);
                Vector2[] Side(double t) => new[] { layout.Frame.PointAt(segment, t, layout.LeftFace), layout.Frame.PointAt(segment, t, layout.RightFace) };
                Start = Side(at - half);
                End = Side(at + half);
            }

            public WallOpening Opening { get; }

            public int Segment { get; }

            public double At { get; }

            public Vector2[] Start { get; }

            public Vector2[] End { get; }

            /// <summary>Block cửa vừa được dời bao nhiêu; null = không dời.</summary>
            public Vector2? Own { get; set; }

            public Vector2? StartShift { get; set; }

            public Vector2? EndShift { get; set; }
        }

        /// <summary>
        /// Vùng gộp của cụm dựng lại với các tường <paramref name="updated"/> trùng hình người dùng vẽ: mọi góc bản này nằm trên biên bản kia và ngược lại. Má cửa người dùng KHÔNG kéo thì
        /// tool được cắt lại theo chỗ cửa; má cửa họ đã kéo phải đúng chỗ họ kéo tới.
        /// </summary>
        private static bool SameDrawing(List<WallRegionNow> regions, List<Corner> corners, List<string> ids, IReadOnlyDictionary<string, Wall> walls, Dictionary<string, Wall> updated,
            Func<Wall, IReadOnlyCollection<Wall>, WallShape> compute)
        {
            List<Wall> level = walls.Select(w => updated.TryGetValue(w.Key, out Wall? fresh) ? fresh : w.Value).ToList(); // tường tự do ở cụm khác vẫn chặn tường
            List<Wall> cluster = ids.Select(id => WallStorage.Clone(updated.TryGetValue(id, out Wall? fresh) ? fresh : walls[id])).ToList();
            WallJoinResult joins = WallJoiner.Compute(cluster);
            foreach (Wall wall in cluster)
            {
                wall.Joins = joins.Joins.TryGetValue(wall.Id, out WallJoins? found) ? found : new WallJoins();
            }

            List<WallRegion> built = WallRegions.Build(cluster.Select(w => WallRegions.PieceOf(w, compute(w, level))));
            List<Vector2> oldJambs = JambsOf(ids.Select(id => walls[id])), newJambs = JambsOf(cluster);

            var drawn = new List<Segment2>(); // biên người dùng đang thấy
            foreach (WallRegionNow region in regions)
            {
                for (int l = 0; l < region.Data.Loops.Count; l++)
                {
                    WallRegionLoop loop = region.Data.Loops[l].ToLoop();
                    drawn.AddRange(Polyline2.Segments(WallRegionFree.Points(loop, region.Current?[l] is IReadOnlyList<BulgePoint> now ? Trim(now) : null), true));
                }
            }

            List<Segment2> redrawn = built.SelectMany(r => r.Loops).SelectMany(l => Polyline2.Segments(l.Points, true)).ToList();
            List<Vector2> vertices = built.SelectMany(r => r.Loops).SelectMany(l => l.Points).ToList();
            foreach (Corner corner in corners.Where(c => c.Edited))
            {
                bool jamb = Near(oldJambs, corner.Was);
                if (jamb ? corner.Moved && !Near(vertices, corner.Now) : !On(redrawn, corner.Now))
                {
                    return false;
                }
            }

            foreach (WallRegion region in built.Where(r => r.WallIds.Any(updated.ContainsKey)))
            {
                foreach (WallRegionLoop loop in region.Loops)
                {
                    WallRegionLoop simple = WallRegionEdits.Drawn(loop, out List<double> bulges);
                    for (int i = 0; i < simple.Points.Count; i++)
                    {
                        Vector2 a = simple.Points[i], b = simple.Points[(i + 1) % simple.Points.Count];
                        bool cut = Near(newJambs, a);
                        if (!cut && !On(drawn, a))
                        {
                            return false;
                        }

                        if (!cut && !Near(newJambs, b) && Math.Abs(bulges[i]) <= WallPath.StraightBulge && !On(drawn, (a + b) / 2))
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        private static List<Vector2> JambsOf(IEnumerable<Wall> walls) => walls.Where(w => w.Openings.Count > 0).SelectMany(w =>
        {
            var layout = new WallLayout(w);
            return JambsIn(layout).SelectMany(j => j.Start.Concat(j.End)).ToList();
        }).ToList();

        private static bool Near(List<Vector2> points, Vector2 p) => points.Any(q => q.DistanceTo(p) <= Match);

        private static bool On(List<Segment2> edges, Vector2 p) => edges.Any(e => e.DistanceTo(p) <= Match);
    }
}
