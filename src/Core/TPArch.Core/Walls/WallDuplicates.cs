using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả <see cref="WallDuplicates.Resolve"/>.</summary>
    public sealed class WallDuplicateResult
    {
        /// <summary>Tường mới có đoạn trùng (theo mã) → các đoạn còn lại, đoạn ĐẦU danh sách giữ mã tường.</summary>
        public Dictionary<string, List<Wall>> Rest { get; } = new Dictionary<string, List<Wall>>(StringComparer.Ordinal);

        /// <summary>Tường khác (theo mã) nhận cửa nằm trên đoạn trùng.</summary>
        public Dictionary<string, Wall> Updated { get; } = new Dictionary<string, Wall>(StringComparer.Ordinal);
    }

    /// <summary>
    /// MỘT bức tường ngoài đời = MỘT tường trong dữ liệu (26/12). Tường vừa vẽ / chép / kéo tới có đoạn trùng khít một tường đang có (chép phòng sang sát bên, vẽ phòng mới chung vách, vẽ nối
    /// tiếp đè lên đầu tường cũ) → bỏ đoạn đó, dùng chung tường đang có. Để hai tường nằm trùng nhau thì hình vẫn đúng (<see cref="WallRegionOverlap"/>) nhưng cửa đặt vào vách chung chỉ
    /// khoét một tường, tường kia lấp kín ô cửa; bảng khối lượng tính vách đó hai lần. Chỉ bỏ khi đúng là một bức: cùng tầng, vật liệu, bề dày, cao, cao độ, lớp trát, hai mặt trùng nhau — và hình
    /// trên bản vẽ không đổi. Tường nằm TRỌN trong tường khác (chép tại chỗ rồi xoay, vẽ lặp) để nguyên: không có gì người dùng vẽ bị mất. Thuần — test <c>WallDuplicatesTests</c>.
    /// </summary>
    public static class WallDuplicates
    {
        /// <summary>Hai mặt tường lệch nhau không quá mức này (mm) = trùng nhau.</summary>
        private const double FaceTolerance = WallRegions.SnapTolerance;

        /// <summary>Cao / cao độ chân lệch không quá mức này (mm) = như nhau.</summary>
        private const double HeightTolerance = 1;

        /// <param name="fresh">Tường vừa vẽ / chép / kéo tới, theo thứ tự vẽ — không bị sửa.</param>
        /// <param name="standing">Các tường khác cùng không gian — không bị sửa.</param>
        /// <param name="among">Các tường mới cũng so với nhau (chép nhiều phòng sát nhau một lượt).</param>
        public static WallDuplicateResult Resolve(IReadOnlyList<Wall> fresh, IReadOnlyList<Wall> standing, bool among = true)
        {
            if (fresh is null)
            {
                throw new ArgumentNullException(nameof(fresh));
            }

            var result = new WallDuplicateResult();
            List<Placed> there = (standing ?? throw new ArgumentNullException(nameof(standing))).Select(w => new Placed(w)).ToList();
            foreach (Wall wall in fresh)
            {
                List<Wall>? rest = Reduce(wall, there, out List<Wall> hosts);
                foreach (Wall host in hosts)
                {
                    there[there.FindIndex(w => w.Wall.Id == host.Id)] = new Placed(host);
                    List<Wall>? pieces = result.Rest.Values.FirstOrDefault(r => r.Any(w => w.Id == host.Id));
                    if (pieces is null)
                    {
                        result.Updated[host.Id] = host;
                    }
                    else
                    {
                        pieces[pieces.FindIndex(w => w.Id == host.Id)] = host;
                    }
                }

                if (rest != null)
                {
                    result.Rest[wall.Id] = rest;
                }

                if (among)
                {
                    there.AddRange((rest ?? new List<Wall> { wall }).Select(w => new Placed(w)));
                }
            }

            return result;
        }

        /// <summary>Phần của <paramref name="wall"/> không trùng tường nào; null = để nguyên. <paramref name="hosts"/> = tường đang có nhận thêm cửa (bản mới).</summary>
        private static List<Wall>? Reduce(Wall wall, List<Placed> there, out List<Wall> hosts)
        {
            hosts = new List<Wall>();
            try
            {
                if (wall.IsFree || wall.NoJoin || wall.Path.Count < 2)
                {
                    return null;
                }

                var here = new Placed(wall);
                List<Wall> near = there.Where(w => w.Touches(here) && w.Wall.Id != wall.Id && Alike(w.Wall, wall)).Select(w => w.Wall).ToList();
                List<(int Index, Segment2 Line)> lines = Straight(wall);
                List<Shared> shared = near.Where(w => Twin(w, wall)).SelectMany(w => Straight(w).SelectMany(o => lines.Select(l => Common(l.Index, l.Line, wall, w, o.Line)))).OfType<Shared>().ToList();
                double least = Math.Max(wall.Thickness, WallSplit.MinPieceLength);
                if (!shared.GroupBy(s => s.Segment).Any(s => s.Max(x => x.To - x.From) > least))
                {
                    return null;
                }

                List<SourcedLoop> bodies = Bodies(near);
                var gone = new List<(int Segment, double From, double To)>();
                foreach ((int index, Segment2 line) in lines)
                {
                    List<Shared> on = shared.Where(s => s.Segment == index).ToList();
                    if (on.Count > 0)
                    {
                        // Khoảng nằm hẳn trong thân tường khác (tính cả ô góc, tường ngang giữa hai phòng chồng nhau) mà có đoạn trùng đủ dài.
                        gone.AddRange(Covered(wall, line, bodies).Where(c => on.Any(s => Math.Min(s.To, c.To) - Math.Max(s.From, c.From) > least)).Select(c => (index, c.From, c.To)));
                    }
                }

                List<(double From, double To)> ranges = Left(wall, lines, gone);
                if (gone.Count == 0 || ranges.Count == 0)
                {
                    return null; // nằm trọn trong tường khác
                }

                var moved = new HashSet<string>(StringComparer.Ordinal);
                if (!MoveDoors(wall, lines, gone, shared, hosts, moved))
                {
                    hosts.Clear();
                    return null;
                }

                WallSplitResult split = WallSplit.Keep(wall, ranges, moved);
                WallShares.Mark(wall, split.Pieces, ranges); // tường kia bị xóa / dời đi thì lấy lại
                List<Wall> pieces = split.Pieces.OrderBy(p => p.Id == wall.Id ? 0 : 1).ToList();
                if (pieces.Concat(hosts).Any(w => WallValidator.Validate(w).Count > 0) || !SameDrawing(near, wall, pieces))
                {
                    hosts.Clear();
                    return null;
                }

                return pieces;
            }
            catch (ArgumentException)
            {
                hosts.Clear();
                return null; // có tường dữ liệu hỏng
            }
        }

        /// <summary>Đoạn trùng của đoạn vẽ thứ <see cref="Segment"/> với <see cref="Host"/> (mm từ đầu đoạn vẽ).</summary>
        private sealed class Shared
        {
            public Shared(int segment, double from, double to, Wall host, bool same)
            {
                Segment = segment;
                From = from;
                To = to;
                Host = host;
                Same = same;
            }

            public int Segment { get; }

            public double From { get; }

            public double To { get; }

            public Wall Host { get; }

            /// <summary>Hai đường vẽ cùng chiều.</summary>
            public bool Same { get; }
        }

        // ---------- Có phải một bức tường không ----------

        /// <summary>Cùng khóa gộp (tầng, vật liệu, hatch), cùng cao và cao độ chân: thân này che được thân kia.</summary>
        internal static bool Alike(Wall a, Wall b) => (!a.NoJoin || a.IsFree) && WallRegions.KeyOf(a) == WallRegions.KeyOf(b) && Math.Abs(a.Height - b.Height) <= HeightTolerance
            && Math.Abs(a.BaseElevation - b.BaseElevation) <= HeightTolerance;

        /// <summary>Cùng bề dày, cùng kiểu tường, lớp trát hai mặt như nhau (hai phòng hai bên vách nhìn cùng bức tường từ hai phía: mặt trong phòng này là mặt ngoài phòng kia).</summary>
        private static bool Twin(Wall a, Wall b)
        {
            if (a.IsFree || Math.Abs(a.Thickness - b.Thickness) > FaceTolerance || (!string.IsNullOrEmpty(a.TypeId) && !string.IsNullOrEmpty(b.TypeId) && a.TypeId != b.TypeId))
            {
                return false;
            }

            double Coat(WallFinish finish) => finish.IsApplied ? finish.Thickness : 0;
            bool Equal(double x, double y) => Math.Abs(x - y) <= FaceTolerance;
            double al = Coat(a.Finishes.Left), ar = Coat(a.Finishes.Right), bl = Coat(b.Finishes.Left), br = Coat(b.Finishes.Right);
            return (Equal(al, bl) && Equal(ar, br)) || (Equal(al, br) && Equal(ar, bl));
        }

        /// <summary>Hai mảnh của cùng một tường (chưa ai sửa riêng mảnh nào).</summary>
        internal static bool Kin(Wall a, Wall b) => Alike(a, b) && Twin(a, b);

        /// <summary>Các tường cùng loại chạm khung bao của <paramref name="wall"/>.</summary>
        internal static List<Wall> Near(Wall wall, IEnumerable<Wall> walls)
        {
            var here = new Placed(wall);
            return walls.Where(w => new Placed(w).Touches(here) && w.Id != wall.Id && Alike(w, wall)).ToList();
        }

        /// <summary>Các đoạn THẲNG của đường vẽ (số thứ tự đoạn).</summary>
        private static List<(int Index, Segment2 Line)> Straight(Wall wall)
        {
            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            return Enumerable.Range(0, Math.Max(0, wall.Closed ? path.Count : path.Count - 1)).Where(i => Math.Abs(path[i].Bulge) <= WallPath.StraightBulge)
                .Select(i => (i, new Segment2(At(path[i]), At(path[(i + 1) % path.Count])))).Where(s => s.Item2.Length > Tolerance.Length).ToList();
        }

        private static Vector2 At(WallVertex vertex) => new Vector2(vertex.X, vertex.Y);

        /// <summary>Đoạn chung: hai đường song song, mặt trùng mặt ở cả hai đầu đoạn chung.</summary>
        private static Shared? Common(int segment, Segment2 line, Wall wall, Wall host, Segment2 other)
        {
            Vector2 along = line.Direction;
            double a = (other.Start - line.Start).Dot(along), b = (other.End - line.Start).Dot(along);
            double from = Math.Max(0, Math.Min(a, b)), to = Math.Min(line.Length, Math.Max(a, b));
            if (to - from <= WallSplit.MinPieceLength || Math.Abs(b - a) < other.Length * 0.99)
            {
                return null;
            }

            bool same = b > a;
            double left = wall.LeftFaceOffset, right = left - wall.Thickness, hostLeft = host.LeftFaceOffset, hostRight = hostLeft - host.Thickness;
            foreach (double at in new[] { from, to })
            {
                Vector2 point = other.PointAt((at - a) / (b - a));
                double off = (point - line.Start).Dot(line.LeftNormal);
                double high = same ? off + hostLeft : off - hostRight, low = same ? off + hostRight : off - hostLeft;
                if (Math.Abs(high - left) > FaceTolerance || Math.Abs(low - right) > FaceTolerance)
                {
                    return null;
                }
            }

            return new Shared(segment, from, to, host, same);
        }

        // ---------- Đoạn nào bỏ, đoạn nào còn ----------

        /// <summary>Các khoảng (mm) của đoạn vẽ mà trọn bề dày tường nằm trong thân các tường <paramref name="bodies"/>.</summary>
        private static List<(double From, double To)> Covered(Wall wall, Segment2 line, List<SourcedLoop> bodies)
        {
            Vector2 along = line.Direction, left = line.LeftNormal;
            Vector2 High(double at) => line.Start + (along * at) + (left * wall.LeftFaceOffset);
            Vector2 Low(double at) => line.Start + (along * at) + (left * (wall.LeftFaceOffset - wall.Thickness));
            var strip = new List<SourcedLoop> { WallRegionFree.Loop(new List<Vector2> { Low(0), Low(line.Length), High(line.Length), High(0) }, true) };
            if (!WallRegionFree.Regions(strip, bodies, out List<SourcedRegion> rest))
            {
                return new List<(double From, double To)>();
            }

            // Mép đoạn còn lại rơi đúng góc tường kia, không lấy số đã làm tròn của phép trừ đa giác.
            List<double> marks = bodies.SelectMany(b => b.Points).Select(p => (p - line.Start).Dot(along)).Concat(new[] { 0, line.Length }).ToList();
            double Exact(double at)
            {
                double best = marks.OrderBy(m => Math.Abs(m - at)).First();
                return Math.Abs(best - at) <= FaceTolerance ? Math.Max(0, Math.Min(line.Length, best)) : at;
            }

            var free = new List<(double From, double To)> { (0, line.Length) };
            foreach (SourcedRegion region in rest.Where(WallRegionFree.Real))
            {
                List<double> at = region.Outer.Points.Select(p => (p - line.Start).Dot(along)).ToList();
                double from = Exact(at.Min()), to = Exact(at.Max());
                free = free.SelectMany(f => new[] { (f.From, To: Math.Min(f.To, from)), (From: Math.Max(f.From, to), f.To) }).Where(f => f.To - f.From > Tolerance.Length).ToList();
            }

            return free;
        }

        /// <summary>Phần đường vẽ còn lại (vị trí = số đoạn + tỷ lệ) sau khi bỏ các khoảng <paramref name="gone"/>.</summary>
        private static List<(double From, double To)> Left(Wall wall, List<(int Index, Segment2 Line)> lines, List<(int Segment, double From, double To)> gone)
        {
            int count = WallPath.Clean(wall.Path, wall.Closed).Count - (wall.Closed ? 0 : 1);
            var cuts = new List<(double From, double To)>();
            foreach ((double from, double to) in gone.Select(g => (Length: lines.First(l => l.Index == g.Segment).Line.Length, Gone: g))
                .Select(g => (From: g.Gone.Segment + (g.Gone.From / g.Length), To: g.Gone.Segment + (g.Gone.To / g.Length))).OrderBy(g => g.From))
            {
                if (cuts.Count > 0 && from - cuts[cuts.Count - 1].To <= 1e-9)
                {
                    cuts[cuts.Count - 1] = (cuts[cuts.Count - 1].From, to); // hai đoạn liền nhau qua đỉnh
                }
                else
                {
                    cuts.Add((from, to));
                }
            }

            var ranges = new List<(double From, double To)>();
            if (cuts.Count > 0 && wall.Closed)
            {
                for (int i = 0; i < cuts.Count; i++)
                {
                    ranges.Add((cuts[i].To, i + 1 < cuts.Count ? cuts[i + 1].From : cuts[0].From + count));
                }
            }
            else if (cuts.Count > 0)
            {
                double from = 0;
                foreach ((double From, double To) cut in cuts)
                {
                    ranges.Add((from, cut.From));
                    from = cut.To;
                }

                ranges.Add((from, count));
            }

            return ranges.Where(r => WallSplit.LengthOf(wall, r.From, r.To) >= WallSplit.MinPieceLength).ToList();
        }

        // ---------- Cửa trên đoạn bỏ ----------

        /// <summary>
        /// Cửa của đoạn bỏ sang tường đang có, đúng chỗ, đúng bản lề và phía mở; tường đó đã có đúng cửa ấy (chép phòng: cửa trùng cửa) → chỉ còn một. Cửa nằm vắt qua mép đoạn bỏ, chạm cửa khác
        /// của tường kia → false (để nguyên cả tường).
        /// </summary>
        private static bool MoveDoors(Wall wall, List<(int Index, Segment2 Line)> lines, List<(int Segment, double From, double To)> gone, List<Shared> shared, List<Wall> hosts,
            HashSet<string> moved)
        {
            var layout = new WallLayout(wall, useJoins: false);
            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            Wall? turned = null;
            foreach (WallOpening opening in wall.Openings)
            {
                if (!(WallGripRules.PointAtStation(layout.Frame, opening.Station) is Vector2 center))
                {
                    return false;
                }

                int segment = (int)Math.Floor(WallSplit.Locate(path, wall.Closed, center, out _));
                Segment2 line = lines.FirstOrDefault(l => l.Index == segment).Line;
                double at = (center - line.Start).Dot(line.Direction), half = (opening.Width / 2) + layout.JambCoat(opening);
                List<(int Segment, double From, double To)> hit = gone.Where(g => g.Segment == segment && Math.Min(g.To, at + half) - Math.Max(g.From, at - half) > FaceTolerance).ToList();
                if (hit.Count == 0)
                {
                    continue; // ở đoạn còn lại
                }

                Shared? on = shared.FirstOrDefault(s => s.Segment == segment && s.From <= at - half + FaceTolerance && s.To >= at + half - FaceTolerance);
                if (on is null)
                {
                    return false;
                }

                int known = hosts.FindIndex(h => h.Id == on.Host.Id);
                Wall host = known >= 0 ? hosts[known] : WallStorage.Clone(on.Host);
                WallPathFrame frame = WallGripRules.FrameOf(host);
                double station = frame.Project(center, out _);
                WallOpening? there = host.Openings.FirstOrDefault(o => Math.Abs(o.Station - station) < (o.Width + opening.Width) / 2);
                if (there is null)
                {
                    if (!on.Same && turned is null)
                    {
                        turned = WallStorage.Clone(wall);
                        WallMerge.Reverse(turned); // cùng chiều tường kia: bản lề, phía mở đọc theo chiều đó
                    }

                    WallOpening copy = (on.Same ? opening : turned!.Openings.First(o => o.Id == opening.Id)).Clone();
                    copy.Station = station;
                    host.Openings.Add(copy);
                    if (known < 0)
                    {
                        hosts.Add(host);
                    }
                }
                else if (Math.Abs(there.Station - station) > 1 || Math.Abs(there.Width - opening.Width) > 1)
                {
                    return false; // chạm cửa khác
                }

                moved.Add(opening.Id);
            }

            return true;
        }

        // ---------- Hình trên bản vẽ ----------

        /// <summary>Bỏ đoạn trùng rồi nối góc lại: thân tường (chưa trừ cửa) phủ đúng chỗ cũ, không thiếu ô góc, không thừa.</summary>
        internal static bool SameDrawing(List<Wall> near, Wall wall, List<Wall> pieces)
        {
            List<SourcedLoop> before = Bodies(near.Concat(new[] { wall })), after = Bodies(near.Concat(pieces));
            return WallRegionFree.Regions(before, after, out List<SourcedRegion> lost) && !lost.Any(WallRegionFree.Real)
                && WallRegionFree.Regions(after, before, out List<SourcedRegion> grown) && !grown.Any(WallRegionFree.Real);
        }

        /// <summary>Thân các tường, đã nối góc với nhau, không trừ cửa.</summary>
        internal static List<SourcedLoop> Bodies(IEnumerable<Wall> walls)
        {
            List<Wall> bare = walls.Select(WallStorage.Clone).ToList();
            bare.ForEach(w => w.Openings.Clear());
            WallJoinResult joins = WallJoiner.Compute(bare);
            foreach (Wall wall in bare)
            {
                wall.Joins = joins.Joins.TryGetValue(wall.Id, out WallJoins? found) ? found : new WallJoins();
            }

            return bare.SelectMany(w => WallRegionFree.Body(WallGeometry.Compute(w))).ToList();
        }

        /// <summary>Tường kèm khung bao thân (tính một lần — mảng nhiều bản chép so với nhau).</summary>
        internal readonly struct Placed
        {
            private readonly Vector2 _min;
            private readonly Vector2 _max;

            public Placed(Wall wall)
            {
                Wall = wall;
                IReadOnlyList<Vector2> points = wall.IsFree ? WallFree.Points(wall) : wall.Points;
                if (points.Count < 2)
                {
                    _min = new Vector2(double.MaxValue, double.MaxValue); // dữ liệu hỏng: không chạm ai
                    _max = new Vector2(double.MinValue, double.MinValue);
                    return;
                }

                double grow = wall.IsFree ? 0 : wall.Thickness + Math.Abs(wall.AxisOffset);
                _min = new Vector2(points.Min(p => p.X) - grow, points.Min(p => p.Y) - grow);
                _max = new Vector2(points.Max(p => p.X) + grow, points.Max(p => p.Y) + grow);
            }

            public Wall Wall { get; }

            public bool Touches(Placed other) => _min.X <= other._max.X && other._min.X <= _max.X && _min.Y <= other._max.Y && other._min.Y <= _max.Y;
        }
    }
}
