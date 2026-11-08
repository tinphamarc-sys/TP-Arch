using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Cắt theo đa giác LỒI (cột, dầm che): phần đoạn thẳng nằm trong (Cyrus–Beck), phần đoạn thẳng còn thấy ngoài các đa giác, và vùng (nhiều vòng, chẵn lẻ) TRỪ
    /// một đa giác lồi (Sutherland–Hodgman theo từng dải nửa mặt phẳng ngoài cạnh). Dùng cho dầm trim theo cột và tường dừng ở mặt cột (07/11). Thuần — test
    /// <c>ConvexClipTests</c>.
    /// </summary>
    public static class ConvexClip
    {
        /// <summary>
        /// Cyrus–Beck: phần tham số [t0, t1] ⊂ [0, 1] của đoạn nằm trong đa giác lồi (nới ra <paramref name="tolerance"/> mm — nét trên biên coi là nằm trong).
        /// false nếu không giao.
        /// </summary>
        public static bool TryClip(Segment2 segment, IReadOnlyList<Vector2> polygon, double tolerance, out double t0, out double t1)
        {
            t0 = 0;
            t1 = 1;
            int n = polygon.Count;
            bool ccw = Polyline2.SignedArea(polygon) > 0;
            Vector2 d = segment.Vector;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % n];
                Vector2 e = b - a;
                if (e.Length < Tolerance.Length)
                {
                    continue;
                }

                // Pháp tuyến hướng RA NGOÀI.
                Vector2 outward = (ccw ? new Vector2(e.Y, -e.X) : new Vector2(-e.Y, e.X)).Normalized();
                double distance = (segment.Start - a).Dot(outward) - tolerance; // > 0: điểm đầu ở ngoài cạnh này
                double rate = d.Dot(outward);
                if (Math.Abs(rate) < 1e-12)
                {
                    if (distance > 0)
                    {
                        return false; // song song và nằm ngoài
                    }

                    continue;
                }

                double t = -distance / rate;
                if (rate < 0)
                {
                    t0 = Math.Max(t0, t); // đi vào
                }
                else
                {
                    t1 = Math.Min(t1, t); // đi ra
                }

                if (t0 > t1)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Đoạn <paramref name="segment"/> trừ phần nằm trong các đa giác lồi <paramref name="obstacles"/> (nới <paramref name="tolerance"/> mm); bỏ mẩu ngắn hơn
        /// <paramref name="minPiece"/> mm.
        /// </summary>
        public static List<Segment2> Outside(Segment2 segment, IEnumerable<IReadOnlyList<Vector2>> obstacles, double tolerance, double minPiece)
        {
            double length = segment.Length;
            var result = new List<Segment2>();
            if (length < minPiece)
            {
                return result;
            }

            var hidden = new List<(double From, double To)>();
            foreach (IReadOnlyList<Vector2> polygon in obstacles ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
            {
                if (polygon != null && polygon.Count >= 3 && TryClip(segment, polygon, tolerance, out double t0, out double t1)
                    && (t1 - t0) * length > Tolerance.Length)
                {
                    hidden.Add((t0, t1));
                }
            }

            if (hidden.Count == 0)
            {
                result.Add(segment);
                return result;
            }

            double cursor = 0;
            foreach ((double from, double to) in hidden.OrderBy(h => h.From))
            {
                if (from > cursor && (from - cursor) * length >= minPiece)
                {
                    result.Add(new Segment2(segment.PointAt(cursor), segment.PointAt(from)));
                }

                cursor = Math.Max(cursor, to);
            }

            if ((1 - cursor) * length >= minPiece)
            {
                result.Add(new Segment2(segment.PointAt(cursor), segment.End));
            }

            return result;
        }

        /// <summary>
        /// Vùng <paramref name="loops"/> (vòng đầu = biên ngoài, các vòng sau = lỗ, theo chẵn lẻ như hatch) TRỪ đa giác lồi <paramref name="convex"/>. Kết quả: các
        /// vùng rời nhau (mỗi vùng là danh sách vòng, cùng quy ước), ghép lại đúng bằng vùng cũ trừ đa giác. Không chồng nhau → trả về chính vùng cũ.
        /// Cách làm: phần ngoài đa giác lồi = hợp các dải rời nhau "ngoài cạnh i, trong các cạnh trước i"; mỗi vòng cắt theo từng dải (Sutherland–Hodgman — khung lồi
        /// giữ số vòng quấn nên chẵn lẻ của lỗ vẫn đúng); bỏ vòng diện tích ≈ 0.
        /// </summary>
        public static List<IReadOnlyList<IReadOnlyList<Vector2>>> Subtract(IReadOnlyList<IReadOnlyList<Vector2>> loops, IReadOnlyList<Vector2> convex)
        {
            var result = new List<IReadOnlyList<IReadOnlyList<Vector2>>>();
            if (loops is null || loops.Count == 0)
            {
                return result;
            }

            List<HalfPlane> edges = Edges(convex);
            if (edges.Count < 3 || OverlapArea(loops, edges) <= MinArea)
            {
                result.Add(loops);
                return result;
            }

            for (int i = 0; i < edges.Count; i++)
            {
                var window = new List<HalfPlane> { edges[i].Flipped() };
                window.AddRange(edges.Take(i));
                var pieces = new List<IReadOnlyList<Vector2>>();
                bool hasOuter = false;
                for (int k = 0; k < loops.Count; k++)
                {
                    List<Vector2> clipped = ClipLoop(loops[k], window);
                    if (clipped.Count < 3 || Math.Abs(Polyline2.SignedArea(clipped)) <= MinArea)
                    {
                        if (k == 0)
                        {
                            break; // biên ngoài không còn gì trong dải này → lỗ cũng không
                        }

                        continue;
                    }

                    hasOuter |= k == 0;
                    pieces.Add(clipped);
                }

                if (hasOuter && pieces.Count > 0 && RegionArea(pieces) > MinArea)
                {
                    result.Add(pieces);
                }
            }

            return result;
        }

        /// <summary>Diện tích vùng nhiều vòng (vòng đầu ngoài, sau là lỗ).</summary>
        public static double RegionArea(IReadOnlyList<IReadOnlyList<Vector2>> loops) =>
            loops is null || loops.Count == 0
                ? 0
                : Math.Abs(Polyline2.SignedArea(loops[0])) - loops.Skip(1).Sum(l => Math.Abs(Polyline2.SignedArea(l)));

        /// <summary>Diện tích dưới mức này (mm²) coi như không có.</summary>
        private const double MinArea = 1;

        private static double OverlapArea(IReadOnlyList<IReadOnlyList<Vector2>> loops, List<HalfPlane> inside)
        {
            List<Vector2> outer = ClipLoop(loops[0], inside);
            if (outer.Count < 3)
            {
                return 0;
            }

            double area = Math.Abs(Polyline2.SignedArea(outer));
            foreach (IReadOnlyList<Vector2> hole in loops.Skip(1))
            {
                List<Vector2> part = ClipLoop(hole, inside);
                if (part.Count >= 3)
                {
                    area -= Math.Abs(Polyline2.SignedArea(part));
                }
            }

            return area;
        }

        private static List<HalfPlane> Edges(IReadOnlyList<Vector2> convex)
        {
            var edges = new List<HalfPlane>();
            if (convex is null || convex.Count < 3)
            {
                return edges;
            }

            List<Vector2> points = Polyline2.RemoveDuplicates(convex, true);
            bool ccw = Polyline2.SignedArea(points) > 0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                Vector2 e = b - a;
                if (e.Length < Tolerance.Length)
                {
                    continue;
                }

                // Pháp tuyến hướng VÀO TRONG đa giác.
                Vector2 inward = (ccw ? new Vector2(-e.Y, e.X) : new Vector2(e.Y, -e.X)).Normalized();
                edges.Add(new HalfPlane(inward, inward.Dot(a)));
            }

            return edges;
        }

        private static List<Vector2> ClipLoop(IReadOnlyList<Vector2> loop, IEnumerable<HalfPlane> planes)
        {
            List<Vector2> current = Polyline2.RemoveDuplicates(loop ?? Array.Empty<Vector2>(), true);
            foreach (HalfPlane plane in planes)
            {
                if (current.Count < 3)
                {
                    return new List<Vector2>();
                }

                var next = new List<Vector2>(current.Count + 4);
                for (int i = 0; i < current.Count; i++)
                {
                    Vector2 a = current[i];
                    Vector2 b = current[(i + 1) % current.Count];
                    double da = plane.Distance(a);
                    double db = plane.Distance(b);
                    bool aIn = da >= 0;
                    bool bIn = db >= 0;
                    if (aIn)
                    {
                        next.Add(a);
                    }

                    if (aIn != bIn)
                    {
                        double t = da / (da - db);
                        next.Add(a + ((b - a) * t));
                    }
                }

                current = Polyline2.RemoveDuplicates(next, true);
            }

            return current.Count >= 3 ? current : new List<Vector2>();
        }

        /// <summary>Nửa mặt phẳng {p : n·p ≥ c}.</summary>
        private readonly struct HalfPlane
        {
            public HalfPlane(Vector2 normal, double offset)
            {
                Normal = normal;
                Offset = offset;
            }

            public Vector2 Normal { get; }

            public double Offset { get; }

            public double Distance(Vector2 p) => Normal.Dot(p) - Offset;

            /// <summary>Nửa kia (ngoài cạnh).</summary>
            public HalfPlane Flipped() => new HalfPlane(-Normal, -Offset);
        }
    }
}
