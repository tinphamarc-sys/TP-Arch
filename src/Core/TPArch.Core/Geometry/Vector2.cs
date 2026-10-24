using System;
using System.Globalization;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Vector / điểm 2D trên mặt bằng, đơn vị mm. Bất biến (immutable).
    /// Không phụ thuộc AutoCAD: lớp Cad adapter chuyển đổi sang Point2d/Point3d.
    /// </summary>
    public readonly struct Vector2 : IEquatable<Vector2>
    {
        public Vector2(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }

        public double Y { get; }

        public static Vector2 Zero => new Vector2(0, 0);

        public static Vector2 UnitX => new Vector2(1, 0);

        public static Vector2 UnitY => new Vector2(0, 1);

        public double Length => Math.Sqrt((X * X) + (Y * Y));

        public double LengthSquared => (X * X) + (Y * Y);

        /// <summary>Góc so với trục X, radian, trong khoảng (-π, π].</summary>
        public double Angle => Math.Atan2(Y, X);

        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.X + b.X, a.Y + b.Y);

        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.X - b.X, a.Y - b.Y);

        public static Vector2 operator -(Vector2 v) => new Vector2(-v.X, -v.Y);

        public static Vector2 operator *(Vector2 v, double s) => new Vector2(v.X * s, v.Y * s);

        public static Vector2 operator *(double s, Vector2 v) => new Vector2(v.X * s, v.Y * s);

        public static Vector2 operator /(Vector2 v, double s) => new Vector2(v.X / s, v.Y / s);

        public static bool operator ==(Vector2 a, Vector2 b) => a.Equals(b);

        public static bool operator !=(Vector2 a, Vector2 b) => !a.Equals(b);

        /// <summary>Vector đơn vị cùng hướng. Ném lỗi nếu vector gần bằng 0.</summary>
        public Vector2 Normalized()
        {
            double length = Length;
            if (length < Tolerance.Length)
            {
                throw new InvalidOperationException("Không thể chuẩn hóa vector có độ dài bằng 0.");
            }

            return new Vector2(X / length, Y / length);
        }

        /// <summary>Vector vuông góc, xoay +90° (bên trái khi nhìn theo chiều vector).</summary>
        public Vector2 PerpendicularLeft() => new Vector2(-Y, X);

        public double Dot(Vector2 other) => (X * other.X) + (Y * other.Y);

        /// <summary>Tích có hướng 2D (thành phần Z). &gt; 0 nghĩa là <paramref name="other"/> nằm bên trái.</summary>
        public double Cross(Vector2 other) => (X * other.Y) - (Y * other.X);

        public double DistanceTo(Vector2 other) => (other - this).Length;

        /// <summary>So sánh có sai số (mm).</summary>
        public bool IsEqualTo(Vector2 other, double tolerance = Tolerance.Length) => DistanceTo(other) <= tolerance;

        public bool Equals(Vector2 other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object? obj) => obj is Vector2 other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (X.GetHashCode() * 397) ^ Y.GetHashCode();
            }
        }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###})", X, Y);
    }
}
