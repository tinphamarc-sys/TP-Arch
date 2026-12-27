using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả một lệnh sửa tường kiểu AutoCAD (cắt / kéo dài / offset / chép / mảng).</summary>
    public sealed class WallEditsResult
    {
        /// <summary>Tường thay cho tường được chọn (giữ mã cũ — vẽ lên block cũ); null = tường cũ bị xóa (cắt hết).</summary>
        public Wall? Updated { get; internal set; }

        /// <summary>Tường mới thêm (đoạn còn lại sau cắt, bản offset / chép / mảng).</summary>
        public List<Wall> Added { get; } = new List<Wall>();

        /// <summary>TRIM: phần tường bị bỏ (để tô xem trước khi rê chuột).</summary>
        public Wall? Removed { get; internal set; }

        public string Error { get; internal set; } = string.Empty;

        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Error.Length == 0;

        internal static WallEditsResult Fail(string error) => new WallEditsResult { Error = error };
    }

    /// <summary>
    /// Lệnh sửa tường theo nhịp lệnh AutoCAD (AGENTS.md mục 21, người dùng yêu cầu 28/10): TRIM (TR1), EXTEND (EX1), OFFSET (O1), COPY (CO1), ARRAY (AR1). Ranh giới
    /// cắt / kéo tới = TIM các tường khác (chỗ nối sau đó tự trim thành chữ T / L). Thuần — test <c>WallEditsTests</c>.
    /// </summary>
    public static class WallEdits
    {
        /// <summary>
        /// TRIM nhanh như AutoCAD: bỏ phần tường quanh chỗ bấm nằm giữa hai tim tường cắt qua gần nhất (một phía không có → bỏ tới đầu tường). Còn hai
        /// phần → <see cref="WallEditsResult.Updated"/> + một tường mới; còn một → chỉ Updated; không có tường nào cắt qua → lỗi (dùng Xóa để xóa cả tường).
        /// </summary>
        public static WallEditsResult Trim(Wall wall, Vector2 pick, IEnumerable<Wall> cutters)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (wall.IsFree)
            {
                return WallEditsResult.Fail(WallFree.NotEditable);
            }

            if (wall.Closed)
            {
                return WallEditsResult.Fail("Tường kín: tách tường trước (✂) rồi cắt.");
            }

            List<Vector2> points = Polyline2.RemoveDuplicates(wall.Points, false);
            var frame = new WallPathFrame(points, false);
            double s = frame.Project(pick, out _);
            List<double> crossings = Crossings(points, frame, cutters.Where(c => c != null && c.Id != wall.Id), wall.Thickness / 2);
            double? below = crossings.Where(c => c < s - Tolerance.Length).Select(c => (double?)c).LastOrDefault();
            double? above = crossings.Where(c => c > s + Tolerance.Length).Select(c => (double?)c).FirstOrDefault();
            if (!below.HasValue && !above.HasValue)
            {
                return WallEditsResult.Fail("Không có tường nào cắt qua tường này để làm ranh giới.");
            }

            Vector2 At(double station)
            {
                frame.Locate(station, out int k, out double t);
                return frame.PointAt(k, t, 0);
            }

            WallSplitResult split = below.HasValue && above.HasValue
                ? WallSplit.AtPoints(wall, At(below.Value), At(above.Value))
                : WallSplit.AtPoints(wall, At(below ?? above!.Value), null);
            if (!split.Ok || split.Pieces.Count < 2)
            {
                return WallEditsResult.Fail(split.Error.Length > 0 ? split.Error : "Phần cần cắt quá ngắn.");
            }

            // Bỏ phần chứa chỗ bấm; phần còn lại giữ mã cũ cho đoạn đầu tiên.
            int drop = Enumerable.Range(0, split.Pieces.Count)
                .OrderBy(i => DistanceToPath(split.Pieces[i], pick))
                .First();
            List<Wall> kept = split.Pieces.Where((p, i) => i != drop).ToList();
            var result = new WallEditsResult { Removed = split.Pieces[drop] };
            result.Notes.AddRange(split.Notes);
            Wall first = kept[0];
            if (first.Id != wall.Id)
            {
                Wall? owner = kept.FirstOrDefault(p => p.Id == wall.Id);
                if (owner != null)
                {
                    first = owner;
                }
                else
                {
                    first.Id = wall.Id; // mã cũ ở đoạn bị bỏ → đoạn còn lại đầu tiên nhận mã cũ (vẽ lên block cũ)
                }
            }

            result.Updated = first;
            result.Added.AddRange(kept.Where(p => !ReferenceEquals(p, first)));
            if (wall.Openings.Count > kept.Sum(p => p.Openings.Count))
            {
                result.Notes.Add("Cửa nằm trong phần bị cắt đã bị bỏ.");
            }

            return result;
        }

        /// <summary>EXTEND như AutoCAD: đầu tường gần chỗ bấm kéo dài (theo hướng đoạn đầu / cuối) tới tim tường gần nhất phía trước.</summary>
        public static WallEditsResult Extend(Wall wall, Vector2 pick, IEnumerable<Wall> boundaries)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (wall.IsFree)
            {
                return WallEditsResult.Fail(WallFree.NotEditable);
            }

            if (wall.Closed)
            {
                return WallEditsResult.Fail("Tường kín không có đầu để kéo dài.");
            }

            List<WallVertex> path = WallPath.Clean(wall.Path, false);
            Vector2 start = new Vector2(path[0].X, path[0].Y);
            Vector2 end = new Vector2(path[path.Count - 1].X, path[path.Count - 1].Y);
            bool atEnd = pick.DistanceTo(end) < pick.DistanceTo(start);
            int segment = atEnd ? path.Count - 2 : 0;
            if (Math.Abs(path[segment].Bulge) > 1e-9)
            {
                return WallEditsResult.Fail("Đầu tường là đoạn cong — chưa kéo dài được.");
            }

            Vector2 from = atEnd ? end : start;
            Vector2 other = atEnd ? new Vector2(path[segment].X, path[segment].Y) : new Vector2(path[1].X, path[1].Y);
            Vector2 direction = (from - other).Normalized();
            var ray = new Segment2(from, from + direction);
            double best = double.MaxValue;
            foreach (Wall boundary in boundaries.Where(b => b != null && b.Id != wall.Id))
            {
                foreach (Segment2 axis in Axis(boundary))
                {
                    if (ray.TryIntersectLines(axis, out _, out double t, out double u)
                        && t > Tolerance.Length * 10 && u >= -1e-9 && u <= 1 + 1e-9 && t < best)
                    {
                        best = t;
                    }
                }
            }

            if (best == double.MaxValue)
            {
                return WallEditsResult.Fail("Phía trước đầu tường không có tường nào để kéo tới.");
            }

            Wall result = WallStorage.Clone(wall);
            Vector2 target = from + (direction * best);
            List<WallVertex> moved = path.Select(v => new WallVertex(v.X, v.Y, v.Bulge)).ToList();
            int index = atEnd ? moved.Count - 1 : 0;
            moved[index] = new WallVertex(target.X, target.Y, moved[index].Bulge);
            ShiftOpenings(wall, result, moved);
            return Valid(result) is string error ? WallEditsResult.Fail(error) : new WallEditsResult { Updated = result };
        }

        /// <summary>
        /// OFFSET như AutoCAD: bản chép tường dời song song <paramref name="distance"/> (tim tới tim) về phía <paramref name="side"/>. Tường mới: mã mới, không cửa,
        /// không nối (tự trim lại). Chỉ tường các đoạn thẳng.
        /// </summary>
        public static WallEditsResult Offset(Wall wall, double distance, Vector2 side)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (wall.IsFree)
            {
                return WallEditsResult.Fail(WallFree.NotEditable);
            }

            if (!(distance > Tolerance.Length))
            {
                return WallEditsResult.Fail("Khoảng offset phải lớn hơn 0.");
            }

            List<WallVertex> path = WallPath.Clean(wall.Path, wall.Closed);
            if (path.Any(v => Math.Abs(v.Bulge) > 1e-9))
            {
                return WallEditsResult.Fail("Tường có đoạn cong — chưa offset được.");
            }

            List<Vector2> points = path.Select(v => new Vector2(v.X, v.Y)).ToList();
            var frame = new WallPathFrame(points, wall.Closed);
            frame.Project(side, out double h);
            double sign = h - wall.CenterOffset >= 0 ? 1 : -1;
            List<Vector2> moved = Polyline2.Offset(points, wall.Closed, sign * distance, distance * 20 + wall.Thickness * 10);
            Wall copy = NewWall(wall);
            copy.Path = moved.Select(p => new WallVertex(p.X, p.Y)).ToList();
            copy.Openings.Clear();
            copy.Shared = null;
            return Valid(copy) is string error ? WallEditsResult.Fail(error) : Added(copy);
        }

        /// <summary>COPY: bản chép tường (cả cửa) dời <paramref name="delta"/> — mã tường / cửa mới.</summary>
        public static Wall Copy(Wall wall, Vector2 delta)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            Wall copy = NewWall(wall);
            WallTransform.Apply(copy, p => p + delta, mirrored: false);
            copy.Joins = new WallJoins();
            return copy;
        }

        /// <summary>
        /// ARRAY chữ nhật như ARRAYRECT: <paramref name="columns"/> × <paramref name="rows"/> bản (kể cả bản gốc ở ô đầu), cột cách <paramref name="columnSpacing"/>
        /// theo X, hàng cách <paramref name="rowSpacing"/> theo Y (WCS; số âm = đi ngược). Trả về các bản MỚI (không gồm bản gốc).
        /// </summary>
        public static List<Wall> Array(IEnumerable<Wall> walls, int columns, int rows, double columnSpacing, double rowSpacing)
        {
            var result = new List<Wall>();
            if (columns < 1 || rows < 1)
            {
                return result;
            }

            foreach (Wall wall in walls)
            {
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        if (r == 0 && c == 0)
                        {
                            continue;
                        }

                        result.Add(Copy(wall, new Vector2(c * columnSpacing, r * rowSpacing)));
                    }
                }
            }

            return result;
        }

        /// <summary>Tim tường (theo từng đoạn) — ranh giới cắt / kéo tới.</summary>
        public static List<Segment2> Axis(Wall wall)
        {
            List<Vector2> points = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (points.Count < 2)
            {
                return new List<Segment2>();
            }

            List<Vector2> axis = Math.Abs(wall.CenterOffset) < Tolerance.Length
                ? points
                : Polyline2.Offset(points, wall.Closed, wall.CenterOffset, wall.Thickness * 10);
            return Polyline2.Segments(axis, wall.Closed);
        }

        /// <summary>
        /// Station các chỗ tim tường cắt qua đường vẽ. Tim tường cắt được kéo thêm <paramref name="reach"/> ở hai đầu (nửa bề dày tường bị cắt) — tường chữ T vẽ
        /// tới MẶT tường chính vẫn là ranh giới.
        /// </summary>
        private static List<double> Crossings(List<Vector2> points, WallPathFrame frame, IEnumerable<Wall> cutters, double reach)
        {
            var stations = new List<double>();
            List<Segment2> own = Polyline2.Segments(points, false);
            foreach (Wall cutter in cutters)
            {
                foreach (Segment2 axis in Axis(cutter))
                {
                    double margin = axis.Length > Tolerance.Length ? (reach + Tolerance.Length) / axis.Length : 0;
                    foreach (Segment2 segment in own)
                    {
                        if (segment.TryIntersectLines(axis, out Vector2 point, out double t, out double u)
                            && t >= -1e-9 && t <= 1 + 1e-9 && u >= -margin && u <= 1 + margin)
                        {
                            stations.Add(frame.Project(point, out _));
                        }
                    }
                }
            }

            stations.Sort();
            return stations;
        }

        private static double DistanceToPath(Wall wall, Vector2 point) =>
            Polyline2.Segments(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed).Select(s => s.DistanceTo(point)).DefaultIfEmpty(double.MaxValue).Min();

        private static Wall NewWall(Wall wall)
        {
            Wall copy = WallStorage.Clone(wall);
            WallObjects.MakeCopy(copy);
            copy.Joins = new WallJoins();
            copy.Host = null;
            copy.CornerFills = null;
            return copy;
        }

        private static void ShiftOpenings(Wall before, Wall after, List<WallVertex> path)
        {
            WallPathFrame old = WallGripRules.FrameOf(before);
            List<Vector2?> centers = before.Openings.Select(o => WallGripRules.PointAtStation(old, o.Station)).ToList();
            after.Path = path;
            after.Joins = new WallJoins();
            WallPathFrame frame = WallGripRules.FrameOf(after);
            for (int i = 0; i < after.Openings.Count; i++)
            {
                if (centers[i] is Vector2 p)
                {
                    after.Openings[i].Station = frame.Project(p, out _);
                }
            }
        }

        private static string? Valid(Wall wall)
        {
            IReadOnlyList<string> errors = WallValidator.Validate(wall);
            return errors.Count > 0 ? errors[0] : null;
        }

        private static WallEditsResult Added(Wall wall)
        {
            var result = new WallEditsResult();
            result.Added.Add(wall);
            return result;
        }
    }
}
