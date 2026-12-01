using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Geometry
{
    /// <summary>Một ô kín do nét tạo ra: biên ngoài (ngược chiều kim đồng hồ) + các đảo nét nằm trong (lỗ).</summary>
    public sealed class LineFace
    {
        internal LineFace(int index, List<Vector2> outer)
        {
            Index = index;
            Outer = outer;
        }

        public int Index { get; }

        public List<Vector2> Outer { get; }

        /// <summary>Đường bao các cụm nét KHÔNG nối vào ô này nhưng nằm trong nó (đảo).</summary>
        public List<List<Vector2>> Holes { get; } = new List<List<Vector2>>();

        public double Area => Polyline2.SignedArea(Outer);
    }

    /// <summary>
    /// Chia mặt phẳng bằng các đoạn thẳng (cắt nhau ở giao điểm, đầu chạm thân) → các ô kín (mặt của đồ thị phẳng, cạnh nửa hai chiều). Dùng để dựng tường vùng tự do ĐÚNG THEO
    /// NÉT đối tác (người dùng 01/12: "ưu tiên lấy nét tường tham chiếu làm gốc … hatch chỉ được vẽ lại theo nét tường đã chuẩn hóa") — hatch chỉ để biết ô nào là tường.
    /// Gộp nhiều ô kề nhau (<see cref="Union"/>) theo đúng cạnh chung, không phép bù trừ đa giác.
    /// </summary>
    public sealed class LineFaces
    {
        private const double Merge = 1e-4;

        private readonly List<Vector2> _vertices = new List<Vector2>();
        private readonly Dictionary<(long, long), List<int>> _grid = new Dictionary<(long, long), List<int>>();

        /// <summary>Nửa cạnh i: từ <see cref="_from"/>[i] tới <see cref="_from"/>[i ^ 1] (cặp 2k, 2k+1 là hai chiều của cạnh k).</summary>
        private readonly List<int> _from = new List<int>();

        private int[] _next = Array.Empty<int>();
        private int[] _faceOf = Array.Empty<int>();

        private LineFaces()
        {
        }

        /// <summary>Ô kín (diện tích dương), theo thứ tự tìm thấy.</summary>
        public List<LineFace> Faces { get; } = new List<LineFace>();

        public static LineFaces Build(IEnumerable<Segment2> segments)
        {
            var graph = new LineFaces();
            List<Segment2> list = (segments ?? Enumerable.Empty<Segment2>()).Where(s => s.Length > Merge * 10).ToList();
            var edges = new HashSet<(int, int)>();
            for (int i = 0; i < list.Count; i++)
            {
                Segment2 s = list[i];
                var cuts = new List<double> { 0, 1 };
                for (int j = 0; j < list.Count; j++)
                {
                    if (j == i)
                    {
                        continue;
                    }

                    Segment2 o = list[j];
                    if (s.TryIntersectLines(o, out _, out double t, out double u) && t > -1e-9 && t < 1 + 1e-9 && u > -1e-9 && u < 1 + 1e-9)
                    {
                        cuts.Add(Math.Max(0, Math.Min(1, t)));
                    }

                    // Đầu nét khác nằm trên thân nét này (kể cả nét thẳng hàng chồng nhau).
                    foreach (Vector2 p in new[] { o.Start, o.End })
                    {
                        if (s.DistanceTo(p) <= Merge)
                        {
                            cuts.Add(Math.Max(0, Math.Min(1, s.ProjectParameter(p))));
                        }
                    }
                }

                cuts.Sort();
                int previous = graph.Vertex(s.PointAt(cuts[0]));
                for (int k = 1; k < cuts.Count; k++)
                {
                    int current = graph.Vertex(s.PointAt(cuts[k]));
                    if (current != previous && edges.Add((Math.Min(previous, current), Math.Max(previous, current))))
                    {
                        graph._from.Add(previous);
                        graph._from.Add(current);
                    }

                    previous = current;
                }
            }

            graph.Link();
            return graph;
        }

        /// <summary>
        /// Biên của HỢP các ô <paramref name="faces"/> (chỉ số <see cref="LineFace.Index"/>): cạnh chung hai ô được chọn bỏ đi, nét thò vào trong (cụt) bỏ. Trả về các vòng: diện
        /// tích dương = biên ngoài, âm = lỗ.
        /// </summary>
        public List<List<Vector2>> Union(IEnumerable<int> faces)
        {
            var chosen = new HashSet<int>(faces ?? Enumerable.Empty<int>());
            int count = _from.Count;
            bool Inside(int h) => h >= 0 && h < count && chosen.Contains(_faceOf[h]);
            bool Boundary(int h) => Inside(h) && !Inside(h ^ 1);
            var used = new bool[count];
            var result = new List<List<Vector2>>();
            for (int h = 0; h < count; h++)
            {
                if (used[h] || !Boundary(h))
                {
                    continue;
                }

                var loop = new List<Vector2>();
                int current = h;
                int guard = 0;
                do
                {
                    used[current] = true;
                    loop.Add(_vertices[_from[current]]);
                    int next = _next[current];
                    int turns = 0;
                    while (!Boundary(next) && turns++ < count)
                    {
                        next = _next[next ^ 1]; // quay quanh đỉnh qua các ô được chọn
                    }

                    current = next;
                }
                while (current != h && !used[current] && guard++ < count);

                if (loop.Count >= 3)
                {
                    result.Add(loop);
                }
            }

            return result;
        }

        private int Vertex(Vector2 p)
        {
            long gx = (long)Math.Floor(p.X / Merge), gy = (long)Math.Floor(p.Y / Merge);
            for (long dx = -1; dx <= 1; dx++)
            {
                for (long dy = -1; dy <= 1; dy++)
                {
                    if (_grid.TryGetValue((gx + dx, gy + dy), out List<int>? near))
                    {
                        foreach (int index in near)
                        {
                            if (_vertices[index].DistanceTo(p) <= Merge)
                            {
                                return index;
                            }
                        }
                    }
                }
            }

            _vertices.Add(p);
            if (!_grid.TryGetValue((gx, gy), out List<int>? cell))
            {
                cell = new List<int>();
                _grid[(gx, gy)] = cell;
            }

            cell.Add(_vertices.Count - 1);
            return _vertices.Count - 1;
        }

        /// <summary>Nối nửa cạnh: ở mỗi đỉnh xếp nửa cạnh đi ra theo góc; next(u→v) = nửa cạnh ra khỏi v ngay trước (v→u) theo chiều kim đồng hồ → ô bên TRÁI, ngược chiều kim.</summary>
        private void Link()
        {
            int count = _from.Count;
            _next = new int[count];
            _faceOf = Enumerable.Repeat(-1, count).ToArray();
            var outgoing = new Dictionary<int, List<int>>();
            for (int h = 0; h < count; h++)
            {
                if (!outgoing.TryGetValue(_from[h], out List<int>? list))
                {
                    list = new List<int>();
                    outgoing[_from[h]] = list;
                }

                list.Add(h);
            }

            var position = new int[count];
            foreach (List<int> list in outgoing.Values)
            {
                list.Sort((a, b) => Angle(a).CompareTo(Angle(b)));
                for (int k = 0; k < list.Count; k++)
                {
                    position[list[k]] = k;
                }
            }

            for (int h = 0; h < count; h++)
            {
                int twin = h ^ 1;
                List<int> around = outgoing[_from[twin]];
                int k = position[twin];
                _next[h] = around[(k - 1 + around.Count) % around.Count];
            }

            var cycles = new List<(List<int> Edges, List<Vector2> Points, double Area)>();
            var seen = new bool[count];
            for (int h = 0; h < count; h++)
            {
                if (seen[h])
                {
                    continue;
                }

                var edges = new List<int>();
                var points = new List<Vector2>();
                int current = h;
                while (!seen[current])
                {
                    seen[current] = true;
                    edges.Add(current);
                    points.Add(_vertices[_from[current]]);
                    current = _next[current];
                }

                cycles.Add((edges, points, Polyline2.SignedArea(points)));
            }

            foreach ((List<int> edges, List<Vector2> points, double area) in cycles.Where(c => c.Area > Merge))
            {
                var face = new LineFace(Faces.Count, points);
                foreach (int h in edges)
                {
                    _faceOf[h] = face.Index;
                }

                Faces.Add(face);
            }

            // Vòng âm = đường bao ngoài một cụm nét: nằm trong ô nhỏ nhất chứa nó (cụm khác) → lỗ của ô đó.
            foreach ((List<int> _, List<Vector2> points, double area) in cycles.Where(c => c.Area < -Merge))
            {
                LineFace? owner = Faces.Where(f => f.Area > -area && PolygonClip.Contains(f.Outer, points[0]) && !f.Outer.Any(p => p.DistanceTo(points[0]) <= Merge))
                    .OrderBy(f => f.Area)
                    .FirstOrDefault();
                owner?.Holes.Add(points);
            }
        }

        private double Angle(int h)
        {
            Vector2 d = _vertices[_from[h ^ 1]] - _vertices[_from[h]];
            return Math.Atan2(d.Y, d.X);
        }
    }
}
