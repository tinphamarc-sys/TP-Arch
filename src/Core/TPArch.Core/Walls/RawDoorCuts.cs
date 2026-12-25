using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Một chỗ hở cắt trên MỘT nét tường CAD: đối tượng phía đầu A (đầu nét tại <see cref="GapA"/>) và phía B (tại <see cref="GapB"/>); A = B khi polyline kín bị mở.</summary>
    public sealed class RawDoorCut
    {
        public long A { get; set; }

        public long B { get; set; }

        public Vector2 GapA { get; set; }

        public Vector2 GapB { get; set; }
    }

    /// <summary>Má cửa tool vẽ thêm (Line thường): handle + hai đầu lúc vẽ — còn đúng chỗ thì xóa khi trả nét.</summary>
    public sealed class RawDoorJamb
    {
        public long Handle { get; set; }

        public Vector2 P { get; set; }

        public Vector2 Q { get; set; }
    }

    /// <summary>
    /// Dấu cắt nét của cửa đặt trên tường chỉ là nét CAD (spec walls/door-free-place.md phần 2 — như chỉ trần che nét thấy, <c>MoldingTrims</c>): handle bản chèn lúc cắt (khác = bản
    /// COPY), chỗ / góc / lật / rộng lúc cắt (khác = người dùng vừa dời / đổi cửa → trả nét rồi cắt lại), các chỗ hở + má cửa. Ghi XData trên block cửa (đọc được cả khi block đã xóa).
    /// </summary>
    public sealed class RawDoorMark
    {
        public long Self { get; set; }

        public Vector2 At { get; set; }

        public double Angle { get; set; }

        public bool Mirrored { get; set; }

        public double Width { get; set; }

        /// <summary>Cửa người dùng kéo HẲN ra khỏi tường tool: đứng sát tường là cố ý → chỉ gắn lại khi thân cửa vào hẳn trong bề dày tường (<see cref="StandingDoors.Attach"/>).</summary>
        public bool Pulled { get; set; }

        public List<RawDoorCut> Cuts { get; } = new List<RawDoorCut>();

        public List<RawDoorJamb> Jambs { get; } = new List<RawDoorJamb>();

        /// <summary>
        /// Chỗ hở đã khác lúc cắt (dời / xoay / đổi rộng) — sai số 0,01 mm / 1e-6 rad. Lật (MIRROR quanh tim, xoay 180°) không đổi chỗ hở → không tính.
        /// </summary>
        public bool Moved(Vector2 at, double angle, double width)
        {
            return !At.IsEqualTo(at, 0.01) || !SameAngle(angle) || Math.Abs(width - Width) > 0.01;
        }

        /// <summary>Hướng ô cửa như lúc ghi dấu (xoay 180° vẫn là hướng đó).</summary>
        public bool SameAngle(double angle)
        {
            double turn = Angles.Normalize(angle - Angle) % Math.PI;
            return Math.Min(turn, Math.PI - turn) <= 1e-6;
        }

        /// <summary>Dãy chuỗi XData (mỗi chuỗi ≤ 255 ký tự): "s:" handle, "p:" chỗ, "k:" kéo ra khỏi tường, "c:" chỗ hở, "j:" má cửa.</summary>
        public List<string> Encode()
        {
            var result = new List<string>
            {
                "s:" + Hex(Self),
                "p:" + string.Join(",", N(At.X), N(At.Y), N(Angle), Mirrored ? "1" : "0", N(Width)),
            };
            if (Pulled)
            {
                result.Add("k:1");
            }

            result.AddRange(Cuts.Select(c => "c:" + string.Join(",", Hex(c.A), Hex(c.B), N(c.GapA.X), N(c.GapA.Y), N(c.GapB.X), N(c.GapB.Y))));
            result.AddRange(Jambs.Select(j => "j:" + string.Join(",", Hex(j.Handle), N(j.P.X), N(j.P.Y), N(j.Q.X), N(j.Q.Y))));
            return result;
        }

        public static RawDoorMark? Decode(IEnumerable<string>? items)
        {
            var mark = new RawDoorMark();
            bool any = false;
            foreach (string item in items ?? Array.Empty<string>())
            {
                if (item is null || item.Length < 2 || item[1] != ':')
                {
                    continue;
                }

                string[] parts = item.Substring(2).Split(',');
                switch (item[0])
                {
                    case 's' when parts.Length == 1 && TryHex(parts[0], out long self):
                        mark.Self = self;
                        any = true;
                        break;
                    case 'p' when parts.Length == 5 && TryNumbers(parts, 0, 3, out double[] p) && TryNumbers(parts, 4, 1, out double[] w):
                        mark.At = new Vector2(p[0], p[1]);
                        mark.Angle = p[2];
                        mark.Mirrored = parts[3] == "1";
                        mark.Width = w[0];
                        break;
                    case 'k':
                        mark.Pulled = parts[0] == "1";
                        break;
                    case 'c' when parts.Length == 6 && TryHex(parts[0], out long a) && TryHex(parts[1], out long b) && TryNumbers(parts, 2, 4, out double[] c):
                        mark.Cuts.Add(new RawDoorCut { A = a, B = b, GapA = new Vector2(c[0], c[1]), GapB = new Vector2(c[2], c[3]) });
                        break;
                    case 'j' when parts.Length == 5 && TryHex(parts[0], out long h) && TryNumbers(parts, 1, 4, out double[] j):
                        mark.Jambs.Add(new RawDoorJamb { Handle = h, P = new Vector2(j[0], j[1]), Q = new Vector2(j[2], j[3]) });
                        break;
                }
            }

            return any ? mark : null;
        }

        private static string Hex(long v) => v.ToString("X", CultureInfo.InvariantCulture);

        private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        private static bool TryHex(string text, out long value) => long.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);

        private static bool TryNumbers(string[] parts, int from, int count, out double[] values)
        {
            values = new double[count];
            for (int i = 0; i < count; i++)
            {
                if (!double.TryParse(parts[from + i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Hình học cắt / nối nét tường CAD cho cửa đặt trên nét (thuần — test <c>RawDoorCutsTests</c>). Polyline = dãy <see cref="BulgePoint"/>; chỉ cắt trên đoạn THẲNG.
    /// Trả nét theo HÌNH (đầu nét đúng chỗ hở), không theo handle — nhiều cửa trên cùng một nét gỡ theo thứ tự nào cũng liền lại.
    /// </summary>
    public static class RawDoorCuts
    {
        /// <summary>Sai số khớp đầu nét (mm).</summary>
        public const double Same = 0.01;

        /// <summary>Hai chỗ trên đoạn <paramref name="segment"/>: <paramref name="first"/> gần đỉnh đầu đoạn hơn. Đổi thứ tự nếu cần.</summary>
        public static (Vector2 Near, Vector2 Far) Order(Vector2 segmentStart, Vector2 first, Vector2 second) =>
            first.DistanceTo(segmentStart) <= second.DistanceTo(segmentStart) ? (first, second) : (second, first);

        /// <summary>Line [s, e] hở đoạn [a, b] (a gần s): phần đầu [s, a] + phần sau [b, e]. Chỗ hở không nằm gọn trong nét → null.</summary>
        public static ((Vector2, Vector2) First, (Vector2, Vector2) Second)? SplitLine(Vector2 s, Vector2 e, Vector2 a, Vector2 b)
        {
            (a, b) = Order(s, a, b);
            var line = new Segment2(s, e);
            double ta = line.ProjectParameter(a), tb = line.ProjectParameter(b);
            if (line.Length < Tolerance.Length || ta <= 1e-9 || tb >= 1 - 1e-9 || tb - ta <= 1e-9)
            {
                return null;
            }

            return ((s, a), (b, e));
        }

        /// <summary>Polyline HỞ hở đoạn [a, b] trên đoạn thẳng <paramref name="segment"/>: [0..segment, a] + [b, segment+1..]. Đoạn cong / ngoài → null.</summary>
        public static (List<BulgePoint> First, List<BulgePoint> Second)? SplitOpen(IReadOnlyList<BulgePoint> points, int segment, Vector2 a, Vector2 b)
        {
            if (points is null || segment < 0 || segment >= points.Count - 1 || Math.Abs(points[segment].Bulge) > 1e-9
                || !(SplitLine(points[segment].Point, points[segment + 1].Point, a, b) is { } split))
            {
                return null;
            }

            var first = points.Take(segment + 1).ToList();
            first.Add(new BulgePoint(split.First.Item2, 0));
            var second = new List<BulgePoint> { new BulgePoint(split.Second.Item1, 0) };
            second.AddRange(points.Skip(segment + 1));
            return (first, second);
        }

        /// <summary>Polyline KÍN hở đoạn [a, b] trên đoạn <paramref name="segment"/> (đoạn cuối = đỉnh cuối → đỉnh đầu) → polyline hở [b, segment+1 … segment, a].</summary>
        public static List<BulgePoint>? OpenClosed(IReadOnlyList<BulgePoint> points, int segment, Vector2 a, Vector2 b)
        {
            int n = points?.Count ?? 0;
            if (n < 2 || segment < 0 || segment >= n || Math.Abs(points![segment].Bulge) > 1e-9
                || !(SplitLine(points[segment].Point, points[(segment + 1) % n].Point, a, b) is { } split))
            {
                return null;
            }

            var result = new List<BulgePoint> { new BulgePoint(split.Second.Item1, 0) };
            for (int k = 1; k <= n; k++)
            {
                BulgePoint p = points[(segment + k) % n];
                result.Add(k == n ? new BulgePoint(p.Point, 0) : p);
            }

            result.Add(new BulgePoint(split.First.Item2, 0));
            return result;
        }

        /// <summary>Đảo chiều polyline (giữ cung: bulge đổi dấu, dời sang đỉnh đầu đoạn mới). Hở thì bulge đỉnh cuối bằng 0.</summary>
        public static List<BulgePoint> Reverse(IReadOnlyList<BulgePoint> points, bool closed = false)
        {
            int n = points?.Count ?? 0;
            var result = new List<BulgePoint>(n);
            for (int i = n - 1; i >= 0; i--)
            {
                double bulge = i > 0 ? -points![i - 1].Bulge : closed ? -points![n - 1].Bulge : 0;
                result.Add(new BulgePoint(points![i].Point, bulge));
            }

            return result;
        }

        /// <summary>
        /// Nối lại hai Line hai bên chỗ hở: A có một đầu tại <paramref name="gapA"/>, B có một đầu tại <paramref name="gapB"/> → A mới (giữ chiều A) chạy tới đầu kia của B. Đầu không
        /// khớp / không thẳng hàng → null (người dùng đã sửa — giữ).
        /// </summary>
        public static (Vector2 Start, Vector2 End)? JoinLines((Vector2 S, Vector2 E) a, (Vector2 S, Vector2 E) b, Vector2 gapA, Vector2 gapB)
        {
            bool aEnd = a.E.IsEqualTo(gapA, Same), aStart = a.S.IsEqualTo(gapA, Same);
            bool bStart = b.S.IsEqualTo(gapB, Same), bEnd = b.E.IsEqualTo(gapB, Same);
            if (!(aEnd || aStart) || !(bStart || bEnd))
            {
                return null;
            }

            Vector2 farB = bStart ? b.E : b.S;
            Vector2 farA = aEnd ? a.S : a.E;
            if (!Collinear(farA, farB, gapA) || !Collinear(farA, farB, gapB))
            {
                return null;
            }

            return aEnd ? (a.S, farB) : (farB, a.E);
        }

        /// <summary>Nối lại hai polyline hở hai bên chỗ hở (bỏ hai đỉnh chỗ hở). Đầu không khớp → null.</summary>
        public static List<BulgePoint>? JoinOpen(IReadOnlyList<BulgePoint> a, IReadOnlyList<BulgePoint> b, Vector2 gapA, Vector2 gapB)
        {
            if (a is null || b is null || a.Count < 2 || b.Count < 2)
            {
                return null;
            }

            List<BulgePoint> first = a[a.Count - 1].Point.IsEqualTo(gapA, Same) ? a.ToList() : a[0].Point.IsEqualTo(gapA, Same) ? Reverse(a) : null!;
            List<BulgePoint> second = b[0].Point.IsEqualTo(gapB, Same) ? b.ToList() : b[b.Count - 1].Point.IsEqualTo(gapB, Same) ? Reverse(b) : null!;
            if (first is null || second is null || Math.Abs(first[first.Count - 2].Bulge) > 1e-9 || Math.Abs(second[0].Bulge) > 1e-9
                || !Collinear(first[first.Count - 2].Point, second[1].Point, gapA) || !Collinear(first[first.Count - 2].Point, second[1].Point, gapB))
            {
                return null;
            }

            var result = first.Take(first.Count - 1).ToList();
            result.AddRange(second.Skip(1));
            return result;
        }

        /// <summary>Polyline hở mở từ polyline kín (<see cref="OpenClosed"/>): hai đầu đúng chỗ hở → khép lại (bỏ hai đỉnh chỗ hở). Không khớp → null.</summary>
        public static List<BulgePoint>? Close(IReadOnlyList<BulgePoint> points, Vector2 gapA, Vector2 gapB)
        {
            if (points is null || points.Count < 4)
            {
                return null;
            }

            List<BulgePoint> list = points[0].Point.IsEqualTo(gapB, Same) && points[points.Count - 1].Point.IsEqualTo(gapA, Same) ? points.ToList()
                : points[0].Point.IsEqualTo(gapA, Same) && points[points.Count - 1].Point.IsEqualTo(gapB, Same) ? Reverse(points) : null!;
            if (list is null || Math.Abs(list[list.Count - 2].Bulge) > 1e-9 || !Collinear(list[list.Count - 2].Point, list[1].Point, gapA))
            {
                return null;
            }

            return list.Skip(1).Take(list.Count - 2).ToList();
        }

        /// <summary>Hai má cửa: ngang tường tại hai mép ô cửa, từ mặt phải tới mặt trái (station tính từ đầu tường tạm).</summary>
        public static (Segment2 Start, Segment2 End) Jambs(RawWall raw, double start, double end)
        {
            if (raw is null)
            {
                throw new ArgumentNullException(nameof(raw));
            }

            double half = raw.Thickness / 2;
            return (new Segment2(raw.PointAt(start, -half), raw.PointAt(start, half)), new Segment2(raw.PointAt(end, -half), raw.PointAt(end, half)));
        }

        private static bool Collinear(Vector2 a, Vector2 b, Vector2 p)
        {
            var line = new Segment2(a, b);
            return line.Length > Tolerance.Length && Math.Abs((p - a).Cross(line.Direction)) <= 0.5;
        }
    }
}
