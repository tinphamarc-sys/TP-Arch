using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một nét CAD thẳng (Line / đoạn thẳng polyline / nét trong xref) có thể là mặt tường (spec walls/door-free-place.md phần 2).</summary>
    public readonly struct RawSegment
    {
        public RawSegment(Segment2 line, int source, bool cuttable)
        {
            Line = line;
            Source = source;
            Cuttable = cuttable;
        }

        public Segment2 Line { get; }

        /// <summary>Chỉ số nét bên module (để tìm lại đối tượng AutoCAD khi cắt).</summary>
        public int Source { get; }

        /// <summary>Cắt được (nét của chính bản vẽ, layer không khóa) — nét trong xref / layer khóa: chỉ đặt block cửa đè.</summary>
        public bool Cuttable { get; }
    }

    /// <summary>
    /// "Tường tạm" từ hai nét CAD song song (cách 40–600 như <c>RawPlanSolids</c>): tim chạy trên đoạn hai mặt cùng có (hai đầu = nách), dày = khoảng hai mặt ngoài. Hướng chuẩn
    /// (X dương, hoặc Y dương khi đứng) để bản lề / phía mở không đổi theo nét nào vẽ trước. Mặt trái = phía <see cref="Normal"/>.
    /// </summary>
    public sealed class RawWall
    {
        internal RawWall(Vector2 start, Vector2 end, double thickness, IReadOnlyList<(int Source, double Offset, bool Cuttable)> lines, int faceLeft, int faceRight)
        {
            Start = start;
            End = end;
            Thickness = thickness;
            Lines = lines;
            FaceLeft = faceLeft;
            FaceRight = faceRight;
        }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public double Length => Start.DistanceTo(End);

        public Vector2 Direction => (End - Start).Normalized();

        public Vector2 Normal => Direction.PerpendicularLeft();

        public double Thickness { get; }

        /// <summary>Mọi nét thuộc tường (hai mặt + nét lớp trát / hoàn thiện giữa hoặc sát mặt): nguồn, khoảng lệch so với tim (+ = trái), cắt được.</summary>
        public IReadOnlyList<(int Source, double Offset, bool Cuttable)> Lines { get; }

        public int FaceLeft { get; }

        public int FaceRight { get; }

        /// <summary>Hai mặt ngoài cắt được → cắt nét thật; không → chỉ đặt block cửa đè (xref, layer khóa).</summary>
        public bool Cuttable => Lines.Where(l => l.Source == FaceLeft || l.Source == FaceRight).All(l => l.Cuttable);

        /// <summary>Khóa ổn định của tường tạm (cặp mặt + hai đầu, làm tròn 1 mm) — jig giữ cùng một tường khi con trỏ trượt dọc.</summary>
        public string Key => string.Join(":", new[] { FaceLeft, FaceRight }.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Concat(new[] { Start.X, Start.Y, End.X, End.Y }.Select(v => Math.Round(v).ToString(System.Globalization.CultureInfo.InvariantCulture))));

        /// <summary>Điểm tại station <paramref name="station"/> (0 = <see cref="Start"/>) lệch <paramref name="offset"/> (+ = trái).</summary>
        public Vector2 PointAt(double station, double offset) => Start + (Direction * station) + (Normal * offset);

        /// <summary>Khoảng lệch của nét nguồn <paramref name="source"/> so với tim (không thuộc tường → NaN).</summary>
        public double OffsetOf(int source)
        {
            foreach ((int s, double offset, bool _) in Lines)
            {
                if (s == source)
                {
                    return offset;
                }
            }

            return double.NaN;
        }
    }

    /// <summary>Tìm tường tạm từ nét CAD quanh con trỏ (lưới chỉ mục — rê chuột không duyệt cả bản vẽ). Thuần — test <c>RawWallsTests</c>.</summary>
    public sealed class RawWallIndex
    {
        public const double MinThickness = 40;

        public const double MaxThickness = 600;

        /// <summary>Nét song song sát ngoài mặt tường trong khoảng này (mm) = lớp trát / hoàn thiện — gộp vào tường, cắt cùng.</summary>
        public const double FinishGap = 30;

        /// <summary>Đoạn hai mặt cùng có ngắn hơn (mm) → không coi là tường.</summary>
        public const double MinOverlap = 100;

        private const double ParallelSine = 0.005; // ~0,3°: nét đối tác vẽ lệch nhẹ vẫn nhận
        private const double Cell = 1000;
        private const int MaxCandidates = 60;

        private readonly IReadOnlyList<RawSegment> _segments;
        private readonly Dictionary<(long, long), List<int>> _grid = new Dictionary<(long, long), List<int>>();

        public RawWallIndex(IReadOnlyList<RawSegment> segments)
        {
            _segments = (segments ?? Array.Empty<RawSegment>()).Where(s => s.Line.Length >= MinOverlap).ToList();
            for (int i = 0; i < _segments.Count; i++)
            {
                Segment2 line = _segments[i].Line;
                long x0 = CellOf(Math.Min(line.Start.X, line.End.X)), x1 = CellOf(Math.Max(line.Start.X, line.End.X));
                long y0 = CellOf(Math.Min(line.Start.Y, line.End.Y)), y1 = CellOf(Math.Max(line.Start.Y, line.End.Y));
                if ((x1 - x0 + 1) * (y1 - y0 + 1) > 4096)
                {
                    continue; // nét chéo cực dài (khung tên, nét dựng) — không phải tường
                }

                for (long x = x0; x <= x1; x++)
                {
                    for (long y = y0; y <= y1; y++)
                    {
                        if (!_grid.TryGetValue((x, y), out List<int>? bucket))
                        {
                            _grid[(x, y)] = bucket = new List<int>();
                        }

                        bucket.Add(i);
                    }
                }
            }
        }

        public int Count => _segments.Count;

        /// <summary>Mọi nét đã nhận (dài ≥ <see cref="MinOverlap"/>) — đồ nội thất dò tường ngang chắn chỗ đặt.</summary>
        public IReadOnlyList<RawSegment> Segments => _segments;

        /// <summary>
        /// Tường tạm chứa (hoặc cách mặt ≤ <paramref name="reach"/>) điểm <paramref name="point"/>: trong các cặp nét song song cách 40–600 mà con trỏ nằm trong đoạn chung, lấy cặp
        /// con trỏ nằm giữa (gần nhất), rồi cặp MỎNG nhất; nét song song sát ngoài mặt ≤ 30 (lớp trát) gộp vào. Không có → null.
        /// </summary>
        public RawWall? Find(Vector2 point, double reach)
        {
            reach = Math.Max(0, reach);
            List<int> near = Near(point, MaxThickness + reach);
            (int I, int J, double Outside, double Thickness)? best = null;
            for (int a = 0; a < near.Count; a++)
            {
                Segment2 si = _segments[near[a]].Line;
                Vector2 u = si.Direction, n = u.PerpendicularLeft();
                (double loI, double hiI) = Range(si, u);
                const double oi = 0; // nét i là gốc lệch
                double sp = point.Dot(u), op = (point - si.Start).Dot(n);
                for (int b = a + 1; b < near.Count; b++)
                {
                    Segment2 sj = _segments[near[b]].Line;
                    if (Math.Abs(u.Cross(sj.Direction)) > ParallelSine)
                    {
                        continue;
                    }

                    double oj = (((sj.Start + sj.End) / 2) - si.Start).Dot(n);
                    double thickness = Math.Abs(oj - oi);
                    if (thickness < MinThickness - 1e-6 || thickness > MaxThickness + 1e-6)
                    {
                        continue;
                    }

                    (double loJ, double hiJ) = Range(sj, u);
                    double lo = Math.Max(loI, loJ), hi = Math.Min(hiI, hiJ);
                    if (hi - lo < MinOverlap || sp < lo - reach || sp > hi + reach)
                    {
                        continue;
                    }

                    double low = Math.Min(oi, oj), high = Math.Max(oi, oj);
                    double outside = op < low ? low - op : op > high ? op - high : 0;
                    if (outside > reach)
                    {
                        continue;
                    }

                    if (best is null || outside < best.Value.Outside - 1e-6 || (Math.Abs(outside - best.Value.Outside) <= 1e-6 && thickness < best.Value.Thickness - 1e-6))
                    {
                        best = (near[a], near[b], outside, thickness);
                    }
                }
            }

            return best is null ? null : Build(best.Value.I, best.Value.J, near, point);
        }

        private RawWall? Build(int i, int j, List<int> near, Vector2 point)
        {
            // Hướng chuẩn: X dương (đứng: Y dương).
            Vector2 u = _segments[i].Line.Direction;
            if (u.X < -1e-9 || (Math.Abs(u.X) <= 1e-9 && u.Y < 0))
            {
                u = u * -1;
            }

            Vector2 n = u.PerpendicularLeft();
            Vector2 origin = _segments[i].Line.Start;
            double Offset(int k) => (((_segments[k].Line.Start + _segments[k].Line.End) / 2) - origin).Dot(n);
            (double lo, double hi) = Overlap(Range(_segments[i].Line, u), Range(_segments[j].Line, u));
            double sp = point.Dot(u);
            sp = Math.Max(lo, Math.Min(hi, sp));
            int faceLow = Offset(i) <= Offset(j) ? i : j, faceHigh = faceLow == i ? j : i;

            // Nét song song sát ngoài mặt (lớp trát / hoàn thiện), phủ qua chỗ con trỏ → mặt ngoài mới (lặp: nhiều lớp).
            var parallel = near.Where(k => Math.Abs(u.Cross(_segments[k].Line.Direction)) <= ParallelSine).ToList();
            bool Covers(int k)
            {
                (double l, double h) = Range(_segments[k].Line, u);
                return l <= sp + 1e-6 && h >= sp - 1e-6 && Math.Min(h, hi) - Math.Max(l, lo) >= MinOverlap;
            }

            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (int k in parallel)
                {
                    double o = Offset(k);
                    if (k != faceLow && o < Offset(faceLow) - 1e-6 && o >= Offset(faceLow) - FinishGap && Covers(k) && Offset(faceHigh) - o <= MaxThickness)
                    {
                        faceLow = k;
                        grew = true;
                    }
                    else if (k != faceHigh && o > Offset(faceHigh) + 1e-6 && o <= Offset(faceHigh) + FinishGap && Covers(k) && o - Offset(faceLow) <= MaxThickness)
                    {
                        faceHigh = k;
                        grew = true;
                    }
                }
            }

            (lo, hi) = Overlap((lo, hi), Overlap(Range(_segments[faceLow].Line, u), Range(_segments[faceHigh].Line, u)));
            if (hi - lo < MinOverlap)
            {
                return null;
            }

            double fLow = Offset(faceLow), fHigh = Offset(faceHigh), mid = (fLow + fHigh) / 2;
            var lines = new List<(int, double, bool)>();
            foreach (int k in parallel)
            {
                double o = Offset(k);
                (double l, double h) = Range(_segments[k].Line, u);
                if (o >= fLow - 1e-6 && o <= fHigh + 1e-6 && Math.Min(h, hi) - Math.Max(l, lo) > 1)
                {
                    lines.Add((_segments[k].Source, o - mid, _segments[k].Cuttable));
                }
            }

            Vector2 start = (u * lo) + (n * (mid + origin.Dot(n)));
            Vector2 end = (u * hi) + (n * (mid + origin.Dot(n)));
            return new RawWall(start, end, fHigh - fLow, lines, _segments[faceHigh].Source, _segments[faceLow].Source);
        }

        private List<int> Near(Vector2 point, double radius)
        {
            var seen = new HashSet<int>();
            long x0 = CellOf(point.X - radius), x1 = CellOf(point.X + radius), y0 = CellOf(point.Y - radius), y1 = CellOf(point.Y + radius);
            for (long x = x0; x <= x1; x++)
            {
                for (long y = y0; y <= y1; y++)
                {
                    if (_grid.TryGetValue((x, y), out List<int>? bucket))
                    {
                        foreach (int k in bucket)
                        {
                            seen.Add(k);
                        }
                    }
                }
            }

            return seen.Select(k => (k, d: _segments[k].Line.DistanceTo(point)))
                .Where(c => c.d <= radius)
                .OrderBy(c => c.d)
                .Take(MaxCandidates)
                .Select(c => c.k)
                .ToList();
        }

        private static (double Lo, double Hi) Range(Segment2 line, Vector2 u)
        {
            double a = line.Start.Dot(u), b = line.End.Dot(u);
            return (Math.Min(a, b), Math.Max(a, b));
        }

        private static (double Lo, double Hi) Overlap((double Lo, double Hi) a, (double Lo, double Hi) b) => (Math.Max(a.Lo, b.Lo), Math.Min(a.Hi, b.Hi));

        private static long CellOf(double v) => (long)Math.Floor(v / Cell);
    }

    /// <summary>Luật tường tạm từ nét CAD — thuần, test <c>RawWallsTests</c>.</summary>
    public static class RawWalls
    {
        /// <summary>
        /// Tường trong bộ nhớ (KHÔNG vẽ, không lưu) để jig đặt cửa dùng đúng bộ tính nách / EQ / Tab của tường tool: tim = <see cref="RawWall.Start"/> → <see cref="RawWall.End"/>, căn
        /// giữa, dày = khoảng hai mặt. Cửa tool đã đặt trên tường tạm này (block cửa tự do — tâm nằm trong bề dày, cùng hướng) thành ô cửa để không đặt chồng.
        /// </summary>
        public static Wall ToWall(RawWall raw, IEnumerable<(Vector2 Center, Vector2 Direction, double Width)>? doors)
        {
            if (raw is null)
            {
                throw new ArgumentNullException(nameof(raw));
            }

            Wall wall = Wall.CreateNew();
            wall.Name = string.Empty;
            wall.Path = new List<WallVertex> { new WallVertex(raw.Start.X, raw.Start.Y), new WallVertex(raw.End.X, raw.End.Y) };
            wall.Thickness = raw.Thickness;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            Vector2 u = raw.Direction, n = raw.Normal;
            double length = raw.Length;
            foreach ((Vector2 center, Vector2 direction, double width) in doors ?? Array.Empty<(Vector2, Vector2, double)>())
            {
                if (width < 1 || direction.Length < Tolerance.Length || Math.Abs(u.Cross(direction.Normalized())) > 0.05)
                {
                    continue;
                }

                Vector2 d = center - raw.Start;
                double station = d.Dot(u);
                if (Math.Abs(d.Dot(n)) > (raw.Thickness / 2) + 1 || station < -width / 2 || station > length + (width / 2))
                {
                    continue;
                }

                wall.Openings.Add(new WallOpening { Id = Guid.NewGuid().ToString("D"), Station = station, Width = width });
            }

            return wall;
        }
    }
}
