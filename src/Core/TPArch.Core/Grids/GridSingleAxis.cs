using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Trục đơn (người dùng 13/12: "nút vẽ lưới đơn bên cạnh nút vẽ lưới, bấm điểm đầu và điểm cuối sẽ ra 1 trục tự do" — spec free-drawing "Trục đơn"): MỘT trục thẳng tự do
    /// đúng hai điểm bấm (trục cố định — <see cref="GridAxisEdits.AddLine"/>, không gắn nút / nhóm). Bấm gần một lưới đang có → trục vào lưới đó; xa mọi lưới → lưới riêng mới
    /// chỉ có trục này. Tên đánh tiếp như Revit: trục gần đứng → số, gần ngang → chữ; cùng phương với trục đã có → theo kiểu tên của trục đó.
    /// </summary>
    public static class GridSingleAxis
    {
        /// <summary>
        /// Chiều trục: hướng sang phải / lên trên (như nhóm song song của Vẽ lưới — dọc 90°, ngang 0°) để bóng tên rơi đúng phía quen thuộc dù bấm theo chiều nào.
        /// </summary>
        public static (Vector2 Start, Vector2 End) Orient(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            double angle = Angles.Normalize(Math.Atan2(d.Y, d.X)); // [0, 2π)
            bool keep = angle < (3 * Math.PI / 4) - 1e-9 || angle >= (7 * Math.PI / 4) - 1e-9; // (−45°, 135°)
            return keep ? (a, b) : (b, a);
        }

        /// <summary>
        /// Tên cho trục mới từ <paramref name="a"/> → <paramref name="b"/> (toạ độ của lưới): cùng phương (≤ <see cref="GridTolerances.ParallelDegrees"/> nới tới 1°) với một trục
        /// thẳng đã có tên số → số kế; tên chữ → chữ kế. Không có → gần đứng (|dy| ≥ |dx|) = số, gần ngang = chữ.
        /// </summary>
        public static string Name(GridSystem system, Vector2 a, Vector2 b, GridTolerances? tolerances = null)
        {
            system ??= new GridSystem();
            Vector2 d = b - a;
            double length = d.Length;
            if (length < Tolerance.Length)
            {
                return GridNameSequence.NextNumber(system);
            }

            double sinParallel = Math.Sin(Angles.ToRadians(Math.Max((tolerances ?? new GridTolerances()).ParallelDegrees, 1)));
            Vector2 u = d / length;
            foreach (LaidOutAxis axis in new PlacedGrid(system, 0, 0, 0).Layout(0, tolerances).Axes.Where(x => !x.Curve.IsArc))
            {
                Vector2 v = axis.Curve.End - axis.Curve.Start;
                if (v.Length < Tolerance.Length || Math.Abs(u.Cross(v / v.Length)) > sinParallel)
                {
                    continue;
                }

                if (GridNameSequence.LetterIndex(axis.Name) is int)
                {
                    return GridNameSequence.NextLetter(system);
                }

                if (IsNumber(axis.Name))
                {
                    return GridNameSequence.NextNumber(system);
                }
            }

            return Math.Abs(d.Y) >= Math.Abs(d.X) ? GridNameSequence.NextNumber(system) : GridNameSequence.NextLetter(system);
        }

        /// <summary>Thêm trục đơn vào <paramref name="source"/> (toạ độ của lưới): chiều theo <see cref="Orient"/>, tên theo <see cref="Name"/>. Lưới truyền vào không đổi.</summary>
        public static GridTableResult Add(GridSystem source, Vector2 a, Vector2 b, GridLayoutOptions? options = null)
        {
            (Vector2 start, Vector2 end) = Orient(a, b);
            return GridAxisEdits.AddLine(source, start, end, null, Name(source, start, end, options?.Tolerances), options);
        }

        /// <summary>
        /// Lưới nhận trục đơn: lưới có khung bao trục (nới thêm <paramref name="reach"/> — tầm bóng tên) chứa điểm đầu hoặc điểm cuối (toạ độ thật); nhiều lưới → lưới có trục gần
        /// nhất. Không lưới nào → −1 (trục thành lưới riêng mới).
        /// </summary>
        public static int Host(IReadOnlyList<PlacedGrid> grids, Vector2 a, Vector2 b, double reach, GridTolerances? tolerances = null)
        {
            int best = -1;
            double bestDistance = double.MaxValue;
            for (int i = 0; i < (grids?.Count ?? 0); i++)
            {
                List<Curve2> curves = grids![i].Layout(0, tolerances).Axes.Select(x => x.Curve).ToList();
                if (curves.Count == 0)
                {
                    continue;
                }

                (Vector2 min, Vector2 max) = Bounds(curves);
                bool Inside(Vector2 p) => p.X >= min.X - reach && p.X <= max.X + reach && p.Y >= min.Y - reach && p.Y <= max.Y + reach;
                if (!Inside(a) && !Inside(b))
                {
                    continue;
                }

                double distance = curves.Min(c => Math.Min(c.DistanceTo(a), c.DistanceTo(b)));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        private static (Vector2 Min, Vector2 Max) Bounds(IEnumerable<Curve2> curves)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (Curve2 curve in curves)
            {
                (Vector2 min, Vector2 max) = curve.Bounds();
                x0 = Math.Min(x0, min.X);
                y0 = Math.Min(y0, min.Y);
                x1 = Math.Max(x1, max.X);
                y1 = Math.Max(y1, max.Y);
            }

            return (new Vector2(x0, y0), new Vector2(x1, y1));
        }

        private static bool IsNumber(string? name) =>
            long.TryParse((name ?? string.Empty).Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out _);
    }
}
