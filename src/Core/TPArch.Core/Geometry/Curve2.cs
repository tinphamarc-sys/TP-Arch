using System;
using System.Collections.Generic;

namespace TPArch.Core.Geometry
{
    public enum CurveKind
    {
        Line,
        Arc,
    }

    /// <summary>
    /// Đường cong 2D có giới hạn: đoạn thẳng hoặc cung tròn (ngược chiều kim đồng hồ từ góc đầu tới góc cuối).
    /// Dùng chung cho trục lưới, tường cong, dầm cong (spec docs/specs/project/grid-v2.md mục Hình học 1).
    /// Tham số t chạy 0 → 1 theo chiều dài. Bất biến.
    /// </summary>
    public sealed class Curve2
    {
        private Curve2(CurveKind kind, Vector2 start, Vector2 end, Vector2 center, double radius, double startAngle, double sweep)
        {
            Kind = kind;
            LineStart = start;
            LineEnd = end;
            Center = center;
            Radius = radius;
            StartAngle = startAngle;
            Sweep = sweep;
        }

        public CurveKind Kind { get; }

        public bool IsArc => Kind == CurveKind.Arc;

        /// <summary>Tâm cung (đoạn thẳng: không dùng).</summary>
        public Vector2 Center { get; }

        public double Radius { get; }

        /// <summary>Góc đầu của cung (radian).</summary>
        public double StartAngle { get; }

        /// <summary>Góc quét của cung (radian, &gt; 0, ≤ 2π).</summary>
        public double Sweep { get; }

        public double EndAngle => StartAngle + Sweep;

        private Vector2 LineStart { get; }

        private Vector2 LineEnd { get; }

        public Vector2 Start => IsArc ? OnCircle(StartAngle) : LineStart;

        public Vector2 End => IsArc ? OnCircle(EndAngle) : LineEnd;

        public double Length => IsArc ? Radius * Sweep : (LineEnd - LineStart).Length;

        public static Curve2 Line(Vector2 start, Vector2 end)
        {
            if (start.DistanceTo(end) < Tolerance.Length)
            {
                throw new ArgumentException("Đoạn thẳng có độ dài bằng 0.");
            }

            return new Curve2(CurveKind.Line, start, end, default, 0, 0, 0);
        }

        public static Curve2 Line(Segment2 segment) => Line(segment.Start, segment.End);

        /// <param name="sweep">Góc quét ngược chiều kim đồng hồ (radian), 0 &lt; sweep ≤ 2π.</param>
        public static Curve2 Arc(Vector2 center, double radius, double startAngle, double sweep)
        {
            if (!(radius > Tolerance.Length))
            {
                throw new ArgumentException("Bán kính cung phải lớn hơn 0.");
            }

            if (!(sweep > Tolerance.Unit) || sweep > (2 * Math.PI) + Tolerance.Unit)
            {
                throw new ArgumentException("Góc quét của cung phải trong khoảng (0, 2π].");
            }

            return new Curve2(CurveKind.Arc, default, default, center, radius, startAngle, Math.Min(sweep, 2 * Math.PI));
        }

        public Vector2 PointAt(double t) =>
            IsArc ? OnCircle(StartAngle + (Sweep * t)) : LineStart + ((LineEnd - LineStart) * t);

        /// <summary>Tiếp tuyến đơn vị theo chiều tăng t.</summary>
        public Vector2 TangentAt(double t)
        {
            if (!IsArc)
            {
                return (LineEnd - LineStart).Normalized();
            }

            double a = StartAngle + (Sweep * t);
            return new Vector2(-Math.Sin(a), Math.Cos(a));
        }

        /// <summary>Tham số t ∈ [0, 1] của điểm trên đường gần <paramref name="point"/> nhất.</summary>
        public double ClosestParameter(Vector2 point)
        {
            if (!IsArc)
            {
                double t = new Segment2(LineStart, LineEnd).ProjectParameter(point);
                return Clamp01(t);
            }

            Vector2 d = point - Center;
            if (d.Length < Tolerance.Length)
            {
                return 0;
            }

            double rel = Angles.Normalize(d.Angle - StartAngle);
            if (rel <= Sweep)
            {
                return rel / Sweep;
            }

            // Ngoài cung: đầu nào gần hơn.
            return point.DistanceTo(Start) <= point.DistanceTo(End) ? 0 : 1;
        }

        public Vector2 ClosestPoint(Vector2 point) => PointAt(ClosestParameter(point));

        public double DistanceTo(Vector2 point) => ClosestPoint(point).DistanceTo(point);

