using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Kéo điểm (grip) kiểu Revit (R2e, spec docs/specs/walls/wall-grips.md): dời một đỉnh đường vẽ (đầu / góc tường) hoặc trượt cửa dọc
    /// tường. Thuần — lớp AutoCAD chỉ đưa điểm vào và vẽ lại.
    /// </summary>
    public static class WallGripRules
    {
        /// <summary>Điểm trên đường vẽ tại khoảng cách <paramref name="station"/> (lệch <paramref name="offset"/>, dương = trái).</summary>
        public static Vector2? PointAtStation(WallPathFrame frame, double station, double offset = 0)
        {
            if (frame is null || !frame.Locate(station, out int k, out _))
            {
                return null;
            }

            return frame.PointAt(k, station - frame.SegmentStart(k), offset);
        }

        public static WallPathFrame FrameOf(Wall wall) =>
            new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);

        /// <summary>
        /// Dời đỉnh <paramref name="index"/> của đường vẽ tới <paramref name="to"/>. Cửa GIỮ VỊ TRÍ thật trên bản vẽ (tính lại station),
        /// nên kéo đầu tường không làm cửa trượt theo. Trả về false nếu chỉ số sai.
        /// </summary>
        public static bool MoveVertex(Wall wall, int index, Vector2 to)
        {
            if (wall is null || index < 0 || index >= wall.Path.Count)
            {
                return false;
            }

            WallPathFrame before = FrameOf(wall);
            var centers = new List<(WallOpening Opening, Vector2? Point)>();
            foreach (WallOpening opening in wall.Openings)
            {
                centers.Add((opening, PointAtStation(before, opening.Station)));
            }

            WallVertex old = wall.Path[index];
            wall.Path[index] = new WallVertex(to.X, to.Y, old.Bulge);

            // Tường kín: đỉnh đầu và đỉnh cuối có thể là một điểm lặp lại.
            if (wall.Closed && wall.Path.Count > 1)
            {
                int last = wall.Path.Count - 1;
                if (index == 0 && SamePoint(wall.Path[last], old))
                {
                    wall.Path[last] = new WallVertex(to.X, to.Y, wall.Path[last].Bulge);
                }
                else if (index == last && SamePoint(wall.Path[0], old))
                {
                    wall.Path[0] = new WallVertex(to.X, to.Y, wall.Path[0].Bulge);
                }
            }

            WallPathFrame after = FrameOf(wall);
            foreach (var entry in centers.Where(c => c.Point.HasValue))
            {
                entry.Opening.Station = after.Project(entry.Point!.Value, out _);
            }

            return true;
        }

        /// <summary>
        /// Kéo một đầu tường về đầu kia → tường kín, góc liền (24/12, <see cref="WallPath.CloseLoop"/>); <paramref name="reach"/> = khoảng hở còn tự nối (tường tắt trim giao: chỉ
        /// khi hai đầu trùng nhau). Cửa giữ chỗ trên bản vẽ.
        /// </summary>
        public static bool CloseLoop(Wall wall, double reach = 0)
        {
            if (wall is null || wall.Closed || wall.IsFree)
            {
                return false;
            }

            List<WallVertex> path = WallPath.CloseLoop(wall.Path, wall.NoJoin ? 0 : reach, out bool closed);
            if (!closed)
            {
                return false;
            }

            WallPathFrame before = FrameOf(wall);
            List<(WallOpening Opening, Vector2? Point)> centers = wall.Openings.Select(o => (o, PointAtStation(before, o.Station))).ToList();
            wall.Path = path;
            wall.Closed = true;
            wall.Shared = null;
            WallPathFrame after = FrameOf(wall);
            foreach (var entry in centers.Where(c => c.Point.HasValue))
            {
                entry.Opening.Station = after.Project(entry.Point!.Value, out _);
            }

            return true;
        }

        /// <summary>Grip giữa mỗi đoạn cong (G5b): (chỉ số đoạn gốc, điểm giữa cung).</summary>
        public static List<(int Segment, Vector2 Point)> ArcMids(Wall wall)
        {
            var result = new List<(int, Vector2)>();
            if (wall is null)
            {
                return result;
            }

            int n = wall.Path.Count;
            for (int i = 0; i < (wall.Closed ? n : n - 1); i++)
            {
                WallVertex a = wall.Path[i], b = wall.Path[(i + 1) % n];
                if (Math.Abs(a.Bulge) > WallPath.StraightBulge)
                {
                    result.Add((i, ArcFit.MidPoint(new Vector2(a.X, a.Y), new Vector2(b.X, b.Y), a.Bulge)));
                }
            }

            return result;
        }

        /// <summary>
        /// Kéo điểm giữa đoạn <paramref name="segment"/> (G5b): hai đầu đứng yên, đoạn thành cung qua <paramref name="to"/> (thẳng hàng → đoạn thẳng).
        /// Cửa giữ vị trí thật như <see cref="MoveVertex"/>. False nếu chỉ số sai.
        /// </summary>
        public static bool MoveArcMid(Wall wall, int segment, Vector2 to)
        {
            if (wall is null || segment < 0 || segment >= (wall.Closed ? wall.Path.Count : wall.Path.Count - 1))
            {
                return false;
            }

            WallPathFrame before = FrameOf(wall);
            List<(WallOpening Opening, Vector2? Point)> centers = wall.Openings.Select(o => (o, PointAtStation(before, o.Station))).ToList();
            WallVertex a = wall.Path[segment], b = wall.Path[(segment + 1) % wall.Path.Count];
            a.Bulge = ArcFit.BulgeThrough(new Vector2(a.X, a.Y), to, new Vector2(b.X, b.Y));

            WallPathFrame after = FrameOf(wall);
            foreach (var entry in centers.Where(c => c.Point.HasValue))
            {
                entry.Opening.Station = after.Project(entry.Point!.Value, out _);
            }

            return true;
        }

        /// <summary>
        /// Trượt cửa tới điểm chiếu của <paramref name="to"/> lên tường, dừng ở chỗ còn vừa (<see cref="NearestFit"/>): sát nách, sát cửa bên cạnh — không chồng lên nhau rồi bị trả về chỗ cũ.
        /// False nếu không thấy cửa.
        /// </summary>
        public static bool MoveOpening(Wall wall, string openingId, Vector2 to)
        {
            WallOpening? opening = wall?.Openings.FirstOrDefault(o => o.Id == openingId);
            if (wall is null || opening is null)
            {
                return false;
            }

            WallPathFrame frame = FrameOf(wall);
            double station = frame.Project(to, out _);
            double half = opening.Width / 2;
            opening.Station = NearestFit(wall, opening, station) ?? (frame.Total <= opening.Width ? frame.Total / 2 : Math.Max(half, Math.Min(frame.Total - half, station)));
            return true;
        }

        /// <summary>
        /// Station gần <paramref name="station"/> nhất mà <paramref name="opening"/> nằm vừa trên <paramref name="wall"/> (giữa hai nách, cửa khác, chỗ giao tường); khoảng trống ngay đó hẹp hơn
        /// cửa → khoảng gần nhất đủ chỗ. Null = không khoảng nào đủ.
        /// </summary>
        public static double? NearestFit(Wall wall, WallOpening opening, double station)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            WallPathFrame frame = FrameOf(wall);
            IReadOnlyList<(double Lo, double Hi)> limits = WallGeometry.SegmentLimits(wall);
            List<(double A, double B)> solid = wall.Openings.Where(o => o.Id != opening.Id).Select(o => (o.Start, o.End)).Concat(WallValidator.JoinBlocks(wall)).OrderBy(g => g.Item1).ToList();
            double half = opening.Width / 2;
            double? best = null;
            for (int k = 0; k < limits.Count; k++)
            {
                double from = frame.SegmentStart(k) + limits[k].Lo, end = frame.SegmentStart(k) + limits[k].Hi;
                foreach ((double a, double b) in solid.Concat(new[] { (end, end) }))
                {
                    double to = Math.Min(a, end);
                    if (to - from >= opening.Width - Tolerance.Length)
                    {
                        double at = Math.Max(from + half, Math.Min(to - half, station));
                        best = best is double old && Math.Abs(old - station) <= Math.Abs(at - station) ? old : at;
                    }

                    from = Math.Max(from, b);
                }
            }

            return best;
        }

        /// <summary>
        /// Chỗ grip DỜI tường thẳng: đúng GIỮA tim tường (góp ý 28/10: grip phải nằm ở tim, giữa tường). Có cửa ngay giữa (grip cửa trùng chỗ) → lùi
        /// dọc tim ra ngoài mép cửa về phía còn dài hơn. Null nếu không phải tường thẳng.
        /// </summary>
        public static Vector2? MoveGripPoint(Wall wall)
        {
            if (wall is null || !TempDimRules.TryAxis(wall, out Segment2 axis))
            {
                return null;
            }

            Vector2 mid = axis.PointAt(0.5);
            double half = axis.Length / 2;
            double clear = Math.Max(wall.Thickness, 1);
            WallPathFrame frame = FrameOf(wall);
            foreach (WallOpening opening in wall.Openings)
            {
                if (!(PointAtStation(frame, opening.Station, wall.CenterOffset) is Vector2 center))
                {
                    continue;
                }

                double along = axis.Direction.Dot(center - mid);
                double reach = (opening.Width / 2) + clear;
                if (Math.Abs(along) < reach)
                {
                    double shift = along <= 0 ? along + reach : along - reach; // ra ngoài mép cửa, phía xa tâm cửa
                    shift = Math.Max(-half + clear, Math.Min(half - clear, shift));
                    return mid + (axis.Direction * shift);
                }
            }

            return mid;
        }

        private static bool SamePoint(WallVertex a, WallVertex b) =>
            Math.Abs(a.X - b.X) <= Tolerance.Length && Math.Abs(a.Y - b.Y) <= Tolerance.Length;
    }
}
