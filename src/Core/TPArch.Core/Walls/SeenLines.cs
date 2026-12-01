using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>Loại nét của một nét thấy tool vẽ (mini panel đổi được) — mỗi loại một layer theo ⚙ Tiêu chuẩn.</summary>
    public static class SeenLineKinds
    {
        public const string Seen = "seen";
        public const string Hidden = "hidden";
        public const string Thin = "thin";

        public static readonly IReadOnlyList<string> All = new[] { Seen, Hidden, Thin };

        public static string Label(string? kind) => kind == Hidden ? "Nét khuất" : kind == Thin ? "Nét mảnh" : "Nét thấy";

        /// <summary>Id layer trong bảng ⚙ Tiêu chuẩn (<see cref="LayerIds"/>).</summary>
        public static string LayerId(string? kind) => kind == Hidden ? LayerIds.Hidden : kind == Thin ? LayerIds.Illustrator : LayerIds.Seen;

        public static string Normalize(string? kind) => kind == Hidden || kind == Thin ? kind! : Seen;
    }

    /// <summary>
    /// Chuẩn hóa NÉT THẤY của đối tác (người dùng chốt 01/12 — bệ cửa sổ, lan can, bậc… hoặc nét người dùng pick): nắn nét như nét tường (<see cref="LineSnap"/>: hở / lệch / xiên
    /// dưới dung sai), đầu nét sát MẶT TƯỜNG đã chuẩn hóa (≤ dung sai) bắt đúng lên mặt tường (bệ cửa sổ áp vào tường không hở / thò), rồi nối các đoạn liền nhau thành polyline.
    /// Thuần hình học — lớp AutoCAD vẽ polyline lên layer nét thấy theo ⚙ Tiêu chuẩn.
    /// </summary>
    public static class SeenLineRules
    {
        /// <param name="lines">Đoạn thẳng của nét thấy (đường, cạnh polyline thẳng).</param>
        /// <param name="wallFaces">Cạnh vùng tường tool (mặt tường đã chuẩn hóa) — không đổi.</param>
        /// <param name="adjusted">Số đoạn đã nắn / bắt vào tường.</param>
        /// <param name="origin">Gốc lưới 1 mm của các tường đã chuẩn hóa (nét thấy làm tròn cùng lưới — 02/12); null = theo chính các nét.</param>
        public static List<List<Vector2>> Normalize(IEnumerable<Segment2> lines, IEnumerable<Segment2>? wallFaces, out int adjusted, double tolerance = LineSnap.Tolerance,
            (double X, double Y)? origin = null)
        {
            LineSnapResult snap = LineSnap.Snap(lines ?? Enumerable.Empty<Segment2>(), tolerance, LineSnap.MaxSkew, origin);
            List<Segment2> faces = (wallFaces ?? Enumerable.Empty<Segment2>()).Where(f => !f.IsDegenerate).ToList();
            adjusted = snap.Adjusted;
            var result = new List<Segment2>();
            foreach (Segment2 segment in snap.Segments)
            {
                Vector2 start = ToFace(segment.Start, segment, faces, tolerance);
                Vector2 end = ToFace(segment.End, segment, faces, tolerance);
                if (!start.IsEqualTo(segment.Start, 1e-9) || !end.IsEqualTo(segment.End, 1e-9))
                {
                    adjusted++;
                }

                if (start.DistanceTo(end) >= 0.5)
                {
                    result.Add(new Segment2(start, end));
                }
            }

            return Join(result).Where(c => c.Count >= 2).Select(Simplify).ToList();
        }

        /// <summary>Nối đoạn chung đầu (bất kể thứ tự / chiều) thành đường gấp khúc: dừng ở đỉnh có 1 hoặc ≥ 3 đoạn; vòng kín → điểm cuối = điểm đầu.</summary>
        public static List<List<Vector2>> Join(IEnumerable<Segment2> segments)
        {
            var nodes = new List<Vector2>();
            int Node(Vector2 p)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (nodes[i].IsEqualTo(p, 1e-6))
                    {
                        return i;
                    }
                }

                nodes.Add(p);
                return nodes.Count - 1;
            }

            var edges = new List<(int A, int B)>();
            foreach (Segment2 segment in segments ?? Enumerable.Empty<Segment2>())
            {
                int a = Node(segment.Start), b = Node(segment.End);
                if (a != b)
                {
                    edges.Add((a, b));
                }
            }

            var around = Enumerable.Range(0, nodes.Count).Select(_ => new List<int>()).ToList();
            for (int e = 0; e < edges.Count; e++)
            {
                around[edges[e].A].Add(e);
                around[edges[e].B].Add(e);
            }

            var used = new bool[edges.Count];
            var result = new List<List<Vector2>>();
            List<Vector2> Walk(int from, int edge)
            {
                var chain = new List<Vector2> { nodes[from] };
                int node = from;
                while (true)
                {
                    used[edge] = true;
                    node = edges[edge].A == node ? edges[edge].B : edges[edge].A;
                    chain.Add(nodes[node]);
                    if (around[node].Count != 2)
                    {
                        return chain;
                    }

                    int next = -1;
                    foreach (int x in around[node])
                    {
                        if (!used[x])
                        {
                            next = x;
                            break;
                        }
                    }

                    if (next < 0)
                    {
                        return chain; // vòng kín đã khép
                    }

                    edge = next;
                }
            }

            for (int n = 0; n < nodes.Count; n++)
            {
                if (around[n].Count == 2)
                {
                    continue;
                }

                foreach (int e in around[n])
                {
                    if (!used[e])
                    {
                        result.Add(Walk(n, e));
                    }
                }
            }

            for (int e = 0; e < edges.Count; e++)
            {
                if (!used[e])
                {
                    result.Add(Walk(edges[e].A, e)); // vòng kín (mọi đỉnh 2 đoạn)
                }
            }

            return result;
        }

        /// <summary>Đầu nét cách mặt tường ≤ dung sai (hở / thò) → giao điểm đường nét với mặt tường đó (giữ hướng nét); nét song song mặt tường → chiếu lên.</summary>
        private static Vector2 ToFace(Vector2 point, Segment2 segment, List<Segment2> faces, double tolerance)
        {
            Segment2? best = null;
            double bestDistance = tolerance;
            foreach (Segment2 face in faces)
            {
                double d = face.DistanceTo(point);
                if (d > 1e-9 && d <= bestDistance)
                {
                    best = face;
                    bestDistance = d;
                }
            }

            if (best is Segment2 hit)
            {
                if (Math.Abs(segment.Direction.Cross(hit.Direction)) > 0.05 && segment.TryIntersectLines(hit, out Vector2 x, out _, out _) && x.DistanceTo(point) <= 2 * tolerance)
                {
                    return x;
                }

                return hit.PointAt(Math.Max(0, Math.Min(1, hit.ProjectParameter(point))));
            }

            return point;
        }

        /// <summary>Bỏ đỉnh thẳng hàng (đoạn nối tiếp cùng hướng) — polyline gọn.</summary>
        private static List<Vector2> Simplify(List<Vector2> points)
        {
            bool closed = points.Count > 3 && points[0].IsEqualTo(points[points.Count - 1], 1e-6);
            var list = closed ? points.Take(points.Count - 1).ToList() : points.ToList();
            bool changed = true;
            while (changed && list.Count > (closed ? 3 : 2))
            {
                changed = false;
                for (int i = closed ? 0 : 1; i < (closed ? list.Count : list.Count - 1); i++)
                {
                    Vector2 a = list[(i - 1 + list.Count) % list.Count], b = list[i], c = list[(i + 1) % list.Count];
                    Vector2 u = b - a, v = c - b;
                    if (u.Length > 1e-9 && v.Length > 1e-9 && Math.Abs(u.Normalized().Cross(v.Normalized())) < 1e-9 && u.Dot(v) > 0)
                    {
                        list.RemoveAt(i);
                        changed = true;
                        break;
                    }
                }
            }

            if (closed)
            {
                list.Add(list[0]);
            }

            return list;
        }
    }
}