        /// <summary>Tham số t (có thể ngoài [0, 1]) của một điểm NẰM TRÊN đường chứa / đường tròn chứa.</summary>
        public double ParameterOf(Vector2 pointOnCarrier)
        {
            if (!IsArc)
            {
                return new Segment2(LineStart, LineEnd).ProjectParameter(pointOnCarrier);
            }

            double rel = Angles.Normalize((pointOnCarrier - Center).Angle - StartAngle);
            // Điểm nằm "trước" góc đầu gần hơn phía sau góc cuối → tham số âm.
            double after = rel - Sweep;
            double before = (2 * Math.PI) - rel;
            if (rel > Sweep && before < after)
            {
                return -before / Sweep;
            }

            return rel / Sweep;
        }

        /// <summary>
        /// Đường song song. <paramref name="distance"/> &gt; 0 dời sang TRÁI theo chiều đường (cung ngược chiều kim đồng hồ:
        /// trái = vào tâm → bán kính giảm).
        /// </summary>
        public Curve2 Offset(double distance)
        {
            if (!IsArc)
            {
                Segment2 s = new Segment2(LineStart, LineEnd).Offset(distance);
                return Line(s.Start, s.End);
            }

            return Arc(Center, Radius - distance, StartAngle, Sweep);
        }

        /// <summary>Phần đường từ t0 tới t1 (0 ≤ t0 &lt; t1 ≤ 1, hoặc ngoài [0, 1] để kéo dài).</summary>
        public Curve2 Sub(double t0, double t1)
        {
            if (!(t1 > t0))
            {
                throw new ArgumentException("Cần t1 > t0.");
            }

            return IsArc
                ? Arc(Center, Radius, StartAngle + (Sweep * t0), Math.Min(Sweep * (t1 - t0), 2 * Math.PI))
                : Line(PointAt(t0), PointAt(t1));
        }

        /// <summary>Chia thành các điểm (gồm hai đầu) sao cho dây cung lệch khỏi cung không quá <paramref name="maxSagitta"/> mm.</summary>
        public IReadOnlyList<Vector2> Tessellate(double maxSagitta)
        {
            if (!IsArc)
            {
                return new[] { LineStart, LineEnd };
            }

            double s = Math.Max(maxSagitta, Tolerance.Length);
            double step = s >= Radius ? Math.PI / 2 : 2 * Math.Acos(1 - (s / Radius));
            int count = Math.Max(1, (int)Math.Ceiling(Sweep / Math.Max(step, 1e-6)));
            var points = new List<Vector2>(count + 1);
            for (int i = 0; i <= count; i++)
            {
                points.Add(PointAt((double)i / count));
            }

            return points;
        }

        /// <summary>Khung bao trục (min, max).</summary>
        public (Vector2 Min, Vector2 Max) Bounds()
        {
            var points = new List<Vector2> { Start, End };
            if (IsArc)
            {
                for (int k = -4; k <= 8; k++)
                {
                    double a = k * Math.PI / 2;
                    double rel = a - StartAngle;
                    if (rel >= -Tolerance.Unit && rel <= Sweep + Tolerance.Unit)
                    {
                        points.Add(OnCircle(a));
                    }
                }
            }

            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (Vector2 p in points)
            {
                minX = Math.Min(minX, p.X);
                minY = Math.Min(minY, p.Y);
                maxX = Math.Max(maxX, p.X);
                maxY = Math.Max(maxY, p.Y);
            }

            return (new Vector2(minX, minY), new Vector2(maxX, maxY));
        }

        public override string ToString() =>
            IsArc ? $"Cung tâm {Center} R{Radius:0.###} {StartAngle:0.####}+{Sweep:0.####}" : $"{LineStart} → {LineEnd}";

        private Vector2 OnCircle(double angle) => Center + new Vector2(Radius * Math.Cos(angle), Radius * Math.Sin(angle));

        private static double Clamp01(double t) => t < 0 ? 0 : (t > 1 ? 1 : t);
    }

    /// <summary>Tiện ích góc (radian).</summary>
    public static class Angles
    {
        /// <summary>Đưa góc về [0, 2π).</summary>
        public static double Normalize(double angle)
        {
            double twoPi = 2 * Math.PI;
            double a = angle % twoPi;
            if (a < 0)
            {
                a += twoPi;
            }

            return a >= twoPi - 1e-12 ? 0 : a;
        }

        /// <summary>Đưa góc về [reference − π, reference + π).</summary>
        public static double Near(double angle, double reference)
        {
            double d = Normalize(angle - reference + Math.PI) - Math.PI;
            return reference + d;
        }

