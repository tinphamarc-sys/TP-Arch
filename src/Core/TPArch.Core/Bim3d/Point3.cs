using System;
using System.Globalization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Bim3d
{
    /// <summary>Điểm / véc-tơ 3D (mm, Z hướng lên) cho mô hình 3D của tool (chặng M, ADR-0014).</summary>
    public readonly struct Point3 : IEquatable<Point3>
    {
        public Point3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public Point3(Vector2 plan, double z)
            : this(plan.X, plan.Y, z)
        {
        }

        public double X { get; }

        public double Y { get; }

        public double Z { get; }

        public static Point3 Zero => new Point3(0, 0, 0);

        public static Point3 UnitZ => new Point3(0, 0, 1);

        public Vector2 Plan => new Vector2(X, Y);

        public double Length => Math.Sqrt((X * X) + (Y * Y) + (Z * Z));

        public static Point3 operator +(Point3 a, Point3 b) => new Point3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static Point3 operator -(Point3 a, Point3 b) => new Point3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static Point3 operator -(Point3 a) => new Point3(-a.X, -a.Y, -a.Z);

        public static Point3 operator *(Point3 a, double s) => new Point3(a.X * s, a.Y * s, a.Z * s);

        public static Point3 operator *(double s, Point3 a) => a * s;

        public double Dot(Point3 o) => (X * o.X) + (Y * o.Y) + (Z * o.Z);

        public Point3 Cross(Point3 o) => new Point3((Y * o.Z) - (Z * o.Y), (Z * o.X) - (X * o.Z), (X * o.Y) - (Y * o.X));

        public Point3 Normalized()
        {
            double length = Length;
            return length < 1e-12 ? Zero : this * (1 / length);
        }

        public static Point3 Min(Point3 a, Point3 b) => new Point3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));

        public static Point3 Max(Point3 a, Point3 b) => new Point3(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));

        public static Point3 Lerp(Point3 a, Point3 b, double t) => a + ((b - a) * t);

        public bool Equals(Point3 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

        public override bool Equals(object? obj) => obj is Point3 other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (((X.GetHashCode() * 397) ^ Y.GetHashCode()) * 397) ^ Z.GetHashCode();
            }
        }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###})", X, Y, Z);
    }

    /// <summary>Hộp bao thẳng trục (mm).</summary>
    public readonly struct Box3
    {
        public Box3(Point3 min, Point3 max)
        {
            Min = Point3.Min(min, max);
            Max = Point3.Max(min, max);
        }

        public Point3 Min { get; }

        public Point3 Max { get; }

        public Point3 Center => Point3.Lerp(Min, Max, 0.5);

        public Point3 Size => Max - Min;

        public bool IsEmpty => Max.X < Min.X || Max.Y < Min.Y || Max.Z < Min.Z;

        public static Box3 Empty => new Box3(new Point3(double.MaxValue, double.MaxValue, double.MaxValue), new Point3(double.MinValue, double.MinValue, double.MinValue), true);

        private Box3(Point3 min, Point3 max, bool raw)
        {
            Min = min;
            Max = max;
        }

        public Box3 Include(Point3 p) => IsEmpty ? new Box3(p, p) : new Box3(Point3.Min(Min, p), Point3.Max(Max, p));

        public Box3 Union(Box3 other) => other.IsEmpty ? this : IsEmpty ? other : new Box3(Point3.Min(Min, other.Min), Point3.Max(Max, other.Max));

        public Box3 Grow(double by) => IsEmpty ? this : new Box3(Min - new Point3(by, by, by), Max + new Point3(by, by, by));

        public bool Contains(Point3 p) =>
            !IsEmpty && p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y && p.Z >= Min.Z && p.Z <= Max.Z;

        public bool Intersects(Box3 other) =>
            !IsEmpty && !other.IsEmpty && other.Min.X <= Max.X && other.Max.X >= Min.X && other.Min.Y <= Max.Y && other.Max.Y >= Min.Y
            && other.Min.Z <= Max.Z && other.Max.Z >= Min.Z;
    }
}
