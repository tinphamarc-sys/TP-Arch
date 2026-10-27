using System;
using System.Collections.Generic;

namespace TPArch.Core.Geometry
{
    /// <summary>
    /// Cắt một đường gấp khúc thành nét đứt (nét / khe tính theo chiều dài thật, nối liền qua đỉnh) — hình xem trước "tạm" khác nét thật của bản vẽ
    /// (người dùng yêu cầu 27/10). Thuần, có test.
    /// </summary>
    public static class Dashes
    {
        /// <summary>Tối đa số nét một lần (tường rất dài khi phóng to): quá thì nới nét / khe cho vừa.</summary>
        public const int MaxDashes = 600;

        public static List<Segment2> Split(IReadOnlyList<Vector2> points, bool closed, double dash, double gap)
        {
            var result = new List<Segment2>();
            if (points is null || points.Count < 2 || dash <= 0 || gap < 0)
            {
                return result;
            }

            var vertices = new List<Vector2>(points);
            if (closed)
            {
                vertices.Add(points[0]);
            }

            double total = 0;
            for (int i = 1; i < vertices.Count; i++)
            {
                total += vertices[i - 1].DistanceTo(vertices[i]);
            }

            double period = dash + gap;
            if (total / period > MaxDashes)
            {
                double scale = total / period / MaxDashes;
                dash *= scale;
                gap *= scale;
                period = dash + gap;
            }

            double phase = 0; // vị trí trong chu kỳ nét + khe, nối tiếp qua các đỉnh
            for (int i = 1; i < vertices.Count; i++)
            {
                Vector2 a = vertices[i - 1];
                Vector2 b = vertices[i];
                double length = a.DistanceTo(b);
                if (length < Tolerance.Length)
                {
                    continue;
                }

                Vector2 u = (b - a) * (1 / length);
                double t = 0;
                while (t < length - Tolerance.Length)
                {
                    bool inDash = phase < dash - Tolerance.Length;
                    double step = Math.Min(length - t, (inDash ? dash : period) - phase);
                    if (step <= Tolerance.Length)
                    {
                        phase = inDash ? dash : 0; // hết nét / hết khe (sai số số thực): sang chặng kế, không nhích từng chút
                        continue;
                    }

                    if (inDash)
                    {
                        result.Add(new Segment2(a + (u * t), a + (u * (t + step))));
                    }

                    t += step;
                    phase += step;
                    if (phase >= period - Tolerance.Length)
                    {
                        phase = 0;
                    }
                }
            }

            return result;
        }
    }
}
