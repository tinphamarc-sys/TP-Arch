using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    public enum TempDimKind
    {
        /// <summary>Mặt lõi tường chọn → mặt lõi đối diện của tường song song gần nhất (một phía, thông thủy).</summary>
        WallSide,

        /// <summary>Nách / vật cản phía điểm đầu tường → mép cửa.</summary>
        DoorStart,

        /// <summary>Mép cửa → nách / vật cản phía điểm cuối tường.</summary>
        DoorEnd,
    }

    /// <summary>Kích thước tạm (dim ảo) kiểu Revit khi chọn tường / cửa (R2f). Toạ độ WCS, mm.</summary>
    public sealed class TempDim
    {
        public TempDim(TempDimKind kind, Vector2 from, Vector2 to, double value, string target, int segment = 0)
        {
            Kind = kind;
            From = from;
            To = to;
            Value = value;
            Target = target ?? string.Empty;
            Segment = segment;
        }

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

        /// <summary>
        /// Dim tạm của tường: mỗi ĐOẠN thẳng, mỗi phía (trái / phải) một dim THÔNG THỦY giữa mặt lõi đoạn đó và mặt lõi đối diện của tường SONG SONG gần nhất
        /// có phần chồng theo chiều dài (không tính lớp trát) — kể cả đoạn khác của chính tường (phòng kín, chữ U). Tường gấp khúc / kín có dim từng đoạn (29/10);
        /// tường có cung: không có dim. Hai dim của một đoạn nằm trên CÙNG một đường (góp ý 29/10 "các dim ảo không thẳng hàng"): đặt ở giữa đoạn, dời vào phần chồng
        /// chung của hai phía nếu cần. Thứ tự: theo đoạn, trong đoạn trái trước phải sau (cố định — lệnh dời dùng chỉ số này).
        /// </summary>
        public static List<TempDim> WallDims(Wall selected, IEnumerable<Wall> others)
        {
            var result = new List<TempDim>();
            if (selected is null || selected.Path.Any(v => Math.Abs(v.Bulge) > 1e-9))
            {
                return result;
            }

            List<Segment2> own = AxisSegments(selected).ToList();
            var obstacles = new List<(Segment2 Axis, string Name, double Thickness, int OwnIndex)>();
            foreach (Wall other in others ?? Enumerable.Empty<Wall>())
            {
                if (other is null || ReferenceEquals(other, selected) || string.Equals(other.Id, selected.Id, StringComparison.Ordinal))
                {
                    continue;
                }

                obstacles.AddRange(AxisSegments(other).Select(s => (s, other.Name, other.Thickness, -1)));
            }

            obstacles.AddRange(own.Select((s, i) => (s, selected.Name, selected.Thickness, i)));
            for (int k = 0; k < own.Count; k++)
            {
                result.AddRange(SegmentDims(selected, own, k, obstacles));
            }

            return result;
        }

        private static IEnumerable<TempDim> SegmentDims(Wall selected, List<Segment2> own, int k, List<(Segment2 Axis, string Name, double Thickness, int OwnIndex)> obstacles)
        {
            Segment2 axis = own[k];
            Vector2 dir = axis.Direction;
            Vector2 normal = axis.LeftNormal;
            double length = axis.Length;
            (double Dist, double Lo, double Hi, string Name, double Thickness)? left = null;
            (double Dist, double Lo, double Hi, string Name, double Thickness)? right = null;
            int count = own.Count;
            foreach (var other in obstacles)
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

                // Khoảng thông thủy giữa hai mặt lõi đối diện (không tính lớp trát) phải > 0.
                if (Math.Abs(dist) - (selected.Thickness / 2) - (other.Thickness / 2) <= 0.5)
                {
                    continue;
                }

                var hit = (Dist: dist, Lo: lo, Hi: hi, Name: other.Name, Thickness: other.Thickness);
                if (dist > 0 && (left is null || dist < left.Value.Dist))
                {
                    left = hit;
                }
                else if (dist < 0 && (right is null || dist > right.Value.Dist))
                {
                    right = hit;
                }
            }

            // Một đường chung cho hai phía: giữa đoạn, kẹp vào phần chồng chung (không có phần chung → mỗi phía kẹp vào phần chồng của nó).
            double middle = length / 2;
            double commonLo = Math.Max(left?.Lo ?? 0, right?.Lo ?? 0);
            double commonHi = Math.Min(left?.Hi ?? length, right?.Hi ?? length);
            foreach (var side in new[] { left, right })
            {
                if (!side.HasValue)
                {
                    continue;
                }

                double at = commonHi - commonLo >= 1
                    ? Math.Min(Math.Max(middle, commonLo), commonHi)
                    : Math.Min(Math.Max(middle, side.Value.Lo), side.Value.Hi);

                // Dim giữa hai MẶT LÕI đối diện (góp ý 20/10): từ mặt tường chọn tới mặt tường kia, không phải tim — tim.
                double sign = Math.Sign(side.Value.Dist);
                Vector2 onAxis = axis.Start + (dir * at);
                Vector2 from = onAxis + (normal * (sign * selected.Thickness / 2));
                Vector2 to = onAxis + (normal * (side.Value.Dist - (sign * side.Value.Thickness / 2)));
                yield return new TempDim(TempDimKind.WallSide, from, to, (to - from).Length, side.Value.Name, k);
            }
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
        }

        /// <summary>
        /// Đầu tường KHÁC đang nối vào tường <paramref name="moved"/> (góc L, chữ T): đỉnh đầu / cuối của tường hở nằm trên thân tường
        /// (cách tim ≤ nửa bề dày + 1, trong chiều dài + bề dày). Dời tường thì kéo các đầu này theo để không hở chỗ nối.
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

            foreach ((int index, Vector2 point) in targets)
            {
                WallGripRules.MoveVertex(moved, index, point);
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
