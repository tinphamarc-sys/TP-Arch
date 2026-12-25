using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>Một nét trục cos trong hệ "phương vẽ" (xoay ngược góc UCS lúc vẽ — nét nằm ngang, cos tăng theo Y): cos + cao Y + đoạn X.</summary>
    public readonly struct LevelLine
    {
        /// <param name="perCos">1 mm cos vẽ dài mấy mm (<see cref="LevelAxis.PerCos"/>).</param>
        public LevelLine(double cos, double y, double x0, double x1, double perCos = 1)
        {
            PerCos = perCos > 0 ? perCos : 1;
            Cos = cos;
            Y = y;
            X0 = Math.Min(x0, x1);
            X1 = Math.Max(x0, x1);
        }

        public double Cos { get; }

        public double Y { get; }

        public double X0 { get; }

        public double X1 { get; }

        public double PerCos { get; }

        /// <summary>Cao Y của ±0.000 theo nét này.</summary>
        public double Zero => Y - (Cos * PerCos);
    }

    /// <summary>
    /// "Bộ" trục cos (13/12, spec free-drawing "Cao độ như lưới trục"): các nét cùng phương, cùng điểm ±0.000 (cao Y − cos như nhau) và chồng nhau theo X (cùng cột, nới
    /// <c>reach</c>) — như MỘT lưới của trục mặt bằng. Dùng cho Cos đơn (bấm gần bộ nào thì cos tính theo bộ đó), ô Tỷ lệ và ★ Lưu trên mini panel (cả bộ). Không lưu mã bộ trong
    /// dữ liệu — nhận theo hình nên COPY / MOVE cả bộ vẫn đúng. Thuần — test <c>LevelSetsTests</c>.
    /// </summary>
    public static class LevelSets
    {
        /// <summary>Hai nét cùng bộ: ±0.000 lệch không quá 1 mm.</summary>
        public const double ZeroTolerance = 1.0;

        /// <summary>Cos đơn bấm cách nét gần nhất của bộ quá ngần này (theo đứng) → không tính là bấm gần bộ đó (mặt cắt khác xếp chồng trên / dưới).</summary>
        public const double VerticalReach = 12000;

        /// <summary>Hai góc (radian) cùng phương vẽ (sai ≤ ~0,5°, cùng chiều).</summary>
        public static bool SameAngle(double a, double b) => Math.Abs(Angles.Normalize(a - b + Math.PI) - Math.PI) < 0.01;

        /// <summary>Điểm toạ độ thật → hệ phương vẽ (xoay −<paramref name="angle"/> quanh gốc).</summary>
        public static Vector2 ToFrame(Vector2 world, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return new Vector2((world.X * c) + (world.Y * s), (-world.X * s) + (world.Y * c));
        }

        /// <summary>Hệ phương vẽ → toạ độ thật (xoay +<paramref name="angle"/>).</summary>
        public static Vector2 FromFrame(Vector2 frame, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return new Vector2((frame.X * c) - (frame.Y * s), (frame.X * s) + (frame.Y * c));
        }

        /// <summary>Nét trục cos (toạ độ thật) → <see cref="LevelLine"/> trong hệ phương vẽ <paramref name="angle"/>.</summary>
        public static LevelLine Line(Segment2 world, double cos, double angle, double perCos = 1)
        {
            Vector2 a = ToFrame(world.Start, angle);
            Vector2 b = ToFrame(world.End, angle);
            return new LevelLine(cos, (a.Y + b.Y) / 2, a.X, b.X, perCos);
        }

        /// <summary>Nét của trục <paramref name="axis"/> ở cos <paramref name="cos"/>, trong hệ của bộ chứa nó.</summary>
        public static LevelLine Line(Segment2 world, LevelAxis axis, double cos) => Line(world, cos, axis.Frame, axis.PerCos);

        /// <summary>Hai nét cùng bộ: cùng ±0.000, cùng khoảng vẽ cho 1 mm cos, chồng nhau theo X (nới <paramref name="reach"/>).</summary>
        public static bool SameSet(LevelLine a, LevelLine b, double reach) =>
            Math.Abs(a.Zero - b.Zero) <= ZeroTolerance && Math.Abs(a.PerCos - b.PerCos) <= 1e-4 * a.PerCos && a.X0 <= b.X1 + reach && b.X0 <= a.X1 + reach;

        /// <summary>Chỉ số các nét cùng bộ với nét <paramref name="index"/> (nối dây chuyền — nét so le nhau vẫn cùng bộ), gồm cả nó, thứ tự tăng.</summary>
        public static List<int> Members(IReadOnlyList<LevelLine> lines, int index, double reach)
        {
            if (lines is null || index < 0 || index >= lines.Count)
            {
                return new List<int>();
            }

            var found = new SortedSet<int> { index };
            var queue = new Queue<int>();
            queue.Enqueue(index);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                for (int i = 0; i < lines.Count; i++)
                {
                    if (!found.Contains(i) && SameSet(lines[current], lines[i], reach))
                    {
                        found.Add(i);
                        queue.Enqueue(i);
                    }
                }
            }

            return found.ToList();
        }

        /// <summary>
        /// Cos đơn: nét gần nhất (theo đứng) mà đoạn bấm [<paramref name="x0"/>, <paramref name="x1"/>] ở cao <paramref name="y"/> chồng theo X (nới <paramref name="reach"/>) và
        /// cách không quá <see cref="VerticalReach"/>; không có → −1 (bên gọi hỏi gõ cos).
        /// </summary>
        public static int Host(IReadOnlyList<LevelLine> lines, double x0, double x1, double y, double reach)
        {
            double lo = Math.Min(x0, x1);
            double hi = Math.Max(x0, x1);
            int best = -1;
            double bestGap = double.MaxValue;
            for (int i = 0; i < (lines?.Count ?? 0); i++)
            {
                LevelLine line = lines![i];
                double gap = Math.Abs(line.Y - y);
                if (line.X0 <= hi + reach && lo <= line.X1 + reach && gap <= VerticalReach * line.PerCos && gap < bestGap)
                {
                    best = i;
                    bestGap = gap;
                }
            }

            return best;
        }

        /// <summary>
        /// Bản COPY một trục cos lên / xuống bao nhiêu cos (mm, làm tròn 1 mm) so với nét gốc — theo hướng "lên" <paramref name="up"/> của trục, đo ở giữa nét (14/12: chép một
        /// trục trong bộ = thêm tầng ở cos mới, không giữ chữ cos của bản gốc).
        /// </summary>
        /// <param name="perCos">1 mm cos vẽ dài mấy mm.</param>
        public static double CopyShift(Segment2 source, Segment2 copy, Vector2 up, double perCos = 1)
        {
            Vector2 from = (source.Start + source.End) / 2;
            Vector2 to = (copy.Start + copy.End) / 2;
            return Math.Round((to - from).Dot(up) / perCos);
        }

        /// <summary>Cos của chỗ cao <paramref name="y"/> theo nét <paramref name="host"/> (cùng ±0.000), làm tròn 1 mm.</summary>
        public static double CosAt(LevelLine host, double y) => Math.Round((y - host.Zero) / host.PerCos);

        /// <summary>
        /// Các tầng của một bộ (để ★ Lưu): mỗi cos một tầng (dưới → trên), tên theo nét (trùng cos → lấy tên đầu tiên khác rỗng). <paramref name="members"/> = (cos, tên).
        /// </summary>
        public static List<BuildingLevel> Levels(IEnumerable<(double Cos, string Name)> members)
        {
            var levels = new List<BuildingLevel>();
            foreach ((double cos, string name) in (members ?? Enumerable.Empty<(double, string)>()).OrderBy(m => m.Cos))
            {
                BuildingLevel? same = levels.FirstOrDefault(l => Math.Abs(l.Elevation - cos) < Tolerance.Length);
                if (same is null)
                {
                    levels.Add(new BuildingLevel((name ?? string.Empty).Trim(), Math.Round(cos, 3)) { Id = string.Empty });
                }
                else if (same.Name.Length == 0)
                {
                    same.Name = (name ?? string.Empty).Trim();
                }
            }

            return levels;
        }
    }
}
