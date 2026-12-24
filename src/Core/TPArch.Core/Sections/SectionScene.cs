using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Core.Sections
{
    /// <summary>Một nét đang có quanh chỗ vẽ (mm bản vẽ).</summary>
    public sealed class SectionEdge
    {
        /// <param name="kind">Loại cấu kiện của nét (<see cref="SolidKinds"/>); rỗng = nét thường.</param>
        /// <param name="facing">Nét ngang của hình kín: +1 đặc ở dưới (mặt sàn), −1 đặc ở trên (đáy sàn, đáy dầm); 0 = không rõ.</param>
        public SectionEdge(Segment2 line, int source, string kind = "", int facing = 0)
        {
            Line = line;
            Source = source;
            Kind = kind ?? string.Empty;
            Facing = facing;
        }

        public Segment2 Line { get; }

        /// <summary>Đối tượng chứa nét (số thứ tự do bên đọc đặt).</summary>
        public int Source { get; }

        public string Kind { get; }

        public int Facing { get; }

        /// <summary>Sàn, dầm: chỗ tường và cột dừng.</summary>
        public bool IsStructure => Kind == SolidKinds.Slab || Kind == SolidKinds.Beam;

        /// <summary>Nét ngang hoặc dốc dưới 45°.</summary>
        public bool IsFlat => Math.Abs(Line.Vector.Y) <= Math.Abs(Line.Vector.X);

        public double YAt(double x)
        {
            Vector2 v = Line.Vector;
            return Math.Abs(v.X) < 1e-9 ? Line.Start.Y : Line.Start.Y + ((x - Line.Start.X) * v.Y / v.X);
        }

        public double XAt(double y)
        {
            Vector2 v = Line.Vector;
            return Math.Abs(v.Y) < 1e-9 ? Line.Start.X : Line.Start.X + ((y - Line.Start.Y) * v.X / v.Y);
        }
    }

    /// <summary>Nét gặp khi dò: toạ độ (cao khi dò lên / xuống, ngang khi dò trái / phải).</summary>
    public readonly struct SectionHit
    {
        public SectionHit(double at, SectionEdge edge)
        {
            At = at;
            Edge = edge;
        }

        public double At { get; }

        public SectionEdge Edge { get; }
    }

    /// <summary>
    /// Nét quanh chỗ vẽ, để tường tự chạm sàn – đáy dầm, dầm tự treo dưới sàn, dim tạm tới cấu kiện bên cạnh (spec docs/specs/ui/draw-any-view.md). Đọc bản vẽ MỘT lần khi vào
    /// lệnh; vẽ thêm món nào thì thêm nét món đó. Chia ô 500 mm nên mỗi lần rê chỉ xét nét ở đúng cột / hàng con trỏ.
    /// </summary>
    public sealed class SectionScene
    {
        private const double Cell = 500;

        private readonly List<SectionEdge> _edges = new List<SectionEdge>();
        private readonly HashSet<int> _removed = new HashSet<int>();
        private readonly Dictionary<long, List<int>> _columns = new Dictionary<long, List<int>>();
        private readonly Dictionary<long, List<int>> _rows = new Dictionary<long, List<int>>();
        private int _nextSource;

        public int Count => _edges.Count;

        /// <summary>Số thứ tự cho một đối tượng mới.</summary>
        public int NewSource() => ++_nextSource;

        public void Add(SectionEdge edge)
        {
            if (edge is null)
            {
                throw new ArgumentNullException(nameof(edge));
            }

            if (edge.Line.Length < 1)
            {
                return;
            }

            _nextSource = Math.Max(_nextSource, edge.Source);
            int index = _edges.Count;
            _edges.Add(edge);
            Vector2 a = edge.Line.Start, b = edge.Line.End;
            if (edge.IsFlat)
            {
                Put(_columns, a.X, b.X, index);
            }

            if (Math.Abs(edge.Line.Vector.X) <= Math.Abs(edge.Line.Vector.Y))
            {
                Put(_rows, a.Y, b.Y, index);
            }
        }

        /// <summary>Thêm một hình (kín: biết mặt trên / mặt dưới). Trả về số thứ tự của hình.</summary>
        public int AddShape(IReadOnlyList<Vector2> points, bool closed, string kind = "", int source = 0)
        {
            int id = source > 0 ? source : NewSource();
            double sign = closed ? Math.Sign(Polyline2.SignedArea(points)) : 0;
            foreach (Segment2 s in Polyline2.Segments(points, closed))
            {
                double inside = s.Vector.X * sign; // ngược chiều kim: đi sang phải thì phần đặc ở trên
                Add(new SectionEdge(s, id, kind, inside > 1e-9 ? -1 : inside < -1e-9 ? 1 : 0));
            }

            return id;
        }

        /// <summary>Bỏ nét của một đối tượng (lùi món vừa đặt).</summary>
        public void Remove(int source) => _removed.Add(source);

        /// <summary>Nét ngang gần nhất phía trên điểm, cách từ <paramref name="gap"/> tới <paramref name="reach"/>.</summary>
        public SectionHit? Up(double x, double y, double gap, double reach, Func<SectionEdge, bool>? accept = null) => Vertical(x, y, 1, gap, reach, accept);

        /// <summary>Nét ngang gần nhất phía dưới điểm.</summary>
        public SectionHit? Down(double x, double y, double gap, double reach, Func<SectionEdge, bool>? accept = null) => Vertical(x, y, -1, gap, reach, accept);

        public SectionHit? Right(double x, double y, double gap, double reach, Func<SectionEdge, bool>? accept = null) => Horizontal(x, y, 1, gap, reach, accept);

        public SectionHit? Left(double x, double y, double gap, double reach, Func<SectionEdge, bool>? accept = null) => Horizontal(x, y, -1, gap, reach, accept);

        private SectionHit? Vertical(double x, double y, int direction, double gap, double reach, Func<SectionEdge, bool>? accept)
        {
            SectionHit? best = null;
            double nearest = reach;
            foreach (int index in At(_columns, x))
            {
                SectionEdge edge = _edges[index];
                if (_removed.Contains(edge.Source) || x < Math.Min(edge.Line.Start.X, edge.Line.End.X) - 1e-6 || x > Math.Max(edge.Line.Start.X, edge.Line.End.X) + 1e-6)
                {
                    continue;
                }

                double at = edge.YAt(x), distance = (at - y) * direction;
                if (distance >= gap && distance <= nearest && (accept is null || accept(edge)))
                {
                    nearest = distance;
                    best = new SectionHit(at, edge);
                }
            }

            return best;
        }

        private SectionHit? Horizontal(double x, double y, int direction, double gap, double reach, Func<SectionEdge, bool>? accept)
        {
            SectionHit? best = null;
            double nearest = reach;
            foreach (int index in At(_rows, y))
            {
                SectionEdge edge = _edges[index];
                if (_removed.Contains(edge.Source) || y < Math.Min(edge.Line.Start.Y, edge.Line.End.Y) - 1e-6 || y > Math.Max(edge.Line.Start.Y, edge.Line.End.Y) + 1e-6)
                {
                    continue;
                }

                double at = edge.XAt(y), distance = (at - x) * direction;
                if (distance >= gap && distance <= nearest && (accept is null || accept(edge)))
                {
                    nearest = distance;
                    best = new SectionHit(at, edge);
                }
            }

            return best;
        }

        private static IEnumerable<int> At(Dictionary<long, List<int>> cells, double value) =>
            cells.TryGetValue(Key(value), out List<int>? list) ? list : Enumerable.Empty<int>();

        private static void Put(Dictionary<long, List<int>> cells, double a, double b, int index)
        {
            long from = Key(Math.Min(a, b) - 1e-6), to = Key(Math.Max(a, b) + 1e-6);
            for (long key = from; key <= to && key - from < 4000; key++)
            {
                if (!cells.TryGetValue(key, out List<int>? list))
                {
                    cells[key] = list = new List<int>();
                }

                list.Add(index);
            }
        }

        private static long Key(double value) => (long)Math.Floor(value / Cell);
    }
}
