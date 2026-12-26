using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// TƯỜNG VÙNG TỰ DO (<see cref="Wall.Outline"/> — spec <c>docs/specs/project/xref-normalize.md</c> câu 12, người dùng chốt 30/11): hình tường = ĐÚNG đường bao nét gốc (tường
    /// mặt tiền vát, hộp đặc biệt…). Trục dài (<see cref="Wall.Path"/> 2 đỉnh) theo hình chữ nhật bao nhỏ nhất, bề dày = diện tích ÷ dài (khối lượng đúng diện tích thật). Vẽ: vùng
    /// hatch = đường bao, hai mặt = hai chuỗi cạnh giữa hai cạnh đầu (cạnh gần vuông góc trục ở hai đầu). Không nối góc, không trát; mặt cắt cắt đúng bề dày tại chỗ cắt
    /// (khối mặt cắt lấy đường bao làm đáy). Thuần — test <c>WallFreeTests</c>.
    /// </summary>
    public static class WallFree
    {
        /// <summary>Đỉnh lệch khỏi đường nối hai đỉnh kề dưới mức này (mm) thì bỏ — răng cưa 1 mm còn lại khi trừ dải tường (FreeRegions nới 1 mm).</summary>
        public const double CleanTolerance = 1.5;

        /// <summary>Báo khi lệnh sửa theo đường vẽ (tách, bo, cắt, kéo, offset, gộp, sửa đỉnh tim) gặp tường vùng tự do.</summary>
        public const string NotEditable = "Tường vùng tự do (hình bám nét gốc) chưa sửa được bằng lệnh này — dời / xoay / chép / xóa được.";

        /// <summary>Đường bao của tường vùng tự do (toạ độ bản vẽ); rỗng nếu tường thường.</summary>
        public static List<Vector2> Points(Wall wall) =>
            wall?.Outline is List<WallVertex> outline && outline.Count >= 3 ? outline.Select(v => new Vector2(v.X, v.Y)).ToList() : new List<Vector2>();

        /// <summary>Đường bao sạch: bỏ đỉnh trùng, đỉnh gần thẳng hàng / răng cưa nhỏ (≤ <paramref name="tolerance"/>), xếp ngược chiều kim đồng hồ.</summary>
        public static List<Vector2> Clean(IReadOnlyList<Vector2> outline, double tolerance = CleanTolerance)
        {
            List<Vector2> points = Polyline2.RemoveDuplicates(outline ?? Array.Empty<Vector2>(), true);
            bool changed = true;
            while (changed && points.Count > 3)
            {
                changed = false;
                for (int i = 0; i < points.Count && points.Count > 3; i++)
                {
                    Vector2 prev = points[(i + points.Count - 1) % points.Count];
                    Vector2 next = points[(i + 1) % points.Count];
                    var chord = new Segment2(prev, next);
                    if (points[i].DistanceTo(prev) <= tolerance || chord.DistanceTo(points[i]) <= tolerance)
                    {
                        points.RemoveAt(i);
                        changed = true;
                        i--;
                    }
                }
            }

            if (Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            return points;
        }

        /// <summary>Trục dài của hình: theo cạnh hình chữ nhật bao nhỏ nhất (hướng một cạnh của hình), qua giữa bề ngang; bề dày = diện tích ÷ dài.</summary>
        public static (Vector2 Start, Vector2 End, double Thickness) Axis(IReadOnlyList<Vector2> outline)
        {
            List<Vector2> points = (outline ?? Array.Empty<Vector2>()).ToList();
            if (points.Count < 3)
            {
                throw new ArgumentException("Đường bao tường vùng tự do cần ít nhất 3 đỉnh.", nameof(outline));
            }

            double bestArea = double.MaxValue;
            (Vector2 U, double A0, double A1, double C0, double C1) best = (new Vector2(1, 0), 0, 0, 0, 0);
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 d = points[(i + 1) % points.Count] - points[i];
                if (d.Length < Tolerance.Length)
                {
                    continue;
                }

                Vector2 u = d.Normalized();
                Vector2 n = u.PerpendicularLeft();
                double a0 = points.Min(p => p.Dot(u)), a1 = points.Max(p => p.Dot(u));
                double c0 = points.Min(p => p.Dot(n)), c1 = points.Max(p => p.Dot(n));
                double area = (a1 - a0) * (c1 - c0);
                if (area < bestArea - Tolerance.Length)
                {
                    bestArea = area;
                    best = (u, a0, a1, c0, c1);
                }
            }

            (Vector2 axis, double from, double to, double low, double high) = best;
            if (high - low > to - from)
            {
                // Cạnh dài của khung bao theo hướng kia (pháp tuyến).
                Vector2 turned = axis.PerpendicularLeft();
                Vector2 normal = turned.PerpendicularLeft();
                (axis, from, to, low, high) = (turned, low, high, points.Min(p => p.Dot(normal)), points.Max(p => p.Dot(normal)));
            }

            if (axis.X < -Tolerance.Unit || (Math.Abs(axis.X) <= Tolerance.Unit && axis.Y < 0))
            {
                // Trục đi trái → phải (dưới → lên) cho dễ đọc; khung đổi dấu theo.
                axis = axis * -1;
                (from, to) = (-to, -from);
                (low, high) = (-high, -low);
            }

            Vector2 left = axis.PerpendicularLeft();
            double middle = (low + high) / 2;
            Vector2 start = (axis * from) + (left * middle);
            Vector2 end = (axis * to) + (left * middle);
            double length = to - from;
            double thickness = length > Tolerance.Length ? Math.Abs(Polyline2.SignedArea(points)) / length : high - low;
            return (start, end, Math.Max(thickness, 1));
        }

        /// <summary>Biến <paramref name="wall"/> thành tường vùng tự do theo <paramref name="outline"/>: đường bao sạch, trục, bề dày trung bình, tim giữa, không nối góc, không trát.</summary>
        public static void Apply(Wall wall, IReadOnlyList<Vector2> outline)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            List<Vector2> clean = Clean(outline);
            (Vector2 start, Vector2 end, double thickness) = Axis(clean);
            wall.Outline = clean.Select(p => new WallVertex(p.X, p.Y)).ToList();
            wall.Path = new List<WallVertex> { new WallVertex(start.X, start.Y), new WallVertex(end.X, end.Y) };
            wall.Closed = false;
            wall.Thickness = Math.Round(thickness, 1);
            wall.Justification = WallJustification.Center;
            wall.AxisOffset = 0;
            wall.NoJoin = true;
            wall.Joins = new WallJoins();
            wall.CornerFills = null;
            wall.Shared = null;
            wall.Finishes = new WallFinishes();
        }

        /// <summary>
        /// Người dùng sửa hình tường thành hình bất kỳ (02/12 — "chỉnh các cạnh tường… tất cả đều tự do"): <paramref name="wall"/> thành tường tự do theo đường bao mới, GIỮ lớp
        /// trát, cửa, vật liệu; không gắn kiểu (bề dày không đều — không cần tên). Có cửa → giữ đường vẽ + bề dày cũ (cửa đứng yên); không cửa → trục theo hình mới, cùng chiều cũ.
        /// </summary>
        public static void Reshape(Wall wall, IReadOnlyList<Vector2> outline)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            List<Vector2> clean = Clean(outline, EditTolerance);
            wall.Outline = clean.Select(p => new WallVertex(p.X, p.Y)).ToList();
            if (wall.Openings.Count == 0)
            {
                Vector2 old = wall.Path.Count >= 2
                    ? new Vector2(wall.Path[wall.Path.Count - 1].X - wall.Path[0].X, wall.Path[wall.Path.Count - 1].Y - wall.Path[0].Y)
                    : new Vector2(1, 0);
                (Vector2 start, Vector2 end, double thickness) = Axis(clean);
                if ((end - start).Dot(old) < 0)
                {
                    (start, end) = (end, start); // giữ chiều cũ: mặt trái / phải không đổi phía
                }

                wall.Path = new List<WallVertex> { new WallVertex(start.X, start.Y), new WallVertex(end.X, end.Y) };
                wall.Closed = false;
                wall.Thickness = Math.Round(thickness, 1);
                wall.Justification = WallJustification.Center;
                wall.AxisOffset = 0;
            }

            wall.NoJoin = true;
            wall.Joins = new WallJoins();
            wall.CornerFills = null;
            wall.Shared = null;
            wall.Host = null;
            wall.TypeId = string.Empty;
        }

        /// <summary>Đỉnh lệch dưới mức này (mm) bỏ khi người dùng sửa tay hình tường (giữ đúng hình vẽ).</summary>
        public const double EditTolerance = 0.2;

        /// <summary>Dời / xoay / lật đường bao cùng phép biến đổi của đường vẽ.</summary>
        public static void Transform(Wall wall, Func<Vector2, Vector2> map)
        {
            if (wall?.Outline is null || map is null)
            {
                return;
            }

            foreach (WallVertex vertex in wall.Outline)
            {
                Vector2 moved = map(new Vector2(vertex.X, vertex.Y));
                vertex.X = moved.X;
                vertex.Y = moved.Y;
            }
        }

        /// <summary>Hình mặt bằng: vùng hatch = đường bao; mặt trái / phải = hai chuỗi cạnh giữa hai cạnh đầu; cạnh đầu = nắp.</summary>
        internal static WallShape Shape(Wall wall)
        {
            List<Vector2> outline = Clean(Points(wall), Tolerance.Length);
            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, false);
            Vector2 u = path.Count >= 2 ? (path[path.Count - 1] - path[0]).Normalized() : new Vector2(1, 0);
            Vector2 n = u.PerpendicularLeft();
            Vector2 origin = path.Count > 0 ? path[0] : outline[0];
            int count = outline.Count;
            double Along(int i) => (((outline[i] + outline[(i + 1) % count]) / 2) - origin).Dot(u);

            // Cạnh đầu: cạnh gần vuông góc trục (lệch ≤ 60°) xa nhất về hai phía; không có → đỉnh xa nhất.
            var ends = Enumerable.Range(0, count)
                .Where(i => Math.Abs((outline[(i + 1) % count] - outline[i]).Normalized().Dot(u)) <= 0.5)
                .ToList();
            double middle = ((outline.Min(p => (p - origin).Dot(u)) + outline.Max(p => (p - origin).Dot(u))) / 2);
            (int From, int To) Cap(bool atStart)
            {
                List<int> near = ends.Where(i => atStart ? Along(i) < middle : Along(i) >= middle).ToList(); // đầu vát quá 60° không tính là cạnh đầu → lấy đỉnh xa nhất phía đó
                if (near.Count > 0)
                {
                    int edge = atStart ? near.OrderBy(Along).First() : near.OrderByDescending(Along).First();
                    return (edge, (edge + 1) % count);
                }

                int vertex = Enumerable.Range(0, count).OrderBy(i => (atStart ? 1 : -1) * (outline[i] - origin).Dot(u)).First();
                return (vertex, vertex);
            }

            (int startFrom, int startTo) = Cap(true);
            (int endFrom, int endTo) = Cap(false);
            List<Vector2> Walk(int from, int to)
            {
                var chain = new List<Vector2> { outline[from] };
                for (int i = from; i != to; i = (i + 1) % count)
                {
                    chain.Add(outline[(i + 1) % count]);
                }

                return chain;
            }

            List<Vector2> first = Walk(startTo, endFrom);
            List<Vector2> a = first; // ngược chiều kim: sau cạnh đầu là mặt PHẢI (phía −pháp tuyến)
            List<Vector2> b = Walk(endTo, startFrom);
            b.Reverse();
            if (a.Average(p => (p - origin).Dot(n)) > b.Average(p => (p - origin).Dot(n)))
            {
                (a, b) = (b, a);
            }

            // Lớp trát: đường bao nới ra từng cạnh (mặt trái / phải theo lớp trát mặt đó, hai đầu theo lớp vữa bọc đầu).
            bool hasLeft = wall.Finishes.Left.IsApplied && wall.Finishes.Left.Thickness > 0;
            bool hasRight = wall.Finishes.Right.IsApplied && wall.Finishes.Right.Thickness > 0;
            double coatLeft = hasLeft ? wall.Finishes.Left.Thickness : 0;
            double coatRight = hasRight ? wall.Finishes.Right.Thickness : 0;
            double coatEnd = Math.Max(coatLeft, coatRight);
            bool rightFirst = ReferenceEquals(a, first); // a = chuỗi đi từ cạnh đầu tới cạnh cuối theo chiều đường bao
            double Coat(int edge)
            {
                if (startFrom != startTo && edge == startFrom)
                {
                    return wall.NoStartCoat ? 0 : coatEnd;
                }

                if (endFrom != endTo && edge == endFrom)
                {
                    return wall.NoEndCoat ? 0 : coatEnd;
                }

                int steps = ((edge - startTo) % count + count) % count;
                int span = ((endFrom - startTo) % count + count) % count;
                bool inFirst = steps < span;
                return inFirst == rightFirst ? coatRight : coatLeft;
            }

            List<Vector2>? finish = hasLeft || hasRight ? OffsetEdges(outline, Enumerable.Range(0, count).Select(Coat).ToList()) : null;
            List<Vector2>? FinishLine(int from, int to)
            {
                if (finish is null)
                {
                    return null;
                }

                var line = new List<Vector2> { finish[from] };
                for (int i = from; i != to; i = (i + 1) % count)
                {
                    line.Add(finish[(i + 1) % count]);
                }

                return line;
            }

            List<Vector2>? firstLine = FinishLine(startTo, endFrom), secondLine = FinishLine(endTo, startFrom);
            var shape = new WallShape(false, path, b, a, path, hasLeft ? (rightFirst ? secondLine : firstLine) : null, hasRight ? (rightFirst ? firstLine : secondLine) : null);
            shape.LeftEdgePieces.Add(new WallPiece(b, false));
            shape.RightEdgePieces.Add(new WallPiece(a, false));

            // Ô cửa của tường tự do: cắt ngang đường bao (vuông góc đường vẽ) — lõi lùi thêm lớp vữa bọc má.
            List<IReadOnlyList<Vector2>> core = OpeningStrips(wall, outline, withCoat: true);
            List<IReadOnlyList<Vector2>> shell = OpeningStrips(wall, finish ?? outline, withCoat: false);
            shape.HatchRegions.AddRange(Cut(outline, core));
            if (finish != null)
            {
                List<IReadOnlyList<IReadOnlyList<Vector2>>> target = hasLeft ? shape.LeftFinishShell : shape.RightFinishShell;
                List<List<SourcedLoop>> bodies = shape.HatchRegions.Select(Loops).Where(b => Size(b) > Sliver).ToList();
                target.AddRange(Cut(finish, shell).Where(part => bodies.Any(body => Covers(Loops(part), body)))); // cửa sát đầu tường: vữa bên kia cửa không còn lõi để bám → bỏ
            }

            if (startFrom != startTo)
            {
                shape.EndCaps.Add(new Segment2(outline[startFrom], outline[startTo]));
            }

            if (endFrom != endTo)
            {
                shape.EndCaps.Add(new Segment2(outline[endFrom], outline[endTo]));
            }

            return shape;
        }

        /// <summary>Dải ngang qua hình tại từng ô cửa (vuông góc đường vẽ, dài hơn hình hai phía).</summary>
        internal static List<IReadOnlyList<Vector2>> OpeningStrips(Wall wall, IReadOnlyList<Vector2> outline, bool withCoat)
        {
            var strips = new List<IReadOnlyList<Vector2>>();
            if (wall.Openings.Count == 0)
            {
                return strips;
            }

            var layout = new WallLayout(wall);
            double reach = outline.Max(p => p.X) - outline.Min(p => p.X) + (outline.Max(p => p.Y) - outline.Min(p => p.Y)) + wall.Thickness + 100;
            foreach (WallOpening opening in wall.Openings)
            {
                if (!layout.Frame.Locate(opening.Station, out int segment, out double center))
                {
                    continue;
                }

                double half = (opening.Width / 2) + (withCoat ? layout.JambCoat(opening) : 0);

                // Chỉ cắt thân tường quanh cửa (tường tự do gấp khúc: không cắt sang đoạn khác).
                double left = Math.Min(reach, Math.Abs(layout.LeftFace) + (2 * wall.Thickness) + layout.EndCoat + 50);
                double right = Math.Min(reach, Math.Abs(layout.RightFace) + (2 * wall.Thickness) + layout.EndCoat + 50);
                strips.Add(new[]
                {
                    layout.Frame.PointAt(segment, center - half, -right), layout.Frame.PointAt(segment, center + half, -right),
                    layout.Frame.PointAt(segment, center + half, left), layout.Frame.PointAt(segment, center - half, left),
                });
            }

            return strips;
        }

        private static IEnumerable<IReadOnlyList<IReadOnlyList<Vector2>>> Cut(IReadOnlyList<Vector2> outline, List<IReadOnlyList<Vector2>> strips)
        {
            if (strips.Count == 0)
            {
                return new[] { (IReadOnlyList<IReadOnlyList<Vector2>>)new[] { outline } };
            }

            return PolygonBoolean.TryDifference(new[] { PolygonBoolean.Oriented(new SourcedLoop(outline), true) },
                strips.Select(s => PolygonBoolean.Oriented(new SourcedLoop(s), true)), out List<SourcedRegion> parts, 0.1)
                ? parts.Select(p => (IReadOnlyList<IReadOnlyList<Vector2>>)new[] { (IReadOnlyList<Vector2>)p.Outer.Points }
                    .Concat(p.Holes.Select(h => (IReadOnlyList<Vector2>)h.Points)).ToArray()).ToList()
                : new List<IReadOnlyList<IReadOnlyList<Vector2>>> { new[] { outline } };
        }

        /// <summary>Mảnh nhỏ hơn mức này (mm²) là răng cưa của phép cắt, không phải thân tường.</summary>
        private const double Sliver = 400;

        /// <summary>Mảnh vỏ trát <paramref name="part"/> có bọc phần lõi <paramref name="body"/> không.</summary>
        private static bool Covers(List<SourcedLoop> part, List<SourcedLoop> body) =>
            !PolygonBoolean.TryDifference(body, part, out List<SourcedRegion> left, 0.1) || left.Sum(r => r.Area) < Size(body) - Sliver;

        private static List<SourcedLoop> Loops(IReadOnlyList<IReadOnlyList<Vector2>> region) => region.Select((loop, i) => PolygonBoolean.Oriented(new SourcedLoop(loop), i == 0)).ToList();

        private static double Size(List<SourcedLoop> region) => region.Sum(l => l.SignedArea);

        /// <summary>Đường bao (ngược chiều kim) nới ra ngoài từng cạnh một khoảng riêng; góc nhọn cắt ở 4 lần khoảng nới.</summary>
        internal static List<Vector2> OffsetEdges(IReadOnlyList<Vector2> outline, IReadOnlyList<double> distances)
        {
            int n = outline.Count;
            var result = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                int before = (i + n - 1) % n;
                Vector2 p = outline[i];
                Vector2 u = (p - outline[before]).Normalized();
                Vector2 v = (outline[(i + 1) % n] - p).Normalized();
                Vector2 nu = -u.PerpendicularLeft();
                Vector2 nv = -v.PerpendicularLeft();
                double du = distances[before], dv = distances[i];
                double cross = u.Cross(v);
                Vector2 moved;
                if (Math.Abs(cross) < 1e-6)
                {
                    moved = p + (nu * Math.Max(du, dv));
                }
                else
                {
                    // Giao hai cạnh đã nới: p + nu·du + u·s = p + nv·dv + v·t.
                    Vector2 d = (nv * dv) - (nu * du);
                    moved = p + (nu * du) + (u * (d.Cross(v) / cross));
                }

                double limit = 4 * Math.Max(du, dv);
                Vector2 shift = moved - p;
                result.Add(shift.Length > limit && limit > 0 ? p + (shift.Normalized() * limit) : moved);
            }

            return result;
        }
    }
}
