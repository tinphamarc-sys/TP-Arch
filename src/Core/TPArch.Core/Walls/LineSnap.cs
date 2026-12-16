using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>Kết quả nắn nét: nét đã nắn (cùng thứ tự nét vào, bỏ nét quá ngắn) + đổi điểm nằm trên nét GỐC sang chỗ tương ứng trên nét đã nắn (để hatch theo nét).</summary>
    public sealed class LineSnapResult
    {
        private readonly List<Segment2> _source;
        private readonly List<Segment2> _snapped;
        private readonly double _tolerance;

        internal LineSnapResult(List<Segment2> source, List<Segment2> snapped, int adjusted, double tolerance, double originX, double originY)
        {
            _source = source;
            _snapped = snapped;
            Adjusted = adjusted;
            _tolerance = tolerance;
            OriginX = originX;
            OriginY = originY;
        }

        /// <summary>Gốc lưới 1 mm theo X / Y (<see cref="UnitGrid"/>) mà nét thẳng trục đã được làm tròn theo — bước Cửa / Nét thấy dùng cùng gốc.</summary>
        public double OriginX { get; }

        public double OriginY { get; }

        /// <summary>Nét đã nắn (bỏ nét co lại dưới 0,5 mm).</summary>
        public List<Segment2> Segments => _snapped.Where(s => s.Length >= 0.5).ToList();

        /// <summary>Số nét đã đổi.</summary>
        public int Adjusted { get; }

        /// <summary>
        /// Điểm <paramref name="p"/> nằm trên / sát (≤ dung sai) nét gốc → chỗ tương ứng trên nét đã nắn: trùng đầu nét gốc → đầu nét đã nắn; trên thân → cùng tỷ lệ dọc nét, nằm
        /// đúng trên nét đã nắn. Xa mọi nét → giữ nguyên. Dùng cho đỉnh hatch tường của đối tác (hatch chỉ được vẽ lại theo nét đã chuẩn hóa — người dùng 01/12).
        /// </summary>
        public Vector2 Map(Vector2 p)
        {
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < _source.Count; i++)
            {
                double d = _source[i].DistanceTo(p);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }

            if (best < 0 || bestDistance > _tolerance)
            {
                return p;
            }

            // Đầu nét gốc (kể cả của nét khác trong dung sai) → đầu nét đã nắn gần nhất.
            Vector2? corner = null;
            double cornerDistance = _tolerance;
            for (int i = 0; i < _source.Count; i++)
            {
                if (_source[i].Start.DistanceTo(p) <= cornerDistance)
                {
                    cornerDistance = _source[i].Start.DistanceTo(p);
                    corner = _snapped[i].Start;
                }

                if (_source[i].End.DistanceTo(p) <= cornerDistance)
                {
                    cornerDistance = _source[i].End.DistanceTo(p);
                    corner = _snapped[i].End;
                }
            }

            if (corner is Vector2 c)
            {
                return c;
            }

            double t = Math.Max(0, Math.Min(1, _source[best].ProjectParameter(p)));
            return _snapped[best].PointAt(t);
        }
    }

    /// <summary>
    /// Nắn nét rời của đối tác TRƯỚC khi chuẩn hóa (người dùng 01/12: "nét tường / cửa / cột đối tác chưa giao nét hoặc bị hở, lệch, xê dịch dưới 1 mm thì tool tự động tính
    /// toán làm tròn bắt nét lại … tool phải ưu tiên lấy nét tường tham chiếu làm gốc"). Ba bước, mỗi bước lấy nét THẲNG làm gốc:
    /// <list type="number">
    /// <item>Hướng: nét gần song song một hướng chính (lệch ≤ <see cref="MaxSine"/> và lệch đầu nét ≤ <see cref="MaxSkew"/>) → nắn đúng hướng đó (hướng trục X / Y nếu nhóm có
    /// nét thẳng trục), xoay quanh đầu "gốc": đầu đang nối với nét khác; hai đầu như nhau thì đầu cách một nét thẳng song song gần đó đúng số tròn 5 mm (vd. mặt trong tường
    /// sau xiên 2,8 mm / 6,6 m, hai đầu đều nối vách → đầu cách mặt ngoài đúng 200 giữ).</item>
    /// <item>Mặt: các nét cùng hướng, gần nhau (dọc nét cách ≤ <see cref="Near"/>), lệch ngang ≤ dung sai → về cùng một đường — đường có nhiều nét thẳng nhất (theo tổng dài).</item>
    /// <item>Đầu nét: đầu nét hở / thừa ≤ dung sai so với nét khác (góc, chữ T) → bắt đúng giao điểm hai đường; hai nét thẳng hàng hở ≤ dung sai → nối liền.</item>
    /// </list>
    /// Nét lệch nhiều hơn (tường vát thật, nét xiên cố ý) giữ nguyên. Thuần hình học.
    /// </summary>
    public static class LineSnap
    {
        /// <summary>Dung sai bắt nét (mm): hở, lệch mặt, thừa đầu nhỏ hơn thì nắn — sai số bản vẽ 4 mm (người dùng chốt 16/12; trước: 2).</summary>
        public const double Tolerance = Geometry.Tolerance.Draft;

        /// <summary>Lệch đầu nét tối đa (mm) khi nắn hướng — nét dài xiên vài mm vẫn nắn được.</summary>
        public const double MaxSkew = 5;

        /// <summary>Lệch góc tối đa (sin) khi nắn hướng: 0,001 ≈ 0,06° (1 mm / 1 m). Tường vát thật (vd. 330 mm / 16,7 m ≈ 0,02) giữ nguyên.</summary>
        public const double MaxSine = 0.001;

        /// <summary>Hai nét cùng đường chỉ gộp mặt khi dọc nét cách nhau không quá (mm) — nét cùng toạ độ ở hai đầu bản vẽ không kéo nhau.</summary>
        public const double Near = 450;

        /// <summary>Bước số tròn của bề dày (mm) khi chọn đầu gốc / làm tròn bề dày lệch ≤ dung sai.</summary>
        public const double RoundStep = 5;

        private const double MinLength = 0.5;

        public static List<Segment2> Normalize(IEnumerable<Segment2> faces, double tolerance = Tolerance, double maxSkew = MaxSkew) =>
            Snap(faces, tolerance, maxSkew).Segments;

        /// <summary>Gốc lưới 1 mm của các nét: X từ nét đứng, Y từ nét ngang (theo độ dài) — <see cref="UnitGrid.Origin"/>.</summary>
        public static (double X, double Y) GridOrigin(IEnumerable<Segment2> faces)
        {
            List<Segment2> list = (faces ?? Enumerable.Empty<Segment2>()).Where(f => !f.IsDegenerate).ToList();
            double x = UnitGrid.Origin(list.Where(f => Math.Abs(f.Direction.X) <= 1e-9).Select(f => (f.Start.X, f.Length)));
            double y = UnitGrid.Origin(list.Where(f => Math.Abs(f.Direction.Y) <= 1e-9).Select(f => (f.Start.Y, f.Length)));
            return (x, y);
        }

        /// <summary>Bề dày lệch số tròn 5 mm tối đa thì làm tròn về số tròn (mm) — người dùng chốt 16/12: "tường dày 98, 99, 97 phải là 100" → mọi bề dày về bội 5 (lệch tối đa 2,5 ≤ 4 mm,
        /// spec deploy-precision P2; trước 16/12: 0,75 — giữ số lẻ 113).</summary>
        public const double ThicknessTolerance = Geometry.Tolerance.Draft;

        /// <summary>
        /// Bề dày đo từ nét → số tròn: bội 10 nếu lệch ≤ <see cref="TenTolerance"/> (người dùng 16/12: "tường 200 chứ không phải 199, 198, 197"), không thì bội <see cref="RoundStep"/>
        /// gần nhất nếu lệch ≤ <paramref name="tolerance"/> (174 / 176,2 → 175), không thì giữ.
        /// </summary>
        public static double Round(double value, double tolerance = ThicknessTolerance)
        {
            double ten = Math.Round(value / 10) * 10;
            if (Math.Abs(value - ten) <= Math.Min(TenTolerance, tolerance))
            {
                return ten;
            }

            double round = Math.Round(value / RoundStep) * RoundStep;
            return Math.Abs(value - round) <= tolerance ? round : value;
        }

        /// <summary>Lệch tối đa (mm) để bề dày về bội 10 trước bội 5 (197 → 200, 196 → 195).</summary>
        public const double TenTolerance = 3;

        /// <param name="origin">Gốc lưới 1 mm cho nét thẳng trục (người dùng 02/12: hết phần thập phân); null = tự tính từ chính các nét (<see cref="GridOrigin"/>).</param>
        public static LineSnapResult Snap(IEnumerable<Segment2> faces, double tolerance = Tolerance, double maxSkew = MaxSkew, (double X, double Y)? origin = null)
        {
            List<Segment2> source = (faces ?? Enumerable.Empty<Segment2>()).Where(f => f.Length >= MinLength).ToList();
            int n = source.Count;
            var start = source.Select(s => s.Start).ToArray();
            var end = source.Select(s => s.End).ToArray();

            // 1. Nhóm hướng (nét dài trước); hướng gốc = hướng trục nếu nhóm có nét thẳng trục, không thì hướng nét dài nhất.
            var cluster = new int[n];
            var directions = new List<Vector2>();
            var members = new List<List<int>>();
            foreach (int i in Enumerable.Range(0, n).OrderByDescending(i => source[i].Length))
            {
                Vector2 d = Canonical(source[i].Direction);
                int best = -1;
                double bestSine = double.MaxValue;
                for (int c = 0; c < directions.Count; c++)
                {
                    double sine = Math.Abs(d.Cross(directions[c]));
                    if (sine <= MaxSine && sine * source[i].Length <= maxSkew && sine < bestSine)
                    {
                        best = c;
                        bestSine = sine;
                    }
                }

                if (best < 0)
                {
                    directions.Add(d);
                    members.Add(new List<int>());
                    best = directions.Count - 1;
                }

                members[best].Add(i);
                cluster[i] = best;
            }

            for (int c = 0; c < directions.Count; c++)
            {
                if (members[c].Any(i => IsAxis(source[i].Direction)))
                {
                    directions[c] = Math.Abs(directions[c].X) >= Math.Abs(directions[c].Y) ? Vector2.UnitX : Vector2.UnitY;
                }
            }

            bool Straight(int i) => Math.Abs(source[i].Direction.Cross(directions[cluster[i]])) < 1e-9;

            for (int i = 0; i < n; i++)
            {
                Vector2 rep = directions[cluster[i]];
                if (Straight(i))
                {
                    continue;
                }

                Vector2 along = source[i].Direction.Dot(rep) >= 0 ? rep : rep * -1;
                double length = (source[i].End - source[i].Start).Dot(along);
                int score = Score(source, i, source[i].Start, tolerance, rep, members[cluster[i]], Straight)
                    - Score(source, i, source[i].End, tolerance, rep, members[cluster[i]], Straight);
                if (score > 0)
                {
                    end[i] = start[i] + (along * length); // đầu gốc giữ, đầu kia trôi
                }
                else if (score < 0)
                {
                    start[i] = end[i] - (along * length);
                }
                else
                {
                    Vector2 mid = (start[i] + end[i]) / 2;
                    start[i] = mid - (along * (length / 2));
                    end[i] = mid + (along * (length / 2));
                }
            }

            // 2. Mặt: cùng hướng, gần nhau dọc nét, lệch ngang ≤ dung sai → về đường có nhiều nét THẲNG nhất (tổng dài), không có thì nét dài nhất.
            for (int c = 0; c < directions.Count; c++)
            {
                Vector2 dir = directions[c], normal = dir.PerpendicularLeft();
                double Offset(int i) => ((start[i] + end[i]) / 2).Dot(normal);
                (double A, double B) Span(int i) => (Math.Min(start[i].Dot(dir), end[i].Dot(dir)), Math.Max(start[i].Dot(dir), end[i].Dot(dir)));
                var open = members[c].OrderByDescending(i => source[i].Length).ToList();
                while (open.Count > 0)
                {
                    double seed = Offset(open[0]);
                    var group = new List<int> { open[0] };
                    bool grew = true;
                    while (grew)
                    {
                        grew = false;
                        foreach (int i in open)
                        {
                            if (group.Contains(i) || Math.Abs(Offset(i) - seed) > tolerance)
                            {
                                continue;
                            }

                            (double a, double b) = Span(i);
                            if (group.Any(g => Span(g).A - Near <= b && a <= Span(g).B + Near))
                            {
                                group.Add(i);
                                grew = true;
                            }
                        }
                    }

                    double line = group.Where(Straight).GroupBy(i => Math.Round(Offset(i), 3))
                        .OrderByDescending(g => g.Sum(i => source[i].Length)).Select(g => (double?)g.Key).FirstOrDefault() ?? seed;
                    foreach (int i in group)
                    {
                        Vector2 shift = normal * (line - Offset(i));
                        start[i] += shift;
                        end[i] += shift;
                    }

                    open.RemoveAll(group.Contains);
                }
            }

            // 2b. Số nguyên mm (người dùng 02/12): nét thẳng trục X / Y → toạ độ đúng lưới 1 mm (gốc = phần lẻ chung của bản vẽ đối tác) — khoảng cách giữa các nét, bề dày
            // tường, dim tạm ra số nguyên (2599,9 → 2600). Dời ≤ 0,5 mm. Giao điểm ở bước 3 cũng nằm trên lưới.
            (double ox, double oy) = origin ?? GridOrigin(Enumerable.Range(0, n).Where(Straight).Select(i => new Segment2(start[i], end[i])));
            for (int i = 0; i < n; i++)
            {
                Vector2 dir = directions[cluster[i]];
                if (dir == Vector2.UnitX)
                {
                    double y = (start[i].Y + end[i].Y) / 2;
                    var shift = new Vector2(0, UnitGrid.Round(y, oy) - y);
                    start[i] += shift;
                    end[i] += shift;
                }
                else if (dir == Vector2.UnitY)
                {
                    double x = (start[i].X + end[i].X) / 2;
                    var shift = new Vector2(UnitGrid.Round(x, ox) - x, 0);
                    start[i] += shift;
                    end[i] += shift;
                }
            }

            // 3a. Thẳng hàng hở ≤ dung sai → gặp nhau ở giữa.
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (cluster[i] != cluster[j])
                    {
                        continue;
                    }

                    foreach (bool iAtStart in new[] { true, false })
                    {
                        foreach (bool jAtStart in new[] { true, false })
                        {
                            Vector2 a = iAtStart ? start[i] : end[i], b = jAtStart ? start[j] : end[j];
                            double gap = a.DistanceTo(b);
                            if (gap > 1e-9 && gap <= tolerance && Math.Abs((a - b).Cross(directions[cluster[i]])) <= 1e-6)
                            {
                                Vector2 mid = (a + b) / 2;
                                Set(start, end, i, iAtStart, mid);
                                Set(start, end, j, jAtStart, mid);
                            }
                        }
                    }
                }
            }

            // 3b. Đầu nét chạm (theo vị trí GỐC, trong dung sai) nét khác hướng → giao điểm hai đường mới (góc L / chữ T kín, không hở không thừa).
            var fixedStart = start.ToArray();
            var fixedEnd = end.ToArray();
            for (int i = 0; i < n; i++)
            {
                foreach (bool atStart in new[] { true, false })
                {
                    Vector2 original = atStart ? source[i].Start : source[i].End;
                    Vector2 current = atStart ? fixedStart[i] : fixedEnd[i];
                    var carrier = new Segment2(fixedStart[i], fixedEnd[i]);
                    double bestReach = double.MaxValue;
                    Vector2? target = null;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i || cluster[j] == cluster[i])
                        {
                            continue;
                        }

                        double reach = source[j].DistanceTo(original);
                        if (reach > tolerance || reach >= bestReach)
                        {
                            continue;
                        }

                        if (carrier.TryIntersectLines(new Segment2(fixedStart[j], fixedEnd[j]), out Vector2 x, out _, out _) && x.DistanceTo(current) <= tolerance + maxSkew)
                        {
                            bestReach = reach;
                            target = x;
                        }
                    }

                    if (target is Vector2 to)
                    {
                        Set(start, end, i, atStart, to);
                    }
                }
            }

            var snapped = new List<Segment2>();
            int adjusted = 0;
            for (int i = 0; i < n; i++)
            {
                snapped.Add(new Segment2(start[i], end[i]));
                if (start[i].DistanceTo(source[i].Start) > 1e-9 || end[i].DistanceTo(source[i].End) > 1e-9)
                {
                    adjusted++;
                }
            }

            return new LineSnapResult(source, snapped, adjusted, tolerance, ox, oy);
        }

        private static void Set(Vector2[] start, Vector2[] end, int i, bool atStart, Vector2 point)
        {
            if (atStart)
            {
                start[i] = point;
            }
            else
            {
                end[i] = point;
            }
        }

        /// <summary>
        /// Điểm "gốc" của đầu nét <paramref name="p"/> khi nắn hướng: 10 × số nét khác chạm đầu đó + 1 nếu đầu đó cách một nét THẲNG song song gần đó (50–450 mm, chồng dọc nét)
        /// đúng số tròn 5 mm (mặt tường kia — nét tham chiếu).
        /// </summary>
        private static int Score(List<Segment2> segments, int self, Vector2 p, double tolerance, Vector2 direction, List<int> parallel, Func<int, bool> straight)
        {
            int count = 0;
            for (int j = 0; j < segments.Count; j++)
            {
                if (j != self && segments[j].DistanceTo(p) <= tolerance)
                {
                    count++;
                }
            }

            Vector2 normal = direction.PerpendicularLeft();
            bool round = parallel.Where(j => j != self && straight(j)).Any(j =>
            {
                Segment2 o = segments[j];
                double along = p.Dot(direction), a = Math.Min(o.Start.Dot(direction), o.End.Dot(direction)), b = Math.Max(o.Start.Dot(direction), o.End.Dot(direction));
                double gap = Math.Abs((o.Start - p).Dot(normal));
                double round5 = Math.Round(gap / RoundStep) * RoundStep;
                return along >= a - WallTrace.MaxThickness && along <= b + WallTrace.MaxThickness && gap >= WallTrace.MinThickness && gap <= WallTrace.MaxThickness
                    && Math.Abs(gap - round5) <= 0.01;
            });
            return (10 * count) + (round ? 1 : 0);
        }

        /// <summary>Hướng chuẩn hóa: góc trong [0, π).</summary>
        private static Vector2 Canonical(Vector2 d) => d.Y < -1e-12 || (Math.Abs(d.Y) <= 1e-12 && d.X < 0) ? d * -1 : d;

        private static bool IsAxis(Vector2 d) => Math.Abs(d.X) <= 1e-9 || Math.Abs(d.Y) <= 1e-9;
    }
}
