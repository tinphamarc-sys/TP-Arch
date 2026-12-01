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
            wall.Finishes = new WallFinishes();
        }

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
            (int From, int To) Cap(bool atStart)
            {
                if (ends.Count > 0)
                {
                    int edge = atStart ? ends.OrderBy(Along).First() : ends.OrderByDescending(Along).First();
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

            List<Vector2> a = Walk(startTo, endFrom); // ngược chiều kim: sau cạnh đầu là mặt PHẢI (phía −pháp tuyến)
            List<Vector2> b = Walk(endTo, startFrom);
            b.Reverse();
            if (a.Average(p => (p - origin).Dot(n)) > b.Average(p => (p - origin).Dot(n)))
            {
                (a, b) = (b, a);
            }

            var shape = new WallShape(false, path, b, a, path, null, null);
            shape.LeftEdgePieces.Add(new WallPiece(b, false));
            shape.RightEdgePieces.Add(new WallPiece(a, false));
            shape.HatchRegions.Add(new IReadOnlyList<Vector2>[] { outline });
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
    }
}
