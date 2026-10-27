using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>Nét của lưới trục để vẽ: đường trục (cả đoạn thò ra) + bóng tên trục.</summary>
    public sealed class GridShape
    {
        /// <summary>Đường trục để vẽ (đã có đoạn thò ra, dừng ở mép bóng tên).</summary>
        public List<Segment2> Lines { get; } = new List<Segment2>();

        /// <summary>Bóng tên trục: tâm + tên.</summary>
        public List<(Vector2 Center, string Name)> Bubbles { get; } = new List<(Vector2 Center, string Name)>();

        /// <summary>Tên thuộc tính của từng bóng (cùng thứ tự <see cref="Bubbles"/>) — <see cref="GridObjects.BubbleTag"/>.</summary>
        public List<string> BubbleTags { get; } = new List<string>();

        /// <summary>Đường tim dùng để áp tường: chỉ phần nằm giữa hai trục biên phương kia (không thò ra).</summary>
        public List<Segment2> WallLines { get; } = new List<Segment2>();
    }

    public static class GridGeometry
    {
        /// <summary>Chiều dài trục khi phương kia chưa có trục nào (mm).</summary>
        public const double LoneAxisLength = 6000;

        /// <param name="bubbleRadius">Bán kính bóng tên (thường = 1,2 × cao chữ).</param>
        public static GridShape Compute(AxisGrid grid, double bubbleRadius)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            var shape = new GridShape();
            IReadOnlyList<double> xs = grid.VerticalPositions;
            IReadOnlyList<double> ys = grid.HorizontalPositions;

            // Phạm vi phương kia: từ trục biên đầu tới trục biên cuối; không có trục → độ dài mặc định từ gốc.
            (double lo, double hi) yRange = ys.Count > 0 ? (ys.Min(), ys.Max()) : (grid.OriginY, grid.OriginY + LoneAxisLength);
            (double lo, double hi) xRange = xs.Count > 0 ? (xs.Min(), xs.Max()) : (grid.OriginX, grid.OriginX + LoneAxisLength);

            for (int i = 0; i < xs.Count; i++)
            {
                var a = new Vector2(xs[i], yRange.lo - grid.BottomOverhang);
                var b = new Vector2(xs[i], yRange.hi + grid.TopOverhang);
                AddAxis(shape, a, b, grid.Vertical[i].Name, bubbleRadius, grid.BubbleBothEnds, vertical: true, i);
                if (yRange.hi - yRange.lo > Tolerance.Length)
                {
                    shape.WallLines.Add(new Segment2(new Vector2(xs[i], yRange.lo), new Vector2(xs[i], yRange.hi)));
                }
            }

            for (int j = 0; j < ys.Count; j++)
            {
                var a = new Vector2(xRange.lo - grid.LeftOverhang, ys[j]);
                var b = new Vector2(xRange.hi + grid.RightOverhang, ys[j]);
                AddAxis(shape, a, b, grid.Horizontal[j].Name, bubbleRadius, grid.BubbleBothEnds, vertical: false, j);
                if (xRange.hi - xRange.lo > Tolerance.Length)
                {
                    shape.WallLines.Add(new Segment2(new Vector2(xRange.lo, ys[j]), new Vector2(xRange.hi, ys[j])));
                }
            }

            return Math.Abs(grid.Angle) < 1e-12 ? shape : Rotate(shape, grid.Origin, grid.Angle);
        }

        private static GridShape Rotate(GridShape source, Vector2 origin, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            Vector2 R(Vector2 p)
            {
                Vector2 d = p - origin;
                return origin + new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
            }

            var shape = new GridShape();
            shape.Lines.AddRange(source.Lines.Select(l => new Segment2(R(l.Start), R(l.End))));
            shape.Bubbles.AddRange(source.Bubbles.Select(b => (R(b.Center), b.Name)));
            shape.BubbleTags.AddRange(source.BubbleTags);
            shape.WallLines.AddRange(source.WallLines.Select(l => new Segment2(R(l.Start), R(l.End))));
            return shape;
        }

        /// <summary>Trục từ a (đầu dưới / trái) tới b; bóng tên nằm ngoài đầu trục, tiếp tuyến với đầu trục.</summary>
        private static void AddAxis(GridShape shape, Vector2 a, Vector2 b, string name, double radius, bool bothEnds, bool vertical, int index)
        {
            shape.Lines.Add(new Segment2(a, b));
            if (string.IsNullOrWhiteSpace(name) || radius <= 0)
            {
                return;
            }

            Vector2 u = (b - a).Normalized();
            shape.Bubbles.Add((a - (u * radius), name.Trim()));
            shape.BubbleTags.Add(GridObjects.BubbleTag(vertical, index, end: false));
            if (bothEnds)
            {
                shape.Bubbles.Add((b + (u * radius), name.Trim()));
                shape.BubbleTags.Add(GridObjects.BubbleTag(vertical, index, end: true));
            }
        }
    }

    /// <summary>
    /// Chia các đường tim thành đoạn tường (spec plan-walls.md "Áp tường lên mặt bằng"): tách mỗi đường tại mọi giao điểm
    /// với đường khác (kể cả chỗ một đường chỉ chạm vào giữa đường kia — nút chữ T), bỏ đoạn quá ngắn và đoạn trùng nhau.
    /// </summary>
    public static class AxisSplitter
    {
        /// <param name="minLength">Đoạn ngắn hơn bỏ đi; cũng là sai số "chạm" (mm) — nét tim vẽ hụt / lố ≤ giá trị này vẫn coi là giao.</param>
        public static List<Segment2> Split(IReadOnlyList<Segment2> lines, double minLength = 1)
        {
            if (lines is null)
            {
                throw new ArgumentNullException(nameof(lines));
            }

            var valid = lines.Where(l => l.Length > Tolerance.Length).ToList();
            var result = new List<Segment2>();
            for (int i = 0; i < valid.Count; i++)
            {
                Segment2 line = valid[i];
                double length = line.Length;
                Vector2 u = line.Direction;
                var cuts = new List<double> { 0, length };
                for (int j = 0; j < valid.Count; j++)
                {
                    if (i == j)
                    {
                        continue;
                    }

                    Segment2 other = valid[j];
                    if (Math.Abs(u.Cross(other.Direction)) < Tolerance.Unit)
                    {
                        continue; // song song / trùng phương: không cắt
                    }

                    if (line.TryIntersectLines(other, out Vector2 point, out double t1, out double t2)
                        && t1 >= -minLength / length && t1 <= 1 + (minLength / length)
                        && t2 >= -minLength / other.Length && t2 <= 1 + (minLength / other.Length))
                    {
                        cuts.Add(Math.Min(Math.Max((point - line.Start).Dot(u), 0), length));
                    }
                }

                cuts.Sort();
                for (int k = 0; k + 1 < cuts.Count; k++)
                {
                    if (cuts[k + 1] - cuts[k] < minLength)
                    {
                        continue;
                    }

                    var piece = new Segment2(line.Start + (u * cuts[k]), line.Start + (u * cuts[k + 1]));
                    if (!result.Any(r => Same(r, piece)))
                    {
                        result.Add(piece);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Như <see cref="Split"/> cho nét tim có cả cung (G5 — trục cung của lưới, cung polyline / ARC): mỗi đường tách tại giao với các đường khác.
        /// Toàn đoạn thẳng → đúng <see cref="Split"/>.
        /// </summary>
        public static List<Curve2> SplitCurves(IReadOnlyList<Curve2> curves, double minLength = 1)
        {
            if (curves is null)
            {
                throw new ArgumentNullException(nameof(curves));
            }

            if (curves.All(c => !c.IsArc))
            {
                return Split(curves.Select(c => new Segment2(c.Start, c.End)).ToList(), minLength).Select(Curve2.Line).ToList();
            }

            var valid = curves.Where(c => c.Length > Tolerance.Length).ToList();
            var result = new List<Curve2>();
            for (int i = 0; i < valid.Count; i++)
            {
                Curve2 curve = valid[i];
                double length = curve.Length;
                var cuts = new List<double> { 0, 1 };
                for (int j = 0; j < valid.Count; j++)
                {
                    if (i == j || (!curve.IsArc && !valid[j].IsArc && Math.Abs(curve.TangentAt(0).Cross(valid[j].TangentAt(0))) < Tolerance.Unit))
                    {
                        continue; // song song / trùng phương: không cắt
                    }

                    cuts.AddRange(CurveIntersect.Between(curve, valid[j], minLength).Select(x => Math.Min(Math.Max(x.Ta, 0), 1)));
                }

                cuts.Sort();
                for (int k = 0; k + 1 < cuts.Count; k++)
                {
                    if ((cuts[k + 1] - cuts[k]) * length < minLength)
                    {
                        continue;
                    }

                    Curve2 piece = curve.Sub(cuts[k], cuts[k + 1]);
                    if (!result.Any(r => Same(r, piece, minLength)))
                    {
                        result.Add(piece);
                    }
                }
            }

            return result;
        }

        /// <summary>Hai đường trùng nhau (hai đầu + điểm giữa, không kể chiều).</summary>
        public static bool Same(Curve2 a, Curve2 b, double tolerance = 1) =>
            a.IsArc == b.IsArc && Same(new Segment2(a.Start, a.End), new Segment2(b.Start, b.End), tolerance)
            && a.PointAt(0.5).DistanceTo(b.PointAt(0.5)) <= tolerance;

        /// <summary>Hai đoạn trùng nhau (cùng hai đầu, không kể chiều).</summary>
        public static bool Same(Segment2 a, Segment2 b, double tolerance = 1) =>
            (a.Start.DistanceTo(b.Start) <= tolerance && a.End.DistanceTo(b.End) <= tolerance)
            || (a.Start.DistanceTo(b.End) <= tolerance && a.End.DistanceTo(b.Start) <= tolerance);
    }
}
