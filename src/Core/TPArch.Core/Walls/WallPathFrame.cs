using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Hệ toạ độ dọc đường vẽ tường: station (khoảng cách từ điểm đầu) ↔ đoạn + vị trí trong đoạn ↔ điểm (có dời song song).
    /// Dùng cho lỗ mở / cửa (spec opening.md). Đường đã bỏ điểm trùng (WallGeometry).
    /// </summary>
    public sealed class WallPathFrame
    {
        private readonly double[] _starts;

        public WallPathFrame(IReadOnlyList<Vector2> path, bool closed)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Closed = closed;
            Segments = Polyline2.Segments(path, closed);
            _starts = new double[Segments.Count];
            double total = 0;
            for (int i = 0; i < Segments.Count; i++)
            {
                _starts[i] = total;
                total += Segments[i].Length;
            }

            Total = total;
        }

        public IReadOnlyList<Vector2> Path { get; }

        public bool Closed { get; }

        public List<Segment2> Segments { get; }

        /// <summary>Tổng chiều dài đường vẽ.</summary>
        public double Total { get; }

        public double SegmentStart(int segment) => _starts[segment];

        /// <summary>Hướng đơn vị của đoạn.</summary>
        public Vector2 Direction(int segment) => Segments[segment].Direction;

        /// <summary>Pháp tuyến đơn vị về phía TRÁI của đoạn (theo chiều vẽ).</summary>
        public Vector2 Normal(int segment)
        {
            Vector2 u = Direction(segment);
            return new Vector2(-u.Y, u.X);
        }

        /// <summary>Điểm cách đầu đoạn một khoảng <paramref name="t"/>, dời sang trái <paramref name="offset"/> (âm = sang phải).</summary>
        public Vector2 PointAt(int segment, double t, double offset) =>
            Segments[segment].Start + (Direction(segment) * t) + (Normal(segment) * offset);

        /// <summary>
        /// Station → (đoạn, vị trí trong đoạn). Tường kín: station được lấy theo modulo chiều dài.
        /// Tường hở: station ngoài [0, Total] trả về false.
        /// </summary>
        public bool Locate(double station, out int segment, out double t)
        {
            segment = 0;
            t = 0;
            if (Segments.Count == 0 || Total <= Tolerance.Length)
            {
                return false;
            }

            if (Closed)
            {
                station %= Total;
                if (station < 0)
                {
                    station += Total;
                }
            }
            else if (station < -Tolerance.Length || station > Total + Tolerance.Length)
            {
                return false;
            }

            for (int i = 0; i < Segments.Count; i++)
            {
                double length = Segments[i].Length;
                if (station <= _starts[i] + length + Tolerance.Length || i == Segments.Count - 1)
                {
                    segment = i;
                    t = Math.Min(Math.Max(station - _starts[i], 0), length);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Chiếu một điểm lên đường vẽ: trả về station gần nhất; <paramref name="side"/> &gt; 0 nếu điểm ở bên TRÁI.</summary>
        public double Project(Vector2 point, out double side)
        {
            double best = double.MaxValue;
            double bestStation = 0;
            side = 0;
            for (int i = 0; i < Segments.Count; i++)
            {
                Segment2 s = Segments[i];
                double length = s.Length;
                if (length <= Tolerance.Length)
                {
                    continue;
                }

                Vector2 u = s.Direction;
                double t = Math.Min(Math.Max((point - s.Start).Dot(u), 0), length);
                Vector2 foot = s.Start + (u * t);
                double distance = point.DistanceTo(foot);
                if (distance < best)
                {
                    best = distance;
                    bestStation = _starts[i] + t;
                    side = u.Cross(point - s.Start);
                }
            }

            return bestStation;
        }

        /// <summary>
        /// Các điểm của một đường song song (đã tính sẵn đỉnh nối vát = <paramref name="offsetVertices"/>, dời <paramref name="offset"/>)
        /// đi từ station <paramref name="from"/> tới <paramref name="to"/>. Tường kín cho phép to &gt; Total (vòng qua điểm đầu).
        /// </summary>
        public List<Vector2> Extract(IReadOnlyList<Vector2> offsetVertices, double offset, double from, double to)
        {
            var points = new List<Vector2>();
            if (!LocateUnrolled(from, out int ka, out double ta) || !LocateUnrolled(to, out int kb, out double tb))
            {
                return points;
            }

            int m = Segments.Count;
            int n = offsetVertices.Count;

            // Đầu / cuối đoạn trích rơi ĐÚNG đỉnh gấp (vd. khoảng hở chữ T dừng ở góc — lỗi 29/10) → dùng góc của nét dời (điểm vát), không phải điểm vuông góc
            // trên đoạn kế (thiếu một khúc mép bằng bề dời ở góc ngoài).
            int? va = CornerAt(ka, ta);
            int? vb = CornerAt(kb, tb);
            points.Add(va.HasValue ? offsetVertices[va.Value % n] : PointAt(ka % m, ta, offset));
            int firstCorner = va.HasValue ? va.Value + 1 : ka + 1;
            int lastCorner = vb.HasValue ? vb.Value - 1 : kb;
            for (int c = firstCorner; c <= lastCorner; c++)
            {
                points.Add(offsetVertices[c % n]);
            }

            points.Add(vb.HasValue ? offsetVertices[vb.Value % n] : PointAt(kb % m, tb, offset));
            return Polyline2.RemoveDuplicates(points, false);
        }

        /// <summary>Chỉ số đỉnh gấp (chưa chia lấy dư khi tường kín) nếu điểm (đoạn k, t) trùng đỉnh giữa hai đoạn; null nếu không (hoặc là đầu tường hở).</summary>
        private int? CornerAt(int k, double t)
        {
            int m = Segments.Count;
            if (Math.Abs(t) <= Tolerance.Length && (k > 0 || Closed))
            {
                return k;
            }

            if (Math.Abs(t - Segments[k % m].Length) <= Tolerance.Length && (k < m - 1 || Closed))
            {
                return k + 1;
            }

            return null;
        }

        /// <summary>
        /// Như <see cref="Locate"/> nhưng tường kín cho station trong [Total, 2·Total) trả về chỉ số đoạn + m;
        /// tường hở cho station ngoài [0, Total] (đoạn kéo dài ở đầu / cuối khi nối tường — spec wall-joins.md).
        /// </summary>
        private bool LocateUnrolled(double station, out int segment, out double t)
        {
            if (!Closed && Segments.Count > 0 && Total > Tolerance.Length)
            {
                if (station < 0)
                {
                    segment = 0;
                    t = station;
                    return true;
                }

                if (station > Total)
                {
                    segment = Segments.Count - 1;
                    t = station - _starts[segment];
                    return true;
                }
            }

            if (Closed && station >= Total - Tolerance.Length && station > Tolerance.Length)
            {
                bool ok = Locate(station - Total, out segment, out t);
                // station == Total đúng điểm đầu vòng sau → coi như cuối đoạn cuối của vòng đầu.
                if (ok && station - Total <= Tolerance.Length)
                {
                    segment = Segments.Count - 1;
                    t = Segments[segment].Length;
                    return true;
                }

                segment += Segments.Count;
                return ok;
            }

            return Locate(station, out segment, out t);
        }
    }
}
