using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Core.Sections
{
    /// <summary>Số đo đọc từ hình đang có trên bản vẽ (người dùng có thể đã kéo, xoay, lật).</summary>
    public sealed class SectionMeasure
    {
        /// <summary>Chữ nhật (xoay góc nào cũng được): <see cref="Width"/> × <see cref="Height"/>.</summary>
        public bool IsRect { get; set; }

        public double Width { get; set; }

        public double Height { get; set; }

        /// <summary>Dải dày đều theo một đường (sàn thẳng, giật cấp, dốc).</summary>
        public bool IsBand { get; set; }

        public double Thickness { get; set; }

        /// <summary>Số đỉnh của mặt trên (các đỉnh đầu của polyline).</summary>
        public int TopCount { get; set; }

        /// <summary>+1: mặt dưới nằm bên phải chiều đi của mặt trên; −1: bên trái (hình đã bị lật).</summary>
        public int Turn { get; set; } = 1;

        /// <summary>Dài mặt trên.</summary>
        public double Length { get; set; }

        /// <summary>Người dùng đã sửa thành hình khác: không còn số đo để đổi, mọi thứ khác vẫn dùng được.</summary>
        public bool IsFree => !IsRect && !IsBand;
    }

    /// <summary>
    /// Hình của cấu kiện vẽ rời trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md): chữ nhật (dầm, cột, tường) và dải theo đường bấm (sàn). Thứ tự đỉnh cố định
    /// — chữ nhật: trái dưới, phải dưới, phải trên, trái trên; dải: mặt trên trái → phải rồi mặt dưới phải → trái — nên sau MOVE / ROTATE / MIRROR / SCALE vẫn biết cạnh nào là
    /// trên, dưới, trái, phải mà không cần lưu gì thêm.
    /// </summary>
    public static class SectionShapes
    {
        /// <summary>Sai số nhận lại hình (mm).</summary>
        public const double Tol = 0.5;

        /// <summary>Dày hơn số này (mm) không còn coi là sàn.</summary>
        public const double MaxSlab = 450;

        private const double MaxMiter = 4;

        public static List<Vector2> Rect(double x0, double x1, double y0, double y1)
        {
            double left = Math.Min(x0, x1), right = Math.Max(x0, x1), bottom = Math.Min(y0, y1), top = Math.Max(y0, y1);
            return new List<Vector2> { new Vector2(left, bottom), new Vector2(right, bottom), new Vector2(right, top), new Vector2(left, top) };
        }

        /// <summary>
        /// Dải dày <paramref name="thickness"/> nằm DƯỚI đường bấm, bấm từ phải sang trái cũng vậy (<paramref name="onTop"/> = false: nằm trên — đường bấm là mặt dưới). Ít hơn
        /// hai điểm → null.
        /// </summary>
        public static List<Vector2>? Band(IReadOnlyList<Vector2> path, double thickness, bool onTop = true)
        {
            List<Vector2> top = Clean(path);
            if (top.Count < 2 || !(thickness > 0))
            {
                return null;
            }

            if (top[top.Count - 1].X - top[0].X < -Tolerance.Length)
            {
                top.Reverse();
            }

            return Strip(onTop ? top : OffsetPath(top, -thickness), thickness);
        }

        /// <summary>Đường <paramref name="path"/> + đường dời sang PHẢI chiều đi một khoảng (âm = sang trái), thành vòng kín.</summary>
        public static List<Vector2> Strip(IReadOnlyList<Vector2> path, double distance)
        {
            var result = new List<Vector2>(path);
            List<Vector2> other = OffsetPath(path, distance);
            other.Reverse();
            result.AddRange(other);
            return result;
        }

        /// <summary>
        /// Dời đường sang phải (âm = trái). Gờ / rãnh hẹp hơn khoảng dời thì mặt kia đi thẳng qua (không tự cắt): đoạn bị đảo chiều bỏ đi rồi nối lại hai bên.
        /// </summary>
        public static List<Vector2> OffsetPath(IReadOnlyList<Vector2> path, double distance)
        {
            if (path is null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            List<Segment2> source = Polyline2.Segments(path, false).Where(s => !s.IsDegenerate).ToList();
            if (source.Count == 0)
            {
                return path.ToList();
            }

            var lines = source.Select(s => s.Offset(-distance)).ToList();
            Segment2 startCap = Cap(source[0].Start, source[0], distance), endCap = Cap(source[source.Count - 1].End, source[source.Count - 1], distance);
            for (int guard = 0; guard < 200; guard++)
            {
                List<(Vector2 A, Vector2 B)> ends = Join(lines, startCap, endCap, Math.Abs(distance) * MaxMiter);
                int bad = -1;
                double worst = -Tol;
                for (int i = 0; i < lines.Count; i++)
                {
                    double along = (ends[i].B - ends[i].A).Dot(lines[i].Direction);
                    if (along < worst)
                    {
                        worst = along;
                        bad = i;
                    }
                }

                if (bad < 0 || lines.Count == 1)
                {
                    return Points(ends);
                }

                lines.RemoveAt(bad);
                if (bad > 0 && bad < lines.Count && lines[bad - 1].Direction.Dot(lines[bad].Direction) < -0.999 && lines.Count > 2)
                {
                    lines.RemoveRange(bad - 1, 2); // hai thành của gờ hẹp: bỏ cả hai, mặt kia chạy thẳng
                }

                if (bad > 0 && bad < lines.Count && Collinear(lines[bad - 1], lines[bad]))
                {
                    lines[bad - 1] = new Segment2(lines[bad - 1].Start, lines[bad].End);
                    lines.RemoveAt(bad);
                }
                else if (bad > 1 && bad - 1 < lines.Count && Collinear(lines[bad - 2], lines[bad - 1]))
                {
                    lines[bad - 2] = new Segment2(lines[bad - 2].Start, lines[bad - 1].End);
                    lines.RemoveAt(bad - 1);
                }
            }

            return Points(Join(lines, startCap, endCap, Math.Abs(distance) * MaxMiter));
        }

        /// <summary>
        /// Hình kín người dùng tự vẽ → xếp lại thứ tự đỉnh theo quy ước ở trên (bỏ đỉnh thừa giữa cạnh thẳng) để tool đọc được số đo và biết mặt nào là trên, dưới, trái, phải. Hình không đổi, chỉ đổi đỉnh
        /// bắt đầu và chiều đi.
        /// </summary>
        public static List<Vector2> Arrange(string kind, IReadOnlyList<Vector2> outline)
        {
            List<Vector2> points = CleanRing(outline);
            if (points.Count < 4)
            {
                return points;
            }

            if (kind == SolidKinds.Slab)
            {
                return ArrangeBand(points) ?? points;
            }

            if (points.Count != 4)
            {
                return points;
            }

            if (Polyline2.SignedArea(points) < 0)
            {
                points.Reverse();
            }

            // Cạnh đáy = cạnh thấp nhất, đi từ trái sang phải (ngược chiều kim đồng hồ).
            int start = Enumerable.Range(0, 4).OrderBy(i => Math.Round(points[i].Y + points[(i + 1) % 4].Y, 3)).ThenBy(i => points[i].X).First();
            return Enumerable.Range(0, 4).Select(i => points[(start + i) % 4]).ToList();
        }

        /// <summary>
        /// Đoán loại của hình kín CAD trên layer kết cấu (nhiều công ty dùng một layer cho cả sàn, dầm, cột): dẹt và mỏng → sàn; cao → cột; còn lại → dầm.
        /// </summary>
        public static string GuessKind(IReadOnlyList<Vector2> points)
        {
            if (points is null || points.Count < 3)
            {
                return string.Empty;
            }

            double width = points.Max(p => p.X) - points.Min(p => p.X), height = points.Max(p => p.Y) - points.Min(p => p.Y);
            return height <= MaxSlab && width >= 2 * height ? SolidKinds.Slab
                : height >= 1500 && height >= 2 * width ? SolidKinds.Column
                : SolidKinds.Beam;
        }

        /// <summary>Đọc lại số đo. Sàn: ưu tiên dải; loại khác: chữ nhật.</summary>
        public static SectionMeasure Measure(string kind, IReadOnlyList<Vector2> outline)
        {
            List<Vector2> points = Polyline2.RemoveDuplicates(outline ?? Array.Empty<Vector2>(), true);
            if (kind == SolidKinds.Slab && FindBand(points) is SectionMeasure band)
            {
                return band;
            }

            if (!IsRect(points))
            {
                return new SectionMeasure();
            }

            return new SectionMeasure
            {
                IsRect = true,
                Width = points[0].DistanceTo(points[1]),
                Height = points[1].DistanceTo(points[2]),
            };
        }

        public static bool IsRect(IReadOnlyList<Vector2> points)
        {
            if (points is null || points.Count != 4)
            {
                return false;
            }

            Vector2 a = points[1] - points[0], b = points[2] - points[1], c = points[3] - points[2];
            return a.Length > Tol && b.Length > Tol && (a + c).Length <= Tol && Math.Abs(a.Dot(b)) <= Tol * Math.Max(a.Length, b.Length);
        }

        /// <summary>Chữ nhật đổi cỡ: canh trái / tim / phải giữ nguyên theo <paramref name="align"/>; cao đổi ở cạnh dưới (dầm: <paramref name="keepTop"/>) hoặc cạnh trên.</summary>
        public static List<Vector2>? ResizeRect(IReadOnlyList<Vector2> rect, double? width, double? height, int align, bool keepTop)
        {
            if (!IsRect(rect))
            {
                return null;
            }

            Vector2 across = (rect[1] - rect[0]).Normalized(), up = (rect[3] - rect[0]).Normalized();
            double w = rect[0].DistanceTo(rect[1]), h = rect[0].DistanceTo(rect[3]);
            double newW = width is double x && x > 0 ? x : w, newH = height is double y && y > 0 ? y : h;
            Vector2 origin = rect[0] + (across * ((w - newW) * (align < 0 ? 0 : align > 0 ? 1 : 0.5)));
            if (keepTop)
            {
                origin += up * (h - newH);
            }

            return new List<Vector2> { origin, origin + (across * newW), origin + (across * newW) + (up * newH), origin + (up * newH) };
        }

        /// <summary>Dải đổi bề dày, mặt trên giữ nguyên (<paramref name="keepBottom"/>: mặt dưới giữ nguyên).</summary>
        public static List<Vector2>? ResizeBand(IReadOnlyList<Vector2> outline, double thickness, bool keepBottom = false)
        {
            if (!(thickness > 0) || !(FindBand(Polyline2.RemoveDuplicates(outline, true)) is SectionMeasure band))
            {
                return null;
            }

            List<Vector2> top = keepBottom ? OffsetPath(Underside(outline, band), -thickness * band.Turn) : outline.Take(band.TopCount).ToList();
            return Strip(top, thickness * band.Turn);
        }

        /// <summary>Dải lật sang phía kia của đường bấm: đường bấm từ mặt dưới thành mặt trên (<paramref name="fromBottom"/>) hoặc ngược lại.</summary>
        public static List<Vector2>? SwapBand(IReadOnlyList<Vector2> outline, bool fromBottom)
        {
            if (!(FindBand(Polyline2.RemoveDuplicates(outline, true)) is SectionMeasure band))
            {
                return null;
            }

            double down = band.Thickness * band.Turn;
            return Strip(fromBottom ? Underside(outline, band) : OffsetPath(outline.Take(band.TopCount).ToList(), -down), down);
        }

        /// <summary>
        /// Lớp phụ áp ngoài một mặt. Tường / cột người dùng đã kéo xiên (vẫn bốn đỉnh — vd. đầu tường theo bản thang) vẫn áp được theo cạnh đó; hình tự do nhiều đỉnh hơn → null.
        /// </summary>
        public static List<Vector2>? Layer(string kind, IReadOnlyList<Vector2> outline, string side, double thickness)
        {
            if (outline is null || !(thickness > 0))
            {
                return null;
            }

            if (kind == SolidKinds.Slab && (side == SectionSides.Top || side == SectionSides.Bottom))
            {
                if (!(FindBand(outline) is SectionMeasure band))
                {
                    return null;
                }

                if (side == SectionSides.Top)
                {
                    return Strip(outline.Take(band.TopCount).ToList(), -thickness * band.Turn);
                }

                return Strip(Underside(outline, band), thickness * band.Turn);
            }

            if (outline.Count != 4)
            {
                return null;
            }

            int i = side == SectionSides.Bottom ? 0 : side == SectionSides.Right ? 1 : side == SectionSides.Top ? 2 : 3;
            Vector2 a = outline[i], b = outline[(i + 1) % 4];
            if (a.DistanceTo(b) <= Tol)
            {
                return null;
            }

            Vector2 outward = (b - a).Normalized().PerpendicularLeft() * (Polyline2.SignedArea(outline) > 0 ? -1 : 1);
            return new List<Vector2> { a, b, b + (outward * thickness), a + (outward * thickness) };
        }

        /// <summary>Lớp phụ <paramref name="layer"/> còn áp đúng mặt đó của hình → bề dày thật của nó; đã rời / đã bị sửa → null.</summary>
        public static double? AttachedLayer(string kind, IReadOnlyList<Vector2> outline, string side, IReadOnlyList<Vector2> layer)
        {
            if (layer is null || layer.Count < 4)
            {
                return null;
            }

            double thickness = layer[0].DistanceTo(layer[layer.Count - 1]);
            List<Vector2>? expected = Layer(kind, outline, side, thickness);
            return expected != null && Same(expected, layer) ? thickness : (double?)null;
        }

        /// <summary>Cùng số đỉnh, từng đỉnh trùng nhau.</summary>
        public static bool Same(IReadOnlyList<Vector2>? a, IReadOnlyList<Vector2>? b, double tolerance = Tol) =>
            a != null && b != null && a.Count == b.Count && !a.Where((p, i) => !p.IsEqualTo(b[i], tolerance)).Any();

        /// <summary>Bỏ điểm trùng, gộp các đoạn thẳng hàng đi cùng chiều.</summary>
        public static List<Vector2> Clean(IReadOnlyList<Vector2>? path)
        {
            List<Vector2> points = Polyline2.RemoveDuplicates(path ?? Array.Empty<Vector2>(), false);
            for (int i = points.Count - 2; i > 0; i--)
            {
                Vector2 before = points[i] - points[i - 1], after = points[i + 1] - points[i];
                if (Math.Abs(before.Cross(after)) <= 1e-6 * before.Length * after.Length && before.Dot(after) > 0)
                {
                    points.RemoveAt(i);
                }
            }

            return points;
        }

        /// <summary>Vòng kín bỏ đỉnh trùng và đỉnh nằm giữa cạnh thẳng.</summary>
        private static List<Vector2> CleanRing(IReadOnlyList<Vector2>? outline)
        {
            List<Vector2> points = Polyline2.RemoveDuplicates(outline ?? Array.Empty<Vector2>(), true);
            for (int i = points.Count - 1; i >= 0 && points.Count > 3; i--)
            {
                int n = points.Count;
                Vector2 before = points[i] - points[(i + n - 1) % n], after = points[(i + 1) % n] - points[i];
                if (Math.Abs(before.Cross(after)) <= 1e-6 * before.Length * after.Length && before.Dot(after) > 0)
                {
                    points.RemoveAt(i);
                }
            }

            return points;
        }

        /// <summary>Cách đọc vòng kín thành dải: mỏng nhất, mặt trên ở trên, đi từ trái sang phải. Không phải dải → null.</summary>
        private static List<Vector2>? ArrangeBand(List<Vector2> ring)
        {
            List<Vector2>? best = null;
            (double Thickness, double Low, double Back) rank = (double.MaxValue, 0, 0);
            int n = ring.Count;
            foreach (int way in new[] { 1, -1 })
            {
                for (int start = 0; start < n; start++)
                {
                    List<Vector2> turned = Enumerable.Range(0, n).Select(i => ring[(((start + (way * i)) % n) + n) % n]).ToList();
                    if (!(FindBand(turned) is SectionMeasure band))
                    {
                        continue;
                    }

                    double top = turned.Take(band.TopCount).Average(p => p.Y), under = turned.Skip(band.TopCount).Average(p => p.Y);
                    (double, double, double) next = (Math.Round(band.Thickness, 3), Math.Round(under - top, 3), Math.Round(turned[0].X - turned[band.TopCount - 1].X, 3));
                    if (next.CompareTo(rank) < 0)
                    {
                        rank = next;
                        best = turned;
                    }
                }
            }

            return best;
        }

        /// <summary>Mặt dưới của dải, cùng chiều đi với mặt trên.</summary>
        private static List<Vector2> Underside(IReadOnlyList<Vector2> outline, SectionMeasure band)
        {
            List<Vector2> under = outline.Skip(band.TopCount).ToList();
            under.Reverse();
            return under;
        }

        private static SectionMeasure? FindBand(IReadOnlyList<Vector2> outline)
        {
            int n = outline.Count;
            if (n < 4)
            {
                return null;
            }

            double thickness = outline[0].DistanceTo(outline[n - 1]);
            if (thickness <= Tol)
            {
                return null;
            }

            Vector2 first = outline[1] - outline[0], cap = outline[n - 1] - outline[0];
            int turn = first.Cross(cap) < 0 ? 1 : -1; // mặt dưới bên phải chiều đi
            for (int top = 2; top <= n - 2; top++)
            {
                if (Math.Abs(outline[top].DistanceTo(outline[top - 1]) - thickness) > Tol)
                {
                    continue; // không phải đầu cuối của dải — khỏi dựng thử
                }

                List<Vector2> path = outline.Take(top).ToList();
                if (Same(Strip(path, thickness * turn), outline))
                {
                    return new SectionMeasure { IsBand = true, Thickness = thickness, TopCount = top, Turn = turn, Length = Polyline2.Length(path, false) };
                }
            }

            return null;
        }

        /// <summary>Đường cắt đầu dải: qua đầu đường, vuông góc đoạn đầu.</summary>
        private static Segment2 Cap(Vector2 at, Segment2 along, double distance) => new Segment2(at, at - (along.LeftNormal * distance));

        private static bool Collinear(Segment2 a, Segment2 b) =>
            a.Direction.Dot(b.Direction) > 0.99999 && Math.Abs((b.Start - a.Start).Cross(a.Direction)) <= Tol;

        /// <summary>Hai đầu của từng đoạn dời sau khi nối với đoạn bên cạnh.</summary>
        private static List<(Vector2 A, Vector2 B)> Join(IReadOnlyList<Segment2> lines, Segment2 startCap, Segment2 endCap, double maxMiter)
        {
            int n = lines.Count;
            var a = new Vector2[n];
            var b = new Vector2[n];
            a[0] = lines[0].TryIntersectLines(startCap, out Vector2 first, out _, out _) ? first : lines[0].Start;
            b[n - 1] = lines[n - 1].TryIntersectLines(endCap, out Vector2 last, out _, out _) ? last : lines[n - 1].End;
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 corner = (lines[i].End + lines[i + 1].Start) * 0.5;
                if (lines[i].TryIntersectLines(lines[i + 1], out Vector2 hit, out _, out _) && hit.DistanceTo(corner) <= Math.Max(maxMiter, lines[i].End.DistanceTo(lines[i + 1].Start) * 2))
                {
                    b[i] = hit;
                    a[i + 1] = hit;
                }
                else
                {
                    b[i] = lines[i].End;
                    a[i + 1] = lines[i + 1].Start;
                }
            }

            return Enumerable.Range(0, n).Select(i => (a[i], b[i])).ToList();
        }

        private static List<Vector2> Points(List<(Vector2 A, Vector2 B)> ends) =>
            Polyline2.RemoveDuplicates(ends.SelectMany(e => new[] { e.A, e.B }), false);
    }
}
