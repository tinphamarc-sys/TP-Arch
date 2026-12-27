using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    public enum TempDimKind
    {
        /// <summary>Mặt tường chọn → mặt đối diện của tường song song gần nhất (một phía, thông thủy — mặt LỚP VỮA nếu tường có trát, người dùng 01/12).</summary>
        WallSide,

        /// <summary>Nách / vật cản phía điểm đầu tường → mép cửa.</summary>
        DoorStart,

        /// <summary>Mép cửa → nách / vật cản phía điểm cuối tường.</summary>
        DoorEnd,
    }

    /// <summary>Kích thước tạm (dim ảo) kiểu Revit khi chọn tường / cửa (R2f). Toạ độ WCS, mm.</summary>
    public sealed class TempDim
    {
        public TempDim(TempDimKind kind, Vector2 from, Vector2 to, double value, string target, int segment = 0, double labelShift = 0)
        {
            Kind = kind;
            From = from;
            To = to;
            Value = value;
            Target = target ?? string.Empty;
            Segment = segment;
            LabelShift = labelShift;
        }

        /// <summary>Số dời dọc nét (từ giữa, theo hướng From → To) để không dính số / nét dim khác (07/11). 0 = giữa nét.</summary>
        public double LabelShift { get; }

        /// <summary>Tường: đoạn (thẳng) của tường chọn mà dim đo từ đó — tường gấp khúc mỗi đoạn có dim riêng (29/10).</summary>
        public int Segment { get; }

        public TempDimKind Kind { get; }

        /// <summary>Điểm trên đối tượng đang chọn (tường: trên tim; cửa: nách).</summary>
        public Vector2 From { get; }

        public Vector2 To { get; }

        public double Value { get; }

        /// <summary>Tên đối tượng ở đầu kia (vd. "T220") — hiện trên mini panel.</summary>
        public string Target { get; }

        public Vector2 Mid => (From + To) / 2;

        public string Text => Value.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Pháp tuyến của nét dim hướng LÊN (hoặc sang TRÁI khi dim đứng) — mọi số nằm cùng một phía của nét.</summary>
        public Vector2 UpNormal
        {
            get
            {
                Vector2 along = To - From;
                if (along.Length < 1e-6)
                {
                    return Vector2.UnitY;
                }

                Vector2 n = along.Normalized().PerpendicularLeft();
                return n.Y < -1e-9 || (Math.Abs(n.Y) <= 1e-9 && n.X > 0) ? -n : n;
            }
        }

        /// <summary>Chỗ ghi số (tâm chữ) — cũng là chỗ đặt ô nhập số. Chữ cao 0,85 × <paramref name="textHeight"/>, tâm cách nét 0,9 × cao chữ.</summary>
        public Vector2 LabelPoint(double textHeight)
        {
            Vector2 along = To - From;
            Vector2 shift = along.Length < 1e-6 ? Vector2.Zero : along.Normalized() * LabelShift;
            return Mid + shift + (UpNormal * textHeight * 0.9);
        }
    }

    /// <summary>
    /// Kích thước tạm + dời theo kích thước (R2f, spec docs/specs/walls/temp-dims.md). Thuần — lớp AutoCAD chỉ vẽ và nhận số.
    /// Tường: chỉ tường THẲNG một đoạn có dim tạm / dời song song (tường gấp khúc: dùng grip đỉnh).
    /// </summary>
    public static class TempDimRules
    {
        /// <summary>Hai tường coi là song song khi lệch góc dưới 1°.</summary>
        private const double ParallelSine = 0.0175;

        /// <summary>Tim thân tường (đường vẽ dời theo lệch tim) — chỉ khi tường thẳng một đoạn, không kín.</summary>
        public static bool TryAxis(Wall wall, out Segment2 axis)
        {
            axis = default;
            if (wall is null || wall.Closed)
            {
                return false;
            }

            IReadOnlyList<Vector2> points = Polyline2.RemoveDuplicates(wall.Points, false);
            if (points.Count != 2)
            {
                return false;
            }

            axis = new Segment2(points[0], points[1]).Offset(wall.CenterOffset);
            return !axis.IsDegenerate;
        }

        /// <summary>Cao chữ dim tạm mặc định khi người gọi không biết (mm bản vẽ).</summary>
        public const double DefaultTextHeight = 100;

        /// <summary>
        /// Dim tạm của tường: mỗi ĐOẠN thẳng, mỗi phía (trái / phải) một dim THÔNG THỦY giữa mặt đoạn đó và mặt đối diện của tường SONG SONG gần nhất
        /// có phần chồng theo chiều dài — kể cả đoạn khác của chính tường (phòng kín, chữ U). Tường có cung: không có dim. Mặt = MẶT LỚP VỮA khi phía đó có trát
        /// (người dùng chốt 01/12: "dim ảo giữa các tường sẽ chỉnh thành khoảng cách giữa các lớp vữa nếu là tường có lớp vữa" — cùng ý quy chuẩn dim mục 30), không trát = mặt lõi.
        /// Vị trí dim TỰ XẾP (07/11, ảnh "dim đè tường", "dính chữ"): không cắt thân tường nào (chừa 1,5 × cao chữ), số không chạm số / nét dim khác, ưu tiên
        /// THẲNG HÀNG với dim cùng phương đã đặt, rồi giữa đoạn; hai dim của một đoạn chung một đường (29/10). Dim trùng của tường kín (đoạn k → j và j → k) chỉ giữ một.
        /// Thứ tự: theo đoạn, trong đoạn trái trước phải sau (cố định — lệnh dời dùng chỉ số này).
        /// </summary>
        public static List<TempDim> WallDims(Wall selected, IEnumerable<Wall> others, double textHeight = DefaultTextHeight)
        {
            var result = new List<TempDim>();
            if (selected is null || selected.Path.Any(v => Math.Abs(v.Bulge) > 1e-9))
            {
                return result;
            }

            double h = textHeight > 0 ? textHeight : DefaultTextHeight;
            List<Segment2> own = AxisSegments(selected).ToList();
            var obstacles = new List<Obstacle>();
            foreach (Wall other in others ?? Enumerable.Empty<Wall>())
            {
                if (other is null || ReferenceEquals(other, selected) || string.Equals(other.Id, selected.Id, StringComparison.Ordinal))
                {
                    continue;
                }

                obstacles.AddRange(AxisSegments(other).Select(s => new Obstacle(s, other.Name, other.Thickness, -1, FinishOn(other, true), FinishOn(other, false))));
            }

            obstacles.AddRange(own.Select((s, i) => new Obstacle(s, selected.Name, selected.Thickness, i, FinishOn(selected, true), FinishOn(selected, false))));
            var candidates = new List<DimCandidate>();
            for (int k = 0; k < own.Count; k++)
            {
                foreach (DimCandidate candidate in SegmentCandidates(selected, own, k, obstacles, h * 1.5))
                {
                    // Tường kín / chữ U: dim đoạn k → đoạn j trùng dim đoạn j → đoạn k đã có → bỏ.
                    bool duplicate = candidate.TargetOwn >= 0 && candidates.Any(c => c.Segment == candidate.TargetOwn && c.TargetOwn == k
                        && Math.Abs(c.Value - candidate.Value) < 1);
                    if (!duplicate)
                    {
                        candidates.Add(candidate);
                    }
                }
            }

            return TempDimLayout.Place(candidates, h);
        }

        /// <summary>Thân một đoạn tường (tim + bề dày) — vật cản / đích của dim tạm.</summary>
        private sealed class Obstacle
        {
            public Obstacle(Segment2 axis, string name, double thickness, int ownIndex, double leftFinish = 0, double rightFinish = 0)
            {
                Axis = axis;
                Name = name ?? string.Empty;
                Thickness = thickness;
                OwnIndex = ownIndex;
                LeftFinish = leftFinish;
                RightFinish = rightFinish;
            }

            /// <summary>Dày lớp vữa mặt trái / phải (theo chiều vẽ của tường) — 0 khi không trát.</summary>
            public double LeftFinish { get; }

            public double RightFinish { get; }

            /// <summary>Khoảng từ tim tới mặt ngoài cùng (lõi + vữa) ở phía có điểm <paramref name="toward"/>.</summary>
            public double FaceToward(Vector2 toward) =>
                (Thickness / 2) + ((toward - Axis.Start).Dot(Axis.LeftNormal) >= 0 ? LeftFinish : RightFinish);

            public Segment2 Axis { get; }

            public string Name { get; }

            public double Thickness { get; }

            /// <summary>Chỉ số đoạn nếu là đoạn của chính tường chọn; −1 = tường khác.</summary>
            public int OwnIndex { get; }
        }

        private static IEnumerable<DimCandidate> SegmentCandidates(Wall selected, List<Segment2> own, int k, List<Obstacle> obstacles, double clearance)
        {
            Segment2 axis = own[k];
            Vector2 dir = axis.Direction;
            Vector2 normal = axis.LeftNormal;
            double length = axis.Length;
            (double Dist, double Lo, double Hi, Obstacle Target, double Face)? left = null;
            (double Dist, double Lo, double Hi, Obstacle Target, double Face)? right = null;
            double ownLeft = (selected.Thickness / 2) + FinishOn(selected, true), ownRight = (selected.Thickness / 2) + FinishOn(selected, false);
            int count = own.Count;
            foreach (Obstacle other in obstacles)
            {
                // Đoạn của chính tường: bỏ chính nó và hai đoạn liền kề (chạm nhau ở góc).
                if (other.OwnIndex >= 0 && (other.OwnIndex == k || Math.Abs(other.OwnIndex - k) == 1
                    || (selected.Closed && Math.Abs(other.OwnIndex - k) == count - 1)))
                {
                    continue;
                }

                Segment2 segment = other.Axis;
                if (segment.IsDegenerate || Math.Abs(dir.Cross(segment.Direction)) > ParallelSine)
                {
                    continue;
                }

                double a = (segment.Start - axis.Start).Dot(dir);
                double b = (segment.End - axis.Start).Dot(dir);
                double lo = Math.Max(0, Math.Min(a, b));
                double hi = Math.Min(length, Math.Max(a, b));
                if (hi - lo < 1)
                {
                    continue;
                }

                double dist = (segment.Start - axis.Start).Dot(normal);
                if (Math.Abs(dist) < 1)
                {
                    continue;
                }

                // Khoảng thông thủy giữa hai mặt đối diện (mặt lớp vữa nếu có trát) phải > 0.
                double face = other.FaceToward(axis.Start + (dir * ((lo + hi) / 2)));
                if (Math.Abs(dist) - (dist > 0 ? ownLeft : ownRight) - face <= 0.5)
                {
                    continue;
                }

                var hit = (Dist: dist, Lo: lo, Hi: hi, Target: other, Face: face);
                if (dist > 0 && (left is null || dist < left.Value.Dist))
                {
                    left = hit;
                }
                else if (dist < 0 && (right is null || dist > right.Value.Dist))
                {
                    right = hit;
                }
            }

            foreach (var side in new[] { left, right })
            {
                if (!side.HasValue)
                {
                    continue;
                }

                // Dim giữa hai MẶT đối diện (góp ý 20/10): từ mặt tường chọn tới mặt tường kia, không phải tim — tim; mặt lớp vữa khi có trát (01/12).
                double sign = Math.Sign(side.Value.Dist);
                double fromOffset = sign * (sign > 0 ? ownLeft : ownRight);
                double toOffset = side.Value.Dist - (sign * side.Value.Face);
                List<(double A, double B)> free = FreeStations(axis, side.Value.Lo, side.Value.Hi, fromOffset, toOffset, obstacles, k, side.Value.Target, clearance);
                yield return new DimCandidate(k, axis, fromOffset, toOffset, side.Value.Target.Name, side.Value.Target.OwnIndex,
                    side.Value.Lo, side.Value.Hi, free);
            }
        }

        /// <summary>
        /// Khoảng TỰ DO dọc đoạn (station) cho dim đo giữa hai mặt <paramref name="fromOffset"/> → <paramref name="toOffset"/> (theo pháp tuyến trái): phần chồng
        /// [<paramref name="lo"/>, <paramref name="hi"/>] trừ chỗ thân tường khác (mọi phương, kể cả đoạn kề của chính tường) cắt vào dải đo, nới <paramref name="clearance"/>.
        /// </summary>
        private static List<(double A, double B)> FreeStations(Segment2 axis, double lo, double hi, double fromOffset, double toOffset, List<Obstacle> obstacles,
            int self, Obstacle target, double clearance)
        {
            Vector2 dir = axis.Direction;
            Vector2 normal = axis.LeftNormal;
            double stripLo = Math.Min(fromOffset, toOffset);
            double stripHi = Math.Max(fromOffset, toOffset);
            var free = new List<(double A, double B)> { (lo, hi) };
            foreach (Obstacle other in obstacles)
            {
                if (ReferenceEquals(other, target) || other.OwnIndex == self || other.Axis.IsDegenerate)
                {
                    continue;
                }

                // Thân = tim ± dày/2, nới dày/2 ở hai đầu (phần góc nối).
                Vector2 u = other.Axis.Direction;
                Vector2 v = u.PerpendicularLeft() * (other.Thickness / 2);
                Vector2 e = u * (other.Thickness / 2);
                Vector2[] corners =
                {
                    other.Axis.Start - e + v, other.Axis.Start - e - v, other.Axis.End + e + v, other.Axis.End + e - v,
                };
                double nMin = corners.Min(c => (c - axis.Start).Dot(normal));
                double nMax = corners.Max(c => (c - axis.Start).Dot(normal));
                if (Math.Min(nMax, stripHi) - Math.Max(nMin, stripLo) <= 1)
                {
                    continue; // không cắt vào dải đo (chạm mép = không tính)
                }

                double aMin = corners.Min(c => (c - axis.Start).Dot(dir)) - clearance;
                double aMax = corners.Max(c => (c - axis.Start).Dot(dir)) + clearance;
                free = Subtract(free, aMin, aMax);
                if (free.Count == 0)
                {
                    break;
                }
            }

            return free;
        }

        private static List<(double A, double B)> Subtract(List<(double A, double B)> intervals, double cutLo, double cutHi)
        {
            var result = new List<(double A, double B)>();
            foreach ((double a, double b) in intervals)
            {
                if (cutHi <= a || cutLo >= b)
                {
                    result.Add((a, b));
                    continue;
                }

                if (cutLo > a)
                {
                    result.Add((a, cutLo));
                }

                if (cutHi < b)
                {
                    result.Add((cutHi, b));
                }
            }

            return result;
        }

        /// <summary>
        /// Dim tạm của cửa: nách / vật cản phía điểm đầu → mép cửa, mép cửa → nách phía điểm cuối (<paramref name="lower"/>,
        /// <paramref name="upper"/> = khoảng trống chứa cửa, từ OpeningPlacementSolver.TryGap). Vẽ ở <paramref name="offset"/> so với đường vẽ.
        /// </summary>
        public static List<TempDim> DoorDims(WallPathFrame frame, WallOpening opening, double lower, double upper, double offset)
        {
            var result = new List<TempDim>();
            Vector2? lo = WallGripRules.PointAtStation(frame, lower, offset);
            Vector2? start = WallGripRules.PointAtStation(frame, opening.Start, offset);
            Vector2? end = WallGripRules.PointAtStation(frame, opening.End, offset);
            Vector2? hi = WallGripRules.PointAtStation(frame, upper, offset);
            if (lo.HasValue && start.HasValue)
            {
                result.Add(new TempDim(TempDimKind.DoorStart, lo.Value, start.Value, Math.Max(0, opening.Start - lower), "nách đầu"));
            }

            if (end.HasValue && hi.HasValue)
            {
                result.Add(new TempDim(TempDimKind.DoorEnd, end.Value, hi.Value, Math.Max(0, upper - opening.End), "nách cuối"));
            }

            return result;
        }

        /// <summary>Dời tường chọn để dim tường thành <paramref name="value"/>: vector dời (vuông góc tường).</summary>
        public static Vector2 WallMoveFor(TempDim dim, double value)
        {
            if (dim is null || dim.Value <= 0)
            {
                return Vector2.Zero;
            }

            Vector2 toward = (dim.To - dim.From) / dim.Value; // về phía tường kia
            return toward * (dim.Value - value);
        }

        /// <summary>Station tâm cửa mới để dim cửa thành <paramref name="value"/>.</summary>
        public static double DoorStationFor(TempDim dim, WallOpening opening, double lower, double upper, double value) =>
            dim.Kind == TempDimKind.DoorStart
                ? lower + value + (opening.Width / 2)
                : upper - value - (opening.Width / 2);

        /// <summary>Làm tròn theo bước nhảy (bước ≤ 0 = không làm tròn).</summary>
        public static double Snap(double value, double step) => step > 0 ? Math.Round(value / step) * step : value;

        /// <summary>Dời mọi đỉnh của tường.</summary>
        public static void Translate(Wall wall, Vector2 delta)
        {
            for (int i = 0; i < wall.Path.Count; i++)
            {
                WallVertex v = wall.Path[i];
                wall.Path[i] = new WallVertex(v.X + delta.X, v.Y + delta.Y, v.Bulge);
            }

            WallFree.Transform(wall, p => p + delta);
        }

        /// <summary>
        /// Đầu tường KHÁC đang nối vào tường <paramref name="moved"/> (góc L, chữ T): đỉnh đầu / cuối của tường hở nằm trên thân tường
        /// (cách tim ≤ nửa bề dày + 1, trong chiều dài + bề dày). Dời tường thì kéo các đầu này theo để không hở chỗ nối. Hai phòng chung vách: phòng cắt hở ở vách chỉ đi theo khi dời
        /// đúng cái vách; dời cạnh thẳng hàng của phòng bên thì đứng yên (<see cref="WallShares.Restore"/> lấp lại đoạn vách hở ra).
        /// </summary>
        public static List<(Wall Wall, int Vertex)> AttachedEnds(Wall moved, IEnumerable<Wall> others) =>
            TryAxis(moved, out Segment2 axis) ? AttachedEnds(moved, axis, others) : new List<(Wall, int)>();

        /// <summary>Như trên, theo một đoạn đường vẽ <paramref name="drawn"/> của tường (tường nhiều đoạn — dời một đoạn).</summary>
        private static List<(Wall Wall, int Vertex)> AttachedEnds(Wall moved, Segment2 drawn, IEnumerable<Wall> others)
        {
            var result = new List<(Wall, int)>();
            Segment2 axis = drawn.Offset(moved.CenterOffset);
            if (TryAxis(moved, out Segment2 straight))
            {
                axis = straight;
            }

            Vector2 dir = axis.Direction;
            double reach = (moved.Thickness / 2) + 1;
            foreach (Wall other in others ?? Enumerable.Empty<Wall>())
            {
                if (other is null || other.Closed || other.Path.Count < 2 || string.Equals(other.Id, moved.Id, StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (int index in new[] { 0, other.Path.Count - 1 })
                {
                    var p = new Vector2(other.Path[index].X, other.Path[index].Y);
                    if (other.SharedAt(index == 0) != null)
                    {
                        WallVertex next = other.Path[index == 0 ? 1 : index - 1];
                        Vector2 own = new Vector2(next.X, next.Y) - p;
                        if (own.Length > Tolerance.Length && Math.Abs(own.Cross(dir)) <= 0.01 * own.Length)
                        {
                            continue;
                        }
                    }

                    double along = (p - axis.Start).Dot(dir);
                    double across = Math.Abs((p - axis.Start).Dot(axis.LeftNormal));
                    double margin = other.Thickness + moved.Thickness;
                    if (across <= reach + (other.Thickness / 2) && along >= -margin && along <= axis.Length + margin)
                    {
                        result.Add((other, index));
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Dời tường + kéo theo đầu các tường nối vào. Trả về các tường khác đã đổi. <paramref name="segment"/> ≥ 0 với tường nhiều đoạn (dim tạm của một đoạn,
        /// 29/10): chỉ dời ĐOẠN đó song song — hai đỉnh của nó trượt dọc đoạn liền kề (giữ hướng đoạn kề, chỉ dài / ngắn lại), đỉnh đầu tường hở dời thẳng;
        /// kéo theo đầu tường khác nối vào đoạn đó.
        /// </summary>
        public static List<Wall> MoveWall(Wall moved, Vector2 delta, IEnumerable<Wall> others, int segment = -1)
        {
            int segments = moved.Closed ? moved.Path.Count : moved.Path.Count - 1;
            if (segment >= 0 && segments > 1 && segment < segments)
            {
                return MoveSegment(moved, segment, delta, others);
            }

            List<(Wall Wall, int Vertex)> attached = AttachedEnds(moved, others);
            Translate(moved, delta);
            var changed = new List<Wall>();
            foreach (var entry in attached)
            {
                WallVertex v = entry.Wall.Path[entry.Vertex];
                WallGripRules.MoveVertex(entry.Wall, entry.Vertex, new Vector2(v.X + delta.X, v.Y + delta.Y));
                if (!changed.Contains(entry.Wall))
                {
                    changed.Add(entry.Wall);
                }
            }

            return changed;
        }

        private static List<Wall> MoveSegment(Wall moved, int segment, Vector2 delta, IEnumerable<Wall> others)
        {
            int n = moved.Path.Count;
            Vector2 V(int i) => new Vector2(moved.Path[((i % n) + n) % n].X, moved.Path[((i % n) + n) % n].Y);
            var axis = new Segment2(V(segment), V(segment + 1));
            List<(Wall Wall, int Vertex)> attached = axis.IsDegenerate ? new List<(Wall, int)>() : AttachedEnds(moved, axis, others);

            double move = delta.Length;
            var targets = new List<(int Index, Vector2 Point)>();
            foreach ((int index, int neighbour) in new[] { (segment, segment - 1), (segment + 1, segment + 2) })
            {
                Vector2 p = V(index);
                bool openEnd = !moved.Closed && (index == 0 || index == n - 1);
                Vector2 target = p + delta;
                if (!openEnd && move > Tolerance.Length)
                {
                    Vector2 along = p - V(neighbour);
                    if (along.Length > Tolerance.Length)
                    {
                        Vector2 u = along.Normalized();
                        double cos = u.Dot(delta / move);
                        if (Math.Abs(cos) > 0.1)
                        {
                            target = p + (u * (move / cos));
                        }
                    }
                }

                targets.Add((((index % n) + n) % n, target));
            }

            // Hai đỉnh dời CÙNG LÚC: cửa trên đoạn dời đi theo đoạn, cửa ở đoạn khác đứng nguyên trên bản vẽ (dời từng đỉnh thì giữa chừng đoạn bị xiên, cửa trượt dọc tường — 26/12).
            WallPathFrame before = WallGripRules.FrameOf(moved);
            List<(WallOpening Opening, Vector2? Point)> centers = moved.Openings.Select(o => (o, WallGripRules.PointAtStation(before, o.Station))).ToList();
            foreach ((int index, Vector2 point) in targets)
            {
                WallGripRules.MoveVertex(moved, index, point);
            }

            WallPathFrame after = WallGripRules.FrameOf(moved);
            foreach ((WallOpening opening, Vector2? center) in centers)
            {
                if (center is Vector2 at)
                {
                    opening.Station = after.Project(axis.DistanceTo(at) <= Tolerance.Length * 10 ? at + delta : at, out _);
                }
            }

            var changed = new List<Wall>();
            foreach (var entry in attached)
            {
                WallVertex v = entry.Wall.Path[entry.Vertex];
                WallGripRules.MoveVertex(entry.Wall, entry.Vertex, new Vector2(v.X + delta.X, v.Y + delta.Y));
                if (!changed.Contains(entry.Wall))
                {
                    changed.Add(entry.Wall);
                }
            }

            return changed;
        }

        /// <summary>Dày lớp vữa mặt trái / phải (theo chiều vẽ) của tường — 0 khi phía đó không trát.</summary>
        private static double FinishOn(Wall wall, bool left)
        {
            WallFinish? finish = left ? wall.Finishes?.Left : wall.Finishes?.Right;
            return finish != null && finish.IsApplied && finish.Thickness > 0 ? finish.Thickness : 0;
        }

        private static IEnumerable<Segment2> AxisSegments(Wall wall)
        {
            IReadOnlyList<Vector2> points = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            int count = wall.Closed ? points.Count : points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                var segment = new Segment2(points[i], points[(i + 1) % points.Count]);
                if (!segment.IsDegenerate)
                {
                    yield return segment.Offset(wall.CenterOffset);
                }
            }
        }
    }
}
