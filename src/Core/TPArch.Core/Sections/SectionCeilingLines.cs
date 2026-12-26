using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;

namespace TPArch.Core.Sections
{
    /// <summary>Nét người dùng (đối tác) đã vẽ sẵn thành trần của tool — từ khóa N "Từ nét". Test <c>SectionCeilingLinesTests</c>.</summary>
    public static partial class SectionCeilings
    {
        /// <summary>
        /// Vòng kín đúng hình một tấm trần, bắt đầu ở đỉnh nào, đi chiều nào cũng được → xếp lại đỉnh theo quy ước của tool để đọc được số đo. Hình không đổi. Không phải hình tấm trần → null.
        /// </summary>
        public static List<Vector2>? Arrange(IReadOnlyList<Vector2> ring)
        {
            if (ring is null)
            {
                throw new ArgumentNullException(nameof(ring));
            }

            List<Vector2>? best = null;
            double upright = 0;
            foreach (List<Vector2> way in new[] { ring.ToList(), ring.Reverse().ToList() })
            {
                for (int i = 0; i < way.Count; i++)
                {
                    List<Vector2> turned = way.Skip(i).Concat(way.Take(i)).ToList();
                    if (SectionFrame.Of(turned) is SectionFrame frame && frame.Y.Y > 0 && frame.X.X + frame.Y.Y > upright + 1e-6 && Read(turned) != null)
                    {
                        (best, upright) = (turned, frame.X.X + frame.Y.Y); // hình chữ nhật đọc được bốn kiểu: lấy kiểu mặt dưới đi từ trái sang phải
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Như trên cho mọi vòng kín, kể cả hình tự do và có cạnh cong: không đọc ra số đo thì vẫn xếp mặt dưới đi từ trái sang phải, thân trần ở phía trên — người dùng vẽ từ góc nào, chiều nào thì khung xương, ty
        /// treo cũng nằm trên trần. Hình không đổi.
        /// </summary>
        public static List<BulgePoint> Arrange(IReadOnlyList<BulgePoint> loop)
        {
            if (loop is null)
            {
                throw new ArgumentNullException(nameof(loop));
            }

            if (loop.Count < 3)
            {
                return loop.ToList();
            }

            if (!IsCurved(loop) && Arrange(Vertices(loop)) is List<Vector2> board)
            {
                return Loop(board);
            }

            List<BulgePoint> ring = Polyline2.SignedArea(Flat(loop)) < 0 ? RawDoorCuts.Reverse(loop, closed: true) : loop.ToList();
            int start = Enumerable.Range(0, ring.Count).OrderBy(i => Math.Round(ring[i].Point.X, 1)).ThenBy(i => ring[i].Point.Y).First();
            return ring.Skip(start).Concat(ring.Take(start)).ToList();
        }

        /// <summary>
        /// Nét hở (LINE, PLINE) vẽ MẶT DƯỚI trần: đoạn ngang là mặt trần, đoạn đứng là chỗ đổi cao → tấm trần dày <paramref name="thickness"/> nằm trên nét đó. Có đoạn xiên hoặc chạy lùi → null.
        /// </summary>
        public static List<Vector2>? FromPath(IReadOnlyList<Vector2> path, double thickness)
        {
            List<Vector2> points = SectionShapes.Clean(path ?? throw new ArgumentNullException(nameof(path)));
            if (points.Count < 2 || !(thickness > 0))
            {
                return null;
            }

            if (points[0].X > points[points.Count - 1].X)
            {
                points.Reverse();
            }

            var spans = new List<SectionCeilingSpan>();
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 way = points[i] - points[i - 1];
                if (way.X > Tol && Math.Abs(way.Y) <= Math.Max(Tol, way.X * 1e-3)) // vẽ tay lệch chút xíu vẫn là ngang
                {
                    spans.Add(new SectionCeilingSpan(way.X, points[i - 1].Y));
                }
                else if (Math.Abs(way.X) > Tol)
                {
                    return null;
                }
            }

            if (spans.Count == 0)
            {
                return null;
            }

            var origin = new Vector2(points[0].X, Settle(spans));
            return Outline(new SectionCeiling { Spans = spans }, thickness).Select(p => p + origin).ToList();
        }

        /// <summary>
        /// Như trên, nét có thể dốc, gãy, cong (trần áp mái, trần vòm): tấm dày đều nằm trên nét đó, cạnh cong vẫn là cung, hai đầu cắt đứng cho khít mặt tường. Nét chạy lùi, gấp đôi lại → null.
        /// </summary>
        public static List<BulgePoint>? FromPath(IReadOnlyList<BulgePoint> path, double thickness)
        {
            List<BulgePoint> line = Straighten(path ?? throw new ArgumentNullException(nameof(path)));
            if (line.Count < 2 || !(thickness > 0))
            {
                return null;
            }

            if (!IsCurved(line) && FromPath(Vertices(line), thickness) is List<Vector2> board)
            {
                return Loop(board);
            }

            int n = line.Count;
            List<Vector2> flat = DoorSamples.Flatten(line, closed: false, Sagitta);
            if (line[n - 1].Point.X - line[0].Point.X <= Tol || flat.Zip(flat.Skip(1), (a, b) => b.X - a.X).Any(dx => dx < -Tol))
            {
                return null;
            }

            var over = new List<Vector2>(); // mặt trên: mỗi đỉnh mặt dưới một đỉnh
            for (int i = 0; i < n; i++)
            {
                Vector2 p = line[i].Point;
                Vector2? into = i > 0 ? ArcFit.EndTangent(line[i - 1].Point, p, line[i - 1].Bulge).PerpendicularLeft() : (Vector2?)null;
                Vector2? from = i < n - 1 ? (-ArcFit.EndTangent(line[i + 1].Point, p, -line[i].Bulge)).PerpendicularLeft() : (Vector2?)null;
                if (into is Vector2 a && from is Vector2 b)
                {
                    double open = 1 + a.Dot(b);
                    if (open < 0.05)
                    {
                        return null; // gấp đôi lại
                    }

                    over.Add(p + ((a + b) * (thickness / open)));
                }
                else
                {
                    int next = i > 0 ? i - 1 : 0;
                    over.Add(EndOver(p, (into ?? from)!.Value, CenterOf(line[next], line[next + 1].Point), thickness));
                }
            }

            var top = new List<BulgePoint>();
            for (int i = 0; i + 1 < n; i++)
            {
                Vector2 way = line[i + 1].Point - line[i].Point;
                if ((over[i + 1] - over[i]).Dot(way) <= 0)
                {
                    return null; // khúc ngắn hơn bề dày tấm: mặt trên tự cắt
                }

                Vector2 middle = ArcFit.MidPoint(line[i].Point, line[i + 1].Point, line[i].Bulge) + (way.Normalized().PerpendicularLeft() * thickness);
                top.Add(new BulgePoint(over[i], Math.Abs(line[i].Bulge) > 1e-6 ? ArcFit.BulgeThrough(over[i], middle, over[i + 1]) : 0));
            }

            top.Add(new BulgePoint(over[n - 1], 0));
            return line.Concat(RawDoorCuts.Reverse(top)).ToList();
        }

        /// <summary>Mặt trên của tấm ở một đầu nét: cắt đứng theo mặt tường. Đầu vòm võng dựng gần đứng thì mặt trên không tới đường đứng đó → cắt vuông góc.</summary>
        private static Vector2 EndOver(Vector2 p, Vector2 normal, Vector2? center, double thickness)
        {
            if (!(center is Vector2 c))
            {
                return p + (normal.Y > 0.05 ? new Vector2(0, thickness / normal.Y) : normal * thickness);
            }

            Vector2 spoke = p - c;
            int side = normal.Dot(spoke) > 0 ? 1 : -1; // vòm lên: tấm nằm ngoài cung; võng xuống: nằm trong
            double radius = spoke.Length + (side * thickness), high = (radius * radius) - (spoke.X * spoke.X);
            return high > 0 ? new Vector2(p.X, c.Y + (side * Math.Sqrt(high))) : p + (normal * thickness);
        }

        /// <summary>Tâm của khúc cong; khúc thẳng → null.</summary>
        private static Vector2? CenterOf(BulgePoint start, Vector2 end) => Math.Abs(start.Bulge) <= 1e-6 ? (Vector2?)null
            : ((start.Point + end) * 0.5) + ((end - start.Point).PerpendicularLeft() * ((1 - (start.Bulge * start.Bulge)) / (4 * start.Bulge)));

        /// <summary>Nét vẽ tay, đi từ trái sang phải: bỏ điểm trùng, bỏ khúc đứng dọc mặt tường ở hai đầu.</summary>
        private static List<BulgePoint> Straighten(IReadOnlyList<BulgePoint> path)
        {
            var line = new List<BulgePoint>();
            foreach (BulgePoint p in path)
            {
                if (line.Count > 0 && line[line.Count - 1].Point.DistanceTo(p.Point) <= Tol)
                {
                    line.RemoveAt(line.Count - 1); // giữ điểm sau: bulge của nó là của khúc kế
                }

                line.Add(p);
            }

            if (line.Count > 1 && line[0].Point.X > line[line.Count - 1].Point.X)
            {
                line = RawDoorCuts.Reverse(line);
            }

            bool Upright(int i) => Math.Abs(line[i].Bulge) <= 1e-6 && Math.Abs(line[i + 1].Point.X - line[i].Point.X) <= Tol;
            while (line.Count > 2 && Upright(0))
            {
                line.RemoveAt(0);
            }

            while (line.Count > 2 && Upright(line.Count - 2))
            {
                line.RemoveAt(line.Count - 1);
            }

            if (line.Count > 0)
            {
                line[line.Count - 1] = new BulgePoint(line[line.Count - 1].Point, 0); // nét hở: bulge đỉnh cuối không có nghĩa
            }

            return line;
        }
    }
}
