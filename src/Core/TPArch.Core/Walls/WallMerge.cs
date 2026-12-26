using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả gộp / bo góc tường: tường mới (null khi lỗi), lỗi, lưu ý.</summary>
    public sealed class WallEditResult
    {
        public Wall? Wall { get; internal set; }

        public string Error { get; internal set; } = string.Empty;

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Wall != null && Error.Length == 0;

        internal static WallEditResult Fail(string error) => new WallEditResult { Error = error };
    }

    /// <summary>Kết quả nối nhiều tường (<see cref="WallMerge.MergeAll"/>).</summary>
    public sealed class JoinAllResult
    {
        /// <summary>Tường sau khi nối (mã của tường gốc).</summary>
        public Wall? Wall { get; internal set; }

        /// <summary>Mã các tường đã nối vào tường gốc.</summary>
        public List<string> Joined { get; } = new List<string>();

        /// <summary>Số tường không nối được (không chạm đầu / khác kiểu).</summary>
        public int Skipped { get; internal set; }

        public List<string> Notes { get; } = new List<string>();

        public string Error { get; internal set; } = string.Empty;

        public bool Ok => Wall != null && Error.Length == 0;
    }

    /// <summary>
    /// Gộp hai tường nối đầu nhau thành MỘT tường (spec walls/wall-split.md mục "Gộp", ngược với <see cref="WallSplit"/>): cùng kiểu / dày / tầng, hai đầu
    /// chạm nhau (≤ <see cref="EndTolerance"/>). Đi ngược chiều nhau → đảo tường thứ hai (giữ đúng phía thân tường, trát, hướng mở cửa). Đỉnh nối thẳng hàng
    /// (hai đoạn thẳng cùng phương) bỏ đi → một đoạn thẳng. Hai đầu còn lại chạm nhau → tường kín. Cửa giữ vị trí thật. Tường gộp giữ mã của tường thứ nhất.
    /// Lệnh Gộp tường (<see cref="MergeAll"/>) còn nối hai đầu chưa chạm hẳn mà trên bản vẽ đã liền thành góc L (cùng luật với <see cref="WallJoiner"/>), hai tường vẽ theo hai mép khác nhau.
    /// Thuần — test <c>WallMergeCornerTests</c>.
    /// </summary>
    public static class WallMerge
    {
        /// <summary>Hai đầu tường coi là chạm nhau (mm).</summary>
        public const double EndTolerance = 5;

        public static WallEditResult Merge(Wall first, Wall second) => Merge(first, second, null, false);

        /// <param name="link">Đầu nào của tường thứ nhất nối đầu nào của tường thứ hai (true = đầu đầu) — đã biết trên bản vẽ hai đầu đó liền nhau: kéo hai đường vẽ tới góc, đưa hai mép khác nhau về cùng
        /// một mép (thân tường đứng yên). null = tự tìm, đòi hai đầu chạm nhau.</param>
        /// <param name="close">Hai đầu còn lại cũng liền nhau → tường kín.</param>
        private static WallEditResult Merge(Wall first, Wall second, (bool FirstStart, bool SecondStart)? link, bool close)
        {
            if (first is null || second is null)
            {
                throw new ArgumentNullException(first is null ? nameof(first) : nameof(second));
            }

            if (first.Closed || second.Closed)
            {
                return WallEditResult.Fail("Tường kín không gộp được — tách ra trước (✂ Tách tường).");
            }

            if (first.IsFree || second.IsFree)
            {
                return WallEditResult.Fail(WallFree.NotEditable);
            }

            if (first.Id == second.Id)
            {
                return WallEditResult.Fail("Hai lần chọn cùng một tường.");
            }

            if (!string.Equals(first.TypeId ?? string.Empty, second.TypeId ?? string.Empty, StringComparison.Ordinal)
                || Math.Abs(first.Thickness - second.Thickness) > Tolerance.Length)
            {
                return WallEditResult.Fail("Hai tường khác kiểu / khác bề dày — đổi cho cùng kiểu rồi gộp.");
            }

            if (!string.Equals(first.LevelId ?? string.Empty, second.LevelId ?? string.Empty, StringComparison.Ordinal))
            {
                return WallEditResult.Fail("Hai tường thuộc hai tầng khác nhau.");
            }

            Wall a = WallStorage.Clone(first);
            Wall b = WallStorage.Clone(second);
            a.Path = WallPath.Clean(a.Path, false);
            b.Path = WallPath.Clean(b.Path, false);
            if (a.Path.Count < 2 || b.Path.Count < 2)
            {
                return WallEditResult.Fail("Tường không có đường vẽ.");
            }

            // Ghép cuối a → đầu b: đảo a / b cho khớp.
            bool swapped = false, reshaped = false;
            bool Joins(bool aStart, bool bStart) => link is (bool one, bool two) ? one == aStart && two == bStart : Near(aStart ? Start(a) : End(a), bStart ? Start(b) : End(b));
            if (Joins(true, false) && !Joins(false, true))
            {
                (a, b) = (b, a);
                swapped = true;
            }
            else if (Joins(false, false))
            {
                Reverse(b);
            }
            else if (Joins(true, true))
            {
                Reverse(a);
            }
            else if (!Joins(false, true))
            {
                return WallEditResult.Fail(NotTouching);
            }

            // Tâm cửa (toạ độ thật, trên tim tường) trước khi gộp.
            var centers = new List<(WallOpening Opening, Vector2? Point)>();
            foreach (Wall w in new[] { a, b })
            {
                WallPathFrame frame = WallGripRules.FrameOf(w);
                centers.AddRange(w.Openings.Select(o => (o, WallGripRules.PointAtStation(frame, o.Station, w.CenterOffset))));
            }

            const string otherSide = "Hai tường đặt thân khác phía đường vẽ (mép trái / tim / phải, lệch tim) — chỉnh cho giống rồi gộp.";
            if (Math.Abs(a.LeftFaceOffset - b.LeftFaceOffset) > Tolerance.Length)
            {
                reshaped = link != null && (swapped ? SameEdge(a, b) || SameEdge(b, a) : SameEdge(b, a) || SameEdge(a, b)); // tường gốc giữ mép của nó
                if (!reshaped)
                {
                    return WallEditResult.Fail(otherSide);
                }
            }

            if (!Near(End(a), Start(b)))
            {
                if (!(Crossing(a, false, b, true) is Vector2 corner))
                {
                    return WallEditResult.Fail(otherSide);
                }

                Put(a, false, corner);
                Put(b, true, corner);
                reshaped = true;
            }

            var result = new WallEditResult();
            if (Math.Abs(a.Height - b.Height) > Tolerance.Length || a.HeightMode != b.HeightMode)
            {
                result.Notes.Add("Hai tường cao khác nhau — tường gộp lấy cao của tường thứ nhất.");
            }

            Wall merged = WallStorage.Clone(first);
            merged.Justification = a.Justification;
            merged.AxisOffset = a.AxisOffset;
            merged.Finishes = a.Finishes;
            var path = a.Path.Select(v => new WallVertex(v.X, v.Y, v.Bulge)).ToList();
            path[path.Count - 1].Bulge = b.Path[0].Bulge;
            path.AddRange(b.Path.Skip(1).Select(v => new WallVertex(v.X, v.Y, v.Bulge)));
            merged.Path = path;
            merged.Closed = false;
            if (close && path.Count > 3 && !Near(Start(merged), End(merged)) && Crossing(merged, false, merged, true) is Vector2 last)
            {
                Put(merged, true, last); // hai đầu còn lại cũng gặp nhau thành góc: tường kín
                Put(merged, false, last);
                reshaped = true;
            }

            merged.Closed = path.Count > 3 && Near(Start(merged), End(merged));
            if (merged.Closed)
            {
                path.RemoveAt(path.Count - 1);
            }

            merged.Path = WallPath.Clean(RemoveStraightJoints(path, merged.Closed), merged.Closed);
            merged.Joins = new WallJoins();
            merged.Openings = new List<WallOpening>();
            merged.NoStartCoat = !merged.Closed && a.NoStartCoat;
            merged.NoEndCoat = !merged.Closed && b.NoEndCoat;
            merged.CornerFills = null;
            if (!merged.Closed)
            {
                foreach (CornerFill fill in (a.CornerFills ?? new List<CornerFill>()).Where(f => f.AtStart)
                    .Concat((b.CornerFills ?? new List<CornerFill>()).Where(f => !f.AtStart)))
                {
                    merged.SetFill(fill.AtStart, fill.Left, fill.Clone());
                }
            }

            merged.Shared = null;
            if (!merged.Closed)
            {
                merged.SetShared(true, a.SharedAt(true)?.Clone());
                merged.SetShared(false, b.SharedAt(false)?.Clone());
            }

            if (first.Host != null || second.Host != null)
            {
                merged.Host = null;
                result.Notes.Add("Tường gắn lưới — tường gộp bỏ gắn (không đi theo khi sửa lưới).");
            }

            WallPathFrame after = WallGripRules.FrameOf(merged);
            foreach ((WallOpening opening, Vector2? point) in centers)
            {
                if (point.HasValue)
                {
                    opening.Station = after.Project(point.Value, out _);
                    merged.Openings.Add(opening);
                }
            }

            if (reshaped && WallValidator.Validate(merged) is { Count: > 0 } errors)
            {
                return WallEditResult.Fail("Gộp lại thì tường không hợp lệ: " + errors[0]);
            }

            result.Wall = merged;
            return result;
        }

        private const string NotTouching = "Hai tường không nối đầu nhau (đầu tường phải chạm nhau).";

        /// <summary>
        /// Trên bản vẽ hai đầu này có liền nhau không: đường vẽ chạm nhau; hoặc góc L <see cref="WallJoiner"/> vẽ liền (hai đường vẽ cắt nhau cách mỗi đầu không quá một bề dày, lệch hướng trên 15°);
        /// hoặc hai tường thẳng hàng, tim chạm tim (vẽ theo hai mép khác nhau).
        /// </summary>
        private static bool Meets(Wall a, bool aStart, Wall b, bool bStart)
        {
            Vector2 aEnd = aStart ? Start(a) : End(a), bEnd = bStart ? Start(b) : End(b);
            if (Near(aEnd, bEnd))
            {
                return true;
            }

            if (!(EndSegment(a, aStart) is Segment2 p) || !(EndSegment(b, bStart) is Segment2 q))
            {
                return false;
            }

            if (Math.Abs(p.Direction.Cross(q.Direction)) < WallJoiner.ParallelSine)
            {
                Segment2 pc = p.Offset(a.CenterOffset), qc = q.Offset(b.CenterOffset);
                return Near(aStart ? pc.Start : pc.End, bStart ? qc.Start : qc.End);
            }

            double reach = Math.Max(a.Thickness, b.Thickness) + Tolerance.Length;
            return aEnd.DistanceTo(bEnd) <= a.Thickness + b.Thickness && Crossing(a, aStart, b, bStart) is Vector2 corner && corner.DistanceTo(aEnd) <= reach && corner.DistanceTo(bEnd) <= reach;
        }

        /// <summary>Chỗ hai đường vẽ (kéo dài đoạn đầu / cuối) cắt nhau; null: song song, đoạn cuối là cung, hoặc phải cắt mất cả đoạn.</summary>
        private static Vector2? Crossing(Wall a, bool aStart, Wall b, bool bStart)
        {
            if (!(EndSegment(a, aStart) is Segment2 p) || !(EndSegment(b, bStart) is Segment2 q) || !p.TryIntersectLines(q, out Vector2 corner, out _, out _))
            {
                return null;
            }

            bool Keeps(Segment2 s, bool start) => (corner - (start ? s.End : s.Start)).Dot(start ? s.Direction * -1 : s.Direction) > Tolerance.Length;
            return Keeps(p, aStart) && Keeps(q, bStart) ? corner : (Vector2?)null;
        }

        /// <summary>Đoạn đầu / cuối của đường vẽ (theo chiều vẽ); null nếu là cung.</summary>
        private static Segment2? EndSegment(Wall wall, bool atStart)
        {
            int k = atStart ? 0 : wall.Path.Count - 2;
            return Math.Abs(wall.Path[k].Bulge) > WallPath.StraightBulge
                ? (Segment2?)null
                : new Segment2(new Vector2(wall.Path[k].X, wall.Path[k].Y), new Vector2(wall.Path[k + 1].X, wall.Path[k + 1].Y));
        }

        private static void Put(Wall wall, bool atStart, Vector2 point)
        {
            WallVertex vertex = wall.Path[atStart ? 0 : wall.Path.Count - 1];
            vertex.X = point.X;
            vertex.Y = point.Y;
        }

        /// <summary>Đổi đường vẽ của <paramref name="wall"/> sang cùng mép với <paramref name="like"/> mà thân tường đứng yên. Đường vẽ có cung → false (không đổi gì).</summary>
        private static bool SameEdge(Wall wall, Wall like)
        {
            if (wall.Path.Any(v => Math.Abs(v.Bulge) > WallPath.StraightBulge))
            {
                return false;
            }

            double shift = wall.LeftFaceOffset - like.LeftFaceOffset;
            wall.Path = Polyline2.Offset(wall.Path.Select(v => new Vector2(v.X, v.Y)).ToList(), false, shift, (Math.Abs(shift) * 20) + (wall.Thickness * 10)).Select(p => new WallVertex(p.X, p.Y)).ToList();
            wall.Justification = like.Justification;
            wall.AxisOffset = like.AxisOffset;
            return true;
        }

        /// <summary>
        /// Nối NHIỀU tường như lệnh JOIN của AutoCAD (gõ tắt J1, 28/10): tường đầu tiên là gốc (giữ mã), lần lượt nối mọi tường chạm đầu vào chuỗi đang có
        /// (không cần đúng thứ tự chọn). <see cref="JoinAllResult.Joined"/> = mã các tường đã nối vào (xóa block của chúng); tường không nối được giữ nguyên.
        /// </summary>
        public static JoinAllResult MergeAll(IReadOnlyList<Wall> walls)
        {
            if (walls is null || walls.Count < 2)
            {
                return new JoinAllResult { Error = "Chọn ít nhất hai tường." };
            }

            Wall merged = walls[0];
            Dictionary<string, Wall> rest = walls.Skip(1).Where(w => w != null && w.Id != merged.Id).GroupBy(w => w.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            var result = new JoinAllResult();
            string error = string.Empty;

            // Đầu nào liền đầu nào xét trên các tường LÚC ĐẦU: gộp dần thì đường vẽ dời sang mép khác, hỏi lại sẽ sai.
            Dictionary<(string Id, bool Start), (string Id, bool Start)> links = Links(new[] { merged }.Concat(rest.Values).ToList());
            (string Id, bool Start) start = (merged.Id, true), end = (merged.Id, false);
            bool progress = true;
            while (progress && !merged.Closed)
            {
                progress = false;
                foreach (bool atStart in new[] { false, true })
                {
                    if (!links.TryGetValue(atStart ? start : end, out (string Id, bool Start) other) || !rest.TryGetValue(other.Id, out Wall? next))
                    {
                        continue;
                    }

                    (string Id, bool Start) far = (other.Id, !other.Start);
                    (string Id, bool Start) left = atStart ? end : start; // đầu còn lại của chuỗi
                    WallEditResult step = Merge(merged, next, (atStart, other.Start), links.TryGetValue(far, out (string Id, bool Start) back) && back == left);
                    if (!step.Ok)
                    {
                        error = step.Error;
                        continue;
                    }

                    merged = step.Wall!;
                    result.Joined.Add(next.Id);
                    result.Notes.AddRange(step.Notes);
                    rest.Remove(next.Id);
                    (start, end) = !atStart ? (start, far) : other.Start ? (end, far) : (far, end); // nối đầu với đầu thì chuỗi bị đảo chiều
                    progress = true;
                    break;
                }
            }

            if (result.Joined.Count == 0)
            {
                result.Error = error.Length > 0 ? error : Merge(merged, walls.Last(w => w != null)).Error is { Length: > 0 } why ? why : NotTouching;
                return result;
            }

            result.Wall = merged;
            result.Skipped = rest.Count;
            return result;
        }

        /// <summary>Cặp đầu tường liền nhau (<see cref="Meets"/>); mỗi đầu đi với đầu GẦN nhất, như chỗ nối trên bản vẽ.</summary>
        private static Dictionary<(string Id, bool Start), (string Id, bool Start)> Links(IReadOnlyList<Wall> walls)
        {
            var ends = new List<(Wall Wall, bool Start, Vector2 Point)>();
            foreach (Wall wall in walls.Where(w => !w.Closed && !w.IsFree && w.Path.Count > 1))
            {
                ends.Add((wall, true, Start(wall)));
                ends.Add((wall, false, End(wall)));
            }

            var pairs = new List<(double Distance, int One, int Two)>();
            for (int i = 0; i < ends.Count; i++)
            {
                for (int j = i + 1; j < ends.Count; j++)
                {
                    double distance = ends[i].Point.DistanceTo(ends[j].Point);
                    if (ends[i].Wall.Id != ends[j].Wall.Id && distance <= ends[i].Wall.Thickness + ends[j].Wall.Thickness + EndTolerance
                        && Meets(ends[i].Wall, ends[i].Start, ends[j].Wall, ends[j].Start))
                    {
                        pairs.Add((distance, i, j));
                    }
                }
            }

            var links = new Dictionary<(string Id, bool Start), (string Id, bool Start)>();
            foreach ((double _, int one, int two) in pairs.OrderBy(p => p.Distance))
            {
                (string Id, bool Start) a = (ends[one].Wall.Id, ends[one].Start), b = (ends[two].Wall.Id, ends[two].Start);
                if (!links.ContainsKey(a) && !links.ContainsKey(b))
                {
                    links[a] = b;
                    links[b] = a;
                }
            }

            return links;
        }

        /// <summary>
        /// Đảo chiều tường mà GIỮ hình (thân tường cùng phía thật): đảo đường vẽ + mép trái ↔ phải, lệch tim đổi dấu, trát trái ↔ phải, hướng mở cửa
        /// trái ↔ phải (<see cref="WallTransform.ReversePath"/> đã đổi bản lề đầu ↔ cuối và station).
        /// </summary>
        public static void Reverse(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            WallTransform.ReversePath(wall);
            wall.Justification = wall.Justification == WallJustification.Left ? WallJustification.Right
                : wall.Justification == WallJustification.Right ? WallJustification.Left : WallJustification.Center;
            wall.AxisOffset = -wall.AxisOffset;
            WallFinish left = wall.Finishes.Left;
            wall.Finishes.Left = wall.Finishes.Right;
            wall.Finishes.Right = left;
            foreach (WallOpening opening in wall.Openings)
            {
                opening.Swing = opening.Swing == OpeningSwing.Left ? OpeningSwing.Right : OpeningSwing.Left;
            }

            foreach (CornerFill fill in wall.CornerFills ?? new List<CornerFill>())
            {
                fill.Side = fill.Left ? CornerFill.RightSide : CornerFill.LeftSide;
            }
        }

        /// <summary>Bỏ đỉnh giữa hai đoạn THẲNG cùng phương (nối thẳng hàng).</summary>
        internal static List<WallVertex> RemoveStraightJoints(List<WallVertex> path, bool closed)
        {
            var result = new List<WallVertex>(path);
            for (int i = result.Count - 1; i >= 0; i--)
            {
                if (result.Count < 3 || (!closed && (i == 0 || i == result.Count - 1)))
                {
                    continue;
                }

                WallVertex prev = result[(i - 1 + result.Count) % result.Count], v = result[i], next = result[(i + 1) % result.Count];
                if (Math.Abs(prev.Bulge) > WallPath.StraightBulge || Math.Abs(v.Bulge) > WallPath.StraightBulge)
                {
                    continue;
                }

                Vector2 u = new Vector2(v.X - prev.X, v.Y - prev.Y);
                Vector2 w = new Vector2(next.X - v.X, next.Y - v.Y);
                if (u.Length > Tolerance.Length && w.Length > Tolerance.Length && Math.Abs(u.Cross(w)) / (u.Length * w.Length) < 1e-6 && u.Dot(w) > 0)
                {
                    result.RemoveAt(i);
                }
            }

            return result;
        }

        private static Vector2 Start(Wall wall) => new Vector2(wall.Path[0].X, wall.Path[0].Y);

        private static Vector2 End(Wall wall) => new Vector2(wall.Path[wall.Path.Count - 1].X, wall.Path[wall.Path.Count - 1].Y);

        private static bool Near(Vector2 p, Vector2 q) => p.DistanceTo(q) <= EndTolerance;
    }
}
