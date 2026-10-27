using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Geometry
{
    /// <summary>Một đỉnh đa tuyến có bulge (đoạn từ đỉnh này tới đỉnh sau: 0 = thẳng, tan(góc quét / 4), dương = ngược chiều kim).</summary>
    public readonly struct BulgePoint
    {
        public BulgePoint(Vector2 point, double bulge)
        {
            Point = point;
            Bulge = bulge;
        }

        public Vector2 Point { get; }

        public double Bulge { get; }
    }

    /// <summary>
    /// Đa tuyến có cung (G5b): nhận lại CUNG THẬT từ các dây cung (đường đã chia dây cung của tường / dầm cong, biên sàn / phòng đi theo tường cong)
    /// để vẽ bằng cung (đối tác sửa dễ, nét đứt liền mạch) và tính diện tích / chu vi theo công thức cung. Đa giác chỉ có cạnh thẳng → y nguyên.
    /// </summary>
    public static class ArcFit
    {
        /// <summary>Sai số điểm so với cung (mm) — lớn hơn độ võng dây cung khi chia (0,5 mm) một chút.</summary>
        public const double DefaultTolerance = 0.6;

        /// <summary>Số điểm tối thiểu của một cung nhận lại (3 dây cung) — tránh biến góc nhà (4 góc chữ nhật cùng nằm trên một đường tròn) thành cung.</summary>
        public const int MinPoints = 4;

        /// <summary>Góc quét tối đa của một cung nhận lại — đường tròn trọn vòng thành ≥ 2 cung.</summary>
        public const double MaxSweep = 1.5 * Math.PI;

        /// <summary>
        /// Gom các dây cung liền nhau nằm trên cùng một đường tròn (mọi điểm cách đường tròn ≤ <paramref name="tolerance"/>, mỗi dây cung võng
        /// ≤ 2 × sai số, cùng chiều quay) thành MỘT đoạn cung. Kín: đỉnh cuối nối về đỉnh đầu (không lặp đỉnh đầu ở cuối danh sách).
        /// </summary>
        public static List<BulgePoint> Compress(IReadOnlyList<Vector2> points, bool closed, double tolerance = DefaultTolerance)
        {
            var result = new List<BulgePoint>();
            if (points is null || points.Count == 0)
            {
                return result;
            }

            var list = points.ToList();
            if (closed && list.Count > 1 && list[0].IsEqualTo(list[list.Count - 1]))
            {
                list.RemoveAt(list.Count - 1);
            }

            if (closed)
            {
                list.Add(list[0]); // đi hết vòng như đa tuyến hở, bỏ đỉnh lặp ở cuối
            }

            int n = list.Count;
            int i = 0;
            while (i < n - 1)
            {
                int j = LongestArc(list, i, tolerance, out double bulge);
                if (j > i)
                {
                    result.Add(new BulgePoint(list[i], bulge));
                    i = j;
                }
                else
                {
                    result.Add(new BulgePoint(list[i], 0));
                    i++;
                }
            }

            if (!closed)
            {
                result.Add(new BulgePoint(list[n - 1], 0));
            }

            return result;
        }

        /// <summary>Diện tích có dấu (dương = ngược chiều kim) của đa tuyến KÍN có cung: công thức đa giác + phần hình viên phân của từng cung.</summary>
        public static double SignedArea(IReadOnlyList<BulgePoint> points)
        {
            if (points is null || points.Count < 2)
            {
                return 0;
            }

            int n = points.Count;
            double area = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = points[i].Point;
                Vector2 b = points[(i + 1) % n].Point;
                area += a.Cross(b) / 2;
                double bulge = points[i].Bulge;
                if (Math.Abs(bulge) > 1e-12)
                {
                    double theta = 4 * Math.Atan(Math.Abs(bulge));
                    double radius = a.DistanceTo(b) / (2 * Math.Sin(theta / 2));
                    area += Math.Sign(bulge) * radius * radius * (theta - Math.Sin(theta)) / 2; // bulge dương: cung lồi về bên phải dây cung
                }
            }

            return area;
        }

        /// <summary>Chiều dài đa tuyến có cung (cung = góc quét × bán kính).</summary>
        public static double Length(IReadOnlyList<BulgePoint> points, bool closed)
        {
            if (points is null || points.Count < 2)
            {
                return 0;
            }

            int n = points.Count;
            double total = 0;
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                total += SegmentLength(points[i].Point, points[(i + 1) % n].Point, points[i].Bulge);
            }

            return total;
        }

        /// <summary>Diện tích (giá trị tuyệt đối, mm²) của đa giác đã chia dây cung, tính theo cung thật nhận lại được.</summary>
        public static double Area(IReadOnlyList<Vector2> polygon) => Math.Abs(SignedArea(Compress(polygon, true)));

        /// <summary>Chu vi (mm) của đa giác đã chia dây cung, tính theo cung thật nhận lại được.</summary>
        public static double Perimeter(IReadOnlyList<Vector2> polygon) => Length(Compress(polygon, true), true);

        /// <summary>Dài đoạn từ <paramref name="a"/> tới <paramref name="b"/> theo bulge.</summary>
        public static double SegmentLength(Vector2 a, Vector2 b, double bulge)
        {
            double chord = a.DistanceTo(b);
            if (Math.Abs(bulge) <= 1e-12 || chord <= 0)
            {
                return chord;
            }

            double theta = 4 * Math.Atan(Math.Abs(bulge));
            return theta * chord / (2 * Math.Sin(theta / 2));
        }

        /// <summary>
        /// Bulge của cung đi từ <paramref name="a"/> qua <paramref name="through"/> tới <paramref name="b"/> (ba điểm thẳng hàng / trùng nhau → 0).
        /// </summary>
        public static double BulgeThrough(Vector2 a, Vector2 through, Vector2 b)
        {
            Vector2 u = a - through;
            Vector2 v = b - through;
            double cross = (through - a).Cross(b - through);
            if (u.Length <= Tolerance.Length || v.Length <= Tolerance.Length || a.DistanceTo(b) <= Tolerance.Length
                || Math.Abs(cross) <= Tolerance.Length * Math.Max(u.Length, v.Length))
            {
                return 0;
            }

            double inscribed = Math.Acos(Math.Max(-1, Math.Min(1, u.Dot(v) / (u.Length * v.Length)))); // góc tại điểm qua = π − quét / 2
            return Math.Sign(cross) * Math.Tan((Math.PI - inscribed) / 2);
        }

        /// <summary>Bulge của cung bắt đầu tại <paramref name="a"/> theo hướng tiếp tuyến <paramref name="tangent"/>, kết thúc tại <paramref name="b"/>.</summary>
        public static double TangentBulge(Vector2 tangent, Vector2 a, Vector2 b)
        {
            Vector2 chord = b - a;
            if (tangent.Length <= 1e-12 || chord.Length <= Tolerance.Length)
            {
                return 0;
            }

            double alpha = Math.Atan2(tangent.Cross(chord), tangent.Dot(chord)); // quét = 2α
            // Điểm cuối ngay sau lưng hướng tiếp tuyến: không có cung tiếp tuyến (vòng tròn suy biến) → thẳng.
            return Math.Abs(alpha) <= 1e-9 || Math.Abs(alpha) >= Math.PI - 1e-6 ? 0 : Math.Tan(alpha / 2);
        }

        /// <summary>Hướng tiếp tuyến tại điểm cuối <paramref name="b"/> của đoạn từ <paramref name="a"/> (bulge <paramref name="bulge"/>).</summary>
        public static Vector2 EndTangent(Vector2 a, Vector2 b, double bulge)
        {
            Vector2 chord = (b - a).Normalized();
            double half = 2 * Math.Atan(bulge); // nửa góc quét, có dấu
            double c = Math.Cos(half), s = Math.Sin(half);
            return new Vector2((chord.X * c) - (chord.Y * s), (chord.X * s) + (chord.Y * c));
        }

        /// <summary>Điểm giữa cung từ <paramref name="a"/> tới <paramref name="b"/> theo bulge (thẳng → trung điểm).</summary>
        public static Vector2 MidPoint(Vector2 a, Vector2 b, double bulge)
        {
            Vector2 mid = (a + b) * 0.5;
            double chord = a.DistanceTo(b);
            if (Math.Abs(bulge) <= 1e-12 || chord <= 0)
            {
                return mid;
            }

            // Độ võng = bulge × nửa dây cung; bulge dương → lồi về bên phải dây cung.
            return mid - ((b - a).Normalized().PerpendicularLeft() * (bulge * chord / 2));
        }

        /// <summary>Chia đoạn cung thành dây cung võng ≤ <paramref name="maxSagitta"/> (gồm hai đầu); thẳng → hai đầu.</summary>
        public static List<Vector2> Densify(Vector2 a, Vector2 b, double bulge, double maxSagitta = 0.5)
        {
            var result = new List<Vector2> { a };
            double chord = a.DistanceTo(b);
            if (Math.Abs(bulge) > 1e-9 && chord > Tolerance.Length)
            {
                double theta = 4 * Math.Atan(Math.Abs(bulge));
                double radius = chord / (2 * Math.Sin(theta / 2));
                double turn = Math.Sign(bulge);
                Vector2 u = (b - a) / chord;
                Vector2 center = ((a + b) * 0.5) + (u.PerpendicularLeft() * (turn * radius * Math.Cos(theta / 2)));
                double half = Math.Acos(Math.Max(-1, 1 - (maxSagitta / radius)));
                int count = Math.Max(1, (int)Math.Ceiling(theta / (2 * Math.Max(half, 1e-6))));
                double start = (a - center).Angle;
                for (int k = 1; k < count; k++)
                {
                    double angle = start + (turn * theta * k / count);
                    result.Add(center + (new Vector2(Math.Cos(angle), Math.Sin(angle)) * radius));
                }
            }

            result.Add(b);
            return result;
        }

        /// <summary>Đỉnh cuối xa nhất j &gt; i sao cho các điểm i…j là một cung (tìm theo bước gấp đôi rồi chia đôi); không có → i.</summary>
        private static int LongestArc(List<Vector2> points, int i, double tolerance, out double bulge)
        {
            bulge = 0;
            int n = points.Count;
            int first = i + MinPoints - 1;
            if (first >= n || !Fits(points, i, first, tolerance, out double b0))
            {
                return i;
            }

            int good = first;
            bulge = b0;
            int step = MinPoints - 1;
            int bad = -1;
            while (true)
            {
                int next = good + step;
                if (next >= n)
                {
                    next = n - 1;
                }

                if (next == good)
                {
                    break;
                }

                if (Fits(points, i, next, tolerance, out double b))
                {
                    good = next;
                    bulge = b;
                    step *= 2;
                    if (next == n - 1)
                    {
                        break;
                    }
                }
                else
                {
                    bad = next;
                    break;
                }
            }

            while (bad > good + 1)
            {
                int middle = (good + bad) / 2;
                if (Fits(points, i, middle, tolerance, out double b))
                {
                    good = middle;
                    bulge = b;
                }
                else
                {
                    bad = middle;
                }
            }

            return good;
        }

        /// <summary>Các điểm i…j nằm trên đường tròn qua điểm i, điểm giữa, điểm j (xem <see cref="Compress"/>).</summary>
        private static bool Fits(List<Vector2> points, int i, int j, double tolerance, out double bulge)
        {
            bulge = 0;
            Vector2 a = points[i];
            Vector2 m = points[(i + j) / 2];
            Vector2 b = points[j];
            if (!Circumcircle(a, m, b, out Vector2 center, out double radius))
            {
                return false;
            }

            double turn = Math.Sign((m - a).Cross(b - m));
            double sweep = 0;
            double sagittaLimit = 2 * tolerance;
            for (int k = i; k <= j; k++)
            {
                Vector2 p = points[k];
                if (Math.Abs(p.DistanceTo(center) - radius) > tolerance)
                {
                    return false;
                }

                if (k == j)
                {
                    break;
                }

                Vector2 q = points[k + 1];
                double chord = p.DistanceTo(q);
                if (chord <= Tolerance.Length)
                {
                    return false;
                }

                double sagitta = radius - Math.Sqrt(Math.Max(0, (radius * radius) - (chord * chord / 4)));
                double step = Math.Atan2((p - center).Cross(q - center), (p - center).Dot(q - center));
                if (sagitta > sagittaLimit || Math.Sign(step) != turn)
                {
                    return false;
                }

                sweep += step;
            }

            if (Math.Abs(sweep) > MaxSweep)
            {
                return false;
            }

            bulge = Math.Tan(sweep / 4);
            return true;
        }

        private static bool Circumcircle(Vector2 a, Vector2 b, Vector2 c, out Vector2 center, out double radius)
        {
            center = Vector2.Zero;
            radius = 0;
            double d = 2 * (b - a).Cross(c - a);
            if (Math.Abs(d) < 1e-9 * Math.Max(1, (b - a).LengthSquared + (c - a).LengthSquared))
            {
                return false;
            }

            Vector2 ab = b - a, ac = c - a;
            double ab2 = ab.LengthSquared, ac2 = ac.LengthSquared;
            var offset = new Vector2(((ac.Y * ab2) - (ab.Y * ac2)) / d, ((ab.X * ac2) - (ac.X * ab2)) / d);
            center = a + offset;
            radius = offset.Length;
            return true;
        }
    }
}
