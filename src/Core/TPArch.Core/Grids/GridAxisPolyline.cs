using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Polyline trục thay đổi thế nào so với hình đã ghi.</summary>
    public enum AxisShapeChange
    {
        /// <summary>Không đổi.</summary>
        None,

        /// <summary>Dời / xoay nguyên hình (MOVE, ROTATE) — <see cref="AxisShapeReading.Moved"/>.</summary>
        Moved,

        /// <summary>Hai đầu đổi khác nhau (STRETCH, PEDIT, grip đỉnh…) — <see cref="AxisShapeReading.Start"/> / <see cref="AxisShapeReading.End"/>.</summary>
        Ends,

        /// <summary>Hình đổi nhưng không đọc được hai đầu (lưới tròn khép kín bị sửa đỉnh) — chỉ giữ hình, lưới không đổi.</summary>
        Shape,
    }

    /// <summary>Kết quả đọc một Polyline trục.</summary>
    public sealed class AxisShapeReading
    {
        public AxisShapeChange Change { get; set; }

        public Func<Vector2, Vector2>? Moved { get; set; }

        public Vector2 Start { get; set; }

        public Vector2 End { get; set; }

        /// <summary>Hình hiện tại không còn là hình tool vẽ (gãy khúc / lệch phương / mất cung) — giữ hình người sửa, không vẽ thẳng lại.</summary>
        public bool HandShaped { get; set; }
    }

    /// <summary>
    /// Trục = Polyline (người dùng chốt 27/11, spec grid-v2 "Trục = Polyline"): lưu / so hình nét trục. Sửa thành hình không phải trục → GIỮ hình người sửa, lưới lấy theo
    /// HAI ĐẦU nét (<see cref="GridAxisSync"/> chiếu lên phương trục). Thuần — test <c>GridAxisPolylineTests</c>.
    /// </summary>
    public static class GridAxisPolyline
    {
        /// <summary>Sai số so đỉnh (mm).</summary>
        public const double Tolerance = 0.5;

        /// <summary>Sai số bulge / sin góc lệch phương.</summary>
        public const double AngleTolerance = 1e-4;

        /// <summary>Hình tool vẽ cho một trục (<see cref="CurveBulges.Of"/>).</summary>
        public static List<BulgePoint> Of(Curve2 curve, out bool closed) => CurveBulges.Of(curve, out closed);

        /// <summary>Đường trục từ hình tool vẽ (ngược lại của <see cref="Of"/>; vòng tròn: đỉnh cuối cũng có bulge); không phải một đoạn / một cung / một vòng → null.</summary>
        public static Curve2? CurveOf(IReadOnlyList<BulgePoint> tool) =>
            tool is { Count: > 1 } ? GridAxisLine.Single(tool, Math.Abs(tool[tool.Count - 1].Bulge) > AngleTolerance) : null;

        /// <summary>[x, y, bulge] mỗi đỉnh.</summary>
        public static List<double> Pack(IEnumerable<BulgePoint> points)
        {
            var result = new List<double>();
            foreach (BulgePoint p in points ?? Enumerable.Empty<BulgePoint>())
            {
                result.Add(Round(p.Point.X));
                result.Add(Round(p.Point.Y));
                result.Add(Math.Round(p.Bulge, 9));
            }

            return result;
        }

        public static List<BulgePoint> Unpack(IReadOnlyList<double>? packed)
        {
            var result = new List<BulgePoint>();
            for (int i = 0; packed != null && i + 2 < packed.Count; i += 3)
            {
                result.Add(new BulgePoint(new Vector2(packed[i], packed[i + 1]), packed[i + 2]));
            }

            return result;
        }

        /// <summary>Chuỗi hình (vân tay "Hình" — tab Thay đổi so chuỗi này).</summary>
        public static string Describe(IEnumerable<BulgePoint> points, bool closed) =>
            (closed ? "C|" : "O|") + string.Join(";", Pack(points).Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));

        /// <summary>Đọc lại chuỗi <see cref="Describe"/> (vân tay file đối tác); chuỗi lạ → danh sách rỗng.</summary>
        public static List<BulgePoint> Parse(string? text, out bool closed)
        {
            closed = false;
            var values = new List<double>();
            if (string.IsNullOrEmpty(text) || text!.Length < 2 || text[1] != '|')
            {
                return new List<BulgePoint>();
            }

            closed = text[0] == 'C';
            foreach (string part in text.Substring(2).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                {
                    return new List<BulgePoint>();
                }

                values.Add(value);
            }

            return Unpack(values);
        }

        /// <summary>So hình hiện tại <paramref name="now"/> với hình đã ghi <paramref name="drawn"/>.</summary>
        public static AxisShapeReading Read(IReadOnlyList<BulgePoint> drawn, bool drawnClosed, IReadOnlyList<BulgePoint> now, bool nowClosed)
        {
            var reading = new AxisShapeReading();
            if (drawn is null || now is null || drawn.Count < 2 || now.Count < 2)
            {
                reading.Change = AxisShapeChange.None;
                return reading;
            }

            reading.Start = now[0].Point;
            reading.End = now[now.Count - 1].Point;
            bool sameForm = drawn.Count == now.Count && drawnClosed == nowClosed
                && drawn.Zip(now, (a, b) => Math.Abs(a.Bulge - b.Bulge) <= AngleTolerance).All(ok => ok);
            if (sameForm && drawn.Zip(now, (a, b) => a.Point.DistanceTo(b.Point) <= Tolerance).All(ok => ok))
            {
                reading.Change = AxisShapeChange.None;
                return reading;
            }

            if (sameForm && Rigid(drawn, now) is Func<Vector2, Vector2> map)
            {
                reading.Change = AxisShapeChange.Moved;
                reading.Moved = map;
                return reading;
            }

            reading.HandShaped = !IsToolForm(drawn, drawnClosed, now, nowClosed);
            if (nowClosed || drawnClosed)
            {
                reading.Change = AxisShapeChange.Shape; // lưới tròn: không có hai đầu để đọc
                reading.HandShaped = true;
                return reading;
            }

            // Nét bị đảo chiều (PEDIT Reverse): đầu đầu nằm gần đầu cuối cũ → đổi chỗ.
            Vector2 s0 = drawn[0].Point, e0 = drawn[drawn.Count - 1].Point;
            if (reading.Start.DistanceTo(e0) + reading.End.DistanceTo(s0) < reading.Start.DistanceTo(s0) + reading.End.DistanceTo(e0))
            {
                Vector2 swap = reading.Start;
                reading.Start = reading.End;
                reading.End = swap;
            }

            reading.Change = AxisShapeChange.Ends;
            return reading;
        }

        /// <summary>
        /// Nét giữ hình sửa tay đi theo khi lưới đổi do tool: hình thẳng cũ → hình thẳng mới cùng độ dài → dời + xoay; khác độ dài (đổi khoảng / đầu thò) → dời theo điểm giữa.
        /// Trả (điểm gốc, góc xoay, độ dời): ảnh của p = gốc + xoay(p − gốc) + dời. Không đổi → null.
        /// </summary>
        public static (Vector2 Pivot, double Turn, Vector2 Shift)? Follow(IReadOnlyList<BulgePoint> oldTool, IReadOnlyList<BulgePoint> newTool)
        {
            if (oldTool is null || newTool is null || oldTool.Count < 2 || newTool.Count < 2)
            {
                return null;
            }

            Vector2 a0 = oldTool[0].Point, b0 = oldTool[oldTool.Count - 1].Point, a1 = newTool[0].Point, b1 = newTool[newTool.Count - 1].Point;
            if (a0.DistanceTo(a1) <= Tolerance && b0.DistanceTo(b1) <= Tolerance)
            {
                return null;
            }

            if (RigidMap(a0, b0, a1, b1) != null)
            {
                return (a0, (b1 - a1).Angle - (b0 - a0).Angle, a1 - a0);
            }

            Vector2 m0 = (a0 + b0) / 2, m1 = (a1 + b1) / 2;
            return (m0, 0, m1 - m0);
        }

        /// <summary>Phép dời / xoay (không lật) đưa đỉnh đầu + đỉnh cuối của <paramref name="from"/> về <paramref name="to"/>; hình khác / có co giãn → null.</summary>
        public static Func<Vector2, Vector2>? Rigid(IReadOnlyList<BulgePoint> from, IReadOnlyList<BulgePoint> to)
        {
            if (from.Count != to.Count || from.Count < 2)
            {
                return null;
            }

            Func<Vector2, Vector2>? map = RigidMap(from[0].Point, from[from.Count - 1].Point, to[0].Point, to[to.Count - 1].Point)
                ?? RigidMap(from[0].Point, from[1].Point, to[0].Point, to[1].Point);
            if (map is null)
            {
                return null;
            }

            for (int i = 0; i < from.Count; i++)
            {
                if (map(from[i].Point).DistanceTo(to[i].Point) > Tolerance)
                {
                    return null;
                }
            }

            return map;
        }

        /// <summary>Phép dời + xoay đưa đoạn a0→b0 thành a1→b1 (cùng độ dài, sai số <see cref="Tolerance"/>); đoạn quá ngắn / khác dài → null.</summary>
        public static Func<Vector2, Vector2>? RigidMap(Vector2 a0, Vector2 b0, Vector2 a1, Vector2 b1)
        {
            double l0 = a0.DistanceTo(b0), l1 = a1.DistanceTo(b1);
            if (l0 <= Tolerance || Math.Abs(l0 - l1) > Tolerance)
            {
                return null;
            }

            double turn = (b1 - a1).Angle - (b0 - a0).Angle;
            double cos = Math.Cos(turn), sin = Math.Sin(turn);
            return p =>
            {
                Vector2 d = p - a0;
                return a1 + new Vector2((d.X * cos) - (d.Y * sin), (d.X * sin) + (d.Y * cos));
            };
        }

        /// <summary>
        /// Hình hiện tại vẫn là dạng tool vẽ được: hai đỉnh; trục thẳng → đoạn thẳng cùng phương; trục cung → vẫn là cung cùng chiều. Còn lại = hình sửa tay.
        /// </summary>
        public static bool IsToolForm(IReadOnlyList<BulgePoint> drawn, bool drawnClosed, IReadOnlyList<BulgePoint> now, bool nowClosed)
        {
            if (drawnClosed || nowClosed)
            {
                return drawnClosed == nowClosed && now.Count == drawn.Count && Rigid(drawn, now) != null;
            }

            if (now.Count != 2 || drawn.Count != 2)
            {
                return false;
            }

            bool drawnArc = Math.Abs(drawn[0].Bulge) > AngleTolerance;
            bool nowArc = Math.Abs(now[0].Bulge) > AngleTolerance;
            if (drawnArc)
            {
                return nowArc && Math.Sign(now[0].Bulge) == Math.Sign(drawn[0].Bulge);
            }

            if (nowArc)
            {
                return false;
            }

            Vector2 a = drawn[1].Point - drawn[0].Point, b = now[1].Point - now[0].Point;
            return a.Length > Tolerance && b.Length > Tolerance && Math.Abs(a.Normalized().Cross(b.Normalized())) <= AngleTolerance;
        }

        private static double Round(double value) => Math.Round(value, 4);
    }
}
