using System;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Đoạn thẳng 2D có hướng (Start → End). Nền tảng cho tim tường, mép tường, offset và giao tường (P1–P2).
    /// </summary>
    public readonly struct Segment2
    {
        public Segment2(Vector2 start, Vector2 end)
        {
            Start = start;
            End = end;
        }

        public Vector2 Start { get; }

        public Vector2 End { get; }

        public Vector2 Vector => End - Start;

        public double Length => Vector.Length;

        public bool IsDegenerate => Length < Tolerance.Length;

        /// <summary>Hướng đơn vị Start → End.</summary>
        public Vector2 Direction => Vector.Normalized();

        /// <summary>Pháp tuyến đơn vị bên TRÁI khi đi từ Start tới End.</summary>
        public Vector2 LeftNormal => Direction.PerpendicularLeft();

        /// <summary>Điểm theo tham số t (0 = Start, 1 = End).</summary>
        public Vector2 PointAt(double t) => Start + (Vector * t);

        /// <summary>
        /// Dời song song. <paramref name="distance"/> &gt; 0 dời sang TRÁI, &lt; 0 sang PHẢI (mm).
        /// Dùng để dựng mép tường từ tim / mép trái / mép phải.
        /// </summary>
        public Segment2 Offset(double distance)
        {
            Vector2 shift = LeftNormal * distance;
            return new Segment2(Start + shift, End + shift);
        }

        public Segment2 Reversed() => new Segment2(End, Start);

        /// <summary>
        /// Giao điểm của HAI ĐƯỜNG THẲNG chứa hai đoạn (không giới hạn trong đoạn).
        /// Trả về false nếu song song hoặc trùng phương.
        /// </summary>
        public bool TryIntersectLines(Segment2 other, out Vector2 point, out double tThis, out double tOther)
        {
            Vector2 r = Vector;
            Vector2 s = other.Vector;
            double denominator = r.Cross(s);

            if (Math.Abs(denominator) <= Tolerance.Unit * r.Length * s.Length)
            {
                point = default;
                tThis = double.NaN;
                tOther = double.NaN;
                return false;
            }

            Vector2 qp = other.Start - Start;
            tThis = qp.Cross(s) / denominator;
            tOther = qp.Cross(r) / denominator;
            point = PointAt(tThis);
            return true;
        }

        /// <summary>Hình chiếu vuông góc của điểm lên đường thẳng chứa đoạn, trả về tham số t.</summary>
        public double ProjectParameter(Vector2 point)
        {
            Vector2 v = Vector;
            double lengthSquared = v.LengthSquared;
            if (lengthSquared < Tolerance.Length * Tolerance.Length)
            {
                return 0;
            }

            return (point - Start).Dot(v) / lengthSquared;
        }

        /// <summary>Khoảng cách ngắn nhất từ điểm tới ĐOẠN thẳng.</summary>
        public double DistanceTo(Vector2 point)
        {
            double t = ProjectParameter(point);
            if (t < 0)
            {
                t = 0;
            }
            else if (t > 1)
            {
                t = 1;
            }

            return PointAt(t).DistanceTo(point);
        }

        public override string ToString() => $"{Start} → {End}";
    }
}
