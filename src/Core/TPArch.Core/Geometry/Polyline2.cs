using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Geometry
{
    /// <summary>Phép tính trên đường gấp khúc 2D (danh sách điểm, có thể kín). Chỉ đoạn thẳng.</summary>
    public static class Polyline2
    {
        /// <summary>
        /// Gỡ nút thắt của đa giác KÍN (chiều nào cũng được) (vd. nới cạnh ngắn — gờ cột 50 mm — ra 275 mm làm cạnh lật, đa giác tự cắt; XCLIP từ chối): hai cạnh không kề cắt nhau
        /// → cắt đa giác tại giao điểm thành hai vòng, giữ vòng có diện tích (cùng chiều đa giác) lớn hơn; lặp tới hết.
        /// </summary>
        public static List<Vector2> RemoveLoops(IReadOnlyList<Vector2> polygon)
        {
            List<Vector2> current = RemoveDuplicates(polygon ?? Array.Empty<Vector2>(), true);
            double sign = SignedArea(current) < 0 ? -1 : 1; // thuận chiều kim → so diện tích theo chiều của đa giác
            for (int guard = 0; guard < 1000 && current.Count >= 4; guard++)
            {
                int n = current.Count;
                bool cut = false;
                for (int i = 0; i < n && !cut; i++)
                {
                    var a = new Segment2(current[i], current[(i + 1) % n]);
                    for (int j = i + 2; j < n && !cut; j++)
                    {
                        if ((j + 1) % n == i)
                        {
                            continue; // cạnh cuối kề cạnh đầu
                        }

                        var b = new Segment2(current[j], current[(j + 1) % n]);
                        if (!a.TryIntersectLines(b, out Vector2 hit, out double ta, out double tb) || ta < -1e-9 || ta > 1 + 1e-9 || tb < -1e-9 || tb > 1 + 1e-9)
                        {
                            continue;
                        }

                        var inner = new List<Vector2> { hit };
                        inner.AddRange(current.Skip(i + 1).Take(j - i));
                        var outer = current.Take(i + 1).ToList();
                        outer.Add(hit);
                        outer.AddRange(current.Skip(j + 1));
                        inner = RemoveDuplicates(inner, true);
                        outer = RemoveDuplicates(outer, true);
                        current = inner.Count >= 3 && (outer.Count < 3 || sign * SignedArea(inner) > sign * SignedArea(outer)) ? inner : outer;
                        cut = true;
                    }
                }

                if (!cut)
                {
                    break;
                }
            }

            return current;
        }

        /// <summary>
        /// Bỏ điểm trùng liên tiếp (sai số <see cref="Tolerance.Length"/>); tường kín bỏ thêm điểm cuối nếu trùng điểm đầu.
        /// </summary>
        public static List<Vector2> RemoveDuplicates(IEnumerable<Vector2> points, bool closed)
        {
            if (points is null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            var result = new List<Vector2>();
            foreach (Vector2 p in points)
            {
                if (result.Count == 0 || !result[result.Count - 1].IsEqualTo(p))
                {
                    result.Add(p);
                }
            }

            if (closed)
            {
                while (result.Count > 1 && result[result.Count - 1].IsEqualTo(result[0]))
                {
                    result.RemoveAt(result.Count - 1);
                }
            }

            return result;
        }

        /// <summary>
        /// Nối các đoạn liền nhau THEO THỨ TỰ (đầu đoạn sau trùng cuối đoạn trước, sai số <paramref name="tolerance"/>) thành các đường gấp khúc —
        /// vd. nét dầm cong sau khi trim (G5b) để vẽ một polyline / cung thay vì nhiều line.
        /// </summary>
        public static List<List<Vector2>> Chains(IEnumerable<Segment2> segments, double tolerance = Tolerance.Length)
        {
            var result = new List<List<Vector2>>();
            foreach (Segment2 segment in segments ?? throw new ArgumentNullException(nameof(segments)))
            {
                List<Vector2>? last = result.Count > 0 ? result[result.Count - 1] : null;
                if (last != null && last[last.Count - 1].IsEqualTo(segment.Start, tolerance))
                {
                    last.Add(segment.End);
                }
                else
                {
                    result.Add(new List<Vector2> { segment.Start, segment.End });
                }
            }

            return result;
        }

        /// <summary>Các đoạn thẳng của đường (kín thì thêm đoạn từ điểm cuối về điểm đầu).</summary>
        public static List<Segment2> Segments(IReadOnlyList<Vector2> points, bool closed)
        {
            var segments = new List<Segment2>();
            int n = points.Count;
            int count = closed ? n : n - 1;
            for (int i = 0; i < count; i++)
            {
                segments.Add(new Segment2(points[i], points[(i + 1) % n]));
            }

            return segments;
        }

        public static double Length(IReadOnlyList<Vector2> points, bool closed)
        {
            double total = 0;
            foreach (Segment2 s in Segments(points, closed))
            {
                total += s.Length;
            }

            return total;
        }

        /// <summary>Trọng tâm đa giác kín (diện tích 0 → trung bình các đỉnh).</summary>
        public static Vector2 Centroid(IReadOnlyList<Vector2> points)
        {
            if (points is null || points.Count == 0)
            {
                return Vector2.Zero;
            }

            double area = SignedArea(points);
            if (Math.Abs(area) < 1e-9)
            {
                return new Vector2(points.Average(p => p.X), points.Average(p => p.Y));
            }

            double cx = 0;
            double cy = 0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                double cross = a.Cross(b);
                cx += (a.X + b.X) * cross;
                cy += (a.Y + b.Y) * cross;
            }

            return new Vector2(cx / (6 * area), cy / (6 * area));
        }

        /// <summary>Diện tích có dấu (công thức shoelace): &gt; 0 nếu các điểm đi ngược chiều kim đồng hồ.</summary>
        public static double SignedArea(IReadOnlyList<Vector2> points)
        {
            double sum = 0;
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % n];
                sum += a.Cross(b);
            }

            return sum / 2;
        }

        /// <summary>
        /// Đường gấp khúc có CHẠM khung chữ nhật (đỉnh nằm trong khung HOẶC một đoạn cắt qua khung) — ảnh thử 27/11: tường bao dài 12 m chạy sát phòng nhưng bốn đỉnh ở bốn góc
        /// nhà bị bỏ khi chỉ xét đỉnh.
        /// </summary>
        public static bool TouchesBox(IReadOnlyList<Vector2> points, bool closed, Vector2 min, Vector2 max)
        {
            if (points is null || points.Count == 0)
            {
                return false;
            }

            bool Inside(Vector2 p) => p.X >= min.X && p.X <= max.X && p.Y >= min.Y && p.Y <= max.Y;
            if (points.Any(Inside))
            {
                return true;
            }

            int count = closed ? points.Count : points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                if (SegmentHitsBox(points[i], points[(i + 1) % points.Count], min, max))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Đoạn a→b cắt khung (Liang–Barsky).</summary>
        private static bool SegmentHitsBox(Vector2 a, Vector2 b, Vector2 min, Vector2 max)
        {
            double t0 = 0, t1 = 1;
            Vector2 d = b - a;
            foreach ((double p, double q) in new[] { (-d.X, a.X - min.X), (d.X, max.X - a.X), (-d.Y, a.Y - min.Y), (d.Y, max.Y - a.Y) })
            {
                if (Math.Abs(p) < 1e-12)
                {
                    if (q < 0)
                    {
                        return false;
                    }

                    continue;
                }

                double r = q / p;
                if (p < 0)
                {
                    t0 = Math.Max(t0, r);
                }
                else
                {
                    t1 = Math.Min(t1, r);
                }

                if (t0 > t1)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Dời song song cả đường một khoảng <paramref name="distance"/> (&gt; 0 sang TRÁI theo chiều đi).
        /// Đỉnh nối bằng giao điểm hai đoạn dời (miter). Hai đoạn thẳng hàng, hoặc điểm giao xa đỉnh quá
        /// <paramref name="maxMiter"/> (góc quá nhọn) → dùng điểm đầu của đoạn dời phía sau.
        /// </summary>
        public static List<Vector2> Offset(IReadOnlyList<Vector2> points, bool closed, double distance, double maxMiter)
        {
            if (points is null)
            {
                throw new ArgumentNullException(nameof(points));
            }

            if (points.Count < 2)
            {
                throw new ArgumentException("Cần ít nhất 2 điểm.", nameof(points));
            }

            List<Segment2> offsets = Segments(points, closed).ConvertAll(s => s.Offset(distance));
            int n = points.Count;
            int m = offsets.Count;
            var result = new List<Vector2>(n);

            for (int i = 0; i < n; i++)
            {
                if (!closed && i == 0)
                {
                    result.Add(offsets[0].Start);
                }
                else if (!closed && i == n - 1)
                {
                    result.Add(offsets[m - 1].End);
                }
                else
                {
                    Segment2 before = offsets[(i - 1 + m) % m];
                    Segment2 after = offsets[i % m];
                    result.Add(Join(before, after, points[i], maxMiter));
                }
            }

            return result;
        }

        private static Vector2 Join(Segment2 before, Segment2 after, Vector2 vertex, double maxMiter)
        {
            if (before.TryIntersectLines(after, out Vector2 point, out _, out _) && point.DistanceTo(vertex) <= maxMiter)
            {
                return point;
            }

            return after.Start;
        }
    }
}
