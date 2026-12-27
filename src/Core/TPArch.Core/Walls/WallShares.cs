using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả <see cref="WallShares.Restore"/> / <see cref="WallShares.Detached"/>.</summary>
    public sealed class WallShareResult
    {
        /// <summary>Tường lấy lại đoạn của nó (theo mã), kèm cửa trên đoạn đó.</summary>
        public Dictionary<string, Wall> Updated { get; } = new Dictionary<string, Wall>(StringComparer.Ordinal);

        /// <summary>Mã tường đã liền vào một tường ở <see cref="Updated"/> (phòng dùng chung vách ở hai bên còn hai mảnh, nay lại là một tường).</summary>
        public HashSet<string> Removed { get; } = new HashSet<string>(StringComparer.Ordinal);

        public bool Any => Updated.Count > 0;
    }

    /// <summary>
    /// Vách chung nằm ở MỘT phòng, phòng bên cạnh cắt hở ở đó (<see cref="WallDuplicates"/>). Người dùng chỉ thấy hai phòng kín, nên sửa phòng này thì phòng kia phải đứng yên (AGENTS mục 31):
    /// xóa / dời phòng đang giữ vách, đổi cạnh của nó → phòng bên lấy lại đoạn của mình, kèm cửa đang ở đó; chép riêng phòng bên → bản chép đủ mọi mặt, cả cửa ở vách. Bấm xóa đúng
    /// cái vách (không phải xóa phòng) → vách mất, hai phòng thông nhau. Đoạn đã bỏ ghi ở <see cref="SharedEnd"/>. Thuần — test <c>WallSharesTests</c>.
    /// </summary>
    public static class WallShares
    {
        /// <summary>Hai hướng lệch nhau quá mức này = người dùng đã kéo đầu tường đi chỗ khác.</summary>
        private const double AngleTolerance = 1e-3;

        // ---------- Ghi lại đoạn vừa bỏ ----------

        /// <summary>Ghi vào các đoạn còn lại <paramref name="pieces"/> (theo thứ tự <paramref name="ranges"/>) đoạn đã bỏ ở hai phía.</summary>
        internal static void Mark(Wall wall, IReadOnlyList<Wall> pieces, IReadOnlyList<(double From, double To)> ranges)
        {
            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            int count = wall.Closed ? path.Count : path.Count - 1;
            for (int k = 0; k < ranges.Count; k++)
            {
                bool end = k + 1 == ranges.Count;
                double from = ranges[k].To, to = !end ? ranges[k + 1].From : wall.Closed ? ranges[0].From + count : count;
                Cut(wall, path, from, to, pieces[k], end && !wall.Closed ? null : pieces[(k + 1) % pieces.Count]);
            }

            if (!wall.Closed)
            {
                Cut(wall, path, 0, ranges[0].From, null, pieces[0]);
            }
        }

        /// <summary>Đoạn đã bỏ từ <paramref name="from"/> tới <paramref name="to"/>: mảnh đứng trước, mảnh đứng sau (null = đoạn đó là đầu tường).</summary>
        private static void Cut(Wall wall, List<WallVertex> path, double from, double to, Wall? before, Wall? after)
        {
            if (WallSplit.LengthOf(wall, from, to) <= Tolerance.Length)
            {
                return;
            }

            List<WallVertex> gone = WallSplit.SubPath(path, wall.Closed, from, to);
            if (gone.Count < 2 || gone.Any(v => Math.Abs(v.Bulge) > WallPath.StraightBulge))
            {
                return;
            }

            string id = Guid.NewGuid().ToString("D");
            bool last = before is null || after is null;
            before?.SetShared(false, Onward(id, false, gone, last, wall.Closed ? null : wall.SharedAt(false)));
            after?.SetShared(true, Onward(id, true, Enumerable.Reverse(gone).ToList(), last, wall.Closed ? null : wall.SharedAt(true)));
        }

        /// <summary>Đầu này của tường gốc cũng đã cắt ở vách chung → đoạn đã bỏ nay dài hơn: đoạn mới rồi tới đoạn cũ.</summary>
        private static SharedEnd Onward(string id, bool atStart, List<WallVertex> gone, bool last, SharedEnd? older) => !last || older is null
            ? new SharedEnd(id, atStart, gone, last)
            : new SharedEnd(older.Id, atStart, Straight(gone.Concat(older.Path.Skip(1))), older.Last);

        // ---------- Lấy lại ----------

        /// <summary>
        /// Các tường <paramref name="now"/> sau một lần sửa: tường nào trước đó (<paramref name="before"/>) có đoạn dùng chung với tường khác mà nay không còn tường nào ở đó → liền lại như lúc
        /// chưa dùng chung. Tường vừa bị xóa chỉ gồm đúng cái vách → không lấy lại. Không sửa tường đưa vào.
        /// </summary>
        public static WallShareResult Restore(IReadOnlyList<Wall> now, IReadOnlyList<Wall> before)
        {
            if (now is null)
            {
                throw new ArgumentNullException(nameof(now));
            }

            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            var result = new WallShareResult();
            Dictionary<string, Wall> left = now.GroupBy(w => w.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            List<WallDuplicates.Placed> touched = before.Where(b => !left.TryGetValue(b.Id, out Wall? n) || Reshaped(b, n)).Select(b => new WallDuplicates.Placed(b)).ToList();
            if (touched.Count == 0 || now.All(w => w.Shared is null))
            {
                return result;
            }

            // Đoạn nào lúc trước thật sự có tường khác đứng thay (chỉ xét quanh chỗ vừa sửa).
            var valid = new HashSet<string>(StringComparer.Ordinal);
            foreach (Joint joint in Joints(before))
            {
                if (touched.Any(Place(joint).Touches) && Whole(joint) is (Wall was, bool absorbed) && Provided(before, was, joint.Parts(absorbed)))
                {
                    valid.UnionWith(joint.Keys);
                }
            }

            List<Wall> lost = before.Where(b => !left.ContainsKey(b.Id)).ToList();
            Each(now.ToList(), result, joint => joint.Keys.Any(valid.Contains), (walls, joint, whole, parts) =>
            {
                List<SourcedLoop> missing = Missing(walls, whole, parts);
                List<Wall> stood = lost.Where(w => Covers(w, missing)).ToList();
                if (stood.Count > 0 && !stood.Any(w => Beyond(w, whole)))
                {
                    return false; // xóa đúng cái vách: hai phòng thông nhau
                }

                TakeAll(before.Where(b => !parts.Any(p => p.Id == b.Id)), whole, missing, o => !walls.Any(w => w.Openings.Any(x => x.Id == o.Id)));
                return true;
            });
            return result;
        }

        /// <summary>
        /// Các tường <paramref name="picked"/> lúc đứng riêng (sắp chép đi): đoạn dùng chung với tường không được chọn (<paramref name="others"/>) thì có đủ, kèm cửa đang ở đó — người dùng thấy
        /// phòng kín có cửa thì bản chép cũng vậy. Các tường được chọn cùng nhau vẫn dùng chung vách với nhau. Không sửa tường đưa vào.
        /// </summary>
        public static WallShareResult Detached(IReadOnlyList<Wall> picked, IReadOnlyList<Wall> others)
        {
            if (others is null)
            {
                throw new ArgumentNullException(nameof(others));
            }

            var result = new WallShareResult();
            if ((picked ?? throw new ArgumentNullException(nameof(picked))).Any(w => w.Shared != null))
            {
                Each(picked.ToList(), result, _ => true, (walls, _, whole, parts) =>
                {
                    TakeAll(others, whole, Missing(walls, whole, parts));
                    return true;
                });
            }

            return result;
        }

        /// <summary>Đường vẽ, thân tường hay chiều cao khác <paramref name="before"/> (không kể cửa, tên, chỗ nối).</summary>
        public static bool Reshaped(Wall before, Wall after)
        {
            if (ReferenceEquals(before, after))
            {
                return false;
            }

            bool Differs(double a, double b) => Math.Abs(a - b) > 1e-6;
            return (before ?? throw new ArgumentNullException(nameof(before))).Closed != (after ?? throw new ArgumentNullException(nameof(after))).Closed || before.Path.Count != after.Path.Count
                || Differs(before.LeftFaceOffset, after.LeftFaceOffset) || Differs(before.Thickness, after.Thickness) || Differs(before.Height, after.Height)
                || Differs(before.BaseElevation, after.BaseElevation) || before.IsFree != after.IsFree || WallRegions.KeyOf(before) != WallRegions.KeyOf(after)
                || before.Path.Zip(after.Path, (a, b) => Differs(a.X, b.X) || Differs(a.Y, b.Y) || Math.Abs(a.Bulge - b.Bulge) > 1e-9).Any(d => d);
        }

        /// <summary>Đi hết các đoạn đã bỏ của <paramref name="walls"/>; đoạn nào không còn tường khác che thì liền lại (nếu <paramref name="take"/> đồng ý).</summary>
        private static void Each(List<Wall> walls, WallShareResult result, Func<Joint, bool> wanted, Func<List<Wall>, Joint, Wall, Wall[], bool> take)
        {
            var done = new HashSet<string>(StringComparer.Ordinal);
            while (Joints(walls).FirstOrDefault(j => !done.Contains(j.Key) && wanted(j)) is Joint joint)
            {
                done.Add(joint.Key);
                if (!(Whole(joint) is (Wall whole, bool absorbed)))
                {
                    continue;
                }

                Wall[] parts = joint.Parts(absorbed);
                if (Provided(walls, whole, parts) || !take(walls, joint, whole, parts) || WallValidator.Validate(whole).Count > 0)
                {
                    continue;
                }

                walls[walls.FindIndex(w => w.Id == whole.Id)] = whole;
                result.Updated[whole.Id] = whole;
                foreach (Wall part in parts.Where(p => p.Id != whole.Id))
                {
                    walls.RemoveAll(w => w.Id == part.Id);
                    result.Updated.Remove(part.Id);
                    result.Removed.Add(part.Id);
                }
            }
        }

        // ---------- Ghép hai đầu của một đoạn đã bỏ ----------

        /// <summary>Hai đầu tường hai bên một đoạn đã bỏ (cùng một tường = phòng cắt hở một mặt); không có đầu kia = đoạn đó từng là cuối tường.</summary>
        private sealed class Joint
        {
            public Joint(Wall wall, SharedEnd end, Wall? other, SharedEnd? otherEnd)
            {
                Wall = wall;
                End = end;
                Other = other;
                OtherEnd = otherEnd;
            }

            public Wall Wall { get; }

            public SharedEnd End { get; }

            public Wall? Other { get; }

            public SharedEnd? OtherEnd { get; }

            public bool Ring => Other != null && Other.Id == Wall.Id;

            public string Key => string.Join("|", Keys);

            /// <summary>Mã đoạn + mã tường, từng đầu.</summary>
            public IEnumerable<string> Keys => new[] { Wall, Other }.OfType<Wall>().Select(w => End.Id + "/" + w.Id).Distinct();

            public Wall[] Parts(bool absorbed) => absorbed ? new[] { Wall, Other! } : new[] { Wall };
        }

        private static IEnumerable<Joint> Joints(IReadOnlyList<Wall> walls)
        {
            foreach (var group in walls.Where(w => !w.Closed && !w.IsFree && w.Shared != null && w.Path.Count >= 2).SelectMany(w => w.Shared!.Select(s => (Wall: w, End: s))).GroupBy(e => e.End.Id))
            {
                List<(Wall Wall, SharedEnd End)> left = group.ToList();
                while (left.Count > 0)
                {
                    (Wall wall, SharedEnd end) = left[0];
                    left.RemoveAt(0);
                    if (end.Last)
                    {
                        yield return new Joint(wall, end, null, null);
                        continue;
                    }

                    // Cả nhà chép đi chỗ khác thì bản chép mang cùng mã đoạn: ghép với đầu tường dời cùng một khoảng.
                    Vector2 shift = Tip(wall, end.AtStart) - At(end.Path[0]);
                    var pair = left.Where(o => !o.End.Last && (o.Wall.Id != wall.Id || o.End.AtStart != end.AtStart))
                        .OrderBy(o => o.Wall.Id == wall.Id ? 0 : 1).ThenBy(o => (Tip(o.Wall, o.End.AtStart) - At(end.Path[end.Path.Count - 1])).DistanceTo(shift)).ToList();
                    if (pair.Count == 0)
                    {
                        continue; // mảnh bên kia không còn
                    }

                    (Wall Wall, SharedEnd End) other = pair[0];
                    left.Remove(other);
                    yield return LengthOf(other.Wall) > LengthOf(wall) ? new Joint(other.Wall, other.End, wall, end) : new Joint(wall, end, other.Wall, other.End);
                }
            }
        }

        /// <summary>Khung bao chỗ đoạn đã bỏ — xét nhanh trước khi ghép tường (cả tầng vài trăm phòng mà chỉ sửa một phòng).</summary>
        private static WallDuplicates.Placed Place(Joint joint)
        {
            Vector2 shift = Tip(joint.Wall, joint.End.AtStart) - At(joint.End.Path[0]);
            List<WallVertex> path = joint.End.Path.Select(v => new WallVertex(v.X + shift.X, v.Y + shift.Y)).ToList();
            if (joint.Other != null)
            {
                Vector2 tip = Tip(joint.Other, joint.OtherEnd!.AtStart);
                path.Add(new WallVertex(tip.X, tip.Y));
            }

            return new WallDuplicates.Placed(new Wall { Path = path, Thickness = joint.Wall.Thickness * 2 });
        }

        /// <summary>Tường liền lại qua đoạn đã bỏ (bản mới, giữ mã tường dài hơn); null = đầu tường đã được kéo đi chỗ khác. Absorbed = mảnh bên kia đã nhập vào.</summary>
        private static (Wall Wall, bool Absorbed)? Whole(Joint joint)
        {
            Vector2 from = Tip(joint.Wall, joint.End.AtStart);
            Vector2? to = joint.Other is null ? (Vector2?)null : Tip(joint.Other, joint.OtherEnd!.AtStart);
            List<Vector2>? way = Fit(joint.End.Path, from, to);
            if (way is null && to.HasValue)
            {
                way = Fit(joint.OtherEnd!.Path, to.Value, from);
                way?.Reverse();
            }

            if (way is null)
            {
                return null;
            }

            if (joint.End.AtStart)
            {
                way.Reverse(); // theo chiều vẽ của tường
            }

            Wall between = WallStorage.Clone(joint.Wall);
            between.Id = Guid.NewGuid().ToString("D");
            between.Path = way.Select(p => new WallVertex(p.X, p.Y)).ToList();
            between.Openings.Clear();
            between.CornerFills = null;
            between.Shared = null;
            between.Host = null;
            between.NoStartCoat = between.NoEndCoat = false;
            Wall? whole = WallMerge.Merge(joint.Wall, between).Wall;
            if (whole is null)
            {
                return null;
            }

            if (joint.Other != null && !joint.Ring && WallDuplicates.Kin(whole, joint.Other) && WallMerge.Merge(whole, joint.Other).Wall is Wall both)
            {
                return (both, true);
            }

            return (whole, false);
        }

        /// <summary>
        /// Đoạn đã bỏ <paramref name="stored"/> đặt vào chỗ hai đầu tường hiện tại: dời cùng nhau → dời theo; vách bị kéo ngang, dài / ngắn lại → giữ hướng từng đoạn. null = hướng đã khác.
        /// </summary>
        private static List<Vector2>? Fit(IReadOnlyList<WallVertex> stored, Vector2 from, Vector2? to)
        {
            List<Vector2> way = stored.Select(At).ToList();
            Vector2 shift = from - way[0];
            if (!to.HasValue || (to.Value - way[way.Count - 1]).DistanceTo(shift) <= WallRegions.SnapTolerance)
            {
                way = way.Select(p => p + shift).ToList();
                way[way.Count - 1] = to ?? way[way.Count - 1];
                return way;
            }

            if (way.Count == 2)
            {
                return Along(to.Value - from, way[1] - way[0]) ? new List<Vector2> { from, to.Value } : null;
            }

            if (way.Count == 3 && new Segment2(from, from + (way[1] - way[0])).TryIntersectLines(new Segment2(to.Value, to.Value + (way[2] - way[1])), out Vector2 corner, out _, out _))
            {
                return Along(corner - from, way[1] - way[0]) && Along(to.Value - corner, way[2] - way[1]) ? new List<Vector2> { from, corner, to.Value } : null;
            }

            return null;
        }

        private static bool Along(Vector2 a, Vector2 b) => a.Length > Tolerance.Length && b.Length > Tolerance.Length && a.Dot(b) > 0 && Math.Abs(a.Cross(b)) <= AngleTolerance * a.Length * b.Length;

        // ---------- Có tường khác đứng ở đó không ----------

        /// <summary>Các tường khác đứng đúng chỗ đoạn đã bỏ: có hay không có đoạn đó thì hình trên bản vẽ cũng thế.</summary>
        private static bool Provided(IReadOnlyList<Wall> walls, Wall whole, Wall[] parts) => WallDuplicates.SameDrawing(Near(walls, whole, parts), whole, parts.ToList());

        private static List<Wall> Near(IReadOnlyList<Wall> walls, Wall whole, Wall[] parts) =>
            WallDuplicates.Near(whole, walls.Where(w => parts.All(p => p.Id != w.Id)));

        /// <summary>Phần thân của <paramref name="whole"/> hiện không có tường nào phủ.</summary>
        private static List<SourcedLoop> Missing(IReadOnlyList<Wall> walls, Wall whole, Wall[] parts)
        {
            List<Wall> near = Near(walls, whole, parts);
            return WallRegionFree.Regions(WallDuplicates.Bodies(near.Concat(new[] { whole })), WallDuplicates.Bodies(near.Concat(parts)), out List<SourcedRegion> missing)
                ? missing.Where(WallRegionFree.Real).SelectMany(r => new[] { r.Outer }.Concat(r.Holes)).ToList()
                : new List<SourcedLoop>();
        }

        /// <summary><paramref name="wall"/> phủ (một phần) chỗ <paramref name="missing"/>.</summary>
        private static bool Covers(Wall wall, List<SourcedLoop> missing)
        {
            double Area(List<SourcedRegion> regions) => regions.Sum(r => r.Area);
            return missing.Count > 0 && !wall.IsFree && WallRegionFree.Regions(missing, new List<SourcedLoop>(), out List<SourcedRegion> all)
                && WallRegionFree.Regions(missing, WallDuplicates.Bodies(new[] { wall }), out List<SourcedRegion> rest) && Area(all) - Area(rest) > wall.Thickness * WallSplit.MinPieceLength;
        }

        /// <summary><paramref name="wall"/> còn đi tiếp ra ngoài <paramref name="whole"/> (cả một phòng), không phải chỉ là cái vách.</summary>
        private static bool Beyond(Wall wall, Wall whole) => WallRegionFree.Regions(WallDuplicates.Bodies(new[] { wall }), WallDuplicates.Bodies(new[] { whole }), out List<SourcedRegion> rest)
            && rest.Where(WallRegionFree.Real).Sum(r => r.Area) > wall.Thickness * Math.Max(wall.Thickness, WallSplit.MinPieceLength) * 1.5;

        /// <summary>Cửa của <paramref name="walls"/> nằm trên đoạn vừa lấy lại <paramref name="missing"/> (thỏa <paramref name="wanted"/>) → sang <paramref name="host"/>.</summary>
        private static void TakeAll(IEnumerable<Wall> walls, Wall host, List<SourcedLoop> missing, Func<WallOpening, bool>? wanted = null)
        {
            foreach (Wall from in walls.Where(w => w.Openings.Count > 0 && Covers(w, missing)).ToList())
            {
                foreach (WallOpening opening in from.Openings.Where(o => host.Openings.All(x => x.Id != o.Id) && (wanted is null || wanted(o))).ToList())
                {
                    Take(from, opening, host, missing);
                }
            }
        }

        /// <summary>Cửa <paramref name="opening"/> của <paramref name="from"/> nằm trên đoạn vừa lấy lại → sang <paramref name="host"/>, đúng chỗ, đúng bản lề và phía mở.</summary>
        private static void Take(Wall from, WallOpening opening, Wall host, List<SourcedLoop> missing)
        {
            WallPathFrame here = WallGripRules.FrameOf(from), there = WallGripRules.FrameOf(host);
            if (!here.Locate(opening.Station, out int segment, out double at))
            {
                return;
            }

            Vector2 middle = here.PointAt(segment, at, from.CenterOffset);
            double station = there.Project(middle, out _);
            if (!missing.Any(l => PolygonClip.Contains(l.Points, middle)) || !there.Locate(station, out int on, out _))
            {
                return;
            }

            bool same = here.Direction(segment).Dot(there.Direction(on)) > 0;
            Wall source = from;
            if (!same)
            {
                source = WallStorage.Clone(from);
                WallMerge.Reverse(source); // bản lề, phía mở đọc theo chiều tường nhận
            }

            WallOpening copy = source.Openings.First(o => o.Id == opening.Id).Clone();
            copy.Station = station;
            host.Openings.Add(copy);
            if (WallValidator.Validate(host).Count > 0)
            {
                host.Openings.Remove(copy); // không đủ chỗ
            }
        }

        // ---------- Điểm, đường ----------

        private static Vector2 At(WallVertex vertex) => new Vector2(vertex.X, vertex.Y);

        private static Vector2 Tip(Wall wall, bool atStart) => At(wall.Path[atStart ? 0 : wall.Path.Count - 1]);

        private static double LengthOf(Wall wall) => WallGripRules.FrameOf(wall).Total;

        /// <summary>Bỏ các đỉnh nằm giữa hai đoạn thẳng hàng.</summary>
        private static List<WallVertex> Straight(IEnumerable<WallVertex> path) => WallMerge.RemoveStraightJoints(path.Select(v => new WallVertex(v.X, v.Y)).ToList(), false);
    }
}