        public static double ToRadians(double degrees) => degrees * Math.PI / 180;

        public static double ToDegrees(double radians) => radians * 180 / Math.PI;

        public static Vector2 Direction(double angle) => new Vector2(Math.Cos(angle), Math.Sin(angle));
    }

    /// <summary>
    /// Giao điểm giữa đường thẳng / đường tròn KHÔNG giới hạn (dùng cho lưới: trục chưa cắt độ dài) và giữa
    /// <see cref="Curve2"/> có giới hạn. Spec grid-v2 mục Hình học 2.
    /// </summary>
    public static class CurveIntersect
    {
        /// <summary>Giao hai đường thẳng p + s·u và q + r·v (u, v đơn vị). Trả về s, r theo mm.</summary>
        public static bool LineLine(Vector2 p, Vector2 u, Vector2 q, Vector2 v, out double s, out double r)
        {
            double denominator = u.Cross(v);
            if (Math.Abs(denominator) <= Tolerance.Unit)
            {
                s = r = double.NaN;
                return false;
            }

            Vector2 qp = q - p;
            s = qp.Cross(v) / denominator;
            r = qp.Cross(u) / denominator;
            return true;
        }

        /// <summary>Giao đường thẳng p + s·u (u đơn vị) với đường tròn: 0–2 giá trị s (tiếp xúc = 1).</summary>
        public static IReadOnlyList<double> LineCircle(Vector2 p, Vector2 u, Vector2 center, double radius)
        {
            Vector2 f = p - center;
            double b = f.Dot(u);
            double c = f.LengthSquared - (radius * radius);
            double disc = (b * b) - c;
            double tolerance = Tolerance.Length * radius;
            if (disc < -tolerance)
            {
                return Array.Empty<double>();
            }

            if (disc <= tolerance)
            {
                return new[] { -b };
            }

            double root = Math.Sqrt(disc);
            return new[] { -b - root, -b + root };
        }

        /// <summary>Giao hai đường tròn: 0–2 điểm (trùng tâm → không có).</summary>
        public static IReadOnlyList<Vector2> CircleCircle(Vector2 c1, double r1, Vector2 c2, double r2)
        {
            Vector2 d = c2 - c1;
            double dist = d.Length;
            if (dist < Tolerance.Length || dist > r1 + r2 + Tolerance.Length || dist < Math.Abs(r1 - r2) - Tolerance.Length)
            {
                return Array.Empty<Vector2>();
            }

            double a = ((r1 * r1) - (r2 * r2) + (dist * dist)) / (2 * dist);
            double h2 = (r1 * r1) - (a * a);
            Vector2 unit = d / dist;
            Vector2 mid = c1 + (unit * a);
            if (h2 <= Tolerance.Length * Math.Max(r1, r2))
            {
                return new[] { mid };
            }

            double h = Math.Sqrt(h2);
            Vector2 n = unit.PerpendicularLeft() * h;
            return new[] { mid + n, mid - n };
        }

        /// <summary>Giao hai đường có giới hạn (sai số đầu mút <paramref name="tolerance"/> mm). Trả về điểm + tham số trên mỗi đường.</summary>
        public static IReadOnlyList<(Vector2 Point, double Ta, double Tb)> Between(Curve2 a, Curve2 b, double tolerance = Tolerance.Length)
        {
            var candidates = new List<Vector2>();
            if (!a.IsArc && !b.IsArc)
            {
                Vector2 u = a.TangentAt(0), v = b.TangentAt(0);
                if (LineLine(a.Start, u, b.Start, v, out double s, out _))
                {
                    candidates.Add(a.Start + (u * s));
                }
            }
            else if (a.IsArc && b.IsArc)
            {
                candidates.AddRange(CircleCircle(a.Center, a.Radius, b.Center, b.Radius));
            }
            else
            {
                Curve2 line = a.IsArc ? b : a;
                Curve2 arc = a.IsArc ? a : b;
                Vector2 u = line.TangentAt(0);
                foreach (double s in LineCircle(line.Start, u, arc.Center, arc.Radius))
                {
                    candidates.Add(line.Start + (u * s));
                }
            }

            var result = new List<(Vector2, double, double)>();
            foreach (Vector2 point in candidates)
            {
                if (a.DistanceTo(point) <= tolerance && b.DistanceTo(point) <= tolerance)
                {
                    result.Add((point, a.ClosestParameter(point), b.ClosestParameter(point)));
                }
            }

            return result;
        }
    }
}
