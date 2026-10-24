using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;

namespace TPArch.Core.Components
{
    /// <summary>
    /// Tìm vùng kín nhỏ nhất bao một điểm từ tập nét thẳng (tim tường, trục dầm…) — như lệnh BOUNDARY nhưng chạy trên dữ liệu, test được.
    /// Các bước: tách nét tại mọi giao điểm (<see cref="AxisSplitter"/>), gộp đầu mút gần nhau, bỏ nhánh cụt, dựng đồ thị phẳng rồi đi
    /// theo mặt (mỗi cạnh có hướng chỉ thuộc một mặt; tại đỉnh rẽ "phải nhất" → mặt kín đi ngược chiều kim đồng hồ, diện tích dương).
    /// </summary>
    public static class RegionFinder
    {
        /// <summary>Nét hở / chạm lệch nhau không quá (mm) vẫn coi là nối.</summary>
        public const double DefaultGap = 10;

        /// <summary>
        /// Vùng kín nhỏ nhất chứa <paramref name="point"/> (đỉnh ngược chiều kim đồng hồ, đã bỏ đỉnh thẳng hàng); không có → null.
        /// </summary>
        /// <param name="extend">Kéo dài hai đầu mỗi nét (mm) trước khi tách — tường vẽ theo mép có tim dừng cách tim tường kia nửa bề dày;
        /// đoạn kéo lố thành nhánh cụt và bị bỏ.</param>
        public static List<Vector2>? Find(IReadOnlyList<Segment2> lines, Vector2 point, double gap = DefaultGap, double extend = 0)
        {
            List<List<Vector2>> faces = Faces(lines, gap, extend);
            return faces
                .Where(f => Contains(f, point))
                .OrderBy(f => Polyline2.SignedArea(f))
                .FirstOrDefault();
        }

        /// <summary>Mọi mặt kín (diện tích dương) của đồ thị phẳng tạo bởi các nét.</summary>
        public static List<List<Vector2>> Faces(IReadOnlyList<Segment2> lines, double gap = DefaultGap, double extend = 0)
        {
            if (lines is null)
            {
                throw new ArgumentNullException(nameof(lines));
            }

            List<Segment2> source = lines.Where(l => l.Length > gap)
                .Select(l => extend > 0 ? new Segment2(l.Start - (l.Direction * extend), l.End + (l.Direction * extend)) : l)
                .ToList();
            List<Segment2> pieces = AxisSplitter.Split(source, gap);

            // Gộp đỉnh gần nhau (≤ gap) về một điểm.
            var vertices = new List<Vector2>();
            int VertexOf(Vector2 p)
            {
                for (int i = 0; i < vertices.Count; i++)
                {
                    if (vertices[i].DistanceTo(p) <= gap)
                    {
                        return i;
                    }
                }

                vertices.Add(p);
                return vertices.Count - 1;
            }

            var edges = new HashSet<(int A, int B)>();
            foreach (Segment2 piece in pieces)
            {
                int a = VertexOf(piece.Start);
                int b = VertexOf(piece.End);
                if (a != b)
                {
                    edges.Add(a < b ? (a, b) : (b, a));
                }
            }

            // Bỏ nhánh cụt (đỉnh bậc 1) lặp tới hết.
            bool removed = true;
            while (removed)
            {
                removed = false;
                var degree = new Dictionary<int, int>();
                foreach ((int a, int b) in edges)
                {
                    degree[a] = degree.TryGetValue(a, out int da) ? da + 1 : 1;
                    degree[b] = degree.TryGetValue(b, out int db) ? db + 1 : 1;
                }

                foreach ((int a, int b) edge in edges.ToList())
                {
                    if (degree[edge.a] < 2 || degree[edge.b] < 2)
                    {
                        edges.Remove(edge);
                        removed = true;
                    }
                }
            }

            // Cạnh ra của mỗi đỉnh, xếp theo góc tăng dần (ngược chiều kim đồng hồ).
            var outgoing = new Dictionary<int, List<int>>();
            foreach ((int a, int b) in edges)
            {
                Add(outgoing, a, b);
                Add(outgoing, b, a);
            }

            foreach (KeyValuePair<int, List<int>> entry in outgoing)
            {
                Vector2 origin = vertices[entry.Key];
                entry.Value.Sort((x, y) => (vertices[x] - origin).Angle.CompareTo((vertices[y] - origin).Angle));
            }

            var visited = new HashSet<(int From, int To)>();
            var faces = new List<List<Vector2>>();
            foreach (KeyValuePair<int, List<int>> entry in outgoing)
            {
                foreach (int to in entry.Value)
                {
                    if (visited.Contains((entry.Key, to)))
                    {
                        continue;
                    }

                    var loop = new List<int>();
                    int u = entry.Key;
                    int v = to;
                    int guard = 0;
                    while (visited.Add((u, v)) && guard++ < 100000)
                    {
                        loop.Add(u);
                        List<int> around = outgoing[v];
                        int back = around.IndexOf(u);
                        int next = around[(back - 1 + around.Count) % around.Count]; // cạnh kế theo chiều kim đồng hồ = rẽ phải nhất
                        u = v;
                        v = next;
                    }

                    List<Vector2> polygon = Simplify(loop.Select(i => vertices[i]).ToList());
                    if (polygon.Count >= 3 && Polyline2.SignedArea(polygon) > 1)
                    {
                        faces.Add(polygon);
                    }
                }
            }

            return faces;
        }

        /// <summary>Điểm nằm trong đa giác (tia ngang).</summary>
        public static bool Contains(IReadOnlyList<Vector2> polygon, Vector2 point)
        {
            bool inside = false;
            int n = polygon.Count;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                if ((a.Y > point.Y) != (b.Y > point.Y)
                    && point.X < ((b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y)) + a.X)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        /// <summary>Bỏ đỉnh trùng và đỉnh nằm thẳng hàng giữa hai cạnh.</summary>
        public static List<Vector2> Simplify(IReadOnlyList<Vector2> points)
        {
            var list = Polyline2.RemoveDuplicates(points, true);
            bool changed = true;
            while (changed && list.Count > 3)
            {
                changed = false;
                for (int i = 0; i < list.Count; i++)
                {
                    Vector2 prev = list[(i - 1 + list.Count) % list.Count];
                    Vector2 next = list[(i + 1) % list.Count];
                    Vector2 d1 = (list[i] - prev).Normalized();
                    Vector2 d2 = (next - list[i]).Normalized();
                    if (Math.Abs(d1.Cross(d2)) < 1e-6 && d1.Dot(d2) > 0)
                    {
                        list.RemoveAt(i);
                        changed = true;
                        break;
                    }
                }
            }

            return list;
        }

        private static void Add(Dictionary<int, List<int>> map, int key, int value)
        {
            if (!map.TryGetValue(key, out List<int>? list))
            {
                list = new List<int>();
                map[key] = list;
            }

            list.Add(value);
        }
    }
}
