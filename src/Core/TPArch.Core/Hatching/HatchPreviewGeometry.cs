using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Hatching
{
    /// <summary>
    /// Tính các đoạn thẳng của một mẫu hatch trong ô vuông [0, Size] × [0, Size] (đơn vị của file .pat) để vẽ ảnh xem trước.
    /// Lớp giao diện chỉ việc vẽ các đoạn này (không cần AutoCAD).
    /// </summary>
    public static class HatchPreviewGeometry
    {
        /// <summary>Giới hạn để mẫu quá dày / file .pat lỗi không làm treo giao diện.</summary>
        public const int MaxLinesPerFamily = 400;

        public const int MaxSegments = 3000;

        /// <summary>Cạnh ô xem trước: khoảng 8 lần khoảng cách đường điển hình, đủ thấy được "hoa văn" của mẫu.</summary>
        public static double SuggestWindow(HatchPattern pattern)
        {
            if (pattern is null)
            {
                throw new ArgumentNullException(nameof(pattern));
            }

            List<double> spacings = pattern.Families
                .Select(f => Math.Abs(f.DeltaY))
                .Where(d => d > Tolerance.Unit)
                .OrderBy(d => d)
                .ToList();
            if (spacings.Count == 0)
            {
                return 1;
            }

            double window = 8 * spacings[spacings.Count / 2];
            double longestDash = pattern.Families
                .Select(f => f.Dashes.Sum(d => Math.Abs(d)))
                .DefaultIfEmpty(0)
                .Max();
            return Math.Max(window, Math.Min(1.5 * longestDash, 4 * window));
        }

        public static List<Segment2> Generate(HatchPattern pattern, double size)
        {
            if (pattern is null)
            {
                throw new ArgumentNullException(nameof(pattern));
            }

            if (!(size > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(size));
            }

            var result = new List<Segment2>();
            if (pattern.IsSolid)
            {
                return result;
            }

            foreach (HatchLineFamily family in pattern.Families)
            {
                AddFamily(family, size, result);
                if (result.Count >= MaxSegments)
                {
                    break;
                }
            }

            return result;
        }

        private static void AddFamily(HatchLineFamily family, double size, List<Segment2> result)
        {
            double angle = family.AngleDegrees * Math.PI / 180;
            var u = new Vector2(Math.Cos(angle), Math.Sin(angle));
            var n = new Vector2(-u.Y, u.X);
            var origin = new Vector2(family.OriginX, family.OriginY);
            Vector2 step = (u * family.DeltaX) + (n * family.DeltaY);

            int kMin = 0;
            int kMax = 0;
            if (Math.Abs(family.DeltaY) > Tolerance.Unit)
            {
                // Khoảng cách (theo pháp tuyến n) của 4 góc ô so với đường gốc → các chỉ số đường cắt qua ô.
                double baseOffset = origin.Dot(n);
                var corners = new[] { new Vector2(0, 0), new Vector2(size, 0), new Vector2(0, size), new Vector2(size, size) };
                double lo = corners.Min(c => c.Dot(n)) - baseOffset;
                double hi = corners.Max(c => c.Dot(n)) - baseOffset;
                double a = lo / family.DeltaY;
                double b = hi / family.DeltaY;
                kMin = (int)Math.Ceiling(Math.Min(a, b));
                kMax = (int)Math.Floor(Math.Max(a, b));
                if (kMax - kMin > MaxLinesPerFamily)
                {
                    return; // quá dày ở cỡ ô này — bỏ họ đường này thay vì làm treo giao diện
                }
            }

            double dotLength = size * 0.006;
            double patternLength = family.Dashes.Sum(d => Math.Abs(d));

            for (int k = kMin; k <= kMax && result.Count < MaxSegments; k++)
            {
                Vector2 basePoint = origin + (step * k);
                if (!ClipToSquare(basePoint, u, size, out double t0, out double t1))
                {
                    continue;
                }

                if (family.Dashes.Count == 0 || patternLength < Tolerance.Unit || (t1 - t0) / patternLength > 2000)
                {
                    result.Add(new Segment2(basePoint + (u * t0), basePoint + (u * t1)));
                    continue;
                }

                // Nét bắt đầu tại basePoint (t = 0) và lặp lại mỗi patternLength.
                double t = Math.Floor(t0 / patternLength) * patternLength;
                while (t < t1 && result.Count < MaxSegments)
                {
                    foreach (double dash in family.Dashes)
                    {
                        double length = Math.Abs(dash);
                        double start = t;
                        double end = dash == 0 ? t + dotLength : t + length;
                        if (dash >= 0)
                        {
                            double a = Math.Max(start, t0);
                            double b = Math.Min(end, t1);
                            if (b > a)
                            {
                                result.Add(new Segment2(basePoint + (u * a), basePoint + (u * b)));
                            }
                        }

                        t += length;
                    }
                }
            }
        }

        /// <summary>Cắt đường basePoint + t·u với ô vuông → khoảng [t0, t1]. False nếu không cắt.</summary>
        private static bool ClipToSquare(Vector2 basePoint, Vector2 u, double size, out double t0, out double t1)
        {
            t0 = double.NegativeInfinity;
            t1 = double.PositiveInfinity;
            return Slab(basePoint.X, u.X, size, ref t0, ref t1) && Slab(basePoint.Y, u.Y, size, ref t0, ref t1) && t1 - t0 > Tolerance.Unit;
        }

        private static bool Slab(double p, double d, double size, ref double t0, ref double t1)
        {
            if (Math.Abs(d) < Tolerance.Unit)
            {
                return p >= 0 && p <= size;
            }

            double a = (0 - p) / d;
            double b = (size - p) / d;
            t0 = Math.Max(t0, Math.Min(a, b));
            t1 = Math.Min(t1, Math.Max(a, b));
            return t1 > t0;
        }
    }
}
