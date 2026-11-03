using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Cắt hình theo khung chữ nhật song song trục (Triển khai phòng TK9: mặt bằng phòng sinh từ dữ liệu, cắt theo khung — thay XCLIP). Đa giác: Sutherland–Hodgman (khung lồi,
    /// đa giác bất kỳ); đoạn thẳng: Liang–Barsky. Thuần — test <c>PolygonClipTests</c>.
    /// </summary>
    public static class PolygonClip
    {
        /// <summary>Phần đa giác nằm trong khung; rỗng nếu nằm ngoài hẳn / còn &lt; 3 đỉnh.</summary>
        public static List<Vector2> ToRect(IReadOnlyList<Vector2> polygon, double x0, double y0, double x1, double y1)
        {
            List<Vector2> result = (polygon ?? Array.Empty<Vector2>()).ToList();
            result = Clip(result, p => p.X >= x0, (a, b) => Cross(a, b, x0, true));
            result = Clip(result, p => p.X <= x1, (a, b) => Cross(a, b, x1, true));
            result = Clip(result, p => p.Y >= y0, (a, b) => Cross(a, b, y0, false));
            result = Clip(result, p => p.Y <= y1, (a, b) => Cross(a, b, y1, false));
            result = Polyline2.RemoveDuplicates(result, true);
            return result.Count >= 3 && Math.Abs(Polyline2.SignedArea(result)) > 1e-6 ? result : new List<Vector2>();
        }

        /// <summary>Phần đoạn thẳng nằm trong khung (Liang–Barsky); null = ngoài hẳn hoặc còn quá ngắn.</summary>
        public static Segment2? Segment(Segment2 segment, double x0, double y0, double x1, double y1, double minLength = 1e-6)
        {
            double t0 = 0;
            double t1 = 1;
            Vector2 d = segment.Vector;
            double[] p = { -d.X, d.X, -d.Y, d.Y };
            double[] q = { segment.Start.X - x0, x1 - segment.Start.X, segment.Start.Y - y0, y1 - segment.Start.Y };
            for (int i = 0; i < 4; i++)
            {
                if (Math.Abs(p[i]) < 1e-12)
                {
                    if (q[i] < -1e-9)
                    {
                        return null;
                    }

                    continue;
                }

                double r = q[i] / p[i];
                if (p[i] < 0)
                {
                    t0 = Math.Max(t0, r);
                }
                else
                {
                    t1 = Math.Min(t1, r);
                }
            }

            if (t1 - t0 < 1e-12)
            {
                return null;
            }

            var clipped = new Segment2(segment.PointAt(t0), segment.PointAt(t1));
            return clipped.Length < minLength ? (Segment2?)null : clipped;
        }

        private static List<Vector2> Clip(List<Vector2> input, Func<Vector2, bool> inside, Func<Vector2, Vector2, Vector2> cross)
        {
            var output = new List<Vector2>();
            int n = input.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 current = input[i];
                Vector2 previous = input[(i + n - 1) % n];
                bool inCurrent = inside(current);
                bool inPrevious = inside(previous);
                if (inCurrent)
                {
                    if (!inPrevious)
                    {
                        output.Add(cross(previous, current));
                    }

                    output.Add(current);
                }
                else if (inPrevious)
                {
                    output.Add(cross(previous, current));
                }
            }

            return output;
        }

        private static Vector2 Cross(Vector2 a, Vector2 b, double value, bool vertical)
        {
            double t = vertical ? (value - a.X) / (b.X - a.X) : (value - a.Y) / (b.Y - a.Y);
            if (double.IsNaN(t) || double.IsInfinity(t))
            {
                t = 0;
            }

            return a + ((b - a) * t);
        }
    }

    /// <summary>
    /// Chọn chỗ đặt khối chữ (tag phòng, ký hiệu) trong đa giác, né vật cản (đồ nội thất, cửa, ký hiệu khác) — TK9 (người dùng 02/11: "ký hiệu phòng đè lên nội thất"). Lưới ứng
    /// viên trong phòng; mỗi điểm chấm = khoảng hở nhỏ nhất của khung chữ tới biên phòng / vật cản, ưu tiên gần tâm khi bằng nhau. Thuần — test <c>LabelPlacementTests</c>.
    /// </summary>
    public static class LabelPlacement
    {
        /// <summary>Tâm khung chữ rộng <paramref name="width"/> × cao <paramref name="height"/>; không chỗ nào vừa → điểm tốt nhất tìm được.</summary>
        public static Vector2 Find(IReadOnlyList<Vector2> room, double width, double height, IEnumerable<IReadOnlyList<Vector2>>? obstacles, Vector2 preferred, int steps = 24)
        {
            if (room is null || room.Count < 3)
            {
                return preferred;
            }

            List<IReadOnlyList<Vector2>> blocks = (obstacles ?? Enumerable.Empty<IReadOnlyList<Vector2>>()).Where(o => o != null && o.Count >= 2).ToList();
            double minX = room.Min(p => p.X);
            double maxX = room.Max(p => p.X);
            double minY = room.Min(p => p.Y);
            double maxY = room.Max(p => p.Y);
            double hw = width / 2;
            double hh = height / 2;
            double span = Math.Max(maxX - minX, maxY - minY);
            Vector2 best = preferred;
            double bestScore = double.MinValue;
            for (int i = 0; i <= steps; i++)
            {
                for (int j = 0; j <= steps; j++)
                {
                    var c = new Vector2(minX + ((maxX - minX) * i / steps), minY + ((maxY - minY) * j / steps));
                    Vector2[] corners = { c + new Vector2(-hw, -hh), c + new Vector2(hw, -hh), c + new Vector2(hw, hh), c + new Vector2(-hw, hh) };
                    if (!corners.All(k => Components.RegionFinder.Contains(room, k)))
                    {
                        continue;
                    }

                    double clear = Clearance(corners, room);
                    foreach (IReadOnlyList<Vector2> block in blocks)
                    {
                        clear = Math.Min(clear, Clearance(corners, block, overlapPenalty: true));
                    }

                    double score = Math.Min(clear, span) - (c.DistanceTo(preferred) * 0.05);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = c;
                    }
                }
            }

            return best;
        }

        /// <summary>Khoảng hở nhỏ nhất giữa khung chữ và đa giác (biên); <paramref name="overlapPenalty"/>: khung chồng vật cản → âm.</summary>
        private static double Clearance(Vector2[] box, IReadOnlyList<Vector2> polygon, bool overlapPenalty = false)
        {
            if (overlapPenalty && Overlaps(box, polygon))
            {
                // Chồng: luôn kém hơn mọi chỗ không chồng; giữa các chỗ chồng, chồng ít hơn tốt hơn.
                double x0 = box.Min(p => p.X);
                double x1 = box.Max(p => p.X);
                double y0 = box.Min(p => p.Y);
                double y1 = box.Max(p => p.Y);
                double area = polygon.Count >= 3 ? Math.Abs(Polyline2.SignedArea(PolygonClip.ToRect(polygon, x0, y0, x1, y1))) : 0;
                return -1e6 - (area / Math.Max(1, Math.Max(x1 - x0, y1 - y0)));
            }

            double min = double.MaxValue;
            List<Segment2> boxEdges = Polyline2.Segments(box, true);
            List<Segment2> polyEdges = Polyline2.Segments(polygon, polygon.Count > 2);
            foreach (Segment2 e in polyEdges)
            {
                foreach (Vector2 k in box)
                {
                    min = Math.Min(min, e.DistanceTo(k));
                }
            }

            foreach (Segment2 e in boxEdges)
            {
                foreach (Vector2 k in polygon)
                {
                    min = Math.Min(min, e.DistanceTo(k));
                }
            }

            return min;
        }

        private static bool Overlaps(Vector2[] box, IReadOnlyList<Vector2> polygon)
        {
            if (polygon.Count >= 3 && (polygon.Any(p => Components.RegionFinder.Contains(box, p)) || box.Any(k => Components.RegionFinder.Contains(polygon, k))))
            {
                return true;
            }

            List<Segment2> a = Polyline2.Segments(box, true);
            List<Segment2> b = Polyline2.Segments(polygon, polygon.Count > 2);
            return a.Any(x => b.Any(y => x.TryIntersectLines(y, out _, out double s, out double t) && s >= 0 && s <= 1 && t >= 0 && t <= 1));
        }
    }
}
