using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Hai đầu tường gọi theo chỗ người dùng NHÌN thấy (mini panel "Vữa bọc đầu", 28/10): tường nằm ngang → đầu Trái / Phải, tường đứng → Dưới / Trên —
    /// không bắt người dùng biết đâu là điểm đầu của đường vẽ. Áp cho nhiều tường: mỗi tường tự tính đầu "thấp" (trái / dưới) của nó.
    /// </summary>
    public static class WallEnds
    {
        /// <summary>Điểm đầu đường vẽ là đầu "thấp" (trái nếu tường ngang hơn đứng, dưới nếu tường đứng).</summary>
        public static bool StartIsLow(Wall wall)
        {
            (Vector2 start, Vector2 end) = Ends(wall);
            Vector2 d = end - start;
            return Math.Abs(d.X) >= Math.Abs(d.Y) - Tolerance.Length ? d.X >= 0 : d.Y >= 0;
        }

        /// <summary>Tên hai đầu: ("Trái", "Phải") cho tường ngang, ("Dưới", "Trên") cho tường đứng.</summary>
        public static (string Low, string High) Labels(Wall wall)
        {
            (Vector2 start, Vector2 end) = Ends(wall);
            Vector2 d = end - start;
            return Math.Abs(d.X) >= Math.Abs(d.Y) - Tolerance.Length ? ("Trái", "Phải") : ("Dưới", "Trên");
        }

        /// <summary>Đầu thấp (<paramref name="low"/>) / cao có bọc vữa không.</summary>
        public static bool CoatOn(Wall wall, bool low)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            bool atStart = StartIsLow(wall) == low;
            return !(atStart ? wall.NoStartCoat : wall.NoEndCoat);
        }

        /// <summary>Bật / tắt bọc vữa ở đầu thấp / cao (tường kín không có đầu → bỏ qua).</summary>
        public static void SetCoat(Wall wall, bool low, bool on)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (wall.Closed)
            {
                return;
            }

            if (StartIsLow(wall) == low)
            {
                wall.NoStartCoat = !on;
            }
            else
            {
                wall.NoEndCoat = !on;
            }
        }

        /// <summary>Tường hở có trát ít nhất một mặt → có lớp vữa bọc đầu để bật / tắt.</summary>
        public static bool HasEndCoat(Wall wall) =>
            wall != null && !wall.Closed && wall.Path.Count > 1
            && ((wall.Finishes.Left.IsApplied && wall.Finishes.Left.Thickness > 0) || (wall.Finishes.Right.IsApplied && wall.Finishes.Right.Thickness > 0));

        private static (Vector2 Start, Vector2 End) Ends(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            IReadOnlyList<Vector2> points = wall.Points;
            return points.Count < 2 ? (Vector2.Zero, Vector2.Zero) : (points[0], points[points.Count - 1]);
        }
    }
}
